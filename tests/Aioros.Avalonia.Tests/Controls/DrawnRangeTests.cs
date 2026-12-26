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

    [Fact]
    [Trait("AC", "RANGES-173")]
    public async Task AnAppsOwnRangeControlPlacesItsTemplatesRootAsAvaloniaPlacesItAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel HorizontalAlignment="Left" Spacing="20">
              <StackPanel.Resources>
                <ControlTheme x:Key="Disc" TargetType="m:Knob">
                  <Setter Property="Template">
                    <ControlTemplate>
                      <Border Background="#202030" CornerRadius="20">
                        <TextBlock Text="TEMPO" HorizontalAlignment="Center" VerticalAlignment="Center" />
                      </Border>
                    </ControlTemplate>
                  </Setter>
                </ControlTheme>
                <ControlTheme x:Key="Line" TargetType="m:Knob">
                  <Setter Property="Template">
                    <ControlTemplate>
                      <Border Height="10" VerticalAlignment="Center" Background="#202030" />
                    </ControlTemplate>
                  </Setter>
                </ControlTheme>
              </StackPanel.Resources>
              <m:Knob Theme="{StaticResource Disc}" Width="120" Height="40" Minimum="0" Maximum="100" Value="40" />
              <m:Knob Theme="{StaticResource Line}" Width="120" Height="40" Minimum="0" Maximum="100" Value="40" />
            </StackPanel>
            """);
        const string Boxes = """
            [...document.querySelectorAll('input.rgo')].map(input => {
              const box = input.parentElement;
              const top = box.getBoundingClientRect().top;
              const size = element => { const rect = element.getBoundingClientRect(); return Math.round(rect.width) + 'x' + Math.round(rect.height) + '@' + Math.round(rect.top - top); };
              return size(box.firstElementChild) + ' ' + size(input);
            }).join(' | ')
            """;

        Assert.True(page.Reusable, page.Failure);
        Assert.Equal("120x40@0 120x40@0 | 120x10@15 120x40@0", await BrowserLayout.EvaluateAsync(page, 400, 200, Boxes));
    }
}
