using Aioros.Avalonia.Tests.Hosting;

namespace Aioros.Avalonia.Tests.Conformance;

/// <summary>Controls compared with Avalonia's render where their Fluent template decides the layout: one-line presenter texts, group boxes, separators and expanders, pinned or not.</summary>
public sealed class TemplateCaseTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "LAYOUT-307")]
    public Task ATextAContentPresenterShowsOnOneLineStaysOnOneLineAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"RadioButton","parent":"stack-v","width":1600,"content":"long","source":"style","sets":["Width=150","Height=40","MinWidth=260","MinHeight=70","MaxHeight=24","VerticalAlignment=Center","HorizontalContentAlignment=Right","Padding=14,6"]}""",
            """{"control":"RadioButton","parent":"grid-auto","width":390,"content":"long","source":"query","sets":["MinWidth=260","MaxWidth=90","HorizontalAlignment=Right","VerticalAlignment=Center","Margin=10,4"]}""",
            """{"control":"TransitioningContentControl","parent":"stack-v","width":1600,"content":"short","source":"bound","sets":["Height=40","MaxHeight=24","HorizontalAlignment=Left","VerticalAlignment=Top","ClipToBounds=False","HorizontalContentAlignment=Center","VerticalContentAlignment=Bottom"]}""",
            """{"control":"TransitioningContentControl","parent":"scroll","width":1600,"content":"short","source":"local","sets":["HorizontalAlignment=Center","HorizontalContentAlignment=Stretch","VerticalContentAlignment=Center"]}""",
            """{"control":"TreeView","parent":"stack-h","width":390,"content":"long","source":"query","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","VerticalAlignment=Top","Margin=10,4","ClipToBounds=False","Padding=0"]}""",
            """{"control":"Menu","parent":"stack-v","width":390,"content":"long","source":"query","sets":["Width=150","MinWidth=260","MaxWidth=90","MinHeight=70","HorizontalAlignment=Stretch","Margin=10,4","ClipToBounds=False"]}""",
        ]);

    [Fact]
    [Trait("AC", "LAYOUT-308")]
    public Task AGroupBoxIsLaidOutAsFluentsTemplateLaysItOutAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"GroupBox","parent":"grid","width":1600,"content":"short","source":"local"}""",
            """{"control":"GroupBox","parent":"grid-auto","width":1600,"content":"short","source":"style","sets":["HorizontalAlignment=Center","VerticalAlignment=Bottom","ClipToBounds=True","HorizontalContentAlignment=Right","VerticalContentAlignment=Bottom","Padding=0"]}""",
            """{"control":"GroupBox","parent":"stack-h","width":1600,"content":"short","source":"theme","sets":["HorizontalAlignment=Right","ClipToBounds=True","HorizontalContentAlignment=Stretch","VerticalContentAlignment=Stretch","Padding=0"]}""",
            """{"control":"GroupBox","parent":"stack-left-max","width":1600,"content":"short","source":"bound","sets":["VerticalAlignment=Stretch","VerticalContentAlignment=Stretch"]}""",
            """{"control":"GroupBox","parent":"dock","width":1600,"content":"long","source":"bound","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Stretch","Margin=10,4","ClipToBounds=False","HorizontalContentAlignment=Right","VerticalContentAlignment=Stretch","Padding=14,6"]}""",
            """{"control":"GroupBox","parent":"dock","width":1600,"content":"short","source":"bound","sets":["VerticalAlignment=Stretch","ClipToBounds=True","HorizontalContentAlignment=Left","VerticalContentAlignment=Top","Padding=14,6"]}""",
        ]);

    [Fact]
    [Trait("AC", "LAYOUT-309")]
    public Task ASeparatorDrawsItsLineOverTheRoomItsTemplatesBorderTakesAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"Separator","parent":"grid","width":1600,"content":"short","source":"theme","sets":["Width=150","MinWidth=260","MinHeight=70","HorizontalAlignment=Center","VerticalAlignment=Center","Margin=10,4","ClipToBounds=False"]}""",
            """{"control":"Separator","parent":"grid-auto","width":1600,"content":"short","source":"bound","sets":["Width=150","MinHeight=70","HorizontalAlignment=Left","VerticalAlignment=Bottom","Margin=10,4"]}""",
            """{"control":"Separator","parent":"stack-h","width":1600,"content":"short","source":"bound","sets":["HorizontalAlignment=Left","ClipToBounds=False"]}""",
            """{"control":"Separator","parent":"stack-left-max","width":1600,"content":"short","source":"local","sets":["HorizontalAlignment=Left","VerticalAlignment=Stretch"]}""",
            """{"control":"Separator","parent":"wrap","width":1600,"content":"short","source":"theme","sets":["VerticalAlignment=Bottom","ClipToBounds=False"]}""",
            """{"control":"Separator","parent":"stack-v","width":1600,"content":"short","source":"theme","sets":["Height=40","MinWidth=260","MaxHeight=24","HorizontalAlignment=Left","VerticalAlignment=Center","ClipToBounds=True"]}""",
        ]);

    [Fact]
    [Trait("AC", "NAVIGATION-160")]
    public Task AnExpandersContentIsPlacedWhereItsPresentersContentAlignmentsPutItAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"Expander","parent":"grid-auto","width":1600,"content":"short","source":"style","sets":["HorizontalAlignment=Center","VerticalAlignment=Bottom","ClipToBounds=True","HorizontalContentAlignment=Right","VerticalContentAlignment=Bottom","Padding=0"]}""",
            """{"control":"Expander","parent":"stack-h","width":1600,"content":"short","source":"theme","sets":["HorizontalAlignment=Right","ClipToBounds=True","HorizontalContentAlignment=Stretch","VerticalContentAlignment=Stretch","Padding=0"]}""",
            """{"control":"Expander","parent":"dock","width":1600,"content":"short","source":"theme","sets":["HorizontalAlignment=Center","VerticalAlignment=Center","ClipToBounds=False","VerticalContentAlignment=Stretch","Padding=14,6"]}""",
            """{"control":"Expander","parent":"wrap","width":1600,"content":"short","source":"bound","sets":["HorizontalAlignment=Right","VerticalAlignment=Center","ClipToBounds=False","HorizontalContentAlignment=Center","VerticalContentAlignment=Top","Padding=0"]}""",
            """{"control":"Expander","parent":"scroll","width":1600,"content":"short","source":"style","sets":["HorizontalAlignment=Left","VerticalAlignment=Top","ClipToBounds=True","HorizontalContentAlignment=Left","Padding=0"]}""",
            """{"control":"Expander","parent":"stack-h","width":1600,"content":"short","source":"bound","sets":["MaxWidth=90","HorizontalAlignment=Center","VerticalAlignment=Center","ClipToBounds=True","HorizontalContentAlignment=Left","Padding=0"]}""",
        ]);

    [Fact]
    [Trait("AC", "NAVIGATION-161")]
    public Task AnExpanderWhoseHeightIsPinnedKeepsItsContentWhereFluentsTemplateArrangesItAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"Expander","parent":"grid","width":390,"content":"long","source":"style","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Left","VerticalAlignment=Top","Margin=10,4","ClipToBounds=True","HorizontalContentAlignment=Left","VerticalContentAlignment=Top","Padding=0"]}""",
            """{"control":"Expander","parent":"grid-auto","width":390,"content":"short","source":"theme","sets":["Width=150","MaxHeight=24","HorizontalAlignment=Left","VerticalAlignment=Top","HorizontalContentAlignment=Left","VerticalContentAlignment=Center"]}""",
            """{"control":"Expander","parent":"grid-auto","width":1600,"content":"short","source":"local","sets":["Width=150","Height=40","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Right","ClipToBounds=False","VerticalContentAlignment=Top","Padding=0"]}""",
            """{"control":"Expander","parent":"stack-v","width":1600,"content":"short","source":"bound","sets":["Height=40","MaxHeight=24","HorizontalAlignment=Left","VerticalAlignment=Top","ClipToBounds=False","HorizontalContentAlignment=Center","VerticalContentAlignment=Bottom"]}""",
            """{"control":"Expander","parent":"stack-h","width":390,"content":"long","source":"style","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Left","VerticalAlignment=Stretch","Margin=10,4","ClipToBounds=False","HorizontalContentAlignment=Center","Padding=14,6"]}""",
            """{"control":"Expander","parent":"border","width":1600,"content":"short","source":"local","sets":["HorizontalAlignment=Right","VerticalAlignment=Bottom","ClipToBounds=True","HorizontalContentAlignment=Right","VerticalContentAlignment=Center","Padding=0"]}""",
        ]);
}
