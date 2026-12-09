using System.Buffers;
using System.Buffers.Text;
using System.Collections.Immutable;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Aioros.DevTools.Pages;

namespace Aioros.DevTools.Protocol;

/// <summary>A message waiting to be written: a pooled buffer and its length, returned to the pool once written.</summary>
internal readonly record struct Outgoing(byte[] Buffer, int Length);

/// <summary>
/// One DevTools socket: a browser's (whose pages are flattened sessions) or a page's own. One loop reads every message and
/// one loop writes, so the socket has one reader and one writer; commands wait on their answers, which the reading loop
/// completes, and events reach the page whose session they name.
/// </summary>
internal sealed class DevToolsConnection : IAsyncDisposable
{
    private const int FirstBuffer = 64 * 1024;

    private readonly WebSocket _socket;

    private readonly bool _ownsPage;

    private readonly Channel<Outgoing> _outgoing = Channel.CreateUnbounded<Outgoing>(new UnboundedChannelOptions { SingleReader = true });

    private readonly CancellationTokenSource _stop = new();

    private ImmutableDictionary<int, Pending> _pending = ImmutableDictionary<int, Pending>.Empty;

    private ImmutableArray<DevToolsPage> _pages = [];

    private int _next;

    private int _closed;

    private int _disposed;

    private Task _loops = Task.CompletedTask;

    public DevToolsConnection(WebSocket socket, bool ownsPage)
    {
        _socket = socket;
        _ownsPage = ownsPage;
        Root = ownsPage ? Attach(null) : null;
    }

    /// <summary>The page a page's own socket drives; none on a browser's socket.</summary>
    public DevToolsPage? Root { get; }

    public bool Closed => Volatile.Read(ref _closed) == 1;

    /// <summary>The messages not yet written, for a connection whose loops were not started.</summary>
    public ChannelReader<Outgoing> Outgoing => _outgoing.Reader;

    public static async Task<DevToolsConnection> ConnectAsync(Uri endpoint, bool ownsPage, CancellationToken cancellationToken)
    {
        var socket = new ClientWebSocket();
        socket.Options.KeepAliveInterval = TimeSpan.Zero;
        try
        {
            await socket.ConnectAsync(endpoint, cancellationToken);
        }
        catch (WebSocketException failure)
        {
            socket.Dispose();
            throw new DevToolsException(ownsPage ? DevToolsException.TargetGone : DevToolsException.BrowserGone, $"Nothing answers the DevTools endpoint {endpoint}: {failure.Message}");
        }

        var connection = new DevToolsConnection(socket, ownsPage);
        connection.Start();
        return connection;
    }

    public void Start() => _loops = Task.WhenAll(Task.Run(ReadAsync, CancellationToken.None), Task.Run(WriteAsync, CancellationToken.None));

    /// <summary>The page of a flattened session on this socket.</summary>
    public DevToolsPage Attach(string? session)
    {
        var page = new DevToolsPage(this, session);
        ImmutableInterlocked.Update(ref _pages, static (pages, added) => pages.Add(added), page);
        return page;
    }

    /// <summary>Sends <paramref name="method"/> on <paramref name="page"/>'s session and answers its result.</summary>
    public async Task<JsonElement> SendAsync(DevToolsPage? page, string method, Action<Utf8JsonWriter>? parameters, CancellationToken cancellationToken)
    {
        if (page is { Gone: true })
        {
            throw new DevToolsException(DevToolsException.TargetGone, $"The page is gone: {method} was not sent.");
        }

        var id = Interlocked.Increment(ref _next);
        var pending = new Pending(page);
        ImmutableInterlocked.TryAdd(ref _pending, id, pending);
        if (!_outgoing.Writer.TryWrite(Command(id, method, page?.Session, parameters)))
        {
            ImmutableInterlocked.TryRemove(ref _pending, id, out _);
            throw Gone();
        }

        if (Closed || page is { Gone: true })
        {
            Fail(pending, page is { Gone: true } ? new DevToolsException(DevToolsException.TargetGone, $"The page is gone: {method} was not answered.") : Gone());
        }

        return await pending.Answer.Task.WaitAsync(cancellationToken);
    }

