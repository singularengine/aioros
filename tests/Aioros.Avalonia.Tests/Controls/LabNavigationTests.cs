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
}
