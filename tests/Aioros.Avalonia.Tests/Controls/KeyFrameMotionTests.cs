using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class KeyFrameMotionTests(EngineFixture fixture)
{
    private const string Paused = "document.getAnimations().forEach(a => { a.pause(); a.currentTime = {0} })";

    [Fact]
    [Trait("AC", "MOTION-42")]
    public async Task GradientKeyFramesMoveEachStopAsync()
    {
        static string Stops(string first, string second, string third) =>
            $"""<GradientStop Offset="0" Color="{first}" /><GradientStop Offset="0.5" Color="{second}" /><GradientStop Offset="1" Color="{third}" />""";
        var page = await fixture.CompileAsync($$"""
            <StackPanel Spacing="10" Margin="10">
              <StackPanel.Styles>
                <Style Selector="TextBlock.glow">
                  <Style.Animations>
                    <Animation Duration="0:0:6" IterationCount="Infinite" PlaybackDirection="Alternate">
                      <KeyFrame Cue="0%"><Setter Property="Foreground"><LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,100%">{{Stops("#FF3DC8", "#7B5CFF", "#22D3EE")}}</LinearGradientBrush></Setter></KeyFrame>
                      <KeyFrame Cue="50%"><Setter Property="Foreground"><LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,100%">{{Stops("#7B5CFF", "#22D3EE", "#FF3DC8")}}</LinearGradientBrush></Setter></KeyFrame>
                      <KeyFrame Cue="100%"><Setter Property="Foreground"><LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,100%">{{Stops("#22D3EE", "#FF3DC8", "#7B5CFF")}}</LinearGradientBrush></Setter></KeyFrame>
                    </Animation>
                  </Style.Animations>
                </Style>
                <Style Selector="Border.wash">
                  <Setter Property="Background"><LinearGradientBrush StartPoint="0%,0%" EndPoint="0%,100%"><GradientStop Offset="0" Color="Red" /><GradientStop Offset="1" Color="Blue" /></LinearGradientBrush></Setter>
                  <Style.Animations>
                    <Animation Duration="0:0:2" IterationCount="Infinite">
                      <KeyFrame Cue="0%"><Setter Property="Background"><LinearGradientBrush StartPoint="0%,0%" EndPoint="0%,100%"><GradientStop Offset="0" Color="Red" /><GradientStop Offset="1" Color="Blue" /></LinearGradientBrush></Setter></KeyFrame>
                      <KeyFrame Cue="100%"><Setter Property="Background"><LinearGradientBrush StartPoint="0%,0%" EndPoint="0%,100%"><GradientStop Offset="0" Color="Lime" /><GradientStop Offset="0.5" Color="Yellow" /><GradientStop Offset="1" Color="Black" /></LinearGradientBrush></Setter></KeyFrame>
                    </Animation>
                  </Style.Animations>
                </Style>
                <Style Selector="Ellipse.orb">
                  <Setter Property="Fill"><RadialGradientBrush><GradientStop Offset="0" Color="White" /><GradientStop Offset="1" Color="Navy" /></RadialGradientBrush></Setter>
                  <Style.Animations>
                    <Animation Duration="0:0:2" IterationCount="Infinite">
                      <KeyFrame Cue="0%"><Setter Property="Fill"><RadialGradientBrush><GradientStop Offset="0" Color="White" /><GradientStop Offset="1" Color="Navy" /></RadialGradientBrush></Setter></KeyFrame>
                      <KeyFrame Cue="100%"><Setter Property="Fill"><RadialGradientBrush><GradientStop Offset="0" Color="Orange" /><GradientStop Offset="1" Color="Purple" /></RadialGradientBrush></Setter></KeyFrame>
                    </Animation>
                  </Style.Animations>
                </Style>
              </StackPanel.Styles>
              <TextBlock Classes="glow" Text="Neon" FontSize="40">
                <TextBlock.Foreground><LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,100%">{{Stops("#FF3DC8", "#7B5CFF", "#22D3EE")}}</LinearGradientBrush></TextBlock.Foreground>
              </TextBlock>
              <Border Classes="wash" Width="80" Height="40" HorizontalAlignment="Left" />
              <Ellipse Classes="orb" Width="40" Height="40" HorizontalAlignment="Left" />
            </StackPanel>
            """);
        var text = Regex.Match(page.Css, @"\.(g[0-9a-f]{8})r\.\1r\{--\1c0:#ff3dc8;--\1p0:0%;--\1c1:#7b5cff;--\1p1:50%;--\1c2:#22d3ee;--\1p2:100%;background:linear-gradient\(135deg,var\(--\1c0\) var\(--\1p0\),var\(--\1c1\) var\(--\1p1\),var\(--\1c2\) var\(--\1p2\)\);background-clip:text;");
        var key = text.Groups[1].Value;
        var quarter = await BrowserLayout.EvaluateAsync(page, 300, 200, "() => { " + Paused.Replace("{0}", "1500", StringComparison.Ordinal) + "; const e = [...document.querySelectorAll('*')].find(n => n.textContent === 'Neon' && n.children.length === 0); return getComputedStyle(e.closest('[class*=" + key + "]')).getPropertyValue('--" + key + "c0') }");
        var channels = Regex.Matches(quarter, @"\d+").Select(match => int.Parse(match.Value, System.Globalization.CultureInfo.InvariantCulture)).ToList();

        Assert.True(text.Success, page.Css);
        Assert.Contains($"@property --{key}c0{{syntax:\"<color>\";inherits:false;initial-value:transparent}}", page.Css, StringComparison.Ordinal);
        Assert.Contains($"0%{{--{key}c0:#ff3dc8;--{key}p0:0%;--{key}c1:#7b5cff;--{key}p1:50%;--{key}c2:#22d3ee;--{key}p2:100%;}}50%{{--{key}c0:#7b5cff;", page.Css, StringComparison.Ordinal);
        Assert.Matches(@"0%\{--(g[0-9a-f]{8})c0:#ff0000;--\1p0:0%;--\1c1:#0000ff;--\1p1:100%;--\1c2:#0000ff;--\1p2:100%;\}100%\{--\1c0:#00ff00;--\1p0:0%;--\1c1:#ffff00;--\1p1:50%;--\1c2:#000000;--\1p2:100%;\}", page.Css);
        Assert.Matches(@"background:radial-gradient\(ellipse 50% 50% at 50% 50%,var\(--(g[0-9a-f]{8})c0\) var\(--\1p0\),var\(--\1c1\) var\(--\1p1\)\);\}", page.Css);
        Assert.InRange(channels[0], 0x7B + 1, 0xFF - 1);
        Assert.InRange(channels[1], 0x3D + 1, 0x5C - 1);
        Assert.InRange(channels[2], 0xC8 + 1, 0xFF - 1);
    }

    [Fact]
    [Trait("AC", "MOTION-43")]
    public async Task DashOffsetKeyFramesMarchTheDashesAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel Spacing="10" Margin="10">
              <StackPanel.Styles>
                <Style Selector="Path.planned">
                  <Setter Property="StrokeDashArray" Value="4,4" />
                  <Style.Animations>
                    <Animation Duration="0:0:1.2" IterationCount="Infinite">
                      <KeyFrame Cue="0%"><Setter Property="StrokeDashOffset" Value="0" /></KeyFrame>
                      <KeyFrame Cue="100%"><Setter Property="StrokeDashOffset" Value="-8" /></KeyFrame>
                    </Animation>
                  </Style.Animations>
                </Style>
              </StackPanel.Styles>
              <Path Classes="planned" Data="M0,10 L200,10" Stroke="Blue" StrokeThickness="2" />
              <Polyline Points="0,0 100,0" Stroke="Red" StrokeThickness="2" StrokeDashArray="2,2" StrokeDashOffset="3" />
            </StackPanel>
            """);
        var html = EngineFixture.Body(page);
        var halfway = await BrowserLayout.EvaluateAsync(page, 300, 200, "() => { " + Paused.Replace("{0}", "600", StringComparison.Ordinal) + "; return getComputedStyle(document.querySelector('path[stroke-dasharray=\"8 8\"]')).strokeDashoffset }");

        Assert.Contains("0%{stroke-dashoffset:0px;}100%{stroke-dashoffset:-16px;}", page.Css, StringComparison.Ordinal);
        Assert.Equal(1, Regex.Count(html, "stroke-dashoffset="));
        Assert.Contains("stroke-dashoffset=\"6\"", html, StringComparison.Ordinal);
        Assert.Equal("-8px", halfway);
    }

    [Fact]
    [Trait("AC", "MOTION-44")]
    public async Task BoxShadowKeyFramesAreBoxShadowKeyFramesAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel Margin="40">
              <StackPanel.Styles>
                <Style Selector="Border.alert">
                  <Style.Animations>
                    <Animation Duration="0:0:0.9" IterationCount="Infinite" PlaybackDirection="Alternate">
                      <KeyFrame Cue="0%"><Setter Property="BoxShadow" Value="0 0 4 0 #33FF4D6A" /></KeyFrame>
                      <KeyFrame Cue="100%"><Setter Property="BoxShadow" Value="0 0 28 4 #CCFF4D6A" /></KeyFrame>
                    </Animation>
                  </Style.Animations>
                </Style>
              </StackPanel.Styles>
              <Border Classes="alert" Width="80" Height="24" CornerRadius="12" Background="#FF4D6A" HorizontalAlignment="Left" />
            </StackPanel>
            """);
        var halfway = await BrowserLayout.EvaluateAsync(page, 300, 200, "() => { " + Paused.Replace("{0}", "450", StringComparison.Ordinal) + "; return [...document.querySelectorAll('div')].map(d => getComputedStyle(d).boxShadow).find(s => s !== 'none') }");

        Assert.Contains("0%{box-shadow:0px 0px 4px 0px rgba(255,77,106,0.2);}100%{box-shadow:0px 0px 28px 4px rgba(255,77,106,0.8);}", page.Css, StringComparison.Ordinal);
        Assert.Contains("0px 0px 16px 2px", halfway, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MOTION-45")]
    public async Task EffectKeyFramesAndTransitionsMoveTheFilterAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel Spacing="20" Margin="20">
              <StackPanel.Styles>
                <Style Selector="Border.focus">
                  <Style.Animations>
                    <Animation Duration="0:0:1" IterationCount="Infinite" PlaybackDirection="Alternate">
                      <KeyFrame Cue="0%"><Setter Property="Effect"><BlurEffect Radius="0" /></Setter></KeyFrame>
                      <KeyFrame Cue="100%"><Setter Property="Effect"><BlurEffect Radius="20" /></Setter></KeyFrame>
                    </Animation>
                  </Style.Animations>
                </Style>
                <Style Selector="Border.lift">
                  <Setter Property="Effect"><DropShadowEffect OffsetX="0" OffsetY="2" BlurRadius="4" Color="Black" Opacity="0.3" /></Setter>
                  <Setter Property="Transitions"><Transitions><EffectTransition Property="Effect" Duration="0:0:0.3" /></Transitions></Setter>
                </Style>
                <Style Selector="Border.lift:pointerover">
                  <Setter Property="Effect"><DropShadowEffect OffsetX="0" OffsetY="12" BlurRadius="24" Color="Black" Opacity="0.5" /></Setter>
                </Style>
              </StackPanel.Styles>
              <Border Classes="focus" Width="60" Height="60" Background="Red" HorizontalAlignment="Left" />
              <Border Classes="lift" Width="60" Height="60" Background="White" HorizontalAlignment="Left" />
            </StackPanel>
            """);

        Assert.Contains("0%{filter:none;}100%{filter:blur(6.274px);}", page.Css, StringComparison.Ordinal);
        Assert.Equal(1, Regex.Count(page.Css, @"[;{]filter:blur"));
        Assert.Contains("transition:filter 300ms linear 0ms;", page.Css, StringComparison.Ordinal);
        Assert.Contains("filter:drop-shadow(0px 2px 3.309px rgba(0,0,0,0.298));", page.Css, StringComparison.Ordinal);
        Assert.Matches(@":hover[^}]*\{[^}]*filter:drop-shadow\(0px 12px 14.856px rgba\(0,0,0,0\.498\)\)!important;", page.Css);
    }
}
