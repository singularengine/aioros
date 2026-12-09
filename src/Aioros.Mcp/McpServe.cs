using System.Diagnostics;
using System.Threading.Channels;
using Aioros.Mcp.Hub;
using Aioros.Mcp.Preview;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Mcp;

/// <summary>
/// What <c>aioros mcp</c> runs with: the app, the session's name, the command that starts a hub (<c>AIOROS_HUB</c>), the
/// HTTP handler hubs are reached with, the tools served when no hub answers, and where a started hub's output goes.
/// </summary>
public sealed record McpHost(McpApp App, string Name, string? HubCommand, HttpMessageHandler Hub, Action<IServiceCollection> Tools, TextWriter? Log = null);

/// <summary><c>aioros mcp</c>: a bridge to the repository's hub when one answers or can be started, the tools served alone otherwise.</summary>
public static class McpServe
{
    public const string HubVariable = "AIOROS_HUB";

    public static async Task RunAsync(McpHost host, Stream input, Stream output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(host);
        var session = await OpenAsync(host, cancellationToken);
        if (session is null && host.HubCommand is { Length: > 0 } command)
        {
            session = await StartAsync(host, command, cancellationToken);
        }

        if (session is not null)
        {
            await HubBridge.RunAsync(session, host.Hub, input, output, cancellationToken);
            return;
        }

        var services = new ServiceCollection();
        host.Tools(services);
        await using var provider = services.BuildServiceProvider();
        await McpServers.RunAsync(provider, input, output, cancellationToken);
    }

    private static async Task<HubSession?> OpenAsync(McpHost host, CancellationToken cancellationToken) =>
        await HubFile.ReadAsync(host.App.Folder, cancellationToken) is { } hub ? await HubSession.OpenAsync(hub, host.Name, host.Hub, cancellationToken) : null;

    /// <summary>
    /// Runs the command that starts a hub in the app's folder and opens a session once the hub's file names a hub that
    /// answers, watching the file rather than polling it; none when the command exits first.
    /// </summary>
    private static async Task<HubSession?> StartAsync(McpHost host, string command, CancellationToken cancellationToken)
    {
        var folder = Path.Combine(host.App.Folder, Path.GetDirectoryName(HubFile.Path)!);
        Directory.CreateDirectory(folder);
        var changes = Channel.CreateUnbounded<bool>();
        using var watcher = new FileSystemWatcher(folder, Path.GetFileName(HubFile.Path)) { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size };
        watcher.Created += (_, _) => changes.Writer.TryWrite(true);
        watcher.Changed += (_, _) => changes.Writer.TryWrite(true);
        watcher.Renamed += (_, _) => changes.Writer.TryWrite(true);
        watcher.EnableRaisingEvents = true;
        var parts = command.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var start = new ProcessStartInfo(parts[0]) { WorkingDirectory = host.App.Folder, UseShellExecute = false };
        foreach (var part in parts.Skip(1))
        {
            start.ArgumentList.Add(part);
        }

        var hub = AppProcess.Start(start);
        _ = ForwardAsync(hub, host.Log ?? TextWriter.Null);
        while (true)
        {
            await Task.WhenAny(changes.Reader.WaitToReadAsync(cancellationToken).AsTask(), hub.Exited);
            while (changes.Reader.TryRead(out _))
            {
            }

            var exited = hub.Exited.IsCompleted;
            if (await OpenAsync(host, cancellationToken) is { } session)
            {
                return session;
            }

            if (exited)
            {
                return null;
            }
        }
    }

    private static async Task ForwardAsync(IAppProcess process, TextWriter log)
    {
        await foreach (var line in process.Lines.ReadAllAsync())
        {
            await log.WriteLineAsync(line);
        }
    }
}
