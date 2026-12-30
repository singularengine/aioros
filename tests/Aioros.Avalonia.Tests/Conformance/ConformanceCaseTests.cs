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

    [Fact]
    [Trait("AC", "LAYOUT-275")]
    public Task AnAlignedControlTallerThanItsCellIsHeldToTheCellAsync() =>
        HoldsAsync(
            """{"control":"StackPanel","parent":"<Panel>{child}</Panel>","width":390,"height":300,"xaml":"<StackPanel {a} Orientation=\"Horizontal\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\" Margin=\"0,100,0,0\"><Grid Width=\"100\" Height=\"100\"><StackPanel VerticalAlignment=\"Center\"><TextBlock Height=\"50\" Text=\"A1\" /><TextBlock Height=\"50\" Text=\"A2\" /><TextBlock Height=\"50\" Text=\"A3\" /></StackPanel></Grid></StackPanel>"}""",
            """{"control":"CheckBox","parent":"grid","width":1600,"content":"long","source":"theme","sets":["MaxWidth=90"]}""");

    [Fact]
    [Trait("AC", "LAYOUT-276")]
    public Task AMinimumHeightWinsOverAMaximumBelowItInAControlThatSizesItsOwnHeightAsync() =>
        HoldsAsync("""{"control":"ComboBox","parent":"grid-auto","width":1600,"sets":["MaxHeight=24"]}""", """{"control":"ComboBox","parent":"grid","width":390,"content":"long","source":"style","sets":["MaxHeight=24"]}""");

    [Fact]
    [Trait("AC", "BUTTONS-352")]
    public Task AChoiceTallerThanItsMarksRowKeepsItsMarkAtTheTopAsync() =>
        HoldsAsync("""{"control":"CheckBox","parent":"stack-v","width":1600,"content":"long","source":"style","sets":["Width=150"]}""", """{"control":"RadioButton","parent":"grid-auto","width":1600,"sets":["MinHeight=70"]}""");

    [Fact]
    [Trait("AC", "LAYOUT-277")]
    public Task AStretchedControlWithAMaximumWidthKeepsItsMarginsInAnAutoColumnAsync() =>
        HoldsAsync("""{"control":"TextBlock","parent":"grid-auto","width":1600,"content":"long","sets":["MaxWidth=90","Margin=10,4"]}""", """{"control":"TextBlock","parent":"grid-auto","width":1600,"content":"long","source":"bound","sets":["MaxWidth=90","Margin=10,4"]}""");

    [Fact]
    [Trait("AC", "BUTTONS-353")]
    public Task ANarrowDropDownSplitOrLinkButtonClipsItsOneLineTextAtItsContentBoxAsync() =>
        HoldsAsync(
            """{"control":"HyperlinkButton","parent":"stack-v","width":1600,"content":"long","sets":["Width=150"]}""",
            """{"control":"DropDownButton","parent":"stack-v","width":1600,"content":"long","sets":["Width=150"]}""",
            """{"control":"SplitButton","parent":"stack-v","width":1600,"content":"long","source":"style","sets":["Width=150"]}""",
            """{"control":"ToggleSplitButton","parent":"stack-v","width":1600,"content":"long","sets":["Width=150"]}""");

    [Fact]
    [Trait("AC", "BUTTONS-354")]
    public Task AToggleSwitchsHeaderStaysOnOneLineAsync() =>
        HoldsAsync("""{"control":"ToggleSwitch","parent":"stack-v","width":1600,"content":"long","sets":["Width=150"]}""", """{"control":"ToggleSwitch","parent":"grid-auto","width":390,"content":"long","sets":["MaxWidth=90"]}""");

    [Fact]
    [Trait("AC", "BUTTONS-355")]
    public Task AToggleSwitchsOnAndOffTextsAreCenteredOnItsTrackAsync() =>
        HoldsAsync("""{"control":"ToggleSwitch","parent":"stack-v","width":1600,"content":"short"}""");

    private async Task HoldsAsync(params string[] cases)
    {
        var matrix = await Matrix.ShippedAsync();
        var tests = matrix.Written($"[{string.Join(',', cases.Select((c, i) => c.Insert(1, $"\"id\":\"case-{i}\",")))}]");

        var results = await ConformanceRun.RunAsync(fixture, tests, [], TestContext.Current.CancellationToken);

        Assert.All(results, r => Assert.True(r.Status == "pass", $"{r.Case.Summary}: {string.Join("; ", r.Failures)}\n{r.Case.Repro()}"));
    }
}
