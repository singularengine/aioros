using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class LabBehaviorTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "TEXT-175")]
    public async Task AButtonsMnemonicIsItsAccessKeyAsync()
    {
        var html = await fixture.HtmlAsync("""
            <StackPanel>
              <Button Content="_Show answer" />
              <Button><StackPanel><AccessText Text="_Again" /><TextBlock Text="1 min" /></StackPanel></Button>
              <Button Content="Plain_text" Tag="none" />
            </StackPanel>
            """);
        var buttons = Regex.Matches(html, "<button [^>]*>(?:(?!</button>).)*</button>").Select(match => match.Value).ToArray();

        Assert.Matches("^<button [^>]* accesskey=\"s\"[^>]*>Show answer</button>$", buttons[0]);
        Assert.Matches("^<button [^>]* accesskey=\"a\"[^>]*>.*>Again</div>", buttons[1]);
        Assert.Matches("^<button [^>]* accesskey=\"t\"[^>]*>Plaintext</button>$", buttons[2]);
    }

    [Fact]
    [Trait("AC", "TEXT-176")]
    public async Task ALabelNamesItsTargetWithoutAnIdOfItsOwnAsync()
    {
        var html = await fixture.HtmlAsync("""
            <StackPanel>
              <TextBox Name="Before" />
              <Label Content="_Name" Target="{Binding #Before}" />
              <Label Content="_Your answer" Target="{Binding #Answer}" />
              <TextBox Name="Answer" />
            </StackPanel>
            """);

        Assert.Matches("<input type=\"text\" id=\"label-target-0\" aria-labelledby=\"label-of-0\"[^>]*><label id=\"label-of-0\" data-aioros-for=\"label-target-0\" accesskey=\"n\"[^>]*>Name</label>", html);
        Assert.Matches("<label id=\"label-of-1\" data-aioros-for=\"label-target-1\" accesskey=\"y\"[^>]*>Your answer</label><input type=\"text\" id=\"label-target-1\" aria-labelledby=\"label-of-1\"", html);
    }

    [Fact]
    [Trait("AC", "MOTION-111")]
    public async Task AKeySplineEasesTheSegmentItEndsAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <StackPanel.Styles>
                <Style Selector="Border.rise">
                  <Style.Animations>
                    <Animation Duration="0:0:0.8" FillMode="Both">
                      <KeyFrame Cue="0%"><Setter Property="Opacity" Value="0" /></KeyFrame>
                      <KeyFrame Cue="100%" KeySpline="0.16,1,0.3,1"><Setter Property="Opacity" Value="1" /></KeyFrame>
                    </Animation>
                  </Style.Animations>
                </Style>
              </StackPanel.Styles>
              <Border Classes="rise" Width="20" Height="20" Background="Red" />
            </StackPanel>
            """);

        Assert.Matches("@keyframes a[0-9a-f]{8}\\{0%\\{opacity:0;animation-timing-function:cubic-bezier\\(0.16,1,0.3,1\\);\\}100%\\{opacity:1;\\}\\}", page.Css);
    }

    [Fact]
    [Trait("AC", "MOTION-112")]
    public async Task AnExpandersCrossFadeFadesItsContentAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <Expander Header="Energy" IsExpanded="True"><Expander.ContentTransition><CrossFade Duration="0:0:0.3" /></Expander.ContentTransition><TextBlock Text="Body" /></Expander>
              <Expander Header="Plain"><TextBlock Text="Body" /></Expander>
            </StackPanel>
            """);
        var html = EngineFixture.Body(page);
        var fade = Regex.Match(html, "<details class=\"c k[0-9a-f]{8} (xf[0-9a-f]{8})\" open>");

        Assert.True(fade.Success, html);
        Assert.Contains($".{fade.Groups[1].Value}::details-content{{block-size:auto;opacity:0;transition:opacity 300ms linear,content-visibility 300ms allow-discrete}}.{fade.Groups[1].Value}[open]::details-content{{opacity:1;", page.Css, StringComparison.Ordinal);
        Assert.Matches("<details class=\"c k[0-9a-f]{8}\"><summary", html);
    }

    [Fact]
    [Trait("AC", "MOTION-113")]
    public async Task AScaleToZeroIsWrittenAsTheFunctionATransitionInterpolatesAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <StackPanel.Styles>
                <Style Selector="Border.back">
                  <Setter Property="RenderTransform" Value="scaleX(0)" />
                  <Setter Property="Transitions"><Transitions><TransformOperationsTransition Property="RenderTransform" Duration="0:0:0.2" Delay="0:0:0.2" /></Transitions></Setter>
                </Style>
              </StackPanel.Styles>
              <Border Classes="back" Width="100" Height="50" Background="Blue" />
              <Border Width="100" Height="50" Background="Red"><Border.RenderTransform><ScaleTransform ScaleX="0" /></Border.RenderTransform></Border>
            </StackPanel>
            """);

        Assert.Matches("\\{transition:transform 200ms linear 200ms;[^}]*transform:scale\\(0,1\\);", page.Css);
        Assert.Contains("transform:matrix(0,0,0,1,0,0);", page.Css, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-660")]
    public async Task APageWhoseCodeWatchesItsModelIsRenderedByTheEngineAsync()
    {
        var strand = await fixture.Engine.DispatchAsync(static () => new LabStrand(), TestContext.Current.CancellationToken);
        var page = await fixture.CompileAsync("""<StackPanel><m:LabStrandText /></StackPanel>""", strand);

        Assert.False(page.Reusable);
        Assert.StartsWith("LabStrandText.OnChanged handles the model's PropertyChanged in the app's code", page.Failure, StringComparison.Ordinal);
        Assert.Contains("GAATTC", await fixture.Engine.DispatchAsync(() => EngineFixture.Body(page, strand), TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }
}
