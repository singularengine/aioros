using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class LabDrawingTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "MEDIA-59")]
    public async Task ADrawingImageIsWrittenAsItsVectorDrawingAsync()
    {
        var html = await fixture.HtmlAsync("""
            <Image Width="30" Height="30">
              <Image.Source><DrawingImage><GeometryDrawing Brush="Red"><GeometryDrawing.Geometry><EllipseGeometry Center="15,15" RadiusX="10" RadiusY="10" /></GeometryDrawing.Geometry></GeometryDrawing></DrawingImage></Image.Source>
            </Image>
            """);
        var source = Uri.UnescapeDataString(Regex.Match(html, "<img src=\"data:image/svg\\+xml,([^\"]*)\"").Groups[1].Value);

        Assert.StartsWith("<svg xmlns='http://www.w3.org/2000/svg' width='20' height='20' viewBox='0 0 20 20'><g transform='matrix(1 0 0 1 -5 -5)'><path d='M25 15", source, StringComparison.Ordinal);
        Assert.Contains("fill='#ff0000'", source, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-60")]
    public async Task ACroppedBitmapIsServedCroppedAsync()
    {
        var html = await fixture.HtmlAsync("""<Image Width="20" Height="10"><Image.Source><CroppedBitmap Source="avares://Aioros.Avalonia.Tests/Assets/halves.png" SourceRect="10,5,20,10" /></Image.Source></Image>""");
        var address = Regex.Match(html, "<img src=\"([^\"]*)\"").Groups[1].Value.Replace("&amp;", "&", StringComparison.Ordinal);
        var parts = address.Split('?')[0].Split('/', 5);
        var served = await global::Aioros.Avalonia.Hosting.AvaloniaResourceFiles.ReadImageAsync(parts[3], "Aioros.Avalonia.Tests", "Assets/halves.png", "?" + address.Split('?')[1], TestContext.Current.CancellationToken);
        using var image = SkiaSharp.SKBitmap.Decode(served!.Value.Bytes);

        Assert.EndsWith("/Aioros.Avalonia.Tests/Assets/halves.png?c=10,5,20,10", address, StringComparison.Ordinal);
        Assert.Equal((20, 10), (image.Width, image.Height));
    }

    [Fact]
    [Trait("AC", "MEDIA-61")]
    public async Task ASourceAConverterMakesIntoADrawingIsLearnedForEachValueAsync()
    {
        const string Body = """
            <ItemsControl ItemsSource="{Binding Arts}">
              <ItemsControl.Resources><m:ArtOf x:Key="Art" /></ItemsControl.Resources>
              <ItemsControl.ItemTemplate><DataTemplate x:DataType="x:String"><Image Width="20" Height="20" Source="{Binding Converter={StaticResource Art}}" /></DataTemplate></ItemsControl.ItemTemplate>
            </ItemsControl>
            """;
        var page = await fixture.PlansLikeAvaloniaAsync(Body, new Dishes("sun", "leaf"), new Dishes("leaf", "sun", "leaf"));

        Assert.Equal(3, Regex.Count(EngineFixture.Body(page, new Dishes("leaf", "sun", "leaf")), "<img src=\"data:image/svg"));
    }

    [Fact]
    [Trait("AC", "MEDIA-62")]
    public async Task AVisualBrushPaintsItsVisualAsync()
    {
        const string Body = """
            <Border Width="600" Height="150" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Border.Background>
                <VisualBrush TileMode="Tile" DestinationRect="0,0,240,150" Stretch="None">
                  <VisualBrush.Visual><Canvas Width="240" Height="150"><Rectangle Canvas.Left="100" Canvas.Top="50" Width="40" Height="50" Fill="Red" /></Canvas></VisualBrush.Visual>
                </VisualBrush>
              </Border.Background>
            </Border>
            """;
        var page = await fixture.CompileAsync(Body);
        var shot = await BrowserLayout.ScreenshotAsync(page, 600, 150);
        using var image = SkiaSharp.SKBitmap.Decode(shot);

        Assert.Matches("background:url\\(data:image/png;base64,[^)]*\\) 0px 0px/240px 150px repeat;", page.Css);
        Assert.Equal([SkiaSharp.SKColors.Red, SkiaSharp.SKColors.Red, SkiaSharp.SKColors.Red], [image.GetPixel(120, 75), image.GetPixel(360, 75), image.GetPixel(590, 75)]);
    }

    [Fact]
    [Trait("AC", "MEDIA-63")]
    public async Task AClipGeometryClipsAsync()
    {
        const string Body = """
            <StackPanel>
              <StackPanel.Resources><m:RightOf x:Key="RightOf" /></StackPanel.Resources>
              <Border Width="80" Height="80" Background="Red"><Border.Clip><EllipseGeometry Center="40,40" RadiusX="40" RadiusY="40" /></Border.Clip></Border>
              <Border Width="80" Height="80" Background="Red" Clip="M0,0 L80,0 L40,80 Z" />
              <Border Width="200" Height="100" Background="Blue">
                <Border.Clip><MultiBinding Converter="{StaticResource RightOf}"><Binding Path="At" /><Binding Path="Whole" /></MultiBinding></Border.Clip>
              </Border>
            </StackPanel>
            """;
        var page = await fixture.PlansLikeAvaloniaAsync(Body, new Split(50), new Split(25));

        Assert.Contains("clip-path:ellipse(40px 40px at 40px 40px);", page.Css, StringComparison.Ordinal);
        Assert.Contains("clip-path:path(evenodd,'M0 0L80 0L40 80L0 0Z');", page.Css, StringComparison.Ordinal);
        Assert.Contains("style=\"clip-path:path('M50 0L200 0L200 100L50 100L50 0Z')\"", EngineFixture.Body(page, new Split(25)), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-64")]
    public async Task AnOpacityMaskFadesAShapeInACanvasAsync()
    {
        var html = await fixture.HtmlAsync("""
            <Canvas Width="100" Height="100">
              <Polygon Points="0,0 100,0 50,100" Fill="White">
                <Polygon.OpacityMask><LinearGradientBrush StartPoint="0%,0%" EndPoint="0%,100%"><GradientStop Color="Black" Offset="0" /><GradientStop Color="Transparent" Offset="1" /></LinearGradientBrush></Polygon.OpacityMask>
              </Polygon>
            </Canvas>
            """);
        var mask = Regex.Match(html, "<polygon mask=\"url\\(#([a-z0-9]+)\\)\"").Groups[1].Value;
        var gradient = Regex.Match(html, "<linearGradient id=\"([a-z0-9]+)\"[^>]*y2=\"100\"").Groups[1].Value;

        Assert.NotEmpty(mask);
        Assert.Contains($"<mask id=\"{mask}\" maskUnits=\"userSpaceOnUse\" x=\"0\" y=\"0\" width=\"100\" height=\"100\" style=\"mask-type:alpha\"><rect x=\"0\" y=\"0\" width=\"100\" height=\"100\" fill=\"url(#{gradient})\"/></mask>", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-65")]
    public async Task AControlWhoseRenderFailsIsDrawnEmptyAndReportedAsync()
    {
        var page = await fixture.CompileAsync("""<StackPanel><TextBlock Text="Before" /><m:Fragile Width="20" Height="20" /></StackPanel>""");
        var html = EngineFixture.Body(page);

        Assert.Contains(">Before<", html, StringComparison.Ordinal);
        Assert.Contains("<svg width=\"20\" height=\"20\" viewBox=\"0 0 20 20\" aria-hidden=\"true\" class=\"k", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<path", html, StringComparison.Ordinal);
        Assert.Contains(page.Warnings, static warning => warning.Contains("Fragile.Render threw ArgumentException", StringComparison.Ordinal) && warning.Contains("so the web draws it empty at its size", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "MEDIA-66")]
    public async Task ABlursBoundRadiusIsFollowedAsync()
    {
        const string Body = """<Border Width="20" Height="20" Background="Red"><Border.Effect><BlurEffect Radius="{Binding Blur}" /></Border.Effect></Border>""";
        var page = await fixture.PlansLikeAvaloniaAsync(Body, new Reader(15, 24, 4), new Reader(15, 24, 10));

        Assert.Contains("filter:blur(var(--aioros-blur));", page.Css, StringComparison.Ordinal);
        Assert.Matches("style=\"--aioros-blur:[0-9.]+px\"", EngineFixture.Body(page, new Reader(15, 24, 10)));
    }
}
