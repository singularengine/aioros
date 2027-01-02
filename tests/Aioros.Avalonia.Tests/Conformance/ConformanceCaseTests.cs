using System.Collections.Immutable;
using Aioros.Avalonia.Tests.Controls;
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
    [Trait("AC", "MEDIA-295")]
    public Task AViewboxsChildIsLaidOutInWholePixelsBeforeItIsScaledAsync() =>
        HoldsAsync(
            """{"control":"Grid","parent":"viewbox","width":390,"content":"short","source":"theme","sets":["HorizontalAlignment=Center","VerticalAlignment=Center","ClipToBounds=True"]}""",
            """{"control":"WrapPanel","parent":"viewbox","width":390,"content":"short","source":"theme","sets":["HorizontalAlignment=Center","VerticalAlignment=Center","ClipToBounds=True"]}""",
            """{"control":"DockPanel","parent":"viewbox","width":390,"content":"short","source":"theme","sets":["HorizontalAlignment=Center","VerticalAlignment=Center","ClipToBounds=True"]}""",
            """{"control":"RelativePanel","parent":"viewbox","width":390,"content":"short","source":"theme","sets":["HorizontalAlignment=Center","VerticalAlignment=Center","ClipToBounds=True"]}""",
            """{"control":"DropDownButton","parent":"viewbox","width":390,"content":"short","source":"theme","sets":["HorizontalAlignment=Center","VerticalAlignment=Center","ClipToBounds=True","HorizontalContentAlignment=Center","VerticalContentAlignment=Top","Padding=0"]}""");

    [Fact]
    [Trait("AC", "MEDIA-296")]
    public Task APathIconWhoseLimitsGiveItAnotherBoxDrawsAtItsOwnSizeInTheMiddleAsync() =>
        HoldsAsync(
            """{"control":"PathIcon","parent":"grid","width":390,"content":"short","source":"style","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Left","VerticalAlignment=Top","Margin=10,4"]}""",
            """{"control":"PathIcon","parent":"wrap","width":390,"content":"short","source":"bound","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Center","VerticalAlignment=Top","Margin=10,4"]}""",
            """{"control":"PathIcon","parent":"stack-h","width":1600,"content":"short","source":"local","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Center","VerticalAlignment=Top","Margin=10,4"]}""");

    [Fact]
    [Trait("AC", "TEXT-249")]
    public Task AFieldDrawnUnderAScalePlacesItsTextAsAvaloniaDoesAsync() =>
        HoldsAsync(
            """{"control":"TextBox","parent":"viewbox","width":390,"content":"long","source":"local","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Right","VerticalAlignment=Bottom","Margin=10,4"]}""",
            """{"control":"MaskedTextBox","parent":"viewbox","width":390,"content":"short","source":"theme","sets":["HorizontalAlignment=Center","VerticalAlignment=Center","ClipToBounds=True","Padding=0"]}""",
            """{"control":"NumericUpDown","parent":"viewbox","width":390,"content":"short","source":"theme","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Right","VerticalAlignment=Bottom","Margin=10,4"]}""");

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

    [Fact]
    [Trait("AC", "TEXT-246")]
    public Task AnAutoCompleteBoxIsAsWideAsItsTextAboveItsTemplatesMinimumAsync() =>
        HoldsAsync(
            """{"control":"AutoCompleteBox","parent":"stack-h","width":390,"source":"bound","sets":["HorizontalAlignment=Center","VerticalAlignment=Center","ClipToBounds=True"]}""",
            """{"control":"AutoCompleteBox","parent":"canvas","width":390,"source":"theme","sets":["HorizontalAlignment=Center","VerticalAlignment=Center"]}""",
            """{"control":"MaskedTextBox","parent":"wrap","width":390,"source":"style","sets":["HorizontalAlignment=Left","VerticalAlignment=Bottom"]}""");

    [Fact]
    [Trait("AC", "TEXT-247")]
    public Task ANumberBoxKeepsRoomForItsTwoSpinButtonsAsync() =>
        HoldsAsync(
            """{"control":"NumericUpDown","parent":"stack-h","width":1600,"source":"style","sets":["VerticalAlignment=Center","Margin=10,4","ClipToBounds=False","Padding=0","HorizontalContentAlignment=Right"]}""",
            """{"control":"NumericUpDown","parent":"canvas","width":390,"source":"style","sets":["HorizontalAlignment=Center","VerticalAlignment=Center","HorizontalContentAlignment=Center"]}""",
            """{"control":"NumericUpDown","parent":"grid-auto","width":1600,"source":"query","sets":["Width=150","MinWidth=260","MinHeight=70","HorizontalAlignment=Left","VerticalAlignment=Center","Margin=10,4","ClipToBounds=False","HorizontalContentAlignment=Left"]}""",
            """{"control":"NumericUpDown","parent":"grid","width":390,"source":"bound","sets":["Height=40","MaxWidth=90","MaxHeight=24","VerticalAlignment=Top","ClipToBounds=True","Padding=14,6"]}""",
            """{"control":"NumericUpDown","parent":"<StackPanel FlowDirection=\"RightToLeft\" Orientation=\"Horizontal\">{child}</StackPanel>","width":390,"height":60,"xaml":"<NumericUpDown {a} Value=\"1234567890\" Padding=\"8\" />"}""");

    [Fact]
    [Trait("AC", "LAYOUT-290")]
    public Task ACanvasChildIsAsWideAsItsContentAsync() =>
        HoldsAsync(
            """{"control":"RelativePanel","parent":"canvas","width":390,"source":"theme","sets":["HorizontalAlignment=Center","VerticalAlignment=Center"]}""",
            """{"control":"RelativePanel","parent":"canvas","width":1600,"source":"bound","sets":["HorizontalAlignment=Stretch","ClipToBounds=False"]}""",
            """{"control":"LayoutTransformControl","parent":"canvas","width":1600,"source":"bound","sets":["HorizontalAlignment=Stretch","ClipToBounds=False"]}""");

    [Fact]
    [Trait("AC", "LAYOUT-291")]
    public Task ANativeElementsNaturalWidthIsTheWidthAvaloniaMeasuresItsControlAtAsync() =>
        HoldsWithinLimitsAsync(
            """{"control":"Slider","parent":"stack-h","width":390,"source":"style","sets":["VerticalAlignment=Center","ClipToBounds=True"]}""",
            """{"control":"Slider","parent":"canvas","width":1600,"source":"bound","sets":["VerticalAlignment=Top","ClipToBounds=False"]}""",
            """{"control":"Slider","parent":"grid","width":1600,"sets":["HorizontalAlignment=Center","VerticalAlignment=Bottom","ClipToBounds=True"]}""",
            """{"control":"ProgressBar","parent":"stack-h","width":1600,"source":"bound","sets":["HorizontalAlignment=Left","ClipToBounds=False"]}""",
            """{"control":"ProgressBar","parent":"wrap","width":1600,"sets":["HorizontalAlignment=Stretch","ClipToBounds=True","Padding=0"]}""",
            """{"control":"DataGrid","parent":"stack-h","width":1600,"xaml":"<DataGrid{a} ItemsSource=\"{Binding Rows}\" AutoGenerateColumns=\"False\"><DataGrid.Columns><DataGridTextColumn Header=\"Name\" Binding=\"{Binding Name}\" Width=\"100\" /><DataGridTextColumn Header=\"Amount\" Binding=\"{Binding Amount}\" Width=\"90\" /></DataGrid.Columns></DataGrid>"}""",
            """{"control":"CalendarDatePicker","parent":"stack-h","width":1600,"source":"bound","sets":["HorizontalAlignment=Left","ClipToBounds=False"]}""");

    [Fact]
    [Trait("AC", "LAYOUT-292")]
    public Task ADockPanelGivesItsDockedChildrenTheirRoomInOrderAsync() =>
        HoldsAsync(
            """{"control":"DockPanel","parent":"<Panel>{child}</Panel>","width":390,"height":200,"xaml":"<DockPanel {a} Width=\"300\" Height=\"60\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\"><Border DockPanel.Dock=\"Left\" Width=\"200\" Background=\"Red\" /><Border DockPanel.Dock=\"Left\" Width=\"200\" Background=\"Blue\" /><Border Background=\"Gray\" /></DockPanel>"}""",
            """{"control":"DockPanel","parent":"<Panel>{child}</Panel>","width":390,"height":200,"xaml":"<DockPanel {a} Width=\"300\" Height=\"60\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\"><Border DockPanel.Dock=\"Left\" Width=\"200\" Background=\"Red\" /><Border DockPanel.Dock=\"Right\" Width=\"200\" Background=\"Blue\" /><Border Background=\"Gray\" /></DockPanel>"}""",
            """{"control":"DockPanel","parent":"<Panel>{child}</Panel>","width":390,"height":200,"xaml":"<DockPanel {a} Width=\"300\" Height=\"100\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\"><Border DockPanel.Dock=\"Top\" Height=\"70\" Background=\"Red\" /><Border DockPanel.Dock=\"Bottom\" Height=\"70\" Background=\"Blue\" /><Border Background=\"Gray\" /></DockPanel>"}""",
            """{"control":"DockPanel","parent":"<Panel>{child}</Panel>","width":390,"height":200,"xaml":"<DockPanel {a} Height=\"60\" VerticalAlignment=\"Top\"><TextBlock DockPanel.Dock=\"Left\" Text=\"A label long enough to take most of a phone row\" /><TextBlock DockPanel.Dock=\"Left\" Text=\"Second label also long enough to overflow\" /><TextBlock Text=\"Rest\" /></DockPanel>"}""",
            """{"control":"DockPanel","parent":"<Panel>{child}</Panel>","width":390,"height":200,"xaml":"<DockPanel {a} Width=\"300\" Height=\"60\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\"><Border DockPanel.Dock=\"Left\" Width=\"100\" Background=\"Red\" /><Border DockPanel.Dock=\"Right\" Width=\"100\" Background=\"Blue\" /><Border Background=\"Gray\" /></DockPanel>"}""");

    [Fact]
    [Trait("AC", "LAYOUT-293")]
    public async Task ARelativePanelLaidOutLargerThanItsChildrenGrowsTheirRectanglesAsync()
    {
        await HoldsAsync(
            """{"control":"RelativePanel","parent":"<Panel>{child}</Panel>","width":390,"height":300,"xaml":"<RelativePanel {a} MinHeight=\"200\" MinWidth=\"300\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\" Background=\"#eee\"><Border x:Name=\"a\" Width=\"60\" Background=\"Red\" MinHeight=\"30\" /><Border RelativePanel.Below=\"a\" Height=\"40\" Background=\"Blue\" /><TextBlock RelativePanel.RightOf=\"a\" HorizontalAlignment=\"Right\" Text=\"End\" /></RelativePanel>"}""",
            """{"control":"ScrollViewer","parent":"<Panel>{child}</Panel>","width":390,"height":300,"xaml":"<ScrollViewer {a} HorizontalScrollBarVisibility=\"Auto\"><RelativePanel Background=\"#eee\"><TextBlock x:Name=\"a\" Text=\"First\" /><Border RelativePanel.RightOf=\"a\" Height=\"20\" Background=\"Blue\" MinWidth=\"20\" /><TextBlock RelativePanel.AlignRightWith=\"a\" RelativePanel.Below=\"a\" Text=\"R\" /></RelativePanel></ScrollViewer>"}""",
            """{"control":"RelativePanel","parent":"stack-v","width":390,"content":"long","source":"query","sets":["Width=150","MinWidth=260","MaxWidth=90","MinHeight=70","HorizontalAlignment=Stretch","Margin=10,4","ClipToBounds=False"]}""",
            """{"control":"RelativePanel","parent":"scroll","width":1600,"source":"query","sets":["VerticalAlignment=Top","ClipToBounds=False"]}""");
        await fixture.PlansLikeAvaloniaAsync("""<RelativePanel MinHeight="200" MinWidth="300" HorizontalAlignment="Left"><TextBlock x:Name="a" Text="{Binding First}" /><TextBlock RelativePanel.RightOf="a" Text="Next" /></RelativePanel>""", Models.Stall.Bread, Models.Stall.Fish);
    }

    [Fact]
    [Trait("AC", "LAYOUT-294")]
    public Task AnAlignedControlInAnAutomaticColumnKeepsItsOwnMaximumWidthAsync() =>
        HoldsAsync(
            """{"control":"Button","parent":"grid-auto","width":390,"content":"long","source":"query","sets":["MinWidth=260","MaxWidth=90","HorizontalAlignment=Right","VerticalAlignment=Center","Margin=10,4"]}""",
            """{"control":"TextBlock","parent":"grid-auto","width":390,"content":"long","source":"query","sets":["MinWidth=260","MaxWidth=90","HorizontalAlignment=Right","VerticalAlignment=Center","Margin=10,4","TextTrimming=CharacterEllipsis","FontSize=20","Padding=14,6"]}""",
            """{"control":"AutoCompleteBox","parent":"grid-auto","width":390,"content":"long","source":"query","sets":["MinWidth=260","MaxWidth=90","HorizontalAlignment=Right","VerticalAlignment=Center","Margin=10,4"]}""");

    [Fact]
    [Trait("AC", "MEDIA-291")]
    public Task ATransitioningContentControlsTextTakesTheControlsFontAsync() =>
        HoldsAsync(
            """{"control":"TransitioningContentControl","parent":"grid","width":1600}""",
            """{"control":"TransitioningContentControl","parent":"canvas","width":1600,"source":"query","sets":["VerticalAlignment=Bottom","ClipToBounds=False","VerticalContentAlignment=Bottom","Padding=14,6"]}""");

    [Fact]
    [Trait("AC", "RANGES-184")]
    public Task ASlidersTrackIsWhereAvaloniaArrangesItsTemplateAsync() =>
        HoldsAsync(
            """{"control":"Slider","parent":"stack-v","width":390,"sets":["Height=40","MaxWidth=90","MaxHeight=24","HorizontalAlignment=Center","VerticalAlignment=Bottom"]}""",
            """{"control":"Slider","parent":"scroll","width":390,"source":"style","sets":["Height=40","MaxWidth=90","MaxHeight=24","HorizontalAlignment=Right","VerticalAlignment=Stretch"]}""",
            """{"control":"Slider","parent":"grid","width":1600,"sets":["Width=150","MinWidth=260","MinHeight=70","HorizontalAlignment=Center","VerticalAlignment=Center","Margin=10,4","ClipToBounds=False"]}""");

    [Fact]
    [Trait("AC", "LAYOUT-295")]
    public Task AControlsPaddingAndMarginAreMirroredInARightToLeftFlowATextsPaddingIsNotAsync() =>
        HoldsAsync(
            """{"control":"TextBox","parent":"<StackPanel FlowDirection=\"RightToLeft\" Orientation=\"Horizontal\">{child}</StackPanel>","width":390,"height":60,"xaml":"<TextBox {a} Text=\"Save\" />"}""",
            """{"control":"NumericUpDown","parent":"<StackPanel FlowDirection=\"RightToLeft\" Orientation=\"Horizontal\">{child}</StackPanel>","width":390,"height":60,"xaml":"<NumericUpDown {a} Value=\"1234567890\" />"}""",
            """{"control":"Border","parent":"<StackPanel FlowDirection=\"RightToLeft\" Orientation=\"Horizontal\">{child}</StackPanel>","width":390,"height":60,"xaml":"<Border {a} Padding=\"20,0,0,0\" Background=\"#ddd\"><TextBlock Text=\"Save\" /></Border>"}""",
            """{"control":"TextBlock","parent":"<StackPanel FlowDirection=\"RightToLeft\" Orientation=\"Horizontal\">{child}</StackPanel>","width":390,"height":60,"xaml":"<TextBlock {a} Padding=\"20,0,0,0\" Background=\"#ddd\" Text=\"Save\" />"}""",
            """{"control":"Border","parent":"<StackPanel FlowDirection=\"RightToLeft\" Orientation=\"Horizontal\">{child}</StackPanel>","width":390,"height":60,"xaml":"<Border {a} Margin=\"30,0,0,0\" Background=\"#ddd\"><TextBlock Text=\"Save\" /></Border>"}""");

    [Fact]
    [Trait("AC", "TEXT-248")]
    public Task ATextAlignedLeftStaysAtItsLeftInARightToLeftFlowAsync() =>
        HoldsAsync(
            """{"control":"TextBlock","parent":"<StackPanel FlowDirection=\"RightToLeft\">{child}</StackPanel>","width":390,"height":60,"xaml":"<TextBlock {a} Width=\"200\" TextAlignment=\"Left\" Background=\"#ddd\" Text=\"Save\" />"}""",
            """{"control":"TextBox","parent":"<StackPanel FlowDirection=\"RightToLeft\">{child}</StackPanel>","width":390,"height":60,"xaml":"<TextBox {a} Width=\"200\" TextAlignment=\"Left\" Text=\"Save\" />"}""",
            """{"control":"TextBlock","parent":"<StackPanel FlowDirection=\"RightToLeft\">{child}</StackPanel>","width":390,"height":60,"xaml":"<TextBlock {a} Width=\"200\" Background=\"#ddd\" Text=\"Save\" />"}""");

    [Fact]
    [Trait("AC", "LAYOUT-302")]
    public Task AStackPanelsNegativeSpacingOverlapsItsChildrenAsync() =>
        HoldsAsync(
            """{"control":"StackPanel","parent":"<Panel>{child}</Panel>","width":390,"height":300,"xaml":"<StackPanel {a} Orientation=\"Horizontal\" Spacing=\"-6\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\"><Border IsVisible=\"False\" Width=\"40\" Height=\"30\" Background=\"Gray\" /><Border Width=\"40\" Height=\"30\" Background=\"Red\" /><Border Width=\"40\" Height=\"30\" Margin=\"4,0,0,0\" Background=\"Blue\" /><Border Width=\"40\" Height=\"30\" Background=\"Green\" /></StackPanel>"}""",
            """{"control":"StackPanel","parent":"<Panel>{child}</Panel>","width":390,"height":300,"xaml":"<StackPanel {a} Spacing=\"-6\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\"><Border IsVisible=\"False\" Width=\"40\" Height=\"30\" Background=\"Gray\" /><Border Width=\"40\" Height=\"30\" Background=\"Red\" /><Border Width=\"40\" Height=\"30\" Margin=\"0,4,0,0\" Background=\"Blue\" /><Border Width=\"40\" Height=\"30\" Background=\"Green\" /></StackPanel>"}""",
            """{"control":"StackPanel","parent":"<Panel FlowDirection=\"RightToLeft\">{child}</Panel>","width":390,"height":300,"xaml":"<StackPanel {a} Orientation=\"Horizontal\" Spacing=\"-6\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\"><Border IsVisible=\"False\" Width=\"40\" Height=\"30\" Background=\"Gray\" /><Border Width=\"40\" Height=\"30\" Background=\"Red\" /><Border Width=\"40\" Height=\"30\" Margin=\"4,0,0,0\" Background=\"Blue\" /><Border Width=\"40\" Height=\"30\" Background=\"Green\" /></StackPanel>"}""",
            """{"control":"ReversibleStackPanel","parent":"<Panel>{child}</Panel>","width":390,"height":300,"xaml":"<ReversibleStackPanel {a} ReverseOrder=\"True\" Orientation=\"Horizontal\" Spacing=\"-6\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\"><Border IsVisible=\"False\" Width=\"40\" Height=\"30\" Background=\"Gray\" /><Border Width=\"40\" Height=\"30\" Background=\"Red\" /><Border Width=\"40\" Height=\"30\" Margin=\"4,0,0,0\" Background=\"Blue\" /><Border Width=\"40\" Height=\"30\" Background=\"Green\" /></ReversibleStackPanel>"}""",
            """{"control":"ItemsControl","parent":"<Panel>{child}</Panel>","width":390,"height":300,"xaml":"<ItemsControl {a} ItemsSource=\"{Binding Rows}\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\"><ItemsControl.ItemsPanel><ItemsPanelTemplate><StackPanel Orientation=\"Horizontal\" Spacing=\"-6\" /></ItemsPanelTemplate></ItemsControl.ItemsPanel><ItemsControl.ItemTemplate><DataTemplate><Border Width=\"40\" Height=\"30\" Background=\"Red\" BorderBrush=\"Black\" BorderThickness=\"1\" /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>"}""",
            """{"control":"ListBox","parent":"<Panel>{child}</Panel>","width":390,"height":300,"xaml":"<ListBox {a} ItemsSource=\"{Binding Rows}\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\"><ListBox.ItemsPanel><ItemsPanelTemplate><StackPanel Orientation=\"Horizontal\" Spacing=\"-6\" /></ItemsPanelTemplate></ListBox.ItemsPanel><ListBox.ItemTemplate><DataTemplate><Border Width=\"40\" Height=\"30\" Background=\"Red\" BorderBrush=\"Black\" BorderThickness=\"1\" /></DataTemplate></ListBox.ItemTemplate></ListBox>"}""");

    [Fact]
    [Trait("AC", "LAYOUT-304")]
    public async Task AChildsMarginBoundFromTheModelAddsANegativeStackSpacingAsync()
    {
        await HoldsAsync(
            """{"control":"Border","parent":"<StackPanel Orientation=\"Horizontal\" Spacing=\"-6\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\"><Border Width=\"40\" Height=\"30\" Background=\"Red\" />{child}</StackPanel>","width":390,"height":300,"source":"bound","sets":["Margin=4,0,0,0"],"xaml":"<Border {a} Width=\"40\" Height=\"30\" Background=\"Blue\" />"}""",
            """{"control":"Border","parent":"<StackPanel Spacing=\"-6\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\"><Border Width=\"40\" Height=\"30\" Background=\"Red\" />{child}</StackPanel>","width":390,"height":300,"source":"bound","sets":["Margin=0,4,0,0"],"xaml":"<Border {a} Width=\"40\" Height=\"30\" Background=\"Blue\" />"}""",
            """{"control":"Border","parent":"<Panel FlowDirection=\"RightToLeft\"><StackPanel Orientation=\"Horizontal\" Spacing=\"-6\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\"><Border Width=\"40\" Height=\"30\" Background=\"Red\" />{child}</StackPanel></Panel>","width":390,"height":300,"source":"bound","sets":["Margin=4,0,0,0"],"xaml":"<Border {a} Width=\"40\" Height=\"30\" Background=\"Blue\" />"}""",
            """{"control":"TextBox","parent":"<StackPanel Orientation=\"Horizontal\" Spacing=\"-6\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\"><Border Width=\"40\" Height=\"30\" Background=\"Red\" />{child}</StackPanel>","width":390,"height":300,"source":"bound","sets":["Margin=4,0,0,0"],"xaml":"<TextBox {a} Width=\"90\" Text=\"Save\" />"}""");
        var page = await fixture.PlansLikeAvaloniaAsync("""<StackPanel Orientation="Horizontal" Spacing="-6"><Border Width="40" Height="30" Background="Red" /><Border Width="40" Height="30" Background="Blue" Margin="{Binding Margin}" /></StackPanel>""", Models.Nudge.Start, Models.Nudge.Wide);

        Assert.Contains("margin-inline-start:calc(4px + var(--so,0px))", EngineFixture.Body(page, Models.Nudge.Start), StringComparison.Ordinal);
        Assert.Contains("margin-inline-start:calc(10px + var(--so,0px))", EngineFixture.Body(page, Models.Nudge.Wide), StringComparison.Ordinal);

        var field = await fixture.CompileAsync("""<StackPanel Orientation="Horizontal" Spacing="-6"><Border Width="40" Height="30" Background="Red" /><TextBox Width="90" Margin="{Binding Nudge}" Text="{Binding Name}" /></StackPanel>""", new Models.FadedRegistration());
        Assert.Matches("<div class=\"wb[^\"]*\" style=\"margin:0px 0px 0px 4px;margin-inline:4px 0px;margin-inline-start:calc\\(4px \\+ var\\(--so,0px\\)\\)\"><label (?![^>]*style=)[^>]*><input (?![^>]*style=)", EngineFixture.Body(field, Models.FadedRegistration.Invalid()));
    }

    [Fact]
    [Trait("AC", "LAYOUT-305")]
    public Task AChildWhoseFlowTurnsOverlapsInItsStacksSpaceAsync() =>
        HoldsAsync(
            """{"control":"Border","parent":"<StackPanel Orientation=\"Horizontal\" Spacing=\"-6\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\"><Border Width=\"40\" Height=\"30\" Background=\"Red\" />{child}</StackPanel>","width":390,"height":300,"xaml":"<Border {a} FlowDirection=\"RightToLeft\" Width=\"40\" Height=\"30\" Background=\"Blue\" />"}""",
            """{"control":"Border","parent":"<StackPanel Orientation=\"Horizontal\" Spacing=\"-6\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\"><Border Width=\"40\" Height=\"30\" Background=\"Red\" />{child}</StackPanel>","width":390,"height":300,"xaml":"<Border {a} FlowDirection=\"RightToLeft\" Margin=\"12,0,0,0\" Width=\"40\" Height=\"30\" Background=\"Blue\" />"}""",
            """{"control":"Border","parent":"<StackPanel Orientation=\"Horizontal\" Spacing=\"-6\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\"><Border Width=\"40\" Height=\"30\" Background=\"Red\" />{child}</StackPanel>","width":390,"height":300,"source":"bound","sets":["Margin=12,0,0,0"],"xaml":"<Border {a} FlowDirection=\"RightToLeft\" Width=\"40\" Height=\"30\" Background=\"Blue\" />"}""",
            """{"control":"Border","parent":"<Panel FlowDirection=\"RightToLeft\"><StackPanel Orientation=\"Horizontal\" Spacing=\"-6\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\"><Border Width=\"40\" Height=\"30\" Background=\"Red\" />{child}</StackPanel></Panel>","width":390,"height":300,"xaml":"<Border {a} FlowDirection=\"LeftToRight\" Width=\"40\" Height=\"30\" Background=\"Blue\" />"}""",
            """{"control":"Border","parent":"<Panel FlowDirection=\"RightToLeft\"><StackPanel Orientation=\"Horizontal\" Spacing=\"-6\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\"><Border Width=\"40\" Height=\"30\" Background=\"Red\" />{child}</StackPanel></Panel>","width":390,"height":300,"xaml":"<Border {a} FlowDirection=\"LeftToRight\" Margin=\"12,0,0,0\" Width=\"40\" Height=\"30\" Background=\"Blue\" />"}""");

    [Fact]
    [Trait("AC", "LAYOUT-306")]
    public Task AStretchedOnlyChildItsMaximumHeightHoldsBelowItsSlotIsCenteredInItAsync() =>
        HoldsAsync(
            """{"control":"Image","parent":"scroll","width":390,"sets":["MaxHeight=24"]}""",
            """{"control":"Image","parent":"scroll","width":390,"sets":["MaxHeight=24","Margin=10,4"]}""",
            """{"control":"Border","parent":"scroll","width":390,"sets":["MaxHeight=24"]}""");

    [Fact]
    [Trait("AC", "LAYOUT-310")]
    public Task ABottomAlignedControlWithABoundMarginInAScrollViewerSitsAtTheBottomOfItsViewportAsync() =>
        HoldsAsync(
            """{"control":"Button","parent":"scroll","width":390,"content":"long","source":"bound","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Right","VerticalAlignment=Bottom","Margin=10,4","ClipToBounds=True","HorizontalContentAlignment=Right","VerticalContentAlignment=Bottom","Padding=0"]}""",
            """{"control":"CheckBox","parent":"scroll","width":390,"content":"long","source":"bound","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Right","VerticalAlignment=Bottom","Margin=10,4","ClipToBounds=True","HorizontalContentAlignment=Right","VerticalContentAlignment=Bottom","Padding=0"]}""",
            """{"control":"GroupBox","parent":"scroll","width":390,"content":"long","source":"bound","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Right","VerticalAlignment=Bottom","Margin=10,4","ClipToBounds=True","HorizontalContentAlignment=Right","VerticalContentAlignment=Bottom","Padding=0"]}""",
            """{"control":"Label","parent":"scroll","width":390,"content":"long","source":"bound","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Right","VerticalAlignment=Bottom","Margin=10,4","ClipToBounds=True","HorizontalContentAlignment=Right","VerticalContentAlignment=Bottom","Padding=0"]}""",
            """{"control":"ScrollViewer","parent":"scroll","width":390,"content":"long","source":"bound","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Right","VerticalAlignment=Bottom","Margin=10,4","ClipToBounds=True","HorizontalContentAlignment=Right","VerticalContentAlignment=Bottom","Padding=0"]}""",
            """{"control":"ToggleSwitch","parent":"scroll","width":390,"content":"long","source":"bound","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Right","VerticalAlignment=Bottom","Margin=10,4","ClipToBounds=True","HorizontalContentAlignment=Right","VerticalContentAlignment=Bottom","Padding=0"]}""");

    [Fact]
    [Trait("AC", "LAYOUT-311")]
    public Task AnAlignedControlIsArrangedNoTallerThanItsParentsRoomAsync() =>
        HoldsAsync(
            """{"control":"ToggleSwitch","parent":"border","width":1600,"content":"short","source":"style","sets":["HorizontalAlignment=Left","VerticalAlignment=Top","ClipToBounds=False","HorizontalContentAlignment=Left","Padding=14,6"]}""",
            """{"control":"ToggleSwitch","parent":"border","width":1600,"content":"short","source":"local","sets":["HorizontalAlignment=Right","VerticalAlignment=Bottom","ClipToBounds=True","HorizontalContentAlignment=Right","VerticalContentAlignment=Center","Padding=0"]}""",
            """{"control":"ToggleSwitch","parent":"border","width":1600,"content":"short","source":"query","sets":["VerticalContentAlignment=Stretch"]}""",
            """{"control":"Calendar","parent":"border","width":390,"content":"short","source":"query","sets":["HorizontalAlignment=Stretch","VerticalAlignment=Bottom"]}""",
            """{"control":"Calendar","parent":"border","width":1600,"content":"short","source":"style","sets":["HorizontalAlignment=Left","VerticalAlignment=Center","ClipToBounds=False"]}""",
            """{"control":"TabControl","parent":"border","width":1600,"content":"short","source":"style","sets":["HorizontalAlignment=Left","VerticalAlignment=Bottom","ClipToBounds=False","Padding=14,6"]}""");

    private Task HoldsAsync(params string[] cases) => HoldsAsync([], cases);

    private async Task HoldsAsync(ImmutableArray<Limit> limits, string[] cases)
    {
        var matrix = await Matrix.ShippedAsync();
        var tests = matrix.Written($"[{string.Join(',', cases.Select((c, i) => c.Insert(1, $"\"id\":\"case-{i}\",")))}]");

        var results = await ConformanceRun.RunAsync(fixture, tests, limits, TestContext.Current.CancellationToken);

        Assert.All(results, r => Assert.True(r.Failures.IsEmpty && r.Status != "harness", $"{r.Case.Summary}: {string.Join("; ", r.Failures)}\n{r.Case.Repro()}"));
    }

    private async Task HoldsWithinLimitsAsync(params string[] cases) => await HoldsAsync(await Limit.ShippedAsync(), cases);
}
