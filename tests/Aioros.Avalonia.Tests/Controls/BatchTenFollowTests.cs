using Aioros.Avalonia.Tests.Hosting;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>What the review of the lab's control batch 10 sent back: Chisel's splitter, transform and stone shapes.</summary>
public sealed class BatchTenFollowTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "LAYOUT-250")]
    public async Task ASeparatorBesideAFixedTrackPostsThatTracksWidthAsync()
    {
        foreach (var (columns, shown, posted, tracks) in new[] { ("340,6,*", "340", "420", "420px 6px s"), ("*,6,360", "360", "300", "s 6px 300px") })
        {
            var body = $"""
                <Grid Width="806" Height="60" HorizontalAlignment="Left" ColumnDefinitions="{columns}">
                  <TextBlock Text="a" />
                  <m:SyncedSplitter Grid.Column="1" ResizeDirection="Columns" />
                  <TextBlock Grid.Column="2" Text="b" />
                </Grid>
                """;
            var html = await fixture.OrdinalHtmlAsync(body, new Models.Splitting());
            var moved = new Models.Splitting();
            var answer = await fixture.PostInOrderAsync(body, moved, ("f0", posted));
            var still = new Models.Splitting();
            await fixture.PostInOrderAsync(body, still, ("f0", shown));

            Assert.Matches($"<div role=\"separator\"[^>]*><input type=\"hidden\" name=\"f0\" value=\"{shown}\"></div>", html);
            Assert.Equal((double.Parse(posted, System.Globalization.CultureInfo.InvariantCulture), 1), (moved.Fixed, moved.Completed));
            Assert.Contains($"data-aioros-tracks=\"{tracks}\"", EngineFixture.Body(answer.Page!, moved), StringComparison.Ordinal);
            Assert.Equal(0, still.Completed);
        }
    }

    [Fact]
    [Trait("AC", "LAYOUT-251")]
    public async Task ALayoutTransformPlacesItsChildAsAvaloniaArrangesItInALargerSlotAsync()
    {
        const string Body = """
            <StackPanel Background="White">
              <Grid Width="400" Height="160" HorizontalAlignment="Left">
                <LayoutTransformControl>
                  <LayoutTransformControl.LayoutTransform><ScaleTransform ScaleX="1.5" ScaleY="1.5" /></LayoutTransformControl.LayoutTransform>
                  <Border Width="100" Height="50" Background="Navy" />
                </LayoutTransformControl>
              </Grid>
              <Grid Width="400" Height="160" HorizontalAlignment="Left">
                <LayoutTransformControl>
                  <LayoutTransformControl.LayoutTransform><ScaleTransform ScaleX="1.5" ScaleY="1.5" /></LayoutTransformControl.LayoutTransform>
                  <Border Width="100" Height="50" Background="Red" HorizontalAlignment="Right" VerticalAlignment="Bottom" />
                </LayoutTransformControl>
              </Grid>
              <Grid Width="400" Height="160" HorizontalAlignment="Left">
                <LayoutTransformControl>
                  <LayoutTransformControl.LayoutTransform><ScaleTransform ScaleX="2" ScaleY="0.5" /></LayoutTransformControl.LayoutTransform>
                  <Border Margin="10" Background="Green" />
                </LayoutTransformControl>
              </Grid>
            </StackPanel>
            """;
        const string Rotated = """
            <Grid Width="400" Height="160" HorizontalAlignment="Left">
              <LayoutTransformControl>
                <LayoutTransformControl.LayoutTransform><RotateTransform Angle="90" /></LayoutTransformControl.LayoutTransform>
                <Border Width="120" Height="40" Background="Green" />
              </LayoutTransformControl>
            </Grid>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = await fixture.CaptureAsync(Body, null, 400, 480);
        var web = await BrowserLayout.ScreenshotAsync(page, 400, 480);
        var rotated = await fixture.CompileAsync(Rotated);

        Assert.InRange(Pixels.Differing(desktop, web, 400, 480), 0, 0.01);
        Assert.Empty(page.Warnings);
        Assert.Contains(rotated.Warnings, static warning => warning.Contains("rotates or skews its child and stretches in its slot", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "MEDIA-284")]
    public async Task ARoundedRectanglePaintedAsSvgFollowsTheSizeAStyleGivesItAsync()
    {
        const string Styles = """
            <Border.Styles>
              <Style Selector="Rectangle.s"><Setter Property="Width" Value="120" /><Setter Property="Height" Value="130" /><Setter Property="VerticalAlignment" Value="Top" /><Setter Property="HorizontalAlignment" Value="Left" /></Style>
              <ContainerQuery Name="card" Query="max-width:500">
                <Style Selector="Rectangle.s"><Setter Property="Width" Value="70" /><Setter Property="Height" Value="80" /></Style>
              </ContainerQuery>
            </Border.Styles>
            """;
        const string Body = $"""
            <Border Container.Name="card" Container.Sizing="Width">
              {Styles}
              <StackPanel Orientation="Horizontal" Spacing="10" Margin="10">
                <Rectangle Classes="s" RadiusX="14" RadiusY="14" Stroke="Black" StrokeThickness="3"><Rectangle.Fill><LinearGradientBrush StartPoint="0%,0%" EndPoint="0%,100%"><GradientStop Offset="0" Color="Red" /><GradientStop Offset="1" Color="Blue" /></LinearGradientBrush></Rectangle.Fill></Rectangle>
                <Rectangle Classes="s" RadiusX="10" RadiusY="20"><Rectangle.Fill><RadialGradientBrush><GradientStop Offset="0" Color="#FDE68A" /><GradientStop Offset="1" Color="#9A3412" /></RadialGradientBrush></Rectangle.Fill></Rectangle>
              </StackPanel>
            </Border>
            """;
        const string Ringed = $"""
            <Border Container.Name="card" Container.Sizing="Width">
              {Styles}
              <Rectangle Classes="s" RadiusX="14" RadiusY="14" StrokeThickness="4" Fill="White"><Rectangle.Stroke><LinearGradientBrush><GradientStop Offset="0" Color="Red" /><GradientStop Offset="1" Color="Blue" /></LinearGradientBrush></Rectangle.Stroke></Rectangle>
            </Border>
            """;
        var page = await fixture.CompileAsync(Body);
        var narrow = Pixels.Differing(await fixture.CaptureAsync(Body, width: 400, height: 160), await BrowserLayout.ScreenshotAsync(page, 400, 160), 400, 160);
        var wide = Pixels.Differing(await fixture.CaptureAsync(Body, width: 600, height: 160), await BrowserLayout.ScreenshotAsync(page, 600, 160), 600, 160);
        var ringed = await fixture.CompileAsync(Ringed);

        Assert.True(page.Reusable, page.Failure);
        Assert.Empty(page.Warnings);
        Assert.InRange(narrow, 0, 0.02);
        Assert.InRange(wide, 0, 0.02);
        Assert.Contains(ringed.Warnings, static warning => System.Text.RegularExpressions.Regex.IsMatch(warning, @"\(\d+,\d+\): a rounded Rectangle whose size a style gives"));
    }
}
