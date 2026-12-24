using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Controls;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed class HitTestingTests(EngineFixture fixture)
{
    private const string PassThrough = ".nht,.nht *{pointer-events:none!important}";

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

    private static bool PassesThrough(string html, string text) =>
        Regex.IsMatch(html, "class=\"[^\"]*\\bnht\\b[^\"]*\"[^>]*>(?:<[^>]+>)*" + text + "<");
}
