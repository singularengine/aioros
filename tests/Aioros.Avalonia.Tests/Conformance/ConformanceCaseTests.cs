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

    [Fact]
    [Trait("AC", "MEDIA-286")]
    public Task AStretchedViewboxIsAsLargeAsItsScaledChildAsync() =>
        HoldsAsync(
            """{"control":"Viewbox","parent":"grid","width":1600,"content":"short","source":"local"}""",
            """{"control":"Viewbox","parent":"stack-h","width":1600,"content":"long","source":"theme"}""",
            """{"control":"Viewbox","parent":"canvas","width":1600,"content":"long","source":"style"}""");

    [Fact]
    [Trait("AC", "MEDIA-287")]
    public Task AViewboxsOwnLengthIsItsRoomAndItsDesiredSizeItsFootprintAsync() =>
        HoldsAsync(
            """{"control":"Viewbox","parent":"stack-v","width":1600,"content":"long","source":"style","sets":["Height=40"]}""",
            """{"control":"Viewbox","parent":"stack-v","width":390,"content":"short","source":"theme","sets":["MaxWidth=90"]}""",
            """{"control":"Viewbox","parent":"wrap","width":1600,"content":"long","source":"local","sets":["MinHeight=70"]}""");

    [Fact]
    [Trait("AC", "MEDIA-288")]
    public Task AViewboxsChildIsLaidOutAtItsOwnSizeAsync() =>
        HoldsAsync(
            """{"control":"Button","parent":"viewbox","width":390,"content":"long","source":"local","sets":["Margin=10,4"]}""",
            """{"control":"TextBlock","parent":"viewbox","width":390,"content":"long","source":"local","sets":["MinHeight=70"]}""",
            """{"control":"Border","parent":"viewbox","width":390,"content":"short","source":"theme"}""");

    [Fact]
    [Trait("AC", "MEDIA-289")]
    public Task AViewboxTheModelSizesOrAQueryRestylesIsFittedAsAvaloniaArrangesItAsync() =>
        HoldsAsync(
            """{"control":"Viewbox","parent":"stack-left-max","width":1600,"content":"long","source":"bound","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","VerticalAlignment=Stretch","Margin=10,4"]}""",
            """{"control":"Viewbox","parent":"dock","width":1600,"content":"long","source":"query"}""",
            """{"control":"Viewbox","parent":"border","width":1600,"content":"short","source":"query","sets":["VerticalAlignment=Top"]}""");

    [Fact]
    [Trait("AC", "CONFORMANCE-05")]
    public Task WhatAnSvgDrawsScaledIsClippedAtItsDrawnSizeAsync() =>
        HoldsAsync("""{"control":"TextBlock","parent":"viewbox","width":1600,"content":"short","source":"local"}""");

    [Fact]
    [Trait("AC", "LAYOUT-278")]
    public Task AControlWithItsOwnWidthIsCenteredByItsAlignmentAsync() =>
        HoldsAsync(
            """{"control":"Border","parent":"stack-left-max","width":1600,"content":"long","source":"bound","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","VerticalAlignment=Stretch","Margin=10,4","Padding=0"]}""",
            """{"control":"TextBlock","parent":"canvas","width":390,"content":"long","source":"query","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","VerticalAlignment=Top","Margin=10,4","FontSize=20"]}""",
            """{"control":"Rectangle","parent":"grid-auto","width":390,"content":"short","source":"query","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Stretch","VerticalAlignment=Top","Margin=10,4","ClipToBounds=False"]}""");

    [Fact]
    [Trait("AC", "LAYOUT-279")]
    public Task ACenteredOrStretchedControlTallerThanItsParentsRoomOverhangsBothOfItsEdgesAsync() =>
        HoldsAsync(
            """{"control":"Button","parent":"border","width":390,"content":"long","source":"theme","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Center","VerticalAlignment=Center","Margin=10,4"]}""",
            """{"control":"StackPanel","parent":"border","width":390,"content":"long","source":"bound","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Stretch","Margin=10,4"]}""",
            """{"control":"Polygon","parent":"border","width":390,"content":"short","source":"local","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","Margin=10,4","ClipToBounds=True"]}""");

    [Fact]
    [Trait("AC", "LAYOUT-280")]
    public Task AControlAlignedToTheBottomAndTallerThanItsParentsRoomOverhangsItsTopAsync() =>
        HoldsAsync(
            """{"control":"Border","parent":"border","width":390,"content":"short","source":"local","sets":["MinHeight=70","VerticalAlignment=Bottom"]}""",
            """{"control":"TextBlock","parent":"border","width":390,"content":"long","source":"style","sets":["MinHeight=70","VerticalAlignment=Bottom","Margin=10,4"]}""");

    [Fact]
    [Trait("AC", "LAYOUT-282")]
    public Task AWrapPanelsChildIsNeverWiderThanThePanelsRoomAsync() =>
        HoldsAsync(
            """{"control":"WrapPanel","parent":"stack-v","width":1600,"content":"long","source":"style","sets":["Width=150"]}""",
            """{"control":"WrapPanel","parent":"grid","width":1600,"content":"long","source":"theme","sets":["MaxWidth=90"]}""",
            """{"control":"WrapPanel","parent":"wrap","width":390,"content":"long","source":"query","sets":["Width=150"]}""");

    [Fact]
    [Trait("AC", "LAYOUT-283")]
    public Task ADockPanelsDockedChildIsNeverWiderThanTheRoomLeftToItAsync() =>
        HoldsAsync(
            """{"control":"DockPanel","parent":"stack-v","width":1600,"content":"long","source":"style","sets":["Width=150"]}""",
            """{"control":"DockPanel","parent":"grid","width":1600,"content":"long","source":"theme","sets":["MaxWidth=90"]}""",
            """{"control":"DockPanel","parent":"wrap","width":390,"content":"long","source":"query","sets":["Width=150"]}""");

    [Fact]
    [Trait("AC", "LAYOUT-284")]
    public Task ARelativePanelsChildIsNeverWiderThanTheRoomItsPlaceLeavesItAsync() =>
        HoldsAsync(
            """{"control":"RelativePanel","parent":"stack-v","width":1600,"content":"long","source":"style","sets":["Width=150"]}""",
            """{"control":"RelativePanel","parent":"grid","width":1600,"content":"long","source":"theme","sets":["MaxWidth=90"]}""",
            """{"control":"RelativePanel","parent":"stack-v","width":390,"content":"long","source":"query","sets":["Width=150"]}""");

    [Fact]
    [Trait("AC", "LAYOUT-286")]
    public Task ABoxTheFitModuleNarrowsKeepsTheMaximumWidthTheModelGivesItAsync() =>
        HoldsAsync(
            """{"control":"WrapPanel","parent":"grid-auto","width":1600,"content":"long","source":"bound","sets":["MaxWidth=90"]}""",
            """{"control":"TextBlock","parent":"grid-auto","width":1600,"content":"long","source":"bound","sets":["MaxWidth=90","TextWrapping=Wrap"]}""");

    [Fact]
    [Trait("AC", "LAYOUT-287")]
    public Task AStretchedRelativePanelTakesItsWholeRoomInAParentSizedByItsContentAsync() =>
        HoldsAsync(
            """{"control":"RelativePanel","parent":"stack-left-max","width":1600,"content":"short","source":"style","sets":["HorizontalAlignment=Stretch"]}""",
            """{"control":"RelativePanel","parent":"wrap","width":1600,"content":"short","source":"style","sets":["HorizontalAlignment=Center"]}""",
            """{"control":"RelativePanel","parent":"wrap","width":1600,"content":"short","source":"local","sets":["VerticalAlignment=Top"]}""");

    private async Task HoldsAsync(params string[] cases)
    {
        var matrix = await Matrix.ShippedAsync();
        var tests = matrix.Written($"[{string.Join(',', cases.Select((c, i) => c.Insert(1, $"\"id\":\"case-{i}\",")))}]");

        var results = await ConformanceRun.RunAsync(fixture, tests, [], TestContext.Current.CancellationToken);

        Assert.All(results, r => Assert.True(r.Status == "pass", $"{r.Case.Summary}: {string.Join("; ", r.Failures)}\n{r.Case.Repro()}"));
    }
}
