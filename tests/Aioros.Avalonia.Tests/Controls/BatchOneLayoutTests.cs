using System.Collections.Immutable;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Documents;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>The layouts and drawings the lab's control batch 1 found drawn wrong: Kiln, Trailhead, Dockside, Shelf, Stitch, Parcel.</summary>
public sealed class BatchOneLayoutTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "MEDIA-275")]
    public async Task AHorizontalLineIsDrawnAsync()
    {
        const string Body = """
            <Canvas Width="300" Height="60" Background="White" HorizontalAlignment="Left" VerticalAlignment="Top">
              <TextBlock Text="x" />
              <Line StartPoint="0,0" EndPoint="300,0" Canvas.Top="30" Stroke="Red" StrokeThickness="4" />
            </Canvas>
            """;
        var page = await fixture.CompileAsync(Body, new Crew());

        var web = SkiaSharp.SKBitmap.Decode(await BrowserLayout.ScreenshotAsync(page, 320, 80));
        var desktop = SkiaSharp.SKBitmap.Decode(await fixture.CaptureAsync(Body, new Crew(), 320, 80));

        Assert.Equal(desktop.GetPixel(150, 30), web.GetPixel(150, 30));
        Assert.Equal(desktop.GetPixel(150, 40), web.GetPixel(150, 40));
        Assert.Equal("300x0", await BrowserLayout.EvaluateAsync(page, 320, 80, "(r => r.width + 'x' + Math.round(r.height + parseFloat(getComputedStyle(document.querySelector('svg')).marginBottom)))(document.querySelector('svg').getBoundingClientRect())"));
    }

    [Fact]
    [Trait("AC", "MEDIA-276")]
    public async Task AShrinkingViewboxInAWrappedCardShrinksAtANarrowWidthAsync()
    {
        const string Body = """
            <ScrollViewer VerticalScrollBarVisibility="Hidden">
            <StackPanel MaxWidth="1080" Margin="18,20" Spacing="22" HorizontalAlignment="Left">
            <TextBlock Text="Bisque" />
            <WrapPanel ItemSpacing="20" LineSpacing="20">
              <Border Padding="18" Background="#EEEEEE" BorderBrush="Gray" BorderThickness="1" CornerRadius="16" MaxWidth="666">
                <StackPanel Spacing="12">
                  <Grid ColumnDefinitions="*,Auto"><TextBlock Text="Firing curve" /><TextBlock Grid.Column="1" Text="11 h 12 min" /></Grid>
                  <Viewbox Stretch="Uniform" StretchDirection="DownOnly" HorizontalAlignment="Left">
                    <Canvas Width="620" Height="230" Background="Yellow">
                      <Line StartPoint="0,115" EndPoint="620,115" Stroke="Gray" StrokeThickness="1" />
                      <Line StartPoint="0,0" EndPoint="620,0" Canvas.Top="{Binding Level}" Stroke="Red" StrokeThickness="2" />
                    </Canvas>
                  </Viewbox>
                </StackPanel>
              </Border>
              <Border Width="260" Height="120" Background="#DDDDDD" CornerRadius="16" />
            </WrapPanel>
            </StackPanel>
            </ScrollViewer>
            """;
        Crew[] models = [new Crew(), new Crew { Level = 40 }];
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, models);
        var body = EngineFixture.Body(planned, models[1]);
        Assert.Contains("data-aioros-fit=\"u d a", body, StringComparison.Ordinal);

        var narrow = await BrowserLayout.ScriptedScreenshotAsync(planned, body, 390, 400, [FitScript.Bytes]);
        var wide = await BrowserLayout.ScriptedScreenshotAsync(planned, body, 900, 400, [FitScript.Bytes]);

        Assert.InRange(Pixels.Differing(await fixture.CaptureAsync(Body, models[1], 390, 400), narrow, 390, 400), 0, 0.01);
        Assert.InRange(Pixels.Differing(await fixture.CaptureAsync(Body, models[1], 900, 400), wide, 900, 400), 0, 0.01);
    }

    [Fact]
    [Trait("AC", "MEDIA-277")]
    public async Task AViewboxClipsWhatItsChildDrawsPastItsEdgesAsync()
    {
        const string Body = """
            <Viewbox Width="300" Height="100" Stretch="Uniform" Margin="20" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Canvas Width="200" Height="100" Background="Yellow">
                <Border Width="{Binding Level}" Height="20" Background="Green" />
                <Path Data="M0,50 L200,50" Stroke="Blue" StrokeThickness="40" StrokeLineCap="Round" />
              </Canvas>
            </Viewbox>
            """;
        Crew[] models = [new Crew(), new Crew { Level = 90 }];
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, models);
        var body = EngineFixture.Body(planned, models[1]);

        var web = await BrowserLayout.ScriptedScreenshotAsync(planned, body, 400, 160, [FitScript.Bytes]);

        Assert.InRange(Pixels.Differing(await fixture.CaptureAsync(Body, models[1], 400, 160), web, 400, 160), 0, 0.01);
    }

    [Fact]
    [Trait("AC", "TEXT-204")]
    public async Task AnEmptyTextKeepsOneLineOfHeightAsync()
    {
        const string Body = """
            <Grid RowDefinitions="Auto,Auto" Width="300" HorizontalAlignment="Left">
              <TextBlock Text="{Binding Name}" />
              <TextBlock Grid.Row="1" Text="after" />
            </Grid>
            """;
        var page = await fixture.CompileAsync(Body, new Crew { Name = string.Empty });

        var heights = await BrowserLayout.EvaluateAsync(page, 320, 80, "[...document.querySelectorAll('[class*=k]')].filter(e => e.children.length === 0).map(e => Math.round(e.getBoundingClientRect().height)).join()");

        Assert.Equal("17,17", heights);
    }

    [Fact]
    [Trait("AC", "LAYOUT-209")]
    public async Task AFractionalBorderIsRoundedAsAvaloniaRoundsItAsync()
    {
        const string Body = """
            <StackPanel Orientation="Horizontal" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Border Width="22" Height="22" BorderThickness="0.5" BorderBrush="Black" Background="Yellow" />
              <Border Width="22" Height="22" BorderThickness="1.5" BorderBrush="Black" Background="Yellow" />
              <Border Width="22" Height="22" BorderThickness="1" BorderBrush="Black" Background="Yellow" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body, new Crew());

        var web = await BrowserLayout.ScreenshotAsync(page, 100, 40);
        var widths = await BrowserLayout.EvaluateAsync(page, 100, 40, "[...document.querySelectorAll('[class*=k]')].filter(e => e.children.length === 0).map(e => getComputedStyle(e).borderTopWidth).join()");

        Assert.Equal("0px,2px,1px", widths);
        Assert.InRange(Pixels.Differing(await fixture.CaptureAsync(Body, new Crew(), 100, 40), web, 100, 40), 0, 0.01);
    }

    [Fact]
    [Trait("AC", "RANGES-175")]
    public async Task AProgressBarsOwnHeightWinsOverItsThemesAsync()
    {
        const string Body = """
            <StackPanel Width="300" HorizontalAlignment="Left" Spacing="10">
              <StackPanel.Styles>
                <Style Selector="ProgressBar.trip"><Setter Property="Height" Value="8" /><Setter Property="MinWidth" Value="0" /></Style>
                <Style Selector="ProgressBar.done"><Setter Property="Foreground" Value="Green" /></Style>
              </StackPanel.Styles>
              <Grid ColumnDefinitions="*,Auto"><ProgressBar Classes="trip" Value="40" VerticalAlignment="Center" /><TextBlock Grid.Column="1" Text="Out" /></Grid>
              <Grid ColumnDefinitions="*,Auto"><ProgressBar Classes="trip done" Value="100" VerticalAlignment="Center" /><TextBlock Grid.Column="1" Text="In" /></Grid>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body, new Crew());

        Assert.Equal("8,8", await BrowserLayout.EvaluateAsync(page, 320, 100, "[...document.querySelectorAll('progress')].map(e => Math.round(e.getBoundingClientRect().height)).join()"));
    }

    [Fact]
    [Trait("AC", "LAYOUT-210")]
    public async Task AStarColumnsTextIsClippedToItsCellAsync()
    {
        const string Body = """
            <Grid ColumnDefinitions="*,Auto" Width="220" Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top" Background="White">
              <TextBlock Text="Harbour district, berth eleven and the long quay" FontSize="16" />
              <Border Grid.Column="1" Width="60" Height="24" />
            </Grid>
            """;
        var page = await fixture.CompileAsync(Body, new Crew());

        var web = await BrowserLayout.ScreenshotAsync(page, 260, 50);

        var desktop = await fixture.CaptureAsync(Body, new Crew(), 260, 50);
        static int Inked(byte[] png, int from, int to) => Enumerable.Range(from, to - from).Sum(x => Enumerable.Range(10, 24).Count(y => Pixels.At(png, x, y) is var (r, g, b) && r + g + b < 600));

        Assert.Equal(0, Inked(desktop, 172, 228));
        Assert.Equal(0, Inked(web, 172, 228));
        Assert.InRange(Inked(desktop, 150, 170), 1, int.MaxValue);
        Assert.InRange(Inked(web, 150, 170), 1, int.MaxValue);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-141")]
    public async Task ANarrowPaneOpensInItsSplitViewAtItsPlacementAsync()
    {
        const string Body = """
            <DockPanel>
              <Border DockPanel.Dock="Top" Height="60" Background="Gray" />
              <SplitView IsPaneOpen="{Binding Open}" DisplayMode="Overlay" PanePlacement="Right" OpenPaneLength="300" PaneBackground="Green">
                <SplitView.Pane><TextBlock Text="Your box" /></SplitView.Pane>
                <TextBlock Text="Shop" />
              </SplitView>
            </DockPanel>
            """;
        var page = await fixture.CompileAsync(Body, new ShellModel(true));
        const string Script = "() => { const r = document.querySelector('aside').getBoundingClientRect(); return [r.left, r.top, r.width, r.height].map(Math.round).join(' '); }";

        Assert.Equal("90 60 300 540", await BrowserLayout.EvaluateAsync(page, EngineFixture.Body(page, new ShellModel(true)), 390, 600, Script));
        var web = await BrowserLayout.ScreenshotAsync(page, EngineFixture.Body(page, new ShellModel(true)), 390, 600);

        Assert.InRange(Pixels.Differing(await fixture.CaptureAsync(Body, new ShellModel(true), 390, 600), web, 390, 600), 0, 0.01);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-142")]
    public async Task ATreeItemsHeaderStretchesAcrossItsRowAsync()
    {
        const string Body = """
            <TreeView ItemsSource="{Binding Aisles}" Width="300" HorizontalAlignment="Left" VerticalAlignment="Top">
              <TreeView.Styles><Style Selector="TreeViewItem"><Setter Property="IsExpanded" Value="True" /></Style></TreeView.Styles>
              <TreeView.DataTemplates>
                <TreeDataTemplate DataType="m:Aisle" ItemsSource="{Binding Errands}">
                  <Grid ColumnDefinitions="*,Auto">
                    <TextBlock Text="{Binding Title}" />
                    <TextBlock Grid.Column="1" Text="{Binding Count}" Margin="8,0" />
                  </Grid>
                </TreeDataTemplate>
                <DataTemplate DataType="m:Errand"><TextBlock Text="{Binding Title}" /></DataTemplate>
              </TreeView.DataTemplates>
            </TreeView>
            """;
        var page = await fixture.CompileAsync(Body, Errands.Flat);
        static ImmutableSortedDictionary<string, long> Counts(IEnumerable<LaidOutText> texts) =>
            texts.Where(static text => text.Text.EndsWith(" chores", StringComparison.Ordinal)).ToImmutableSortedDictionary(static text => text.Text, static text => (long)Math.Round(text.X + text.Width), StringComparer.Ordinal);

        var desktop = Counts((await fixture.CaptureInAsync(Body, new CaptureOptions("light", 340, 200), Errands.Flat)).Texts);
        var web = Counts(await BrowserLayout.TextsAsync(page, EngineFixture.Body(page, Errands.Flat), 340, 200));

        Assert.Equal(2, desktop.Count);
        Assert.Equal(desktop.Keys, web.Keys);
        Assert.All(desktop, count => Assert.InRange(web[count.Key] - count.Value, -2, 2));
    }

    [Fact]
    [Trait("AC", "LAYOUT-211")]
    public async Task AButtonWithATooltipInAHorizontalStackKeepsItsWidthAsync()
    {
        const string Body = """
            <Grid ColumnDefinitions="Auto,6,*" Width="390" Height="300" HorizontalAlignment="Left" VerticalAlignment="Top" Background="White">
              <Border Width="200" Background="Gray" />
              <ScrollViewer Grid.Column="2">
                <StackPanel Margin="12,0,0,0" MaxWidth="720" HorizontalAlignment="Left" Spacing="18">
                  <Border Padding="18" BorderThickness="1" BorderBrush="Gray" CornerRadius="14">
                    <StackPanel Spacing="14">
                      <TextBlock Text="Wipe the counters" TextWrapping="Wrap" />
                      <StackPanel Orientation="Horizontal" Spacing="10">
                        <SplitButton Content="Mark done"><SplitButton.Flyout><MenuFlyout><MenuItem Header="A" /></MenuFlyout></SplitButton.Flyout></SplitButton>
                        <Button Content="Pass it on" ToolTip.Tip="Give this chore to the next person" />
                      </StackPanel>
                    </StackPanel>
                  </Border>
                </StackPanel>
              </ScrollViewer>
            </Grid>
            """;
        var page = await fixture.CompileAsync(Body, new Crew());
        const string Script = "() => { const b = [...document.querySelectorAll('button')].find(e => e.textContent === 'Pass it on'), r = b.getBoundingClientRect(); return [r.height < 40, b.scrollWidth <= Math.ceil(r.width)].join(' '); }";

        var web = await BrowserLayout.EvaluateAsync(page, EngineFixture.Body(page, new Crew()), 400, 300, Script);

        Assert.Equal("true true", web);
    }

    [Fact]
    [Trait("AC", "ITEMS-348")]
    public async Task AGroupedDataGridIndentsItsHeadersAndRowsAsAvaloniaDoesAsync()
    {
        const string Body = """
            <Border Width="360" Height="260" Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Border.Styles><Style Selector="TextBlock"><Setter Property="Foreground" Value="#C00000" /></Style></Border.Styles>
              <DataGrid ItemsSource="{Binding Grouped}" IsReadOnly="True" AutoGenerateColumns="False" CanUserSortColumns="False">
                <DataGrid.Columns>
                  <DataGridTextColumn Header="Name" Binding="{Binding Name}" Width="200" x:DataType="m:GridItem" />
                  <DataGridTextColumn Header="Quantities" Binding="{Binding Raw}" Width="60" x:DataType="m:GridItem" />
                </DataGrid.Columns>
              </DataGrid>
            </Border>
            """;
        var model = new GridShelf();
        var page = await fixture.CompileAsync(Body, model);
        var html = EngineFixture.Body(page, model);
        static ImmutableSortedDictionary<string, long> Lefts(IEnumerable<LaidOutText> texts) =>
            texts.Where(static text => text.Text is "Name" or "Pens" or "1200").ToImmutableSortedDictionary(static text => text.Text, static text => (long)Math.Round(text.X), StringComparer.Ordinal);
        const string Header = "() => { const th = document.querySelectorAll('thead th')[1], s = getComputedStyle(th); return [s.color, s.textOverflow].join(' '); }";

        var desktop = Lefts((await fixture.CaptureInAsync(Body, new CaptureOptions("light", 400, 300), model)).Texts);
        var web = Lefts(await BrowserLayout.TextsAsync(page, html, 400, 300));

        Assert.Equal(3, desktop.Count);
        Assert.Equal(desktop.Keys, web.Keys);
        Assert.All(desktop, text => Assert.InRange(web[text.Key] - text.Value, -2, 2));
        Assert.Equal("rgb(192, 0, 0) clip", await BrowserLayout.EvaluateAsync(page, html, 400, 300, Header));
    }

    [Fact]
    [Trait("AC", "NAVIGATION-143")]
    public async Task AnExpandersChevronRestsAsAvaloniasAfterAPostInAContainerQueryAsync()
    {
        const string Body = """
            <DockPanel Container.Name="studio" Container.Sizing="Width">
              <DockPanel.Styles>
                <ContainerQuery Name="studio" Query="max-width:860">
                  <Style Selector="StackPanel.content"><Setter Property="Margin" Value="18,20" /></Style>
                </ContainerQuery>
              </DockPanel.Styles>
              <StackPanel Classes="content" Margin="36,30">
                <Expander Header="Schedule" IsExpanded="{Binding Done}"><TextBlock Text="Steps" /></Expander>
                <Expander Header="Notes"><TextBlock Text="Notes" /></Expander>
                <Button Content="Reset" Command="{Binding ToggleCommand}" CommandParameter="s1" />
              </StackPanel>
            </DockPanel>
            """;
        const string Chevrons = "() => [...document.querySelectorAll('details')].map(d => d.open + ' ' + getComputedStyle(d.querySelector('svg')).transform).join(', ')";
        var model = new Checklist();
        var html = await fixture.HtmlAsync(Body, model);
        var press = System.Text.RegularExpressions.Regex.Match(html, "name=\"_btn\" value=\"([^\"]+)\"");

        var outcome = await fixture.PostAsync(Body, model, ("_btn", press.Groups[1].Value));

        Assert.True(model.Done);
        Assert.Equal("true matrix(-1, 0, 0, -1, 0, 0), false none", await BrowserLayout.EvaluateAsync(outcome.Page!, EngineFixture.Body(outcome.Page!, model), 900, 400, Chevrons));
    }

    [Fact]
    [Trait("AC", "TEXT-205")]
    public async Task ATextBoxTallerThanItsLinePlacesTheTextAsItsContentAlignmentSaysAsync()
    {
        const string Body = """
            <StackPanel Orientation="Horizontal" Spacing="20" Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top">
              <StackPanel.Styles><Style Selector="TextBox"><Setter Property="Width" Value="100" /><Setter Property="Height" Value="60" /><Setter Property="BorderThickness" Value="0" /><Setter Property="Background" Value="White" /><Setter Property="Foreground" Value="Black" /></Style></StackPanel.Styles>
              <TextBox Text="Hg" />
              <TextBox Text="Hg" VerticalContentAlignment="Center" />
              <TextBox Text="Hg" VerticalContentAlignment="Bottom" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body, new Crew());
        var html = EngineFixture.Body(page, new Crew());

        var web = SkiaSharp.SKBitmap.Decode(await BrowserLayout.ScreenshotAsync(page, 400, 100));
        var desktop = SkiaSharp.SKBitmap.Decode(await fixture.CaptureAsync(Body, new Crew(), 400, 100));

        Assert.Equal(2, System.Text.RegularExpressions.Regex.Count(html, "<label class=\"[^\"]*\"[^>]*><input"));
        Assert.Equal(3, System.Text.RegularExpressions.Regex.Count(html, "<input"));
        foreach (var left in (int[])[10, 130, 250])
        {
            Assert.InRange(InkTop(web, left) - InkTop(desktop, left), -2, 2);
        }
    }

    private static int InkTop(SkiaSharp.SKBitmap bitmap, int left) =>
        Enumerable.Range(0, bitmap.Height).First(y => Enumerable.Range(left, 100).Any(x => bitmap.GetPixel(x, y) is var pixel && pixel.Red + pixel.Green + pixel.Blue < 300));
}
