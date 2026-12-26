using Aioros.Pages;

namespace Aioros.Targets.Desktop.Tests.Navigation;

public sealed class DesktopLayoutHostTests(DesktopFixture fixture)
{
    [Fact(Timeout = 60_000)]
    [Trait("AC", "DESKTOP-157")]
    public async Task ALayoutWithoutAnOutletStaysWhenTheWindowNavigatesAsync()
    {
        var made = 0;
        var layout = new LayoutDefinition("Pages/Hosting.axaml", _ => "layout " + ++made);
        PageDefinition[] pages =
        [
            new("/about", "Pages/about/Page.axaml", static _ => null, [layout]),
            new("/sending", "Pages/sending/Page.axaml", static _ => null, [layout]),
        ];

        var (first, second, same) = await fixture.OnUiAsync(async () =>
        {
            var (window, navigator) = DesktopFixture.Open(pages: pages);
            await navigator.NavigateAsync("/about", TestContext.Current.CancellationToken);
            var (shown, texts) = (window.Content, DesktopFixture.Texts(window).ToList());
            await navigator.NavigateAsync("/sending", TestContext.Current.CancellationToken);
            var result = (texts, DesktopFixture.Texts(window).ToList(), ReferenceEquals(shown, window.Content));
            window.Close();
            return result;
        });

        Assert.Equal(["Hosting", "layout 1"], first);
        Assert.Equal(["Hosting", "layout 2"], second);
        Assert.True(same);
    }
}
