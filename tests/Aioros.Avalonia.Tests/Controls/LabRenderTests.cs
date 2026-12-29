using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Controls;

public sealed partial class LabRenderTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "BUTTONS-208")]
    public async Task APanelAButtonCentersIsCenteredAsAvaloniaCentersItAsync()
    {
        var html = await LaidOutAsync("""
            <StackPanel>
              <StackPanel.Styles><Style Selector="Button.round"><Setter Property="Width" Value="44" /><Setter Property="Height" Value="44" /><Setter Property="Padding" Value="0" /><Setter Property="HorizontalContentAlignment" Value="Center" /><Setter Property="VerticalContentAlignment" Value="Center" /></Style></StackPanel.Styles>
              <Button Classes="round"><Grid><Path Stroke="Black" Data="M9,3 A7,7 0 1 0 16,10 M9,0 L9,6 L5,3 Z" /></Grid></Button>
              <Button Classes="round" Tag="direct"><Path Stroke="Black" Data="M9,3 A7,7 0 1 0 16,10 M9,0 L9,6 L5,3 Z" /></Button>
            </StackPanel>
            """);
        var buttons = Regex.Matches(html, "<button [^>]*class=\"[^\"]* (k[0-9a-f]{8})\"").Select(match => Rule(html, match.Groups[1].Value)).ToArray();

        Assert.Contains("display:grid;justify-items:safe center;align-items:safe center;", buttons[0], StringComparison.Ordinal);
        Assert.DoesNotContain("display:grid", buttons[1], StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-127")]
    public async Task AnUnsizedDashedEllipseIsDrawnWithItsMarchingDashesAsync()
    {
        var html = await LaidOutAsync("""
            <StackPanel>
              <StackPanel.Styles>
                <Style Selector="Ellipse.orbit">
                  <Setter Property="Stroke" Value="#3A7C88" /><Setter Property="StrokeThickness" Value="2" /><Setter Property="StrokeDashArray" Value="0.5,6" /><Setter Property="StrokeLineCap" Value="Round" />
                  <Style.Animations>
                    <Animation Duration="0:0:9" IterationCount="Infinite">
                      <KeyFrame Cue="0%"><Setter Property="StrokeDashOffset" Value="0" /></KeyFrame>
                      <KeyFrame Cue="100%"><Setter Property="StrokeDashOffset" Value="65" /></KeyFrame>
                    </Animation>
                  </Style.Animations>
                </Style>
              </StackPanel.Styles>
              <Grid Width="240" Height="240"><Ellipse Classes="orbit" /></Grid>
            </StackPanel>
            """);
        var svg = Regex.Match(html, "<svg width=\"240\" height=\"240\"[^>]*class=\"eb (k[0-9a-f]{8})\"><ellipse cx=\"120\" cy=\"120\" rx=\"119\" ry=\"119\"[^>]* stroke-dasharray=\"1 12\"");

        Assert.True(svg.Success, html);
        Assert.Matches("animation:(a[0-9a-f]{8}) 9000ms", Rule(html, svg.Groups[1].Value));
        Assert.Contains("{0%{stroke-dashoffset:0px;}100%{stroke-dashoffset:130px;}}", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-128")]
    public async Task ARectangleAsThinAsItsStrokeIsDrawnAsItsLineAsync()
    {
        var html = await LaidOutAsync("""<StackPanel><Rectangle Width="18" Height="3" Stroke="Red" StrokeThickness="3" StrokeDashArray="1.2,0.8" /></StackPanel>""");

        Assert.Contains("<path d=\"M1.5 1.5H16.5V1.5H1.5Z\" fill=\"none\" stroke=\"#ff0000\" stroke-width=\"3\" stroke-dasharray=\"3.6 2.4\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<rect", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-129")]
    public async Task AGradientAConverterGivesIsTheBoundBackgroundAsync()
    {
        var html = await LaidOutAsync("""
            <ItemsControl ItemsSource="{Binding Tiles}">
              <ItemsControl.ItemTemplate><DataTemplate x:DataType="m:LabTile"><Border Width="40" Height="40" Background="{Binding Converter={x:Static m:LabArt.Tile}}"><TextBlock Text="{Binding Name}" /></Border></DataTemplate></ItemsControl.ItemTemplate>
            </ItemsControl>
            """, await ChartAsync());

        Assert.Contains("style=\"background:linear-gradient(135deg,#ff0000 0%,#0000ff 100%)\"><div class=\"k", html, StringComparison.Ordinal);
        Assert.Contains("style=\"background:linear-gradient(135deg,#ff0000 0%,#008000 100%)\"><div class=\"k", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-130")]
    public async Task ABorderThatClipsToItsBoundsClipsItsShadowAsync()
    {
        var html = await LaidOutAsync("""
            <StackPanel>
              <Border Width="100" Height="100" CornerRadius="24" ClipToBounds="True" BoxShadow="0 24 60 -10 #80000000" Background="Red" />
              <Border Width="100" Height="100" CornerRadius="24" BoxShadow="0 24 60 -10 #80000000" Background="Blue" />
            </StackPanel>
            """);
        var borders = Regex.Matches(html, "<div class=\"c (k[0-9a-f]{8})\"></div>").Select(match => Rule(html, match.Groups[1].Value)).ToArray();

        Assert.Contains("overflow:hidden;clip-path:inset(0 round 24px 24px 24px 24px);", borders[0], StringComparison.Ordinal);
        Assert.DoesNotContain("clip-path", borders[1], StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-131")]
    public async Task AnImageSampledWithoutInterpolationIsPixelatedAsync()
    {
        var html = await LaidOutAsync("""
            <StackPanel>
              <Border RenderOptions.BitmapInterpolationMode="None"><Image Width="216" Height="216" Source="avares://Aioros.Avalonia.Tests/Assets/dot.png" /></Border>
              <Image Width="216" Height="216" Source="avares://Aioros.Avalonia.Tests/Assets/dot.png" />
            </StackPanel>
            """);
        var images = Regex.Matches(html, "<img [^>]*class=\"[^\"]*(k[0-9a-f]{8})\"").Select(match => Rule(html, match.Groups[1].Value)).ToArray();

        Assert.Contains("image-rendering:pixelated;", images[0], StringComparison.Ordinal);
        Assert.DoesNotContain("image-rendering", images[1], StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-132")]
    public async Task AViewboxTakesTheSizeItsModelBindsAsync()
    {
        var html = await LaidOutAsync("""
            <StackPanel>
              <Viewbox Width="{Binding MapWidth}" Height="{Binding MapHeight}" Stretch="Uniform"><Canvas Width="1200" Height="800"><Rectangle Width="1200" Height="800" Fill="Blue" /></Canvas></Viewbox>
            </StackPanel>
            """, await ChartAsync());

        Assert.Matches("<svg viewBox=\"0 0 1200 800\" preserveAspectRatio=\"xMidYMid meet\" class=\"k[0-9a-f]{8}\" style=\"height:200px;width:300px\">", html);
    }

    [Fact]
    [Trait("AC", "MEDIA-133")]
    public async Task ConnectorsBoundToTheBoundsOfOtherControlsAreDrawnAsync()
    {
        var html = await LaidOutAsync("""
            <Grid Width="400" Height="300">
              <Canvas>
                <Polyline Stroke="Black" StrokeThickness="2">
                  <Polyline.Points>
                    <MultiBinding Converter="{x:Static m:LabElbow.Elbow}">
                      <Binding Path="#Parent.Bounds" />
                      <Binding Path="#Child.Bounds" />
                    </MultiBinding>
                  </Polyline.Points>
                </Polyline>
              </Canvas>
              <Border Name="Parent" Width="80" Height="40" Background="Red" HorizontalAlignment="Left" VerticalAlignment="Top" Margin="20" />
              <Border Name="Child" Width="80" Height="40" Background="Blue" HorizontalAlignment="Right" VerticalAlignment="Bottom" Margin="20" />
            </Grid>
            """, await ChartAsync());

        Assert.Contains("<svg width=\"400\" height=\"300\"", html, StringComparison.Ordinal);
        Assert.Contains("<polyline points=\"60,60 60,150 340,150 340,240\" fill=\"none\" stroke=\"#000000\" stroke-width=\"2\"", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-134")]
    public async Task AGeometrysOwnTransformIsAppliedOnceAsync()
    {
        var html = await LaidOutAsync("""<Panel Width="1000" Height="600"><Path Stroke="Green" StrokeThickness="2" Data="{Binding Shape}" /></Panel>""", await ChartAsync());

        Assert.Contains("<path d=\"M100 100L900 500\"", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-135")]
    public async Task AnUnstretchedPathInAPanelIsDrawnAtItsOwnCoordinatesAsync()
    {
        var html = await LaidOutAsync("""
            <Panel Width="960" Height="600">
              <ItemsControl ItemsSource="{Binding Peaks}">
                <ItemsControl.ItemsPanel><ItemsPanelTemplate><Panel /></ItemsPanelTemplate></ItemsControl.ItemsPanel>
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="m:LabPeak">
                    <Path Fill="Red"><Path.Data><EllipseGeometry Center="{Binding Center}" RadiusX="{Binding Spread}" RadiusY="{Binding Spread}" /></Path.Data></Path>
                  </DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
            </Panel>
            """, await ChartAsync());
        var svg = Regex.Match(html, "<svg [^>]*class=\"eb (k[0-9a-f]{8})\"");

        Assert.True(svg.Success, html);
        Assert.Contains("flex:0 0 auto;", Rule(html, svg.Groups[1].Value), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-136")]
    public async Task APathOfItsOwnSizeViewsItsOwnBoxAsync()
    {
        var html = await LaidOutAsync("""<StackPanel><Path Width="24" Height="24" Stroke="Blue" StrokeThickness="2" Data="M2,3 L20,21" /></StackPanel>""");

        Assert.Contains("<svg width=\"24\" height=\"24\" viewBox=\"0 0 24 24\" overflow=\"visible\"", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "LAYOUT-190")]
    public async Task AListItemClipsItsContentAsFluentsDoesAsync()
    {
        var html = await LaidOutAsync("""<ListBox><ListBoxItem><Border Width="50" Height="20" BoxShadow="0 0 20 4 Red" Background="Blue" /></ListBoxItem></ListBox>""");
        var item = Regex.Match(html, "<label class=\"(it[0-9a-f]{8}) (k[0-9a-f]{8})\"");

        Assert.True(item.Success, html);
        Assert.Contains("overflow:hidden", Rule(html, item.Groups[1].Value) + Rule(html, item.Groups[2].Value), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "LAYOUT-191")]
    public async Task ATextWithAMaximumWidthInARowStaysAtItsStartAsync()
    {
        var html = await LaidOutAsync("""
            <StackPanel>
              <StackPanel Orientation="Horizontal" Spacing="8"><TextBlock Text="Relay" MaxWidth="300" TextTrimming="CharacterEllipsis" /><Border Width="14" Height="14" Background="Red" /></StackPanel>
              <TextBlock Text="Centred" MaxWidth="300" />
            </StackPanel>
            """);
        var texts = Regex.Matches(html, "<div class=\"(k[0-9a-f]{8})\">(Relay|Centred)</div>").Select(match => Rule(html, match.Groups[1].Value)).ToArray();

        Assert.DoesNotContain("margin:0px auto", texts[0], StringComparison.Ordinal);
        Assert.Contains("max-width:300px", texts[0], StringComparison.Ordinal);
        Assert.Contains("margin:0px auto 0px auto;", texts[1], StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "BUTTONS-209")]
    public async Task AComboBoxPlaceholderIsFadedAsFluentFadesItAsync()
    {
        var html = await LaidOutAsync("""<StackPanel><ComboBox PlaceholderText="Bread and grains" Width="200"><ComboBoxItem Content="A" /></ComboBox></StackPanel>""");

        var select = Regex.Match(html, "<select [^>]*class=\"[^\"]*(sp[0-9a-f]{8})");

        Assert.True(select.Success, html);
        Assert.Contains($".{select.Groups[1].Value}:has(>option[value=\"\"]:checked){{color:rgba(0,0,0,0.498)}}", html, StringComparison.Ordinal);
    }

    private async Task<LabChart> ChartAsync() => await fixture.Engine.DispatchAsync(static () => new LabChart(), TestContext.Current.CancellationToken);

    private static string Rule(string html, string name) => Regex.Match(html, $"\\.{name}\\{{[^}}]*\\}}").Value;

    private async Task<string> LaidOutAsync(string body, object? model = null)
    {
        var page = await fixture.CompileAsync(body, model);
        return page.Css + "\n" + await fixture.Engine.DispatchAsync(() => model is null ? EngineFixture.Body(page) : EngineFixture.Body(page, model), TestContext.Current.CancellationToken);
    }
}
