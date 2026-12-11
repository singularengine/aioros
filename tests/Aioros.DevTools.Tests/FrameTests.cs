using System.Buffers;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Aioros.DevTools.Pages;
using Aioros.DevTools.Protocol;

namespace Aioros.DevTools.Tests;

public sealed class FrameTests
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, .. Enumerable.Range(0, 30_000).Select(static i => (byte)(i * 7)), 0xFF, 0xD9];

    private static async Task<DevToolsPage> ScreencastingAsync(Wire wire, string session, IScreencastSink sink)
    {
        var page = wire.Connection.Attach(session);
        var started = page.StartScreencastAsync(new ScreencastOptions(400, 300), sink, Browsers.Cancel);
        wire.Answer(Assert.Single(wire.Written()));
        await started;
        return page;
    }

    private static string Method(JsonElement command) => command.GetProperty("method").GetString()!;

    [Fact]
    [Trait("AC", "DEVTOOLS-06")]
    public async Task AFrameIsAcknowledgedOnlyAfterTheConsumerTookItAsync()
    {
        await using var wire = Wire.Browser();
        bool? queuedWhileHeld = null;
        var frames = new Frames(held => queuedWhileHeld = held.Length > 0 && wire.Connection.Outgoing.TryPeek(out _));
        await ScreencastingAsync(wire, "S1", frames);

        wire.Send(Wire.Frame("S1", 7, Jpeg));

        Assert.False(queuedWhileHeld);
        var (jpeg, metadata) = Assert.Single(frames.Received);
        Assert.Equal(Jpeg, jpeg);
        Assert.Equal(new ScreencastMetadata(400, 300, 0, 1, 0, 0, 1765300000.5), metadata);
        var ack = Assert.Single(wire.Written());
        Assert.Equal("Page.screencastFrameAck", Method(ack));
        Assert.Equal(7, ack.GetProperty("params").GetProperty("sessionId").GetInt32());
        Assert.Equal("S1", ack.GetProperty("sessionId").GetString());
    }

    [Fact]
    [Trait("AC", "DEVTOOLS-07")]
    public async Task ReceivingAFrameAllocatesNothingAsync()
    {
        await using var wire = Wire.Browser();
        var sink = new Counting();
        await ScreencastingAsync(wire, "S1", sink);
        var message = Encoding.UTF8.GetBytes(Wire.Frame("S1", 1, Jpeg));
        Receive(wire.Connection, message);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1_000; i++)
        {
            Receive(wire.Connection, message);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(1_001, sink.Frames);
        Assert.Equal(0, allocated);
    }

    [Fact]
    [Trait("AC", "DEVTOOLS-08")]
    public async Task TheFrameRateFollowsTheTargetsStateAsync()
    {
        await using var wire = Wire.Browser();
        var page = wire.Connection.Attach("S1");
        var sent = new List<JsonElement>();

        async Task RateAsync(Func<Task> change)
        {
            var changing = change();
            while (!changing.IsCompleted)
            {
                await Task.WhenAny(wire.Connection.Outgoing.WaitToReadAsync(Browsers.Cancel).AsTask(), changing);
                foreach (var command in wire.Written())
                {
                    sent.Add(command);
                    wire.Answer(command);
                }
            }

            await changing;
        }

        await RateAsync(() => page.StartScreencastAsync(new ScreencastOptions(400, 300, 70), new Frames(), Browsers.Cancel));
        await RateAsync(() => page.SetRateAsync(ScreencastRate.Live, Browsers.Cancel));
        await RateAsync(() => page.SetRateAsync(ScreencastRate.Throttled, Browsers.Cancel));
        await RateAsync(() => page.SetRateAsync(ScreencastRate.Live, Browsers.Cancel));
        await RateAsync(() => page.SetRateAsync(ScreencastRate.Parked, Browsers.Cancel));
        await RateAsync(() => page.SetRateAsync(ScreencastRate.Parked, Browsers.Cancel));
        await RateAsync(() => page.SetRateAsync(ScreencastRate.Live, Browsers.Cancel));

        Assert.Equal(["Page.startScreencast", "Page.stopScreencast", "Page.startScreencast", "Page.stopScreencast", "Page.startScreencast", "Page.stopScreencast", "Page.startScreencast"], sent.Select(Method));
        Assert.Equal([1, 6, 1, 1], sent.Where(static command => Method(command) == "Page.startScreencast").Select(static command => command.GetProperty("params").GetProperty("everyNthFrame").GetInt32()));
        foreach (var start in sent.Where(static command => Method(command) == "Page.startScreencast").Select(static command => command.GetProperty("params")))
        {
            Assert.Equal(("jpeg", 70, 400, 300, 1), (start.GetProperty("format").GetString(), start.GetProperty("quality").GetInt32(), start.GetProperty("maxWidth").GetInt32(), start.GetProperty("maxHeight").GetInt32(), start.GetProperty("maxFramesInFlight").GetInt32()));
        }

        Assert.Equal(ScreencastRate.Live, page.Rate);
    }

    [Fact]
    [Trait("AC", "DEVTOOLS-12")]
    public async Task ADetachedSessionFailsWhatIsPendingAndTakesNoMoreFramesAsync()
    {
        await using var wire = Wire.Browser();
        var gone = new Frames();
        var other = new Frames();
        var detached = await ScreencastingAsync(wire, "A", gone);
        await ScreencastingAsync(wire, "B", other);
        var capture = detached.CaptureAsync(Browsers.Cancel);
        wire.Written();

        wire.Send("""{"method":"Target.detachedFromTarget","params":{"sessionId":"A","targetId":"T1"}}""");
        wire.Send(Wire.Frame("A", 3, Jpeg));
        wire.Send(Wire.Frame("B", 4, Jpeg));

        var failure = await Assert.ThrowsAsync<DevToolsException>(() => capture);
        Assert.Equal(DevToolsException.TargetGone, failure.Code);
        Assert.True(detached.Gone);
        Assert.Empty(gone.Received);
        Assert.Single(other.Received);
        var ack = Assert.Single(wire.Written());
        Assert.Equal(("B", 4), (ack.GetProperty("sessionId").GetString(), ack.GetProperty("params").GetProperty("sessionId").GetInt32()));
    }

    [Fact]
    [Trait("AC", "DEVTOOLS-13")]
    public async Task ABrowserThatGoesAwayFailsEverythingAsync()
    {
        var (client, server) = Duplex.Sockets();
        await using var connection = new DevToolsConnection(client, ownsPage: false);
        connection.Start();
        var buffer = new byte[4096];

        var pending = connection.SendAsync(null, "Browser.getVersion", null, Browsers.Cancel);
        var first = await server.ReceiveAsync(buffer, Browsers.Cancel);
        await server.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, Browsers.Cancel);

        var failure = await Assert.ThrowsAsync<DevToolsException>(() => pending);
        var later = await Assert.ThrowsAsync<DevToolsException>(() => connection.SendAsync(null, "Target.getTargets", null, Browsers.Cancel));
        await connection.DisposeAsync();
        var next = await server.ReceiveAsync(buffer, Browsers.Cancel);

        Assert.Contains("Browser.getVersion", Encoding.UTF8.GetString(buffer, 0, first.Count), StringComparison.Ordinal);
        Assert.Equal(DevToolsException.BrowserGone, failure.Code);
        Assert.Equal(DevToolsException.BrowserGone, later.Code);
        Assert.Equal(WebSocketMessageType.Close, next.MessageType);
    }

    [Fact]
    [Trait("AC", "DEVTOOLS-14")]
    public async Task ProtocolErrorsAndFailingConsumersDoNotStopTheConnectionAsync()
    {
        await using var wire = Wire.Browser();
        var throwing = true;
        var frames = new Frames(_ =>
        {
            if (throwing)
            {
                throwing = false;
                throw new InvalidOperationException("The consumer failed.");
            }
        });
        var page = await ScreencastingAsync(wire, "S1", frames);

        var refused = page.SendAsync("Nothing.here", null, Browsers.Cancel);
        var command = Assert.Single(wire.Written());
        wire.Send($$"""{"id":{{command.GetProperty("id").GetInt32()}},"error":{"code":-32601,"message":"'Nothing.here' wasn't found"},"sessionId":"S1"}""");
        wire.Send(Wire.Frame("S1", 1, Jpeg));
        wire.Send(Wire.Frame("S1", 2, Jpeg));

        var failure = await Assert.ThrowsAsync<DevToolsException>(() => refused);
        Assert.Equal(DevToolsException.ProtocolError, failure.Code);
        Assert.Contains("'Nothing.here' wasn't found", failure.Message, StringComparison.Ordinal);
        Assert.Single(frames.Received);
        Assert.Equal(1, page.FramesDropped);
        Assert.Equal([1, 2], wire.Written().Select(static ack => ack.GetProperty("params").GetProperty("sessionId").GetInt32()));
    }

    private static void Receive(DevToolsConnection connection, byte[] message)
    {
        connection.Receive(message);
        while (connection.Outgoing.TryRead(out var written))
        {
            ArrayPool<byte>.Shared.Return(written.Buffer);
        }
    }

    private sealed class Counting : IScreencastSink
    {
        public int Frames { get; private set; }

        public void Frame(ReadOnlySpan<byte> jpeg, ScreencastMetadata metadata) => Frames++;
    }
}
