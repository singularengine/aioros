using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;

namespace Aioros.Avalonia.Tests.Controls;

public sealed partial class ContainerQueryOutputTests(EngineFixture fixture)
{
    private static string Card(string wide, string narrow, string body) => $"""
        <Border Container.Name="card" Container.Sizing="Width">
          <Border.Styles>
            {wide}
            <ContainerQuery Name="card" Query="max-width:500">
              {narrow}
            </ContainerQuery>
          </Border.Styles>
          <StackPanel>
            {body}
          </StackPanel>
        </Border>
        """;

    [Fact]
    [Trait("AC", "LAYOUT-252")]
    public async Task ARuleAContainerQueryChangesIsWrittenUnderTheQuerysContainerRuleAsync()
    {
        var body = Card(
            """<Style Selector="SelectableTextBlock.s"><Setter Property="SelectionBrush" Value="Blue" /></Style>""",
            """<Style Selector="SelectableTextBlock.s"><Setter Property="SelectionBrush" Value="Red" /></Style>""",
            """<SelectableTextBlock a:Web.Id="pick" Classes="s" Text="Pick" />""");
        var page = await fixture.CompileAsync(body);
        const string Selection = "() => getComputedStyle(document.getElementById('pick'), '::selection').backgroundColor";

        var narrow = await BrowserLayout.EvaluateAsync(page, 400, 200, Selection);
        var wide = await BrowserLayout.EvaluateAsync(page, 800, 200, Selection);

        Assert.True(page.Reusable, page.Failure);
        Assert.Empty(page.Warnings);
        var name = Assert.Single(Owned().Matches(EngineFixture.Body(page)).Select(static match => match.Groups[1].Value).Distinct());
        Assert.Contains($"@container a-card (max-width:500px){{.{name}::selection{{background:#ff0000}}", page.Css, StringComparison.Ordinal);
        Assert.Contains($"@container a-card not (max-width:500px){{.{name}::selection{{background:#0000ff}}", page.Css, StringComparison.Ordinal);
        Assert.Equal("rgb(255, 0, 0)", narrow);
        Assert.Equal("rgb(0, 0, 255)", wide);
    }

    [Fact]
    [Trait("AC", "LAYOUT-253")]
    public async Task ADrawingWhoseSizeAloneAContainerQueryChangesTakesEachSizeFromARuleAsync()
    {
        var body = Card(
            """<Style Selector="Path.s"><Setter Property="Width" Value="120" /></Style>""",
            """<Style Selector="Path.s"><Setter Property="Width" Value="70" /></Style>""",
            """<Path Classes="s" Stretch="Fill" Height="40" HorizontalAlignment="Left" Fill="Red" Data="M0,0 L10,0 L5,10 Z" />""");
        var page = await fixture.CompileAsync(body);
        const string Width = "() => String(Math.round(document.querySelector('svg').getBoundingClientRect().width))";

        var narrow = await BrowserLayout.EvaluateAsync(page, 400, 160, Width);
        var wide = await BrowserLayout.EvaluateAsync(page, 800, 160, Width);
        var narrowPixels = Pixels.Differing(await fixture.CaptureAsync(body, width: 400, height: 160), await BrowserLayout.ScreenshotAsync(page, 400, 160), 400, 160);
        var widePixels = Pixels.Differing(await fixture.CaptureAsync(body, width: 800, height: 160), await BrowserLayout.ScreenshotAsync(page, 800, 160), 800, 160);

        Assert.True(page.Reusable, page.Failure);
        Assert.Empty(page.Warnings);
        Assert.Matches(Owned(), Regex.Match(EngineFixture.Body(page), "<svg [^>]*>").Value);
        Assert.Equal("70", narrow);
        Assert.Equal("120", wide);
        Assert.InRange(narrowPixels, 0, 0.02);
        Assert.InRange(widePixels, 0, 0.02);
    }

    [Fact]
    [Trait("AC", "LAYOUT-254")]
    public async Task AnAttributeAContainerQueryChangesIsReportedAtItsElementAsync()
    {
        var page = await fixture.CompileAsync(Card(
            """<Style Selector="Rectangle.s"><Setter Property="Width" Value="120" /><Setter Property="Height" Value="130" /></Style>""",
            """<Style Selector="Rectangle.s"><Setter Property="Width" Value="70" /><Setter Property="Height" Value="80" /></Style>""",
            """<Rectangle Classes="s" RadiusX="14" RadiusY="14" StrokeThickness="3"><Rectangle.Stroke><LinearGradientBrush><GradientStop Offset="0" Color="Red" /><GradientStop Offset="1" Color="Blue" /></LinearGradientBrush></Rectangle.Stroke></Rectangle>"""));

        Assert.Contains(page.Warnings, static warning => Regex.IsMatch(warning, @"^AIOROS108: .*\(11,6\): the container query 'max-width:500' of the container 'card' changes the viewBox attribute it writes for this Rectangle, .*the web keeps what it writes at the compile width"));
    }

    [Fact]
    [Trait("AC", "LAYOUT-255")]
    public async Task ATextAContainerQueryChangesIsReportedAtItsElementAsync()
    {
        var page = await fixture.CompileAsync(Card(
            """<Style Selector="ToggleSwitch"><Setter Property="OnContent" Value="Yes" /></Style>""",
            """<Style Selector="ToggleSwitch"><Setter Property="OnContent" Value="Y" /></Style>""",
            """<ToggleSwitch IsChecked="True" />"""));

        Assert.Contains(page.Warnings, static warning => Regex.IsMatch(warning, @"^AIOROS108: .*\(11,6\): the container query 'max-width:500' of the container 'card' changes the text it writes for this ToggleSwitch"));
    }

    [Fact]
    [Trait("AC", "LAYOUT-256")]
    public async Task ElementsAContainerQueryChangesAreReportedAtTheirElementAsync()
    {
        var page = await fixture.CompileAsync(Card(
            """<Style Selector="ContentControl.s"><Setter Property="ContentTemplate"><DataTemplate><TextBlock Text="wide" /></DataTemplate></Setter></Style>""",
            """<Style Selector="ContentControl.s"><Setter Property="ContentTemplate"><DataTemplate><StackPanel><TextBlock Text="narrow" /><TextBlock Text="two" /></StackPanel></DataTemplate></Setter></Style>""",
            """<ContentControl Classes="s" Content="x" />"""));

        Assert.Contains(page.Warnings, static warning => Regex.IsMatch(warning, @"^AIOROS108: .*\(11,6\): the container query 'max-width:500' of the container 'card' changes the elements it writes for this ContentControl"));
    }

    [GeneratedRegex("class=\"(?:[^\"]* )?(q[0-9a-f]{8})[ \"]")]
    private static partial Regex Owned();
}
