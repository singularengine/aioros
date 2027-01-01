using Aioros.Avalonia.Tests.Controls;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;
using Microsoft.Playwright;

namespace Aioros.Avalonia.Tests.Conformance;

/// <summary>Right-to-left placement, compared with Avalonia's mirrored render: canvases, relative panels, transforms, popups and split views.</summary>
public sealed class RightToLeftCaseTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "LAYOUT-296")]
    public Task ACanvasChildIsPlacedFromItsRightEdgeInARightToLeftCanvasAsync() =>
        HoldsAsync(
            """{"control":"Canvas","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<Canvas {a} FlowDirection=\"RightToLeft\" Height=\"100\"><Border Canvas.Left=\"20\" Canvas.Top=\"10\" Width=\"40\" Height=\"20\" Background=\"#c44\" /><TextBlock Canvas.Left=\"100\" Canvas.Top=\"40\" Text=\"Save\" /></Canvas>"}""",
            """{"control":"Canvas","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<Canvas {a} FlowDirection=\"RightToLeft\" Height=\"100\"><Border Canvas.Right=\"30\" Canvas.Top=\"10\" Width=\"40\" Height=\"20\" Background=\"#c44\" /></Canvas>"}""",
            """{"control":"Canvas","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<Canvas {a} FlowDirection=\"RightToLeft\" Height=\"100\"><Border FlowDirection=\"LeftToRight\" Canvas.Left=\"20\" Canvas.Top=\"10\" Width=\"40\" Height=\"20\" Background=\"#c44\"><Border Width=\"10\" HorizontalAlignment=\"Left\" Background=\"Blue\" /></Border></Canvas>"}""",
            """{"control":"StackPanel","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<StackPanel {a} FlowDirection=\"RightToLeft\"><Canvas Height=\"100\"><Border Canvas.Left=\"20\" Canvas.Top=\"10\" Width=\"40\" Height=\"20\" Background=\"#c44\" /></Canvas></StackPanel>"}""");

    [Fact]
    [Trait("AC", "LAYOUT-297")]
    public Task ARelativePanelsAnchorsAndOffsetsAreMirroredInARightToLeftPanelAsync() =>
        HoldsAsync(
            """{"control":"RelativePanel","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<RelativePanel {a} FlowDirection=\"RightToLeft\" Width=\"300\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\"><Border x:Name=\"a\" Width=\"60\" Height=\"30\" Background=\"#c44\" /><Border RelativePanel.RightOf=\"a\" Width=\"50\" Height=\"30\" Background=\"Blue\" /><Border RelativePanel.AlignRightWithPanel=\"True\" RelativePanel.Below=\"a\" Width=\"40\" Height=\"20\" Background=\"Green\" /><TextBlock RelativePanel.Below=\"a\" Text=\"Save\" /></RelativePanel>"}""",
            """{"control":"RelativePanel","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<RelativePanel {a} FlowDirection=\"RightToLeft\" Width=\"300\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\"><Border x:Name=\"a\" Width=\"60\" Height=\"30\" Margin=\"10,0,0,0\" Background=\"#c44\" /><Border RelativePanel.RightOf=\"a\" Margin=\"15,0,0,0\" Width=\"50\" Height=\"30\" Background=\"Blue\" /></RelativePanel>"}""");

    [Fact]
    [Trait("AC", "LAYOUT-298")]
    public Task ARenderTransformIsMirroredInARightToLeftParentAndNotWhereTheFlowTurnsAsync() =>
        HoldsAsync(
            """{"control":"StackPanel","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<StackPanel {a} FlowDirection=\"RightToLeft\"><Border Width=\"60\" Height=\"30\" HorizontalAlignment=\"Left\" Background=\"#c44\"><Border.RenderTransform><TranslateTransform X=\"30\" Y=\"5\" /></Border.RenderTransform></Border></StackPanel>"}""",
            """{"control":"StackPanel","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<StackPanel {a} FlowDirection=\"RightToLeft\" Margin=\"0,40,0,0\"><Border Width=\"60\" Height=\"30\" HorizontalAlignment=\"Left\" RenderTransformOrigin=\"0,0\" Background=\"#c44\"><Border.RenderTransform><RotateTransform Angle=\"30\" /></Border.RenderTransform></Border></StackPanel>"}""",
            """{"control":"StackPanel","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<StackPanel {a} FlowDirection=\"RightToLeft\"><Border Width=\"60\" Height=\"30\" HorizontalAlignment=\"Left\" RenderTransform=\"skewX(20deg) translateX(10px)\" Background=\"#c44\"><Border Width=\"10\" HorizontalAlignment=\"Left\" Background=\"Blue\" /></Border></StackPanel>"}""",
            """{"control":"StackPanel","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<StackPanel {a}><Border FlowDirection=\"RightToLeft\" Width=\"60\" Height=\"30\" HorizontalAlignment=\"Left\" Background=\"#c44\"><Border.RenderTransform><TranslateTransform X=\"30\" /></Border.RenderTransform><Border Width=\"10\" HorizontalAlignment=\"Left\" Background=\"Blue\" /></Border></StackPanel>"}""");

    [Fact]
    [Trait("AC", "LAYOUT-299")]
    public Task ALayoutTransformIsMirroredInARightToLeftControlAsync() =>
        HoldsAsync(
            """{"control":"StackPanel","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<StackPanel {a} FlowDirection=\"RightToLeft\"><LayoutTransformControl HorizontalAlignment=\"Left\"><LayoutTransformControl.LayoutTransform><SkewTransform AngleX=\"20\" /></LayoutTransformControl.LayoutTransform><Border Width=\"80\" Height=\"40\" Background=\"#ddd\"><Border Width=\"20\" Height=\"20\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\" Background=\"#c44\" /></Border></LayoutTransformControl></StackPanel>"}""",
            """{"control":"StackPanel","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<StackPanel {a} FlowDirection=\"RightToLeft\"><LayoutTransformControl HorizontalAlignment=\"Left\"><LayoutTransformControl.LayoutTransform><RotateTransform Angle=\"90\" /></LayoutTransformControl.LayoutTransform><Border Width=\"80\" Height=\"40\" Background=\"#ddd\"><Border Width=\"20\" Height=\"20\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\" Background=\"#c44\" /></Border></LayoutTransformControl></StackPanel>"}""",
            """{"control":"StackPanel","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<StackPanel {a} FlowDirection=\"RightToLeft\"><LayoutTransformControl HorizontalAlignment=\"Left\"><LayoutTransformControl.LayoutTransform><ScaleTransform ScaleX=\"0.5\" ScaleY=\"0.5\" /></LayoutTransformControl.LayoutTransform><Border Width=\"80\" Height=\"40\" Background=\"#ddd\"><Border Width=\"20\" Height=\"20\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\" Background=\"#c44\" /></Border></LayoutTransformControl></StackPanel>"}""",
            """{"control":"StackPanel","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<StackPanel {a}><LayoutTransformControl HorizontalAlignment=\"Left\"><LayoutTransformControl.LayoutTransform><RotateTransform Angle=\"90\" /></LayoutTransformControl.LayoutTransform><Border Width=\"80\" Height=\"40\" Background=\"#ddd\"><Border Width=\"20\" Height=\"20\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\" Background=\"#c44\" /></Border></LayoutTransformControl></StackPanel>"}""");

    [Fact]
    [Trait("AC", "NAVIGATION-158")]
    public Task ASplitViewsSidePaneIsAtTheMirroredEdgeInARightToLeftFlowAsync() =>
        HoldsAsync(
            """{"control":"SplitView","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<SplitView {a} FlowDirection=\"RightToLeft\" Height=\"100\" IsPaneOpen=\"True\" DisplayMode=\"Inline\" OpenPaneLength=\"100\"><SplitView.Pane><Border Background=\"Red\" /></SplitView.Pane><Border Background=\"#ddd\" /></SplitView>"}""",
            """{"control":"SplitView","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<SplitView {a} FlowDirection=\"RightToLeft\" Height=\"100\" IsPaneOpen=\"True\" DisplayMode=\"Inline\" PanePlacement=\"Right\" OpenPaneLength=\"100\"><SplitView.Pane><Border Background=\"Red\" /></SplitView.Pane><Border Background=\"#ddd\" /></SplitView>"}""",
            """{"control":"Panel","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<Panel {a} FlowDirection=\"RightToLeft\"><SplitView Height=\"100\" IsPaneOpen=\"True\" DisplayMode=\"Overlay\" OpenPaneLength=\"100\"><SplitView.Pane><Border Background=\"Red\" /></SplitView.Pane><Border Background=\"#ddd\" /></SplitView></Panel>"}""");

    [Fact]
    [Trait("AC", "LAYOUT-300")]
    public async Task AControlWhoseFlowTurnsKeepsItsMarginWhereItsParentLaysItOutAsync()
    {
        await HoldsAsync("""{"control":"StackPanel","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<StackPanel {a}><Border FlowDirection=\"RightToLeft\" Margin=\"40,0,0,0\" Width=\"60\" Height=\"30\" HorizontalAlignment=\"Left\" Background=\"#c44\" /><StackPanel FlowDirection=\"RightToLeft\"><Border FlowDirection=\"LeftToRight\" Margin=\"40,0,0,0\" Width=\"60\" Height=\"30\" HorizontalAlignment=\"Left\" Background=\"Blue\" /></StackPanel></StackPanel>"}""");
        var html = Shown(await fixture.CompileAsync("""<StackPanel><Border FlowDirection="RightToLeft" Margin="40,0,0,0" Width="60" Height="30" HorizontalAlignment="Left" /></StackPanel>"""));
        var model = new ConformanceValues { Margin = new global::Avalonia.Thickness(40, 0, 0, 0) };
        var page = await fixture.CompileAsync("""<StackPanel><Border FlowDirection="RightToLeft" Margin="{Binding Margin}" Width="60" Height="30" HorizontalAlignment="Left" /></StackPanel>""", model);

        Assert.Contains("margin-inline:0px 40px", html, StringComparison.Ordinal);
        Assert.Contains("margin-inline:0px 40px", EngineFixture.Body(page, model), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "LAYOUT-301")]
    public async Task FrozenColumnsAColorSliderAndATipsArrowFollowARightToLeftFlowAsync()
    {
        var model = new GridShelf();
        var grid = Shown(await fixture.CompileAsync("""
            <DataGrid FlowDirection="RightToLeft" ItemsSource="{Binding Many}" IsReadOnly="True" AutoGenerateColumns="False" FrozenColumnCount="1" Width="300" Height="300">
              <DataGrid.Columns>
                <DataGridTextColumn Header="Name" Binding="{Binding Name}" Width="150" x:DataType="m:GridItem" />
                <DataGridTextColumn Header="Raw" Binding="{Binding Raw}" Width="150" x:DataType="m:GridItem" />
              </DataGrid.Columns>
            </DataGrid>
            """, model), model);
        var slider = await fixture.HtmlAsync("""<ColorSlider FlowDirection="RightToLeft" ColorComponent="Component1" ColorModel="Hsva" Color="#00ffff" Width="200" />""");
        var ltr = await fixture.HtmlAsync("""<ColorSlider ColorComponent="Component1" ColorModel="Hsva" Color="#00ffff" Width="200" />""");

        Assert.Contains("tbody>tr>td:nth-child(2){position:sticky;right:0px;", grid, StringComparison.Ordinal);
        Assert.Contains("thead th:nth-child(1){right:0px;", grid, StringComparison.Ordinal);
        Assert.Contains("linear-gradient(to left,", slider, StringComparison.Ordinal);
        Assert.Matches("position:absolute;top:calc\\(50% - [0-9.]+px\\);right:calc\\(", slider);
        Assert.Contains("linear-gradient(to right,", ltr, StringComparison.Ordinal);
        Assert.Matches("position:absolute;top:calc\\(50% - [0-9.]+px\\);left:calc\\(", ltr);
    }

    [Fact]
    [Trait("AC", "MOTION-116")]
    public async Task ACanvasChildsAnimatedPlaceMovesOnTheMirroredSideInARightToLeftCanvasAsync()
    {
        await HoldsAsync("""{"control":"Canvas","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<Canvas {a} FlowDirection=\"RightToLeft\" Height=\"100\"><Canvas.Styles><Style Selector=\"Border.m\"><Style.Animations><Animation Duration=\"0:2:6\" IterationCount=\"Infinite\"><KeyFrame Cue=\"0%\"><Setter Property=\"Canvas.Left\" Value=\"20\" /></KeyFrame><KeyFrame Cue=\"100%\"><Setter Property=\"Canvas.Left\" Value=\"300\" /></KeyFrame></Animation></Style.Animations></Style></Canvas.Styles><Border Classes=\"m\" Canvas.Top=\"10\" Width=\"40\" Height=\"20\" Background=\"#c44\" /></Canvas>"}""");
        var animated = Shown(await fixture.CompileAsync(Animated("RightToLeft")));
        var ltr = Shown(await fixture.CompileAsync(Animated("LeftToRight")));
        var eased = Shown(await fixture.CompileAsync("""
            <Canvas FlowDirection="RightToLeft" Height="100"><Border Canvas.Left="20" Width="40" Height="20"><Border.Transitions><Transitions><DoubleTransition Property="Canvas.Left" Duration="0:0:0.3" /></Transitions></Border.Transitions></Border></Canvas>
            """));

        Assert.Contains("0%{right:20px;}100%{right:300px;}", animated, StringComparison.Ordinal);
        Assert.Contains("0%{left:20px;}100%{left:300px;}", ltr, StringComparison.Ordinal);
        Assert.Contains("transition:right 300ms", eased, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-157")]
    public async Task APopupIsPlacedOnTheMirroredSideInARightToLeftFlowAsync()
    {
        await HoldsAsync(
            """{"control":"StackPanel","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<StackPanel {a} FlowDirection=\"RightToLeft\" Margin=\"120,20,0,0\" HorizontalAlignment=\"Left\"><Button x:Name=\"t\" Content=\"Save\" /><Popup IsOpen=\"True\" PlacementTarget=\"{Binding #t}\" Placement=\"Right\"><Border Width=\"50\" Height=\"30\" Background=\"#c44\" /></Popup></StackPanel>"}""",
            """{"control":"StackPanel","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<StackPanel {a} FlowDirection=\"RightToLeft\" Margin=\"120,20,0,0\" HorizontalAlignment=\"Left\"><Button x:Name=\"t\" Content=\"Save a longer label\" /><Popup IsOpen=\"True\" PlacementTarget=\"{Binding #t}\" Placement=\"BottomEdgeAlignedLeft\"><Border Width=\"50\" Height=\"30\" Background=\"#c44\" /></Popup></StackPanel>"}""",
            """{"control":"StackPanel","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<StackPanel {a} FlowDirection=\"RightToLeft\" Margin=\"150,20,0,0\" HorizontalAlignment=\"Left\"><Button x:Name=\"t\" Content=\"Save\" /><Popup IsOpen=\"True\" PlacementTarget=\"{Binding #t}\" Placement=\"Bottom\" HorizontalOffset=\"30\"><Border Width=\"50\" Height=\"30\" Background=\"#c44\" /></Popup></StackPanel>"}""",
            """{"control":"StackPanel","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<StackPanel {a} FlowDirection=\"RightToLeft\" Margin=\"150,20,0,0\" HorizontalAlignment=\"Left\"><Button x:Name=\"t\" Content=\"Save\" /><Popup IsOpen=\"True\" PlacementTarget=\"{Binding #t}\" Placement=\"AnchorAndGravity\" PlacementAnchor=\"TopRight\" PlacementGravity=\"BottomRight\"><Border Width=\"50\" Height=\"30\" Background=\"#c44\" /></Popup></StackPanel>"}""",
            """{"control":"StackPanel","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<StackPanel {a} Margin=\"150,20,0,0\" HorizontalAlignment=\"Left\"><Button x:Name=\"t\" Content=\"Save\" /><Popup IsOpen=\"True\" PlacementTarget=\"{Binding #t}\" Placement=\"AnchorAndGravity\" PlacementAnchor=\"TopRight\" PlacementGravity=\"BottomRight\"><Border Width=\"50\" Height=\"30\" Background=\"#c44\" /></Popup></StackPanel>"}""",
            """{"control":"StackPanel","parent":"<Panel>{child}</Panel>","width":390,"height":120,"xaml":"<StackPanel {a} Margin=\"150,20,0,0\" HorizontalAlignment=\"Left\"><Button x:Name=\"t\" Content=\"Save\" /><Popup IsOpen=\"True\" PlacementTarget=\"{Binding #t}\" Placement=\"AnchorAndGravity\" PlacementAnchor=\"BottomLeft\" PlacementGravity=\"BottomRight\"><Border Width=\"50\" Height=\"30\" Background=\"#c44\" /></Popup></StackPanel>"}""");
        var menu = await fixture.HtmlAsync("""
            <Menu FlowDirection="RightToLeft">
              <MenuItem Header="Edit">
                <MenuItem Header="Find">
                  <MenuItem Header="Next" a:Web.Href="/next" />
                </MenuItem>
              </MenuItem>
            </Menu>
            """);

        Assert.Contains("position-area:bottom span-left;", menu, StringComparison.Ordinal);
        Assert.Contains("position-area:left span-bottom;", menu, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-159")]
    public async Task AToolTipAndAContextMenuPlacedAtThePointerOpenTowardTheLeftInARightToLeftFlowAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel FlowDirection="RightToLeft" Width="300" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Border Height="100" Background="LightGray" ToolTip.Tip="Early shift" ToolTip.ShowDelay="0" />
              <Border Height="100" Background="Gray">
                <Border.ContextMenu><ContextMenu><MenuItem Header="Copy" /></ContextMenu></Border.ContextMenu>
              </Border>
            </StackPanel>
            """);

        var (tip, menu, edge) = await BrowserLayout.ClockedAsync(page, 500, 300, [Aioros.Targets.Ssr.Documents.OverlayScript.Bytes], static async tab =>
        {
            const string Box = "s => { const r = document.querySelector(s).getBoundingClientRect(); return [r.left, r.right, r.top]; }";
            await tab.Mouse.MoveAsync(200, 40);
            await tab.WaitForFunctionAsync("getComputedStyle(document.querySelector('[role=tooltip]')).visibility === 'visible'");
            var tip = await tab.EvaluateAsync<double[]>(Box, "[role=tooltip]");
            await tab.Mouse.ClickAsync(200, 140, new() { Button = MouseButton.Right });
            var menu = await tab.EvaluateAsync<double[]>(Box, "[role=menu]");
            await tab.Keyboard.PressAsync("Escape");
            await tab.Mouse.ClickAsync(5, 140, new() { Button = MouseButton.Right });
            return (tip, menu, await tab.EvaluateAsync<double[]>(Box, "[role=menu]"));
        });

        Assert.InRange(tip[1], 189, 201);
        Assert.True(tip[0] < 190, string.Join(',', tip));
        Assert.InRange(tip[2], 60, 72);
        Assert.Equal(201, menu[1], 1);
        Assert.Equal(140, menu[2], 1);
        Assert.Equal(5, edge[0], 1);
    }

    private static string Shown(CompiledPage page, params object?[] models) => page.Css + EngineFixture.Body(page, models);

    private static string Animated(string flow) => $$"""
        <Canvas FlowDirection="{{flow}}" Height="100">
          <Canvas.Styles><Style Selector="Border.m"><Style.Animations><Animation Duration="0:2:6" IterationCount="Infinite"><KeyFrame Cue="0%"><Setter Property="Canvas.Left" Value="20" /></KeyFrame><KeyFrame Cue="100%"><Setter Property="Canvas.Left" Value="300" /></KeyFrame></Animation></Style.Animations></Style></Canvas.Styles>
          <Border Classes="m" Width="40" Height="20" />
        </Canvas>
        """;

    private async Task HoldsAsync(params string[] cases)
    {
        var matrix = await Matrix.ShippedAsync();
        var tests = matrix.Written($"[{string.Join(',', cases.Select((c, i) => c.Insert(1, $"\"id\":\"case-{i}\",")))}]");

        var results = await ConformanceRun.RunAsync(fixture, tests, [], TestContext.Current.CancellationToken);

        Assert.All(results, r => Assert.True(r.Failures.IsEmpty && r.Status != "harness", $"{r.Case.Summary}: {string.Join("; ", r.Failures)}\n{r.Case.Repro()}"));
    }
}
