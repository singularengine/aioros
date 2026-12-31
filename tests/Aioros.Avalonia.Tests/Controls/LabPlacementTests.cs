using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class LabPlacementTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "LAYOUT-131")]
    public async Task AListScrollsItsSelectedItemIntoViewAsync()
    {
        var items = string.Concat(Enumerable.Range(0, 20).Select(static index => $"<ListBoxItem Height=\"40\" Padding=\"0\" Content=\"i{index}\" />"));
        var page = await fixture.CompileAsync($"""
            <StackPanel>
              <ListBox Height="200" SelectedIndex="12">{items}</ListBox>
              <ListBox Height="200" SelectedIndex="12" AutoScrollToSelectedItem="False">{items}</ListBox>
            </StackPanel>
            """);
        var html = EngineFixture.Body(page);
        var scrolled = await WithScrollAsync(page, 400, 600, """
            const lists = [...document.querySelectorAll('[role=radiogroup]')],
              viewer = l => { for (let e = l; e; e = e.parentElement) if (e.scrollHeight > e.clientHeight + 1 && getComputedStyle(e).overflowY != 'visible') return e; return null; },
              [first, second] = lists.map(viewer),
              loaded = [first.scrollTop, second.scrollTop].join(',');
            const input = lists[0].querySelectorAll('input')[2];
            input.checked = true;
            input.dispatchEvent(new Event('change', { bubbles: true }));
            return loaded + ' ' + first.scrollTop;
            """);

        Assert.Single(Regex.Matches(html, "data-aioros-autoscroll"));
        Assert.Equal("320,0 80", scrolled);
    }

    [Fact]
    [Trait("AC", "LAYOUT-132")]
    public async Task AScrollViewersSnapPointsAreTheBrowsersAsync()
    {
        var page = await fixture.CompileAsync("""
            <ScrollViewer Width="300" HorizontalAlignment="Left" HorizontalScrollBarVisibility="Auto" HorizontalSnapPointsType="MandatorySingle" HorizontalSnapPointsAlignment="Center">
              <StackPanel Orientation="Horizontal">
                <Border Width="200" Height="80" Background="Red" /><Border Width="200" Height="80" Background="Green" /><Border Width="200" Height="80" Background="Blue" /><Border Width="200" Height="80" Background="Gray" />
              </StackPanel>
            </ScrollViewer>
            """);
        var css = page.Css + EngineFixture.Body(page);
        var snapped = await BrowserLayout.EvaluateAsync(page, 400, 200, """
            async () => {
              const s = [...document.querySelectorAll('*')].find(e => e.scrollWidth > e.clientWidth + 1);
              s.scrollTo(170, 0);
              await new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)));
              return String(s.scrollLeft);
            }
            """);

        Assert.Contains("scroll-snap-type:x mandatory;", css, StringComparison.Ordinal);
        Assert.Contains("data-aioros-snap=\"center always\"", css, StringComparison.Ordinal);
        Assert.Contains("scroll-snap-align:center;scroll-snap-stop:always", css, StringComparison.Ordinal);
        Assert.Equal("150", snapped);
    }

    [Fact]
    [Trait("AC", "LAYOUT-133")]
    public async Task AnItemsPanelsOwnSizeIsWrittenAsync()
    {
        var seats = string.Concat(Enumerable.Range(1, 12).Select(static index => $"<TextBlock Width=\"40\" Text=\"s{index}\" />"));
        await SamePlacesAsync($"""
            <StackPanel Width="600" HorizontalAlignment="Left">
              <ListBox>
                <ListBox.ItemsPanel><ItemsPanelTemplate><WrapPanel Width="292" /></ItemsPanelTemplate></ListBox.ItemsPanel>
                {seats}
              </ListBox>
            </StackPanel>
            """, 700, 400, "s1", "s6", "s7", "s12");
    }

    [Fact]
    [Trait("AC", "LAYOUT-134")]
    public async Task AnAutoColumnIsAsWideAsItsContentAsync()
    {
        await SamePlacesAsync("""
            <Border Width="390" HorizontalAlignment="Left">
              <Grid ColumnDefinitions="Auto,Auto">
                <TextBlock MaxWidth="520" TextWrapping="Wrap" Text="A text wider than its narrow card, which it overflows on a single line" />
                <TextBlock Grid.Column="1" Text="Next" />
              </Grid>
            </Border>
            """, 700, 300, "Next");
    }

    [Fact]
    [Trait("AC", "LAYOUT-135")]
    public async Task ColumnsThatShareASizeGroupLineUpAsync()
    {
        const string Row = """<Grid><Grid.ColumnDefinitions><ColumnDefinition Width="*" /><ColumnDefinition Width="Auto" SharedSizeGroup="Seats" /><ColumnDefinition Width="Auto" SharedSizeGroup="Vote" /></Grid.ColumnDefinitions><TextBlock Text="{0}" /><TextBlock Grid.Column="1" Text="{1}" Margin="10,0" /><TextBlock Grid.Column="2" Text="{2}" /></Grid>""";
        await SamePlacesAsync($"""
            <StackPanel Grid.IsSharedSizeScope="True" Width="500" HorizontalAlignment="Left">
              {string.Format(System.Globalization.CultureInfo.InvariantCulture, Row, "Party", "Seats", "Vote")}
              {string.Format(System.Globalization.CultureInfo.InvariantCulture, Row, "Labour", "123456", "38.25%")}
              {string.Format(System.Globalization.CultureInfo.InvariantCulture, Row, "Green", "3", "1%")}
            </StackPanel>
            """, 600, 200, "Seats", "123456", "3", "Vote", "38.25%", "1%");
    }

    [Fact]
    [Trait("AC", "LAYOUT-136")]
    public async Task ARelativePanelAlignsWithAPlacedSiblingAndItsMarginAsync()
    {
        await SamePlacesAsync("""
            <RelativePanel Width="900" Height="640" HorizontalAlignment="Left" VerticalAlignment="Top">
              <TextBlock x:Name="Self" Width="150" Height="60" Text="Self" RelativePanel.AlignHorizontalCenterWithPanel="True" RelativePanel.AlignVerticalCenterWithPanel="True" />
              <TextBlock Width="150" Height="60" Text="FatherFather" RelativePanel.Above="Father" RelativePanel.AlignRightWith="Father" Margin="0,0,140,64" />
              <TextBlock Width="150" Height="60" Text="FatherMother" RelativePanel.Above="Father" RelativePanel.AlignLeftWith="Father" Margin="100,0,0,64" />
              <TextBlock Width="150" Height="60" Text="MotherFather" RelativePanel.Above="Mother" RelativePanel.AlignRightWith="Mother" Margin="0,0,100,64" />
              <TextBlock Width="150" Height="60" Text="MotherMother" RelativePanel.Above="Mother" RelativePanel.AlignLeftWith="Mother" Margin="140,0,0,64" />
              <TextBlock x:Name="Father" Width="150" Height="60" Text="Father" RelativePanel.Above="Self" RelativePanel.LeftOf="Self" Margin="0,0,40,64" />
              <TextBlock x:Name="Mother" Width="150" Height="60" Text="Mother" RelativePanel.Above="Self" RelativePanel.RightOf="Self" Margin="40,0,0,64" />
            </RelativePanel>
            """, 1000, 700, "Self", "Father", "Mother", "FatherFather", "FatherMother", "MotherFather", "MotherMother");
    }

    [Fact]
    [Trait("AC", "LAYOUT-137")]
    public async Task ACenteredContentWiderThanItsScrollViewerStartsAtItsLeftEdgeAsync()
    {
        await SamePlacesAsync("""
            <ScrollViewer Width="390" Height="400" HorizontalAlignment="Left" VerticalAlignment="Top" HorizontalScrollBarVisibility="Auto">
              <LayoutTransformControl HorizontalAlignment="Center" VerticalAlignment="Center">
                <Grid Width="900" Height="300"><TextBlock Text="Left" HorizontalAlignment="Left" /><TextBlock Text="Right" HorizontalAlignment="Right" /></Grid>
              </LayoutTransformControl>
            </ScrollViewer>
            """, 500, 500, "Left", "Right");
    }

    [Fact]
    [Trait("AC", "LAYOUT-138")]
    public async Task AWrapPanelPacksItsLinesAtItsTopAsync()
    {
        await SamePlacesAsync("""
            <DockPanel Width="400" Height="600" HorizontalAlignment="Left" VerticalAlignment="Top">
              <TextBlock DockPanel.Dock="Top" Text="Tap a dish" />
              <ScrollViewer>
                <ItemsControl>
                  <ItemsControl.ItemsPanel><ItemsPanelTemplate><WrapPanel ItemSpacing="16" LineSpacing="16" /></ItemsPanelTemplate></ItemsControl.ItemsPanel>
                  <TextBlock Width="120" Height="100" Text="Soup" /><TextBlock Width="120" Height="100" Text="Bread" /><TextBlock Width="120" Height="100" Text="Fish" />
                </ItemsControl>
              </ScrollViewer>
            </DockPanel>
            """, 500, 700, "Soup", "Bread", "Fish");
    }

    [Fact]
    [Trait("AC", "LAYOUT-139")]
    public async Task AStretchedControlWiderThanItsCellIsCenteredOnItAsync()
    {
        var page = await fixture.CompileAsync("""
            <Border Width="245" HorizontalAlignment="Left">
              <Grid ColumnDefinitions="18,*,40"><ProgressBar Grid.Column="1" Maximum="1" Value="0.5" /><TextBlock Grid.Column="2" Text="14/14" /></Grid>
            </Border>
            """);
        var placed = await BrowserLayout.EvaluateAsync(page, 400, 200, "() => { const r = document.querySelector('progress,[role=progressbar]').getBoundingClientRect(); return [r.left, r.right].map(Math.round).join(','); }");

        Assert.Equal("12,212", placed);
    }

    [Fact]
    [Trait("AC", "LAYOUT-140")]
    public async Task TwoWidthQueriesOnOneContainerApplyEachAtItsWidthAsync()
    {
        foreach (var width in new[] { 1200, 900, 600 })
        {
            await SamePlacesAsync(Desk, width, 700, "List", "Conversation");
        }
    }

    [Fact]
    [Trait("AC", "LAYOUT-141")]
    public async Task ADockAWidthQueryMovesItsPanelsChildToIsTheBrowsersAsync()
    {
        var page = await fixture.CompileAsync(Desk);
        var css = page.Css;

        Assert.Matches("@container a-desk \\(max-width:700px\\)\\{\\.(f[0-9a-f]+)\\.\\1\\{grid-area:1/1;min-height:0;display:grid;min-width:0;grid-template-columns:minmax\\(0,max-content\\) minmax\\(0,1fr\\);grid-template-rows:minmax\\(0,max-content\\) minmax\\(0,1fr\\);", css);
        await SamePlacesAsync(Desk, 600, 700, "List", "Conversation");
    }

    [Fact]
    [Trait("AC", "LAYOUT-206")]
    public async Task AStretchedControlNoTallerThanItsMaxHeightIsCenteredInItsCellAsync()
    {
        const string Body = """
            <DockPanel Container.Name="cells" Container.Sizing="Width">
              <DockPanel.Styles>
                <ContainerQuery Name="cells" Query="max-width:700">
                  <Style Selector="Border.queried"><Setter Property="MaxHeight" Value="300" /></Style>
                </ContainerQuery>
              </DockPanel.Styles>
              <Border DockPanel.Dock="Left" Width="100" MaxHeight="200" Margin="0,10,0,30" Background="Gray"><TextBlock Text="Clamped" VerticalAlignment="Top" /></Border>
              <Border DockPanel.Dock="Left" Width="100" MaxHeight="900"><TextBlock Text="Roomy" VerticalAlignment="Top" /></Border>
              <Border DockPanel.Dock="Left" Width="100" MaxHeight="200" VerticalAlignment="Top"><TextBlock Text="Topped" /></Border>
              <Border Classes="queried" DockPanel.Dock="Left" Width="100"><TextBlock Text="Queried" VerticalAlignment="Top" /></Border>
              <Border />
            </DockPanel>
            """;
        foreach (var width in new[] { 600, 900 })
        {
            await SamePlacesAsync(Body, width, 700, "Clamped", "Roomy", "Topped", "Queried");
        }
    }

    [Fact]
    [Trait("AC", "LAYOUT-142")]
    public async Task ARepeaterWithItsOwnLayoutIsWrittenWhereTheLayoutPlacesItsItemsAsync()
    {
        var bound = await fixture.CompileAsync("""
            <ItemsRepeater Width="300" VerticalAlignment="Top" ItemsSource="{Binding Items}">
              <ItemsRepeater.Layout><m:TwoColumns /></ItemsRepeater.Layout>
              <ItemsRepeater.ItemTemplate><DataTemplate x:DataType="m:Meter"><TextBlock Text="{Binding Level}" /></DataTemplate></ItemsRepeater.ItemTemplate>
            </ItemsRepeater>
            """, new Meters(0.25, 0.5, 0.75));
        var html = bound.Css + "\n" + EngineFixture.Body(bound, new Meters(0.25, 0.5, 0.75));
        var unsized = await fixture.CompileAsync("""
            <ItemsRepeater ItemsSource="{Binding Items}"><ItemsRepeater.Layout><m:TwoColumns /></ItemsRepeater.Layout></ItemsRepeater>
            """, new Meters(0.25));

        Assert.Contains("position:relative;isolation:isolate;height:80px;min-height:80px;min-width:300px;", html, StringComparison.Ordinal);
        Assert.Contains("position:absolute;left:0px;top:0px;width:150px;height:40px;", html, StringComparison.Ordinal);
        Assert.Contains("position:absolute;left:150px;top:0px;width:150px;height:40px;", html, StringComparison.Ordinal);
        Assert.Contains("position:absolute;left:0px;top:40px;width:150px;height:40px;", html, StringComparison.Ordinal);
        Assert.False(bound.Reusable);
        Assert.Contains("TwoColumns", bound.Failure, StringComparison.Ordinal);
        Assert.Contains(unsized.Warnings, static warning => warning.Contains("TwoColumns", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "LAYOUT-268")]
    public Task AnArrangedRepeaterKeepsItsHeightInsideAPaddedBorderAsync() =>
        SamePlacesAsync("""
            <StackPanel HorizontalAlignment="Left">
              <Border Padding="10" Background="Gray">
                <ItemsRepeater Width="300" ItemsSource="{Binding Items}">
                  <ItemsRepeater.Layout><m:TwoColumns /></ItemsRepeater.Layout>
                  <ItemsRepeater.ItemTemplate><DataTemplate x:DataType="m:Meter"><TextBlock Text="{Binding Level}" /></DataTemplate></ItemsRepeater.ItemTemplate>
                </ItemsRepeater>
              </Border>
              <Border Padding="10" Background="Gray">
                <m:Masonry Width="300"><Border Height="40"><TextBlock Text="First" /></Border><Border Height="60" /><Border Height="50"><TextBlock Text="Third" /></Border></m:Masonry>
              </Border>
              <StackPanel Orientation="Horizontal">
                <Border Padding="10" Background="Gray">
                  <ItemsRepeater ItemsSource="{Binding Items}">
                    <ItemsRepeater.Layout><m:TwoColumns /></ItemsRepeater.Layout>
                    <ItemsRepeater.ItemTemplate><DataTemplate x:DataType="m:Meter"><TextBlock Text="{Binding Level, StringFormat='Level {0}'}" /></DataTemplate></ItemsRepeater.ItemTemplate>
                  </ItemsRepeater>
                </Border>
                <TextBlock Text="After" />
              </StackPanel>
              <TextBlock Text="Below" />
            </StackPanel>
            """, 400, 400, new Meters(0.25, 0.5, 0.75), "0.25", "0.75", "First", "Third", "Level 0.5", "After", "Below");

    [Fact]
    [Trait("AC", "LAYOUT-143")]
    public async Task AFlyoutButtonsStretchedContentFillsItAsync()
    {
        await SamePlacesAsync("""
            <StackPanel Width="300" HorizontalAlignment="Left">
              <Button HorizontalAlignment="Stretch" HorizontalContentAlignment="Stretch">
                <Button.Flyout><MenuFlyout><MenuItem Header="One" /></MenuFlyout></Button.Flyout>
                <DockPanel><TextBlock DockPanel.Dock="Right" Text="v" /><TextBlock Text="Recent pipelines" /></DockPanel>
              </Button>
            </StackPanel>
            """, 400, 200, "Recent pipelines", "v");
    }

    [Fact]
    [Trait("AC", "LAYOUT-144")]
    public async Task AViewboxScalesByTheSmallerOfItsRatiosItsMaxHeightIncludedAsync()
    {
        await SamePlacesAsync("""
            <StackPanel Width="600" HorizontalAlignment="Left" Spacing="14">
              <StackPanel.Styles><Style Selector="Viewbox.hemi"><Setter Property="MaxHeight" Value="100" /></Style></StackPanel.Styles>
              <Viewbox Classes="hemi" Stretch="Uniform"><Canvas Width="400" Height="214"><TextBlock Canvas.Left="20" Text="{Binding Title}" /></Canvas></Viewbox>
              <TextBlock Text="After" />
            </StackPanel>
            """, 700, 400, new Banner("Seat"), "Seat", "After");
    }

    [Fact]
    [Trait("AC", "LAYOUT-145")]
    public async Task AViewboxThatOnlyShrinksKeepsAContentThatFitsAtItsSizeAsync()
    {
        await SamePlacesAsync("""
            <Border Width="580" Height="300" HorizontalAlignment="Left" VerticalAlignment="Top">
              <StackPanel Spacing="14" VerticalAlignment="Center" HorizontalAlignment="Center">
                <TextBlock Text="Noun" HorizontalAlignment="Center" />
                <Viewbox StretchDirection="DownOnly"><TextBlock FontSize="68" Text="{Binding Title}" /></Viewbox>
                <TextBlock Text="hint" HorizontalAlignment="Center" />
              </StackPanel>
            </Border>
            """, 700, 400, new Banner("Bonjour"), "Noun", "Bonjour", "hint");
    }

    [Fact]
    [Trait("AC", "LAYOUT-212")]
    public async Task AControlWithAHeightAndMarginsIsCenteredInItsScrollViewersHeightAsync()
    {
        await SamePlacesAsync("""
            <StackPanel Orientation="Horizontal" HorizontalAlignment="Left" VerticalAlignment="Top">
              <ScrollViewer Width="300" Height="500">
                <ScrollViewer HorizontalScrollBarVisibility="Auto">
                  <Border Height="200" Margin="32,40,32,8" Background="Gray"><TextBlock Text="First" VerticalAlignment="Top" /></Border>
                </ScrollViewer>
              </ScrollViewer>
              <ScrollViewer Width="300" Height="500">
                <Border Height="200" VerticalAlignment="Center" Margin="0,60,0,0" Background="Gray"><TextBlock Text="Second" VerticalAlignment="Top" /></Border>
              </ScrollViewer>
            </StackPanel>
            """, 700, 600, "First", "Second");
    }

    [Fact]
    [Trait("AC", "LAYOUT-213")]
    public async Task AControlWithMarginsTallerThanItsScrollViewerKeepsItsTopMarginAsync()
    {
        const string body = """
            <ScrollViewer Width="300" Height="300" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Border Height="600" Margin="0,40,0,40" Background="Gray"><TextBlock Text="Top" VerticalAlignment="Top" /></Border>
            </ScrollViewer>
            """;
        await SamePlacesAsync(body, 500, 400, "Top");
        var page = await fixture.CompileAsync(body);
        Assert.Equal("680", await BrowserLayout.EvaluateAsync(page, 500, 400, """
            () => String([...document.querySelectorAll('*')].find(e => getComputedStyle(e).overflowY == 'auto' && e.scrollHeight > e.clientHeight).scrollHeight)
            """));
    }

    [Fact]
    [Trait("AC", "LAYOUT-214")]
    public async Task ACenteredControlWithMarginsThatDifferStandsWhereAvaloniaPutsItAsync()
    {
        await SamePlacesAsync("""
            <Border Width="200" Height="100" VerticalAlignment="Center" Margin="0,80,0,0" Background="Gray"><TextBlock Text="Root" VerticalAlignment="Top" /></Border>
            """, 500, 400, "Root");
    }

    [Fact]
    [Trait("AC", "LAYOUT-281")]
    public async Task ACenteredControlWhoseContentAloneIsTallerThanItsParentsRoomKeepsItsTopAsync()
    {
        var texts = Enumerable.Range(1, 6).Select(static index => $"Line {index}").ToArray();
        await SamePlacesAsync($"""
            <Border Width="200" Height="60" HorizontalAlignment="Left" VerticalAlignment="Top" Background="Gray">
              <StackPanel VerticalAlignment="Center">{string.Concat(texts.Select(static text => $"<TextBlock Text=\"{text}\" />"))}</StackPanel>
            </Border>
            """, 500, 400, texts);
    }

    [Fact]
    [Trait("AC", "LAYOUT-215")]
    public async Task ARelativePanelClipsItsChildrenToItsBoundsAsync()
    {
        const string body = """
            <StackPanel HorizontalAlignment="Left">
              <RelativePanel Width="300" Height="100" Margin="60">
                <Border Name="Mid" Width="50" Height="50" Background="Blue" RelativePanel.AlignHorizontalCenterWithPanel="True" />
                <Border Width="200" Height="50" Background="Red" RelativePanel.LeftOf="Mid" />
              </RelativePanel>
              <RelativePanel Width="300" Height="100" Margin="60" ClipToBounds="False">
                <Border Name="Free" Width="50" Height="50" Background="Blue" RelativePanel.AlignHorizontalCenterWithPanel="True" />
                <Border Width="200" Height="50" Background="Green" RelativePanel.LeftOf="Free" />
              </RelativePanel>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(body);
        string Rule(string name) => Regex.Match(page.Css, $@"\.{name}\{{(?<rule>[^}}]*)\}}").Groups["rule"].Value;
        var panels = Regex.Matches(EngineFixture.Body(page), "class=\"(?<classes>[^\"]+)\"")
            .SelectMany(static match => match.Groups["classes"].Value.Split(' '))
            .Select(Rule)
            .Where(static rule => rule.Contains("width:300px;height:100px;", StringComparison.Ordinal))
            .ToList();

        Assert.Equal(2, panels.Count);
        Assert.Contains("overflow:clip;", panels[0], StringComparison.Ordinal);
        Assert.DoesNotContain("overflow:clip;", panels[1], StringComparison.Ordinal);
        Assert.InRange(Pixels.Differing(await fixture.CaptureAsync(body, null, 500, 500), await BrowserLayout.ScreenshotAsync(page, 500, 500), 500, 500), 0, 0.01);
    }

    [Fact]
    [Trait("AC", "LAYOUT-285")]
    public async Task ABoxHeldBelowItsBorderAndPaddingTakesNoMoreRoomThanItsLimitAsync()
    {
        await SamePlacesAsync("""
            <StackPanel Width="300" HorizontalAlignment="Left" VerticalAlignment="Top">
              <StackPanel.Styles>
                <Style Selector="Border.gone"><Setter Property="MaxHeight" Value="0" /></Style>
              </StackPanel.Styles>
              <Border MaxHeight="0" Padding="16,14" BorderThickness="1" BorderBrush="Gray" Background="#eeeeee" ClipToBounds="True"><TextBlock Text="Zero" /></Border>
              <Border Height="10" Padding="16,14" BorderThickness="1" BorderBrush="Gray" Background="#eeeeee" ClipToBounds="True"><TextBlock Text="Ten" /></Border>
              <Border Classes="gone" Padding="16,14" BorderThickness="1" BorderBrush="Gray" Background="#eeeeee" ClipToBounds="True"><TextBlock Text="Styled" /></Border>
              <TextBlock Text="Below" />
            </StackPanel>
            """, 500, 400, "Below");
    }

    [Fact]
    [Trait("AC", "LAYOUT-288")]
    public async Task ARelativePanelsChildPlacedLeftOfASiblingMayReachPastThePanelsLeftEdgeAsync()
    {
        await SamePlacesAsync("""
            <RelativePanel Width="300" Height="100" Margin="150,20" ClipToBounds="False" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Border Name="Mid" Width="50" Height="50" Background="Blue" RelativePanel.AlignHorizontalCenterWithPanel="True" />
              <Border Height="50" Background="Red" RelativePanel.LeftOf="Mid"><TextBlock Text="Left of the middle box" Padding="10,0" VerticalAlignment="Center" /></Border>
            </RelativePanel>
            """, 600, 300, "Left of the middle box");
    }

    [Fact]
    [Trait("AC", "LAYOUT-289")]
    public async Task ARelativePanelOnACarouselsPageKeepsOnePlanWhateverItsTextsAsync()
    {
        await fixture.PlansLikeAvaloniaAsync("""
            <Carousel Width="300"><RelativePanel><TextBlock Text="{Binding First}" /></RelativePanel></Carousel>
            """, Stall.Bread, Stall.Fish);
    }

    private const string Desk = """
        <DockPanel Classes="desk" Container.Name="desk" Container.Sizing="Width">
          <DockPanel.Styles>
            <Style Selector="Border.rail"><Setter Property="Width" Value="200" /></Style>
            <Style Selector="Border.list"><Setter Property="Width" Value="400" /><Setter Property="DockPanel.Dock" Value="Left" /></Style>
            <ContainerQuery Name="desk" Query="max-width:1100">
              <Style Selector="Border.rail"><Setter Property="Width" Value="76" /></Style>
            </ContainerQuery>
            <ContainerQuery Name="desk" Query="max-width:700">
              <Style Selector="Border.rail"><Setter Property="IsVisible" Value="False" /></Style>
              <Style Selector="Border.list"><Setter Property="DockPanel.Dock" Value="Top" /><Setter Property="Width" Value="NaN" /></Style>
              <Style Selector="Border.conversation"><Setter Property="Margin" Value="16,18" /></Style>
            </ContainerQuery>
          </DockPanel.Styles>
          <Border Classes="rail" DockPanel.Dock="Left" Background="Gray" />
          <Border Classes="list" Height="300"><TextBlock Text="List" VerticalAlignment="Top" /></Border>
          <Border Classes="conversation"><TextBlock Text="Conversation" VerticalAlignment="Top" /></Border>
        </DockPanel>
        """;

    [Fact]
    [Trait("AC", "MEDIA-260")]
    public async Task AFittedViewboxKeepsTheSizeItsModelBindsAsync()
    {
        var model = await fixture.Engine.DispatchAsync(static () => new LabChart(), TestContext.Current.CancellationToken);
        await SamePlacesAsync("""
            <StackPanel HorizontalAlignment="Left">
              <Viewbox Width="{Binding MapWidth}" Height="{Binding MapHeight}" Stretch="Uniform">
                <Canvas Width="1200" Height="800"><TextBlock Canvas.Left="600" Canvas.Top="400" FontSize="80" Text="{Binding MapWidth}" /></Canvas>
              </Viewbox>
              <TextBlock Text="Below" />
            </StackPanel>
            """, 500, 400, model, "300", "Below");
    }

    [Fact]
    [Trait("AC", "MEDIA-290")]
    public async Task AFittedViewboxDockedToASideTakesItsScaledChildsLengthAsync()
    {
        const string Body = """
            <DockPanel Container.Name="plot" Container.Sizing="Width">
              <TextBlock DockPanel.Dock="Top" Text="Face" />
              <Viewbox DockPanel.Dock="Bottom" StretchDirection="DownOnly" HorizontalAlignment="Left" Margin="0,12,0,0">
                <Canvas Width="420" Height="90"><TextBlock Canvas.Left="174" Canvas.Top="60" Text="{Binding Name}" /></Canvas>
              </Viewbox>
              <Viewbox DockPanel.Dock="Right" StretchDirection="DownOnly" VerticalAlignment="Top">
                <Canvas Width="120" Height="200"><TextBlock Canvas.Left="20" Canvas.Top="150" Text="Side" /></Canvas>
              </Viewbox>
              <TextBlock Text="Stone" />
            </DockPanel>
            """;
        string[] texts = ["Face", "Ada", "Side", "Stone"];
        var model = await fixture.Engine.DispatchAsync(static () => new Crew(), TestContext.Current.CancellationToken);
        var page = await fixture.CompileAsync(Body, model);
        var desktop = Placed((await fixture.CaptureInAsync(Body, new CaptureOptions("light", 800, 500), model)).Texts, texts);
        var web = Placed(await BrowserLayout.TextsAsync(page, EngineFixture.Body(page, model), 800, 500, [Aioros.Targets.Ssr.Documents.FitScript.Bytes]), texts);

        Assert.All(desktop.Zip(web), pair => Assert.True(
            Math.Abs(pair.First.X - pair.Second.X) <= 2 && Math.Abs(pair.First.Y - pair.Second.Y) <= 2 && Math.Abs(pair.First.Width - pair.Second.Width) <= 2,
            $"{pair.First.Text}: the desktop at {pair.First.X:0},{pair.First.Y:0} {pair.First.Width:0} wide, the web at {pair.Second.X:0},{pair.Second.Y:0} {pair.Second.Width:0} wide"));
    }

    private Task SamePlacesAsync(string body, int width, int height, params string[] texts) => SamePlacesAsync(body, width, height, null, texts);

    private async Task SamePlacesAsync(string body, int width, int height, object? model, params string[] texts)
    {
        var page = await fixture.CompileAsync(body, model);
        var desktop = Placed((await fixture.CaptureInAsync(body, new CaptureOptions("light", width, height), model)).Texts, texts);
        var web = Placed(await BrowserLayout.TextsAsync(page, model is null ? EngineFixture.Body(page) : EngineFixture.Body(page, model), width, height, [Aioros.Targets.Ssr.Documents.FitScript.Bytes]), texts);

        Assert.Equal(desktop.Select(static text => text.Text), web.Select(static text => text.Text));
        Assert.All(desktop.Zip(web), pair => Assert.True(Math.Abs(pair.First.X - pair.Second.X) <= 2 && Math.Abs(pair.First.Y - pair.Second.Y) <= 2, $"{pair.First.Text}: the desktop at {pair.First.X:0},{pair.First.Y:0}, the web at {pair.Second.X:0},{pair.Second.Y:0}"));
    }

    private static ImmutableArray<LaidOutText> Placed(ImmutableArray<LaidOutText> laidOut, string[] texts) =>
        [.. texts.Select(text => laidOut.FirstOrDefault(laid => laid.Text == text) is { Text: not null } found ? found : new LaidOutText(text, double.NaN, double.NaN, 0, 0))];

    private static Task<string> WithScrollAsync(CompiledPage page, int width, int height, string steps)
    {
        var module = Encoding.UTF8.GetString(Aioros.Targets.Ssr.Documents.ScrollScript.Bytes.Span);
        return BrowserLayout.EvaluateAsync(page, width, height, $$"""
            async () => {
              (await import(URL.createObjectURL(new Blob([{{System.Text.Json.JsonSerializer.Serialize(module)}}], { type: 'text/javascript' })))).default;
              {{steps}}
            }
            """);
    }
}
