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
}
