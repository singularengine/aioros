using Aioros.Avalonia.Hosting;
using Aioros.Avalonia.Tests.Controls;
using Aioros.Avalonia.Tests.Models;
using Aioros.Targets.Ssr.Pages;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed class PlanMissReportTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ENGINE-554")]
    public async Task EveryMissOfAPageIsReportedAtOnceAsync()
    {
        const string Body = """
            <StackPanel>
              <Border Height="4" BorderThickness="{Binding Gap}" />
              <TextBlock Text="x" Tag="{Binding Mode}" />
              <TextBlock Text="{Binding Text}" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body, Tile.On);
        var outcome = new WarmupOutcome("/misses", [], "not reusable: " + page.Failure) { Unplanned = true, At = page.FailureAt, Failures = page.Failures };
        var report = PrecompileReport.Of([outcome], []);

        Assert.False(page.Reusable);
        Assert.Equal(2, page.Failures.Length);
        Assert.Contains("Border.BorderThickness is bound", page.Failures[0].Reason, StringComparison.Ordinal);
        Assert.Contains("TextBlock.Tag is bound", page.Failures[1].Reason, StringComparison.Ordinal);
        Assert.All(page.Failures, failure => Assert.NotNull(failure.At));
        Assert.Equal(page.FailureAt, page.Failures[0].At);
        Assert.Equal(2, report.Errors.Length);
        Assert.Contains(report.Errors, error => error.Contains("error AIOROS010: /misses: not reusable: Border.BorderThickness", StringComparison.Ordinal));
        Assert.Contains(report.Errors, error => error.Contains("error AIOROS010: /misses: " + page.Failures[1], StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "ENGINE-555")]
    public void ASelfCheckFailureNamesTheElementAndWhatOfItDiffers()
    {
        const string Head = "<div class=\"c k1\"><span class=\"t\">";
        var text = RenderDifferences.Describe(Head + "One</span></div>", Head + "Two</span></div>", Head.Length, string.Empty, string.Empty);
        var style = RenderDifferences.Describe("<div class=\"c\" style=\"opacity:1;z-index:2\"></div>", "<div class=\"c\" style=\"opacity:1;z-index:1\"></div>", 41, string.Empty, string.Empty);
        var classes = RenderDifferences.Describe("<div class=\"c ka\"></div>", "<div class=\"c kb\"></div>", 15, ".ka{width:4px;background:#ff0000;}\n", ".kb{width:4px;background:#00ff00;}\n");
        var attribute = RenderDifferences.Describe("<path d=\"M0 0L10 0Z\"/>", "<path d=\"M0 0L10 10Z\"/>", 16, string.Empty, string.Empty);

        Assert.Equal("the content of a <span class=\"t\">", text);
        Assert.Equal("\"z-index\" in the inline style of a <div class=\"c\">", style);
        Assert.StartsWith("the class of a <div class=\"c ka\">: \"background\" differs (Avalonia's .ka{width:4px;background:#ff0000}, the plan's .kb{", classes, StringComparison.Ordinal);
        Assert.Equal("the d attribute of a <path>", attribute);
    }
}
