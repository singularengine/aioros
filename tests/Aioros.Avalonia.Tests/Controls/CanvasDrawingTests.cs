using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>Drawings the lab apps make of the model's shapes in canvases, planned and drawn as Avalonia draws them.</summary>
public sealed class CanvasDrawingTests(EngineFixture fixture)
{
    private static readonly Studio First = new();

    [Fact]
    [Trait("AC", "ENGINE-556")]
    public async Task TypedTemplatesHoldingListsOfTheirOwnTemplatesAreLearnedOnceAsync()
    {
        const string Body = """
            <Panel Margin="10" Width="120" Height="60" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Panel.DataTemplates>
                <DataTemplate DataType="m:Layer">
                  <Panel>
                    <ItemsControl ItemsSource="{Binding Faces}">
                      <ItemsControl.ItemsPanel><ItemsPanelTemplate><Canvas /></ItemsPanelTemplate></ItemsControl.ItemsPanel>
                      <ItemsControl.ItemTemplate>
                        <DataTemplate x:DataType="m:Face">
                          <Polyline Points="{Binding Points}" Stroke="Black" StrokeThickness="2" />
                        </DataTemplate>
                      </ItemsControl.ItemTemplate>
                    </ItemsControl>
                  </Panel>
                </DataTemplate>
              </Panel.DataTemplates>
              <ContentControl Content="{Binding Front}" />
            </Panel>
            """;
        var planned = await FollowsAsync(Body, 160, 80);

        Assert.Contains("<polyline points=\"10,10 60,10 30,50\"", EngineFixture.Body(planned, Studio.Other), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-53")]
    public async Task PaintsTheModelGivesShapesDrawnAsSvgFollowItAsync()
    {
        const string Body = """
            <StackPanel Margin="10" Spacing="6" HorizontalAlignment="Left">
              <StackPanel.Resources><m:HexBrush x:Key="Brush" /></StackPanel.Resources>
              <ItemsControl ItemsSource="{Binding Faces}" Width="110" Height="50" HorizontalAlignment="Left">
                <ItemsControl.ItemsPanel><ItemsPanelTemplate><Canvas /></ItemsPanelTemplate></ItemsControl.ItemsPanel>
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="m:Face">
                    <Polygon Points="{Binding Points}" Fill="{Binding Fill}" Stroke="{Binding Fill}" StrokeThickness="2" />
                  </DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
              <Canvas Width="110" Height="40" HorizontalAlignment="Left">
                <Polygon Points="0,0 40,0 20,30" Fill="{Binding Accent, Converter={StaticResource Brush}}" />
                <Ellipse Canvas.Left="60" Width="30" Height="30" Fill="{Binding Accent, Converter={StaticResource Brush}}" />
              </Canvas>
              <Ellipse Width="20" Height="20" HorizontalAlignment="Left" Fill="{Binding Accent, Converter={StaticResource Brush}}" />
            </StackPanel>
            """;
        var planned = await FollowsAsync(Body, 160, 160);

        Assert.Contains("fill=\"#00aa00\" stroke=\"#00aa00\"", EngineFixture.Body(planned, Studio.Other), StringComparison.Ordinal);
        Assert.Contains("fill=\"#2255ee\"", EngineFixture.Body(planned, Studio.Other), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ITEMS-153")]
    public async Task ListBoxPanelsLayItemsOutAsAvaloniaDoesAsync()
    {
        const string Body = """
            <StackPanel Margin="10" Spacing="8" Width="220" HorizontalAlignment="Left" VerticalAlignment="Top">
              <ListBox ItemsSource="{Binding Faces}">
                <ListBox.ItemsPanel><ItemsPanelTemplate><UniformGrid Columns="2" /></ItemsPanelTemplate></ListBox.ItemsPanel>
                <ListBox.ItemTemplate><DataTemplate x:DataType="m:Face"><Border Height="20" Background="{Binding Fill}" /></DataTemplate></ListBox.ItemTemplate>
              </ListBox>
              <ListBox ItemsSource="{Binding Faces}">
                <ListBox.ItemsPanel><ItemsPanelTemplate><WrapPanel ItemSpacing="6" LineSpacing="4" /></ItemsPanelTemplate></ListBox.ItemsPanel>
                <ListBox.ItemTemplate><DataTemplate x:DataType="m:Face"><Border Width="60" Height="20" Background="{Binding Fill}" /></DataTemplate></ListBox.ItemTemplate>
              </ListBox>
            </StackPanel>
            """;
        var planned = await FollowsAsync(Body, 240, 260);

        Assert.Contains("grid-template-columns:repeat(2,minmax(0,1fr))", planned.Css, StringComparison.Ordinal);
        Assert.Contains("flex-wrap:wrap;align-content:flex-start;column-gap:6px;row-gap:4px;", planned.Css, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ITEMS-154")]
    public async Task LooksAnItemsStateGivesItsContentAreRulesOfThatStateAsync()
    {
        const string Body = """
            <StackPanel Margin="10" Width="200" HorizontalAlignment="Left" VerticalAlignment="Top">
              <StackPanel.Styles>
                <Style Selector="Ellipse.ring"><Setter Property="Width" Value="30" /><Setter Property="Height" Value="30" /><Setter Property="StrokeThickness" Value="2" /><Setter Property="Stroke" Value="Transparent" /></Style>
                <Style Selector="ListBoxItem:selected Ellipse.ring"><Setter Property="Stroke" Value="#FF6A3D" /></Style>
                <Style Selector="ListBoxItem:pointerover Ellipse.ring"><Setter Property="Stroke" Value="#55AAAAAA" /></Style>
              </StackPanel.Styles>
              <ListBox ItemsSource="{Binding Faces}" SelectedIndex="1">
                <ListBox.ItemTemplate>
                  <DataTemplate x:DataType="m:Face"><Panel><Ellipse Classes="ring" /><Ellipse Width="20" Height="20" Fill="{Binding Fill}" /></Panel></DataTemplate>
                </ListBox.ItemTemplate>
              </ListBox>
            </StackPanel>
            """;
        var planned = await FollowsAsync(Body, 220, 160);

        Assert.Matches("label:has\\(>input:checked\\) \\.d[0-9a-f]+\\{border:2px solid #ff6a3d!important;\\}", planned.Css);
        Assert.Matches("label:hover \\.d[0-9a-f]+\\{border:2px solid rgba", planned.Css);
    }

    [Fact]
    [Trait("AC", "MEDIA-54")]
    public async Task EffectsOnShapesACanvasDrawsAreSvgFiltersAsync()
    {
        const string Body = """
            <Canvas Width="200" Height="140" Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top" Background="White">
              <Polygon Canvas.Left="20" Canvas.Top="30" Points="{Binding Shadow}" Fill="Black" Opacity="0.7">
                <Polygon.Effect><BlurEffect Radius="26" /></Polygon.Effect>
              </Polygon>
              <Rectangle Canvas.Left="120" Canvas.Top="20" Width="40" Height="30" Fill="#3366ff">
                <Rectangle.Effect><DropShadowEffect OffsetX="4" OffsetY="6" BlurRadius="8" Color="Black" Opacity="0.6" /></Rectangle.Effect>
              </Rectangle>
              <Ellipse Canvas.Left="130" Canvas.Top="90" Width="30" Height="30" Fill="Orange" />
            </Canvas>
            """;
        var planned = await FollowsAsync(Body, 240, 180);
        var html = EngineFixture.Body(planned, Studio.Other);

        Assert.Contains("<feGaussianBlur stdDeviation=\"8.006\"/>", html, StringComparison.Ordinal);
        Assert.Contains("<feDropShadow dx=\"4\" dy=\"6\"", html, StringComparison.Ordinal);
        Assert.Equal(2, html.Split(" filter=\"url(#vf").Length - 1);
    }

    [Fact]
    [Trait("AC", "MEDIA-285")]
    public async Task AHiddenShapesEffectIsDefinedInItsDrawingAsThePlanDefinesItAsync()
    {
        const string Body = """
            <Canvas Width="200" Height="140" Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Rectangle Canvas.Left="10" Canvas.Top="10" Width="40" Height="30" Fill="#3366ff" />
              <Path Data="M60,100 C100,100 100,20 180,20" Stroke="#22d3ee" StrokeThickness="3" IsVisible="{Binding Show}">
                <Path.Effect><DropShadowEffect OffsetX="0" OffsetY="0" BlurRadius="10" Color="#22d3ee" Opacity="0.9" /></Path.Effect>
              </Path>
            </Canvas>
            """;
        var shown = await fixture.PlansLikeAvaloniaAsync(Body, new Secret(true), new Secret(false));
        var hidden = await fixture.PlansLikeAvaloniaAsync(Body, new Secret(false), new Secret(true));
        var (on, off) = (EngineFixture.Body(shown, new Secret(true)), EngineFixture.Body(shown, new Secret(false)));

        Assert.Equal(off, EngineFixture.Body(hidden, new Secret(false)));
        Assert.All([on, off], static html => Assert.Contains("<feDropShadow dx=\"0\" dy=\"0\"", html, StringComparison.Ordinal));
        Assert.Contains(" filter=\"url(#vf", on, StringComparison.Ordinal);
        Assert.DoesNotContain("<path", off, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-55")]
    public async Task AShrinkingViewboxInACenteredStackKeepsItsChildsSizeAsync()
    {
        const string Body = """
            <StackPanel HorizontalAlignment="Center" Spacing="8" Margin="0,10">
              <Viewbox StretchDirection="DownOnly"><TextBlock Text="Design in motion." FontSize="48" FontWeight="Bold" Foreground="#7B5CFF" /></Viewbox>
              <TextBlock Text="The motion canvas." FontSize="14" HorizontalAlignment="Center" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var web = await BrowserLayout.ScreenshotAsync(page, 600, 120);
        var desktop = await fixture.CaptureAsync(Body, null, 600, 120);
        var narrow = await BrowserLayout.EvaluateAsync(page, 300, 120, "() => String(Math.round(document.querySelector('svg').getBoundingClientRect().width))");

        Assert.InRange(Pixels.Differing(desktop, web, 600, 120), 0, 0.03);
        Assert.Equal("300", narrow);
    }

    /// <summary>Checks that the page plans like Avalonia for two models and that its plan, given the second, draws what Avalonia draws for it.</summary>
    [Fact]
    [Trait("AC", "MEDIA-56")]
    public async Task GradientsTheModelGivesShapesInAListFollowItInTheShapesBoxAsync()
    {
        const string Body = """
            <StackPanel Margin="10" Spacing="6" HorizontalAlignment="Left">
              <ItemsControl ItemsSource="{Binding Facets}" Width="120" Height="60" HorizontalAlignment="Left">
                <ItemsControl.ItemsPanel><ItemsPanelTemplate><Canvas /></ItemsPanelTemplate></ItemsControl.ItemsPanel>
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="m:Facet"><Polygon Points="{Binding Points}" Fill="{Binding Paint}" /></DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
              <Polygon Points="{Binding Lid}" HorizontalAlignment="Left"><Polygon.Fill><LinearGradientBrush EndPoint="0%,100%"><GradientStop Color="Gold" /><GradientStop Offset="1" Color="Purple" /></LinearGradientBrush></Polygon.Fill></Polygon>
            </StackPanel>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, new Turntable(), Turntable.Other);
        var desktop = await fixture.CaptureAsync(Body, Turntable.Other, 160, 140);
        var web = await BrowserLayout.ScreenshotAsync(planned, EngineFixture.Body(planned, Turntable.Other), 160, 140);
        var striped = EngineFixture.Body(planned, new Turntable());
        var angled = await fixture.CompileAsync(Body, Turntable.Angled);
        var stripedDesktop = await fixture.CaptureAsync(Body, new Turntable(), 160, 140);
        var stripedWeb = await BrowserLayout.ScreenshotAsync(planned, striped, 160, 140);

        Assert.InRange(Pixels.Differing(desktop, web, 160, 140), 0, 0.03);
        Assert.InRange(Pixels.Differing(stripedDesktop, stripedWeb, 160, 140), 0, 0.03);
        Assert.Matches("fill=\"url\\(#vb[0-9a-f]+\\)\"[^>]*/><defs><linearGradient id=\"vb[0-9a-f]+\" gradientUnits=\"userSpaceOnUse\" x1=\"0\" y1=\"0\" x2=\"6\" y2=\"6\" spreadMethod=\"repeat\">", striped);
        Assert.Contains("fill=\"#000080\"", striped, StringComparison.Ordinal);
        Assert.Contains("<radialGradient", EngineFixture.Body(planned, Turntable.Other), StringComparison.Ordinal);
        Assert.False(angled.Reusable);
        Assert.Equal("the compiled plan does not reproduce the Avalonia render: a shape's fill the model gives as a brush whose SVG paint depends on the shape's geometry: a gradient at an angle across a box the shape's drawing is stretched over, a stroke's gradient in it, a transform, an image or a conic gradient", angled.Failure);
    }

    private async Task<CompiledPage> FollowsAsync(string body, int width, int height)
    {
        var planned = await fixture.PlansLikeAvaloniaAsync(body, First, Studio.Other);
        var desktop = await fixture.CaptureAsync(body, Studio.Other, width, height);
        var web = await BrowserLayout.ScreenshotAsync(planned, EngineFixture.Body(planned, Studio.Other), width, height);
        Assert.InRange(Pixels.Differing(desktop, web, width, height), 0, 0.03);
        return planned;
    }
}
