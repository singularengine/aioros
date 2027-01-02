using Aioros.Avalonia.Tests.Hosting;

namespace Aioros.Avalonia.Tests.Conformance;

/// <summary>Template parts compared with Avalonia's render: a tree's box and scrolling, split and drop-down buttons' paddings, a menu bar's height, a progress bar's inset and a shape's slot.</summary>
public sealed class PartCaseTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ITEMS-407")]
    public Task ATreeViewKeepsTheMarginPaddingAndLeastWidthItsBoxGivesItAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"TreeView","parent":"grid-auto","width":1600,"content":"long","source":"bound","sets":["MaxWidth=90","Margin=10,4"]}""",
            """{"control":"TreeView","parent":"stack-h","width":1600,"content":"long","source":"theme","sets":["Margin=10,4"]}""",
            """{"control":"TreeView","parent":"stack-h","width":1600,"content":"short","source":"style","sets":["Padding=14,6"]}""",
        ]);

    [Fact]
    [Trait("AC", "ITEMS-408")]
    public Task ATreeViewScrollsItsItemsWithinItsHeightAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"TreeView","parent":"grid","width":1600,"content":"long","source":"theme","sets":["Height=40","MaxWidth=90","MaxHeight=24","HorizontalAlignment=Center","VerticalAlignment=Center","ClipToBounds=False","Padding=14,6"]}""",
            """{"control":"TreeView","parent":"stack-v","width":1600,"content":"short","source":"bound","sets":["Height=40","MaxHeight=24","HorizontalAlignment=Left","VerticalAlignment=Top","ClipToBounds=False","Padding=14,6"]}""",
            """{"control":"TreeView","parent":"border","width":1600,"content":"short","source":"style","sets":["HorizontalAlignment=Left","VerticalAlignment=Bottom","ClipToBounds=False","Padding=14,6"]}""",
        ]);

    [Fact]
    [Trait("AC", "BUTTONS-366")]
    public Task ASplitButtonsPartWithNoPaddingDrawsNoneAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"SplitButton","parent":"grid-auto","width":1600,"content":"short","source":"style","sets":["Padding=0"]}""",
            """{"control":"SplitButton","parent":"stack-h","width":1600,"content":"short","source":"bound","sets":["Padding=0"]}""",
            """{"control":"SplitButton","parent":"stack-left-max","width":1600,"content":"short","source":"style","sets":["Padding=0"]}""",
        ]);

    [Fact]
    [Trait("AC", "BUTTONS-367")]
    public Task ADropDownButtonsContentPresenterCarriesItsPaddingAndAlignmentAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"DropDownButton","parent":"grid","width":390,"content":"short","source":"bound","sets":["Width=150","MinWidth=260","MinHeight=70","HorizontalAlignment=Right","VerticalAlignment=Bottom","Margin=10,4","ClipToBounds=False","HorizontalContentAlignment=Right","VerticalContentAlignment=Bottom","Padding=14,6"]}""",
            """{"control":"DropDownButton","parent":"grid-auto","width":390,"content":"short","source":"theme","sets":["Width=150","MaxHeight=24","HorizontalAlignment=Left","VerticalAlignment=Top","HorizontalContentAlignment=Left","VerticalContentAlignment=Center"]}""",
            """{"control":"DropDownButton","parent":"grid-auto","width":1600,"content":"short","source":"local","sets":["Width=150","Height=40","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Right","ClipToBounds=False","VerticalContentAlignment=Top","Padding=0"]}""",
            """{"control":"DropDownButton","parent":"stack-h","width":1600,"content":"short","source":"bound","sets":["MaxWidth=90","HorizontalAlignment=Center","VerticalAlignment=Center","ClipToBounds=True","HorizontalContentAlignment=Left","Padding=0"]}""",
            """{"control":"DropDownButton","parent":"dock","width":1600,"content":"long","source":"bound","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Stretch","Margin=10,4","ClipToBounds=False","HorizontalContentAlignment=Right","VerticalContentAlignment=Stretch","Padding=14,6"]}""",
            """{"control":"DropDownButton","parent":"dock","width":1600,"content":"short","source":"bound","sets":["VerticalAlignment=Stretch","ClipToBounds=True","HorizontalContentAlignment=Left","VerticalContentAlignment=Top","Padding=14,6"]}""",
        ]);

    [Fact]
    [Trait("AC", "NAVIGATION-162")]
    public Task AMenuBarsHeightIsHeldByItsLimitsAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"Menu","parent":"grid","width":1600,"content":"long","source":"theme","sets":["MaxHeight=24"]}""",
            """{"control":"Menu","parent":"grid-auto","width":1600,"content":"short","source":"local","sets":["MaxHeight=24"]}""",
            """{"control":"Menu","parent":"stack-v","width":1600,"content":"short","source":"bound","sets":["MaxHeight=24"]}""",
        ]);

    [Fact]
    [Trait("AC", "RANGES-194")]
    public Task AProgressBarsPaddingInsetsItsIndicatorAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"ProgressBar","parent":"grid","width":1600,"content":"short","source":"theme","sets":["Padding=14,6"]}""",
            """{"control":"ProgressBar","parent":"stack-left-max","width":1600,"content":"short","source":"local","sets":["Padding=14,6"]}""",
            """{"control":"ProgressBar","parent":"canvas","width":1600,"content":"short","source":"local","sets":["Padding=14,6"]}""",
            """{"control":"ProgressBar","parent":"grid-auto","width":1600,"content":"short","source":"bound","sets":["MinHeight=70","Padding=14,6"]}""",
        ]);

    [Fact]
    [Trait("AC", "MEDIA-298")]
    public Task AShapeIsStretchedAcrossTheSlotItsParentArrangesItInAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"Line","parent":"grid","width":1600,"content":"short","source":"local"}""",
            """{"control":"Path","parent":"stack-h","width":1600,"content":"short","source":"bound"}""",
            """{"control":"Polygon","parent":"dock","width":1600,"content":"short","source":"style"}""",
        ]);
}
