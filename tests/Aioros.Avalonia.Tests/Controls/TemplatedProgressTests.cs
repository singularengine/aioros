using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class TemplatedProgressTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "RANGES-156")]
    public async Task AProgressBarWhoseTemplateAStyleSetsIsDrawnAsItsTemplateAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel Width="300" HorizontalAlignment="Left">
              <StackPanel.Styles>
                <Style Selector="ProgressBar.episode">
                  <Setter Property="Height" Value="10" />
                  <Setter Property="Template">
                    <ControlTemplate>
                      <Border Background="#2C2535" CornerRadius="5" ClipToBounds="True">
                        <Panel>
                          <Border Name="PART_Indicator" HorizontalAlignment="Left" CornerRadius="5">
                            <Border.Background>
                              <LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,0%"><GradientStop Color="#B8A4FF" Offset="0" /><GradientStop Color="#FF8A5B" Offset="1" /></LinearGradientBrush>
                            </Border.Background>
                          </Border>
                          <UniformGrid Columns="6" Rows="1">
                            <Border Classes="tick" /><Border Classes="tick" /><Border Classes="tick" /><Border Classes="tick" /><Border Classes="tick" /><Border Classes="tick" />
                          </UniformGrid>
                        </Panel>
                      </Border>
                    </ControlTemplate>
                  </Setter>
                </Style>
                <Style Selector="ProgressBar.episode Border.tick"><Setter Property="Width" Value="2" /><Setter Property="HorizontalAlignment" Value="Left" /><Setter Property="Background" Value="#66120F17" /></Style>
              </StackPanel.Styles>
              <ProgressBar Classes="episode" Minimum="0" Maximum="100" Value="{Binding Progress}" />
            </StackPanel>
            """, new Episode(30));
        var at30 = EngineFixture.Body(page, new Episode(30));
        var at75 = EngineFixture.Body(page, new Episode(75));
        const string Width = "String(document.querySelector('[role=progressbar] [class*=pbw]').getBoundingClientRect().width) + ',' + document.querySelectorAll('[role=progressbar] [class*=pbw] ~ * > *').length";

        Assert.True(page.Reusable, page.Failure);
        Assert.DoesNotContain("<progress", at30, StringComparison.Ordinal);
        Assert.Contains("role=\"progressbar\" aria-valuemin=\"0\" aria-valuemax=\"100\" aria-valuenow=\"30\"", at30, StringComparison.Ordinal);
        Assert.Contains("aria-valuenow=\"75\"", at75, StringComparison.Ordinal);
        Assert.Equal(Regex.Replace(at30, "30", "75"), at75);
        Assert.Equal("90,6", await BrowserLayout.EvaluateAsync(page, at30, 400, 100, Width));
        Assert.Equal("225,6", await BrowserLayout.EvaluateAsync(page, at75, 400, 100, Width));
    }
}
