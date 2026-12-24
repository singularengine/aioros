using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class TransformMotionTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "MOTION-40")]
    public async Task BoundTransformMembersFollowTheModelAsync()
    {
        const string Body = """
            <StackPanel Orientation="Horizontal" Spacing="30" Margin="30" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Panel Width="40" Height="80" RenderTransformOrigin="50%,50%">
                <Panel.RenderTransform>
                  <RotateTransform Angle="{Binding Angle}"><RotateTransform.Transitions><Transitions><DoubleTransition Property="Angle" Duration="0:0:0.8" Easing="CubicEaseInOut" /></Transitions></RotateTransform.Transitions></RotateTransform>
                </Panel.RenderTransform>
                <Ellipse Width="40" Height="40" Fill="Orange" VerticalAlignment="Top" />
              </Panel>
              <Border Width="40" Height="40" Background="Blue">
                <Border.RenderTransform>
                  <TranslateTransform Y="{Binding Offset}"><TranslateTransform.Transitions><Transitions><DoubleTransition Property="Y" Duration="0:0:0.7" /></Transitions></TranslateTransform.Transitions></TranslateTransform>
                </Border.RenderTransform>
              </Border>
              <Border Width="60" Height="60" Background="Red">
                <Border.RenderTransform><Rotate3DTransform AngleY="{Binding Angle}" Depth="300" /></Border.RenderTransform>
              </Border>
              <Border Width="40" Height="40" Background="Green">
                <Border.RenderTransform><RotateTransform Angle="{Binding Angle}" CenterX="10" CenterY="10" /></Border.RenderTransform>
              </Border>
              <Border Width="40" Height="40" Background="Teal">
                <Border.RenderTransform><ScaleTransform ScaleX="{Binding Scale}" ScaleY="{Binding Scale}" /></Border.RenderTransform>
              </Border>
              <Border Width="40" Height="40" Background="Purple">
                <Border.RenderTransform><SkewTransform AngleX="{Binding Angle}" /></Border.RenderTransform>
              </Border>
            </StackPanel>
            """;
        var other = new TurnModel { Angle = -50, Offset = 25, Scale = 0.6 };
        var page = await fixture.PlansLikeAvaloniaAsync(Body, new TurnModel(), other);
        var html = EngineFixture.Body(page, new TurnModel());
        var web = await BrowserLayout.ScreenshotAsync(page, EngineFixture.Body(page, other), 480, 160);
        var desktop = await fixture.CaptureAsync(Body, other, 480, 160);

        Assert.Contains("style=\"transform:rotate(30deg)\"", html, StringComparison.Ordinal);
        Assert.Contains("style=\"transform:translate(0px,10px)\"", html, StringComparison.Ordinal);
        Assert.Contains("style=\"transform:perspective(300px) rotateZ(0deg) rotateY(30deg) rotateX(0deg)\"", html, StringComparison.Ordinal);
        Assert.Contains("style=\"transform:translate(10px,10px) rotate(30deg) translate(-10px,-10px)\"", html, StringComparison.Ordinal);
        Assert.Contains("style=\"transform:scale(1.5,1.5)\"", html, StringComparison.Ordinal);
        Assert.Contains("style=\"transform:matrix(1,0,0.577,1,0,0)\"", html, StringComparison.Ordinal);
        Assert.InRange(Pixels.Differing(desktop, web, 480, 160), 0, 0.03);
    }

    [Fact]
    [Trait("AC", "MOTION-41")]
    public async Task TransformMemberTransitionsAreTransformTransitionsAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <Border Classes="turn" Width="40" Height="40" Background="Orange">
                <Border.RenderTransform>
                  <RotateTransform Angle="{Binding Angle}"><RotateTransform.Transitions><Transitions><DoubleTransition Property="Angle" Duration="0:0:0.8" Easing="CubicEaseInOut" /></Transitions></RotateTransform.Transitions></RotateTransform>
                </Border.RenderTransform>
              </Border>
              <Border Classes="slide" Width="40" Height="40" Background="Blue">
                <Border.Transitions><Transitions><DoubleTransition Property="Opacity" Duration="0:0:0.2" /></Transitions></Border.Transitions>
                <Border.RenderTransform>
                  <TranslateTransform Y="{Binding Offset}"><TranslateTransform.Transitions><Transitions><DoubleTransition Property="Y" Duration="0:0:0.7" /></Transitions></TranslateTransform.Transitions></TranslateTransform>
                </Border.RenderTransform>
              </Border>
              <Border Classes="drift" Width="40" Height="40" Background="Green">
                <Border.RenderTransform>
                  <TransformGroup>
                    <TranslateTransform X="5" Y="5">
                      <TranslateTransform.Transitions><Transitions><DoubleTransition Property="X" Duration="0:0:0.3" /><DoubleTransition Property="Y" Duration="0:0:0.5" Delay="0:0:0.1" /></Transitions></TranslateTransform.Transitions>
                    </TranslateTransform>
                  </TransformGroup>
                </Border.RenderTransform>
              </Border>
              <Border Classes="still" Width="40" Height="40" Background="Red"><Border.RenderTransform><RotateTransform Angle="{Binding Angle}" /></Border.RenderTransform></Border>
            </StackPanel>
            """, new TurnModel());

        Assert.Contains("transition:transform 800ms cubic-bezier(.65,0,.35,1) 0ms;", page.Css, StringComparison.Ordinal);
        Assert.Contains("transition:opacity 200ms linear 0ms,transform 700ms linear 0ms;", page.Css, StringComparison.Ordinal);
        Assert.Contains("transition:transform 500ms linear 100ms;", page.Css, StringComparison.Ordinal);
        Assert.Equal(3, page.Css.Split("transition:").Length - 1);
    }
}
