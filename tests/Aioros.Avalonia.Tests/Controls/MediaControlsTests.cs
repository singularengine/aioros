using System.Buffers.Binary;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Markup;
using Avalonia.Controls;
using Avalonia.Styling;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class MediaControlsTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "MEDIA-01")]
    public async Task CanvasesAreSvgAsync()
    {
        var page = await fixture.CompileAsync("""
            <Canvas Width="100" Height="50">
              <Polyline Points="2,2 50,25 98,2" Stroke="Red" StrokeThickness="2" />
              <Rectangle Canvas.Left="10" Canvas.Top="5" Width="20" Height="10" Fill="#00ff00" />
              <Ellipse Canvas.Left="60" Canvas.Top="10" Width="20" Height="20" Fill="Blue" IsVisible="False" />
            </Canvas>
            """);
        var html = EngineFixture.Body(page);
        var box = Regex.Match(html, "<div class=\"(k[0-9a-f]+)\"><svg width=\"100\" height=\"50\" class=\"eb (k[0-9a-f]+)\"><polyline points=\"2,2 50,25 98,2\" fill=\"none\" stroke=\"#ff0000\" stroke-width=\"2\" stroke-miterlimit=\"10\"/>");
        var empty = await fixture.CompileAsync("<Canvas Width=\"100\" Height=\"50\" />");

        Assert.True(box.Success, html);
        Assert.Matches($$"""\.{{box.Groups[1].Value}}\{[^}]*width:100px;height:50px;[^}]*display:flow-root;contain:size;""", page.Css);
        Assert.Matches($$"""\.{{box.Groups[2].Value}}\{display:block;overflow:visible;\}""", page.Css);
        Assert.Contains("""<rect transform="translate(10 5)" width="20" height="10" fill="#00ff00"/></svg></div>""", html, StringComparison.Ordinal);
        Assert.DoesNotContain("viewBox", html, StringComparison.Ordinal);
        Assert.Contains("pointer-events:none", empty.Css, StringComparison.Ordinal);
        Assert.DoesNotContain("<svg", EngineFixture.Body(empty), StringComparison.Ordinal);
        Assert.DoesNotContain("pointer-events:none", (await fixture.CompileAsync("<Canvas Width=\"100\" Height=\"50\" Background=\"White\" />")).Css, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-02")]
    public async Task PathsAreSvgPathsAsync()
    {
        var html = await fixture.HtmlAsync("""
            <StackPanel>
              <Path Data="M0,0 L20,0 L20,10 Z" Fill="Red" Stroke="Blue" StrokeThickness="2" StrokeDashArray="2,1" StrokeLineCap="Round" StrokeJoin="Bevel" HorizontalAlignment="Left" />
              <Path Data="M0,0 L20,0 L20,10 Z" Fill="Red" Stretch="Uniform" Width="40" Height="40" />
            </StackPanel>
            """);

        Assert.Matches("<svg width=\"20\" height=\"10\" viewBox=\"0 0 20 10\" overflow=\"visible\" class=\"eb k[0-9a-f]+\"><path d=\"M0 0L20 0L20 10L0 0Z\" fill=\"#ff0000\" stroke=\"#0000ff\" stroke-width=\"2\" stroke-dasharray=\"4 2\" stroke-linecap=\"round\" stroke-linejoin=\"bevel\" fill-rule=\"evenodd\"/></svg>", html);
        Assert.Matches("<svg width=\"40\" height=\"40\" viewBox=\"0 0 20 10\" preserveAspectRatio=\"xMinYMin meet\" overflow=\"visible\" class=\"eb k[0-9a-f]+\"><path d=\"M0 0L20 0L20 10L0 0Z\" fill=\"#ff0000\" fill-rule=\"evenodd\"/></svg>", html);
    }

    [Fact]
    [Trait("AC", "MEDIA-03")]
    public async Task PathIconsAreInlineSvgAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <PathIcon Data="M0,0 L10,0 L10,10 Z" />
              <PathIcon Data="M0,0 L10,0 L10,5 Z" Foreground="Red" />
            </StackPanel>
            """);
        var html = EngineFixture.Body(page, [null]);

        Assert.Matches("<svg width=\"20\" height=\"20\" viewBox=\"0 0 10 10\" fill=\"currentColor\" class=\"k[0-9a-f]+\"><path d=\"M0 0L10 0L10 10L0 0Z\" fill-rule=\"evenodd\"/></svg>", html);
        var colored = Assert.Single(Regex.Matches(html, "<svg width=\"20\" height=\"20\" viewBox=\"0 0 10 5\" fill=\"currentColor\" class=\"(k[0-9a-f]+)\">"));
        Assert.Contains($".{colored.Groups[1].Value}{{overflow:clip;align-self:center;flex-shrink:0;color:#ff0000;}}", page.Css, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-04")]
    public async Task RectanglesAndEllipsesAreBoxesAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <Rectangle Width="40" Height="20" Fill="Red" Stroke="Blue" StrokeThickness="2" RadiusX="4" RadiusY="4" HorizontalAlignment="Left" />
              <Ellipse Width="30" Height="30" Fill="Green" HorizontalAlignment="Left" />
            </StackPanel>
            """);
        var html = EngineFixture.Body(page, [null]);

        Assert.Matches("^<div class=\"c ks eb k[0-9a-f]+\"><div class=\"k[0-9a-f]+\"></div><div class=\"k[0-9a-f]+\"></div></div>$", html);
        Assert.Contains("width:40px;height:20px;align-self:flex-start;flex-shrink:0;background:#ff0000;border:2px solid #0000ff;border-radius:5px;", page.Css, StringComparison.Ordinal);
        Assert.Contains("width:30px;height:30px;align-self:flex-start;flex-shrink:0;background:#008000;border-radius:50%;", page.Css, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-05")]
    public async Task ShapesOutsideCanvasesAreSvgAsync()
    {
        var html = await fixture.HtmlAsync("""
            <StackPanel>
              <Line StartPoint="0,0" EndPoint="30,10" Stroke="Red" StrokeThickness="2" />
              <Polyline Points="0,0 10,5 20,0" Stroke="Green" StrokeThickness="1" />
              <Polygon Points="0,0 10,0 5,8" Fill="Blue" />
              <Sector Width="30" Height="30" StartAngle="0" SweepAngle="90" Fill="Orange" />
              <Arc Width="20" Height="20" StartAngle="0" SweepAngle="90" Stroke="Red" StrokeThickness="2" />
            </StackPanel>
            """);

        Assert.Matches("<svg width=\"30\" height=\"10\" viewBox=\"0 0 30 10\" overflow=\"visible\" class=\"eb k[0-9a-f]+\"><path d=\"M0 0L30 10\" fill=\"none\" stroke=\"#ff0000\" stroke-width=\"2\" stroke-miterlimit=\"10\"/></svg>", html);
        Assert.Matches("<svg width=\"20\" height=\"5\" viewBox=\"0 0 20 5\" overflow=\"visible\" class=\"eb k[0-9a-f]+\"><path d=\"M0 0L10 5L20 0\" fill=\"none\" stroke=\"#008000\" stroke-width=\"1\" stroke-miterlimit=\"10\"/></svg>", html);
        Assert.Matches("<svg width=\"30\" height=\"30\" viewBox=\"0 0 30 30\" overflow=\"visible\" class=\"eb k[0-9a-f]+\"><path d=\"M[^\"]+Z\" fill=\"#ffa500\"", html);
        Assert.Matches("<svg width=\"10\" height=\"8\" viewBox=\"0 0 10 8\" overflow=\"visible\" class=\"eb k[0-9a-f]+\"><path d=\"M0 0L10 0L5 8L0 0Z\" fill=\"#0000ff\"", html);
        Assert.Matches("<svg width=\"20\" height=\"20\" viewBox=\"0 0 20 20\" overflow=\"visible\" class=\"eb k[0-9a-f]+\"><path d=\"M[^\"]+\" fill=\"none\" stroke=\"#ff0000\" stroke-width=\"2\" stroke-miterlimit=\"10\"/></svg>", html);
    }

    [Fact]
    [Trait("AC", "MEDIA-06")]
    public async Task ImagesOfAssetsAreShownFromTheirAddressAsync()
    {
        var page = await fixture.CompileAsync("""
            <Image Source="avares://Aioros.Avalonia.Tests/Assets/dot.png" Width="40" Stretch="UniformToFill" AutomationProperties.Name="A red dot" HorizontalAlignment="Left" />
            """);
        var html = EngineFixture.Body(page, [null]);

        var image = Assert.Single(Regex.Matches(html, "^<span class=\"(k[0-9a-f]+)\" style=\"--iw:2;--ih:2\"><img src=\"/_aioros/images/([0-9a-f]{16})/Aioros.Avalonia.Tests/Assets/dot.png\" alt=\"A red dot\" width=\"2\" height=\"2\" class=\"(k[0-9a-f]+)\"></span>$"));
        Assert.Equal(Fingerprint("Assets/dot.png"), image.Groups[2].Value);
        Assert.Matches($"\\.{image.Groups[1].Value}\\{{[^}}]*width:40px;[^}}]*container-type:size;", page.Css);
        Assert.Matches($"\\.{image.Groups[3].Value}\\{{[^}}]*width:100cqw;height:100cqh;[^}}]*object-fit:cover;", page.Css);
        Assert.DoesNotContain("data:", html, StringComparison.Ordinal);
        foreach (var format in new[] { "jpg", "gif", "webp", "bmp" })
        {
            var other = await fixture.HtmlAsync($"""<Image Source="avares://Aioros.Avalonia.Tests/Assets/halves.{format}" Width="40" HorizontalAlignment="Left" />""");
            Assert.Contains($"<img src=\"/_aioros/images/{Fingerprint($"Assets/halves.{format}")}/Aioros.Avalonia.Tests/Assets/halves.{format}\" alt=\"\" width=\"40\" height=\"20\"", other, StringComparison.Ordinal);
        }
    }

    private static string Fingerprint(string path) =>
        Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(global::Aioros.Avalonia.Hosting.AvaloniaResourceFiles.Read(typeof(MediaControlsTests).Assembly, path)!).AsSpan(0, 8));

    private static string Halves => $"/_aioros/images/{Fingerprint("Assets/halves.png")}/Aioros.Avalonia.Tests/Assets/halves.png";

    [Fact]
    [Trait("AC", "MEDIA-30")]
    public async Task ABitmapThatNoAssetDecodesToIsADataUriImageAsync()
    {
        var html = await fixture.HtmlAsync("""
            <StackPanel>
              <Image Source="{Binding Drawn}" Width="3" HorizontalAlignment="Left" />
              <Image Source="{Binding Scaled}" Width="20" HorizontalAlignment="Left" />
            </StackPanel>
            """, new DrawnPictures());

        Assert.Equal(2, Regex.Count(html, "<img src=\"data:image/png;base64,[A-Za-z0-9+/=]+\""));
        Assert.DoesNotContain("/_aioros/images/", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-31")]
    public async Task ImageBrushesFillBoxesAsAvaloniaStretchesAndAlignsThemAsync()
    {
        const string Brush = "<ImageBrush Source=\"avares://Aioros.Avalonia.Tests/Assets/halves.png\"";
        var body = $"""
            <StackPanel Orientation="Horizontal" Spacing="10" Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Rectangle Width="60" Height="60"><Rectangle.Fill>{Brush} Stretch="Fill" /></Rectangle.Fill></Rectangle>
              <Rectangle Width="60" Height="60"><Rectangle.Fill>{Brush} Stretch="Uniform" /></Rectangle.Fill></Rectangle>
              <Rectangle Width="60" Height="60"><Rectangle.Fill>{Brush} Stretch="UniformToFill" /></Rectangle.Fill></Rectangle>
              <Rectangle Width="60" Height="60"><Rectangle.Fill>{Brush} Stretch="None" AlignmentX="Left" AlignmentY="Bottom" /></Rectangle.Fill></Rectangle>
              <Rectangle Width="60" Height="60"><Rectangle.Fill>{Brush} Stretch="Fill" TileMode="Tile" DestinationRect="0,0,20,10" /></Rectangle.Fill></Rectangle>
              <Ellipse Width="60" Height="60"><Ellipse.Fill>{Brush} Stretch="UniformToFill" /></Ellipse.Fill></Ellipse>
              <Border Width="60" Height="60"><Border.Background>{Brush} Stretch="Uniform" AlignmentY="Top" /></Border.Background></Border>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(body);
        var web = await BrowserLayout.ServedScreenshotAsync(page, 520, 80);
        var desktop = await fixture.CaptureAsync(body, width: 520, height: 80);

        foreach (var placement in new[] { "50% 50%/100% 100% no-repeat", "50% 50%/contain no-repeat", "50% 50%/cover no-repeat", "0% 100%/40px 20px no-repeat", "0px 0px/20px 10px repeat", "50% 0%/contain no-repeat" })
        {
            Assert.Contains($"background:url({Halves}) {placement};", page.Css, StringComparison.Ordinal);
        }

        Assert.InRange(Pixels.Differing(desktop, web, 520, 80), 0, 0.03);
    }

    [Fact]
    [Trait("AC", "MEDIA-32")]
    public async Task ImageBrushesOnDrawnShapesArePatternsAsync()
    {
        const string Body = """
            <StackPanel Orientation="Horizontal" Spacing="10" Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Path Data="M0,0 L60,0 L60,60 L0,60 Z"><Path.Fill><ImageBrush Source="avares://Aioros.Avalonia.Tests/Assets/halves.png" Stretch="UniformToFill" /></Path.Fill></Path>
              <Rectangle Width="60" Height="60"><Rectangle.Fill><ImageBrush Source="avares://Aioros.Avalonia.Tests/Assets/halves.png" Stretch="Fill" Opacity="0.5" /></Rectangle.Fill></Rectangle>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var html = EngineFixture.Body(page);
        var web = await BrowserLayout.ServedScreenshotAsync(page, 160, 80);
        var desktop = await fixture.CaptureAsync(Body, width: 160, height: 80);

        Assert.Contains($"<pattern id=\"vp", html, StringComparison.Ordinal);
        Assert.Contains($"patternUnits=\"userSpaceOnUse\" x=\"0\" y=\"0\" width=\"60\" height=\"60\"><image href=\"{Halves}\" x=\"-30\" y=\"0\" width=\"120\" height=\"60\" preserveAspectRatio=\"none\"/></pattern>", html, StringComparison.Ordinal);
        Assert.Contains($"<image href=\"{Halves}\" x=\"0\" y=\"0\" width=\"60\" height=\"60\" preserveAspectRatio=\"none\" opacity=\"0.5\"/>", html, StringComparison.Ordinal);
        Assert.InRange(Pixels.Differing(desktop, web, 160, 80), 0, 0.03);
    }

    [Fact]
    [Trait("AC", "MEDIA-33")]
    public async Task ABoundImageBrushSourceKeepsThePlanAsync()
    {
        const string Resources = "<StackPanel.Resources><m:AssetTextures x:Key=\"Texture\" /></StackPanel.Resources>";
        var planned = await fixture.PlansLikeAvaloniaAsync($$$"""
            <StackPanel>{{{Resources}}}
              <Ellipse Width="40" Height="40" HorizontalAlignment="Left"><Ellipse.Fill><ImageBrush Source="{Binding Texture, Converter={StaticResource Texture}}" Stretch="UniformToFill" /></Ellipse.Fill></Ellipse>
              <Border Width="40" Height="40" HorizontalAlignment="Left"><Border.Background><ImageBrush Source="{Binding Texture, Converter={StaticResource Texture}}" Stretch="Uniform" /></Border.Background></Border>
            </StackPanel>
            """, new TextureModel(), new TextureModel { Texture = "dot" });
        var drawn = await fixture.CompileAsync($$$"""
            <StackPanel>{{{Resources}}}
              <Path Data="M0,0 L40,0 L40,40 Z"><Path.Fill><ImageBrush Source="{Binding Texture, Converter={StaticResource Texture}}" /></Path.Fill></Path>
            </StackPanel>
            """, new TextureModel());

        Assert.Contains($"style=\"background:url({Halves}) 50% 50%/cover no-repeat\"", EngineFixture.Body(planned, new TextureModel()), StringComparison.Ordinal);
        Assert.Contains($"style=\"background:url(/_aioros/images/{Fingerprint("Assets/dot.png")}/Aioros.Avalonia.Tests/Assets/dot.png) 50% 50%/cover no-repeat\"", EngineFixture.Body(planned, new TextureModel { Texture = "dot" }), StringComparison.Ordinal);
        Assert.Contains($"style=\"background:url(/_aioros/images/{Fingerprint("Assets/dot.png")}/Aioros.Avalonia.Tests/Assets/dot.png) 50% 50%/contain no-repeat\"", EngineFixture.Body(planned, new TextureModel { Texture = "dot" }), StringComparison.Ordinal);
        Assert.False(drawn.Reusable);
        Assert.Contains("ImageBrush.Source", drawn.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-46")]
    public async Task StretchedShapesAsWideAsTheirSlotKeepTheirHeightAsync()
    {
        const string Body = """
            <StackPanel Width="223" Margin="10" HorizontalAlignment="Left" Spacing="6">
              <TextBlock Text="Altitude" />
              <Polyline Points="0,10 10,4 20,8 30,0 39,6" Stroke="Blue" StrokeThickness="2" Height="34" Stretch="Fill" />
              <Polyline Points="0,0 10,0 20,0" Stroke="Red" StrokeThickness="2" Height="34" Stretch="Fill" />
              <Path Data="M0,0 L40,20 L80,0" Stroke="Green" StrokeThickness="2" Height="30" Stretch="Fill" />
              <Path Data="M0,0 L40,20 L80,0" Stroke="Green" StrokeThickness="2" Height="30" Stretch="Uniform" />
              <Line StartPoint="0,0" EndPoint="40,10" Stroke="Black" StrokeThickness="2" Height="20" Stretch="Fill" />
              <TextBlock Text="After" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var html = EngineFixture.Body(page);
        var web = await BrowserLayout.ScreenshotAsync(page, 260, 300);
        var desktop = await fixture.CaptureInAsync(Body, new Aioros.Runtime.Rendering.CaptureOptions("light", 260, 300));
        var after = (await BrowserLayout.TextsAsync(page, 260, 300)).Single(text => text.Text == "After");

        Assert.DoesNotContain("height:auto", page.Css, StringComparison.Ordinal);
        Assert.Contains("<svg width=\"20\" height=\"34\" viewBox=\"0 0 20 1\" preserveAspectRatio=\"none\"", html, StringComparison.Ordinal);
        Assert.InRange(after.Y - desktop.Texts.Single(text => text.Text == "After").Y, -1, 1);
        Assert.InRange(Pixels.Differing(desktop.Png, web, 260, 300), 0, 0.03);
    }

    [Fact]
    [Trait("AC", "MEDIA-47")]
    public async Task ImagesWithAHeightThatFillOrCoverSpanTheirSlotAsync()
    {
        const string Asset = "avares://Aioros.Avalonia.Tests/Assets/halves.png";
        const string Body = $"""
            <StackPanel HorizontalAlignment="Left" Width="300">
              <Panel Height="200">
                <Image Source="{Asset}" Stretch="Fill" Height="80" VerticalAlignment="Bottom" />
                <Image Source="{Asset}" Stretch="UniformToFill" Height="60" VerticalAlignment="Top" />
              </Panel>
              <Image Source="{Asset}" Stretch="Fill" Height="30" Margin="10,0" />
              <StackPanel Orientation="Horizontal"><Image Source="{Asset}" Stretch="Fill" Height="30" /></StackPanel>
              <Image Source="{Asset}" Stretch="Uniform" Height="30" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var web = await BrowserLayout.ServedScreenshotAsync(page, 320, 320);
        var desktop = await fixture.CaptureAsync(Body, width: 320, height: 320);

        Assert.Equal(1, page.Css.Split("aspect-ratio:var(--iw)/var(--ih);").Length - 1);
        Assert.InRange(Pixels.Differing(desktop, web, 320, 320), 0, 0.03);
    }

    [Fact]
    [Trait("AC", "MEDIA-07")]
    public async Task ViewboxesScaleTheirChildAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <Viewbox Width="100" Height="50"><Border Width="20" Height="20" Background="Red" /></Viewbox>
              <Viewbox Width="100" Height="50" Stretch="Fill"><Border Width="20" Height="10" Background="Blue" /></Viewbox>
            </StackPanel>
            """);
        var html = EngineFixture.Body(page, [null]);

        Assert.Matches("<svg viewBox=\"0 0 20 20\" preserveAspectRatio=\"xMidYMid meet\" class=\"k[0-9a-f]+\"><foreignObject class=\"c\" width=\"20\" height=\"20\"><div class=\"c k[0-9a-f]+\"></div></foreignObject></svg>", html);
        Assert.Matches("<svg viewBox=\"0 0 20 10\" preserveAspectRatio=\"none\" class=\"k[0-9a-f]+\"><foreignObject class=\"c\" width=\"20\" height=\"10\">", html);
        Assert.Contains("width:100px;height:50px;", page.Css, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-08")]
    public async Task IconsDrawNativelyAsync()
    {
        var drawn = await fixture.CaptureAsync("""<a:Icon Kind="check" Size="48" StrokeWidth="3" Foreground="#ff0000" HorizontalAlignment="Left" VerticalAlignment="Top" />""", width: 64, height: 64);
        var empty = await fixture.CaptureAsync("""<a:Icon Kind="no-such-icon" Size="48" Foreground="#ff0000" HorizontalAlignment="Left" VerticalAlignment="Top" />""", width: 64, height: 64);

        Assert.True(Pixels.Red(drawn) > 40);
        Assert.Equal(0, Pixels.Red(empty));
    }

    [Fact]
    [Trait("AC", "MEDIA-24")]
    public async Task AnIconTakesTheSizeItsParentGivesIconsAsync()
    {
        const string Body = """
            <StackPanel HorizontalAlignment="Left">
              <StackPanel.Styles>
                <Style Selector="Button.xs"><Setter Property="a:IconStyle.Size" Value="12" /></Style>
              </StackPanel.Styles>
              <Button Classes="xs"><StackPanel Orientation="Horizontal"><a:Icon Kind="check" /><a:Icon Kind="check" Size="20" /></StackPanel></Button>
              <a:Icon Kind="check" HorizontalAlignment="Left" />
            </StackPanel>
            """;
        var html = await fixture.HtmlAsync(Body);
        var widths = Regex.Matches(html, "<svg viewBox=\"0 0 24 24\" aria-hidden=\"true\" width=\"([0-9]+)\"").Select(static match => match.Groups[1].Value).ToList();
        var desktop = await fixture.Host.InvokeAsync(() =>
        {
            var inner = new Aioros.Avalonia.Controls.Icon { Kind = "check" };
            var sized = new Aioros.Avalonia.Controls.Icon { Kind = "check", Size = 20 };
            var outside = new Aioros.Avalonia.Controls.Icon { Kind = "check", HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Left };
            var button = new Button { Classes = { "xs" }, Content = new StackPanel { Orientation = global::Avalonia.Layout.Orientation.Horizontal, Children = { inner, sized } } };
            var root = new StackPanel { HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Left, Children = { button, outside } };
            root.Styles.Add(new global::Avalonia.Styling.Style(selector => selector.OfType<Button>().Class("xs")) { Setters = { new global::Avalonia.Styling.Setter(IconStyle.SizeProperty, 12.0) } });
            var window = new Window { Width = 200, Height = 120, Content = root };
            window.Show();
            window.UpdateLayout();
            var bounds = new[] { inner.Bounds.Width, sized.Bounds.Width, outside.Bounds.Width };
            window.Close();
            return bounds;
        }, TestContext.Current.CancellationToken);

        Assert.Equal(["12", "20", "16"], widths);
        Assert.Equal([12.0, 20.0, 16.0], desktop);
    }

    [Fact]
    [Trait("AC", "MEDIA-10")]
    public async Task IconsTakeTheirStrokeLookFromTheirClassAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <a:Icon Kind="check" Size="20" StrokeWidth="3" Foreground="#ff0000" />
              <a:Icon Kind="check" Size="20" StrokeWidth="3" Foreground="#ff0000" />
            </StackPanel>
            """);
        var html = EngineFixture.Body(page, [null]);

        var icon = Regex.Match(html, "<svg viewBox=\"0 0 24 24\" aria-hidden=\"true\" width=\"20\" height=\"20\" class=\"(k[0-9a-f]+)\"><path d=\"M20 6 9 17l-5-5\"/></svg>");
        Assert.True(icon.Success, html);
        Assert.Equal(2, Regex.Count(html, Regex.Escape(icon.Value)));
        Assert.DoesNotContain("stroke=", html, StringComparison.Ordinal);
        Assert.Contains($".{icon.Groups[1].Value}{{flex-shrink:0;fill:none;stroke:currentColor;stroke-width:3;stroke-linecap:round;stroke-linejoin:round;color:#ff0000;", page.Css, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-09")]
    public async Task ImagesFromUrlsAreLazyImgsAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <ItemsControl ItemsSource="{Binding Items}">
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="m:Poster">
                    <Image loader:ImageLoader.Source="{Binding Url}" AutomationProperties.Name="{Binding Title}" Height="100" Stretch="UniformToFill" />
                  </DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
              <Image loader:ImageLoader.Source="/art/fixed.png" Width="40" Height="40" />
              <Image loader:ImageLoader.Source="/art/fill.png" Width="40" Height="40" Stretch="Fill" />
            </StackPanel>
            """, new Posters(new Poster("/art/1.png", "One")));
        var html = EngineFixture.Body(page, [new Posters(new Poster("/art/2.png", "Two & three"), new Poster("/art/3.png", "Four"))]);

        Assert.True(page.Reusable, page.Failure);
        var bound = Regex.Match(html, "<img src=\"/art/2.png\" alt=\"Two &amp; three\" loading=\"lazy\" decoding=\"async\" class=\"(k[0-9a-f]+)\">");
        Assert.True(bound.Success, html);
        Assert.Contains("<img src=\"/art/3.png\" alt=\"Four\" loading=\"lazy\" decoding=\"async\"", html, StringComparison.Ordinal);
        Assert.Matches($"\\.{bound.Groups[1].Value}\\{{[^}}]*width:100%;[^}}]*object-fit:cover;", page.Css);
        var contain = Regex.Match(html, "<img src=\"/art/fixed.png\" alt=\"\" loading=\"lazy\" decoding=\"async\" class=\"(k[0-9a-f]+)\">");
        var fill = Regex.Match(html, "<img src=\"/art/fill.png\"[^>]* class=\"(k[0-9a-f]+)\">");
        Assert.Matches($"\\.{contain.Groups[1].Value}\\{{[^}}]*object-fit:contain;", page.Css);
        Assert.Matches($"\\.{fill.Groups[1].Value}\\{{[^}}]*object-fit:fill;", page.Css);
    }

    [Fact]
    [Trait("AC", "MEDIA-11")]
    public async Task CanvasChildrenArePlacedAsTheCanvasArrangesThemAsync()
    {
        var html = await fixture.HtmlAsync("""
            <Canvas Width="100" Height="50" HorizontalAlignment="Left">
              <Rectangle Width="20" Height="10" Fill="Red" />
              <Rectangle Canvas.Left="30" Canvas.Top="5" Width="20" Height="10" Fill="Lime" />
              <Rectangle Canvas.Right="10" Canvas.Bottom="5" Width="20" Height="10" Fill="Blue" />
              <Rectangle Canvas.Left="4" Canvas.Bottom="2" Width="6" Height="6" Fill="Black" />
            </Canvas>
            """);

        Assert.DoesNotContain("NaN", html, StringComparison.Ordinal);
        Assert.Contains("""<rect width="20" height="10" fill="#ff0000"/>""", html, StringComparison.Ordinal);
        Assert.Contains("""<rect transform="translate(30 5)" width="20" height="10" fill="#00ff00"/>""", html, StringComparison.Ordinal);
        Assert.Contains("""<rect transform="translate(70 35)" width="20" height="10" fill="#0000ff"/>""", html, StringComparison.Ordinal);
        Assert.Contains("""<rect transform="translate(4 42)" width="6" height="6" fill="#000000"/>""", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-12")]
    public async Task CanvasShapesAreTheirRenderedGeometryAsync()
    {
        var html = await fixture.HtmlAsync("""
            <Canvas Width="100" Height="100" HorizontalAlignment="Left">
              <Path Data="M10,10 L40,10 L40,30" Stroke="Red" StrokeThickness="2" />
              <Path Canvas.Left="60" Canvas.Top="60" Data="M0,0 L10,0 L10,5 Z" Width="40" Height="40" Stretch="Uniform" Fill="Lime" />
              <Path Fill="Blue">
                <Path.Data>
                  <GeometryGroup FillRule="NonZero">
                    <RectangleGeometry Rect="0,40,10,10" />
                    <EllipseGeometry Center="30,45" RadiusX="5" RadiusY="5" />
                  </GeometryGroup>
                </Path.Data>
              </Path>
              <Rectangle Canvas.Left="0" Canvas.Top="60" Width="20" Height="10" Stroke="Red" StrokeThickness="2" />
              <Ellipse Canvas.Left="30" Canvas.Top="60" Width="20" Height="10" Fill="Red" />
              <Line StartPoint="0,90" EndPoint="50,90" Stroke="Red" StrokeThickness="1" />
              <Polygon Points="70,0 90,0 80,20" Fill="Blue" />
            </Canvas>
            """);

        Assert.Contains("""<path d="M10 10L40 10L40 30" fill="none" stroke="#ff0000" stroke-width="2" stroke-miterlimit="10"/>""", html, StringComparison.Ordinal);
        Assert.Contains("""<path transform="translate(60 60)" d="M0 0L40 0L40 20L0 0Z" fill="#00ff00" fill-rule="evenodd"/>""", html, StringComparison.Ordinal);
        Assert.Matches("""<path d="M0 40L10 40L10 50L0 50[^"]*M35 45[^"]*" fill="#0000ff"/>""", html);
        Assert.Contains("""<rect transform="translate(0 60)" x="1" y="1" width="18" height="8" fill="none" stroke="#ff0000" stroke-width="2" stroke-miterlimit="10"/>""", html, StringComparison.Ordinal);
        Assert.Contains("""<ellipse transform="translate(30 60)" cx="10" cy="5" rx="10" ry="5" fill="#ff0000"/>""", html, StringComparison.Ordinal);
        Assert.Contains("""<path d="M0 90L50 90" fill="none" stroke="#ff0000" stroke-width="1" stroke-miterlimit="10"/>""", html, StringComparison.Ordinal);
        Assert.Contains("""<polygon points="70,0 90,0 80,20" fill="#0000ff" fill-rule="evenodd"/>""", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-13")]
    public async Task StrokesKeepAvaloniasPenAsync()
    {
        var html = await fixture.HtmlAsync("""
            <StackPanel>
              <Canvas Width="100" Height="40" HorizontalAlignment="Left">
                <Polyline Points="0,0 10,10 20,0" Stroke="Red" StrokeThickness="2" />
                <Line StartPoint="0,30" EndPoint="60,30" Stroke="Blue" StrokeThickness="2" StrokeLineCap="Square" StrokeDashArray="2,1" StrokeDashOffset="1" />
                <Polyline Points="30,0 40,10 50,0" Stroke="Green" StrokeThickness="2" StrokeJoin="Round" StrokeLineCap="Round" />
              </Canvas>
              <Polyline Points="0,0 10,10 20,0" Stroke="Red" StrokeThickness="2" StrokeMiterLimit="4" HorizontalAlignment="Left" />
              <Polyline Points="0,0 10,10 20,0" Stroke="Red" StrokeThickness="2" StrokeJoin="Bevel" HorizontalAlignment="Left" />
              <Polyline Points="0,0 10,10 20,0" Stroke="Red" StrokeThickness="2" HorizontalAlignment="Left" />
            </StackPanel>
            """);

        Assert.Contains("""<polyline points="0,0 10,10 20,0" fill="none" stroke="#ff0000" stroke-width="2" stroke-miterlimit="10"/>""", html, StringComparison.Ordinal);
        Assert.Contains("""<path d="M0 30L60 30" fill="none" stroke="#0000ff" stroke-width="2" stroke-dasharray="4 2" stroke-dashoffset="2" stroke-linecap="square" stroke-miterlimit="10"/>""", html, StringComparison.Ordinal);
        Assert.Contains("""<polyline points="30,0 40,10 50,0" fill="none" stroke="#008000" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"/>""", html, StringComparison.Ordinal);
        Assert.DoesNotContain("vector-effect", html, StringComparison.Ordinal);
        Assert.Contains("""<path d="M0 0L10 10L20 0" fill="none" stroke="#ff0000" stroke-width="2"/></svg>""", html, StringComparison.Ordinal);
        Assert.Contains("""<path d="M0 0L10 10L20 0" fill="none" stroke="#ff0000" stroke-width="2" stroke-linejoin="bevel"/></svg>""", html, StringComparison.Ordinal);
        Assert.Contains("""<path d="M0 0L10 10L20 0" fill="none" stroke="#ff0000" stroke-width="2" stroke-miterlimit="10"/></svg>""", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-14")]
    public async Task LinearGradientBrushesOnShapesAreSvgGradientsAsync()
    {
        var html = await fixture.HtmlAsync("""
            <StackPanel>
              <Canvas Width="100" Height="50" HorizontalAlignment="Left">
                <Rectangle Width="100" Height="50" RadiusX="10" RadiusY="10">
                  <Rectangle.Fill>
                    <LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,100%" Opacity="0.5"><GradientStop Offset="0" Color="Red" /><GradientStop Offset="1" Color="#800000FF" /></LinearGradientBrush>
                  </Rectangle.Fill>
                </Rectangle>
                <Path Canvas.Top="20" Data="M0,0 L40,0" StrokeThickness="4">
                  <Path.Stroke>
                    <LinearGradientBrush StartPoint="0,0" EndPoint="20,0" SpreadMethod="Reflect"><GradientStop Offset="0" Color="Red" /><GradientStop Offset="1" Color="Blue" /></LinearGradientBrush>
                  </Path.Stroke>
                </Path>
                <Path Canvas.Top="30" Data="M0,0 L40,0" StrokeThickness="4">
                  <Path.Stroke>
                    <LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,0%" SpreadMethod="Repeat"><GradientStop Offset="0" Color="Red" /><GradientStop Offset="1" Color="Blue" /></LinearGradientBrush>
                  </Path.Stroke>
                </Path>
              </Canvas>
              <Path Data="M0,0 L20,0 L20,10 Z" Width="40" Height="40" Stretch="Fill" HorizontalAlignment="Left">
                <Path.Fill>
                  <LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,100%"><GradientStop Offset="0" Color="Red" /><GradientStop Offset="1" Color="Blue" /></LinearGradientBrush>
                </Path.Fill>
              </Path>
              <Path Data="M0,0 L20,0 L20,10 Z" HorizontalAlignment="Left">
                <Path.Fill>
                  <LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,100%"><GradientStop Offset="0" Color="Red" /><GradientStop Offset="1" Color="Lime" /></LinearGradientBrush>
                </Path.Fill>
              </Path>
            </StackPanel>
            """);

        var fill = Regex.Match(html, """<linearGradient id="(vg[0-9a-f]{8})" gradientUnits="userSpaceOnUse" x1="0" y1="0" x2="100" y2="50"><stop offset="0" stop-color="#ff0000" stop-opacity="0.5"/><stop offset="1" stop-color="#0000ff" stop-opacity="0.251"/></linearGradient>""");
        Assert.True(fill.Success, html);
        Assert.Contains($"""<rect width="100" height="50" rx="10" ry="10" fill="url(#{fill.Groups[1].Value})"/>""", html, StringComparison.Ordinal);
        var reflected = Regex.Match(html, """<linearGradient id="(vg[0-9a-f]{8})" gradientUnits="userSpaceOnUse" x1="0" y1="0" x2="20" y2="0" spreadMethod="reflect"><stop offset="0" stop-color="#ff0000"/><stop offset="1" stop-color="#0000ff"/></linearGradient>""");
        Assert.True(reflected.Success, html);
        Assert.Contains($"""<path transform="translate(0 20)" d="M0 0L40 0" fill="none" stroke="url(#{reflected.Groups[1].Value})" stroke-width="4" stroke-miterlimit="10"/>""", html, StringComparison.Ordinal);
        Assert.Matches("""<linearGradient id="vg[0-9a-f]{8}" gradientUnits="userSpaceOnUse" x1="-2" y1="-2" x2="42" y2="-2" spreadMethod="repeat">""", html);
        Assert.Matches("""<svg width="40" height="40" viewBox="0 0 20 10" preserveAspectRatio="none" overflow="visible" class="eb k[0-9a-f]+"><path d="M0 0L20 0L20 10L0 0Z" fill="url\(#vg[0-9a-f]{8}\)" fill-rule="evenodd"/><defs><linearGradient id="vg[0-9a-f]{8}" gradientUnits="userSpaceOnUse" x1="0" y1="0" x2="40" y2="40" gradientTransform="matrix\(0.5 0 0 0.25 0 0\)">""", html);
        Assert.Matches("""<svg width="20" height="10" viewBox="0 0 20 10" overflow="visible" class="eb k[0-9a-f]+"><path d="M0 0L20 0L20 10L0 0Z" fill="url\(#vg[0-9a-f]{8}\)" fill-rule="evenodd"/><defs><linearGradient id="vg[0-9a-f]{8}" gradientUnits="userSpaceOnUse" x1="0" y1="0" x2="20" y2="10"><stop offset="0" stop-color="#ff0000"/><stop offset="1" stop-color="#00ff00"/>""", html);
    }

    [Fact]
    [Trait("AC", "MEDIA-15")]
    public async Task RadialGradientBrushesOnShapesAreSvgGradientsAsync()
    {
        var html = await fixture.HtmlAsync("""
            <Canvas Width="100" Height="100" HorizontalAlignment="Left">
              <Rectangle Width="100" Height="50">
                <Rectangle.Fill>
                  <RadialGradientBrush GradientOrigin="25%,50%"><GradientStop Offset="0" Color="Red" /><GradientStop Offset="1" Color="Blue" /></RadialGradientBrush>
                </Rectangle.Fill>
              </Rectangle>
              <Ellipse Canvas.Top="50" Width="40" Height="40">
                <Ellipse.Fill>
                  <RadialGradientBrush SpreadMethod="Reflect" RadiusX="25%" RadiusY="25%"><GradientStop Offset="0" Color="Lime" /><GradientStop Offset="1" Color="Blue" /></RadialGradientBrush>
                </Ellipse.Fill>
              </Ellipse>
              <Ellipse Canvas.Left="50" Canvas.Top="50" Width="40" Height="40">
                <Ellipse.Fill>
                  <RadialGradientBrush TransformOrigin="50%,50%">
                    <RadialGradientBrush.Transform><ScaleTransform ScaleX="2" /></RadialGradientBrush.Transform>
                    <GradientStop Offset="0" Color="Yellow" /><GradientStop Offset="1" Color="Blue" />
                  </RadialGradientBrush>
                </Ellipse.Fill>
              </Ellipse>
            </Canvas>
            """);

        Assert.Matches("""<radialGradient id="vg[0-9a-f]{8}" gradientUnits="userSpaceOnUse" cx="50" cy="25" r="50" fx="25" fy="25" gradientTransform="matrix\(1 0 0 0.5 0 12.5\)"><stop offset="0" stop-color="#ff0000"/><stop offset="1" stop-color="#0000ff"/></radialGradient>""", html);
        Assert.Matches("""<radialGradient id="vg[0-9a-f]{8}" gradientUnits="userSpaceOnUse" cx="20" cy="20" r="10" spreadMethod="reflect"><stop offset="0" stop-color="#00ff00"/>""", html);
        Assert.Matches("""<radialGradient id="vg[0-9a-f]{8}" gradientUnits="userSpaceOnUse" cx="20" cy="20" r="20" gradientTransform="matrix\(2 0 0 1 -20 0\)"><stop offset="0" stop-color="#ffff00"/>""", html);
        Assert.Equal(3, Regex.Count(html, """fill="url\(#vg[0-9a-f]{8}\)"""));
    }

    [Fact]
    [Trait("AC", "MEDIA-25")]
    public async Task AnUnsizedCanvasDrawsItsChildrenAsync()
    {
        const string Body = """
            <StackPanel Margin="40,0,0,0">
              <Grid Height="120">
                <Canvas>
                  <Ellipse Width="100" Height="100" Canvas.Left="-20" Canvas.Top="10" Fill="Red" />
                </Canvas>
                <Border Width="20" Height="20" Background="Black" HorizontalAlignment="Left" VerticalAlignment="Top" Margin="0,50,0,0" />
              </Grid>
              <Canvas>
                <Ellipse Width="40" Height="40" Canvas.Left="200" Canvas.Top="-100" Fill="Blue" />
              </Canvas>
              <Border Width="20" Height="10" Background="Lime" HorizontalAlignment="Left" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var web = SkiaSharp.SKBitmap.Decode(await BrowserLayout.ScreenshotAsync(page, 400, 200));
        var desktop = SkiaSharp.SKBitmap.Decode((await fixture.CaptureInAsync(Body, new Aioros.Runtime.Rendering.CaptureOptions("light", 400, 200))).Png);
        static string Color(SkiaSharp.SKBitmap bitmap, int x, int y) => bitmap.GetPixel(x, y) switch
        {
            { Red: > 200, Green: < 60, Blue: < 60 } => "red",
            { Red: < 60, Green: < 60, Blue: > 200 } => "blue",
            { Red: < 60, Green: > 200, Blue: < 60 } => "lime",
            { Red: < 60, Green: < 60, Blue: < 60 } => "black",
            { Red: > 200, Green: > 200, Blue: > 200 } => "white",
            var pixel => pixel.ToString(),
        };
        static string[] Colors(SkiaSharp.SKBitmap bitmap) => [Color(bitmap, 30, 60), Color(bitmap, 100, 60), Color(bitmap, 50, 60), Color(bitmap, 260, 40), Color(bitmap, 45, 125), Color(bitmap, 45, 135)];

        var html = EngineFixture.Body(page);
        var drawings = Regex.Matches(html, "<div class=\"(k[0-9a-f]+)\"><svg width=\"([^\"]+)\" height=\"([^\"]+)\" viewBox=\"([^\"]+)\" class=\"eb (k[0-9a-f]+)\">");

        Assert.Equal([("100", "100", "-20 10 100 100"), ("40", "40", "200 -100 40 40")], drawings.Select(drawing => (drawing.Groups[2].Value, drawing.Groups[3].Value, drawing.Groups[4].Value)));
        Assert.Matches($$"""\.{{drawings[0].Groups[1].Value}}\{[^}]*width:100%;height:100%;""", page.Css);
        Assert.Matches($$"""\.{{drawings[1].Groups[1].Value}}\{[^}]*width:100%;height:0;""", page.Css);
        Assert.Matches($$"""\.{{drawings[0].Groups[5].Value}}\{display:block;margin:10px 0 0 -20px;overflow:visible;\}""", page.Css);
        Assert.Matches($$"""\.{{drawings[1].Groups[5].Value}}\{display:block;margin:-100px 0 0 200px;overflow:visible;\}""", page.Css);
        Assert.DoesNotContain("margin-bottom:-", page.Css, StringComparison.Ordinal);
        Assert.Equal(["red", "red", "black", "blue", "lime", "white"], Colors(desktop));
        Assert.Equal(Colors(desktop), Colors(web));
    }

    [Fact]
    [Trait("AC", "MEDIA-26")]
    public async Task ACanvasWithABackgroundIsHitOnItsBoxAndItsChildrenOnlyAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel HorizontalAlignment="Left">
              <Canvas Width="100" Height="50" Background="#eeeeee" HorizontalAlignment="Left">
                <Rectangle Canvas.Left="80" Width="40" Height="20" Fill="Red" />
              </Canvas>
              <Canvas Width="100" Height="50" HorizontalAlignment="Left">
                <Rectangle Canvas.Left="80" Width="40" Height="20" Fill="Red" />
              </Canvas>
            </StackPanel>
            """);
        var hits = await BrowserLayout.EvaluateAsync(page, 400, 300, """
            () => {
              const [first, second] = [...document.querySelectorAll('div:has(> svg)')];
              const at = (canvas, x, y) => {
                const box = canvas.getBoundingClientRect();
                const hit = document.elementFromPoint(box.left + x, box.top + y);
                return hit === canvas ? 'canvas' : hit.tagName === 'rect' ? 'rect' : canvas.contains(hit) ? 'drawing' : 'page';
              };
              return [at(first, 50, 40), at(first, 110, 10), at(first, 110, 40), at(second, 50, 40), at(second, 110, 10)].join(' ');
            }
            """);

        Assert.Equal("canvas rect page page rect", hits);
    }

    [Fact]
    [Trait("AC", "MEDIA-27")]
    public async Task ACanvasAsAnItemsPanelPlacesItsItemsAsync()
    {
        const string Body = """
            <Grid Width="300" Height="160" HorizontalAlignment="Left" VerticalAlignment="Top" Background="White">
              <ItemsControl ItemsSource="{Binding Pieces}">
                <ItemsControl.ItemsPanel><ItemsPanelTemplate><Canvas /></ItemsPanelTemplate></ItemsControl.ItemsPanel>
                <ItemsControl.Styles>
                  <Style Selector="ContentPresenter" x:DataType="m:PlacedPiece">
                    <Setter Property="Canvas.Left" Value="{Binding X}" />
                    <Setter Property="Canvas.Top" Value="{Binding Y}" />
                    <Setter Property="Transitions">
                      <Transitions>
                        <DoubleTransition Property="Canvas.Left" Duration="0:0:0.26" Easing="CubicEaseOut" />
                        <DoubleTransition Property="Canvas.Top" Duration="0:0:0.26" Easing="CubicEaseOut" />
                      </Transitions>
                    </Setter>
                  </Style>
                </ItemsControl.Styles>
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="m:PlacedPiece"><Border Width="40" Height="40" Background="Red" /></DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
              <Border Width="20" Height="20" Background="Lime" HorizontalAlignment="Left" VerticalAlignment="Top" Margin="130,70,0,0" />
            </Grid>
            """;
        var board = new PlacedBoard(new PlacedPiece(1, 0, 0), new PlacedPiece(2, 120, 60));
        var moved = new PlacedBoard(new PlacedPiece(1, 200, 100), new PlacedPiece(2, 120, 60), new PlacedPiece(3, 40, 20));
        var page = await fixture.PlansLikeAvaloniaAsync(Body, board, moved);
        var html = EngineFixture.Body(page, moved);
        var placed = Regex.Matches(html, "<div class=\"c eb (k[0-9a-f]+)\" style=\"left:([0-9.]+)px;top:([0-9.]+)px\">");
        var glides = await BrowserLayout.EvaluateAsync(page, EngineFixture.Body(page, board), 400, 300, """
            () => {
              const piece = [...document.querySelectorAll('div[style*="left:"]')][1];
              piece.getBoundingClientRect();
              piece.style.left = '200px';
              return piece.getAnimations().map(animation => animation.transitionProperty).join(',');
            }
            """);
        var web = SkiaSharp.SKBitmap.Decode(await BrowserLayout.ScreenshotAsync(page, EngineFixture.Body(page, board), 400, 300));
        var desktop = SkiaSharp.SKBitmap.Decode((await fixture.CaptureInAsync(Body, new Aioros.Runtime.Rendering.CaptureOptions("light", 400, 300), board)).Png);
        static string Color(SkiaSharp.SKBitmap bitmap, int x, int y) => bitmap.GetPixel(x, y) switch
        {
            { Red: > 200, Green: < 60, Blue: < 60 } => "red",
            { Red: < 60, Green: > 200, Blue: < 60 } => "lime",
            { Red: > 200, Green: > 200, Blue: > 200 } => "white",
            var pixel => pixel.ToString(),
        };
        static string[] Colors(SkiaSharp.SKBitmap bitmap) => [Color(bitmap, 20, 20), Color(bitmap, 125, 65), Color(bitmap, 140, 80), Color(bitmap, 155, 95), Color(bitmap, 80, 20)];

        Assert.Equal([("200", "100"), ("120", "60"), ("40", "20")], placed.Select(match => (match.Groups[2].Value, match.Groups[3].Value)));
        Assert.Matches($$"""\.{{placed[0].Groups[1].Value}}\{transition:left 260ms cubic-bezier\(\.33,1,\.68,1\) 0ms,top 260ms cubic-bezier\(\.33,1,\.68,1\) 0ms;position:absolute;width:max-content;\}""", page.Css);
        Assert.Contains("position:relative;", page.Css, StringComparison.Ordinal);
        Assert.Contains("\"k\":{\"k\":\"path\",\"p\":\"Id\"", Aioros.Runtime.Rendering.PlansFile.Write([new Aioros.Runtime.Rendering.PlannedPage("/", "light", page)]).Json, StringComparison.Ordinal);
        Assert.Equal("left", glides);
        Assert.Equal(["red", "red", "lime", "red", "white"], Colors(desktop));
        Assert.Equal(Colors(desktop), Colors(web));
    }

    [Fact]
    [Trait("AC", "MEDIA-28")]
    public async Task ACanvasOfControlsPlacesEachChildInABoxAsync()
    {
        const string Body = """
            <Canvas Width="300" Height="200" HorizontalAlignment="Left" VerticalAlignment="Top" Background="White">
              <Rectangle Width="40" Height="40" Fill="Red" Canvas.Left="10" Canvas.Top="10" />
              <Border Width="30" Height="30" Background="Blue" Canvas.Right="20" Canvas.Bottom="20" />
              <Canvas Canvas.Left="100" Canvas.Top="60">
                <Path Data="M0,0 L60,0 L60,40 Z" Fill="Lime" />
              </Canvas>
              <TextBlock Canvas.Left="200" Canvas.Top="10" Text="Label" />
              <Border Width="20" Height="20" Background="Black" Canvas.Left="60" Canvas.Top="100" ZIndex="-1" />
            </Canvas>
            """;
        var page = await fixture.CompileAsync(Body);
        var html = EngineFixture.Body(page);
        var web = SkiaSharp.SKBitmap.Decode(await BrowserLayout.ScreenshotAsync(page, 400, 300));
        var desktop = SkiaSharp.SKBitmap.Decode((await fixture.CaptureInAsync(Body, new Aioros.Runtime.Rendering.CaptureOptions("light", 400, 300))).Png);
        static string Color(SkiaSharp.SKBitmap bitmap, int x, int y) => bitmap.GetPixel(x, y) switch
        {
            { Red: > 200, Green: < 60, Blue: < 60 } => "red",
            { Red: < 60, Green: < 60, Blue: > 200 } => "blue",
            { Red: < 60, Green: > 200, Blue: < 60 } => "lime",
            { Red: < 60, Green: < 60, Blue: < 60 } => "black",
            { Red: > 200, Green: > 200, Blue: > 200 } => "white",
            var pixel => pixel.ToString(),
        };
        static string[] Colors(SkiaSharp.SKBitmap bitmap) => [Color(bitmap, 30, 30), Color(bitmap, 265, 165), Color(bitmap, 150, 70), Color(bitmap, 70, 110), Color(bitmap, 120, 150)];
        Assert.Contains("position:relative;isolation:isolate;", page.Css, StringComparison.Ordinal);
        Assert.Contains("position:absolute;right:20px;bottom:20px;", page.Css, StringComparison.Ordinal);
        Assert.Contains("position:absolute;left:100px;top:60px;", page.Css, StringComparison.Ordinal);
        Assert.Contains("position:absolute;left:60px;top:100px;", page.Css, StringComparison.Ordinal);
        Assert.Contains("z-index:-1;", page.Css, StringComparison.Ordinal);
        Assert.Matches("<svg width=\"60\" height=\"40\" class=\"eb k[0-9a-f]+\"><path ", html);
        Assert.Contains(">Label<", html, StringComparison.Ordinal);
        Assert.DoesNotContain("foreignObject", html, StringComparison.Ordinal);
        Assert.Equal(["red", "blue", "lime", "black", "white"], Colors(desktop));
        Assert.Equal(Colors(desktop), Colors(web));
    }

    [Fact]
    [Trait("AC", "MEDIA-29")]
    public async Task BoundCanvasPlacesFollowTheModelAsync()
    {
        const string Body = """
            <Canvas Width="300" Height="120" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Canvas Canvas.Left="{Binding Far}" Canvas.Top="60"><Path Data="M0,0 L40,0 L40,40 Z" Fill="Lime" /></Canvas>
              <Border Width="40" Height="40" Background="Red" Canvas.Left="{Binding X}" Canvas.Top="{Binding Y}">
                <Border.Transitions><Transitions><DoubleTransition Property="Canvas.Left" Duration="0:0:0.034" /></Transitions></Border.Transitions>
              </Border>
            </Canvas>
            """;
        var page = await fixture.PlansLikeAvaloniaAsync(Body, new PlacedPlayer(10, 20, -40), new PlacedPlayer(150, 70, -90));
        var html = EngineFixture.Body(page, new PlacedPlayer(150, 70, -90));
        var player = Regex.Match(html, "<div class=\"c (k[0-9a-f]+)\" style=\"left:150px;top:70px\">");
        var glides = await BrowserLayout.EvaluateAsync(page, EngineFixture.Body(page, new PlacedPlayer(10, 20, -40)), 400, 300, """
            () => {
              const box = document.querySelector('div[style="left:10px;top:20px"]');
              box.getBoundingClientRect();
              box.style.left = '150px';
              return box.getAnimations().map(animation => animation.transitionProperty).join(',');
            }
            """);

        Assert.Matches("<div class=\"k[0-9a-f]+\" style=\"left:-90px\"><svg ", html);
        Assert.True(player.Success, html);
        Assert.Matches($$"""\.{{player.Groups[1].Value}}\{[^}]*transition:left 34ms linear 0ms;[^}]*position:absolute;[^}]*\}""", page.Css);
        Assert.Equal("left", glides);
    }

    [Fact]
    [Trait("AC", "MEDIA-16")]
    public async Task CanvasesPlaceAnyChildInTheirOrderWithTheirLookAsync()
    {
        var page = await fixture.CompileAsync("""
            <Canvas Width="100" Height="50" HorizontalAlignment="Left">
              <Canvas.Background>
                <LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,0%"><GradientStop Offset="0" Color="Red" /><GradientStop Offset="1" Color="Blue" /></LinearGradientBrush>
              </Canvas.Background>
              <Rectangle Width="10" Height="10" Fill="Red" ZIndex="2" />
              <Rectangle Width="10" Height="10" Fill="Lime" Opacity="0.5" />
              <Rectangle Canvas.Left="20" Width="10" Height="20" Fill="Blue" RenderTransform="rotate(90deg)" />
            </Canvas>
            """);
        var html = EngineFixture.Body(page, [null]);

        Assert.True(html.IndexOf("#00ff00", StringComparison.Ordinal) < html.IndexOf("""fill="#ff0000""", StringComparison.Ordinal), html);
        Assert.Contains("""<rect opacity="0.5" width="10" height="10" fill="#00ff00"/>""", html, StringComparison.Ordinal);
        Assert.Contains("""<rect transform="matrix(0 1 -1 0 35 5)" width="10" height="20" fill="#0000ff"/>""", html, StringComparison.Ordinal);
        Assert.Contains("background:linear-gradient(90deg,#ff0000 0%,#0000ff 100%);", page.Css, StringComparison.Ordinal);
        Assert.Contains("overflow:visible;", page.Css, StringComparison.Ordinal);
        Assert.DoesNotContain("overflow:hidden", page.Css, StringComparison.Ordinal);
        var clipped = await fixture.CompileAsync("""<Canvas Width="10" Height="10" ClipToBounds="True"><Rectangle Width="20" Height="20" Fill="Red" /></Canvas>""");
        var clip = Regex.Match(EngineFixture.Body(clipped), "<div class=\"(k[0-9a-f]+)\"><svg ");
        Assert.True(clip.Success, EngineFixture.Body(clipped));
        Assert.Matches($$"""\.{{clip.Groups[1].Value}}\{[^}]*overflow:clip;""", clipped.Css);
        var templated = await fixture.HtmlAsync("""
            <TemplatedControl HorizontalAlignment="Left">
              <TemplatedControl.Template>
                <ControlTemplate>
                  <Canvas Width="100" Height="20"><Rectangle Width="10" Height="10" Fill="Red" /><TextBlock Canvas.Left="20" Text="Moving" /></Canvas>
                </ControlTemplate>
              </TemplatedControl.Template>
            </TemplatedControl>
            """);
        Assert.Contains("""<rect width="10" height="10" fill="#ff0000"/>""", templated, StringComparison.Ordinal);
        Assert.DoesNotContain("Moving", templated, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-20")]
    public async Task ConicGradientFillsAreClippedCssGradientsAsync()
    {
        var html = await fixture.HtmlAsync("""
            <StackPanel>
              <Canvas Width="100" Height="50" HorizontalAlignment="Left">
                <Ellipse Canvas.Left="50" Width="40" Height="40" Stroke="Black" StrokeThickness="2">
                  <Ellipse.Fill>
                    <ConicGradientBrush Angle="90"><GradientStop Offset="0" Color="Red" /><GradientStop Offset="1" Color="Blue" /></ConicGradientBrush>
                  </Ellipse.Fill>
                </Ellipse>
              </Canvas>
              <Path Data="M0,0 L20,0 L20,10 Z" HorizontalAlignment="Left">
                <Path.Fill>
                  <ConicGradientBrush Center="0%,0%"><GradientStop Offset="0" Color="Lime" /><GradientStop Offset="1" Color="Blue" /></ConicGradientBrush>
                </Path.Fill>
              </Path>
            </StackPanel>
            """);

        var ellipse = Regex.Match(html, """<g transform="translate\(50 0\)" clip-path="url\(#(vc[0-9a-f]{8})\)"><foreignObject x="1" y="1" width="38" height="38"><div style="height:100%;background:conic-gradient\(from 90deg at 19px 19px,#ff0000 0%,#0000ff 100%\)"></div></foreignObject></g><ellipse transform="translate\(50 0\)" cx="20" cy="20" rx="19" ry="19" fill="none" stroke="#000000" stroke-width="2" stroke-miterlimit="10"/>""");
        Assert.True(ellipse.Success, html);
        Assert.Contains($"""<clipPath id="{ellipse.Groups[1].Value}"><ellipse cx="20" cy="20" rx="19" ry="19"/></clipPath>""", html, StringComparison.Ordinal);
        Assert.Matches("""<g clip-path="url\(#vc[0-9a-f]{8}\)"><foreignObject width="20" height="10"><div style="height:100%;background:conic-gradient\(from 0deg at 0px 0px,#00ff00 0%,#0000ff 100%\)"></div></foreignObject></g><defs><clipPath id="vc[0-9a-f]{8}"><path d="M0 0L20 0L20 10L0 0Z" clip-rule="evenodd"/></clipPath></defs></svg>""", html);
    }

    [Fact]
    [Trait("AC", "MEDIA-17")]
    public async Task SizedRectanglesAndEllipsesWithGradientsAreSvgAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <Rectangle Width="40" Height="20" RadiusX="4" RadiusY="4" StrokeThickness="2" HorizontalAlignment="Left">
                <Rectangle.Fill>
                  <LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,0%"><GradientStop Offset="0" Color="Red" /><GradientStop Offset="1" Color="Blue" /></LinearGradientBrush>
                </Rectangle.Fill>
                <Rectangle.Stroke>
                  <LinearGradientBrush StartPoint="0%,0%" EndPoint="0%,100%"><GradientStop Offset="0" Color="Lime" /><GradientStop Offset="1" Color="Black" /></LinearGradientBrush>
                </Rectangle.Stroke>
              </Rectangle>
              <Ellipse Width="30" Height="30" HorizontalAlignment="Left">
                <Ellipse.Fill>
                  <RadialGradientBrush><GradientStop Offset="0" Color="White" /><GradientStop Offset="1" Color="Blue" /></RadialGradientBrush>
                </Ellipse.Fill>
              </Ellipse>
              <Rectangle Width="40" Height="20" Fill="Red" HorizontalAlignment="Left" />
            </StackPanel>
            """);
        var html = EngineFixture.Body(page, [null]);

        Assert.Matches("""<svg width="40" height="20" viewBox="0 0 40 20" overflow="visible" class="eb k[0-9a-f]+"><rect x="1" y="1" width="38" height="18" rx="4" ry="4" fill="url\(#vg[0-9a-f]{8}\)" stroke="url\(#vg[0-9a-f]{8}\)" stroke-width="2" stroke-miterlimit="10"/><defs><linearGradient id="vg[0-9a-f]{8}" gradientUnits="userSpaceOnUse" x1="1" y1="1" x2="39" y2="1">(<stop[^>]+/>){2}</linearGradient><linearGradient id="vg[0-9a-f]{8}" gradientUnits="userSpaceOnUse" x1="0" y1="0" x2="0" y2="20">""", html);
        Assert.Matches("""<svg width="30" height="30" viewBox="0 0 30 30" overflow="visible" class="eb k[0-9a-f]+"><ellipse cx="15" cy="15" rx="15" ry="15" fill="url\(#vg[0-9a-f]{8}\)"/><defs><radialGradient id="vg[0-9a-f]{8}" gradientUnits="userSpaceOnUse" cx="15" cy="15" r="15">""", html);
        Assert.Contains("width:40px;height:20px;align-self:flex-start;flex-shrink:0;background:#ff0000;", page.Css, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-18")]
    public async Task ViewboxedCanvasesOfShapesAreDrawnLikeAvaloniaAsync()
    {
        var html = await fixture.HtmlAsync("""
            <Viewbox Width="28" Height="28" HorizontalAlignment="Left">
              <Canvas Width="64" Height="64">
                <Rectangle Width="64" Height="64" RadiusX="14" RadiusY="14">
                  <Rectangle.Fill>
                    <LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,100%"><GradientStop Offset="0" Color="#2563EB" /><GradientStop Offset="1" Color="#7C3AED" /></LinearGradientBrush>
                  </Rectangle.Fill>
                </Rectangle>
                <Path Width="64" Height="64" Data="M25,39 L19,55 M39,39 L45,55" Stroke="#C7D2FE" StrokeThickness="3.2" StrokeLineCap="Round" />
                <Rectangle Canvas.Left="13" Canvas.Top="9" Width="38" Height="28" RadiusX="4.5" RadiusY="4.5" Fill="#FFFFFF" />
              </Canvas>
            </Viewbox>
            """);

        Assert.Matches("""<svg viewBox="0 0 64 64" preserveAspectRatio="xMidYMid meet" class="k[0-9a-f]+"><foreignObject class="c" width="64" height="64"><div class="k[0-9a-f]+"><svg width="64" height="64" class="eb k[0-9a-f]+"><rect width="64" height="64" rx="14" ry="14" fill="url\(#vg[0-9a-f]{8}\)"/>""", html);
        Assert.Contains("""<path d="M25 39L19 55M39 39L45 55" fill="none" stroke="#c7d2fe" stroke-width="3.2" stroke-linecap="round" stroke-miterlimit="10"/>""", html, StringComparison.Ordinal);
        Assert.Contains("""<rect transform="translate(13 9)" width="38" height="28" rx="4.5" ry="4.5" fill="#ffffff"/>""", html, StringComparison.Ordinal);
        Assert.Matches("""<linearGradient id="vg[0-9a-f]{8}" gradientUnits="userSpaceOnUse" x1="0" y1="0" x2="64" y2="64"><stop offset="0" stop-color="#2563eb"/><stop offset="1" stop-color="#7c3aed"/></linearGradient></defs></svg></div></foreignObject></svg>""", html);
    }

    [Fact]
    [Trait("AC", "MEDIA-19")]
    public async Task BoundPointsInCanvasesFollowTheModelAsync()
    {
        var page = await fixture.PlansLikeAvaloniaAsync("""
            <Canvas Width="100" Height="50" HorizontalAlignment="Left">
              <Polyline Canvas.Left="5" Points="{Binding Line}" Stroke="Red" StrokeThickness="2" />
            </Canvas>
            """, new Traced(1, 2, 3), new Traced(9, 8));
        var html = EngineFixture.Body(page, new Traced(9, 8));

        Assert.Contains("""<polyline transform="translate(5 0)" points="0,9 10,8" fill="none" stroke="#ff0000" stroke-width="2" stroke-miterlimit="10"/>""", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-276")]
    public async Task AnIconDrawsTheMarkupRegisteredLastAsync()
    {
        var found = new List<int>();
        void Strokes() => found.Add(Aioros.Avalonia.Controls.IconGlyphs.Of("engine-276").Length);
        await fixture.Engine.InvokeAsync(Strokes, TestContext.Current.CancellationToken);
        Runtime.Slots.IconSet.Register([new("engine-276", "<path d=\"M4 12h16\"/>")]);
        await fixture.Engine.InvokeAsync(Strokes, TestContext.Current.CancellationToken);
        Runtime.Slots.IconSet.Register([new("engine-276", "<path d=\"M4 12h16\"/><path d=\"M12 4v16\"/>")]);
        await fixture.Engine.InvokeAsync(Strokes, TestContext.Current.CancellationToken);

        Assert.Equal([0, 1, 2], found);
    }

    [Fact]
    [Trait("AC", "MEDIA-21")]
    public async Task IconsALibraryRegistersAreDrawnAsync()
    {
        Runtime.Slots.IconSet.Register([new("test-branch", "<path d=\"M6 3v12\"/><circle cx=\"18\" cy=\"6\" r=\"3\"/>"), new("test-check", "<path d=\"M4 12h16\"/>")]);
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <a:Icon Kind="test-branch" Size="20" />
              <a:Icon Kind="{Binding Name}" Size="20" />
              <a:Icon Kind="check" Size="20" />
            </StackPanel>
            """, new Item("test-check"));
        var drawn = await fixture.CaptureAsync("""<a:Icon Kind="test-check" Size="48" StrokeWidth="4" Foreground="#ff0000" HorizontalAlignment="Left" VerticalAlignment="Top" />""", width: 64, height: 64);

        var html = EngineFixture.Body(page, new Item("test-check"));
        Assert.True(page.Reusable, page.Failure);
        Assert.Contains("<path d=\"M6 3v12\"/><circle cx=\"18\" cy=\"6\" r=\"3\"/></svg>", html, StringComparison.Ordinal);
        Assert.Contains("<path d=\"M4 12h16\"/></svg>", html, StringComparison.Ordinal);
        Assert.Contains("<path d=\"M20 6 9 17l-5-5\"/></svg>", html, StringComparison.Ordinal);
        Assert.True(Pixels.Red(drawn) > 40);
    }

    [Fact]
    [Trait("AC", "MEDIA-22")]
    public async Task DashedRectangleStrokesAreDashedAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <Panel Height="40"><Rectangle Stroke="#e5e5e5" StrokeThickness="1" StrokeDashArray="3,3" RadiusX="8" RadiusY="8" /></Panel>
              <Panel Height="40"><Rectangle Stroke="#ff0000" StrokeThickness="2" StrokeDashArray="1,1" /></Panel>
              <Rectangle Width="40" Height="20" Stroke="#0000ff" StrokeThickness="1" StrokeDashArray="3,3" HorizontalAlignment="Left" />
            </StackPanel>
            """);

        var html = EngineFixture.Body(page);
        Assert.Matches("\\{[^}]*border:1px dashed #e5e5e5;[^}]*border-radius:8.5px;", page.Css);
        Assert.Contains("border:2px dotted #ff0000;", page.Css, StringComparison.Ordinal);
        Assert.DoesNotContain("solid #0000ff", page.Css, StringComparison.Ordinal);
        Assert.Matches("<svg width=\"40\" height=\"20\"[^>]*>[^<]*<[a-z]+ [^>]*stroke=\"#0000ff\"[^>]*stroke-dasharray=\"3 3\"", html);
    }

    [Fact]
    [Trait("AC", "MEDIA-23")]
    public async Task StretchedImagesFillTheirBoxAsync()
    {
        var page = await fixture.CompileAsync("""
            <Grid ColumnDefinitions="*,*,*">
              <Border Height="120" />
              <Panel Grid.Column="1"><Image Source="avares://Aioros.Avalonia.Tests/Assets/dot.png" Stretch="UniformToFill" AutomationProperties.Name="Cover" /></Panel>
              <Panel Grid.Column="2"><Image Source="avares://Aioros.Avalonia.Tests/Assets/dot.png" Stretch="Fill" AutomationProperties.Name="Fill" /></Panel>
              <StackPanel Grid.Column="0"><Image Source="avares://Aioros.Avalonia.Tests/Assets/dot.png" Stretch="UniformToFill" AutomationProperties.Name="Stacked" /></StackPanel>
            </Grid>
            """);
        var html = EngineFixture.Body(page, [null]);

        string Rule(string name) => Regex.Match(page.Css, $"\\.{Regex.Match(html, $"alt=\"{name}\"[^>]* class=\"(k[0-9a-f]+)\"").Groups[1].Value}\\{{([^}}]*)\\}}").Groups[1].Value;
        string Slot(string name) => Regex.Match(page.Css, $"\\.{Regex.Match(html, $"<span class=\"(k[0-9a-f]+)[^\"]*\" style=\"[^\"]*\"><img [^>]*alt=\"{name}\"").Groups[1].Value}\\{{([^}}]*)\\}}").Groups[1].Value;

        Assert.Contains("width:100cqw;height:100cqh;justify-self:center;align-self:center;object-fit:cover;", Rule("Cover"), StringComparison.Ordinal);
        Assert.Contains("width:100cqw;height:100cqh;justify-self:center;align-self:center;object-fit:fill;", Rule("Fill"), StringComparison.Ordinal);
        Assert.DoesNotContain("aspect-ratio", Slot("Cover"), StringComparison.Ordinal);
        Assert.Contains("container-type:size;", Slot("Cover"), StringComparison.Ordinal);
        Assert.Contains("aspect-ratio:var(--iw)/var(--ih);", Slot("Stacked"), StringComparison.Ordinal);
        Assert.Contains("object-fit:cover;", Rule("Stacked"), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-37")]
    public async Task AViewboxWhoseChildShowsTheModelsValuesKeepsThePlanAsync()
    {
        const string Bar = """<StackPanel Orientation="Horizontal"><Border Width="{Binding Level}" Height="10" Background="Red" /><Border Width="10" Height="20" Background="Blue" /></StackPanel>""";
        const string Body = $$"""
            <StackPanel Width="220" Margin="10" Spacing="10" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Viewbox Width="120" Height="40">{{Bar}}</Viewbox>
              <Viewbox Width="120" Height="40" Stretch="Fill">{{Bar}}</Viewbox>
              <Viewbox Width="120" Height="40" Stretch="UniformToFill" ClipToBounds="True">{{Bar}}</Viewbox>
              <Viewbox>{{Bar}}</Viewbox>
              <Viewbox Width="200" Height="40" StretchDirection="DownOnly" HorizontalAlignment="Left">{{Bar}}</Viewbox>
              <Viewbox Height="30" Stretch="None">{{Bar}}</Viewbox>
              <Viewbox Width="120" Height="30"><TextBlock Text="{Binding Name}" /></Viewbox>
            </StackPanel>
            """;
        Crew[] models = [new Crew(), new Crew { Name = "Linus Torvalds", Level = 90 }, new Crew { Name = "Grace Brewster Murray Hopper", Level = 4 }];
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, models);
        var painted = await fixture.PlansLikeAvaloniaAsync(
            """<Viewbox Width="100" Height="50"><Border Width="20" Height="10" Background="{Binding Fill}" /></Viewbox>""",
            new Painted(global::Avalonia.Media.Brushes.Red),
            new Painted(global::Avalonia.Media.Brushes.Blue));

        Assert.Contains("data-aioros-fit=\"u b g g 0.5 0.5\"", EngineFixture.Body(planned, models[0]), StringComparison.Ordinal);
        Assert.Contains("<svg viewBox=\"0 0 20 10\"", EngineFixture.Body(painted, new Painted(global::Avalonia.Media.Brushes.Blue)), StringComparison.Ordinal);
        foreach (var model in models)
        {
            var web = await BrowserLayout.ScriptedScreenshotAsync(planned, EngineFixture.Body(planned, model), 240, 420, [Aioros.Targets.Ssr.Documents.FitScript.Bytes]);
            var desktop = await fixture.CaptureAsync(Body, model, 240, 420);
            Assert.InRange(Pixels.Differing(desktop, web, 240, 420), 0, 0.01);
        }
    }

    [Fact]
    [Trait("AC", "MEDIA-40")]
    public async Task AViewboxWithoutALengthIsPlacedAsAvaloniaPlacesItInEveryParentAsync()
    {
        const string Bar = """<StackPanel Orientation="Horizontal"><Border Width="{Binding Level}" Height="10" Background="Red" /><Border Width="10" Height="20" Background="Blue" /></StackPanel>""";
        const string Body = $$"""
            <StackPanel Width="300" Margin="10" Spacing="8" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Grid ColumnDefinitions="*,Auto" Height="60">
                <Viewbox>{{Bar}}</Viewbox>
                <Viewbox Grid.Column="1">{{Bar}}</Viewbox>
              </Grid>
              <StackPanel Orientation="Horizontal" Height="40" Spacing="4">
                <Viewbox>{{Bar}}</Viewbox>
                <Viewbox VerticalAlignment="Top" Stretch="None">{{Bar}}</Viewbox>
              </StackPanel>
              <WrapPanel><Viewbox>{{Bar}}</Viewbox></WrapPanel>
              <Canvas Height="24"><Viewbox Canvas.Left="20" Stretch="None">{{Bar}}</Viewbox></Canvas>
              <DockPanel Height="40">
                <Viewbox DockPanel.Dock="Left" Stretch="None" VerticalAlignment="Bottom">{{Bar}}</Viewbox>
                <Viewbox HorizontalAlignment="Right">{{Bar}}</Viewbox>
              </DockPanel>
              <Border Height="50" BorderBrush="Gray" BorderThickness="1">
                <Viewbox HorizontalAlignment="Left">{{Bar}}</Viewbox>
              </Border>
            </StackPanel>
            """;
        Crew[] models = [new Crew(), new Crew { Level = 90 }, new Crew { Level = 4 }];
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, models);

        Assert.Contains("data-aioros-fit=\"u b f r 0.5 0.5\"", EngineFixture.Body(planned, models[0]), StringComparison.Ordinal);
        Assert.Contains("data-aioros-fit=\"u b a f 0.5 0.5\"", EngineFixture.Body(planned, models[0]), StringComparison.Ordinal);
        foreach (var model in models)
        {
            var web = await BrowserLayout.ScriptedScreenshotAsync(planned, EngineFixture.Body(planned, model), 320, 460, [Aioros.Targets.Ssr.Documents.FitScript.Bytes]);
            var desktop = await fixture.CaptureAsync(Body, model, 320, 460);
            Assert.InRange(Pixels.Differing(desktop, web, 320, 460), 0, 0.01);
        }
    }

    [Fact]
    [Trait("AC", "MEDIA-52")]
    public async Task AViewboxInAStackedGridIsScaledByItsWidthAsync()
    {
        const string Stage = """
            <Grid RowDefinitions="Auto,*,Auto">
              <TextBlock Text="Now playing" FontSize="20" />
              <Viewbox Grid.Row="1" StretchDirection="DownOnly">
                <StackPanel Orientation="Horizontal" Width="1040" Height="520" Background="Yellow"><Border Width="{Binding Level}" Height="520" Background="Red" /><Border Width="300" Height="260" Background="Blue" /></StackPanel>
              </Viewbox>
              <TextBlock Grid.Row="2" Text="Up next" FontSize="20" />
            </Grid>
            """;
        const string Web = $$"""<Grid ColumnDefinitions="*,200" ColumnSpacing="20" a:Web.StackBelow="1000">{{Stage}}<Border Grid.Column="1" Height="80" Background="Green" /></Grid>""";
        const string Desktop = $$"""<StackPanel Spacing="20">{{Stage}}<Border Height="80" Background="Green" /></StackPanel>""";
        Crew[] models = [new Crew(), new Crew { Level = 400 }, new Crew { Level = 90 }];
        var planned = await fixture.PlansLikeAvaloniaAsync(Web, models);
        var body = EngineFixture.Body(planned, models[1]);
        var web = await BrowserLayout.ScriptedScreenshotAsync(planned, body, 390, 600, [Aioros.Targets.Ssr.Documents.FitScript.Bytes]);
        var wide = await BrowserLayout.ScriptedScreenshotAsync(planned, body, 1200, 700, [Aioros.Targets.Ssr.Documents.FitScript.Bytes]);
        var desktop = await fixture.CaptureAsync(Desktop, models[1], 390, 600);
        var unstacked = await fixture.CaptureAsync(Web, models[1], 1200, 700);

        Assert.Contains("data-aioros-fit=\"u d r r 0.5 0.5 1000 f\"", body, StringComparison.Ordinal);
        Assert.InRange(Pixels.Differing(desktop, web, 390, 600), 0, 0.01);
        Assert.InRange(Pixels.Differing(unstacked, wide, 1200, 700), 0, 0.01);
    }

    [Fact]
    [Trait("AC", "MEDIA-42")]
    public async Task AnUnstretchedViewboxIsPlacedWithoutTheScriptAsync()
    {
        const string Bar = """<StackPanel Orientation="Horizontal"><Border Width="{Binding Level}" Height="10" Background="Red" /><Border Width="10" Height="20" Background="Blue" /></StackPanel>""";
        const string Led = """<StackPanel Orientation="Horizontal"><Border Width="40" Height="30" Background="Blue" /><Border Width="{Binding Level}" Height="10" Background="Red" /></StackPanel>""";
        const string Body = $$"""
            <StackPanel Width="300" Margin="10" Spacing="8" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Viewbox Stretch="None">{{Bar}}</Viewbox>
              <Viewbox Stretch="None" Height="40" VerticalAlignment="Bottom" HorizontalAlignment="Right">{{Bar}}</Viewbox>
              <Viewbox Stretch="None" Width="60" Height="30" ClipToBounds="True">{{Led}}</Viewbox>
              <Grid ColumnDefinitions="*,*" Height="40">
                <Viewbox Grid.Column="1" Stretch="None" HorizontalAlignment="Right" VerticalAlignment="Top">{{Bar}}</Viewbox>
              </Grid>
            </StackPanel>
            """;
        Crew[] models = [new Crew(), new Crew { Level = 90 }, new Crew { Level = 4 }];
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, models);

        Assert.DoesNotContain("data-aioros-fit", EngineFixture.Body(planned, models[0]), StringComparison.Ordinal);
        foreach (var model in models)
        {
            var web = await BrowserLayout.ScreenshotAsync(planned, EngineFixture.Body(planned, model), 320, 200);
            var desktop = await fixture.CaptureAsync(Body, model, 320, 200);
            Assert.InRange(Pixels.Differing(desktop, web, 320, 200), 0, 0.01);
        }
    }

    [Fact]
    [Trait("AC", "MEDIA-57")]
    public async Task ImagesAndDrawingsMirrorInRightToLeftFlowAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <StackPanel FlowDirection="RightToLeft">
                <Image Source="avares://Aioros.Avalonia.Tests/Assets/dot.png" Width="40" HorizontalAlignment="Left" AutomationProperties.Name="rtl" />
                <Path Data="M0,5 L10,5 M6,1 L10,5 L6,9" Stroke="Black" StrokeThickness="2" />
                <PathIcon Data="M0,0 L10,5 L0,10 Z" />
                <TextBlock Text="text" />
              </StackPanel>
              <Image Source="avares://Aioros.Avalonia.Tests/Assets/dot.png" Width="40" HorizontalAlignment="Left" AutomationProperties.Name="ltr" />
              <Path Data="M0,5 L10,5 M6,1 L10,5 L6,9" Stroke="Black" StrokeThickness="2" />
            </StackPanel>
            """);

        var scales = await BrowserLayout.EvaluateAsync(page, 400, 300, "() => [...document.querySelectorAll('img, svg')].concat([...document.querySelectorAll('body *')].filter(e => !e.children.length && e.textContent.trim() === 'text')).map(e => getComputedStyle(e).scale).join(' | ')");

        Assert.Equal("-1 1 | -1 1 | -1 1 | none | none | none", scales);
    }

    [Fact]
    [Trait("AC", "MEDIA-58")]
    public async Task AnImageBoundThroughAConverterIsPlannedInAListThatIsEmptyAtWarmUpAsync()
    {
        var page = await fixture.PlansLikeAvaloniaAsync("""
            <ItemsControl ItemsSource="{Binding Lines}">
              <ItemsControl.Resources><m:AssetTextures x:Key="Texture" /></ItemsControl.Resources>
              <ItemsControl.ItemTemplate>
                <DataTemplate x:DataType="m:TextureModel">
                  <Image Source="{Binding Texture, Converter={StaticResource Texture}}" Width="20" HorizontalAlignment="Left" />
                </DataTemplate>
              </ItemsControl.ItemTemplate>
            </ItemsControl>
            """, new TexturedBasket(), new TexturedBasket { Lines = [new TextureModel { Texture = "dot" }, new TextureModel()] });

        Assert.Equal(2, Regex.Count(EngineFixture.Body(page, new TexturedBasket { Lines = [new TextureModel { Texture = "dot" }, new TextureModel()] }), "<img src=\"[^\"]+\""));
    }
}
