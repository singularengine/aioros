using Aioros.Avalonia.Tests.Hosting;

namespace Aioros.Avalonia.Tests.Conformance;

/// <summary>Texts and fields compared with Avalonia's render: an empty text's line, a text's bound padding and whole lines, an auto complete box's field, a field's content alignment and a wrapping one-line box, and how the web reader measures them.</summary>
public sealed class TextCaseTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "TEXT-252")]
    public Task InsideABoxThatHoldsItsHeightOnlyAnEmptyTextKeepsTheHeightOfALineAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"HeaderedContentControl","parent":"grid-auto","width":390,"content":"short","source":"theme","sets":["Width=150","MaxHeight=24","HorizontalAlignment=Left","VerticalAlignment=Top","HorizontalContentAlignment=Left","VerticalContentAlignment=Center"]}""",
            """{"control":"HeaderedContentControl","parent":"stack-v","width":1600,"content":"short","source":"bound","sets":["Height=40","MaxHeight=24","HorizontalAlignment=Left","VerticalAlignment=Top","ClipToBounds=False","HorizontalContentAlignment=Center","VerticalContentAlignment=Bottom"]}""",
            """{"control":"GroupBox","parent":"grid","width":1600,"content":"long","source":"theme","sets":["Height=40","MaxWidth=90","MaxHeight=24","HorizontalAlignment=Center","VerticalAlignment=Center","ClipToBounds=False","HorizontalContentAlignment=Center","VerticalContentAlignment=Center","Padding=14,6"]}""",
            """{"control":"GroupBox","parent":"grid-auto","width":390,"content":"short","source":"theme","sets":["Width=150","MaxHeight=24","HorizontalAlignment=Left","VerticalAlignment=Top","HorizontalContentAlignment=Left","VerticalContentAlignment=Center"]}""",
        ]);

    [Fact]
    [Trait("AC", "TEXT-253")]
    public Task ATextsBoundPaddingIsItsBoxsPaddingAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"TextBlock","parent":"wrap","width":1600,"content":"short","source":"bound","sets":["Padding=14,6"]}""",
            """{"control":"TextBlock","parent":"grid","width":390,"content":"short","source":"bound","sets":["Padding=14,6"]}""",
            """{"control":"SelectableTextBlock","parent":"stack-left-max","width":1600,"content":"short","source":"bound","sets":["Padding=14,6"]}""",
            """{"control":"TextBlock","parent":"canvas","width":1600,"content":"short","source":"bound","sets":["Padding=14,6"]}""",
        ]);

    [Fact]
    [Trait("AC", "TEXT-254")]
    public Task AWrappingTextShowsTheWholeLinesOfTheHeightItIsMeasuredInAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"TextBlock","parent":"stack-h","width":1600,"content":"long","source":"theme","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","VerticalAlignment=Bottom","Margin=10,4","TextWrapping=Wrap","TextTrimming=None","FontSize=20","Padding=14,6"]}""",
            """{"control":"SelectableTextBlock","parent":"grid-auto","width":390,"content":"long","source":"local","sets":["Width=150","Height=40","MaxWidth=90","MinHeight=70","Margin=10,4","ClipToBounds=True","TextWrapping=Wrap","FontSize=20","Padding=14,6"]}""",
            """{"control":"TextBlock","parent":"canvas","width":390,"content":"long","source":"local","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Right","VerticalAlignment=Stretch","Margin=10,4","ClipToBounds=True","TextWrapping=Wrap","TextTrimming=CharacterEllipsis","FontSize=20","Padding=0"]}""",
        ]);

    [Fact]
    [Trait("AC", "TEXT-255")]
    public Task AnAutoCompleteBoxHeldOffItsTextBoxsSizeDrawsItsFieldCenteredInItsBoxAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"AutoCompleteBox","parent":"grid","width":1600,"content":"long","source":"theme","sets":["MaxHeight=24"]}""",
            """{"control":"AutoCompleteBox","parent":"grid-auto","width":1600,"content":"short","source":"local","sets":["MaxHeight=24"]}""",
            """{"control":"AutoCompleteBox","parent":"grid-auto","width":390,"content":"short","source":"theme","sets":["MaxHeight=24"]}""",
            """{"control":"AutoCompleteBox","parent":"grid","width":390,"content":"short","source":"bound","sets":["Width=150","MinWidth=260"]}""",
        ]);

    [Fact]
    [Trait("AC", "TEXT-256")]
    public Task ATextBoxsAndANumberBoxsTextIsPlacedByItsContentAlignmentAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"TextBox","parent":"grid-auto","width":1600,"content":"short","source":"style","sets":["HorizontalContentAlignment=Right"]}""",
            """{"control":"TextBox","parent":"wrap","width":1600,"content":"short","source":"bound","sets":["HorizontalContentAlignment=Center"]}""",
            """{"control":"TextBox","parent":"border","width":1600,"content":"short","source":"local","sets":["HorizontalContentAlignment=Right"]}""",
            """{"control":"NumericUpDown","parent":"grid","width":1600,"content":"short","source":"theme","sets":["HorizontalContentAlignment=Center"]}""",
            """{"control":"NumericUpDown","parent":"grid-auto","width":390,"content":"short","source":"local","sets":["Width=150","HorizontalContentAlignment=Right"]}""",
        ]);

    [Fact]
    [Trait("AC", "TEXT-257")]
    public Task AOneLineTextBoxThatWrapsItsTextIsATextAreaOnOneLineAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"TextBox","parent":"grid","width":390,"content":"long","source":"style","sets":["TextWrapping=Wrap"]}""",
            """{"control":"TextBox","parent":"grid","width":390,"content":"long","source":"query","sets":["TextWrapping=Wrap"]}""",
            """{"control":"TextBox","parent":"grid-auto","width":390,"content":"long","source":"query","sets":["MinWidth=260","MaxWidth=90","HorizontalAlignment=Right","VerticalAlignment=Center","Margin=10,4","TextWrapping=Wrap"]}""",
            """{"control":"TextBox","parent":"viewbox","width":390,"content":"long","source":"query","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","Margin=10,4","ClipToBounds=True","VerticalContentAlignment=Stretch","Padding=0","TextWrapping=Wrap"]}""",
        ]);

    [Fact]
    [Trait("AC", "CONFORMANCE-08")]
    public Task ATextAreasTextIsReadAsTheLinesItWrapsIntoAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"TextBox","parent":"<StackPanel>{child}</StackPanel>","width":390,"height":120,"xaml":"<TextBox {a} AcceptsReturn=\"True\" TextWrapping=\"Wrap\" Width=\"150\" HorizontalAlignment=\"Left\" Text=\"A label long enough to wrap onto three lines\" />"}""",
        ]);

    [Fact]
    [Trait("AC", "CONFORMANCE-09")]
    public Task ATextsLinesAndBoxAreThoseItsOwnClipLeavesDrawnWithoutItsSpacesAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"TextBlock","parent":"stack-v","width":390,"content":"long","source":"local","sets":["MaxHeight=24","TextWrapping=Wrap"]}""",
            """{"control":"TextBlock","parent":"grid","width":390,"content":"long","source":"style","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Left","VerticalAlignment=Top","Margin=10,4","ClipToBounds=True","TextWrapping=Wrap","TextTrimming=CharacterEllipsis","FontSize=20","Padding=0"]}""",
            """{"control":"SelectableTextBlock","parent":"grid","width":390,"content":"long","source":"style","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Left","VerticalAlignment=Top","Margin=10,4","ClipToBounds=True","TextWrapping=Wrap","TextTrimming=CharacterEllipsis","FontSize=20","Padding=0"]}""",
        ]);
}
