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
        const string Width = "(box => box.width + 'x' + box.height)(document.querySelector('[role=progressbar] [class*=pbw]').getBoundingClientRect()) + ',' + document.querySelectorAll('[role=progressbar] [class*=pbw] ~ * > *').length";

        Assert.True(page.Reusable, page.Failure);
        Assert.DoesNotContain("<progress", at30, StringComparison.Ordinal);
        Assert.Contains("role=\"progressbar\" aria-valuemin=\"0\" aria-valuemax=\"100\" aria-valuenow=\"30\"", at30, StringComparison.Ordinal);
        Assert.Contains("aria-valuenow=\"75\"", at75, StringComparison.Ordinal);
        Assert.Equal(Regex.Replace(at30, "(?<![0-9a-f])30(?![0-9a-f])", "75"), at75);
        Assert.Equal("90x10,6", await BrowserLayout.EvaluateAsync(page, at30, 400, 100, Width));
        Assert.Equal("225x10,6", await BrowserLayout.EvaluateAsync(page, at75, 400, 100, Width));
    }

    [Fact]
    [Trait("AC", "RANGES-172")]
    public async Task ATemplatedProgressBarPlacesItsTemplatesRootAsAvaloniaPlacesItAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel Width="300" HorizontalAlignment="Left" Spacing="20">
              <StackPanel.Styles>
                <Style Selector="ProgressBar">
                  <Setter Property="Height" Value="10" />
                  <Setter Property="MinHeight" Value="10" />
                </Style>
                <Style Selector="ProgressBar.episode">
                  <Setter Property="Template">
                    <ControlTemplate>
                      <Border Classes="track" Background="#2C2535" CornerRadius="5" ClipToBounds="True">
                        <Panel>
                          <Border Name="PART_Indicator" HorizontalAlignment="Left" CornerRadius="5">
                            <Border.Background>
                              <LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,0%"><GradientStop Color="#B8A4FF" Offset="0" /><GradientStop Color="#FF8A5B" Offset="1" /></LinearGradientBrush>
                            </Border.Background>
                          </Border>
                          <UniformGrid Columns="6" Rows="1" IsHitTestVisible="False">
                            <Border Classes="tick" /><Border Classes="tick" /><Border Classes="tick" /><Border Classes="tick" /><Border Classes="tick" /><Border Classes="tick" />
                          </UniformGrid>
                        </Panel>
                      </Border>
                    </ControlTemplate>
                  </Setter>
                </Style>
                <Style Selector="ProgressBar.thin">
                  <Setter Property="Template">
                    <ControlTemplate>
                      <Border Classes="track" Height="4" VerticalAlignment="Center" Background="#2C2535">
                        <Border Name="PART_Indicator" HorizontalAlignment="Left" Background="#FF8A5B" />
                      </Border>
                    </ControlTemplate>
                  </Setter>
                </Style>
                <Style Selector="ProgressBar.episode Border.tick"><Setter Property="Width" Value="2" /><Setter Property="HorizontalAlignment" Value="Left" /><Setter Property="Background" Value="#66120F17" /></Style>
              </StackPanel.Styles>
              <ProgressBar Classes="episode" Minimum="0" Maximum="100" Value="7.4" />
              <ProgressBar Classes="thin" Minimum="0" Maximum="100" Value="50" />
            </StackPanel>
            """);
        const string Boxes = """
            [...document.querySelectorAll('[role=progressbar]')].map(bar => {
              const top = bar.getBoundingClientRect().top;
              const size = element => { const box = element.getBoundingClientRect(); return Math.round(box.width) + 'x' + Math.round(box.height) + '@' + Math.round(box.top - top); };
              const ticks = [...bar.querySelectorAll('[class*=pbw] ~ * > *')].map(tick => Math.round(tick.getBoundingClientRect().height));
              return [size(bar.firstElementChild), size(bar.querySelector('[class*=pbw]')), ...ticks].join(' ');
            }).join(' | ')
            """;

        Assert.True(page.Reusable, page.Failure);
        Assert.Equal("300x10@0 22x10@0 10 10 10 10 10 10 | 300x4@3 150x4@3", await BrowserLayout.EvaluateAsync(page, 400, 200, Boxes));
    }
}
