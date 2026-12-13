using System.Buffers;
using System.Buffers.Text;
using System.Collections.Immutable;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Aioros.DevTools.Pages;

namespace Aioros.DevTools.Protocol;

/// <summary>
/// What a connection hands the answers and events of another process's session to: <see cref="Answer"/> for a command it
/// forwarded, <see cref="Event"/> for its session's events, and <see cref="Detached"/> once the session or the connection ended.
/// </summary>
internal interface IRelay
{
    string Session { get; }

    byte[] SessionUtf8 { get; }

    void Answer(int id, ReadOnlySpan<byte> message);

    void Event(ReadOnlySpan<byte> message);

    void Detached();
}

/// <summary>A message waiting to be written: a pooled buffer and its length, returned to the pool once written.</summary>
internal readonly record struct Outgoing(byte[] Buffer, int Length);

/// <summary>
/// One DevTools socket: a browser's (whose pages are flattened sessions) or a page's own. One loop reads every message and
/// one loop writes, so the socket has one reader and one writer; commands wait on their answers, which the reading loop
/// completes, and events reach the page whose session they name.
/// </summary>
internal sealed class DevToolsConnection : IAsyncDisposable
{
    private readonly IDevToolsTransport _transport;

    private readonly bool _ownsPage;

    private readonly Channel<Outgoing> _outgoing = Channel.CreateUnbounded<Outgoing>(new UnboundedChannelOptions { SingleReader = true });

    private readonly CancellationTokenSource _stop = new();

    private ImmutableDictionary<int, Pending> _pending = ImmutableDictionary<int, Pending>.Empty;

    private ImmutableArray<DevToolsPage> _pages = [];

    private ImmutableArray<IRelay> _relays = [];

    private ImmutableDictionary<int, (IRelay Relay, int Id)> _forwarded = ImmutableDictionary<int, (IRelay Relay, int Id)>.Empty;

    private int _next;

    private int _closed;

    private int _attachesEveryTarget;

    private int _disposed;

    private Task _loops = Task.CompletedTask;

    public DevToolsConnection(WebSocket socket, bool ownsPage)
        : this(new SocketTransport(socket), ownsPage)
    {
    }

    public DevToolsConnection(IDevToolsTransport transport, bool ownsPage)
    {
        _transport = transport;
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
        socket.Options.CollectHttpResponseDetails = true;
        try
        {
            await socket.ConnectAsync(endpoint, cancellationToken);
        }
        catch (WebSocketException failure)
        {
            var refused = socket.HttpStatusCode == HttpStatusCode.Forbidden;
            socket.Dispose();
            if (refused)
            {
                throw new DevToolsException(DevToolsException.TokenRefused, $"The DevTools endpoint {endpoint.GetLeftPart(UriPartial.Path)} refused the connection: its token is missing or wrong.");
            }

            throw new DevToolsException(ownsPage ? DevToolsException.TargetGone : DevToolsException.BrowserGone, $"Nothing answers the DevTools endpoint {endpoint}: {failure.Message}");
        }

        var connection = new DevToolsConnection(socket, ownsPage);
        connection.Start();
        return connection;
    }

    public void Start() => _loops = Task.WhenAll(Task.Run(ReadAsync, CancellationToken.None), Task.Run(WriteAsync, CancellationToken.None));

    /// <summary>The page of a flattened session on this socket.</summary>
    public DevToolsPage Attach(string? session, DevToolsPage? owner = null, string? target = null, string? context = null)
    {
        var page = new DevToolsPage(this, session, owner, target, context);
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
            if (ImmutableInterlocked.TryRemove(ref _forwarded, envelope.Id, out var forwarded))
            {
                forwarded.Relay.Answer(forwarded.Id, message);
                return;
            }

            Answer(envelope);
            return;
        }

