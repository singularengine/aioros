using Aioros.Avalonia.Tests.Hosting;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>What the lab's control batch 10 found: Thatch, Grit, Burner, Quire, Chisel, Rummage, Tether.</summary>
public sealed class BatchTenTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "LAYOUT-246")]
    public async Task ARelativePanelWithNoSizeTakesTheRoomItsParentGivesItAsync()
    {
        const string Down = """
            <DockPanel>
              <Border DockPanel.Dock="Top" Padding="10">
                <RelativePanel>
                  <TextBlock Text="Brand" />
                  <TextBlock Text="Foot" RelativePanel.AlignBottomWithPanel="True" RelativePanel.AlignRightWithPanel="True" />
                </RelativePanel>
              </Border>
              <TextBlock Text="Body" />
            </DockPanel>
            """;
        const string Across = """
            <DockPanel>
              <Border DockPanel.Dock="Left" Padding="10">
                <RelativePanel>
                  <TextBlock Text="West" />
                  <TextBlock Text="East" RelativePanel.AlignRightWithPanel="True" RelativePanel.AlignBottomWithPanel="True" />
                </RelativePanel>
              </Border>
              <TextBlock Text="Rest" />
            </DockPanel>
            """;
        const string Fitted = """
            <StackPanel Margin="10">
              <RelativePanel HorizontalAlignment="Left">
                <TextBlock Name="Wide" Text="A wide label" />
                <TextBlock Text="Tip" RelativePanel.Below="Wide" RelativePanel.AlignRightWithPanel="True" />
              </RelativePanel>
              <TextBlock Text="Under" />
            </StackPanel>
            """;
        static List<(string Text, double X, double Y)> Places(IEnumerable<LaidOutText> texts) =>
            [.. texts.Where(static text => text.Text is "Foot" or "Body" or "East" or "Rest" or "Tip" or "Under" && text.X < 500 && text.Y < 300)
                .OrderBy(static text => text.Text, StringComparer.Ordinal).Select(static text => (text.Text, text.X, text.Y))];

        foreach (var body in new[] { Down, Across, Fitted })
        {
            var page = await fixture.CompileAsync(body);
            var desktop = Places((await fixture.CaptureInAsync(body, new CaptureOptions("light", 500, 300))).Texts);
            var web = Places(await BrowserLayout.TextsAsync(page, 500, 300));

            Assert.Equal(desktop.Select(static text => text.Text), web.Select(static text => text.Text));
            Assert.All(desktop.Zip(web), pair => Assert.True(Math.Abs(pair.First.X - pair.Second.X) <= 2 && Math.Abs(pair.First.Y - pair.Second.Y) <= 2, $"{pair.First} {pair.Second}"));
        }
    }

    [Fact]
    [Trait("AC", "BUTTONS-344")]
    public async Task AOneLineTextWiderThanItsControlStartsAtItsContentBoxAndIsClippedThereAsync()
    {
        const string Body = """
            <StackPanel Margin="10" Spacing="6" HorizontalAlignment="Left">
              <Button Width="110" FontSize="12" HorizontalContentAlignment="Center" Content="Take off the quote" />
              <Button Width="110" FontSize="12" HorizontalContentAlignment="Center" VerticalContentAlignment="Center" Content="Take off the quote" />
              <ToggleButton Width="110" FontSize="12" HorizontalContentAlignment="Center" Content="Take off the quote" />
              <RepeatButton Width="110" FontSize="12" HorizontalContentAlignment="Right" Content="Take off the quote" />
              <ContentControl Width="110" FontSize="12" HorizontalContentAlignment="Center" Content="Take off the quote a b" />
              <ListBox Width="110"><ListBoxItem HorizontalContentAlignment="Center" Content="Take off the quote" /></ListBox>
              <Button Width="110" FontSize="12" HorizontalContentAlignment="Center"><TextBlock Text="Take off the quote" /></Button>
              <Button Width="110" FontSize="12" Content="Take off the quote" />
              <Label Width="110" FontSize="12" HorizontalContentAlignment="Center" Content="Take off the quote" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = await fixture.CaptureInAsync(Body, new CaptureOptions("light", 300, 340));
        var web = await BrowserLayout.TextsAsync(page, 300, 340);
        var shot = await BrowserLayout.ScreenshotAsync(page, 300, 340);
        int[] buttons = [0, 1, 2, 3, 6, 7];
        static int Padding(byte[] png, LaidOutText text) => Pixels.Dark(png, 112, (int)text.Y, 7, (int)text.Height);

        Assert.Equal(9, desktop.Texts.Length);
        Assert.Equal(desktop.Texts.Select(static text => text.Text), web.Select(static text => text.Text));
        Assert.All(desktop.Texts.Zip(web), pair => Assert.True(Math.Abs(pair.First.X - pair.Second.X) <= 1 && Math.Abs(pair.First.Y - pair.Second.Y) <= 1, $"{pair.First} {pair.Second}"));
        Assert.All(buttons, at => Assert.Equal((0, 0), (Padding(desktop.Png, desktop.Texts[at]), Padding(shot, web[at]))));
    }

    [Fact]
    [Trait("AC", "MEDIA-280")]
    public async Task ABoxShapeDrawnAsSvgFollowsTheSizeAStyleGivesItAsync()
    {
        const string Body = """
            <Border Container.Name="card" Container.Sizing="Width">
              <Border.Styles>
                <Style Selector=":is(Shape).s"><Setter Property="Width" Value="120" /><Setter Property="Height" Value="130" /><Setter Property="VerticalAlignment" Value="Top" /><Setter Property="HorizontalAlignment" Value="Left" /></Style>
                <ContainerQuery Name="card" Query="max-width:500">
                  <Style Selector=":is(Shape).s"><Setter Property="Width" Value="70" /><Setter Property="Height" Value="80" /></Style>
                </ContainerQuery>
              </Border.Styles>
              <StackPanel Orientation="Horizontal" Spacing="10" Margin="10">
                <Ellipse Classes="s"><Ellipse.Fill><RadialGradientBrush GradientOrigin="30%,25%" Center="40%,35%" RadiusX="70%" RadiusY="70%"><GradientStop Offset="0" Color="#FDE68A" /><GradientStop Offset="1" Color="#9A3412" /></RadialGradientBrush></Ellipse.Fill></Ellipse>
                <Rectangle Classes="s" Stroke="Black" StrokeThickness="4"><Rectangle.Fill><LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,100%"><GradientStop Offset="0" Color="Red" /><GradientStop Offset="1" Color="Blue" /></LinearGradientBrush></Rectangle.Fill></Rectangle>
                <Ellipse Classes="s" Stroke="Green" StrokeThickness="4" StrokeDashArray="2,1" Fill="Yellow" />
                <Rectangle Classes="s" StrokeThickness="6" Fill="White"><Rectangle.Stroke><LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,0%"><GradientStop Offset="0" Color="Red" /><GradientStop Offset="1" Color="Blue" /></LinearGradientBrush></Rectangle.Stroke></Rectangle>
              </StackPanel>
            </Border>
            """;
        var page = await fixture.CompileAsync(Body);
        var narrow = Pixels.Differing(await fixture.CaptureAsync(Body, width: 400, height: 160), await BrowserLayout.ScreenshotAsync(page, 400, 160), 400, 160);
        var wide = Pixels.Differing(await fixture.CaptureAsync(Body, width: 600, height: 160), await BrowserLayout.ScreenshotAsync(page, 600, 160), 600, 160);

        Assert.True(page.Reusable, page.Failure);
        Assert.InRange(narrow, 0, 0.02);
        Assert.InRange(wide, 0, 0.02);
    }

    [Fact]
    [Trait("AC", "LAYOUT-247")]
    public async Task ALaterChildSharingAGridCellCoversWhatAnEarlierOneDrawsTransformedAsync()
    {
        const string Body = """
            <Grid Width="300" Height="160" HorizontalAlignment="Left" VerticalAlignment="Top" Margin="10" ColumnDefinitions="*,*">
              <Border Background="White" Grid.ColumnSpan="2">
                <TreeView>
                  <TreeViewItem Header="Bindery" IsExpanded="True"><TreeViewItem Header="Spine" IsExpanded="True"><TreeViewItem Header="Leaf" /></TreeViewItem></TreeViewItem>
                </TreeView>
              </Border>
              <Border Grid.Column="0" Background="Navy" />
            </Grid>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = await fixture.CaptureAsync(Body, width: 160, height: 170);
        var web = await BrowserLayout.ScreenshotAsync(page, 160, 170);

        Assert.Contains("class=\"chev\"", EngineFixture.Body(page), StringComparison.Ordinal);
        Assert.Equal(0, Pixels.Differing(desktop, web, 160, 170, step: 1));
    }

    [Fact]
    [Trait("AC", "LAYOUT-248")]
    public async Task AControlWhoseTypeClipsByDefaultClipsOnTheWebAsync()
    {
        const string Body = """
            <StackPanel Margin="30" Spacing="40" HorizontalAlignment="Left">
              <LayoutTransformControl Width="100" Height="50"><Border Background="Gold" BoxShadow="0 6 18 0 #AA000000" /></LayoutTransformControl>
              <LayoutTransformControl HorizontalAlignment="Left"><LayoutTransformControl.LayoutTransform><ScaleTransform ScaleX="1.5" ScaleY="1.5" /></LayoutTransformControl.LayoutTransform><Border Width="60" Height="30" Background="Gold" BoxShadow="0 6 18 0 #AA000000" /></LayoutTransformControl>
              <Viewbox Width="100" Height="50"><Border Width="100" Height="50" Background="Gold" BoxShadow="0 6 18 0 #AA000000" /></Viewbox>
              <ContentControl Width="100" Height="50"><Border Background="Gold" BoxShadow="0 6 18 0 #AA000000" /></ContentControl>
              <UserControl Width="100" Height="50"><Border Width="140" Background="Gold" /></UserControl>
              <TextBlock Width="100" Height="14" TextWrapping="Wrap" Text="One two three four five six seven eight nine" />
              <LayoutTransformControl ClipToBounds="False" Width="100" Height="50"><Border Background="Gold" BoxShadow="0 6 18 0 #AA000000" /></LayoutTransformControl>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = await fixture.CaptureAsync(Body, width: 300, height: 560);
        var web = await BrowserLayout.ScreenshotAsync(page, 300, 560);

        Assert.InRange(Pixels.Differing(desktop, web, 300, 560), 0, 0.01);
    }

    [Fact]
    [Trait("AC", "MEDIA-281")]
    public async Task AnOpacityMaskOnABoxThatDrawsNothingAroundATextFadesOverTheTextAsync()
    {
        const string Body = """
            <StackPanel Margin="10" Spacing="10" Width="266" HorizontalAlignment="Left">
              <Border Height="76">
                <Border.OpacityMask><LinearGradientBrush StartPoint="0%,0%" EndPoint="0%,100%"><GradientStop Color="Black" Offset="0.55" /><GradientStop Color="Transparent" Offset="1" /></LinearGradientBrush></Border.OpacityMask>
                <TextBlock FontSize="13" Text="Hardly worn walking boots, a little scuffed at the toe, laces replaced." TextWrapping="Wrap" />
              </Border>
              <Border Height="76">
                <Border.OpacityMask><LinearGradientBrush StartPoint="0%,0%" EndPoint="0%,100%"><GradientStop Color="Black" Offset="0.55" /><GradientStop Color="Transparent" Offset="1" /></LinearGradientBrush></Border.OpacityMask>
                <TextBlock FontSize="13" Text="A one-line note here." TextWrapping="Wrap" />
              </Border>
              <Border Height="40" Background="#EEE">
                <Border.OpacityMask><LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,0%"><GradientStop Color="Black" Offset="0" /><GradientStop Color="Transparent" Offset="1" /></LinearGradientBrush></Border.OpacityMask>
                <TextBlock FontSize="13" Text="A box that draws" />
              </Border>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = await fixture.CaptureAsync(Body, width: 300, height: 240);
        var web = await BrowserLayout.ScreenshotAsync(page, 300, 240);
        var other = await fixture.CompileAsync("""
            <StackPanel><Border Height="76" Width="200" HorizontalAlignment="Left">
              <Border.OpacityMask><LinearGradientBrush StartPoint="0%,0%" EndPoint="0%,100%"><GradientStop Color="Black" Offset="0" /><GradientStop Color="Transparent" Offset="1" /></LinearGradientBrush></Border.OpacityMask>
              <StackPanel VerticalAlignment="Top" HorizontalAlignment="Left"><Rectangle Width="60" Height="20" Fill="Red" /></StackPanel>
            </Border></StackPanel>
            """);

        Assert.True(page.Reusable, page.Failure);
        static (int First, int Second, int Top, int Bottom) Ink(byte[] png) => (Pixels.Dark(png, 10, 10, 260, 14), Pixels.Dark(png, 10, 26, 260, 16), Pixels.Dark(png, 10, 96, 260, 8), Pixels.Dark(png, 10, 104, 260, 8));
        static (bool Second, bool Single) Faded(byte[] png) => Ink(png) is var ink ? (ink.Second < 0.3 * ink.First, ink.Bottom < 1.4 * ink.Top) : default;

        Assert.Equal((true, true), Faded(desktop));
        Assert.Equal((true, true), Faded(web));
        Assert.Empty(page.Warnings);
        Assert.Contains(other.Warnings, static warning => warning.Contains("the OpacityMask of a Border that draws nothing of its own is mapped by Avalonia to the bounds of what its children draw and by the web to its box", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "MEDIA-282")]
    public async Task AViewboxIsFittedToItsRoomWithoutTheScrollbarItsUnscaledChildWouldCauseAsync()
    {
        const string Body = """
            <StackPanel>
              <Border Height="180" Background="#EEEEEE" />
              <Viewbox StretchDirection="DownOnly" HorizontalAlignment="Left">
                <Canvas Width="460" Height="130"><Rectangle Width="460" Height="130" Fill="Navy" /><TextBlock Text="{Binding Name}" Foreground="White" /></Canvas>
              </Viewbox>
            </StackPanel>
            """;
        var model = new Models.Crew();
        var page = await fixture.CompileAsync(Body, model);
        using var playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"], IgnoreDefaultArgs = ["--hide-scrollbars"] });
        var tab = await BrowserLayout.ShowAsync(browser, page, EngineFixture.Body(page, model), new() { ViewportSize = new() { Width = 390, Height = 300 } });
        await tab.AddScriptTagAsync(new() { Content = System.Text.Encoding.UTF8.GetString(Aioros.Targets.Ssr.Documents.FitScript.Bytes.Span), Type = "module" });
        await tab.WaitForFunctionAsync("() => document.querySelector('[data-aioros-fit]').firstElementChild.style.transform.includes('scale')", null, new() { PollingInterval = 20, Timeout = 10000 });
        await tab.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");
        var drawn = await tab.EvaluateAsync<double[]>("() => [document.querySelector('[data-aioros-fit]').firstElementChild.getBoundingClientRect().width, document.documentElement.clientWidth]");
        var web = await tab.ScreenshotAsync();
        var desktop = await fixture.CaptureAsync(Body, model, 390, 300);
        static int Navy(byte[] png) => Enumerable.Range(0, 300).Count(y => Pixels.At(png, 380, y) is { R: < 40, B: > 90 });

        Assert.True(page.Reusable, page.Failure);
        Assert.Equal(390, drawn[1]);
        Assert.InRange(drawn[0], 389, 390);
        Assert.InRange(Navy(web), Navy(desktop) - 1, Navy(desktop) + 1);
    }

    [Fact]
    [Trait("AC", "ENGINE-995")]
    public async Task AHiddenFieldUnderABoundDataContextTravelsInThatContextAsync()
    {
        const string Body = """
            <StackPanel DataContext="{Binding Current}" x:DataType="m:Commission" IsVisible="{Binding $parent[UserControl].((m:BookingDesk)DataContext).HasCurrent}">
              <AutoCompleteBox ItemsSource="{Binding $parent[UserControl].((m:BookingDesk)DataContext).Cloths}" Text="{Binding Cloth}" />
              <MaskedTextBox Mask="QR-0000" Text="{Binding Ref}" />
              <TextBox Text="{Binding Note}" />
            </StackPanel>
            """;
        var page = await fixture.PlansLikeAvaloniaAsync(Body, new Models.BookingDesk(), new Models.BookingDesk { Current = new Models.Commission() });
        fixture.Sources.Override("Pages/desk/Page.axaml", ControlHarness.Xaml(Body, nameof(Models.BookingDesk)));
        var routed = await fixture.RenderAsync(new Aioros.Pages.PageDefinition("/desk", "Pages/desk/Page.axaml", _ => null, [new Aioros.Pages.LayoutDefinition("Pages/PlainShell/Layout.axaml", _ => null)]), "light", null, new Models.BookingDesk { Current = new Models.Commission() });
        var empty = EngineFixture.Body(page, new Models.BookingDesk());
        var picked = EngineFixture.Body(page, new Models.BookingDesk { Current = new Models.Commission() });
        var states = System.Text.RegularExpressions.Regex.Matches(picked, "<input type=\"hidden\" name=\"(_s[0-9]+)\" value=\"([^\"]*)\">").Select(static match => (match.Groups[1].Value, match.Groups[2].Value)).ToArray();
        var posted = new Models.BookingDesk { Current = new Models.Commission { Cloth = "Buckram", Ref = "QR-0000", Note = "-" } };
        var status = await PlanForms.ApplyAsync(page.Plan, [posted], Names.On(page, posted, [.. states.Select(static state => state.Item1 == "_s0" ? (state.Item1, "Silk") : state)]), new Plans.AdapterSlotResolver());

        Assert.True(routed.Reusable, routed.Failure);
        Assert.Equal(3, System.Text.RegularExpressions.Regex.Count(empty, "<input type=\"hidden\" name=\"_s[0-9]\" value=\"\">"));
        Assert.Equal([("_s0", "Linen"), ("_s1", "QR-1234"), ("_s2", "Rush")], states);
        Assert.Equal((PostStatus?)PostStatus.Rendered, status);
        Assert.Equal(("Silk", "QR-1234", "Rush"), (posted.Current.Cloth, posted.Current.Ref, posted.Current.Note));
    }

    [Fact]
    [Trait("AC", "MEDIA-283")]
    public async Task ABoxShapeFilledByTheModelsDiagonalGradientIsPlannedAsAvaloniaDrawsItAsync()
    {
        const string Body = """
            <Viewbox StretchDirection="DownOnly" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Canvas Width="300" Height="120">
                <Rectangle Canvas.Left="10" Canvas.Top="10" Width="160" Height="50" Fill="{Binding Selected.Style, Converter={x:Static m:StoneFaces.Face}}" />
                <Ellipse Canvas.Left="190" Canvas.Top="10" Width="100" Height="40" Stroke="{Binding Selected.Style, Converter={x:Static m:StoneFaces.Face}}" StrokeThickness="8" />
              </Canvas>
            </Viewbox>
            """;
        var page = await fixture.PlansLikeAvaloniaAsync(Body, Models.Rack.Red, Models.Rack.White);

        foreach (var model in new[] { Models.Rack.Red, Models.Rack.White })
        {
            var desktop = await fixture.CaptureAsync(Body, model, 300, 120);
            var web = await BrowserLayout.ScreenshotAsync(page, EngineFixture.Body(page, model), 300, 120);
            Assert.InRange(Pixels.Differing(desktop, web, 300, 120, step: 1, tolerance: 24), 0, 0.01);
        }
    }

    [Fact]
    [Trait("AC", "ITEMS-390")]
    public async Task ARepeatersItemsTakeAContainerQuerysLooksInEveryStateAsync()
    {
        const string Body = """
            <DockPanel Container.Name="r" Container.Sizing="Width">
              <DockPanel.Styles>
                <Style Selector="Border.note"><Setter Property="Height" Value="76" /></Style>
                <ContainerQuery Name="r" Query="max-width:760"><Style Selector="Border.note"><Setter Property="Height" Value="52" /></Style></ContainerQuery>
              </DockPanel.Styles>
              <Border DockPanel.Dock="Top" Height="60" />
              <TabControl Margin="24,0,24,16">
                <TabItem Header="Rail">
                  <DockPanel>
                    <StackPanel DockPanel.Dock="Top" Height="80" />
                    <ScrollViewer>
                      <ItemsRepeater ItemsSource="{Binding All}">
                        <ItemsRepeater.Layout><UniformGridLayout MinItemWidth="250" MinItemHeight="200" MinColumnSpacing="12" MinRowSpacing="12" ItemsStretch="Fill" /></ItemsRepeater.Layout>
                        <ItemsRepeater.ItemTemplate>
                          <DataTemplate x:DataType="m:Bottle">
                            <Border Background="#eee" Padding="14"><DockPanel><CheckBox DockPanel.Dock="Bottom" Content="Gift" /><StackPanel><TextBlock Text="{Binding Name}" /><Border Classes="note" Background="Navy"><TextBlock Text="{Binding Style}" Foreground="White" /></Border></StackPanel></DockPanel></Border>
                          </DataTemplate>
                        </ItemsRepeater.ItemTemplate>
                      </ItemsRepeater>
                    </ScrollViewer>
                  </DockPanel>
                </TabItem>
                <TabItem Header="Guide"><TextBlock Text="g" /></TabItem>
              </TabControl>
            </DockPanel>
            """;
        var model = new Models.Rack(new("A", "Red"), [.. Enumerable.Range(0, 8).Select(static index => new Models.Bottle("Bottle " + index, "Red"))]);

        var page = await fixture.PlansLikeAvaloniaAsync(Body, model);

        var notes = System.Text.RegularExpressions.Regex.Matches(EngineFixture.Body(page, model), "Bottle [0-9]</div><div class=\"c ([a-z0-9]+)\"").Select(static match => match.Groups[1].Value).ToList();

        Assert.Equal(8, notes.Count);
        Assert.Single(notes.Distinct());
        Assert.Contains($"@container a-r (max-width:760px){{.{notes[0]}.{notes[0]}{{height:52px;", page.Css, StringComparison.Ordinal);
    }
}
