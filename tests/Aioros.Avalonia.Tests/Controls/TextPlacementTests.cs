using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Avalonia;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>Where single-line fields place their line in a box taller than it, as the conformance matrix compares them with the desktop.</summary>
public sealed class TextPlacementTests(EngineFixture fixture)
{
    private const string Plain = "Background=\"White\" Foreground=\"Black\" BorderThickness=\"0\" Width=\"100\"";

    private const string Themed = "Background=\"White\" Foreground=\"Black\" BorderBrush=\"#E0E0E0\" Width=\"100\"";

    [Fact]
    [Trait("AC", "TEXT-240")]
    public async Task ASingleLineFieldItsParentStretchesPlacesItsTextAsItsContentAlignmentSaysAsync()
    {
        const string Body = $"""
            <StackPanel Orientation="Horizontal" Spacing="20" Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Grid RowDefinitions="120" Width="100"><TextBox Text="Hg" {Themed} /></Grid>
              <StackPanel Orientation="Horizontal" Height="120"><TextBox Text="Hg" {Themed} /></StackPanel>
              <StackPanel VerticalAlignment="Top"><TextBox Text="Hg" {Themed} /></StackPanel>
            </StackPanel>
            """;

        var html = await PlacedLikeAvaloniaAsync(Body, new Crew(), [10, 130, 250]);

        Assert.Equal(2, Framed(html));
        Assert.Equal(3, Regex.Count(html, "<input"));
    }

    [Fact]
    [Trait("AC", "TEXT-241")]
    public async Task AFieldWhoseSizeIsBoundPlacesItsTextAsItsContentAlignmentSaysAsync()
    {
        const string Body = $"""
            <StackPanel Orientation="Horizontal" Spacing="20" Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top">
              <StackPanel VerticalAlignment="Top"><TextBox Text="Hg" Padding="{"{Binding Padding}"}" {Plain} /></StackPanel>
              <StackPanel VerticalAlignment="Top"><TextBox Text="Hg" Height="{"{Binding Height}"}" VerticalContentAlignment="Bottom" {Plain} /></StackPanel>
            </StackPanel>
            """;

        var html = await PlacedLikeAvaloniaAsync(Body, new ConformanceValues { Padding = new Thickness(0), Height = 60 }, [10, 130]);

        Assert.Equal(2, Framed(html));
        Assert.Contains("class=\"tbw tbe", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "TEXT-242")]
    public async Task AMaskedBoxAndAnAutoCompleteBoxTallerThanTheirLinePlaceTheTextAsATextBoxDoesAsync()
    {
        const string Body = $"""
            <StackPanel Orientation="Horizontal" Spacing="20" Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top">
              <MaskedTextBox Mask="000" Text="123" Height="60" VerticalAlignment="Top" {Plain} />
              <AutoCompleteBox Text="Hg" Height="60" VerticalAlignment="Top" {Plain} />
            </StackPanel>
            """;

        var html = await PlacedLikeAvaloniaAsync(Body, new Crew(), [10, 130]);

        Assert.Equal(2, Framed(html));
        Assert.Matches("<label[^>]*><input[^>]* list=\"dl[^\"]+\"[^>]*></label><datalist", html);
    }

    [Fact]
    [Trait("AC", "TEXT-243")]
    public async Task ANumberBoxTallerThanItsLinePlacesItsNumberAsItsContentAlignmentSaysAsync()
    {
        const string Body = $"""
            <StackPanel Orientation="Horizontal" Spacing="20" Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top">
              <NumericUpDown Value="12" Height="60" VerticalAlignment="Top" {Plain} />
              <NumericUpDown Value="12" Height="60" VerticalAlignment="Top" VerticalContentAlignment="Bottom" {Plain} />
              <Grid RowDefinitions="120" Width="100"><NumericUpDown Value="12" {Plain} /></Grid>
            </StackPanel>
            """;

        var html = await PlacedLikeAvaloniaAsync(Body, new Crew(), [10, 130, 250], 40);

        Assert.Equal(3, Regex.Count(html, "<input type=\"number\""));
        Assert.Equal(2, Regex.Count(html, "<input type=\"number\"[^>]* class=\"(?:[^\"]* )?nut[ \"]"));
        Assert.Single(Regex.Matches(html, "<input type=\"number\"[^>]* class=\"(?:[^\"]* )?nub[ \"]"));
    }

    private static int Framed(string html) => Regex.Count(html, "<label class=\"[^\"]*tbw[^\"]*\"[^>]*><input");

    private async Task<string> PlacedLikeAvaloniaAsync(string body, object model, int[] lefts, int across = 100)
    {
        var page = await fixture.CompileAsync(body, model);
        var html = EngineFixture.Body(page, model);
        var web = SkiaSharp.SKBitmap.Decode(await BrowserLayout.ScreenshotAsync(page, html, 400, 160));
        var desktop = SkiaSharp.SKBitmap.Decode(await fixture.CaptureAsync(body, model, 400, 160));
        foreach (var left in lefts)
        {
            Assert.InRange(InkTop(web, left, across) - InkTop(desktop, left, across), -2, 2);
        }

        return html;
    }

    private static int InkTop(SkiaSharp.SKBitmap bitmap, int left, int across) =>
        Enumerable.Range(0, bitmap.Height).First(y => Enumerable.Range(left, across).Any(x => bitmap.GetPixel(x, y) is var pixel && pixel.Red + pixel.Green + pixel.Blue < 300));
}
