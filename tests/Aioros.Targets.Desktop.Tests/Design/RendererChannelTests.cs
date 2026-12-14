using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using Aioros.Runtime.Design;
using Aioros.Targets.Desktop.Design;
using Aioros.Targets.Desktop.Tests.Navigation;

namespace Aioros.Targets.Desktop.Tests.Design;

public sealed class RendererChannelTests(DesktopFixture fixture)
{
    private const string Token = "renderer-token";

    private Task<RendererChannel> StartAsync(RendererHarness harness) =>
        RendererChannel.StartAsync(harness.Renderer, Token, 0, work => fixture.Host.InvokeAsync(work, TestContext.Current.CancellationToken), TestContext.Current.CancellationToken);

    private static JsonObject Open(int id, string view) => new() { ["id"] = id, ["op"] = "open", ["view"] = view, ["path"] = "/a", ["width"] = 120, ["height"] = 80 };

    [Fact]
    [Trait("AC", "RENDERER-15")]
    public async Task TheChannelAnswersOnlyTheToolsTokenAsync()
    {
        var cancellation = TestContext.Current.CancellationToken;
        await using var harness = new RendererHarness(fixture, [RendererHarness.Page("/a", "Pages/a/Page.axaml", _ => null)]);
        await harness.WriteAsync("Pages/a/Page.axaml", RendererHarness.Text("channel"));
        await using var channel = await StartAsync(harness);

        await using var stranger = await RendererClient.ConnectAsync(channel.Port, "wrong", cancellation);
        await using var tool = await RendererClient.ConnectAsync(channel.Port, Token, cancellation);
        var opened = await tool.SendAsync(Open(1, "one"), cancellation);
        var frame = await tool.Events.ReadAsync(cancellation);
        using var reader = FrameRingReader.Open(opened["ring"]!.GetValue<string>());
        var read = reader.Read(new byte[120 * 4 * 80], out var info);

        Assert.Equal(("token-refused", (string?)null), (stranger.Refusal, tool.Refusal));
        Assert.Equal((1, true), (opened["id"]!.GetValue<int>(), opened["ok"]!.GetValue<bool>()));
        Assert.Equal(("frame", "one"), (frame["event"]!.GetValue<string>(), frame["view"]!.GetValue<string>()));
        Assert.Equal((FrameRead.Read, frame["sequence"]!.GetValue<long>(), 120, 80), (read, info.Sequence, info.Width, info.Height));
        Assert.Equal(["one"], await fixture.Host.InvokeAsync(() => harness.Renderer.Views.ToList(), cancellation));
    }

    [Fact]
    [Trait("AC", "RENDERER-31")]
    public async Task AClientThatDoesNotPresentItsTokenInTimeOrInAShortLineIsDisconnectedAsync()
    {
        var cancellation = TestContext.Current.CancellationToken;
        await using var harness = new RendererHarness(fixture, [RendererHarness.Page("/a", "Pages/a/Page.axaml", _ => null)]);
        await harness.WriteAsync("Pages/a/Page.axaml", RendererHarness.Text("channel"));
        var clock = new TimerClock();
        await using var channel = await RendererChannel.StartAsync(harness.Renderer, Token, 0, work => fixture.Host.InvokeAsync(work, cancellation), cancellation, clock);

        using var padded = new TcpClient();
        await padded.ConnectAsync(IPAddress.Loopback, channel.Port, cancellation);
        using var paddedReader = new StreamReader(padded.GetStream(), Encoding.UTF8);
        var line = "{\"token\":\"" + Token + "\"" + new string(' ', 5000) + "}\n";
        await padded.GetStream().WriteAsync(Encoding.UTF8.GetBytes(line), cancellation);
        Assert.Equal("{\"refused\":\"token-refused\"}", await paddedReader.ReadLineAsync(cancellation));
        Assert.Null(await paddedReader.ReadLineAsync(cancellation));
        var paddedBudget = await clock.Timers.Reader.ReadAsync(cancellation);

        using var silent = new TcpClient();
        await silent.ConnectAsync(IPAddress.Loopback, channel.Port, cancellation);
        using var silentReader = new StreamReader(silent.GetStream(), Encoding.UTF8);
        var budget = await clock.Timers.Reader.ReadAsync(cancellation);
        clock.Advance(budget);
        var silentAnswer = await silentReader.ReadLineAsync(cancellation);
        var silentEnd = await silentReader.ReadLineAsync(cancellation);

        await using var tool = await RendererClient.ConnectAsync(channel.Port, Token, cancellation);
        var opened = await tool.SendAsync(Open(1, "one"), cancellation);

        Assert.Equal((TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(10)), (paddedBudget, budget));
        Assert.Equal(("{\"refused\":\"token-refused\"}", (string?)null), (silentAnswer, silentEnd));
        Assert.True(opened["ok"]!.GetValue<bool>());
        Assert.Equal(1, await ConnectionsAsync(channel));
    }

