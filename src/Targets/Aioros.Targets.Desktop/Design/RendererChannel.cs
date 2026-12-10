using System.Collections.Immutable;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using Aioros.Runtime.Design;

namespace Aioros.Targets.Desktop.Design;

/// <summary>
/// The renderer's control channel: a loopback port a tool connects to with its token, sending one JSON command per line
/// and receiving the answers and its views' frame announcements, never the frames themselves. When a tool disconnects,
/// the views it opened are closed; the channel is idle once the last admitted tool has, as an X server with
/// <c>-terminate</c> exits when its last client leaves, and a tool can ask it to shut down, as the Language Server
/// Protocol's <c>shutdown</c> request does.
/// </summary>
public sealed class RendererChannel : IAsyncDisposable
{
    private readonly TcpListener _listener;

    private readonly NativeRenderer _renderer;

    private readonly byte[] _token;

    private readonly Func<Func<Task<JsonObject>>, Task<JsonObject>> _onUi;

    private readonly CancellationTokenSource _stop;

    private readonly TimeProvider _time;

    private readonly Task _accepting;

    private RendererChannel(TcpListener listener, NativeRenderer renderer, string token, Func<Func<Task<JsonObject>>, Task<JsonObject>> onUi, TimeProvider time, CancellationToken cancellationToken)
    {
        _time = time;
        _listener = listener;
        _renderer = renderer;
        _token = Encoding.UTF8.GetBytes(token);
        _onUi = onUi;
        _stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Port = ((IPEndPoint)listener.LocalEndpoint).Port;
        _accepting = AcceptAsync(_stop.Token);
    }

    /// <summary>The longest first line a client may send, its token, before it is refused.</summary>
    public const int HandshakeLimit = 4096;

    /// <summary>How long a client has to send its token before it is disconnected.</summary>
    public static readonly TimeSpan HandshakeBudget = TimeSpan.FromSeconds(10);

    public int Port { get; }

    /// <summary>Raised once a disconnected tool's views are closed, with how many were.</summary>
    public event EventHandler<int>? Released;

    /// <summary>The admitted tools still connected, read and written on the UI thread only.</summary>
    public int Connections { get; private set; }

    /// <summary>Raised when the last admitted tool disconnects, before its <see cref="Released"/>.</summary>
    public event EventHandler? Idle;

    /// <summary>Raised once a tool's <c>shutdown</c> command is answered.</summary>
    public event EventHandler? ShutdownRequested;

    public static Task<RendererChannel> StartAsync(NativeRenderer renderer, string token, int port, Func<Func<Task<JsonObject>>, Task<JsonObject>> onUi, CancellationToken cancellationToken, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentException.ThrowIfNullOrEmpty(token);
        ArgumentNullException.ThrowIfNull(onUi);
        var listener = new TcpListener(IPAddress.Loopback, port);
        listener.Start();
        return Task.FromResult(new RendererChannel(listener, renderer, token, onUi, time ?? TimeProvider.System, cancellationToken));
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        _listener.Stop();
        await _accepting;
        _stop.Dispose();
    }

    private async Task AcceptAsync(CancellationToken cancellationToken)
    {
        var connections = ImmutableList<Task>.Empty;
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var client = await _listener.AcceptTcpClientAsync(cancellationToken);
                connections = connections.RemoveAll(static connection => connection.IsCompleted).Add(ServeAsync(client, cancellationToken));
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (SocketException) when (cancellationToken.IsCancellationRequested)
        {
        }

        await Task.WhenAll(connections);
    }