        if (!_relays.IsEmpty && RelayOf(envelope.Session) is { } relay)
        {
            relay.Event(message);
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

    /// <summary>Hands <paramref name="relay"/> the answers to what it forwards and the events of its session, until it is removed or detached.</summary>
    public void Add(IRelay relay)
    {
        ImmutableInterlocked.Update(ref _relays, static (relays, added) => relays.Add(added), relay);
        if (Closed)
        {
            Remove(relay);
            relay.Detached();
        }
    }

    /// <summary>Stops handing <paramref name="relay"/> anything.</summary>
    public void Remove(IRelay relay)
    {
        ImmutableInterlocked.Update(ref _relays, static (relays, removed) => relays.Remove(removed), relay);
        foreach (var (id, forwarded) in _forwarded)
        {
            if (forwarded.Relay == relay)
            {
                ImmutableInterlocked.TryRemove(ref _forwarded, id, out _);
            }
        }
    }

    /// <summary>Writes <paramref name="message"/>, a command <paramref name="relay"/> received as <paramref name="id"/>, on the relay's session under an id of this connection.</summary>
    public bool Forward(IRelay relay, int id, ReadOnlySpan<byte> message)
    {
        var own = Interlocked.Increment(ref _next);
        ImmutableInterlocked.TryAdd(ref _forwarded, own, (relay, id));
        var rewritten = Messages.Rewrite(message, own, relay.Session);
        if (!_outgoing.Writer.TryWrite(rewritten))
        {
            ArrayPool<byte>.Shared.Return(rewritten.Buffer);
            ImmutableInterlocked.TryRemove(ref _forwarded, own, out _);
            return false;
        }

        return true;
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

    /// <summary>Queues <paramref name="method"/> on <paramref name="page"/>'s session without waiting: its answer is dropped.</summary>
    public void Post(DevToolsPage page, string method, Action<Utf8JsonWriter> parameters) => Post(page.Session, method, parameters);

    /// <summary>Queues <paramref name="method"/> on <paramref name="session"/>, the browser's when none, without waiting: its answer is dropped.</summary>
    public void Post(string? session, string method, Action<Utf8JsonWriter>? parameters)
    {
        var command = Command(Interlocked.Increment(ref _next), method, session, parameters);
        if (!_outgoing.Writer.TryWrite(command))
        {
            ArrayPool<byte>.Shared.Return(command.Buffer);
        }
    }

    /// <summary>
    /// Attaches, once per connection and again after a failure, every target the browser starts, each paused until <see cref="StartedTargets"/>
    /// resumes it, so a restricted page's popups and service workers are restricted before their first request.
    /// </summary>
    public async Task AttachEveryTargetAsync(CancellationToken cancellationToken)
    {
        if (Volatile.Read(ref _attachesEveryTarget) == 0)
        {
            await SendAsync(null, "Target.setAutoAttach", DevToolsPage.AutoAttach, cancellationToken);
            Volatile.Write(ref _attachesEveryTarget, 1);
        }
    }

    /// <summary>The page of <paramref name="target"/> on this connection, when it drives one.</summary>
    public DevToolsPage? PageOfTarget(string? target) => target is null ? null : _pages.FirstOrDefault(page => page.Target == target);

    /// <summary>A restricted page of <paramref name="context"/> on this connection, whose allowed origins its service workers keep.</summary>
    public DevToolsPage? RestrictedIn(string? context) => context is null ? null : _pages.FirstOrDefault(page => page.Owner == page && page.Context == context && page.Restricted);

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

        foreach (var relay in ImmutableInterlocked.InterlockedExchange(ref _relays, []))
        {
            relay.Detached();
        }

        Interlocked.Exchange(ref _forwarded, ImmutableDictionary<int, (IRelay Relay, int Id)>.Empty);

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
        await _transport.CloseOutputAsync();

        try
        {
            await _loops;
        }
        catch (OperationCanceledException)
        {
        }

        await _transport.DisposeAsync();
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
            var session = detached.RootElement.TryGetProperty("sessionId", out var named) ? Encoding.UTF8.GetBytes(named.GetString() ?? string.Empty) : [];
            if (PageOf(session) is { } page)
            {
                page.Lose();
            }

            if (RelayOf(session) is { } relay)
            {
                Remove(relay);
                relay.Detached();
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
        else if (envelope.Method.SequenceEqual("Fetch.requestPaused"u8))
        {
            PageOf(envelope.Session)?.OnRequestPaused(envelope.Params);
        }
        else if (envelope.Method.SequenceEqual("Target.attachedToTarget"u8))
        {
            StartedTargets.Attached(this, PageOf(envelope.Session), envelope.Params);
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

    private IRelay? RelayOf(ReadOnlySpan<byte> session)
    {
        foreach (var relay in _relays)
        {
            if (relay.SessionUtf8.AsSpan().SequenceEqual(session))
            {
                return relay;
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
        try
        {
            await _transport.ReadAsync(Receive, _stop.Token);
        }
        finally
        {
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
        catch (Exception failure) when (failure is IOException or OperationCanceledException or ObjectDisposedException)
        {
            Close();
        }
    }

    private async Task WriteAsync(Outgoing message)
    {
        try
        {
            await _transport.WriteAsync(message.Buffer.AsMemory(0, message.Length), _stop.Token);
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
