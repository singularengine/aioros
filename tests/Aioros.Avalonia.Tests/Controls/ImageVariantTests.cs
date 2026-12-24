using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class ImageVariantTests(EngineFixture fixture)
{
    private const string Asset = "avares://Aioros.Avalonia.Tests/Assets/halves.png";

    private static string Halves => Address("halves");

    [Fact]
    [Trait("AC", "MEDIA-34")]
    public async Task AnImageBrushsOpacityFadesItsBackgroundAsAvaloniaDrawsItAsync()
    {
        var body = $"""
            <StackPanel Orientation="Horizontal" Spacing="10" Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Border Width="60" Height="60"><Border.Background><ImageBrush Source="{Asset}" Stretch="Fill" Opacity="0.5" /></Border.Background></Border>
              <Panel Width="60" Height="60"><Panel.Background><ImageBrush Source="{Asset}" Stretch="Fill" Opacity="0.5" TileMode="Tile" DestinationRect="0,0,20,10" /></Panel.Background></Panel>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(body);
        var web = await BrowserLayout.ServedScreenshotAsync(page, 160, 80);
        var desktop = await fixture.CaptureAsync(body, width: 160, height: 80);

        Assert.Contains($"background:url({Halves}?o=0.5) 50% 50%/100% 100% no-repeat;", page.Css, StringComparison.Ordinal);
        Assert.Contains($"background:url({Halves}?o=0.5) 0px 0px/20px 10px repeat;", page.Css, StringComparison.Ordinal);
        Assert.InRange(Pixels.Differing(desktop, web, 160, 80, tolerance: 12), 0, 0.03);
    }

    [Fact]
    [Trait("AC", "MEDIA-35")]
    public async Task FlippedTilesAreDrawnAsAvaloniaMirrorsThemAsync()
    {
        static string Tile(string mode) => $"""<Rectangle Width="60" Height="60"><Rectangle.Fill><ImageBrush Source="{Asset}" Stretch="Fill" TileMode="{mode}" DestinationRect="0,0,20,10" /></Rectangle.Fill></Rectangle>""";
        var body = $"""
            <StackPanel Orientation="Horizontal" Spacing="10" Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top">
              {Tile("FlipX")}
              {Tile("FlipY")}
              {Tile("FlipXY")}
              <Path Data="M0,0 L60,0 L60,60 L0,60 Z"><Path.Fill><ImageBrush Source="{Asset}" Stretch="Fill" TileMode="FlipX" DestinationRect="0,0,20,10" /></Path.Fill></Path>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(body);
        var html = EngineFixture.Body(page);
        var web = await BrowserLayout.ServedScreenshotAsync(page, 300, 80);
        var desktop = await fixture.CaptureAsync(body, width: 300, height: 80);

        Assert.Contains($"background:url({Halves}?f=x) 0px 0px/40px 10px repeat;", page.Css, StringComparison.Ordinal);
        Assert.Contains($"background:url({Halves}?f=y) 0px 0px/20px 20px repeat;", page.Css, StringComparison.Ordinal);
        Assert.Contains($"background:url({Halves}?f=xy) 0px 0px/40px 20px repeat;", page.Css, StringComparison.Ordinal);
        Assert.Contains("patternUnits=\"userSpaceOnUse\" x=\"0\" y=\"0\" width=\"40\" height=\"10\"><svg width=\"20\" height=\"10\">", html, StringComparison.Ordinal);
        Assert.Contains("<g transform=\"matrix(-1 0 0 1 40 0)\"><svg width=\"20\" height=\"10\">", html, StringComparison.Ordinal);
        Assert.InRange(Pixels.Differing(desktop, web, 300, 80), 0, 0.03);
    }

    [Fact]
    [Trait("AC", "MEDIA-36")]
    public async Task ABoundImageSourceKeepsThePlanAsync()
    {
        var converted = await fixture.PlansLikeAvaloniaAsync(
            """
            <StackPanel><StackPanel.Resources><m:AssetTextures x:Key="Texture" /></StackPanel.Resources>
              <Image Source="{Binding Texture, Converter={StaticResource Texture}}" HorizontalAlignment="Left" Stretch="None" />
            </StackPanel>
            """,
            new TextureModel(), new TextureModel { Texture = "dot" });
        var property = await fixture.PlansLikeAvaloniaAsync(
            """<Image Source="{Binding Picture}" HorizontalAlignment="Left" Stretch="None" />""",
            new AssetPicture(), new AssetPicture { Texture = "dot" });

        Assert.Contains($"<img src=\"{Halves}\" alt=\"\" width=\"40\" height=\"20\"", EngineFixture.Body(converted, new TextureModel()), StringComparison.Ordinal);
        Assert.Contains($"<img src=\"{Address("dot")}\" alt=\"\" width=\"2\" height=\"2\"", EngineFixture.Body(converted, new TextureModel { Texture = "dot" }), StringComparison.Ordinal);
        Assert.Contains($"<img src=\"{Address("dot")}\" alt=\"\" width=\"2\" height=\"2\"", EngineFixture.Body(property, new AssetPicture { Texture = "dot" }), StringComparison.Ordinal);
    }

    private static string Address(string name) =>
        $"/_aioros/images/{Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(global::Aioros.Avalonia.Hosting.AvaloniaResourceFiles.Read(typeof(ImageVariantTests).Assembly, $"Assets/{name}.png")!).AsSpan(0, 8))}/Aioros.Avalonia.Tests/Assets/{name}.png";
}
