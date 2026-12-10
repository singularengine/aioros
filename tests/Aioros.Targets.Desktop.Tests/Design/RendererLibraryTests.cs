using Aioros.Runtime.Design;
using Aioros.Targets.Desktop.Design;
using Aioros.Targets.Desktop.Tests.Navigation;
using Avalonia.VisualTree;

namespace Aioros.Targets.Desktop.Tests.Design;

public sealed class RendererLibraryTests(DesktopFixture fixture)
{
    private const string Source = "../Library/Panel.axaml";

    private static string Control(string text) =>
        "<UserControl xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"\n" +
        "             x:Class=\"Aioros.Markup.Library.Panel\">\n" +
        "  <TextBlock x:Name=\"Caption\" Text=\"" + text + "\" />\n</UserControl>";

    private const string Placing = "<UserControl xmlns=\"https://github.com/avaloniaui\" xmlns:l=\"using:Aioros.Markup.Library\"><StackPanel><l:Panel /><l:Panel /></StackPanel></UserControl>";

    [Fact]
    [Trait("AC", "RENDERER-32")]
    public async Task APushedLibraryControlIsShownInEveryOpenViewAsync()
    {
        await using var harness = new RendererHarness(fixture, [RendererHarness.Page("/a", "Pages/a/Page.axaml", _ => null)]);
        await harness.WriteAsync("Pages/a/Page.axaml", Placing);

        var result = await fixture.OnUiAsync(async () =>
        {
            var renderer = harness.Renderer;
            await renderer.OpenAsync(new ViewRequest("one", "/a", 300, 200));
            await renderer.OpenAsync(new ViewRequest("two", "/a", 300, 200));
            var shown = await renderer.ShowAsync(Source, Control("panel pushed"));
            await renderer.OpenAsync(new ViewRequest("three", "/a", 300, 200));
            var afterShow = renderer.Views.Order(StringComparer.Ordinal).Select(view => RendererHarness.Texts(renderer.WindowOf(view)!)).ToList();
            var broken = await renderer.ShowAsync(Source, Control("panel broken").Replace(" />\n</UserControl>", ">\n", StringComparison.Ordinal));
            var afterBroken = RendererHarness.Texts(renderer.WindowOf("one")!);
            var panels = renderer.WindowOf("one")!.GetVisualDescendants().OfType<Aioros.Markup.Library.Panel>().Select(static panel => panel.Named?.Text).ToList();
            return (shown, afterShow, broken, afterBroken, panels);
        });

        Assert.Equal(RendererAnswer.Ok, result.shown);
        Assert.All(result.afterShow, texts => Assert.Equal(["panel pushed", "panel pushed"], texts));
        Assert.Equal(3, result.afterShow.Count);
        Assert.Null(result.broken.Refusal);
        Assert.NotNull(result.broken.Message);
        Assert.Equal((4, 1), (result.broken.Line, result.broken.Column));
        Assert.Equal(["panel pushed", "panel pushed"], result.afterBroken);
        Assert.Equal(["panel pushed", "panel pushed"], result.panels);
    }
}
