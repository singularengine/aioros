using Aioros.Avalonia.Hosting;
using Aioros.Avalonia.Html;
using Aioros.Avalonia.Tests.Hosting;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class LiftingWorkTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "LAYOUT-312")]
    public async Task APanelWeighsLiftingItsChildrenOnceAsync()
    {
        var (few, many) = await fixture.Host.InvokeAsync(() => (Written(40), Written(160)), TestContext.Current.CancellationToken);

        Assert.DoesNotContain("z-index", few.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("z-index", many.Html, StringComparison.Ordinal);
        Assert.True(many.Allocated < few.Allocated * 8, $"{many.Allocated} B allocated to write 160 children, {few.Allocated} B to write 40");
    }

    private (long Allocated, string Html) Written(int children)
    {
        var body = $"""<StackPanel>{string.Concat(Enumerable.Repeat("""<Border Width="4" Height="4" Background="Red" />""", children))}</StackPanel>""";
        var (window, root) = PageWindows.Mount(() => PageComposer.Compose([() => fixture.Sources.Parse(ControlHarness.Xaml(body))], [null]), "light");
        try
        {
            PageWindows.Settle(window);
            Realization.Realize(window);
            _ = HtmlCompiler.CompileWithFields(window, root, [null], planning: false);
            var start = GC.GetAllocatedBytesForCurrentThread();
            var (page, _) = HtmlCompiler.CompileWithFields(window, root, [null], planning: false);
            return (GC.GetAllocatedBytesForCurrentThread() - start, EngineFixture.Body(page, [null]));
        }
        finally
        {
            PageWindows.Unmount(window, root);
        }
    }
}
