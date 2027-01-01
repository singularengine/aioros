using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Microsoft.Playwright;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class LabLayoutTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "LAYOUT-121")]
    public async Task APanelThatArrangesItsChildrenInItsOwnCodeIsWrittenWhereItPlacesThemAsync()
    {
        var html = await LaidOutAsync("""
            <StackPanel>
              <m:Masonry Width="300">
                <Border Height="40" Background="Red" /><Border Height="60" Background="Green" /><Border Height="50" Background="Blue" /><Border Height="30" Background="Gray" />
              </m:Masonry>
            </StackPanel>
            """);
        var stretched = await fixture.CompileAsync("""<m:Masonry><Border Height="40" /><Border Height="60" /></m:Masonry>""");
        var bound = await fixture.CompileAsync("""
            <ItemsControl ItemsSource="{Binding Portions}">
              <ItemsControl.ItemsPanel><ItemsPanelTemplate><m:Masonry /></ItemsPanelTemplate></ItemsControl.ItemsPanel>
              <ItemsControl.ItemTemplate><DataTemplate x:DataType="m:Portion"><TextBlock Text="{Binding Name}" /></DataTemplate></ItemsControl.ItemTemplate>
            </ItemsControl>
            """, new Kitchen());

        Assert.Contains("position:relative;isolation:isolate;height:90px;min-height:90px;min-width:300px;", html, StringComparison.Ordinal);
        Assert.Contains("position:absolute;left:0px;top:0px;width:150px;height:40px;", html, StringComparison.Ordinal);
        Assert.Contains("position:absolute;left:150px;top:0px;width:150px;height:60px;", html, StringComparison.Ordinal);
        Assert.Contains("position:absolute;left:0px;top:40px;width:150px;height:50px;", html, StringComparison.Ordinal);
        Assert.Contains("position:absolute;left:150px;top:60px;width:150px;height:30px;", html, StringComparison.Ordinal);
        Assert.Contains(stretched.Warnings, static warning => warning.Contains("Masonry arranges its children in its ArrangeOverride", StringComparison.Ordinal) && warning.Contains("they do not follow another width", StringComparison.Ordinal));
        Assert.DoesNotContain((await fixture.CompileAsync("""<m:Masonry Width="300"><Border Height="40" /></m:Masonry>""")).Warnings, static warning => warning.Contains("ArrangeOverride", StringComparison.Ordinal));
        Assert.False(bound.Reusable);
        Assert.Contains("places the items of a bound list in its ArrangeOverride", bound.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "LAYOUT-122")]
    public async Task AControlThatDrawsItselfIsDrawnAtTheSizeAvaloniaArrangesItAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <Panel Width="380" Height="380"><m:LevelBar Level="1" /></Panel>
              <StackPanel Width="300"><m:LevelBar Level="1" Height="110" /></StackPanel>
              <Grid Width="500" Height="300" RowDefinitions="20,*"><m:LevelBar Grid.Row="1" Level="1" /></Grid>
              <m:LevelBar Level="1" Height="40" />
            </StackPanel>
            """);
        var html = page.Css + EngineFixture.Body(page);
        var sizes = Regex.Matches(html, "<svg[^>]*width=\"([0-9.]+)\" height=\"([0-9.]+)\"").Select(static match => match.Groups[1].Value + "x" + match.Groups[2].Value).ToArray();

        Assert.Equal(["380x380", "300x110", "500x280"], sizes[..3]);
        Assert.Contains("max-width:100%;height:auto", html, StringComparison.Ordinal);
        Assert.All(Regex.Matches(html, "<svg [^>]*>").Select(static match => match.Value), static svg => Assert.Contains(" overflow=\"visible\"", svg, StringComparison.Ordinal));
        Assert.DoesNotContain(page.Warnings, static warning => warning.StartsWith("LevelBar draws itself", StringComparison.Ordinal));
        Assert.Single(Regex.Matches(html, "<svg [^>]*data-aioros-events=\"w\""));
        Assert.Contains("width:100%;height:auto;", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "LAYOUT-123")]
    public async Task AListItemsWidthAndMarginFromAStyleAreWrittenAsync()
    {
        var html = await LaidOutAsync("""
            <ListBox>
              <ListBox.Styles><Style Selector="ListBoxItem"><Setter Property="Width" Value="46" /><Setter Property="MinWidth" Value="40" /><Setter Property="MaxWidth" Value="60" /><Setter Property="Margin" Value="0,0,8,8" /></Style></ListBox.Styles>
              <ListBoxItem Content="One" /><ListBoxItem Content="Two" />
            </ListBox>
            """);

        Assert.Contains("width:46px;min-width:40px;max-width:60px;margin:0px 8px 8px 0px;", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "LAYOUT-124")]
    public async Task AToggleContentAlignmentPlacesItsContentAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <ToggleButton Width="56" Height="56" HorizontalContentAlignment="Stretch" VerticalContentAlignment="Stretch"><Border Background="Red" /></ToggleButton>
              <ToggleButton Width="56" Height="56" HorizontalContentAlignment="Right" VerticalContentAlignment="Bottom"><Border Width="8" Height="8" Background="Red" /></ToggleButton>
            </StackPanel>
            """);

        Assert.Contains("display:inline-grid;justify-items:stretch;align-items:stretch;", page.Css, StringComparison.Ordinal);
        Assert.Contains("display:inline-flex;align-items:safe flex-end;justify-content:safe flex-end;", page.Css, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "LAYOUT-125")]
    public async Task ATransitioningContentControlsPaddingIsWrittenAsync()
    {
        var page = await fixture.CompileAsync("""<TransitioningContentControl Padding="28,20"><TextBlock Text="Hero" /></TransitioningContentControl>""");

        Assert.Contains("padding:20px 28px 20px 28px;", page.Css + EngineFixture.Body(page), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "LAYOUT-126")]
    public async Task AGridOfFixedAndAutomaticTracksPacksThemAtItsStartAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <Grid RowDefinitions="Auto,Auto" ColumnDefinitions="*,24,*" Height="300"><TextBox Grid.Column="0" /><TextBox Grid.Row="1" Grid.Column="2" /></Grid>
              <Grid ColumnDefinitions="Auto,Auto"><TextBlock Text="A" /><TextBlock Grid.Column="1" Text="B" /></Grid>
              <Grid RowDefinitions="Auto,*" Height="100"><TextBlock Text="C" /></Grid>
            </StackPanel>
            """);
        var css = page.Css + EngineFixture.Body(page);

        Assert.Matches("grid-template-rows:[^;]*;[^}\"]*align-content:start;", css);
        Assert.Matches("grid-template-columns:max-content max-content;[^}\"]*justify-content:start;", css);
        Assert.Equal(1, Regex.Count(css, "align-content:start;"));
        Assert.Equal(1, Regex.Count(css, "justify-content:start;"));
    }

    [Fact]
    [Trait("AC", "LAYOUT-127")]
    public async Task AFieldWithAMarginStaysInsideItsCellAsync()
    {
        var page = await fixture.CompileAsync("""
            <Grid Width="720" ColumnDefinitions="Auto,*,Auto" HorizontalAlignment="Left">
              <TextBlock Text="Before" /><Slider Grid.Column="1" Margin="16,0" /><TextBlock Grid.Column="2" Text="After" />
            </Grid>
            """);
        var gaps = await BrowserLayout.EvaluateAsync(page, 800, 200, """
            () => {
              const box = e => e.getBoundingClientRect(), slider = box(document.querySelector('input[type=range]'))
              const texts = [...document.querySelectorAll('span,div')].filter(e => e.children.length === 0 && ['Before', 'After'].includes(e.textContent.trim())).map(box)
              return [Math.round(slider.left - texts[0].right), Math.round(texts[1].left - slider.right)].join(',')
            }
            """);

        Assert.Equal("16,16", gaps);
    }

    [Fact]
    [Trait("AC", "LAYOUT-128")]
    public async Task AnElementsAdornerIsLaidOverItAsync()
    {
        var html = await LaidOutAsync("""
            <StackPanel>
              <Border Width="120" Height="80" Background="Gray">
                <AdornerLayer.Adorner>
                  <Panel><TextBlock Text="Width" HorizontalAlignment="Center" VerticalAlignment="Top" /><TextBlock Text="Depth" HorizontalAlignment="Right" VerticalAlignment="Center" /></Panel>
                </AdornerLayer.Adorner>
              </Border>
            </StackPanel>
            """);
        var anchor = Regex.Match(html, "anchor-name:(--aioros-adorned[0-9]+);").Groups[1].Value;

        Assert.NotEmpty(anchor);
        var box = Regex.Match(html, $"\\.(k[0-9a-f]+)\\{{position:absolute;position-anchor:{anchor};top:anchor\\(top\\);left:anchor\\(left\\);width:anchor-size\\(width\\);height:anchor-size\\(height\\);").Groups[1].Value;

        Assert.NotEmpty(box);
        Assert.Matches($"anchor-name:{anchor};[^@]*<div class=\"{box}\">.*>Width<.*>Depth<", html.Replace("\n", string.Empty, StringComparison.Ordinal));
        await fixture.PlansLikeAvaloniaAsync("""
            <ItemsControl ItemsSource="{Binding Items}">
              <ItemsControl.ItemTemplate><DataTemplate x:DataType="m:Meter">
                <Border Width="120" Height="40" Background="Gray">
                  <AdornerLayer.Adorner><TextBlock Text="{Binding Level}" HorizontalAlignment="Right" /></AdornerLayer.Adorner>
                </Border>
              </DataTemplate></ItemsControl.ItemTemplate>
            </ItemsControl>
            """, new Meters(0.25, 0.5), new Meters(0.75, 0.5, 0.25));
    }

    [Fact]
    [Trait("AC", "BUTTONS-147")]
    public async Task ACheckBoxHoldingASwitchDrawsOnlyItsOwnMarkAsync()
    {
        static string Mark(string html) => Regex.Match(html, "<label class=\"(mk[0-9a-f]+)").Groups[1].Value;
        var on = await LaidOutAsync("""<StackPanel><CheckBox><ToggleSwitch IsChecked="True">One</ToggleSwitch></CheckBox></StackPanel>""");
        var off = await LaidOutAsync("""<StackPanel><CheckBox><ToggleSwitch IsChecked="False">One</ToggleSwitch></CheckBox></StackPanel>""");
        var rule = Regex.Match(on, $"\\.{Mark(on)}[^{{]*\\{{[^}}]*\\}}").Value;

        Assert.Equal(Mark(on), Mark(off));
        Assert.DoesNotContain("M10 5Q", rule, StringComparison.Ordinal);
    }

    private async Task<string> LaidOutAsync(string body)
    {
        var page = await fixture.CompileAsync(body);
        return page.Css + "\n" + EngineFixture.Body(page);
    }

    [Fact]
    [Trait("AC", "LAYOUT-129")]
    public async Task AControlThatDrawsItselfAcrossThePageIsDrawnAgainAtTheBrowsersWidthAsync()
    {
        await using var app = await PageServer.StartServedAsync(fixture, PageServer.Page("/drawn", "Drawn", static _ => null));
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var drawn = new List<string>();
        foreach (var (width, height) in new[] { (390, 800), (1600, 1000) })
        {
            var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = width, Height = height } });
            await page.GotoAsync(PageServer.Address(app) + "/drawn");
            await page.WaitForFunctionAsync("() => { const s = document.querySelector('svg[data-aioros-events=\"w\"]'); return s && Math.abs(s.width.baseVal.value - s.getBoundingClientRect().width) < 1 && !document.querySelector('form[aria-busy=\"true\"]'); }");
            drawn.Add(await page.EvaluateAsync<string>("() => { const s = document.querySelector('svg[data-aioros-events=\"w\"]'); return s.getBoundingClientRect().width + '|' + [...s.querySelectorAll('path')].map(p => p.getAttribute('d')).join('|'); }"));
        }

        Assert.Equal(["350|M34 20L340 20|M340 15L350 15L350 25L340 25L340 15Z", "1560|M34 20L1550 20|M1550 15L1560 15L1560 25L1550 25L1550 15Z"], drawn);
    }

    [Fact]
    [Trait("AC", "LAYOUT-303")]
    public async Task AStackPanelsSpacingBoundFromTheModelIsWrittenByTheEngineAsTheModelGivesItAsync()
    {
        const string Body = """<StackPanel Orientation="Horizontal" Spacing="{Binding Spacing}"><Border Width="40" Height="30" Background="Red" /><Border Width="40" Height="30" Background="Blue" /></StackPanel>""";

        var overlapping = await fixture.CompileAsync(Body, Huddle.Overlapping);
        var apart = await fixture.CompileAsync(Body, Huddle.Apart);
        var stack = Regex.Match(EngineFixture.Body(overlapping, Huddle.Overlapping), "^<div class=\"([^\"]+)\"").Groups[1].Value;

        Assert.False(overlapping.Reusable);
        Assert.Contains("StackPanel.Spacing is bound, and the plan does not follow it", overlapping.Failure, StringComparison.Ordinal);
        Assert.Contains(" sor6", " " + stack, StringComparison.Ordinal);
        Assert.Contains(":where(.sor6>*+*,", overlapping.Css, StringComparison.Ordinal);
        Assert.Contains("margin-inline-start:-6px}", overlapping.Css, StringComparison.Ordinal);
        Assert.DoesNotContain("gap:", overlapping.Css, StringComparison.Ordinal);
        Assert.Contains("gap:8px;", apart.Css, StringComparison.Ordinal);
        Assert.DoesNotContain("sor", EngineFixture.Body(apart, Huddle.Apart), StringComparison.Ordinal);
    }
}
