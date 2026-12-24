using Aioros.Avalonia.Controls;
using Aioros.Avalonia.Hosting;
using Aioros.Pages;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.VisualTree;

namespace Aioros.Targets.Desktop.Tests.Navigation;

public sealed class OutletTransitionTests(DesktopFixture fixture)
{
    [Fact(Timeout = 60_000)]
    [Trait("AC", "DESKTOP-155")]
    public async Task NavigatingPlaysTheOutletsPageTransitionAsync()
    {
        var sliding = new[] { Page("/", "Pages/about/Page.axaml", "Pages/sliding/Layout.axaml"), Page("/place", "Pages/inline/Page.axaml", "Pages/sliding/Layout.axaml") };
        var plain = new[] { Page("/", "Pages/about/Page.axaml", "Pages/Layout.axaml"), Page("/place", "Pages/inline/Page.axaml", "Pages/Layout.axaml") };

        TestContext.Current.CancellationToken.ThrowIfCancellationRequested();
        var (shown, forward, back, hidden, still) = await fixture.OnUiAsync(async () =>
        {
            var (window, navigator) = DesktopFixture.Open(services: DesktopFixture.Navigation(), pages: sliding);
            await navigator.NavigateAsync("/");
            DesktopFixture.Settle(window);
            var outlet = PageComposer.OutletOf((Control)window.Content!)!;
            var recorded = (RecordedTransition)outlet.PageTransition!;
            var shown = recorded.Starts.Count;
            await navigator.NavigateAsync("/place");
            DesktopFixture.Settle(window);
            var forward = recorded.Starts.Single();
            recorded.Finish();
            DesktopFixture.Settle(window);
            var hidden = !recorded.Leaving!.IsVisible && recorded.Leaving.Source is null;
            await navigator.BackAsync();
            DesktopFixture.Settle(window);
            var back = recorded.Starts[^1];
            recorded.Finish();
            window.Close();

            var (other, otherNavigator) = DesktopFixture.Open(services: DesktopFixture.Navigation(), pages: plain);
            await otherNavigator.NavigateAsync("/");
            await otherNavigator.NavigateAsync("/place");
            DesktopFixture.Settle(other);
            var still = PageComposer.OutletOf((Control)other.Content!)!;
            var kept = !still.IsSet(global::Avalonia.Controls.Primitives.TemplatedControl.TemplateProperty) && !still.GetVisualDescendants().OfType<Image>().Any();
            other.Close();
            return (Shown: shown, Forward: forward, Back: back, Hidden: hidden, Kept: kept);
        });

        Assert.Equal(0, shown);
        Assert.True(forward.Forward);
        Assert.True(forward.Picture);
        Assert.True(forward.Visible);
        Assert.False(forward.Clicked);
        Assert.Equal(forward.Size, forward.Presented);
        Assert.Contains("Sentence", forward.Shown, StringComparison.Ordinal);
        Assert.True(hidden);
        Assert.False(back.Forward);
        Assert.Contains("About", back.Shown, StringComparison.Ordinal);
        Assert.True(still);
    }

    private static PageDefinition Page(string route, string source, string layout) => new(route, source, static _ => null, [new LayoutDefinition(layout, static _ => null)]);
}

public sealed class RecordedTransition : IPageTransition
{
    private TaskCompletionSource _ends = new();

    public List<(bool Picture, bool Visible, bool Clicked, Size Size, Size Presented, string Shown, bool Forward)> Starts { get; } = [];

    public Image? Leaving { get; private set; }

    public Task Start(Visual? from, Visual? to, bool forward, CancellationToken cancellationToken)
    {
        var presenter = (ContentPresenter)to!;
        var shown = string.Join(" ", presenter.GetVisualDescendants().OfType<TextBlock>().Select(static text => text.Name ?? text.Text));
        Leaving = from as Image;
        Starts.Add((Leaving?.Source is not null, from!.IsVisible, Leaving?.IsHitTestVisible ?? true, new Size(Leaving?.Width ?? 0, Leaving?.Height ?? 0), presenter.Bounds.Size, shown, forward));
        _ends = new TaskCompletionSource();
        return _ends.Task;
    }

    public void Finish() => _ends.TrySetResult();
}
