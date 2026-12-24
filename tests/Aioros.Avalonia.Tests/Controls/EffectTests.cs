using Aioros.Avalonia.Tests.Hosting;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class EffectTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "MEDIA-43")]
    public async Task BlurAndDropShadowEffectsAreCssFiltersAsync()
    {
        const string Body = """
            <StackPanel Orientation="Horizontal" Spacing="40" Margin="30" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Border Width="60" Height="60" Background="Red"><Border.Effect><BlurEffect Radius="10" /></Border.Effect></Border>
              <Border Width="60" Height="60" Background="Blue"><Border.Effect><DropShadowEffect OffsetX="6" OffsetY="8" BlurRadius="10" Color="Black" Opacity="0.8" /></Border.Effect></Border>
              <Border Width="60" Height="60" Background="Green"><Border.Effect><DropShadowDirectionEffect ShadowDepth="8" Direction="315" BlurRadius="4" Color="Black" /></Border.Effect></Border>
              <Border Width="60" Height="60" Background="Orange"><Border.Effect><BlurEffect Radius="0" /></Border.Effect></Border>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var web = await BrowserLayout.ServedScreenshotAsync(page, 460, 140);
        var desktop = await fixture.CaptureAsync(Body, width: 460, height: 140);

        Assert.Contains("filter:blur(3.387px);", page.Css, StringComparison.Ordinal);
        Assert.Contains("filter:drop-shadow(6px 8px 6.774px rgba(0,0,0,0.8));", page.Css, StringComparison.Ordinal);
        Assert.Contains("filter:drop-shadow(5.657px -5.657px 3.309px #000000);", page.Css, StringComparison.Ordinal);
        Assert.Equal(3, page.Css.Split("filter:").Length - 1);
        Assert.InRange(Pixels.Differing(desktop, web, 460, 140), 0, 0.03);
    }

    [Fact]
    [Trait("AC", "MEDIA-44")]
    public async Task OpacityMasksAreCssMasksAsync()
    {
        const string Body = """
            <StackPanel Orientation="Horizontal" Spacing="20" Margin="20" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Border Width="60" Height="60" Background="Green">
                <Border.OpacityMask><LinearGradientBrush StartPoint="0%,0%" EndPoint="0%,100%"><GradientStop Offset="0" Color="Black" /><GradientStop Offset="1" Color="Transparent" /></LinearGradientBrush></Border.OpacityMask>
              </Border>
              <Border Width="60" Height="60" Background="Blue">
                <Border.OpacityMask><LinearGradientBrush StartPoint="0%,50%" EndPoint="100%,50%"><GradientStop Offset="0" Color="#80000000" /><GradientStop Offset="1" Color="#FF000000" /></LinearGradientBrush></Border.OpacityMask>
              </Border>
              <Border Width="60" Height="60" Background="Red">
                <Border.OpacityMask><RadialGradientBrush><GradientStop Offset="0" Color="Black" /><GradientStop Offset="1" Color="Transparent" /></RadialGradientBrush></Border.OpacityMask>
              </Border>
              <Border Width="60" Height="60" Background="Purple">
                <Border.OpacityMask><ImageBrush Source="avares://Aioros.Avalonia.Tests/Assets/halves.png" Stretch="Uniform" /></Border.OpacityMask>
              </Border>
              <StackPanel Width="60" Height="60">
                <StackPanel.OpacityMask><LinearGradientBrush StartPoint="0%,0%" EndPoint="0%,100%"><GradientStop Offset="0" Color="Transparent" /><GradientStop Offset="1" Color="Black" /></LinearGradientBrush></StackPanel.OpacityMask>
                <Border Height="30" Background="Orange" />
                <Border Height="30" Background="Teal" />
              </StackPanel>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var web = await BrowserLayout.ServedScreenshotAsync(page, 440, 100);
        var desktop = await fixture.CaptureAsync(Body, width: 440, height: 100);

        Assert.Contains("mask:linear-gradient(180deg,#000000 0%,rgba(255,255,255,0) 100%);", page.Css, StringComparison.Ordinal);
        Assert.Equal(5, page.Css.Split("mask:").Length - 1);
        Assert.InRange(Pixels.Differing(desktop, web, 440, 100), 0, 0.03);
    }

    [Fact]
    [Trait("AC", "MEDIA-45")]
    public async Task ThreeDimensionalRotationsAreProjectiveMatricesAsync()
    {
        const string Body = """
            <StackPanel Orientation="Horizontal" Spacing="30" Margin="30" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Border Width="60" Height="60" Background="Red"><Border.RenderTransform><Rotate3DTransform AngleY="50" Depth="300" /></Border.RenderTransform></Border>
              <Border Width="60" Height="60" Background="Blue"><Border.RenderTransform><Rotate3DTransform AngleX="-40" CenterX="30" CenterY="30" Depth="200" /></Border.RenderTransform></Border>
              <Border Width="60" Height="60" Background="Green"><Border.RenderTransform><Rotate3DTransform AngleX="20" AngleY="30" AngleZ="40" /></Border.RenderTransform></Border>
              <Border Width="60" Height="60" Background="Orange">
                <Border.RenderTransform><TransformGroup><ScaleTransform ScaleX="0.8" ScaleY="0.8" /><Rotate3DTransform AngleY="-60" Depth="250" /></TransformGroup></Border.RenderTransform>
              </Border>
              <Border Width="60" Height="60" Background="Purple" RenderTransformOrigin="0,0"><Border.RenderTransform><Rotate3DTransform AngleY="45" Depth="300" /></Border.RenderTransform></Border>
              <Border Width="60" Height="60" Background="Teal" RenderTransform="rotate(20deg)" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var web = await BrowserLayout.ServedScreenshotAsync(page, 600, 140);
        var desktop = await fixture.CaptureAsync(Body, width: 600, height: 140);

        Assert.Equal(4, page.Css.Split("transform:matrix3d(").Length - 1);
        Assert.Contains("transform:matrix(0.663,0.557,-0.473,0.83,0,0);", page.Css, StringComparison.Ordinal);
        Assert.Matches(@"transform:matrix3d\(0\.643,0,0,0\.00255\d*,0,1,0,0,0,0,1,0,0,0,0,1\);", page.Css);
        Assert.Contains("transform:matrix(0.94,0.342,-0.342,0.94,0,0);", page.Css, StringComparison.Ordinal);
        Assert.InRange(Pixels.Differing(desktop, web, 600, 140), 0, 0.03);
    }
}
