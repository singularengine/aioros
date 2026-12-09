using System.Collections.Immutable;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Channels;

namespace Aioros.Runtime.Design;

/// <summary>
/// A tool's connection to a native renderer's control channel: one JSON command per line, each answered by the line
/// carrying its <c>id</c>, and the frames' announcements (<c>{"event":"frame",…}</c>) in <see cref="Events"/>.
/// </summary>
public sealed class RendererClient : IAsyncDisposable
{
    private readonly TcpClient _client;

    private readonly NetworkStream _stream;

    private readonly StreamReader _reader;

    private readonly Channel<JsonObject> _events = Channel.CreateUnbounded<JsonObject>(new UnboundedChannelOptions { SingleWriter = true });

    private readonly Channel<string> _outbox = Channel.CreateUnbounded<string>(new UnboundedChannelOptions { SingleReader = true });

    private readonly CancellationTokenSource _stop = new();

    private ImmutableDictionary<string, TaskCompletionSource<JsonObject>> _pending = ImmutableDictionary<string, TaskCompletionSource<JsonObject>>.Empty;

    private long _next;

    private Task _running = Task.CompletedTask;

    private RendererClient(TcpClient client)
    {
        _client = client;
        _stream = client.GetStream();
        _reader = new StreamReader(_stream, Encoding.UTF8);
    }

    public ChannelReader<JsonObject> Events => _events.Reader;

    /// <summary>Completes once the renderer closed the connection or it was disposed.</summary>
    public Task Closed => _running;

    /// <summary>Why the renderer refused the connection, such as <c>token-refused</c>; none when it accepted it.</summary>
    public string? Refusal { get; private set; }

    public static async Task<RendererClient> ConnectAsync(int port, string token, CancellationToken cancellationToken)
    {
        var tcp = new TcpClient();
        await tcp.ConnectAsync(IPAddress.Loopback, port, cancellationToken);
        var client = new RendererClient(tcp);
        await client._stream.WriteAsync(Encoding.UTF8.GetBytes(new JsonObject { ["token"] = token }.ToJsonString() + "\n"), cancellationToken);
        var greeting = await client._reader.ReadLineAsync(cancellationToken) is { } line ? JsonNode.Parse(line) as JsonObject : null;
        if (greeting?["ready"] is null)
        {
            client.Refusal = greeting?["refused"]?.GetValue<string>() ?? "closed";
            client._events.Writer.TryComplete();
            tcp.Close();
            return client;
        }

        client._running = Task.WhenAll(client.ReadAsync(client._stop.Token), client.WriteAsync(client._stop.Token));
        return client;
    }

    /// <summary>Sends a command and answers the renderer's answer to it, matched by its <c>id</c>, given one when it has none.</summary>
    public async Task<JsonObject> SendAsync(JsonObject command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (Refusal is not null)
        {
            throw new InvalidOperationException("The renderer refused the connection: " + Refusal);
        }

        if (command["id"] is null)
        {
            command["id"] = Interlocked.Increment(ref _next);
        }

        var key = command["id"]!.ToJsonString();
        var answer = new TaskCompletionSource<JsonObject>(TaskCreationOptions.RunContinuationsAsynchronously);
        ImmutableInterlocked.AddOrUpdate(ref _pending, key, answer, (_, _) => answer);
        if (!_outbox.Writer.TryWrite(command.ToJsonString()))
        {
            throw new InvalidOperationException("The connection to the renderer is closed.");
        }

        return await answer.Task.WaitAsync(cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        _outbox.Writer.TryComplete();
        await _stop.CancelAsync();
        _client.Close();
        try
        {
            await _running;
        }
        catch (Exception exception) when (exception is IOException or OperationCanceledException or SocketException or ObjectDisposedException)
        {
        }

        _stop.Dispose();
        _reader.Dispose();
    }

    private async Task ReadAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (await _reader.ReadLineAsync(cancellationToken) is { } line)
            {
                if (JsonNode.Parse(line) is not JsonObject message)
                {
                    continue;
                }

                if (message["event"] is not null)
                {
                    _events.Writer.TryWrite(message);
                }
                else if (message["id"] is { } id && ImmutableInterlocked.TryRemove(ref _pending, id.ToJsonString(), out var answer))
                {
                    answer.TrySetResult(message);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or OperationCanceledException or SocketException or ObjectDisposedException)
        {
        }
        finally
        {
            _events.Writer.TryComplete();
            _outbox.Writer.TryComplete();
            foreach (var (_, pending) in Interlocked.Exchange(ref _pending, ImmutableDictionary<string, TaskCompletionSource<JsonObject>>.Empty))
            {
                pending.TrySetException(new IOException("The renderer closed the connection."));
            }
        }
    }

    private async Task WriteAsync(CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var line in _outbox.Reader.ReadAllAsync(cancellationToken))
            {
                await _stream.WriteAsync(Encoding.UTF8.GetBytes(line + "\n"), cancellationToken);
            }
        }
        catch (Exception exception) when (exception is IOException or OperationCanceledException or SocketException or ObjectDisposedException)
        {
        }
    }

}
