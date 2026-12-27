using Aioros.Avalonia.Tests.Hosting;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>What the lab's control batch 3 found drawn wrong: Marquee, Spoke, Setlist, Regatta, Jury, Fern, Mash, Lanes, Tailor.</summary>
public sealed class BatchThreeLayoutTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "MEDIA-278")]
    public async Task AUniformlyStretchedPathWithAMarginFitsTheSlotInsideItsMarginAsync()
    {
        const string Body = """
            <Border Width="42" Height="42" Background="Red" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Path Stretch="Uniform" Margin="10" Stroke="White" StrokeThickness="1.6" Data="M3,6 L21,6 L21,18 L3,18 Z" />
            </Border>
            """;
        var page = await fixture.CompileAsync(Body);

        Assert.Equal("10,10,22,15", await BrowserLayout.EvaluateAsync(page, 400, 300, """
            () => { const b = document.querySelector("svg path").getBoundingClientRect(); return [b.x, b.y, b.width, b.height].map(Math.round).join(','); }
            """));
    }

    [Fact]
    [Trait("AC", "ITEMS-373")]
    public async Task AHeaderInAColumnNarrowerThanItsSortRoomIsClippedAwayAsync()
    {
        const string Body = """
            <DataGrid AutoGenerateColumns="False" HeadersVisibility="Column" Width="300" Height="100" HorizontalAlignment="Left" VerticalAlignment="Top">
              <DataGrid.Columns>
                <DataGridTextColumn Header="#" Width="44" />
                <DataGridTextColumn Header="Boat" Width="120" />
              </DataGrid.Columns>
            </DataGrid>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = await fixture.CaptureAsync(Body, width: 400, height: 200);
        var web = await BrowserLayout.ScreenshotAsync(page, 400, 200);

        Assert.Equal((0, true), (Pixels.Dark(desktop, 0, 0, 44, 32), Pixels.Dark(desktop, 44, 0, 120, 32) > 0));
        Assert.Equal((0, true), (Pixels.Dark(web, 0, 0, 44, 32), Pixels.Dark(web, 44, 0, 120, 32) > 0));
    }

    [Fact]
    [Trait("AC", "LAYOUT-231")]
    public async Task AStarColumnMeasuredByItsContentKeepsTheContentsWidthAsync()
    {
        const string Body = """
            <StackPanel HorizontalAlignment="Left" VerticalAlignment="Top" Margin="10">
              <Border Width="240" Height="10" Background="Gray" />
              <Grid ColumnDefinitions="*,*" ColumnSpacing="14">
                <TextBlock Text="Short" />
                <TextBlock Grid.Column="1" Text="A much longer label here" />
              </Grid>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", 500, 200))).Texts;
        var web = await BrowserLayout.TextsAsync(page, 500, 200);

        var placed = desktop.First(laid => laid.Text.StartsWith("A much", StringComparison.Ordinal)).X;
        Assert.InRange(placed, 10 + 14 + 40, 10 + 113);
        Assert.Equal(Math.Round(placed), Math.Round(web.First(laid => laid.Text.StartsWith("A much", StringComparison.Ordinal)).X));
    }

    [Fact]
    [Trait("AC", "BUTTONS-335")]
    public async Task AToggleSwitchIsAsWideAsTheWiderOfItsOnAndOffContentsAsync()
    {
        const string Body = """
            <StackPanel Orientation="Horizontal" HorizontalAlignment="Left" VerticalAlignment="Top" Margin="10">
              <ToggleSwitch IsChecked="True" OnContent="Encore" OffContent="No encore at all" />
              <TextBlock Text="After" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", 500, 200))).Texts;
        var web = await BrowserLayout.TextsAsync(page, 500, 200);

        Assert.Equal(Math.Round(desktop.First(laid => laid.Text == "After").X), Math.Round(web.First(laid => laid.Text == "After").X));
    }

    [Fact]
    [Trait("AC", "BUTTONS-336")]
    public async Task ALinksLongTextStaysOnOneLineInANarrowColumnAsync()
    {
        const string Body = """
            <StackPanel Width="120" HorizontalAlignment="Left" VerticalAlignment="Top" Margin="10">
              <HyperlinkButton NavigateUri="/entry/1" Content="A pendulum that keeps time" />
              <TextBlock Text="Below" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", 400, 200))).Texts;
        var web = await BrowserLayout.TextsAsync(page, 400, 200);

        Assert.Equal(Math.Round(desktop.First(laid => laid.Text == "Below").Y), Math.Round(web.First(laid => laid.Text == "Below").Y));
        Assert.Equal("1", await BrowserLayout.EvaluateAsync(page, 400, 200, "() => String(document.querySelector('a').getClientRects().length === 1 && document.querySelector('a').getBoundingClientRect().width <= 120 ? 1 : 0)"));
    }

    [Fact]
    [Trait("AC", "LAYOUT-232")]
    public async Task AStarColumnsSliderGivesAContentSizedCardNoMoreWidthThanOnTheDesktopAsync()
    {
        const string Body = """
            <StackPanel HorizontalAlignment="Left" VerticalAlignment="Top" Margin="10">
              <Border Padding="20" BorderBrush="Gray" BorderThickness="1">
                <StackPanel Spacing="12">
                  <Grid ColumnDefinitions="140,*,40" ColumnSpacing="14">
                    <TextBlock Text="Method" />
                    <Slider Grid.Column="1" Minimum="0" Maximum="10" Value="5" />
                    <TextBlock Grid.Column="2" Text="5" />
                  </Grid>
                  <TextBlock Text="Recommend or not, say it" />
                  <TextBlock Text="End" HorizontalAlignment="Right" />
                </StackPanel>
              </Border>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", 600, 300))).Texts;
        var web = await BrowserLayout.TextsAsync(page, 600, 300);

        Assert.Equal(Math.Round(desktop.First(laid => laid.Text == "End").X), Math.Round(web.First(laid => laid.Text == "End").X), 1.0);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-144")]
    public async Task AnInlineSplitViewSqueezesItsContentInANarrowWindowAsync()
    {
        const string Body = """
            <SplitView DisplayMode="Inline" IsPaneOpen="True" OpenPaneLength="260" Height="200" VerticalAlignment="Top">
              <SplitView.Pane><TextBlock Text="Batches" /></SplitView.Pane>
              <TextBlock Text="Reading" />
            </SplitView>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", 390, 300))).Texts;
        var web = await BrowserLayout.TextsAsync(page, 390, 300);

        Assert.Equal(260, Math.Round(desktop.First(laid => laid.Text == "Reading").X));
        Assert.Equal(260, Math.Round(web.First(laid => laid.Text == "Reading").X));
    }
}