    private async Task ServeAsync(TcpClient client, CancellationToken cancellationToken)
    {
        using var _ = client;
        await using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var outbox = Channel.CreateUnbounded<string>(new UnboundedChannelOptions { SingleReader = true });
        var writing = WriteAsync(stream, outbox.Reader, cancellationToken);
        var owned = new Owned();
        void Frame(object? sender, FrameWritten frame)
        {
            if (owned.Views.Contains(frame.View))
            {
                outbox.Writer.TryWrite(new JsonObject { ["event"] = "frame", ["view"] = frame.View, ["sequence"] = frame.Sequence, ["width"] = frame.Width, ["height"] = frame.Height }.ToJsonString());
            }
        }

        try
        {
            if (!Admits(await HandshakeAsync(reader, cancellationToken)))
            {
                outbox.Writer.TryWrite(new JsonObject { ["refused"] = "token-refused" }.ToJsonString());
                return;
            }

            await _onUi(() =>
            {
                _renderer.FrameWritten += Frame;
                Connections++;
                return Task.FromResult(new JsonObject());
            });
            outbox.Writer.TryWrite(new JsonObject { ["ready"] = true }.ToJsonString());
            while (await reader.ReadLineAsync(cancellationToken) is { } line)
            {
                outbox.Writer.TryWrite((await AnswerAsync(line, owned)).ToJsonString());
                if (owned.ShutdownAsked)
                {
                    owned.ShutdownAsked = false;
                    ShutdownRequested?.Invoke(this, EventArgs.Empty);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or OperationCanceledException or SocketException)
        {
        }
        finally
        {
            outbox.Writer.TryComplete();
            await writing;
            await ReleaseAsync(owned, Frame);
        }

        bool Admits(string? line)
        {
            var given = Token(line);
            owned.Admitted = given is not null && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), _token);
            return owned.Admitted;
        }
    }

