using System.Threading.Channels;
using Aioros.Targets.Desktop.Design;
using Aioros.Targets.Desktop.Tests.Navigation;

namespace Aioros.Targets.Desktop.Tests.Design;

public sealed class RendererCodeEditsTests(DesktopFixture fixture)
{
    [Fact]
    [Trait("AC", "RENDERER-29")]
    public async Task AnAppliedEditRedrawsEveryOpenViewAsync()
    {
        const string Source = "Pages/a/Page.axaml";
        var code = "before";
        var models = new List<Edited>();
        await using var harness = new RendererHarness(fixture, [RendererHarness.Page("/a", Source, _ =>
        {
            var model = new Edited(() => code);
            models.Add(model);
            return model;
        })]);
        await harness.WriteAsync(Source, RendererHarness.Head + " x:DataType=\"m:Edited\"><TextBlock Text=\"{Binding Title}\" /></UserControl>");
        var renderer = harness.Renderer;
        var windows = await fixture.OnUiAsync(async () =>
        {
            await renderer.OpenAsync(new ViewRequest("one", "/a", 200, 100));
            await renderer.OpenAsync(new ViewRequest("two", "/a", 200, 100));
            await renderer.OpenAsync(new ViewRequest("gone", "/a", 200, 100));
            renderer.Close("gone");
            return (One: renderer.WindowOf("one")!, Two: renderer.WindowOf("two")!);
        });
        var edits = Channel.CreateUnbounded<bool>();
        var redrawn = Channel.CreateUnbounded<int>();
        using var stop = new CancellationTokenSource();
        var ticks = harness.Ticks;
        var following = RendererCodeEdits.FollowAsync(edits.Reader, renderer, work => fixture.OnUiAsync(work), stop.Token, () => redrawn.Writer.TryWrite(harness.Ticks));

        code = "after";
        edits.Writer.TryWrite(true);
        var first = await redrawn.Reader.ReadAsync(TestContext.Current.CancellationToken);
        var afterFirst = await fixture.OnUiAsync(() => Task.FromResult((RendererHarness.Texts(renderer.WindowOf("one")!), RendererHarness.Texts(renderer.WindowOf("two")!), renderer.WindowOf("one"), renderer.WindowOf("two"))));
        code = "again";
        edits.Writer.TryWrite(true);
        await redrawn.Reader.ReadAsync(TestContext.Current.CancellationToken);
        var afterSecond = await fixture.OnUiAsync(() => Task.FromResult((RendererHarness.Texts(renderer.WindowOf("one")!), RendererHarness.Texts(renderer.WindowOf("two")!), renderer.Views)));
        await stop.CancelAsync();
        await following;
        edits.Writer.TryWrite(true);

        Assert.Equal(["after", "after"], afterFirst.Item1.Concat(afterFirst.Item2));
        Assert.Same(windows.One, afterFirst.Item3);
        Assert.Same(windows.Two, afterFirst.Item4);
        Assert.True(first > ticks);
        Assert.Equal(["again", "again"], afterSecond.Item1.Concat(afterSecond.Item2));
        Assert.Equal(["one", "two"], afterSecond.Views.Order());
        Assert.Equal(3, models.Count);
        Assert.False(redrawn.Reader.TryRead(out _));
        Assert.True(edits.Reader.TryPeek(out _));
    }

    [Fact]
    [Trait("AC", "RENDERER-30")]
    public async Task AnEditWhileViewsOpenAndCloseLeavesEachInItsPlaceAsync()
    {
        const string Source = "Pages/a/Page.axaml";
        var code = "before";
        var models = new List<Edited>();
        Task? reloading = null;
        NativeRenderer? live = null;
        var closeOnTick = false;
        await using var harness = new RendererHarness(fixture, [RendererHarness.Page("/a", Source, _ =>
        {
            var model = new Edited(() => code);
            models.Add(model);
            if (models.Count == 3)
            {
                code = "after";
                reloading = live!.ReloadAsync();
                closeOnTick = true;
            }

            return model;
        })]);
        await harness.WriteAsync(Source, RendererHarness.Head + " x:DataType=\"m:Edited\"><TextBlock Text=\"{Binding Title}\" /></UserControl>");
        var renderer = live = harness.Renderer;
        harness.OnTick = () =>
        {
            if (closeOnTick)
            {
                closeOnTick = false;
                renderer.Close("closing");
            }
        };

        var result = await fixture.OnUiAsync(async () =>
        {
            await renderer.OpenAsync(new ViewRequest("open", "/a", 200, 100));
            await renderer.OpenAsync(new ViewRequest("closing", "/a", 200, 100));
            var ring = renderer.RingOf("closing")!;
            var opened = await renderer.OpenAsync(new ViewRequest("loading", "/a", 200, 100));
            await reloading!;
            return (opened, ring, Open: RendererHarness.Texts(renderer.WindowOf("open")!), Loading: RendererHarness.Texts(renderer.WindowOf("loading")!), renderer.Views);
        });

        Assert.Equal(RendererAnswer.Ok, result.opened);
        Assert.Equal(["after"], result.Open);
        Assert.Equal(["after"], result.Loading);
        Assert.Equal(["loading", "open"], result.Views.Order());
        Assert.False(File.Exists(result.ring));
        Assert.Equal(3, models.Count);
    }
}

public sealed class Edited(Func<string> code)
{
    public string Title => code();
}
