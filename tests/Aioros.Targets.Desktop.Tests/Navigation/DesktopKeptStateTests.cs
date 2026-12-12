using Aioros.Pages;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Aioros.Targets.Desktop.Tests.Navigation;

public sealed class DesktopKeptStateTests(DesktopFixture fixture)
{
    [Fact]
    [Trait("AC", "DESKTOP-110")]
    public async Task TheDesktopIgnoresWebKeepAsync()
    {
        var touched = 0;
        var generated = Aioros.Generated.AiorosPages.All.Single(page => page.Route == "/tally");
        var page = generated with
        {
            Kept = [.. generated.Kept.Select(member => member with
            {
                Read = model =>
                {
                    Interlocked.Increment(ref touched);
                    return member.Read(model);
                },
                Write = (model, text) =>
                {
                    Interlocked.Increment(ref touched);
                    return member.Write(model, text);
                },
            })],
        };

        var shown = await fixture.OnUiAsync(async () =>
        {
            var (window, navigator) = DesktopFixture.Open(pages: [page]);
            await navigator.NavigateAsync("/tally");
            DesktopFixture.Settle(window);
            var model = Add(window).DataContext;
            DesktopViewCommandTests.Press(window, "Add", 0);
            DesktopViewCommandTests.Press(window, "Add", 0);
            DesktopFixture.Settle(window);
            var text = window.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text).FirstOrDefault(text => text?.StartsWith("Count", StringComparison.Ordinal) == true);
            var same = ReferenceEquals(model, Add(window).DataContext);
            window.Close();
            return (text, same);
        });

        Assert.Equal(["Count"], generated.Kept.Select(member => member.Path));
        Assert.Equal(("Count 2", true), shown);
        Assert.Equal(0, Volatile.Read(ref touched));
    }

    private static Button Add(Window window) => window.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, "Add"));
}
