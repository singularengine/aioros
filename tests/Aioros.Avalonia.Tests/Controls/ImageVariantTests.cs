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
    [Trait("AC", "MEDIA-38")]
    public async Task AnImageBrushStretchesAndAlignsItsBitmapInsideASmallerDestinationAsAvaloniaDoesAsync()
    {
        static string Box(string brush) => $"""<Border Width="60" Height="60"><Border.Background><ImageBrush Source="{Asset}" {brush} /></Border.Background></Border>""";
        var body = $"""
            <WrapPanel Width="290" Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top">
              <WrapPanel.Styles><Style Selector="Border"><Setter Property="Margin" Value="0,0,10,10" /></Style></WrapPanel.Styles>
              {Box("""DestinationRect="10,10,40,40" Stretch="None" AlignmentX="Right" AlignmentY="Bottom" """)}
              {Box("""DestinationRect="10,10,40,40" Stretch="Uniform" """)}
              {Box("""DestinationRect="10,10,40,40" Stretch="UniformToFill" AlignmentX="Left" AlignmentY="Top" """)}
              {Box("""DestinationRect="5,5,30,30" Stretch="Uniform" TileMode="Tile" """)}
              {Box("""DestinationRect="0,0,20,20" Stretch="UniformToFill" TileMode="FlipX" """)}
              {Box("""DestinationRect="0%,0%,50%,50%" Stretch="Uniform" TileMode="Tile" """)}
            </WrapPanel>
            """;
        var page = await fixture.CompileAsync(body);
        var web = await BrowserLayout.ServedScreenshotAsync(page, 310, 160);
        var desktop = await fixture.CaptureAsync(body, width: 310, height: 160);

        Assert.Contains($"background:url({Halves}?t=40x40&s=n&a=rb) 10px 10px/40px 40px no-repeat;", page.Css, StringComparison.Ordinal);
        Assert.Contains($"background:url({Halves}?t=40x40&s=u&a=cc) 10px 10px/40px 40px no-repeat;", page.Css, StringComparison.Ordinal);
        Assert.Contains($"background:url({Halves}?t=40x40&s=c&a=lt) 10px 10px/40px 40px no-repeat;", page.Css, StringComparison.Ordinal);
        Assert.Contains($"background:url({Halves}?t=30x30&s=u&a=cc) -5px -5px/30px 30px repeat;", page.Css, StringComparison.Ordinal);
        Assert.Contains($"background:url({Halves}?f=x&t=20x20&s=c&a=cc) 0px 0px/40px 20px repeat;", page.Css, StringComparison.Ordinal);
        Assert.Contains($"background:url({Halves}?t=30x30&s=u&a=cc) 0px 0px/30px 30px repeat;", page.Css, StringComparison.Ordinal);
        Assert.InRange(Pixels.Differing(desktop, web, 310, 160), 0, 0.03);
        var bound = await fixture.PlansLikeAvaloniaAsync(
            """<Border Width="60" Height="60"><Border.Resources><m:AssetTextures x:Key="Texture" /></Border.Resources><Border.Background><ImageBrush Source="{Binding Texture, Converter={StaticResource Texture}}" DestinationRect="10,10,40,40" Stretch="Uniform" /></Border.Background></Border>""",
            new TextureModel(),
            new TextureModel { Texture = "dot" });
        Assert.Contains($"background:url({Address("dot")}?t=40x40&amp;s=u&amp;a=cc) 10px 10px/40px 40px no-repeat", EngineFixture.Body(bound, new TextureModel { Texture = "dot" }), StringComparison.Ordinal);
        var tile = await ServedAsync("?t=40x40&s=u&a=cc");
        using var drawn = SkiaSharp.SKBitmap.Decode(tile!.Value.Bytes);
        Assert.Equal((40, 40, (byte)0, SkiaSharp.SKColors.Red, SkiaSharp.SKColors.Blue), (drawn.Width, drawn.Height, drawn.GetPixel(5, 5).Alpha, drawn.GetPixel(5, 20), drawn.GetPixel(35, 20)));
        foreach (var query in new[] { "?t=40x40", "?t=40x40&s=f&a=cc", "?t=0x40&s=u&a=cc", "?t=5000x40&s=u&a=cc", "?s=u&t=40x40&a=cc", "?t=40.0x40&s=u&a=cc", "?t=40x40&s=u&a=cc&f=x" })
        {
            Assert.Null(await ServedAsync(query));
        }
    }

    [Fact]
    [Trait("AC", "MEDIA-39")]
    public async Task AnImageBrushThatShowsAPartOfItsBitmapDrawsItAsAvaloniaDoesAsync()
    {
        static string Box(string brush) => $"""<Border Width="60" Height="60"><Border.Background><ImageBrush Source="{Asset}" {brush} /></Border.Background></Border>""";
        var body = $"""
            <WrapPanel Width="290" Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top">
              <WrapPanel.Styles><Style Selector="Border"><Setter Property="Margin" Value="0,0,10,10" /></Style></WrapPanel.Styles>
              {Box("""SourceRect="0,0,20,20" Stretch="Fill" """)}
              {Box("""SourceRect="10,0,20,20" Stretch="Uniform" """)}
              {Box("""SourceRect="50%,0%,50%,100%" Stretch="None" """)}
              {Box("""SourceRect="0,0,20,20" DestinationRect="10,10,40,40" Stretch="UniformToFill" """)}
              {Box("""SourceRect="10,0,20,20" DestinationRect="0,0,20,20" Stretch="Fill" TileMode="Tile" """)}
            </WrapPanel>
            """;
        var page = await fixture.CompileAsync(body);
        var web = await BrowserLayout.ServedScreenshotAsync(page, 310, 160);
        var desktop = await fixture.CaptureAsync(body, width: 310, height: 160);

        Assert.Contains($"background:url({Halves}?t=60x60&s=f&a=cc&r=a0,0,20,20) 0px 0px/60px 60px no-repeat;", page.Css, StringComparison.Ordinal);
        Assert.Contains($"background:url({Halves}?t=60x60&s=u&a=cc&r=a10,0,20,20) 0px 0px/60px 60px no-repeat;", page.Css, StringComparison.Ordinal);
        Assert.Contains($"background:url({Halves}?t=60x60&s=n&a=cc&r=r0.5,0,0.5,1) 0px 0px/60px 60px no-repeat;", page.Css, StringComparison.Ordinal);
        Assert.Contains($"background:url({Halves}?t=40x40&s=c&a=cc&r=a0,0,20,20) 10px 10px/40px 40px no-repeat;", page.Css, StringComparison.Ordinal);
        Assert.Contains($"background:url({Halves}?t=20x20&s=f&a=cc&r=a10,0,20,20) 0px 0px/20px 20px repeat;", page.Css, StringComparison.Ordinal);
        Assert.InRange(Pixels.Differing(desktop, web, 310, 160), 0, 0.03);
        var bound = await fixture.PlansLikeAvaloniaAsync(
            """<Border Width="60" Height="60"><Border.Resources><m:AssetTextures x:Key="Texture" /></Border.Resources><Border.Background><ImageBrush Source="{Binding Texture, Converter={StaticResource Texture}}" SourceRect="0%,0%,50%,100%" Stretch="Fill" /></Border.Background></Border>""",
            new TextureModel(),
            new TextureModel { Texture = "dot" });
        Assert.Contains($"background:url({Address("dot")}?t=60x60&amp;s=f&amp;a=cc&amp;r=r0,0,0.5,1) 0px 0px/60px 60px no-repeat", EngineFixture.Body(bound, new TextureModel { Texture = "dot" }), StringComparison.Ordinal);
        var tile = await ServedAsync("?t=40x40&s=f&a=cc&r=a0,0,20,20");
        using var drawn = SkiaSharp.SKBitmap.Decode(tile!.Value.Bytes);
        Assert.Equal((40, 40, SkiaSharp.SKColors.Red, SkiaSharp.SKColors.Red, SkiaSharp.SKColors.Red), (drawn.Width, drawn.Height, drawn.GetPixel(1, 1), drawn.GetPixel(20, 20), drawn.GetPixel(38, 38)));
        foreach (var query in new[] { "?t=40x40&s=u&a=cc&r=a0,0,0,20", "?t=40x40&s=u&a=cc&r=0,0,20,20", "?t=40x40&s=f&a=cc", "?t=40x40&s=u&a=cc&r=a0,0,20" })
        {
            Assert.Null(await ServedAsync(query));
        }
    }

    [Fact]
    [Trait("AC", "MEDIA-41")]
    public async Task AnImageBrushInABoxWithoutALengthIsDrawnAtTheSizeLayoutGivesAsync()
    {
        static string Cell(int column, int row, string brush) => $"""<Border Grid.Column="{column}" Grid.Row="{row}" Margin="5"><Border.Background><ImageBrush Source="{Asset}" {brush} /></Border.Background></Border>""";
        var body = $"""
            <Grid Width="300" Height="140" Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top" ColumnDefinitions="*,*,*,*" RowDefinitions="*,*">
              {Cell(0, 0, """SourceRect="0,0,20,20" Stretch="Fill" """)}
              {Cell(1, 0, """SourceRect="10,0,20,20" Stretch="Uniform" """)}
              {Cell(2, 0, """SourceRect="50%,0%,50%,100%" Stretch="None" """)}
              {Cell(3, 0, """DestinationRect="25%,25%,50%,50%" Stretch="Uniform" """)}
              {Cell(0, 1, """DestinationRect="0%,0%,50%,50%" Stretch="UniformToFill" TileMode="FlipX" """)}
              {Cell(1, 1, """SourceRect="10,0,20,20" DestinationRect="0%,0%,50%,50%" Stretch="Fill" TileMode="Tile" Opacity="0.5" """)}
            </Grid>
            """;
        var page = await fixture.CompileAsync(body);
        var web = await BrowserLayout.ServedScreenshotAsync(page, 320, 160, [Aioros.Targets.Ssr.Documents.TileScript.Bytes]);
        var desktop = await fixture.CaptureAsync(body, width: 320, height: 160);
        var bound = await fixture.PlansLikeAvaloniaAsync(
            """<Grid Width="80" Height="60"><Grid.Resources><m:AssetTextures x:Key="Texture" /></Grid.Resources><Border><Border.Background><ImageBrush Source="{Binding Texture, Converter={StaticResource Texture}}" SourceRect="0%,0%,50%,100%" Stretch="Uniform" /></Border.Background></Border></Grid>""",
            new TextureModel(),
            new TextureModel { Texture = "dot" });

        Assert.Contains("data-aioros-tile=\"r0,0,1,1 0 - s=f&amp;a=cc&amp;r=a0,0,20,20\"", EngineFixture.Body(page), StringComparison.Ordinal);
        Assert.Contains("data-aioros-tile=\"r0,0,0.5,0.5 1 o=0.5 s=f&amp;a=cc&amp;r=a10,0,20,20\"", EngineFixture.Body(page), StringComparison.Ordinal);
        Assert.Contains("data-aioros-tile=\"r0,0,1,1 0 - s=u&amp;a=cc&amp;r=r0,0,0.5,1\"", EngineFixture.Body(bound, new TextureModel { Texture = "dot" }), StringComparison.Ordinal);
        Assert.InRange(Pixels.Differing(desktop, web, 320, 160), 0, 0.03);
    }

    private static async Task<(byte[] Bytes, string ContentType)?> ServedAsync(string query) =>
        await global::Aioros.Avalonia.Hosting.AvaloniaResourceFiles.ReadImageAsync(Halves.Split('/')[3], "Aioros.Avalonia.Tests", "Assets/halves.png", query, TestContext.Current.CancellationToken);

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

    [Fact]
    [Trait("AC", "MEDIA-294")]
    public async Task ABoundImageSourceOrFrameKeepsOnePlanForEverySizeAsync()
    {
        var page = await fixture.PlansLikeAvaloniaAsync("""<Image Source="{Binding Picture}" Width="100" HorizontalAlignment="Left" />""", new AssetPicture(), new AssetPicture { Texture = "dot" });
        var halves = EngineFixture.Body(page, new AssetPicture());
        var dot = EngineFixture.Body(page, new AssetPicture { Texture = "dot" });
        var framed = await fixture.PlansLikeAvaloniaAsync("""<StackPanel Orientation="Horizontal"><Border Width="{Binding Side}" Height="{Binding Side}"><Image Source="avares://Aioros.Avalonia.Tests/Assets/halves.png" Stretch="UniformToFill" /></Border></StackPanel>""", new AssetPicture(), new AssetPicture { Side = 120 });
        var covering = await fixture.CompileAsync("""<Image Source="{Binding Picture}" Stretch="UniformToFill" StretchDirection="DownOnly" Width="100" Height="50" />""", new AssetPicture());

        Assert.Contains("--iw:40;--ih:20", halves, StringComparison.Ordinal);
        Assert.Contains("--iw:2;--ih:2", dot, StringComparison.Ordinal);
        Assert.Equal(Classes(halves), Classes(dot));
        Assert.Equal(Classes(EngineFixture.Body(framed, new AssetPicture())), Classes(EngineFixture.Body(framed, new AssetPicture { Side = 120 })));
        Assert.False(covering.Reusable);
        Assert.Contains("an Image that covers its box only while it shrinks (Stretch UniformToFill, StretchDirection DownOnly) is bound to a bitmap, whose size decides how it fills its box", covering.Failure, StringComparison.Ordinal);
        Assert.Contains("@container (width > 40px) or (height > 20px)", covering.Css, StringComparison.Ordinal);
    }

    private static string Classes(string body) => string.Join(' ', System.Text.RegularExpressions.Regex.Matches(body, "class=\"([^\"]*)\"").Select(static match => match.Groups[1].Value));

    private static string Address(string name) =>
        $"/_aioros/images/{Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(global::Aioros.Avalonia.Hosting.AvaloniaResourceFiles.Read(typeof(ImageVariantTests).Assembly, $"Assets/{name}.png")!).AsSpan(0, 8))}/Aioros.Avalonia.Tests/Assets/{name}.png";
}
