using System.Text.Json.Nodes;
using Aioros.Runtime.Design;
using Aioros.Targets.Desktop.Design;
using Aioros.Targets.Desktop.Hosting;
using Aioros.Targets.Desktop.Tests.Navigation;

namespace Aioros.Targets.Desktop.Tests.Design;

public sealed class RendererModeTests(DesktopFixture fixture)
{
    [Fact]
    [Trait("AC", "RENDERER-17")]
    public async Task ARendererAnnouncesItsPortAsync()
    {
        var cancellation = TestContext.Current.CancellationToken;
        await using var harness = new RendererHarness(fixture, [RendererHarness.Page("/a", "Pages/a/Page.axaml", _ => null)]);
        await harness.WriteAsync("Pages/a/Page.axaml", RendererHarness.Text("mode"));
        await using var output = new StringWriter();

        await using var channel = await RendererMode.StartAsync(harness.App, harness.Clock, "mode-token", 0, output, work => fixture.Host.InvokeAsync(work, cancellation), cancellation);
        var line = Assert.Single(output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries));
        await using var tool = await RendererClient.ConnectAsync(int.Parse(line[RendererMode.Listening.Length..].Split(':')[1], System.Globalization.CultureInfo.InvariantCulture), "mode-token", cancellation);
        var opened = await tool.SendAsync(new JsonObject { ["op"] = "open", ["view"] = "one", ["path"] = "/a", ["width"] = 100, ["height"] = 60 }, cancellation);

        Assert.Equal("Renderer listening on: 127.0.0.1:" + channel.Port, line.TrimEnd());
        Assert.True(opened["ok"]!.GetValue<bool>());
    }

    [Fact]
    [Trait("AC", "RENDERER-35")]
    public void TheRenderersWindowsRenderOnlyWhenAViewDraws()
    {
        var renderer = DesktopHost.HeadlessOptions(renderer: true);
        var app = DesktopHost.HeadlessOptions(renderer: false);

        Assert.Equal((1, false), (renderer.Fps, renderer.UseHeadlessDrawing));
        Assert.Equal((60, false), (app.Fps, app.UseHeadlessDrawing));
    }
}
