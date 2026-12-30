using Aioros.Avalonia.Tests.Hosting;

namespace Aioros.Avalonia.Tests.Conformance;

public sealed class ConformanceCaseTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "LAYOUT-270")]
    public Task AnyControlsMinimumHeightHoldsItsBoxAsync() =>
        HoldsAsync("""{"control":"TextBlock","parent":"grid-auto","width":1600,"sets":["MinHeight=70"]}""");

    [Fact]
    [Trait("AC", "LAYOUT-271")]
    public Task BoundSizeLimitsHoldTheBoxAsTheModelGivesThemAsync() =>
        HoldsAsync("""{"control":"Button","parent":"stack-v","width":1600,"source":"bound","sets":["MaxHeight=24"]}""", """{"control":"Border","parent":"stack-left-max","width":1600,"content":"long","source":"bound","sets":["MinHeight=70"]}""");

    [Fact]
    [Trait("AC", "LAYOUT-272")]
    public Task APanelsMinimumWidthWinsOverItsWidthAsync() =>
        HoldsAsync("""{"control":"Grid","parent":"stack-v","width":1600,"content":"long","source":"style","sets":["Width=150","MinWidth=260"]}""");

    [Fact]
    [Trait("AC", "LAYOUT-273")]
    public Task AStretchedControlHeldBelowItsRowByItsMaximumHeightIsCenteredInItAsync() =>
        HoldsAsync("""{"control":"TextBlock","parent":"stack-h","width":1600,"content":"long","source":"theme","sets":["MaxHeight=24"]}""");

    [Fact]
    [Trait("AC", "LAYOUT-274")]
    public Task ADecoratorsPaddingInsetsItsChildAsync() =>
        HoldsAsync("""{"control":"Decorator","parent":"grid","width":1600,"content":"long","source":"theme","sets":["Padding=14,6"]}""", """{"control":"Decorator","parent":"stack-v","width":1600,"content":"long","source":"style","sets":["Padding=14,6"]}""");

    [Fact]
    [Trait("AC", "DESIGN-34")]
    public Task ACanvasShapesCarryTheirPlaceInADesignRenderAsync() =>
        HoldsAsync("""{"control":"Line","parent":"canvas","width":1600,"source":"bound"}""", """{"control":"Polygon","parent":"canvas","width":390,"source":"local"}""");

    private async Task HoldsAsync(params string[] cases)
    {
        var matrix = await Matrix.ShippedAsync();
        var tests = matrix.Written($"[{string.Join(',', cases.Select((c, i) => c.Insert(1, $"\"id\":\"case-{i}\",")))}]");

        var results = await ConformanceRun.RunAsync(fixture, tests, [], TestContext.Current.CancellationToken);

        Assert.All(results, r => Assert.True(r.Status == "pass", $"{r.Case.Summary}: {string.Join("; ", r.Failures)}\n{r.Case.Repro()}"));
    }
}
