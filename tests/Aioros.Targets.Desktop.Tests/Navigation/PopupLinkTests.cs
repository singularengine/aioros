using Aioros.Pages;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace Aioros.Targets.Desktop.Tests.Navigation;

public sealed class PopupLinkTests(DesktopFixture fixture)
{
    [Fact(Timeout = 60_000)]
    [Trait("AC", "DESKTOP-156")]
    public async Task ALinkInsideAFlyoutNavigatesTheWindowAsync()
    {
        var bound = TestContext.Current.CancellationToken;
        PageDefinition[] pages = [DesktopFixture.Page("/flyout", "Pages/flyout/Page.axaml", static _ => null), DesktopFixture.Page("/about", "Pages/about/Page.axaml", static _ => null)];

        var shown = await fixture.OnUiAsync(async () =>
        {
            var (window, navigator) = DesktopFixture.Open(pages: pages);
            await navigator.NavigateAsync("/flyout");
            DesktopFixture.Click(window, "Places");
            DesktopFixture.Settle(window);
            var opener = window.GetVisualDescendants().OfType<Button>().First(button => button.Name == "Opener");
            var link = (Button)((Flyout)opener.Flyout!).Content!;
            var popup = TopLevel.GetTopLevel(link)!;
            var text = link.GetVisualDescendants().OfType<TextBlock>().First();
            var center = text.TranslatePoint(new Point(text.Bounds.Width / 2, text.Bounds.Height / 2), popup) ?? default;
            var navigated = DesktopFixture.NextNavigationAsync(navigator, bound);
            popup.MouseDown(center, MouseButton.Left);
            popup.MouseUp(center, MouseButton.Left);
            var path = await navigated;
            window.Close();
            return path;
        });

        Assert.Equal("/about", shown);
    }
}
