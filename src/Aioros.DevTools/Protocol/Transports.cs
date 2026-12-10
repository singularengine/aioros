using System.Buffers;
using System.IO.Pipelines;
using System.Net.WebSockets;

namespace Aioros.DevTools.Protocol;

/// <summary>Reads one whole message.</summary>
internal delegate void MessageHandler(ReadOnlySpan<byte> message);

/// <summary>How DevTools messages travel: one reader and one writer, each message whole.</summary>
internal interface IDevToolsTransport : IAsyncDisposable
{
    /// <summary>Hands every message to <paramref name="handler"/> until the other end closes or <paramref name="cancellationToken"/> fires.</summary>
    Task ReadAsync(MessageHandler handler, CancellationToken cancellationToken);

    Task WriteAsync(ReadOnlyMemory<byte> message, CancellationToken cancellationToken);

    /// <summary>Tells the other end nothing more is written.</summary>
    Task CloseOutputAsync();
}

/// <summary>Messages as WebSocket text messages.</summary>
internal sealed class SocketTransport(WebSocket socket) : IDevToolsTransport
{
    private const int FirstBuffer = 64 * 1024;

    public async Task ReadAsync(MessageHandler handler, CancellationToken cancellationToken)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(FirstBuffer);
        try
        {
            var length = 0;
            while (!cancellationToken.IsCancellationRequested)
            {
                if (length == buffer.Length)
                {
                    var larger = ArrayPool<byte>.Shared.Rent(buffer.Length * 2);
                    buffer.AsSpan(0, length).CopyTo(larger);
                    ArrayPool<byte>.Shared.Return(buffer);
                    buffer = larger;
                }

                var received = await socket.ReceiveAsync(buffer.AsMemory(length), cancellationToken);
                if (received.MessageType == WebSocketMessageType.Close)
                {
                    break;
                }

                length += received.Count;
                if (received.EndOfMessage)
                {
                    handler(buffer.AsSpan(0, length));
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
        }
    }

    public async Task WriteAsync(ReadOnlyMemory<byte> message, CancellationToken cancellationToken)
    {
        try
        {
            await socket.SendAsync(message, WebSocketMessageType.Text, endOfMessage: true, cancellationToken);
        }
        catch (WebSocketException failure)
        {
            throw new IOException(failure.Message, failure);
        }
    }

    public async Task CloseOutputAsync()
    {
        if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
        {
            try
            {
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
            }
            catch (WebSocketException)
            {
            }
        }
    }

    public ValueTask DisposeAsync()
    {
        socket.Dispose();
        return ValueTask.CompletedTask;
    }
}

/// <summary>
/// Messages over Chromium's <c>--remote-debugging-pipe</c>: JSON, each followed by a NUL byte, written to the browser's
/// descriptor 3 and read from its descriptor 4, as Playwright's <c>PipeTransport</c> frames them.
/// </summary>
internal sealed class PipeTransport(Stream input, Stream output) : IDevToolsTransport
{
    private static readonly byte[] End = [0];

    public async Task ReadAsync(MessageHandler handler, CancellationToken cancellationToken)
    {
        var reader = PipeReader.Create(input, new StreamPipeReaderOptions(leaveOpen: true));
        try
        {
            while (true)
            {
                var read = await reader.ReadAsync(cancellationToken);
                var buffer = read.Buffer;
                while (buffer.PositionOf((byte)0) is { } end)
                {
                    Deliver(buffer.Slice(0, end), handler);
                    buffer = buffer.Slice(buffer.GetPosition(1, end));
                }

                reader.AdvanceTo(buffer.Start, buffer.End);
                if (read.IsCompleted || read.IsCanceled)
                {
                    break;
                }
            }
        }
        catch (Exception failure) when (failure is IOException or OperationCanceledException or ObjectDisposedException)
        {
        }
        finally
        {
            await reader.CompleteAsync();
        }
    }

    public async Task WriteAsync(ReadOnlyMemory<byte> message, CancellationToken cancellationToken)
    {
        await output.WriteAsync(message, cancellationToken);
        await output.WriteAsync(End, cancellationToken);
        await output.FlushAsync(cancellationToken);
    }

    public Task CloseOutputAsync()
    {
        try
        {
            output.Dispose();
        }
        catch (IOException)
        {
        }

        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        await CloseOutputAsync();
        await input.DisposeAsync();
    }

    private static void Deliver(ReadOnlySequence<byte> message, MessageHandler handler)
    {
        if (message.IsSingleSegment)
        {
            handler(message.FirstSpan);
            return;
        }

        var length = (int)message.Length;
        var copy = ArrayPool<byte>.Shared.Rent(length);
        try
        {
            message.CopyTo(copy);
            handler(copy.AsSpan(0, length));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(copy);
        }
    }
}
