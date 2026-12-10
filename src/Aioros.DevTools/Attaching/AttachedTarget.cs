using System.Buffers;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Aioros.DevTools.Protocol;

namespace Aioros.DevTools.Attaching;

/// <summary>
/// Another process's connection to one target, relayed over the browser's connection: its commands, once
/// <see cref="AttachRules"/> allows them, go to the target's own session, and the answers and events of that session come
/// back without it, as the target's own socket would send them. It ends when either side closes.
/// </summary>
internal sealed class AttachedTarget : IRelay, IAsyncDisposable
{
    private readonly DevToolsConnection _browser;

    private readonly SocketTransport _client;

    private readonly Channel<Outgoing> _outgoing = Channel.CreateUnbounded<Outgoing>(new UnboundedChannelOptions { SingleReader = true });

    private readonly CancellationTokenSource _reading;

    public AttachedTarget(DevToolsConnection browser, WebSocket socket, string session, CancellationToken stop)
    {
        _browser = browser;
        _client = new SocketTransport(socket);
        _reading = CancellationTokenSource.CreateLinkedTokenSource(stop);
        Session = session;
        SessionUtf8 = Encoding.UTF8.GetBytes(session);
    }

    public string Session { get; }

    public byte[] SessionUtf8 { get; }

    /// <summary>Relays until the other process or the target goes, then detaches from the target.</summary>
    public async Task RunAsync()
    {
        _browser.Add(this);
        var writing = WriteAsync();
        await _client.ReadAsync(Received, _reading.Token);
        _browser.Remove(this);
        _outgoing.Writer.TryComplete();
        await writing;
        try
        {
            await _browser.SendAsync(null, "Target.detachFromTarget", json => json.WriteString("sessionId"u8, Session), CancellationToken.None);
        }
        catch (DevToolsException)
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        _reading.Dispose();
        await _client.DisposeAsync();
    }

    public void Answer(int id, ReadOnlySpan<byte> message) => Queue(Messages.Rewrite(message, id, null));

    public void Event(ReadOnlySpan<byte> message) => Queue(Messages.Rewrite(message, 0, null));

    public void Detached() => _outgoing.Writer.TryComplete();

    private void Received(ReadOnlySpan<byte> message)
    {
        var (id, refusal) = AttachRules.Check(message);
        if (refusal is not null)
        {
            Queue(Refused(id, refusal));
        }
        else if (!_browser.Forward(this, id, message))
        {
            Detached();
        }
    }

    private void Queue(Outgoing message)
    {
        if (!_outgoing.Writer.TryWrite(message))
        {
            ArrayPool<byte>.Shared.Return(message.Buffer);
        }
    }

    private async Task WriteAsync()
    {
        try
        {
            await foreach (var message in _outgoing.Reader.ReadAllAsync(_reading.Token))
            {
                try
                {
                    await _client.WriteAsync(message.Buffer.AsMemory(0, message.Length), _reading.Token);
                }
                finally
                {
                    ArrayPool<byte>.Shared.Return(message.Buffer);
                }
            }

            await _client.CloseOutputAsync();
        }
        catch (Exception failure) when (failure is IOException or OperationCanceledException or ObjectDisposedException)
        {
        }
        finally
        {
            await _reading.CancelAsync();
            while (_outgoing.Reader.TryRead(out var left))
            {
                ArrayPool<byte>.Shared.Return(left.Buffer);
            }
        }
    }

    private static Outgoing Refused(int id, string reason)
    {
        var buffer = new ArrayBufferWriter<byte>(128 + reason.Length);
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteNumber("id"u8, id);
            json.WriteStartObject("error"u8);
            json.WriteNumber("code"u8, -32000);
            json.WriteString("message"u8, reason);
            json.WriteEndObject();
            json.WriteEndObject();
        }

        var bytes = ArrayPool<byte>.Shared.Rent(buffer.WrittenCount);
        buffer.WrittenSpan.CopyTo(bytes);
        return new Outgoing(bytes, buffer.WrittenCount);
    }
}
