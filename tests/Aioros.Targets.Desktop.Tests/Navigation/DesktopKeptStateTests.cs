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
        var snapshot = generated.Snapshot!;
        var page = generated with
        {
            Snapshot = snapshot with
            {
                Types = [.. snapshot.Types.Select(type => new SnapshotType
                {
                    Name = type.Name,
                    Kind = type.Kind,
                    Fields = type.Fields,
                    Create = type.Create,
                    Build = type.Build,
                    Fixed = type.Fixed,
                    Read = (model, parts) =>
                    {
                        Interlocked.Increment(ref touched);
                        type.Read(model, parts);
                    },
                    Fill = type.Fill is not { } fill ? null : (model, parts) =>
                    {
                        Interlocked.Increment(ref touched);
                        fill(model, parts);
                    },
                })],
            },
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

        Assert.Contains("Count", snapshot.Types.SelectMany(static type => type.Fields));
        Assert.Equal(("Count 2", true), shown);
        Assert.Equal(0, Volatile.Read(ref touched));
    }

    private static Button Add(Window window) => window.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, "Add"));
}
