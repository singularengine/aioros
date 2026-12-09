using System.Text.Json.Nodes;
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
        await stranger.Closed.WaitAsync(cancellation);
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
}
