using System.Globalization;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>Writers decide by a property's effective value, whatever gives it: its own value, a style, a template or its type's default.</summary>
public sealed class EffectiveValueTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "LAYOUT-260")]
    public async Task ATemplatedControlClipsWhatItsTemplateDrawsAtItsBoundsAsync()
    {
        const string Body = """
            <StackPanel Margin="30" Spacing="40" HorizontalAlignment="Left">
              <ContentControl HorizontalAlignment="Left"><Border Width="100" Height="40" Background="Gold" BoxShadow="0 6 18 0 #AA000000" /></ContentControl>
              <Grid ColumnDefinitions="120,*" Height="40"><UserControl><Border Width="200" Background="Gold" /></UserControl></Grid>
              <Grid ColumnDefinitions="120,*" Height="40"><ContentControl><Border Width="200" Background="Gold" /></ContentControl></Grid>
              <ContentControl HorizontalAlignment="Left"><Border Background="Gold" BoxShadow="0 6 18 0 #AA000000"><Border Width="100" Height="40" /></Border></ContentControl>
              <ContentControl HorizontalAlignment="Left" ClipToBounds="False"><Border Width="100" Height="40" Background="Gold" BoxShadow="0 6 18 0 #AA000000" /></ContentControl>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = await fixture.CaptureAsync(Body, width: 300, height: 440);
        var web = await BrowserLayout.ScreenshotAsync(page, 300, 440);

        Assert.InRange(Pixels.Differing(desktop, web, 300, 440), 0, 0.01);
    }

    [Fact]
    [Trait("AC", "LAYOUT-261")]
    public async Task AClippingBoxNeverScrollsWhatItClipsIntoViewAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel Margin="10" Spacing="10">
              <Border Height="40" ClipToBounds="True" Background="#EEE">
                <StackPanel><TextBlock Text="Top" Height="40" /><Button Content="Below the edge" /></StackPanel>
              </Border>
              <ContentControl Height="40"><StackPanel><TextBlock Text="Top" Height="40" /><Button Content="Below its edge" /></StackPanel></ContentControl>
            </StackPanel>
            """);

        var scrolled = await BrowserLayout.ClockedAsync(page, 400, 300, [], static async tab =>
        {
            var moved = new List<string>();
            for (var press = 0; press < 2; press++)
            {
                await tab.Keyboard.PressAsync("Tab");
                moved.Add(await tab.EvaluateAsync<string>("() => document.activeElement.textContent.trim() + ':' + [...document.querySelectorAll('*')].filter(e => e.scrollTop !== 0 || e.scrollLeft !== 0).length"));
            }

            return moved;
        });

        Assert.Equal(["Below the edge:0", "Below its edge:0"], scrolled);
    }

    [Fact]
    [Trait("AC", "TEXT-238")]
    public async Task AMultiLineTextBoxScrollsItsTextInsideItsClipAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel Margin="10"><TextBox AcceptsReturn="True" TextWrapping="Wrap" Height="80" Width="200" Text="One&#10;Two&#10;Three&#10;Four&#10;Five&#10;Six&#10;Seven&#10;Eight" /></StackPanel>
            """);

        var scrolled = await BrowserLayout.EvaluateAsync(page, 400, 300, """
            () => { const area = document.querySelector('textarea'); area.scrollTop = 40; return getComputedStyle(area).overflowY + ':' + (area.scrollTop > 0); }
            """);

        Assert.Equal("auto:true", scrolled);
    }

    [Fact]
    [Trait("AC", "LAYOUT-264")]
    public async Task AViewerThatDoesNotScrollDownHoldsItsContentToItsHeightAsync()
    {
        const string Body = """
            <ScrollViewer VerticalScrollBarVisibility="Disabled">
              <DockPanel>
                <TextBlock DockPanel.Dock="Bottom" Text="Footer" />
                <ScrollViewer><StackPanel><Border Height="600" /><TextBlock Text="Far below" /></StackPanel></ScrollViewer>
              </DockPanel>
            </ScrollViewer>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", 400, 300))).Texts.Single(static text => text.Text == "Footer");
        var web = (await BrowserLayout.TextsAsync(page, EngineFixture.Body(page), 400, 300, [])).Single(static text => text.Text == "Footer");

        var scrolls = await BrowserLayout.EvaluateAsync(page, 400, 300, """
            () => [...document.querySelectorAll('*')].filter(e => e.scrollHeight > e.clientHeight + 4 && getComputedStyle(e).overflowY === 'auto').length + ':' + document.scrollingElement.scrollHeight
            """);

        Assert.True(Math.Abs(desktop.Y - web.Y) <= 2, $"the desktop at {desktop.Y:0}, the web at {web.Y:0}");
        Assert.Equal("1:300", scrolls);
    }

    [Fact]
    [Trait("AC", "FOCUS-60")]
    public async Task AFocusRingIsDrawnInsideTheFocusedControlSoAClipDoesNotCutItAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel Margin="20" Spacing="20" HorizontalAlignment="Left">
              <UserControl Width="160" Height="40"><Button HorizontalAlignment="Stretch" VerticalAlignment="Stretch" Content="Ring" /></UserControl>
              <Border ClipToBounds="True" Width="160"><CheckBox Content="Check" /></Border>
              <Border ClipToBounds="True" Width="160"><RadioButton Content="Pick" /></Border>
            </StackPanel>
            """);

        var rings = await BrowserLayout.ClockedAsync(page, 300, 260, [], static async tab =>
        {
            var found = new List<string>();
            var rest = await tab.ScreenshotAsync();
            for (var press = 0; press < 3; press++)
            {
                await tab.Keyboard.PressAsync("Tab");
                var box = (await tab.EvaluateAsync<string>("() => { const e = document.activeElement; const r = (e.closest('label') ?? e).getBoundingClientRect(); return [r.left, r.top, r.right, r.bottom].map(Math.round).join(','); }"))
                    .Split(',').Select(static value => int.Parse(value, CultureInfo.InvariantCulture)).ToArray();
                found.Add(Sides(rest, await tab.ScreenshotAsync(), box[0], box[1], box[2], box[3]));
            }

            return found;
        });

        Assert.Equal(["top right bottom left", "top right bottom left", "top right bottom left"], rings);
    }

    [Fact]
    [Trait("AC", "BUTTONS-350")]
    public async Task AButtonDisabledByItsOwnValueStaysDisabledWhateverItsCommandAnswersAsync()
    {
        var page = await fixture.PlansLikeAvaloniaAsync("""
            <StackPanel>
              <Button Content="Again" IsEnabled="False" Command="{Binding GradeCommand}"><Button.CommandParameter><x:Int32>1</x:Int32></Button.CommandParameter></Button>
              <Button Content="Hard" Command="{Binding GradeCommand}"><Button.CommandParameter><x:Int32>2</x:Int32></Button.CommandParameter></Button>
            </StackPanel>
            """, new Graded());
        var html = EngineFixture.Body(page, new Graded());

        Assert.True(page.Reusable, page.Failure);
        Assert.Matches("<button [^>]*disabled[^>]*>Again<", html);
        Assert.DoesNotMatch("<button [^>]*disabled[^>]*>Hard<", html);
    }

    [Fact]
    [Trait("AC", "BUTTONS-351")]
    public async Task AButtonAStyleMakesUnfocusableIsOutOfTheTabOrderAsync()
    {
        var html = await fixture.HtmlAsync("""
            <StackPanel>
              <StackPanel.Styles><Style Selector="Button.quiet"><Setter Property="Focusable" Value="False" /></Style></StackPanel.Styles>
              <Button Classes="quiet" Content="Quiet" />
              <Button Content="Plain" />
            </StackPanel>
            """);

        Assert.Matches("<button [^>]*tabindex=\"-1\"[^>]*>Quiet<", html);
        Assert.DoesNotMatch("<button [^>]*tabindex=\"-1\"[^>]*>Plain<", html);
    }

    [Fact]
    [Trait("AC", "LAYOUT-262")]
    public async Task ATranslucentTemplatePartBlendsItsContentOverItsOwnDimmedFillAsync()
    {
        const string Body = """
            <StackPanel Margin="20" HorizontalAlignment="Left">
              <StackPanel.Resources>
                <ControlTheme x:Key="Dim" TargetType="ContentControl">
                  <Setter Property="Template">
                    <ControlTemplate>
                      <Border Opacity="0.5" Background="Red" Width="80" Height="80"><Border Margin="10" Background="Blue" /></Border>
                    </ControlTemplate>
                  </Setter>
                </ControlTheme>
              </StackPanel.Resources>
              <ContentControl Theme="{StaticResource Dim}" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = await fixture.CaptureAsync(Body, width: 140, height: 140);
        var web = await BrowserLayout.ScreenshotAsync(page, 140, 140);

        Assert.Matches("class=\"[^\"]*\\bao\\b", EngineFixture.Body(page));
        Assert.Equal(Pixels.At(desktop, 60, 60), Pixels.At(web, 60, 60), static (first, second) => Math.Abs(first.R - second.R) <= 4 && Math.Abs(first.G - second.G) <= 4 && Math.Abs(first.B - second.B) <= 4);
        Assert.InRange(Pixels.Differing(desktop, web, 140, 140), 0, 0.01);
    }

    [Fact]
    [Trait("AC", "FOCUS-61")]
    public async Task AListBoxIsOneTabStopAsItsTypeMakesItAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <Button Content="Before" />
              <ListBox>
                <ListBoxItem><StackPanel Orientation="Horizontal"><TextBlock Text="One" /><Button Content="Edit one" /></StackPanel></ListBoxItem>
                <ListBoxItem><StackPanel Orientation="Horizontal"><TextBlock Text="Two" /><Button Content="Edit two" /></StackPanel></ListBoxItem>
              </ListBox>
              <Button Content="After" />
            </StackPanel>
            """);

        Assert.Equal(["", "After"], await BrowserLayout.TabsAsync(page, "button >> text=Before", 2));
    }

    /// <summary>The sides of a box along whose inner edge a render differs from the page at rest: where a focus ring drawn inside the box shows.</summary>
    private static string Sides(byte[] rest, byte[] focused, int left, int top, int right, int bottom)
    {
        bool Changed(IEnumerable<(int X, int Y)> points) => points.Any(point => Pixels.At(rest, point.X, point.Y) != Pixels.At(focused, point.X, point.Y));
        IEnumerable<(int, int)> Across(int y) => Enumerable.Range(left + 4, Math.Max(1, right - left - 8)).Select(x => (x, y));
        IEnumerable<(int, int)> Down(int x) => Enumerable.Range(top + 4, Math.Max(1, bottom - top - 8)).Select(y => (x, y));
        var sides = new List<string>();
        sides.AddRange(Changed(Across(top + 1)) ? ["top"] : []);
        sides.AddRange(Changed(Down(right - 2)) ? ["right"] : []);
        sides.AddRange(Changed(Across(bottom - 2)) ? ["bottom"] : []);
        sides.AddRange(Changed(Down(left + 1)) ? ["left"] : []);
        return string.Join(' ', sides);
    }
}
