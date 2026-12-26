using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>Bindings and texts the lab's Strata, Patchwork, Docket, Waypoint, Conductor and Catalog found sending their pages to the engine or apart from Avalonia.</summary>
public sealed class SurveyPlanTests(EngineFixture fixture)
{
    private static readonly Survey First = new();

    [Fact]
    [Trait("AC", "MEDIA-270")]
    public async Task EllipsesTheModelPlacesFollowTheModelAsync()
    {
        const string Body = """
            <ItemsControl ItemsSource="{Binding Summits}" Width="120" Height="100" HorizontalAlignment="Left" VerticalAlignment="Top">
              <ItemsControl.ItemsPanel><ItemsPanelTemplate><Panel /></ItemsPanelTemplate></ItemsControl.ItemsPanel>
              <ItemsControl.ItemTemplate>
                <DataTemplate x:DataType="m:Summit">
                  <Path HorizontalAlignment="Left" VerticalAlignment="Top">
                    <Path.Fill>
                      <RadialGradientBrush>
                        <GradientStop Offset="0" Color="#cc2255ee" />
                        <GradientStop Offset="1" Color="#002255ee" />
                      </RadialGradientBrush>
                    </Path.Fill>
                    <Path.Data><EllipseGeometry Center="{Binding Center}" RadiusX="{Binding Spread}" RadiusY="{Binding Spread}" /></Path.Data>
                  </Path>
                </DataTemplate>
              </ItemsControl.ItemTemplate>
            </ItemsControl>
            """;
        var planned = await FollowsAsync(Body, 140, 110);
        var boxed = await fixture.CompileAsync(Body.Replace("Center=\"{Binding Center}\" RadiusX=\"{Binding Spread}\" RadiusY=\"{Binding Spread}\"", "Rect=\"{Binding Box}\"", StringComparison.Ordinal), First);

        Assert.Contains("<svg width=\"80\" height=\"80\" viewBox=\"0 0 80 80\"", EngineFixture.Body(planned, Survey.Other), StringComparison.Ordinal);
        Assert.Contains("<ellipse cx=\"50\" cy=\"50\" rx=\"30\" ry=\"30\"", EngineFixture.Body(planned, Survey.Other), StringComparison.Ordinal);
        Assert.False(boxed.Reusable);
        Assert.Contains("EllipseGeometry.Rect", boxed.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-272")]
    public async Task ConnectorsOverlaidInAPanelKeepTheirHeightAsync()
    {
        const string Body = """
            <Panel Width="180" Height="110" HorizontalAlignment="Left" VerticalAlignment="Top">
              <ItemsControl ItemsSource="{Binding Links}">
                <ItemsControl.ItemsPanel><ItemsPanelTemplate><Panel /></ItemsPanelTemplate></ItemsControl.ItemsPanel>
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="m:Link">
                    <Path Stroke="#2f6b52" StrokeThickness="4">
                      <Path.Data>
                        <PathGeometry>
                          <PathFigure StartPoint="{Binding From}" IsClosed="False">
                            <BezierSegment Point1="{Binding First}" Point2="{Binding Second}" Point3="{Binding To}" />
                          </PathFigure>
                        </PathGeometry>
                      </Path.Data>
                    </Path>
                  </DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
            </Panel>
            """;
        var planned = await FollowsAsync(Body, 200, 120);
        var arced = await fixture.CompileAsync(Body.Replace("<BezierSegment Point1=\"{Binding First}\" Point2=\"{Binding Second}\" Point3=\"{Binding To}\" />", "<ArcSegment Point=\"{Binding To}\" Size=\"40,40\" />", StringComparison.Ordinal), First);

        Assert.Contains("<path d=\"M20 80C60 80 60 20 100 20\"", EngineFixture.Body(planned, Survey.Other), StringComparison.Ordinal);
        Assert.False(arced.Reusable);
        Assert.Contains("PathFigure.StartPoint is bound, and the plan does not follow it", arced.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-271")]
    public async Task TransformsAConverterGivesFollowTheModelAsync()
    {
        const string Body = """
            <ItemsControl ItemsSource="{Binding Patches}" Margin="20" HorizontalAlignment="Left">
              <ItemsControl.Resources><m:Turns x:Key="Turns" /><m:ScaledTurns x:Key="Scaled" Step="2" /></ItemsControl.Resources>
              <ItemsControl.ItemsPanel><ItemsPanelTemplate><StackPanel Orientation="Horizontal" Spacing="20" /></ItemsPanelTemplate></ItemsControl.ItemsPanel>
              <ItemsControl.ItemTemplate>
                <DataTemplate x:DataType="m:Patch">
                  <Panel Width="40" Height="20" Background="#d33" RenderTransform="{Binding Turn, Converter={StaticResource Turns}}">
                    <Border Width="10" Height="20" HorizontalAlignment="Left" Background="#333" />
                  </Panel>
                </DataTemplate>
              </ItemsControl.ItemTemplate>
            </ItemsControl>
            """;
        var planned = await FollowsAsync(Body, 240, 80);
        var scaled = await fixture.CompileAsync(Body.Replace("StaticResource Turns}", "StaticResource Scaled}", StringComparison.Ordinal), First);

        Assert.Contains("transform:matrix(-1,0,0,-1,0,0)", EngineFixture.Body(planned, Survey.Other), StringComparison.Ordinal);
        Assert.False(scaled.Reusable);
        Assert.Contains("RenderTransform is bound through a converter (ScaledTurns)", scaled.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "LAYOUT-200")]
    public async Task ThemeScopesSwitchedFromATextFollowTheModelAsync()
    {
        const string Body = """
            <ThemeVariantScope RequestedThemeVariant="{Binding Theme, Converter={x:Static m:Schemes.Variant}}">
              <Border Background="{DynamicResource SystemControlBackgroundAltHighBrush}" Padding="12">
                <StackPanel Spacing="6">
                  <TextBlock Text="Docket" FontSize="18" />
                  <Button Content="Accept" />
                </StackPanel>
              </Border>
            </ThemeVariantScope>
            """;
        var planned = await FollowsAsync(Body, 200, 120);
        var dark = EngineFixture.Body(planned, First);

        Assert.Contains("color-scheme:light", planned.Css + EngineFixture.Body(planned, Survey.Other), StringComparison.Ordinal);
        Assert.DoesNotContain("color-scheme:light", dark, StringComparison.Ordinal);
        Assert.Throws<PlanMissException>(() => EngineFixture.Body(planned, new Survey { Theme = "sepia" }));
    }

    [Fact]
    [Trait("AC", "LAYOUT-201")]
    public async Task ViewboxesTheModelSizesFollowTheModelAsync()
    {
        const string Body = """
            <StackPanel Margin="10" Spacing="6" HorizontalAlignment="Left">
              <Viewbox Width="{Binding MapWidth}" Height="{Binding MapHeight}" Stretch="Uniform" HorizontalAlignment="Left">
                <Canvas Width="120" Height="80">
                  <Rectangle Width="120" Height="80" Fill="#2a5f7a" />
                  <Ellipse Width="16" Height="16" Fill="#ffc914" Canvas.Left="{Binding Marker}" Canvas.Top="30" />
                </Canvas>
              </Viewbox>
              <Viewbox Width="{Binding MapWidth}" Stretch="Uniform" HorizontalAlignment="Left">
                <Border Width="60" Height="20" Background="#e4572e" />
              </Viewbox>
            </StackPanel>
            """;
        var planned = await FollowsAsync(Body, 220, 260, Aioros.Targets.Ssr.Documents.FitScript.Bytes);

        Assert.Equal(2, Regex.Count(EngineFixture.Body(planned, Survey.Other), "width:180px"));
    }

    [Fact]
    [Trait("AC", "LAYOUT-203")]
    public async Task AViewboxFittedWhileItsCardTurnsKeepsItsLaidOutSizeAsync()
    {
        const string Body = """
            <Border Width="300" Height="160" Margin="10" Background="#f4efe6" HorizontalAlignment="Left" VerticalAlignment="Top">
              <StackPanel VerticalAlignment="Center" HorizontalAlignment="Center">
                <Viewbox StretchDirection="DownOnly">
                  <TextBlock FontSize="56" Foreground="#1f2a33" Text="{Binding Theme}" />
                </Viewbox>
              </StackPanel>
            </Border>
            """;
        var page = await fixture.CompileAsync(Body, First);
        var module = System.Text.Json.JsonSerializer.Serialize(System.Text.Encoding.UTF8.GetString(Aioros.Targets.Ssr.Documents.FitScript.Bytes.Span));
        var fitted = await BrowserLayout.EvaluateAsync(page, EngineFixture.Body(page, First), 320, 180, $$"""
            async () => {
              const box = document.querySelector('[data-aioros-fit]'), card = box.parentElement.parentElement;
              card.style.transform = 'rotateY(90deg)';
              const frames = () => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)));
              await import(URL.createObjectURL(new Blob([{{module}}], { type: 'text/javascript' })));
              await frames();
              card.style.transform = '';
              await frames();
              return Math.round(parseFloat(getComputedStyle(box).width)) + 'px ' + box.firstElementChild.style.transform + ' ' + Math.round(box.firstElementChild.getBoundingClientRect().width);
            }
            """);

        Assert.Matches("^(\\d+)px translate\\(0px, 0px\\) scale\\(1, 1\\) \\1$", fitted);
    }

    [Fact]
    [Trait("AC", "RANGES-170")]
    public async Task ProgressColorsTheModelGivesFollowTheModelAsync()
    {
        const string Body = """
            <ItemsControl ItemsSource="{Binding Legs}" Margin="10" Width="220" HorizontalAlignment="Left">
              <ItemsControl.ItemTemplate>
                <DataTemplate x:DataType="m:Leg">
                  <ProgressBar Value="{Binding Progress}" Maximum="100" Foreground="{Binding Color}" Margin="0,0,0,8" />
                </DataTemplate>
              </ItemsControl.ItemTemplate>
            </ItemsControl>
            """;
        var planned = await FollowsAsync(Body, 260, 80);
        var body = EngineFixture.Body(planned, Survey.Other);

        Assert.Single(Regex.Matches(body, "<progress[^>]* class=\"(pb[0-9a-f]+)").Select(match => match.Groups[1].Value).Distinct());
        Assert.Contains("--pf:#ffc914", body, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "RANGES-171")]
    public async Task ProgressColorsAConverterGivesFromTheModelFollowTheModelAsync()
    {
        const string Body = """
            <ItemsControl ItemsSource="{Binding Legs}" Margin="10" Width="220" HorizontalAlignment="Left">
              <ItemsControl.ItemTemplate>
                <DataTemplate x:DataType="m:Leg">
                  <ProgressBar Value="{Binding Progress}" Maximum="100" Foreground="{Binding Color, Converter={x:Static m:Paints.Brush}}" Margin="0,0,0,8" />
                </DataTemplate>
              </ItemsControl.ItemTemplate>
            </ItemsControl>
            """;
        var planned = await FollowsAsync(Body, 260, 80);
        var body = EngineFixture.Body(planned, Survey.Other);

        Assert.Single(Regex.Matches(body, "<progress[^>]* class=\"(pb[0-9a-f]+)").Select(match => match.Groups[1].Value).Distinct());
        Assert.Contains("--pf:#ffc914", body, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ITEMS-320")]
    public async Task ScrollingListsKeepTheirRowsAtTheirHeightAsync()
    {
        const string Body = """
            <DockPanel Width="300" Height="200" HorizontalAlignment="Left" VerticalAlignment="Top">
              <TextBlock DockPanel.Dock="Top" Text="Fleet" Margin="8" />
              <ListBox ItemsSource="{Binding Fleet}" Background="#111" Padding="8,0">
                <ListBox.ItemTemplate>
                  <DataTemplate x:DataType="m:Leg">
                    <Border Background="#2a5f7a" CornerRadius="6" Padding="10">
                      <Grid ColumnDefinitions="*,Auto">
                        <TextBlock Text="{Binding Color}" Foreground="White" />
                        <TextBlock Grid.Column="1" Text="{Binding Progress}" Foreground="White" />
                      </Grid>
                    </Border>
                  </DataTemplate>
                </ListBox.ItemTemplate>
              </ListBox>
            </DockPanel>
            """;
        var planned = await FollowsAsync(Body, 320, 220);

        Assert.Contains("Ship 39", EngineFixture.Body(planned, Survey.Other), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "TEXT-190")]
    public async Task PlainTextIsNotSelectableAsync()
    {
        const string Body = """
            <StackPanel Margin="10" Spacing="8" Width="300" HorizontalAlignment="Left">
              <TextBlock Text="Plain words" />
              <SelectableTextBlock Text="Copy me" HorizontalAlignment="Left" />
              <TextBox Text="typed" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var selected = await BrowserLayout.ClockedAsync(page, 400, 200, [], async tab =>
        {
            await tab.Mouse.ClickAsync(390, 190);
            await tab.Keyboard.PressAsync("Control+A");
            var whole = await tab.EvaluateAsync<string>("() => getSelection().toString()");
            var copy = await tab.GetByText("Copy me").BoundingBoxAsync();
            await tab.Mouse.MoveAsync(copy!.X + 1, copy.Y + copy.Height / 2);
            await tab.Mouse.DownAsync();
            await tab.Mouse.MoveAsync(copy.X + copy.Width - 1, copy.Y + copy.Height / 2, new() { Steps = 4 });
            await tab.Mouse.UpAsync();
            var copied = await tab.EvaluateAsync<string>("() => getSelection().toString()");
            await tab.ClickAsync("input");
            await tab.Keyboard.PressAsync("Control+A");
            var field = await tab.EvaluateAsync<string>("() => { const box = document.querySelector('input'); return box.value.slice(box.selectionStart, box.selectionEnd) }");
            return (whole, copied, field);
        });

        Assert.DoesNotContain("Plain words", selected.whole, StringComparison.Ordinal);
        Assert.Contains("Copy me", selected.copied, StringComparison.Ordinal);
        Assert.Equal("typed", selected.field);
    }

    /// <summary>Checks that the page plans like Avalonia for two models and that its plan, given the second, draws what Avalonia draws for it.</summary>
    private async Task<CompiledPage> FollowsAsync(string body, int width, int height, params ReadOnlyMemory<byte>[] modules)
    {
        var planned = await fixture.PlansLikeAvaloniaAsync(body, First, Survey.Other);
        var desktop = await fixture.CaptureAsync(body, Survey.Other, width, height);
        var web = await BrowserLayout.ScriptedScreenshotAsync(planned, EngineFixture.Body(planned, Survey.Other), width, height, modules);
        Assert.InRange(Pixels.Differing(desktop, web, width, height), 0, 0.03);
        return planned;
    }
}
