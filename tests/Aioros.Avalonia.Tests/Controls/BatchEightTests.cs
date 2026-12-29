using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>What the lab's control batch 8 found drawn or laid out wrong: Jack, Baize, Fringe, Claim, Punch.</summary>
public sealed class BatchEightTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "MEDIA-279")]
    public async Task AStrokeTheFillShowsThroughInsetsTheFillAsync()
    {
        const string Body = """
            <StackPanel Orientation="Horizontal" Spacing="58" Margin="10" Background="White" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Ellipse Width="22" Height="22" Fill="Red" Stroke="Transparent" StrokeThickness="3" VerticalAlignment="Top" />
              <Rectangle Width="40" Height="40" Fill="Red" Stroke="Transparent" StrokeThickness="4" VerticalAlignment="Top" />
              <Rectangle Width="40" Height="40" Fill="Red" Stroke="#800000FF" StrokeThickness="8" VerticalAlignment="Top" />
            </StackPanel>
            """;

        var (desktop, web) = await RedAreasAsync(Body, 300, 100, [(0, 0, 60, 60), (80, 0, 70, 60), (170, 0, 80, 60)]);

        Assert.All(desktop.Zip(web), pair => Assert.InRange(pair.Second, pair.First * 0.96, pair.First * 1.04));
    }

    [Fact]
    [Trait("AC", "LAYOUT-243")]
    public async Task ABorderWhoseBrushDrawsNothingInsetsItsBackgroundAsync()
    {
        const string Body = """
            <StackPanel Orientation="Horizontal" Spacing="80" Margin="10" Background="White" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Border Width="60" Height="60" Background="Red" BorderBrush="Transparent" BorderThickness="4" />
              <Border Width="60" Height="60" Background="Red" BorderThickness="6" />
            </StackPanel>
            """;

        var (desktop, web) = await RedAreasAsync(Body, 300, 100, [(0, 0, 100, 90), (140, 0, 100, 90)]);

        Assert.InRange(desktop[0], 56 * 56 * 0.97, 56 * 56 * 1.03);
        Assert.InRange(desktop[1], 54 * 54 * 0.97, 54 * 54 * 1.03);
        Assert.All(desktop.Zip(web), pair => Assert.InRange(pair.Second, pair.First * 0.96, pair.First * 1.04));
    }

    [Fact]
    [Trait("AC", "TEXT-234")]
    public async Task AWrappingTextsMaximumHeightKeepsTheWholeLinesThatFitAsync()
    {
        const string Body = """
            <StackPanel Width="200" HorizontalAlignment="Left" VerticalAlignment="Top">
              <TextBlock Text="Notes" />
              <TextBlock FontSize="13" TextWrapping="Wrap" MaxHeight="36" Text="Trim and style, then a wash and a blow dry, then the colour the client asked for at the last visit, with a toner." />
              <TextBlock Text="Below" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);

        var desktop = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", 300, 200))).Texts;
        var web = await BrowserLayout.TextsAsync(page, 300, 200);
        static double Gap(IEnumerable<LaidOutText> texts) => texts.Single(static text => text.Text == "Below").Y - texts.Single(static text => text.Text == "Notes").Y;

        Assert.Contains("overflow:hidden;", page.Css, StringComparison.Ordinal);
        Assert.InRange(Gap(desktop), 45, 52);
        Assert.InRange(Gap(web), Gap(desktop) - 1, Gap(desktop) + 1);
    }

    [Fact]
    [Trait("AC", "BUTTONS-341")]
    public async Task ADisabledButtonThatOpensAFlyoutOrALinkDoesNothingAsync()
    {
        const string Body = """
            <StackPanel Spacing="8" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Button Content="Hand over" IsEnabled="{Binding CanRelease}">
                <Button.Flyout><Flyout><TextBlock Text="Sure?" /></Flyout></Button.Flyout>
              </Button>
              <HyperlinkButton Content="Receipt" NavigateUri="/receipt" IsEnabled="False" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body, new HandOver());
        var body = EngineFixture.Body(page, new HandOver());

        var open = await BrowserLayout.ClockedAsync(page, 400, 300, [], async tab =>
        {
            await tab.SetContentAsync($"<!doctype html><html><head><style>{page.Css}</style></head><body><form>{body}</form></body></html>");
            await tab.ClickAsync("button[popovertarget]", new() { Force = true });
            return await tab.EvaluateAsync<bool>("document.querySelector('[popover]').matches(':popover-open')");
        });

        Assert.False(open);
        Assert.Matches("<button type=\"button\" popovertarget=\"[^\"]+\"[^>]* disabled>", body);
        Assert.Contains("<a aria-disabled=\"true\"", body, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/receipt\"", body, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-154")]
    public async Task ASplitViewsDisplayModeFollowsAContainerQueryAsync()
    {
        const string Body = """
            <DockPanel Container.Name="hall" Container.Sizing="Width">
              <DockPanel.Styles>
                <Style Selector="SplitView.desk"><Setter Property="DisplayMode" Value="Inline" /></Style>
                <ContainerQuery Name="hall" Query="max-width:500">
                  <Style Selector="SplitView.desk"><Setter Property="DisplayMode" Value="Overlay" /></Style>
                </ContainerQuery>
              </DockPanel.Styles>
              <SplitView Classes="desk" IsPaneOpen="True" OpenPaneLength="200">
                <SplitView.Pane><TextBlock Text="Bookings" /></SplitView.Pane>
                <TextBlock Text="Tables" />
              </SplitView>
            </DockPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        static double Tables(IEnumerable<LaidOutText> texts) => Math.Round(texts.Single(static text => text.Text == "Tables").X);

        var desktop = new[] { Tables((await fixture.CaptureInAsync(Body, new CaptureOptions("light", 400, 300))).Texts), Tables((await fixture.CaptureInAsync(Body, new CaptureOptions("light", 1000, 300))).Texts) };
        var web = new[] { Tables(await BrowserLayout.TextsAsync(page, 400, 300)), Tables(await BrowserLayout.TextsAsync(page, 1000, 300)) };

        Assert.Equal([0, 200], desktop);
        Assert.Equal([0, 200], web);
    }

    [Fact]
    [Trait("AC", "OVERLAY-33")]
    public async Task NothingUnderAnOpenLightDismissedOverlayShowsThePointerOverItButItsPassThroughElementAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel Spacing="40" Margin="10" Background="White" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Menu><MenuItem Header="File"><MenuItem Header="Open" /></MenuItem><MenuItem Header="Edit"><MenuItem Header="Copy" /></MenuItem></Menu>
              <Button Name="Hand" Content="Hand over">
                <Button.Flyout><Flyout Placement="Right"><TextBlock Name="Card" Text="Card" /></Flyout></Button.Flyout>
              </Button>
              <Button Name="Other" Content="Other" />
              <ComboBox Width="120" SelectedIndex="0"><ComboBoxItem Content="Day" /><ComboBoxItem Content="Night" /></ComboBox>
              <Border Width="120" Height="30" Background="LightGray" HorizontalAlignment="Left">
                <Border.ContextMenu><ContextMenu><MenuItem Header="Rename" /></ContextMenu></Border.ContextMenu>
              </Border>
            </StackPanel>
            """);

        var hovered = await BrowserLayout.ClockedAsync(page, 600, 400, [Aioros.Targets.Ssr.Documents.OverlayScript.Bytes], static async tab =>
        {
            async Task<(double X, double Y)> CenterAsync(string selector)
            {
                var box = (await tab.Locator(selector).First.BoundingBoxAsync())!;
                return (box.X + box.Width / 2, box.Y + box.Height / 2);
            }

            async Task<bool> OverAsync(string selector)
            {
                var (x, y) = await CenterAsync(selector);
                await tab.Mouse.MoveAsync((float)x, (float)y);
                return await tab.Locator(selector).First.EvaluateAsync<bool>("e => e.matches(':hover')");
            }

            var hand = await CenterAsync("button:has-text('Hand over')");
            await tab.Mouse.ClickAsync((float)hand.X, (float)hand.Y);
            await tab.WaitForFunctionAsync("document.querySelector('[role=dialog]:popover-open') !== null");
            await tab.Mouse.MoveAsync((float)hand.X + 1, (float)hand.Y);
            var flyout = (
                await tab.Locator("button:has-text('Hand over')").EvaluateAsync<bool>("e => e.matches(':hover')"),
                await OverAsync("[role=dialog] :text('Card')"),
                await OverAsync("button:has-text('Other')"));
            await tab.Mouse.ClickAsync(580, 380);
            var closed = await OverAsync("button:has-text('Other')");

            var file = await CenterAsync("[role=menubar] >> text=File");
            await tab.Mouse.ClickAsync((float)file.X, (float)file.Y);
            await tab.WaitForFunctionAsync("document.querySelector('[role=menu]:popover-open') !== null");
            var bar = (await OverAsync("[role=menubar] >> text=Edit"), await OverAsync("button:has-text('Other')"));
            await tab.Keyboard.PressAsync("Escape");
            await tab.Mouse.ClickAsync(580, 380);

            var combo = await CenterAsync("select");
            await tab.Mouse.ClickAsync((float)combo.X, (float)combo.Y);
            await tab.WaitForFunctionAsync("document.querySelector('select').matches(':open')");
            var list = (await OverAsync("option:has-text('Night')"), await OverAsync("button:has-text('Other')"));
            await tab.Keyboard.PressAsync("Escape");

            var border = await CenterAsync("[data-aioros-context]>div");
            await tab.Mouse.ClickAsync((float)border.X, (float)border.Y, new() { Button = Microsoft.Playwright.MouseButton.Right });
            await tab.WaitForFunctionAsync("document.querySelector('[data-aioros-outside=pass]:popover-open') !== null");
            return (flyout, closed, bar, list, await OverAsync("button:has-text('Other')"));
        });

        Assert.Equal(((false, true, false), true, (true, false), (true, false), true), hovered);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-155")]
    public async Task AToolTipPlacedAtThePointerOpensBesideThePointerAsync()
    {
        var page = await fixture.CompileAsync("""
            <Border Width="300" Height="100" Background="LightGray" HorizontalAlignment="Left" VerticalAlignment="Top" ToolTip.Tip="Early shift" ToolTip.ShowDelay="0" />
            """);

        var (shown, kept) = await BrowserLayout.ClockedAsync(page, 500, 300, [Aioros.Targets.Ssr.Documents.OverlayScript.Bytes], static async tab =>
        {
            const string Box = "(() => { const r = document.querySelector('[role=tooltip]').getBoundingClientRect(); return [r.left, r.top]; })()";
            await tab.Mouse.MoveAsync(100, 40);
            await tab.WaitForFunctionAsync("getComputedStyle(document.querySelector('[role=tooltip]')).visibility === 'visible'");
            var shown = await tab.EvaluateAsync<double[]>(Box);
            await tab.Mouse.MoveAsync(200, 70);
            return (shown, await tab.EvaluateAsync<double[]>(Box));
        });

        var scaled = await fixture.CompileAsync("""
            <Viewbox Width="450" Height="150" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Border Width="300" Height="100" Background="LightGray" ToolTip.Tip="Early shift" ToolTip.ShowDelay="0" />
            </Viewbox>
            """);
        var inScaled = await BrowserLayout.ClockedAsync(scaled, 500, 300, [Aioros.Targets.Ssr.Documents.OverlayScript.Bytes], static async tab =>
        {
            await tab.Mouse.MoveAsync(100, 40);
            await tab.WaitForFunctionAsync("getComputedStyle(document.querySelector('[role=tooltip]')).visibility === 'visible'");
            return await tab.EvaluateAsync<double[]>("(() => { const r = document.querySelector('[role=tooltip]').getBoundingClientRect(); return [r.left, r.top]; })()");
        });

        var delayed = await fixture.CompileAsync("""
            <Border Width="300" Height="100" Background="LightGray" HorizontalAlignment="Left" VerticalAlignment="Top" ToolTip.Tip="Early shift" ToolTip.ShowDelay="300" />
            """);
        var (moved, left) = await BrowserLayout.ClockedAsync(delayed, 500, 300, [Aioros.Targets.Ssr.Documents.OverlayScript.Bytes], static async tab =>
        {
            await tab.Mouse.MoveAsync(100, 40);
            await tab.EvaluateAsync("document.body.style.transform = 'translateX(50px)'");
            await tab.WaitForFunctionAsync("getComputedStyle(document.querySelector('[role=tooltip]')).visibility === 'visible'");
            var moved = await tab.EvaluateAsync<double[]>("(() => { const r = document.querySelector('[role=tooltip]').getBoundingClientRect(); return [r.left, r.top]; })()");
            await tab.Mouse.MoveAsync(450, 250);
            return (moved, await tab.EvaluateAsync<string>("document.querySelector('[role=tooltip]').style.left"));
        });

        Assert.InRange(shown[0], 100, 112);
        Assert.InRange(shown[1], 60, 72);
        Assert.Equal(shown, kept);
        Assert.InRange(inScaled[0], 100, 118);
        Assert.InRange(inScaled[1], 60, 80);
        Assert.InRange(moved[0], 100, 112);
        Assert.InRange(moved[1], 60, 72);
        Assert.Equal(string.Empty, left);
    }

    [Fact]
    [Trait("AC", "LAYOUT-244")]
    public async Task AWrapPanelInABoxSizedByItsContentIsAsWideAsItsWidestLineAsync()
    {
        const string Body = """
            <StackPanel HorizontalAlignment="Left" VerticalAlignment="Top" Margin="12">
              <ListBox>
                <ListBox.ItemsPanel><ItemsPanelTemplate><WrapPanel /></ItemsPanelTemplate></ListBox.ItemsPanel>
                <ListBox.Styles><Style Selector="ListBoxItem"><Setter Property="Margin" Value="0,0,8,8" /></Style></ListBox.Styles>
                <TextBlock Text="Bags" Width="70" />
                <TextBlock Text="Keys" Width="70" />
                <TextBlock Text="Phones" Width="70" />
                <TextBlock Text="Clothing" Width="70" />
                <TextBlock Text="Jewellery" Width="70" />
              </ListBox>
              <TextBlock Text="End" HorizontalAlignment="Right" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        static double End(IEnumerable<LaidOutText> texts) => texts.Single(static text => text.Text == "End") is var end ? end.X + end.Width : 0;

        var desktop = End((await fixture.CaptureInAsync(Body, new CaptureOptions("light", 390, 400))).Texts);
        var web = End(await BrowserLayout.TextsAsync(page, EngineFixture.Body(page), 390, 400, [Aioros.Targets.Ssr.Documents.FitScript.Bytes]));

        Assert.InRange(desktop, 200, 340);
        Assert.InRange(web, desktop - 2, desktop + 2);
    }

    [Fact]
    [Trait("AC", "ITEMS-385")]
    public async Task AComboBoxsOptionsShowWhatItsItemTemplateDrawsAsync()
    {
        const string Body = """
            <StackPanel Margin="12" HorizontalAlignment="Left" Width="260">
              <ComboBox ItemsSource="{Binding Choices}" SelectedItem="{Binding Choice}" HorizontalAlignment="Stretch">
                <ComboBox.ItemTemplate>
                  <DataTemplate>
                    <StackPanel Orientation="Horizontal" Spacing="8">
                      <Ellipse Width="10" Height="10" Fill="Red" VerticalAlignment="Center" />
                      <TextBlock Text="{Binding}" />
                      <TextBlock Text="ft" Foreground="Gray" />
                    </StackPanel>
                  </DataTemplate>
                </ComboBox.ItemTemplate>
              </ComboBox>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body, new Tiers());
        var other = EngineFixture.Body(page, new Tiers { Choices = ["Basic", "Max"], Choice = "Max" });
        var single = await fixture.HtmlAsync("""
            <ComboBox SelectedIndex="0">
              <ComboBox.ItemTemplate><DataTemplate><TextBlock Text="{Binding}" /></DataTemplate></ComboBox.ItemTemplate>
              <x:String>Free</x:String>
            </ComboBox>
            """);
        static double[] At(IEnumerable<LaidOutText> texts) => [.. texts.Where(static text => text.Text is "Pro" or "ft").OrderBy(static text => text.X).Select(static text => text.X)];

        var desktop = At((await fixture.CaptureInAsync(Body, new CaptureOptions("light", 300, 200), new Tiers())).Texts);
        var web = At(await BrowserLayout.TextsAsync(page, EngineFixture.Body(page, new Tiers()), 300, 200, []));

        Assert.True(page.Reusable, page.Failure);
        Assert.Matches("<button class=\"[^\"]+\"><selectedcontent></selectedcontent></button>", other);
        Assert.Matches("<option value=\"0\"><div[^>]*><div[^>]*></div><div[^>]*>Basic</div><div[^>]*>ft</div></div></option><option value=\"1\" selected><div[^>]*><div[^>]*></div><div[^>]*>Max</div>", other);
        Assert.Contains("<option value=\"0\" selected>Free</option>", single, StringComparison.Ordinal);
        Assert.Equal(2, desktop.Length);
        Assert.Equal(2, web.Length);
        Assert.All(desktop.Zip(web), pair => Assert.InRange(pair.Second, pair.First - 3, pair.First + 3));
    }

    [Fact]
    [Trait("AC", "NAVIGATION-156")]
    public async Task AnOverlayPaneCoversTheContentsRaisedPartsAsync()
    {
        const string Body = """
            <SplitView DisplayMode="Overlay" IsPaneOpen="True" OpenPaneLength="150" PaneBackground="White" Width="300" Height="200" HorizontalAlignment="Left" VerticalAlignment="Top">
              <SplitView.Pane><TextBlock Text="Pane" /></SplitView.Pane>
              <Grid><Border Background="Red" ZIndex="5" /></Grid>
            </SplitView>
            """;

        var (desktop, web) = await RedAreasAsync(Body, 320, 220, [(20, 40, 100, 100), (200, 40, 80, 100)]);

        Assert.InRange(desktop[0], 0, 50);
        Assert.InRange(web[0], 0, 50);
        Assert.InRange(desktop[1], 7000, 8000);
        Assert.InRange(web[1], 7000, 8000);
    }

    private async Task<(double[] Desktop, double[] Web)> RedAreasAsync(string body, int width, int height, (int X, int Y, int Width, int Height)[] regions)
    {
        var page = await fixture.CompileAsync(body);
        var desktop = (await fixture.CaptureInAsync(body, new CaptureOptions("light", width, height))).Png;
        var web = await BrowserLayout.ScreenshotAsync(page, width, height);
        return ([.. regions.Select(region => RedIn(desktop, region))], [.. regions.Select(region => RedIn(web, region))]);
    }

    /// <summary>How much of a region is painted over the white page, each pixel counted by how far its green is from white (red and blue have none).</summary>
    private static double RedIn(byte[] png, (int X, int Y, int Width, int Height) region)
    {
        using var image = SkiaSharp.SKBitmap.Decode(png);
        var painted = 0.0;
        for (var y = region.Y; y < Math.Min(image.Height, region.Y + region.Height); y++)
        {
            for (var x = region.X; x < Math.Min(image.Width, region.X + region.Width); x++)
            {
                painted += (255 - image.GetPixel(x, y).Green) / 255.0;
            }
        }

        return painted;
    }
}
