using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Plans;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class DrawnRangeTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "RANGES-64")]
    public async Task AGradientAStyleGivesASlidersDecreasePartFillsTheTrackUpToTheThumbAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel Width="300">
              <StackPanel.Styles>
                <Style Selector="Slider.warmth /template/ RepeatButton#PART_DecreaseButton">
                  <Setter Property="Background">
                    <LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,0%">
                      <GradientStop Color="#2A6BFF" Offset="0" />
                      <GradientStop Color="#FF8A2A" Offset="1" />
                    </LinearGradientBrush>
                  </Setter>
                </Style>
              </StackPanel.Styles>
              <Slider Classes="warmth" Minimum="0" Maximum="100" Value="40" />
              <Slider Minimum="0" Maximum="100" Value="40" />
            </StackPanel>
            """);

        var html = EngineFixture.Body(page);
        var names = Regex.Matches(html, "<input type=\"range\"[^>]*class=\"[^\"]*(rg[0-9a-f]+)").Select(static match => match.Groups[1].Value).ToList();
        string Rule(string name) => string.Concat(page.Css.Split('\n').Where(line => line.StartsWith("." + name, StringComparison.Ordinal)));

        Assert.Equal(2, names.Count);
        Assert.Contains("linear-gradient(90deg,#2a6bff 0%,#ff8a2a 100%) 0 0/var(--p) 100% no-repeat", Rule(names[0]), StringComparison.Ordinal);
        Assert.DoesNotContain("#2a6bff", Rule(names[1]), StringComparison.Ordinal);
        Assert.DoesNotContain("--f:transparent", Rule(names[1]), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "RANGES-65")]
    public async Task AnAppsOwnRangeControlIsARangeInputOverItsTemplateAsync()
    {
        const string Body = """
            <StackPanel>
              <StackPanel.Resources>
                <ControlTheme x:Key="Disc" TargetType="m:Knob">
                  <Setter Property="Template">
                    <ControlTemplate>
                      <Grid Width="64" Height="64">
                        <Ellipse Fill="#202030" />
                        <TextBlock Text="TEMPO" HorizontalAlignment="Center" VerticalAlignment="Center" />
                      </Grid>
                    </ControlTemplate>
                  </Setter>
                </ControlTheme>
              </StackPanel.Resources>
              <m:Knob Theme="{StaticResource Disc}" Minimum="60" Maximum="180" SmallChange="5" Value="{Binding Tempo}" />
            </StackPanel>
            """;
        var page = await fixture.PlansLikeAvaloniaAsync(Body, new Mixer());
        var html = EngineFixture.Body(page, new Mixer());
        var field = Regex.Match(html, "<input type=\"range\" name=\"(f[^\"]+)\" min=\"60\" max=\"180\" step=\"5\" value=\"120\"[^>]* data-change").Groups[1].Value;
        var engine = new Mixer();
        var planned = new Mixer();

        await fixture.PostAsync(Body, engine, (field, "150"));
        var status = await PlanForms.ApplyAsync(page.Plan, [planned], ImmutableDictionary<string, string>.Empty.Add(field, "150"), new AdapterSlotResolver());

        Assert.NotEmpty(field);
        Assert.Matches(">TEMPO<(?:(?!</div>).)*</div>(?:(?!<input).)*<input type=\"range\"", html);
        Assert.Equal((150d, (PostStatus?)PostStatus.Rendered, 150d), (engine.Tempo, status, planned.Tempo));
    }
}
