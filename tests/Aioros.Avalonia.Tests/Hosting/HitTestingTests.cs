using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Controls;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed class HitTestingTests(EngineFixture fixture)
{
    private const string PassThrough = ".nht,.nht *{pointer-events:none!important}";

    private static readonly string[] Boxes = ["bare", "frame", "labels", "toaster", "glass", "ring", "scroll", "link"];

    [Fact]
    [Trait("AC", "ENGINE-543")]
    public async Task AControlHitTestingSkipsLetsThePointerThroughAsync()
    {
        var page = await fixture.CompileAsync("""
            <Grid>
              <Button Content="Square" />
              <Border IsHitTestVisible="False" Background="#80000000">
                <StackPanel>
                  <TextBlock Text="Hint" />
                  <Button Content="Inside" />
                  <Slider Minimum="0" Maximum="10" Value="4" Width="200" />
                </StackPanel>
              </Border>
              <Border IsHitTestVisible="True"><TextBlock Text="Hit" /></Border>
            </Grid>
            """);
        var html = EngineFixture.Body(page);

        Assert.Contains(PassThrough, page.Css, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(html, "class=\"[^\"]*\\bnht\\b"));
        Assert.True(PassesThrough(html, "Hint"));
        Assert.False(PassesThrough(html, "Hit"));
        Assert.DoesNotContain("nht", EngineFixture.Body(await fixture.CompileAsync("""<Border><TextBlock Text="Hit" /></Border>""")), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-544")]
    public async Task ABoundHitTestIsPlannedAsAvaloniaHitsItAsync()
    {
        const string Body = """
            <Grid>
              <Grid.Styles>
                <Style Selector="Border.overlay">
                  <Setter Property="Opacity" Value="0" />
                  <Setter Property="Transitions"><Transitions><DoubleTransition Property="Opacity" Duration="0:0:0.2" /></Transitions></Setter>
                </Style>
                <Style Selector="Border.overlay.shown"><Setter Property="Opacity" Value="1" /></Style>
              </Grid.Styles>
              <Button Content="e4" Command="{Binding PlayCommand}" CommandParameter="e4" />
              <Border Classes="overlay" Classes.shown="{Binding IsOver}" IsHitTestVisible="{Binding IsOver}"><TextBlock Text="Over" /></Border>
              <Border IsHitTestVisible="{Binding !IsOver}"><TextBlock Text="Board" /></Border>
              <Border IsHitTestVisible="{Binding !!Winner}"><TextBlock Text="Result" /></Border>
            </Grid>
            """;

        var page = await fixture.PlansLikeAvaloniaAsync(Body, GameBoard.Playing, GameBoard.Over, GameBoard.Counted);

        var through = new[] { GameBoard.Playing, GameBoard.Over }.Select(model => EngineFixture.Body(page, model))
            .Select(html => (PassesThrough(html, "Over"), PassesThrough(html, "Board"), PassesThrough(html, "Result")));
        Assert.Equal([(true, false, true), (false, true, false)], through);
        Assert.Contains(PassThrough, page.Css, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-570")]
    public async Task ABoxThatDrawsNothingLetsThePointerThroughToWhatIsUnderItAsync()
    {
        var page = await fixture.CompileAsync("""
            <Grid>
              <Button Content="Under" />
              <Panel a:Web.Id="bare"><Button Content="Over" HorizontalAlignment="Left" /></Panel>
              <Border a:Web.Id="frame"><TextBlock Text="Framed" /></Border>
              <ItemsControl a:Web.Id="labels">
                <ItemsControl.ItemsPanel><ItemsPanelTemplate><Canvas /></ItemsPanelTemplate></ItemsControl.ItemsPanel>
                <TextBlock Text="Label one" />
              </ItemsControl>
              <m:Toaster a:Web.Id="toaster" />
              <Panel a:Web.Id="glass" Background="Transparent"><TextBlock Text="Glass" /></Panel>
              <Border a:Web.Id="ring" BorderBrush="Red" BorderThickness="1"><TextBlock Text="Ring" /></Border>
              <ScrollViewer a:Web.Id="scroll"><TextBlock Text="Scrolled" /></ScrollViewer>
              <StackPanel a:Web.Id="link" a:Web.Href="/next"><TextBlock Text="Next" /></StackPanel>
            </Grid>
            """);
        var html = EngineFixture.Body(page);
        var labels = html[html.IndexOf("id=\"labels\"", StringComparison.Ordinal)..html.IndexOf("Label one", StringComparison.Ordinal)];
        var boxes = Regex.Matches("<div " + labels, "<div[^>]*>").Select(static tag => tag.Value).Where(static tag => !tag.Contains("role=\"listitem\"", StringComparison.Ordinal)).SkipLast(1).ToList();

        Assert.Contains(".eb>*{pointer-events:auto}.eb{pointer-events:none}", page.Css, StringComparison.Ordinal);
        Assert.Equal(
            [true, true, true, true, false, false, false, false],
            Boxes.Select(id => Through(html, id)));
        Assert.Equal(2, boxes.Count);
        Assert.All(boxes, tag => Assert.Matches("class=\"[^\"]*\\beb\\b", tag));
        Assert.Matches("<button[^>]*class=\"(?![^\"]*\\beb\\b)[^\"]*\"[^>]*>Over<", html);
    }

    [Fact]
    [Trait("AC", "ENGINE-571")]
    public async Task AShapeIsHitOnWhatItPaintsAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <Polygon Points="0,0 40,0 20,30" Fill="Blue" />
              <Canvas Width="60" Height="40"><Rectangle Width="20" Height="10" Fill="Red" /></Canvas>
              <Canvas Width="60" Height="40" Background="White"><Ellipse Width="20" Height="10" Fill="Green" /></Canvas>
            </StackPanel>
            """);
        var html = EngineFixture.Body(page);

        Assert.Contains(".eb>*{pointer-events:auto}.eb{pointer-events:none}", page.Css, StringComparison.Ordinal);
        Assert.Equal(3, Regex.Count(html, "<svg[^>]*class=\"[^\"]*\\beb\\b"));
        Assert.Equal(3, Regex.Count(html, "<svg"));
    }

    private static bool Through(string html, string id) =>
        Regex.Match(html, "<[a-z]+[^>]*\\bid=\"" + id + "\"[^>]*>").Value is var tag && tag.Length > 0
            ? Regex.IsMatch(tag, "class=\"[^\"]*\\beb\\b")
            : throw new Xunit.Sdk.XunitException("no element " + id + " in " + html);

    private static bool PassesThrough(string html, string text) =>
        Regex.IsMatch(html, "class=\"[^\"]*\\bnht\\b[^\"]*\"[^>]*>(?:<[^>]+>)*" + text + "<");
}
