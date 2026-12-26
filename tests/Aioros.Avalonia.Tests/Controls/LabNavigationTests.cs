using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class LabNavigationTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "NAVIGATION-128")]
    public async Task ATabWhoseHeaderHoldsAButtonKeepsItInsideItAsync()
    {
        var page = await fixture.CompileAsync("""
            <TabControl TabStripPlacement="Left">
              <TabItem><TabItem.Header><DockPanel><Button DockPanel.Dock="Right" Content="x" /><TextBlock Text="One" /></DockPanel></TabItem.Header><TextBlock Text="First" /></TabItem>
              <TabItem><TabItem.Header><DockPanel><Button DockPanel.Dock="Right" Content="x" /><TextBlock Text="Two" /></DockPanel></TabItem.Header><TextBlock Text="Second" /></TabItem>
              <TabItem Header="Three"><TextBlock Text="Third" /></TabItem>
            </TabControl>
            """);
        var parsed = await BrowserLayout.EvaluateAsync(page, 600, 400, """
            () => {
              const list = document.querySelector('[role=tablist]'), tabs = [...list.querySelectorAll('[role=tab]')];
              return tabs.length + ' ' + tabs.map(tab => tab.querySelectorAll('button').length).join(',') + ' ' + document.querySelectorAll('[role=tab] button').length;
            }
            """);

        Assert.Equal("3 1,1,0 2", parsed);
        Assert.Equal(2, Regex.Count(EngineFixture.Body(page), "<div role=\"tab\""));
    }

    [Fact]
    [Trait("AC", "NAVIGATION-129")]
    public async Task AFluentExpanderIsDrawnFromItsTemplateAsync()
    {
        const string Body = """
            <StackPanel Width="500" HorizontalAlignment="Left">
              <Expander Header="Energy" IsExpanded="True" HorizontalAlignment="Stretch" CornerRadius="16"><TextBlock Text="Inside" /></Expander>
              <Expander Header="Closed" HorizontalAlignment="Stretch" />
              <TextBlock Text="After" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var css = page.Css;
        var desktop = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", 600, 400))).Texts;
        var web = await BrowserLayout.TextsAsync(page, 600, 400);

        Assert.All(["Energy", "Inside", "Closed", "After"], text =>
        {
            var (on, at) = (desktop.First(laid => laid.Text == text), web.First(laid => laid.Text == text));
            Assert.True(Math.Abs(on.X - at.X) <= 2 && Math.Abs(on.Y - at.Y) <= 2, $"{text}: the desktop at {on.X:0},{on.Y:0}, the web at {at.X:0},{at.Y:0}");
        });
        Assert.Contains("details[open]>summary .xfc{transform:rotate(180deg)}", css, StringComparison.Ordinal);
        Assert.Matches("details\\[open\\]>summary\\.xf[0-9a-f]+\\{border-radius:16px 16px 0px 0px\\}", css);
        Assert.Contains("min-height:48px;", css, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-130")]
    public async Task APagesOwnPopupOpensAnchoredOnItsTargetInEveryAnswerAsync()
    {
        const string Body = """
            <Grid>
              <StackPanel Orientation="Horizontal" Spacing="40" Margin="40,200,0,0" VerticalAlignment="Top">
                <Border Name="First" Width="60" Height="40" Background="Gray" />
                <Border Name="Second" Width="60" Height="40" Background="Gray" />
                <Border Name="Third" Width="60" Height="40" Background="Gray" />
                <Button Content="Show" Command="{Binding ShowCommand}" />
              </StackPanel>
              <Popup IsOpen="{Binding Open}" PlacementTarget="{Binding #Second}" Placement="Top" VerticalOffset="-8">
                <Border Background="White" BorderBrush="Black" BorderThickness="1" Padding="8"><StackPanel><TextBlock Text="Callout" /><Button Content="Close" /></StackPanel></Border>
              </Popup>
            </Grid>
            """;
        var open = await fixture.CompileAsync(Body, new Models.Pinned { Open = true });
        var html = EngineFixture.Body(open, new Models.Pinned { Open = true });
        var placed = await BrowserLayout.EvaluateAsync(open, 600, 400, """
            () => {
              const pop = document.querySelector('[popover]'); pop.showPopover();
              const box = [...document.querySelectorAll('div')].filter(e => e.getBoundingClientRect().width === 60)[1].getBoundingClientRect(), at = pop.getBoundingClientRect();
              return Math.round(box.top - at.bottom) + ' ' + Math.round((box.left + box.width / 2) - (at.left + at.width / 2));
            }
            """);
        var shown = EngineFixture.Body((await fixture.PostInOrderAsync(Body, new Models.Pinned(), ("_btn", "0|"))).Page!, new Models.Pinned { Open = true });
        var kept = EngineFixture.Body((await fixture.PostInOrderAsync(Body, new Models.Pinned { Open = true }, ("_btn", "0|"))).Page!, new Models.Pinned { Open = true });
        var closed = await fixture.HtmlAsync(Body, new Models.Pinned());

        var anchor = Regex.Match(html, "position-anchor:(--[a-z0-9-]+);").Groups[1].Value;
        Assert.Matches("<div popover=\"manual\" class=\"fly\" data-aioros-open style=\"position-anchor:--[a-z0-9-]+;[^\"]*\">.*Callout", html);
        Assert.Contains("anchor-name:" + anchor, html + open.Css, StringComparison.Ordinal);
        Assert.Equal("8 0", placed);
        Assert.All([shown, kept], answer =>
        {
            Assert.Contains("data-aioros-open style=\"position-anchor:" + anchor, answer, StringComparison.Ordinal);
            Assert.DoesNotContain("class=\"notice", answer, StringComparison.Ordinal);
        });
        Assert.Matches("<div popover=\"manual\" class=\"fly\" style=\"position-anchor:--[a-z0-9-]+;[^\"]*\">.*Callout", closed);
    }
}
