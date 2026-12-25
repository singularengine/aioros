using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class LabTextTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "TEXT-107")]
    public async Task FieldsWithoutAWidthAreAsWideAsTheirTextAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <NumericUpDown Value="3" />
              <MaskedTextBox Mask="000" />
              <NumericUpDown Value="3" Width="120" />
            </StackPanel>
            """);
        var inputs = Regex.Matches(EngineFixture.Body(page), "<input type=\"(?:number|text)\"[^>]*class=\"([^\"]*)\"").Select(static match => match.Groups[1].Value.Split(' ').Contains("fs")).ToArray();

        Assert.Equal([true, true, false], inputs);
        Assert.Contains("input.fs{field-sizing:content}", page.Css, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "TEXT-108")]
    public async Task JustifiedAndEndAlignedTextsAreWrittenAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <TextBlock TextWrapping="Wrap" TextAlignment="Justify" Text="Justified text" />
              <TextBlock TextAlignment="End" Text="End text" />
            </StackPanel>
            """);

        Assert.Contains("text-align:justify;", page.Css, StringComparison.Ordinal);
        Assert.Contains("text-align:end;", page.Css, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "TEXT-109")]
    public async Task ARaisedOrLoweredRunStandsWhereAvaloniaPutsItAsync()
    {
        var page = await fixture.CompileAsync("""<TextBlock>Note<Run BaselineAlignment="Superscript" FontSize="11">1</Run> and H<Run BaselineAlignment="Subscript">2</Run>O</TextBlock>""");

        Assert.Contains("{font-size:11px;vertical-align:top;}", page.Css, StringComparison.Ordinal);
        Assert.Contains("{vertical-align:bottom;}", page.Css, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "TEXT-110")]
    public async Task AFontSizeAndALineHeightAPanelBindsForItsTextsAreFollowedAsync()
    {
        const string Body = """<Grid TextElement.FontSize="{Binding BodySize}" TextBlock.LineHeight="{Binding BodyLine}"><TextBlock Text="Body" /></Grid>""";
        var page = await fixture.PlansLikeAvaloniaAsync(Body, new Reader(15, 24, 2), new Reader(20, 32, 2));

        Assert.Contains("style=\"--aioros-font-size:20px;--aioros-line-height:32px\"", EngineFixture.Body(page, new Reader(20, 32, 2)), StringComparison.Ordinal);
        Assert.Contains("font-size:var(--aioros-font-size);", page.Css, StringComparison.Ordinal);
        Assert.Contains("line-height:var(--aioros-line-height);", page.Css, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "TEXT-111")]
    public async Task AGenericFontFamilyIsFollowedAsAvaloniaFollowsItAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <TextBlock FontFamily="monospace" Text="Mono" />
              <TextBlock FontFamily="Missing Mono, monospace" Text="Listed" />
            </StackPanel>
            """);

        Assert.Contains("font-family:monospace,", page.Css, StringComparison.Ordinal);
        Assert.Contains("font-family:\"Missing Mono\",Inter,system-ui,sans-serif;", page.Css, StringComparison.Ordinal);
        Assert.DoesNotContain("\"monospace\"", page.Css, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "TEXT-112")]
    public async Task ASlantedRunTheAppsFontHasNoSlantedFaceOfItsWeightForIsSlantedFromTheUprightFaceAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <TextBlock FontFamily="avares://Aioros.Avalonia.Tests/Assets/Fonts/Display#Noto Serif Display" FontWeight="Medium" FontSize="76">The last <Span FontStyle="Italic">keepers</Span> of the light</TextBlock>
              <TextBlock FontFamily="avares://Aioros.Avalonia.Tests/Assets/Fonts/Display#Noto Serif Display" FontStyle="Italic" Text="Plain italic" />
            </StackPanel>
            """);
        var span = Regex.Match(EngineFixture.Body(page), "<span class=\"(k[0-9a-f]+)\">keepers</span>").Groups[1].Value;
        var plain = Regex.Match(EngineFixture.Body(page), "<div class=\"(k[0-9a-f]+)\">Plain italic</div>").Groups[1].Value;
        var upright = Regex.Matches(page.Css, "@font-face\\{font-family:\"Noto Serif Display upright\";src:url\\([^)]*/([A-Za-z-]+)\\.ttf\\)").Select(static match => match.Groups[1].Value);

        Assert.Matches($"\\.{span}\\{{font-style:italic;font-family:\"Noto Serif Display upright\",", page.Css);
        Assert.Equal(["NotoSerifDisplay-Medium"], upright);
        Assert.DoesNotMatch($"\\.{plain}\\{{[^}}]*upright", page.Css);
    }

    [Fact]
    [Trait("AC", "TEXT-113")]
    public async Task TextsUnderAPanelThatSetsAnotherFontTakeThatFontsLinesAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <StackPanel TextElement.FontFamily="avares://Aioros.Avalonia.Tests/Assets/Fonts/Display#Noto Serif Display">
                <TextBlock Text="Inside" />
                <TextBlock Text="Again" FontFamily="fonts:Inter#Inter" />
              </StackPanel>
              <TextBlock Text="Outside" />
            </StackPanel>
            """);
        var body = EngineFixture.Body(page);
        string Class(string text) => Regex.Match(body, $"<div class=\"(?:[a-z]+ )*(k[0-9a-f]+)\">{text}<").Groups[1].Value;
        var panel = Regex.Match(body, "<div class=\"(?:[a-z]+ )*(k[0-9a-f]+)\"><div class=\"(?:[a-z]+ )*k[0-9a-f]+\">Inside").Groups[1].Value;
        var root = Regex.Match(page.Css, "^\\*\\{line-height:round\\(up,calc\\(var\\(--aioros-line,(1\\.[0-9]+)\\)\\*1em\\),1px\\)\\}").Groups[1].Value;

        Assert.NotEmpty(root);
        Assert.Matches($"\\.{panel}\\{{[^}}]*--aioros-line:1\\.362;", page.Css);
        Assert.DoesNotMatch($"\\.{Class("Inside")}\\{{[^}}]*--aioros-line", page.Css);
        Assert.Matches($"\\.{Class("Again")}\\{{[^}}]*--aioros-line:{Regex.Escape(root)};", page.Css);
        Assert.DoesNotMatch($"\\.{Class("Outside")}\\{{[^}}]*--aioros-line", page.Css);
    }

    [Fact]
    [Trait("AC", "TEXT-114")]
    public async Task TheRunsOfATextWithALineHeightKeepItsLinesAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <TextBlock FontSize="76" LineHeight="86" TextWrapping="Wrap">The last <Span FontStyle="Italic">keepers</Span> <Run FontWeight="Bold">of</Run> the light</TextBlock>
              <TextBlock FontSize="20">Plain <Span FontStyle="Italic">aside</Span></TextBlock>
            </StackPanel>
            """);
        var body = EngineFixture.Body(page);
        string Rule(string text) => Regex.Match(page.Css, $"\\.{Regex.Match(body, $"<span class=\"(k[0-9a-f]+)\">{text}<").Groups[1].Value}\\{{[^}}]*\\}}").Value;

        Assert.Contains("line-height:inherit;", Rule("keepers"), StringComparison.Ordinal);
        Assert.Contains("line-height:inherit;", Rule("of"), StringComparison.Ordinal);
        Assert.DoesNotContain("line-height", Rule("aside"), StringComparison.Ordinal);
    }
}
