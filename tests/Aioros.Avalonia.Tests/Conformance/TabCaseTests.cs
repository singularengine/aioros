using Aioros.Avalonia.Tests.Hosting;

namespace Aioros.Avalonia.Tests.Conformance;

/// <summary>Tab strips and tab controls compared with Avalonia's render: their wrapped lines, one-line tab texts, clipped content and template root.</summary>
public sealed class TabCaseTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ITEMS-399")]
    public Task ATabStripsWrappedLinesStartAtItsTopAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"TabStrip","parent":"grid","width":1600,"content":"short","source":"local"}""",
            """{"control":"TabStrip","parent":"grid","width":1600,"content":"short","source":"query","sets":["Width=150","Height=40","MinHeight=70","MaxHeight=24","HorizontalAlignment=Stretch","VerticalAlignment=Stretch","ClipToBounds=True"]}""",
            """{"control":"TabStrip","parent":"stack-h","width":1600,"content":"short","source":"style","sets":["HorizontalAlignment=Left","VerticalAlignment=Stretch","ClipToBounds=False"]}""",
            """{"control":"TabStrip","parent":"stack-h","width":1600,"content":"short","source":"theme","sets":["HorizontalAlignment=Right","ClipToBounds=True"]}""",
            """{"control":"TabStrip","parent":"dock","width":1600,"content":"short","source":"theme","sets":["HorizontalAlignment=Center","VerticalAlignment=Stretch","ClipToBounds=True"]}""",
            """{"control":"TabStrip","parent":"dock","width":1600,"content":"short","source":"query","sets":["HorizontalAlignment=Stretch","VerticalAlignment=Top","ClipToBounds=True"]}""",
        ]);

    [Fact]
    [Trait("AC", "ITEMS-400")]
    public Task ATabsTextStaysOnOneLineWithinItsStripAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"TabStrip","parent":"grid","width":390,"content":"long","source":"style","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Left","VerticalAlignment=Top","Margin=10,4","ClipToBounds=True"]}""",
            """{"control":"TabStrip","parent":"stack-v","width":390,"content":"long","source":"query","sets":["Width=150","MinWidth=260","MaxWidth=90","MinHeight=70","HorizontalAlignment=Stretch","Margin=10,4","ClipToBounds=False"]}""",
            """{"control":"TabStrip","parent":"stack-h","width":390,"content":"long","source":"local","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Stretch","VerticalAlignment=Top","Margin=10,4","ClipToBounds=False"]}""",
            """{"control":"TabStrip","parent":"wrap","width":1600,"content":"long","source":"local","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","VerticalAlignment=Center","Margin=10,4","ClipToBounds=False"]}""",
            """{"control":"TabControl","parent":"grid","width":390,"content":"long","source":"style","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Left","VerticalAlignment=Top","Margin=10,4","ClipToBounds=True","Padding=0"]}""",
            """{"control":"TabControl","parent":"dock","width":390,"content":"long","source":"bound","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Right","Margin=10,4"]}""",
        ]);

    [Fact]
    [Trait("AC", "ITEMS-401")]
    public Task ATabControlsContentIsClippedAtItsPanelAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"TabControl","parent":"stack-h","width":390,"content":"long","source":"query","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","VerticalAlignment=Top","Margin=10,4","ClipToBounds=False","Padding=0"]}""",
            """{"control":"TabControl","parent":"canvas","width":1600,"content":"long","source":"style","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Left","VerticalAlignment=Bottom","Margin=10,4","ClipToBounds=False","Padding=14,6"]}""",
            """{"control":"TabControl","parent":"scroll","width":390,"content":"long","source":"theme","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Center","VerticalAlignment=Center","Margin=10,4","ClipToBounds=False","Padding=14,6"]}""",
        ]);

    [Fact]
    [Trait("AC", "ITEMS-402")]
    public Task ATabControlLargerThanItsTabsDrawsItsFrameWhereItsTemplatesRootIsArrangedAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"TabControl","parent":"grid","width":390,"content":"short","source":"bound","sets":["Width=150","MinWidth=260","MinHeight=70","HorizontalAlignment=Right","VerticalAlignment=Bottom","Margin=10,4","ClipToBounds=False","Padding=14,6"]}""",
            """{"control":"TabControl","parent":"grid","width":390,"content":"short","source":"local","sets":["Width=150","MinWidth=260","MinHeight=70","HorizontalAlignment=Center","VerticalAlignment=Top"]}""",
            """{"control":"TabControl","parent":"grid","width":1600,"content":"short","source":"style","sets":["Width=150","MinWidth=260","HorizontalAlignment=Left","VerticalAlignment=Center"]}""",
            """{"control":"TabControl","parent":"stack-v","width":390,"content":"short","source":"theme","sets":["Width=150","MinWidth=260","MinHeight=70","HorizontalAlignment=Right"]}""",
        ]);
}