    /// <summary>Reads one whole message: completes the command it answers, or hands its event to its page.</summary>
    public void Receive(ReadOnlySpan<byte> message)
    {
        var envelope = Envelope.Read(message);
        if (envelope.Id != 0)
        {
            Answer(envelope);
            return;
        }

        if (envelope.Method.SequenceEqual("Page.screencastFrame"u8))
        {
            if (PageOf(envelope.Session) is { Gone: false } page)
            {
                page.OnScreencastFrame(envelope.Params);
            }

            return;
        }

        Event(envelope);
    }

    /// <summary>Queues <c>Page.screencastFrameAck</c> for <paramref name="frame"/> on <paramref name="session"/>, written without allocating.</summary>
    public void Acknowledge(ReadOnlySpan<byte> session, int frame)
    {
        var id = Interlocked.Increment(ref _next);
        var buffer = ArrayPool<byte>.Shared.Rent(128 + session.Length);
        var written = 0;
        Append(buffer, ref written, "{\"id\":"u8);
        Utf8Formatter.TryFormat(id, buffer.AsSpan(written), out var digits);
        written += digits;
        Append(buffer, ref written, ",\"method\":\"Page.screencastFrameAck\",\"params\":{\"sessionId\":"u8);
        Utf8Formatter.TryFormat(frame, buffer.AsSpan(written), out digits);
        written += digits;
        Append(buffer, ref written, "}"u8);
        if (!session.IsEmpty)
        {
            Append(buffer, ref written, ",\"sessionId\":\""u8);
            Append(buffer, ref written, session);
            Append(buffer, ref written, "\""u8);
        }

        Append(buffer, ref written, "}"u8);
        if (!_outgoing.Writer.TryWrite(new Outgoing(buffer, written)))
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>Ends the connection: every pending command fails, every page is gone, nothing more is written.</summary>
    public void Close()
    {
        if (Interlocked.Exchange(ref _closed, 1) == 1)
        {
            return;
        }

        _outgoing.Writer.TryComplete();
        foreach (var page in _pages)
        {
            page.Lose();
        }

        foreach (var pending in Interlocked.Exchange(ref _pending, ImmutableDictionary<int, Pending>.Empty).Values)
        {
            Fail(pending, Gone());
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        Close();
        await _stop.CancelAsync();
        if (_socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
        {
            try
            {
                await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
            }
            catch (WebSocketException)
            {
            }
        }

        try
        {
            await _loops;
        }
        catch (OperationCanceledException)
        {
        }

        _socket.Dispose();
        _stop.Dispose();
    }

    /// <summary>Forgets <paramref name="page"/>, whose session ended, and fails the commands pending on it.</summary>
    internal void Lost(DevToolsPage page)
    {
        ImmutableInterlocked.Update(ref _pages, static (pages, lost) => pages.Remove(lost), page);
        foreach (var (id, pending) in _pending)
        {
            if (pending.Page == page && ImmutableInterlocked.TryRemove(ref _pending, id, out _))
            {
                Fail(pending, new DevToolsException(DevToolsException.TargetGone, "The page closed or its session detached."));
            }
        }
    }

    private DevToolsException Gone() => _ownsPage
        ? new DevToolsException(DevToolsException.TargetGone, "The page's DevTools connection closed.")
        : new DevToolsException(DevToolsException.BrowserGone, "The browser's DevTools connection closed.");

    private void Answer(Envelope envelope)
    {
        if (!ImmutableInterlocked.TryRemove(ref _pending, envelope.Id, out var pending))
        {
            return;
        }

        if (!envelope.Error.IsEmpty)
        {
            Fail(pending, Refusal(envelope.Error));
            return;
        }

        var reader = new Utf8JsonReader(envelope.Result.IsEmpty ? "{}"u8 : envelope.Result);
        pending.Answer.TrySetResult(JsonElement.ParseValue(ref reader));
    }

    private void Event(Envelope envelope)
    {
        if (envelope.Method.SequenceEqual("Target.detachedFromTarget"u8))
        {
            using var detached = JsonDocument.Parse(envelope.Params.ToArray());
            if (detached.RootElement.TryGetProperty("sessionId", out var session) && PageOf(Encoding.UTF8.GetBytes(session.GetString() ?? string.Empty)) is { } page)
            {
                page.Lose();
            }
        }
        else if (envelope.Method.SequenceEqual("Inspector.detached"u8) || envelope.Method.SequenceEqual("Inspector.targetCrashed"u8))
        {
            PageOf(envelope.Session)?.Lose();
        }
        else if (envelope.Method.SequenceEqual("Page.loadEventFired"u8))
        {
            PageOf(envelope.Session)?.Loaded();
        }
    }

    private DevToolsPage? PageOf(ReadOnlySpan<byte> session)
    {
        foreach (var page in _pages)
        {
            if (page.SessionUtf8.AsSpan().SequenceEqual(session))
            {
                return page;
            }
        }

        return null;
    }

    private static DevToolsException Refusal(ReadOnlySpan<byte> error)
    {
        using var document = JsonDocument.Parse(error.ToArray());
        var message = document.RootElement.TryGetProperty("message", out var text) ? text.GetString() ?? string.Empty : string.Empty;
        var data = document.RootElement.TryGetProperty("data", out var more) ? more.ToString() : null;
        var gone = message.Contains("Session with given id not found", StringComparison.Ordinal)
            || message.Contains("No target with given id", StringComparison.Ordinal)
            || message.Contains("Target closed", StringComparison.Ordinal);
        return new DevToolsException(gone ? DevToolsException.TargetGone : DevToolsException.ProtocolError, data is null ? message : $"{message} {data}");
    }

    private static void Fail(Pending pending, DevToolsException failure) => pending.Answer.TrySetException(failure);

    private static Outgoing Command(int id, string method, string? session, Action<Utf8JsonWriter>? parameters)
    {
        var buffer = new ArrayBufferWriter<byte>(256);
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteNumber("id"u8, id);
            json.WriteString("method"u8, method);
            if (session is not null)
            {
                json.WriteString("sessionId"u8, session);
            }

            json.WriteStartObject("params"u8);
            parameters?.Invoke(json);
            json.WriteEndObject();
            json.WriteEndObject();
        }

        var bytes = ArrayPool<byte>.Shared.Rent(buffer.WrittenCount);
        buffer.WrittenSpan.CopyTo(bytes);
        return new Outgoing(bytes, buffer.WrittenCount);
    }

    private static void Append(byte[] buffer, ref int written, ReadOnlySpan<byte> text)
    {
        text.CopyTo(buffer.AsSpan(written));
        written += text.Length;
    }

    private async Task ReadAsync()
    {
        var buffer = ArrayPool<byte>.Shared.Rent(FirstBuffer);
        try
        {
            var length = 0;
            while (!_stop.IsCancellationRequested)
            {
                if (length == buffer.Length)
                {
                    var larger = ArrayPool<byte>.Shared.Rent(buffer.Length * 2);
                    buffer.AsSpan(0, length).CopyTo(larger);
                    ArrayPool<byte>.Shared.Return(buffer);
                    buffer = larger;
                }

                var received = await _socket.ReceiveAsync(buffer.AsMemory(length), _stop.Token);
                if (received.MessageType == WebSocketMessageType.Close)
                {
                    break;
                }

                length += received.Count;
                if (received.EndOfMessage)
                {
                    Receive(buffer.AsSpan(0, length));
                    length = 0;
                }
            }
        }
        catch (Exception failure) when (failure is WebSocketException or OperationCanceledException or ObjectDisposedException)
        {
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
            Close();
        }
    }

    private async Task WriteAsync()
    {
        try
        {
            while (await _outgoing.Reader.WaitToReadAsync(_stop.Token))
            {
                while (_outgoing.Reader.TryRead(out var message))
                {
                    await WriteAsync(message);
                }
            }
        }
        catch (Exception failure) when (failure is WebSocketException or OperationCanceledException or ObjectDisposedException)
        {
            Close();
        }
    }

    private async Task WriteAsync(Outgoing message)
    {
        try
        {
            await _socket.SendAsync(message.Buffer.AsMemory(0, message.Length), WebSocketMessageType.Text, endOfMessage: true, _stop.Token);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(message.Buffer);
        }
    }

    private sealed class Pending(DevToolsPage? page)
    {
        public DevToolsPage? Page { get; } = page;

        public TaskCompletionSource<JsonElement> Answer { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