    private static string? Token(string? line)
    {
        try
        {
            return line is null ? null : (JsonNode.Parse(line) as JsonObject)?["token"] is JsonValue value && value.TryGetValue<string>(out var token) ? token : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<string?> HandshakeAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        using var budget = new CancellationTokenSource(HandshakeBudget, _time);
        using var both = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, budget.Token);
        var line = new StringBuilder();
        var next = new char[1];
        try
        {
            while (await reader.ReadAsync(next.AsMemory(), both.Token) == 1)
            {
                if (next[0] == '\n')
                {
                    return line.ToString().TrimEnd('\r');
                }

                if (line.Length == HandshakeLimit)
                {
                    return null;
                }

                line.Append(next[0]);
            }

            return null;
        }
        catch (OperationCanceledException) when (budget.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }

    private async Task ReleaseAsync(Owned owned, EventHandler<FrameWritten> frame)
    {
        var closed = await _onUi(() =>
        {
            _renderer.FrameWritten -= frame;
            var count = owned.Views.Count(view => !_renderer.Close(view).Refused);
            if (owned.Admitted)
            {
                Connections--;
            }

            return Task.FromResult(new JsonObject { ["closed"] = count, ["remaining"] = Connections });
        });
        if (!owned.Admitted)
        {
            return;
        }

        if (closed["remaining"]!.GetValue<int>() == 0)
        {
            Idle?.Invoke(this, EventArgs.Empty);
        }

        Released?.Invoke(this, closed["closed"]!.GetValue<int>());
    }

    private static async Task WriteAsync(NetworkStream stream, ChannelReader<string> outbox, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var line in outbox.ReadAllAsync(CancellationToken.None))
            {
                await stream.WriteAsync(Encoding.UTF8.GetBytes(line + "\n"), cancellationToken);
            }
        }
        catch (Exception exception) when (exception is IOException or OperationCanceledException or SocketException)
        {
        }
    }

    private async Task<JsonObject> AnswerAsync(string line, Owned owned)
    {
        JsonObject command;
        try
        {
            command = JsonNode.Parse(line) as JsonObject ?? [];
        }
        catch (JsonException exception)
        {
            return Refused(null, "invalid-command", exception.Message);
        }

        var id = command["id"]?.DeepClone();
        var view = Text(command, "view");
        var answer = await _onUi(async () => Answer(id, await RunAsync(command, view, owned)));
        return answer;
    }

    private async Task<object> RunAsync(JsonObject command, string? view, Owned owned)
    {
        switch (Text(command, "op"))
        {
            case "open" when view is not null:
                owned.Views = owned.Views.Add(view);
                var opened = await _renderer.OpenAsync(new ViewRequest(view, Text(command, "path") ?? "/", Number(command, "width"), Number(command, "height"), Text(command, "theme"), Text(command, "scenario"), Text(command, "user"), Text(command, "source")));
                if (opened.Refused)
                {
                    owned.Views = owned.Views.Remove(view);
                    return opened;
                }

                return new JsonObject { ["ring"] = _renderer.RingOf(view) };
            case "close" when view is not null:
                owned.Views = owned.Views.Remove(view);
                return _renderer.Close(view);
            case "navigate" when view is not null:
                return await _renderer.NavigateAsync(view, Text(command, "path") ?? "/");
            case "theme" when view is not null:
                return _renderer.Theme(view, Text(command, "theme") ?? string.Empty);
            case "wake" when view is not null:
                return new JsonObject { ["frames"] = await _renderer.WakeAsync(view, _stop.Token) };
            case "input" when view is not null:
                return await _renderer.InputAsync(view, new ViewInput(Text(command, "kind") ?? string.Empty, Real(command, "x"), Real(command, "y"), Real(command, "deltaX"), Real(command, "deltaY"), Text(command, "key"), Text(command, "text")));
            case "capture" when view is not null:
                return _renderer.Capture(view) is { } png ? new JsonObject { ["png"] = Convert.ToBase64String(png) } : RendererAnswer.Refuse(NativeRenderer.UnknownView, $"No view is named '{view}'.");
            case "show" when Text(command, "source") is { } source:
                return await _renderer.ShowAsync(source, Text(command, "xaml") ?? string.Empty);
            case "revert" when Text(command, "source") is { } reverted:
                return await _renderer.RevertAsync(reverted);
            case "shutdown":
                owned.ShutdownAsked = true;
                return RendererAnswer.Ok;
            default:
                return RendererAnswer.Refuse("invalid-command", "The command has no known 'op', or misses its 'view' or 'source'.");
        }
    }

    private static JsonObject Answer(JsonNode? id, object result) => result switch
    {
        RendererAnswer { Refused: true } refused => Refused(id, refused.Refusal!, refused.Message ?? string.Empty),
        RendererAnswer { Message: { } message } failed => new JsonObject { ["id"] = id, ["ok"] = true, ["error"] = new JsonObject { ["message"] = message, ["line"] = failed.Line, ["column"] = failed.Column } },
        JsonObject values => Merged(id, values),
        _ => new JsonObject { ["id"] = id, ["ok"] = true },
    };

    private static JsonObject Merged(JsonNode? id, JsonObject values)
    {
        var answer = new JsonObject { ["id"] = id, ["ok"] = true };
        foreach (var (name, value) in values.ToList())
        {
            values.Remove(name);
            answer[name] = value;
        }

        return answer;
    }

    private static JsonObject Refused(JsonNode? id, string code, string message) => new() { ["id"] = id, ["ok"] = false, ["code"] = code, ["message"] = message };

    private static string? Text(JsonObject command, string name) => command[name] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static int Number(JsonObject command, string name) => command[name] is JsonValue value && value.TryGetValue<int>(out var number) ? number : 0;

    private static double Real(JsonObject command, string name) => command[name] is JsonValue value && value.TryGetValue<double>(out var number) ? number : 0;

    /// <summary>The views one connection opened, read on the UI thread by the frame announcements and written by the connection's commands, which run there too.</summary>
    private sealed class Owned
    {
        public bool Admitted { get; set; }

        public bool ShutdownAsked { get; set; }

        public ImmutableHashSet<string> Views { get; set; } = ImmutableHashSet<string>.Empty;
    }
}
