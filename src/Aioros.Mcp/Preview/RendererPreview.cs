using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;
using Aioros.Mcp.Editing;
using Aioros.Runtime.Design;

namespace Aioros.Mcp.Preview;

/// <summary>
/// The app's native renderer for <c>aioros mcp --native</c>: the app run headless as a renderer with the tool's token,
/// one view on the previewed path, each push shown in it and its frame captured. Its output goes to the log, never to the
/// MCP stream. It runs with the workstation collector: a window for one person needs one heap, not one per processor as
/// the server collector of a web project keeps.
/// </summary>
public sealed class RendererPreview(McpApp app, PreviewLaunch launch, TextWriter log, string? designUser = null) : INativePreview, IAsyncDisposable
{
    public const string View = "preview";

    private const string Listening = "Renderer listening on: ";

    private const int Width = 1280;

    private const int Height = 800;

    private Connection? _connection;

    public bool Running => Volatile.Read(ref _connection) is { } connection && !connection.Process.Exited.IsCompleted && !connection.Client.Closed.IsCompleted;

    /// <summary>Starts the renderer and connects to it; whether it is running.</summary>
    public async ValueTask<bool> StartAsync(CancellationToken cancellationToken)
    {
        if (Running)
        {
            return true;
        }

        if (app.Project is not { } project || !launch.Environment.TryGetValue("Aioros__DevelopmentToken", out var token))
        {
            return false;
        }

        var start = new ProcessStartInfo(launch.Dotnet) { WorkingDirectory = app.Folder, UseShellExecute = false };
        foreach (var arg in (string[])["run", "--project", project, "--", "--desktop"])
        {
            start.ArgumentList.Add(arg);
        }

        foreach (var (name, value) in launch.Environment)
        {
            start.Environment[name] = value;
        }

        start.Environment["AIOROS_DESKTOP_HEADLESS"] = "1";
        start.Environment["AIOROS_RENDERER_TOKEN"] = token;
        start.Environment["AIOROS_RENDERER_PORT"] = "0";
        start.Environment["DOTNET_gcServer"] = "0";
        var process = launch.Start(start);
        await foreach (var line in process.Lines.ReadAllAsync(cancellationToken))
        {
            await log.WriteLineAsync(line.AsMemory(), cancellationToken);
            var at = line.IndexOf(Listening, StringComparison.Ordinal);
            if (at >= 0 && int.TryParse(line[(at + Listening.Length)..].Trim().Split(':')[^1], NumberStyles.None, CultureInfo.InvariantCulture, out var port))
            {
                var client = await RendererClient.ConnectAsync(port, token, cancellationToken);
                if (client.Refusal is not null)
                {
                    break;
                }

                _ = ForwardAsync(process);
                Volatile.Write(ref _connection, new Connection(process, client));
                return true;
            }
        }

        await process.DisposeAsync();
        return false;
    }

    public async ValueTask<NativeShown> ShowAsync(string source, string xaml, string path, bool frame, CancellationToken cancellationToken)
    {
        if (Volatile.Read(ref _connection) is not { } connection)
        {
            return new NativeShown(new DraftError("The native renderer is not running.", null, null), null);
        }

        var client = connection.Client;
        if (connection.Path != path)
        {
            var open = new JsonObject { ["op"] = "open", ["view"] = View, ["path"] = path, ["width"] = Width, ["height"] = Height };
            if (designUser is { Length: > 0 })
            {
                open["user"] = designUser;
            }

            var opened = await client.SendAsync(open, cancellationToken);
            if (opened["ok"]?.GetValue<bool>() != true)
            {
                return new NativeShown(new DraftError(opened["message"]?.GetValue<string>() ?? $"The native renderer could not open '{path}'.", null, null), null);
            }

            connection.Path = path;
        }

        var shown = await client.SendAsync(new JsonObject { ["op"] = "show", ["source"] = source, ["xaml"] = xaml }, cancellationToken);
        if (shown["error"] is JsonObject error)
        {
            return new NativeShown(new DraftError(error["message"]?.GetValue<string>() ?? string.Empty, error["line"]?.GetValue<int>(), error["column"]?.GetValue<int>()), null);
        }

        if (shown["ok"]?.GetValue<bool>() != true)
        {
            return new NativeShown(new DraftError(shown["message"]?.GetValue<string>() ?? "The native renderer refused the push.", null, null), null);
        }

        if (!frame)
        {
            return new NativeShown(null, null);
        }

        var captured = await client.SendAsync(new JsonObject { ["op"] = "capture", ["view"] = View }, cancellationToken);
        return new NativeShown(null, captured["png"]?.GetValue<string>() is { } png ? Convert.FromBase64String(png) : null);
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _connection, null) is { } connection)
        {
            await connection.Client.DisposeAsync();
            await connection.Process.DisposeAsync();
        }
    }

    private async Task ForwardAsync(IAppProcess process)
    {
        await foreach (var line in process.Lines.ReadAllAsync())
        {
            await log.WriteLineAsync(line);
        }
    }

    /// <summary>The renderer's process and connection, and the path its view shows, written by the push that opens it.</summary>
    private sealed class Connection(IAppProcess process, RendererClient client)
    {
        public IAppProcess Process => process;

        public RendererClient Client => client;

        public string? Path { get; set; }
    }
}
