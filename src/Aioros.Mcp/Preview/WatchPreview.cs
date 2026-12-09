using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;

namespace Aioros.Mcp.Preview;

/// <summary>
/// The preview <c>aioros mcp</c> runs: the app under <c>dotnet watch</c> in development on a free port, with the tool's
/// development token and process id as <c>aioros dev</c> gives them, so the app answers the design endpoints to this tool
/// only and stops when it is gone. Its output goes to standard error, never to the MCP stream, and it counts as listening
/// when ASP.NET Core says so, as Aspire and <c>dotnet watch</c> read the same line.
/// </summary>
public sealed class WatchPreview(McpApp app, PreviewLaunch launch, TextWriter log) : IPreview, IAsyncDisposable
{
    private const string Listening = "Now listening on: ";

    private const int OutputKept = 40;

    private Task<Started>? _started;

    private PreviewStatus _status = PreviewStatus.Stopped;

    public PreviewStatus Status => Volatile.Read(ref _status) is { Running: true } status && Volatile.Read(ref _started) is not null ? status : PreviewStatus.Stopped;

    public async ValueTask<PreviewStatus> StartAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            var current = Volatile.Read(ref _started);
            if (current is not null)
            {
                var started = await current.WaitAsync(cancellationToken);
                if (started.Process is not null && !started.Process.Exited.IsCompleted)
                {
                    return started.Status;
                }

                _ = Interlocked.CompareExchange(ref _started, null, current);
                if (started.Process is null)
                {
                    return started.Status;
                }

                continue;
            }

            var starting = new TaskCompletionSource<Started>(TaskCreationOptions.RunContinuationsAsynchronously);
            if (Interlocked.CompareExchange(ref _started, starting.Task, null) is null)
            {
                starting.SetResult(await RunAsync());
            }
        }
    }

    public async ValueTask<bool> StopAsync()
    {
        if (Interlocked.Exchange(ref _started, null) is not { } current || await current is not { Process: { } process })
        {
            return false;
        }

        Volatile.Write(ref _status, PreviewStatus.Stopped);
        await process.DisposeAsync();
        return true;
    }

    public async ValueTask DisposeAsync() => await StopAsync();

    private async Task<Started> RunAsync()
    {
        if (app.Project is not { } project)
        {
            return new Started(null, new PreviewStatus(null, "No app was found in " + app.Folder + "."));
        }

        var port = launch.Port();
        var start = new ProcessStartInfo(launch.Dotnet) { WorkingDirectory = app.Folder, UseShellExecute = false };
        foreach (var arg in (string[])["watch", "--project", project, "--non-interactive", "--", $"--urls=http://localhost:{port.ToString(CultureInfo.InvariantCulture)}"])
        {
            start.ArgumentList.Add(arg);
        }

        foreach (var (name, value) in launch.Environment)
        {
            start.Environment[name] = value;
        }

        var process = launch.Start(start);
        var output = ImmutableQueue<string>.Empty;
        var count = 0;
        await foreach (var line in process.Lines.ReadAllAsync())
        {
            await log.WriteLineAsync(line);
            output = output.Enqueue(line);
            count++;
            if (count > OutputKept)
            {
                output = output.Dequeue();
            }

            var at = line.IndexOf(Listening, StringComparison.Ordinal);
            if (at >= 0 && Uri.TryCreate(line[(at + Listening.Length)..].Trim(), UriKind.Absolute, out var address))
            {
                _ = ForwardAsync(process);
                var running = new PreviewStatus(address);
                Volatile.Write(ref _status, running);
                return new Started(process, running);
            }
        }

        await process.DisposeAsync();
        return new Started(null, new PreviewStatus(null, string.Join('\n', output)));
    }

    private async Task ForwardAsync(IAppProcess process)
    {
        await foreach (var line in process.Lines.ReadAllAsync())
        {
            await log.WriteLineAsync(line);
        }

        Volatile.Write(ref _status, PreviewStatus.Stopped);
    }

    private sealed record Started(IAppProcess? Process, PreviewStatus Status);
}

/// <summary>How the preview is started: the <c>dotnet</c> host, a free port, the environment <c>aioros dev</c> gives the app, and the process starter.</summary>
public sealed record PreviewLaunch(string Dotnet, Func<int> Port, ImmutableDictionary<string, string> Environment, Func<ProcessStartInfo, IAppProcess> Start)
{
    /// <summary>
    /// The launch <c>aioros dev</c> makes: development, <c>dotnet watch</c> without its browser, a free loopback port, and the
    /// tool's development token and process id (<c>Aioros:DevelopmentToken</c>, <c>Aioros:DevelopmentTool</c>).
    /// </summary>
    public static PreviewLaunch Development(string dotnet, string token, Func<ProcessStartInfo, IAppProcess>? start = null) =>
        new(dotnet, FreePort, ImmutableDictionary<string, string>.Empty
            .Add("ASPNETCORE_ENVIRONMENT", "Development")
            .Add("DOTNET_WATCH_SUPPRESS_EMOJIS", "1")
            .Add("DOTNET_WATCH_SUPPRESS_LAUNCH_BROWSER", "1")
            .Add("DOTNET_WATCH_SUPPRESS_BROWSER_REFRESH", "1")
            .Add("Aioros__DevelopmentToken", token)
            .Add("Aioros__DevelopmentTool", System.Environment.ProcessId.ToString(CultureInfo.InvariantCulture)), start ?? AppProcess.Start);

    private static int FreePort()
    {
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            return ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        }
        finally
        {
            listener.Stop();
        }
    }
}
