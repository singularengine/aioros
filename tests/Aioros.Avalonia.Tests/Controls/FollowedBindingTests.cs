using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>Bindings the lab apps found falling back to the engine, now followed by the plan for every model and drawn as Avalonia draws them.</summary>
public sealed class FollowedBindingTests(EngineFixture fixture)
{
    private static readonly Telemetry First = new();

    [Fact]
    [Trait("AC", "MEDIA-48")]
    public async Task GradientStopColorsFollowTheModelAsync()
    {
        const string Body = """
            <StackPanel Margin="10" Spacing="8" HorizontalAlignment="Left">
              <StackPanel.Resources><m:Hex x:Key="Hex" /></StackPanel.Resources>
              <ItemsControl ItemsSource="{Binding Readings}">
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="m:Probe">
                    <Border Width="120" Height="24" CornerRadius="6" Margin="0,0,0,4">
                      <Border.Background>
                        <LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,100%">
                          <GradientStop Offset="0" Color="{Binding From, Converter={StaticResource Hex}}" />
                          <GradientStop Offset="1" Color="{Binding To, Converter={StaticResource Hex}}" />
                        </LinearGradientBrush>
                      </Border.Background>
                    </Border>
                  </DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
              <Ellipse Width="90" Height="90" HorizontalAlignment="Left">
                <Ellipse.Fill>
                  <RadialGradientBrush>
                    <GradientStop Offset="0" Color="{Binding Accent, Converter={StaticResource Hex}, ConverterParameter=ee}" />
                    <GradientStop Offset="1" Color="{Binding Accent, Converter={StaticResource Hex}, ConverterParameter=00}" />
                  </RadialGradientBrush>
                </Ellipse.Fill>
              </Ellipse>
            </StackPanel>
            """;
        var planned = await FollowsAsync(Body, 200, 220);
        var faded = await fixture.CompileAsync("""<StackPanel><StackPanel.Resources><m:Hex x:Key="Hex" /></StackPanel.Resources><Border Width="40" Height="10"><Border.Background><LinearGradientBrush Opacity="0.5"><GradientStop Color="{Binding Accent, Converter={StaticResource Hex}}" /><GradientStop Offset="1" Color="White" /></LinearGradientBrush></Border.Background></Border></StackPanel>""", First);

        Assert.Contains("linear-gradient(", EngineFixture.Body(planned, Telemetry.Other), StringComparison.Ordinal);
        Assert.Contains("stop-color=\"rgba(34,85,238,", EngineFixture.Body(planned, Telemetry.Other), StringComparison.Ordinal);
        Assert.False(faded.Reusable);
        Assert.Contains("GradientStop.Color", faded.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-49")]
    public async Task GeometriesTheModelGivesFollowItAsync()
    {
        const string Body = """
            <StackPanel Margin="10" Spacing="6" Width="160" HorizontalAlignment="Left">
              <Polyline Points="{Binding Spark}" Stroke="Blue" StrokeThickness="2" HorizontalAlignment="Left" />
              <Polyline Points="{Binding Spark}" Stroke="Red" StrokeThickness="2" Height="34" Stretch="Fill" StrokeJoin="Round" />
              <Path Data="{Binding Glyph}" Stroke="Green" StrokeThickness="2" Width="22" Height="22" Stretch="Uniform" HorizontalAlignment="Left" />
              <Path Data="{Binding Glyph}" Fill="Orange" HorizontalAlignment="Left" />
              <ItemsControl ItemsSource="{Binding Readings}">
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="m:Probe">
                    <StackPanel Orientation="Horizontal" Spacing="4">
                      <StackPanel.Resources><m:Shape x:Key="Shape" /></StackPanel.Resources>
                      <Path Data="{Binding On, Converter={StaticResource Shape}}" Fill="Teal" Width="24" Height="24" Stretch="Uniform" />
                      <Path Data="{Binding Glyph}" Fill="Purple" />
                      <Polyline Points="{Binding Spark}" Stroke="Black" StrokeThickness="1" />
                    </StackPanel>
                  </DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
            </StackPanel>
            """;
        var planned = await FollowsAsync(Body, 200, 380);
        var gradient = await fixture.CompileAsync("""<Polyline Points="{Binding Spark}" Stroke="Blue"><Polyline.Fill><LinearGradientBrush><GradientStop Color="Red" /><GradientStop Offset="1" Color="Blue" /></LinearGradientBrush></Polyline.Fill></Polyline>""", First);

        Assert.Contains("<polyline points=\"0,0 10,30 60,5 80,25\"", EngineFixture.Body(planned, Telemetry.Other), StringComparison.Ordinal);
        Assert.False(gradient.Reusable);
        Assert.Contains("Polyline.Points is bound", gradient.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-50")]
    public async Task ShapesTheModelPlacesInACanvasFollowItAsync()
    {
        const string Body = """
            <Canvas Width="200" Height="100" Margin="10" HorizontalAlignment="Left" Background="#eeeeee">
              <Line StartPoint="0,0" EndPoint="0,80" Stroke="Red" StrokeThickness="2" StrokeDashArray="3,3" Canvas.Left="{Binding CursorX}" />
              <Polyline Points="{Binding Spark}" Stroke="Blue" StrokeThickness="2" />
              <TextBlock Text="T+60" Canvas.Left="4" Canvas.Top="84" FontSize="10" />
            </Canvas>
            """;
        var planned = await FollowsAsync(Body, 240, 140);
        var unplaced = await fixture.CompileAsync("""<StackPanel><Border Height="4" Background="Red" Canvas.Left="{Binding CursorX}" /></StackPanel>""", First);

        Assert.Contains("style=\"left:120px\"", EngineFixture.Body(planned, Telemetry.Other), StringComparison.Ordinal);
        Assert.False(unplaced.Reusable);
        Assert.Contains("Canvas.Left on a Border is bound", unplaced.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "MEDIA-51")]
    public async Task ShapesTheModelShowsInADrawingFollowItAsync()
    {
        const string Body = """
            <ItemsControl ItemsSource="{Binding Readings}" Margin="10">
              <ItemsControl.ItemTemplate>
                <DataTemplate x:DataType="m:Probe">
                  <Canvas Width="40" Height="24" HorizontalAlignment="Left">
                    <Path Fill="#ffc53d" Data="M2,2 L18,18 L2,18 Z" IsVisible="{Binding On}" />
                    <Path Fill="#3d7dff" Data="M2,2 L30,2 L30,22 Z" IsVisible="{Binding !On}" />
                    <Ellipse Width="6" Height="6" Fill="Black" Canvas.Left="32" />
                  </Canvas>
                </DataTemplate>
              </ItemsControl.ItemTemplate>
            </ItemsControl>
            """;
        var planned = await FollowsAsync(Body, 80, 110);

        Assert.Equal(3, Regex.Count(EngineFixture.Body(planned, Telemetry.Other), "fill=\"#ffc53d\"|fill=\"#3d7dff\""));
    }

    [Fact]
    [Trait("AC", "LAYOUT-108")]
    public async Task ThemeScopesSwitchedThroughAConverterFollowTheModelAsync()
    {
        const string Body = """
            <Panel>
            <Panel.Resources><m:LightSwitch x:Key="Switch" /></Panel.Resources>
            <ThemeVariantScope RequestedThemeVariant="{Binding IsLight, Converter={StaticResource Switch}}">
              <Border Background="{DynamicResource SystemControlBackgroundAltHighBrush}" Padding="12">
                <StackPanel Spacing="6">
                  <TextBlock Text="Mission" FontSize="18" />
                  <Button Content="Hold" />
                </StackPanel>
              </Border>
            </ThemeVariantScope>
            </Panel>
            """;
        var planned = await FollowsAsync(Body, 200, 120);
        var unlisted = await fixture.CompileAsync(
            Body.Replace("<m:LightSwitch x:Key=\"Switch\" />", "<m:DimSwitch x:Key=\"Switch\" />", StringComparison.Ordinal).Replace("{Binding IsLight,", "{Binding Accent,", StringComparison.Ordinal),
            First);

        Assert.Contains("color-scheme:light", planned.Css + EngineFixture.Body(planned, Telemetry.Other), StringComparison.Ordinal);
        Assert.False(unlisted.Reusable);
        Assert.Contains("not a bool or an enum", unlisted.Failure, StringComparison.Ordinal);
        Assert.Contains("cannot rebuild its converter", unlisted.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "BUTTONS-134")]
    public async Task ButtonsTheModelMakesUnfocusableLeaveTheTabOrderAsync()
    {
        const string Body = """
            <StackPanel Margin="10" Spacing="4">
              <Button Content="Shown" Focusable="{Binding Shown}" />
              <Button Content="Never" Focusable="False" />
              <Button Content="Always" />
              <ItemsControl ItemsSource="{Binding Readings}">
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="m:Probe"><Button Content="Cover" Focusable="{Binding On}" /></DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
            </StackPanel>
            """;
        var planned = await FollowsAsync(Body, 160, 220);

        Assert.Equal(2, Regex.Count(EngineFixture.Body(planned, First), "tabindex=\"-1\""));
        Assert.Equal(3, Regex.Count(EngineFixture.Body(planned, Telemetry.Other), "tabindex=\"-1\""));
    }

    [Fact]
    [Trait("AC", "RANGES-41")]
    public async Task BoundMaximumsFollowTheModelAsync()
    {
        const string Body = """<ProgressBar Margin="10" Width="200" HorizontalAlignment="Left" Minimum="0" Maximum="{Binding Duration}" Value="{Binding Position}" />""";
        var planned = await FollowsAsync(Body, 240, 40);
        var texted = await fixture.CompileAsync(Body.Replace("Value=", "ShowProgressText=\"True\" Value=", StringComparison.Ordinal), First);

        Assert.Contains("<progress max=\"80\" value=\"60\"", EngineFixture.Body(planned, Telemetry.Other), StringComparison.Ordinal);
        Assert.False(texted.Reusable);
        Assert.Contains("ProgressBar.Maximum", texted.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ITEMS-150")]
    public async Task ContainerStylesThatLayerItemsFollowTheModelAsync()
    {
        const string Body = """
            <ItemsControl ItemsSource="{Binding Readings}" Width="120" Height="60" Margin="10" HorizontalAlignment="Left">
              <ItemsControl.ItemsPanel><ItemsPanelTemplate><Canvas /></ItemsPanelTemplate></ItemsControl.ItemsPanel>
              <ItemsControl.Styles>
                <Style Selector="ContentPresenter" x:DataType="m:Probe">
                  <Setter Property="Canvas.Left" Value="{Binding Left}" />
                  <Setter Property="ZIndex" Value="{Binding Layer}" />
                  <Setter Property="Opacity" Value="{Binding Fade}" />
                  <Setter Property="IsHitTestVisible" Value="{Binding On}" />
                </Style>
              </ItemsControl.Styles>
              <ItemsControl.ItemTemplate>
                <DataTemplate x:DataType="m:Probe">
                  <Border Width="40" Height="40" Background="{Binding From}" />
                </DataTemplate>
              </ItemsControl.ItemTemplate>
            </ItemsControl>
            """;
        var planned = await FollowsAsync(Body, 160, 80);

        Assert.Contains("z-index:3", EngineFixture.Body(planned, Telemetry.Other), StringComparison.Ordinal);
        Assert.DoesNotContain("z-index:", planned.Css, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-553")]
    public async Task TransformGroupsTheModelMovesAreInlineStylesAsync()
    {
        const string Body = """
            <Border Width="40" Height="40" Margin="40" Background="Red" HorizontalAlignment="Left">
              <Border.RenderTransform>
                <TransformGroup>
                  <ScaleTransform ScaleX="{Binding Scale}" ScaleY="{Binding Scale}" />
                  <RotateTransform Angle="{Binding Angle}" />
                  <TranslateTransform X="10" />
                </TransformGroup>
              </Border.RenderTransform>
            </Border>
            """;
        var planned = await FollowsAsync(Body, 140, 120);

        Assert.Contains("transform:matrix(1,0,0,1,10,0) rotate(-35deg) scale(0.7,0.7)", EngineFixture.Body(planned, Telemetry.Other), StringComparison.Ordinal);
    }

    /// <summary>Checks that the page plans like Avalonia for two models and that its plan, given the second, draws what Avalonia draws for it.</summary>
    private async Task<CompiledPage> FollowsAsync(string body, int width, int height)
    {
        var planned = await fixture.PlansLikeAvaloniaAsync(body, First, Telemetry.Other);
        var desktop = await fixture.CaptureAsync(body, Telemetry.Other, width, height);
        var web = await BrowserLayout.ScreenshotAsync(planned, EngineFixture.Body(planned, Telemetry.Other), width, height);
        Assert.InRange(Pixels.Differing(desktop, web, width, height), 0, 0.03);
        return planned;
    }
}