    private sealed class TimerClock : TimeProvider
    {
        private readonly Microsoft.Extensions.Time.Testing.FakeTimeProvider _time = new();

        public Channel<TimeSpan> Timers { get; } = Channel.CreateUnbounded<TimeSpan>();

        public override long TimestampFrequency => _time.TimestampFrequency;

        public void Advance(TimeSpan delta) => _time.Advance(delta);

        public override DateTimeOffset GetUtcNow() => _time.GetUtcNow();

        public override long GetTimestamp() => _time.GetTimestamp();

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = _time.CreateTimer(callback, state, dueTime, period);
            Timers.Writer.TryWrite(dueTime);
            return timer;
        }
    }

    [Fact]
    [Trait("AC", "RENDERER-16")]
    public async Task AToolThatDisconnectsLeavesNothingOpenAsync()
    {
        var cancellation = TestContext.Current.CancellationToken;
        await using var harness = new RendererHarness(fixture, [RendererHarness.Page("/a", "Pages/a/Page.axaml", _ => null)]);
        await harness.WriteAsync("Pages/a/Page.axaml", RendererHarness.Text("channel"));
        await using var channel = await StartAsync(harness);
        var released = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        channel.Released += (_, closed) => released.TrySetResult(closed);

        var tool = await RendererClient.ConnectAsync(channel.Port, Token, cancellation);
        var rings = new List<string>();
        foreach (var (id, view) in new[] { (1, "one"), (2, "two") })
        {
            rings.Add((await tool.SendAsync(Open(id, view), cancellation))["ring"]!.GetValue<string>());
        }

        await tool.DisposeAsync();
        var closed = await released.Task.WaitAsync(cancellation);

        Assert.Equal(2, closed);
        Assert.Empty(await fixture.Host.InvokeAsync(() => harness.Renderer.Views.ToList(), cancellation));
        Assert.All(rings, static ring => Assert.False(File.Exists(ring)));
    }

    private sealed class Lifetime
    {
        private readonly Channel<Action> _posted = Channel.CreateUnbounded<Action>();

        public int Shutdowns { get; private set; }

        public Lifetime(RendererChannel channel) => RendererLifetime.ShutDownWhenIdle(channel, work => _posted.Writer.TryWrite(work), () => Shutdowns++);

        public int Pending => _posted.Reader.Count;

        public async Task RunPostedAsync(DesktopFixture fixture)
        {
            while (_posted.Reader.TryRead(out var work))
            {
                await fixture.Host.InvokeAsync(() => Task.FromResult(Run(work)), TestContext.Current.CancellationToken);
            }

            static bool Run(Action work)
            {
                work();
                return true;
            }
        }

        public Task<Action> NextAsync() => _posted.Reader.ReadAsync(TestContext.Current.CancellationToken).AsTask();
    }

    private static Task<int> ReleasedAsync(RendererChannel channel)
    {
        var released = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        void Once(object? sender, int closed)
        {
            channel.Released -= Once;
            released.TrySetResult(closed);
        }

        channel.Released += Once;
        return released.Task.WaitAsync(TestContext.Current.CancellationToken);
    }

    private Task<int> ConnectionsAsync(RendererChannel channel) => fixture.Host.InvokeAsync(() => Task.FromResult(channel.Connections), TestContext.Current.CancellationToken);

    [Fact]
    [Trait("AC", "RENDERER-25")]
    public async Task AToolThatDisconnectsDuringAnOpenLeavesTheOthersServedAsync()
    {
        var cancellation = TestContext.Current.CancellationToken;
        await using var harness = new RendererHarness(fixture, [RendererHarness.Page("/a", "Pages/a/Page.axaml", _ => null)]);
        await harness.WriteAsync("Pages/a/Page.axaml", RendererHarness.Text("channel"));
        await using var channel = await StartAsync(harness);
        var lifetime = new Lifetime(channel);
        await using var other = await RendererClient.ConnectAsync(channel.Port, Token, cancellation);

        var released = ReleasedAsync(channel);
        using (var leaving = new TcpClient())
        {
            await leaving.ConnectAsync(IPAddress.Loopback, channel.Port, cancellation);
            var stream = leaving.GetStream();
            using var reader = new StreamReader(stream, Encoding.UTF8);
            await stream.WriteAsync(Encoding.UTF8.GetBytes(new JsonObject { ["token"] = Token }.ToJsonString() + "\n"), cancellation);
            Assert.NotNull(JsonNode.Parse((await reader.ReadLineAsync(cancellation))!)?["ready"]);
            await stream.WriteAsync(Encoding.UTF8.GetBytes(Open(1, "leaving").ToJsonString() + "\n"), cancellation);
        }

        var closed = await released;
        var views = await fixture.Host.InvokeAsync(() => harness.Renderer.Views.ToList(), cancellation);
        var connections = await ConnectionsAsync(channel);
        var opened = await other.SendAsync(Open(2, "staying"), cancellation);
        var frame = await other.Events.ReadAsync(cancellation);

        Assert.Equal(1, closed);
        Assert.Empty(views);
        Assert.Equal((1, 0), (connections, lifetime.Pending));
        Assert.True(opened["ok"]!.GetValue<bool>());
        Assert.Equal("staying", frame["view"]!.GetValue<string>());
    }

    [Fact]
    [Trait("AC", "RENDERER-26")]
    public async Task TheRendererStaysUpUntilItsLastToolDisconnectsAsync()
    {
        var cancellation = TestContext.Current.CancellationToken;
        await using var harness = new RendererHarness(fixture, [RendererHarness.Page("/a", "Pages/a/Page.axaml", _ => null)]);
        await harness.WriteAsync("Pages/a/Page.axaml", RendererHarness.Text("channel"));
        await using var channel = await StartAsync(harness);
        var lifetime = new Lifetime(channel);
        var first = await RendererClient.ConnectAsync(channel.Port, Token, cancellation);
        var second = await RendererClient.ConnectAsync(channel.Port, Token, cancellation);
        await second.SendAsync(Open(1, "second"), cancellation);

        var released = ReleasedAsync(channel);
        await first.DisposeAsync();
        await released;
        await lifetime.RunPostedAsync(fixture);
        var afterFirst = (lifetime.Shutdowns, Views: await fixture.Host.InvokeAsync(() => harness.Renderer.Views.ToList(), cancellation));

        released = ReleasedAsync(channel);
        await second.DisposeAsync();
        await released;
        await lifetime.RunPostedAsync(fixture);

        Assert.Equal(0, afterFirst.Shutdowns);
        Assert.Equal(["second"], afterFirst.Views);
        Assert.Equal(1, lifetime.Shutdowns);
    }

    [Fact]
    [Trait("AC", "RENDERER-27")]
    public async Task AToolAsksTheRendererToShutDownAsync()
    {
        var cancellation = TestContext.Current.CancellationToken;
        await using var harness = new RendererHarness(fixture, [RendererHarness.Page("/a", "Pages/a/Page.axaml", _ => null)]);
        await harness.WriteAsync("Pages/a/Page.axaml", RendererHarness.Text("channel"));
        await using var channel = await StartAsync(harness);
        var lifetime = new Lifetime(channel);
        await using var asking = await RendererClient.ConnectAsync(channel.Port, Token, cancellation);
        await using var other = await RendererClient.ConnectAsync(channel.Port, Token, cancellation);

        var answer = await asking.SendAsync(new JsonObject { ["id"] = 1, ["op"] = "shutdown" }, cancellation);
        var posted = await lifetime.NextAsync();
        await fixture.Host.InvokeAsync(() =>
        {
            posted();
            return Task.FromResult(true);
        }, cancellation);

        Assert.True(answer["ok"]!.GetValue<bool>());
        Assert.Equal(2, await ConnectionsAsync(channel));
        Assert.Equal(1, lifetime.Shutdowns);
    }

    [Fact]
    [Trait("AC", "RENDERER-28")]
    public async Task AToolAdmittedWhileTheLastOneClosesKeepsTheRendererUpAsync()
    {
        var cancellation = TestContext.Current.CancellationToken;
        await using var harness = new RendererHarness(fixture, [RendererHarness.Page("/a", "Pages/a/Page.axaml", _ => null)]);
        await harness.WriteAsync("Pages/a/Page.axaml", RendererHarness.Text("channel"));
        await using var channel = await StartAsync(harness);
        var lifetime = new Lifetime(channel);
        var last = await RendererClient.ConnectAsync(channel.Port, Token, cancellation);

        var released = ReleasedAsync(channel);
        await last.DisposeAsync();
        await released;
        var pending = lifetime.Pending;
        var arriving = await RendererClient.ConnectAsync(channel.Port, Token, cancellation);
        await lifetime.RunPostedAsync(fixture);
        var whileArrived = lifetime.Shutdowns;

        released = ReleasedAsync(channel);
        await arriving.DisposeAsync();
        await released;
        await lifetime.RunPostedAsync(fixture);

        Assert.Equal((1, 0), (pending, whileArrived));
        Assert.Equal(1, lifetime.Shutdowns);
    }
}
