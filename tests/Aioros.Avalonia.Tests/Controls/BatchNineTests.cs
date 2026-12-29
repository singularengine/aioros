using Avalonia.Controls;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Hosting;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>What the lab's control batch 9 found: Temper, Piste, Tumbler, Splice, Gather, Cornet.</summary>
public sealed class BatchNineTests(EngineFixture fixture)
{
    private static readonly string[] Keys = ["ArrowUp", "ArrowDown", "a"];

    private const string Cents = """<NumericUpDown FormatString="+0;-0;0" Minimum="-50" Maximum="50" Increment="1" Value="{Binding Quantity}" {0} />""";

    [Fact]
    [Trait("AC", "TEXT-235")]
    public async Task ANumberBoxWhoseFormatTheNumberInputCannotShowStepsWithItsSpinnerAsync()
    {
        var body = Cents.Replace("{0}", string.Empty, StringComparison.Ordinal);
        var page = await fixture.CompileAsync(body, new Order { Quantity = -18m });
        var html = ControlHarness.OrdinalBody(page, new Order { Quantity = -18m });
        var top = await fixture.OrdinalHtmlAsync(body, new Order { Quantity = 50m });
        var planned = ControlHarness.OrdinalBody(page, new Order { Quantity = 50m });
        var locked = await fixture.OrdinalHtmlAsync(Cents.Replace("{0}", "IsReadOnly=\"True\"", StringComparison.Ordinal), new Order { Quantity = -18m });
        var bare = await fixture.OrdinalHtmlAsync(Cents.Replace("{0}", "ShowButtonSpinner=\"False\"", StringComparison.Ordinal), new Order { Quantity = -18m });
        var cents = new Order { Quantity = -18m };
        await fixture.PostInOrderAsync(body, cents, ("f0", "-18"), ("f1", "increase"));
        var once = await fixture.PostInOrderAsync(body, cents, ("f0", "-17"), ("f1", "increase"));
        var twice = cents.Quantity;
        var back = await fixture.PostInOrderAsync(body, cents, ("f0", "-16"), ("f1", "decrease"));
        var full = new Order { Quantity = 50m };
        await fixture.PostInOrderAsync(body, full, ("f0", "+50"), ("f1", "increase"));
        var kept = new Order { Quantity = -18m };
        await fixture.PostInOrderAsync(Cents.Replace("{0}", "IsReadOnly=\"True\"", StringComparison.Ordinal), kept, ("f0", "-18"), ("f1", "increase"));

        Assert.True(page.Reusable, page.Failure);
        Assert.Equal(top, planned);
        Assert.Matches("<input type=\"text\" inputmode=\"decimal\" role=\"spinbutton\"[^>]* name=\"f0\"[^>]* aria-valuenow=\"-18\" aria-valuemin=\"-50\" aria-valuemax=\"50\"[^>]* value=\"-18\">"
            + "<button type=\"submit\" name=\"f1\" value=\"increase\" tabindex=\"-1\" aria-label=\"Increase\"[^>]*>.*?</button><button type=\"submit\" name=\"f1\" value=\"decrease\" tabindex=\"-1\" aria-label=\"Decrease\"[^>]*>", html);
        Assert.DoesNotMatch("<button[^>]* disabled", html);
        Assert.Matches("value=\"increase\"[^>]* disabled[^>]*>", top);
        Assert.DoesNotMatch("value=\"decrease\"[^>]* disabled[^>]*>", top);
        Assert.Equal(2, Regex.Count(locked, "<button[^>]* disabled"));
        Assert.Equal(2, Regex.Count(bare, "<button[^>]* hidden"));
        Assert.Equal((-16m, -17m, 50m, -18m), (twice, cents.Quantity, full.Quantity, kept.Quantity));
        Assert.Contains("value=\"-16\">", ControlHarness.OrdinalBody(once.Page!, new Order { Quantity = -16m }), StringComparison.Ordinal);
        Assert.Contains("value=\"-17\">", ControlHarness.OrdinalBody(back.Page!, new Order { Quantity = -17m }), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "TEXT-236")]
    public async Task TheArrowKeysStepAFormattedNumberBoxAsync()
    {
        var page = await fixture.CompileAsync(Cents.Replace("{0}", string.Empty, StringComparison.Ordinal), new Order { Quantity = -18m });
        var pressed = await BrowserLayout.ClockedAsync(page, 400, 200, [Aioros.Targets.Ssr.Documents.KeyboardScript.Bytes], async tab =>
        {
            await tab.EvaluateAsync("() => { window.clicks = []; document.addEventListener('click', e => { const b = e.target.closest('button'); b && (window.clicks.push(b.value), e.preventDefault()); }, true); }");
            await tab.FocusAsync("input[role=spinbutton]");
            var kept = new List<string>();
            foreach (var key in Keys)
            {
                await tab.Keyboard.DownAsync(key);
                kept.Add(await tab.EvaluateAsync<string>("() => window.clicks.join() + '|' + document.activeElement.getAttribute('role')"));
            }

            return kept;
        });

        Assert.Equal(["increase|spinbutton", "increase,decrease|spinbutton", "increase,decrease|spinbutton"], pressed);
    }

    [Fact]
    [Trait("AC", "TEXT-237")]
    public async Task AFieldWithNoWidthThatIsNotStretchedIsAsWideAsItsTextAsync()
    {
        static string Fields(string notes) => $$"""
            <StackPanel Width="900" Spacing="8" HorizontalAlignment="Left" VerticalAlignment="Top">
              <TextBox Text="{{notes}}" AcceptsReturn="True" TextWrapping="Wrap" MaxWidth="520" Height="160" HorizontalAlignment="Left" />
              <TextBox Text="Second cornet" HorizontalAlignment="Left" />
              <TextBox Text="Stretched" />
            </StackPanel>
            """;
        const string Script = "() => [...document.querySelectorAll('input,textarea')].map(e => Math.round(e.getBoundingClientRect().width)).join(',')";
        var widths = new List<(double[] Desktop, double[] Web)>();
        foreach (var notes in new[] { "The second cornet part is torn at bar 40.", string.Concat(Enumerable.Repeat("Order a replacement part from the library. ", 4)) })
        {
            var body = Fields(notes);
            var desktop = await fixture.Host.InvokeAsync(() => Laid(body), TestContext.Current.CancellationToken);
            var web = (await BrowserLayout.EvaluateAsync(await fixture.CompileAsync(body), 1000, 600, Script)).Split(',').Select(static width => double.Parse(width, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            widths.Add((desktop, web));
        }

        var (shortNotes, longNotes) = (widths[0], widths[1]);
        Assert.InRange(shortNotes.Desktop[0], 200, 500);
        Assert.All(shortNotes.Desktop.Zip(shortNotes.Web), pair => Assert.InRange(pair.Second, pair.First - 4, pair.First + 4));
        Assert.Equal(900, shortNotes.Web[2]);
        Assert.Equal(520, longNotes.Web[0]);
        Assert.InRange(longNotes.Desktop[0], 512, 520);
    }

    private static double[] Laid(string body)
    {
        var root = new XamlSources(typeof(TestApp).Assembly).Parse(ControlHarness.Xaml(body, nameof(Order)));
        var window = new Window { Width = 1000, Height = 600, Content = root };
        window.Show();
        window.UpdateLayout();
        var laid = root.GetVisualDescendants().OfType<TextBox>().Select(static box => box.Bounds.Width).ToArray();
        window.Close();
        return laid;
    }

    [Fact]
    [Trait("AC", "BUTTONS-342")]
    public async Task ASplitButtonDrawsItsOpenLookWhileItsFlyoutIsOpenAsync()
    {
        const string Body = """
            <StackPanel Spacing="40" Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top">
              <StackPanel.Styles>
                <Style Selector="DropDownButton:flyout-open"><Setter Property="Background" Value="Red" /></Style>
              </StackPanel.Styles>
              <SplitButton Content="Fire"><SplitButton.Flyout><MenuFlyout><MenuItem Header="Low" /></MenuFlyout></SplitButton.Flyout></SplitButton>
              <ToggleSplitButton Content="Bold" IsChecked="True"><ToggleSplitButton.Flyout><MenuFlyout><MenuItem Header="Heavy" /></MenuFlyout></ToggleSplitButton.Flyout></ToggleSplitButton>
              <DropDownButton Content="Sort"><DropDownButton.Flyout><MenuFlyout><MenuItem Header="Name" /></MenuFlyout></DropDownButton.Flyout></DropDownButton>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        string[] keys = ["SplitButtonBackgroundPressed", "SplitButtonBorderBrushPressed", "SplitButtonForegroundPressed", "SplitButtonBackgroundCheckedPressed", "SplitButtonBorderBrushCheckedPressed", "SplitButtonForegroundCheckedPressed"];
        var paints = new List<string>();
        foreach (var key in keys)
        {
            paints.Add(await ColorAsync(key));
        }

        var looks = await BrowserLayout.ClockedAsync(page, 400, 400, [], async tab =>
        {
            const string Read = """
                ([at, colors]) => { const probe = document.createElement('i'); document.body.append(probe);
                  const norm = c => { probe.style.color = c; return getComputedStyle(probe).color; };
                  const parts = [...document.querySelectorAll('[popovertarget]')][at].parentElement.querySelectorAll(':scope>:is(button,label)');
                  const want = colors.map(norm); probe.remove();
                  return [...parts].map(p => { const s = getComputedStyle(p); return [s.backgroundColor, s.borderTopColor, s.color].map((c, k) => c == want[k] ? 'theme' : c).join(); }).join('|'); }
                """;
            var read = new List<string>();
            for (var at = 0; at < 2; at++)
            {
                var colors = paints.Skip(at * 3).Take(3).ToArray();
                read.Add(await tab.EvaluateAsync<string>(Read, new object[] { at, colors }));
                await tab.Locator("[popovertarget]").Nth(at).ClickAsync();
                await tab.WaitForFunctionAsync("() => document.querySelector(':popover-open')");
                read.Add(await tab.EvaluateAsync<string>(Read, new object[] { at, colors }));
                await tab.Keyboard.PressAsync("Escape");
                await tab.WaitForFunctionAsync("() => !document.querySelector(':popover-open')");
            }

            var drop = tab.Locator("button[popovertarget]").Nth(2);
            read.Add(await drop.EvaluateAsync<string>("b => getComputedStyle(b).backgroundColor"));
            await drop.ClickAsync();
            await tab.WaitForFunctionAsync("() => document.querySelector(':popover-open')");
            await tab.Mouse.MoveAsync(390, 390);
            read.Add(await drop.EvaluateAsync<string>("b => getComputedStyle(b).backgroundColor"));
            return read;
        });

        Assert.Equal("theme,theme,theme|theme,theme,theme", looks[1]);
        Assert.Equal("theme,theme,theme|theme,theme,theme", looks[3]);
        Assert.All(new[] { looks[0], looks[2] }, rest => Assert.DoesNotMatch("^theme,|\\|theme,", rest));
        Assert.NotEqual("rgb(255, 0, 0)", looks[4]);
        Assert.Equal("rgb(255, 0, 0)", looks[5]);
    }

    [Fact]
    [Trait("AC", "ITEMS-388")]
    public async Task AComboBoxWhoseItemsTakeAnImplicitDataTemplateShowsWhatTheTemplateShowsAsync()
    {
        const string Named = """
            <StackPanel Margin="12" Width="260" HorizontalAlignment="Left">
              <StackPanel.DataTemplates><DataTemplate DataType="m:LabCourse"><TextBlock Text="{Binding Name}" /></DataTemplate></StackPanel.DataTemplates>
              <ComboBox ItemsSource="{Binding Courses}" SelectedItem="{Binding Picked}" HorizontalAlignment="Stretch" />
            </StackPanel>
            """;
        const string Priced = """
            <StackPanel Margin="12" Width="260" HorizontalAlignment="Left">
              <StackPanel.DataTemplates>
                <DataTemplate DataType="m:LabCourse"><StackPanel Orientation="Horizontal" Spacing="8"><TextBlock Text="{Binding Name}" /><TextBlock Text="{Binding Price}" Foreground="Gray" /></StackPanel></DataTemplate>
              </StackPanel.DataTemplates>
              <ComboBox ItemsSource="{Binding Courses}" SelectedItem="{Binding Picked}" HorizontalAlignment="Stretch" />
            </StackPanel>
            """;
        var built = new LabMenu();
        built.Picked = built.Courses[0];
        var other = new LabMenu { Courses = [new(0, "Evening: a cup", 30), new(1, "Week: a lamp", 400)] };
        other.Picked = other.Courses[1];
        var named = await fixture.CompileAsync(Named, built);
        var priced = await fixture.CompileAsync(Priced, built);
        var names = EngineFixture.Body(named, other);
        var prices = EngineFixture.Body(priced, other);

        Assert.True(named.Reusable, named.Failure);
        Assert.True(priced.Reusable, priced.Failure);
        Assert.Equal(await fixture.HtmlAsync(Named, other), names);
        Assert.Equal(await fixture.HtmlAsync(Priced, other), prices);
        Assert.Matches("<option value=\"0\">Evening: a cup</option><option value=\"1\" selected>Week: a lamp</option>", names);
        Assert.DoesNotContain("LabCourse {", names + prices, StringComparison.Ordinal);
        Assert.Matches("<option value=\"1\" selected><div[^>]*><div[^>]*>Week: a lamp</div><div[^>]*>400</div></div></option>", prices);
    }

    [Fact]
    [Trait("AC", "BUTTONS-343")]
    public async Task ContentAlignedInAButtonIsNeverWiderThanTheButtonAsync()
    {
        const string Venue = """<StackPanel><TextBlock Text="Kids' club: Origami" TextTrimming="CharacterEllipsis" /></StackPanel>""";
        var body = $$"""
            <StackPanel Spacing="8" Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Button Width="82" HorizontalContentAlignment="Left">{{Venue}}</Button>
              <Button Width="82" HorizontalContentAlignment="Center">{{Venue}}</Button>
              <Button Width="82" HorizontalContentAlignment="Right">{{Venue}}</Button>
              <ToggleButton Width="82" HorizontalContentAlignment="Left">{{Venue}}</ToggleButton>
              <Button HorizontalContentAlignment="Left" Width="82"><Border Width="120" Height="10" Background="Red" /></Button>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(body);
        var desktop = (await fixture.CaptureInAsync(body, new CaptureOptions("light", 300, 300))).Texts.Where(static text => text.Text.StartsWith("Kids", StringComparison.Ordinal)).Select(static text => text.X).ToList();
        var web = await BrowserLayout.EvaluateAsync(page, 300, 300, """
            () => [...document.querySelectorAll('button,label')].map(b => {
              const s = getComputedStyle(b), right = b.getBoundingClientRect().right - parseFloat(s.paddingRight) - parseFloat(s.borderRightWidth);
              const t = [...b.querySelectorAll('*')].find(e => e.childElementCount == 0 && e.textContent.startsWith('Kids'));
              if (!t) { const r = b.querySelector('div:not(:has(*))'); return 'box ' + Math.round(r.getBoundingClientRect().width); }
              const r = t.getBoundingClientRect();
              return [Math.round(r.left * 10) / 10, r.right <= right + 0.5, t.scrollWidth > t.clientWidth].join(' ');
            }).join('|')
            """);
        var rows = web.Split('|');

        Assert.Equal(4, desktop.Count);
        Assert.Equal("box 120", rows[4]);
        Assert.All(rows.Take(4).Select((row, at) => (Row: row, Desktop: desktop[at], Off: at is 1 or 2 ? 6.0 : 2.0)), pair =>
        {
            var cells = pair.Row.Split(' ');
            Assert.Equal("true true", cells[1] + " " + cells[2]);
            Assert.InRange(double.Parse(cells[0], System.Globalization.CultureInfo.InvariantCulture), pair.Desktop - pair.Off, pair.Desktop + pair.Off);
        });
    }

    private async Task<string> ColorAsync(string key) =>
        await fixture.Engine.DispatchAsync(
            () => global::Avalonia.Application.Current!.TryFindResource(key, global::Avalonia.Styling.ThemeVariant.Light, out var value) && value is global::Avalonia.Media.IBrush brush
                ? Aioros.Avalonia.Html.Looks.CssValues.Paint(brush) ?? "transparent"
                : throw new InvalidOperationException(key),
            TestContext.Current.CancellationToken);

    [Fact]
    [Trait("AC", "ENGINE-994")]
    public async Task AButtonAStyleDisablesUnderABoundClassIsPlannedDisabledThereAsync()
    {
        const string Body = """
            <StackPanel x:Name="Root">
              <StackPanel.Styles>
                <Style Selector="Border.session.full Button.hold">
                  <Setter Property="IsEnabled" Value="False" />
                </Style>
              </StackPanel.Styles>
              <ItemsControl ItemsSource="{Binding Sessions}">
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="m:LabSession">
                    <Border Classes="session" Classes.full="{Binding IsFull}">
                      <StackPanel>
                        <TextBlock Text="{Binding Time}" />
                        <Button Classes="hold" Content="Hold a seat" Command="{Binding #Root.((m:LabSessions)DataContext).HoldCommand}" CommandParameter="{Binding}" />
                      </StackPanel>
                    </Border>
                  </DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body, LabSessions.OneFull());
        var planned = ControlHarness.OrdinalBody(page, LabSessions.TwoFull());
        var desktop = await fixture.OrdinalHtmlAsync(Body, LabSessions.TwoFull());
        var buttons = Regex.Matches(planned, "<button[^>]*>").Select(static button => button.Value.Contains(" disabled", StringComparison.Ordinal)).ToList();
        var pressed = Regex.Matches(EngineFixture.Body(page, LabSessions.TwoFull()), "name=\"_btn\" value=\"([^\"]+)\"").Select(static press => press.Groups[1].Value).ToList();
        var held = LabSessions.TwoFull();
        var form = System.Collections.Immutable.ImmutableDictionary<string, string>.Empty.Add("_btn", pressed[0])
            .Add("_shape", Regex.Match(EngineFixture.Body(page, held), "name=\"_shape\" value=\"([^\"]*)\"").Groups[1].Value);
        var status = await PlanForms.ApplyAsync(page.Plan, [held], form, new Plans.AdapterSlotResolver());

        Assert.True(page.Reusable, page.Failure);
        Assert.Equal(desktop, planned);
        Assert.Equal([true, false, true], buttons);
        Assert.Equal(PostStatus.Conflict, status);
        Assert.Null(held.Holding);
    }

    [Fact]
    [Trait("AC", "LAYOUT-245")]
    public async Task AUniformGridIsAsWideAsTheRoomItIsGivenAsync()
    {
        const string Body = """
            <StackPanel>
              <StackPanel MaxWidth="900" HorizontalAlignment="Left">
                <TextBlock Text="Sessions" />
                <ItemsRepeater ItemsSource="{Binding Sessions}">
                  <ItemsRepeater.Layout><UniformGridLayout MinItemWidth="200" MinColumnSpacing="12" ItemsStretch="Fill" /></ItemsRepeater.Layout>
                  <ItemsRepeater.ItemTemplate><DataTemplate x:DataType="m:LabSession"><Border Height="40" Background="#ddd"><TextBlock Text="{Binding Time}" /></Border></DataTemplate></ItemsRepeater.ItemTemplate>
                </ItemsRepeater>
              </StackPanel>
              <ItemsRepeater ItemsSource="{Binding Sessions}" Margin="32,0">
                <ItemsRepeater.Layout><UniformGridLayout MinItemWidth="250" MinColumnSpacing="14" ItemsStretch="Fill" /></ItemsRepeater.Layout>
                <ItemsRepeater.ItemTemplate><DataTemplate x:DataType="m:LabSession"><Border Height="40" Background="#ddd"><TextBlock Text="{Binding Time}" /></Border></DataTemplate></ItemsRepeater.ItemTemplate>
              </ItemsRepeater>
              <StackPanel Orientation="Horizontal" HorizontalAlignment="Left">
                <ItemsRepeater ItemsSource="{Binding Sessions}">
                  <ItemsRepeater.Layout><UniformGridLayout MinItemWidth="100" MinColumnSpacing="12" ItemsStretch="Fill" /></ItemsRepeater.Layout>
                  <ItemsRepeater.ItemTemplate><DataTemplate x:DataType="m:LabSession"><Border Height="40" Background="#ddd"><TextBlock Text="{Binding Time}" /></Border></DataTemplate></ItemsRepeater.ItemTemplate>
                </ItemsRepeater>
              </StackPanel>
            </StackPanel>
            """;
        static string Desktop()
        {
            var root = new XamlSources(typeof(TestApp).Assembly).Parse(ControlHarness.Xaml(Body, nameof(LabSessions)));
            root.DataContext = LabSessions.Six();
            var window = new Window { Width = 1200, Height = 600, Content = root };
            window.Show();
            window.UpdateLayout();
            var laid = string.Join(' ', root.GetVisualDescendants().OfType<ItemsRepeater>().Select(static repeater =>
                $"{Math.Round(repeater.Bounds.Width)}:{repeater.GetVisualChildren().OfType<Control>().Count(child => Math.Abs(child.Bounds.Y) < 1)}"));
            window.Close();
            return laid;
        }

        var desktop = await fixture.Host.InvokeAsync(Desktop, TestContext.Current.CancellationToken);
        var page = await fixture.CompileAsync(Body, LabSessions.Six());
        var web = await BrowserLayout.EvaluateAsync(page, EngineFixture.Body(page, LabSessions.Six()), 1200, 600, """
            () => [...document.querySelectorAll('[role=list]')].map(l => { const r = l.getBoundingClientRect(), items = [...l.children].map(c => c.getAttribute("role") === "listitem" ? c.firstElementChild : c).filter(Boolean);
              return Math.round(r.width) + ':' + items.filter(i => Math.abs(i.getBoundingClientRect().top - items[0].getBoundingClientRect().top) < 1).length; }).join(' ')
            """);

        Assert.Equal("900:4 1136:4 660:6", desktop);
        Assert.Equal(desktop, web);
    }

    [Fact]
    [Trait("AC", "ITEMS-389")]
    public async Task EveryItemOfAListThatCentresItsContentIsBoundedAlikeAsync()
    {
        const string Body = """
            <ListBox ItemsSource="{Binding Sessions}" Width="300">
              <ListBox.Styles>
                <Style Selector="ListBoxItem">
                  <Setter Property="HorizontalContentAlignment" Value="Center" />
                </Style>
              </ListBox.Styles>
              <ListBox.ItemTemplate>
                <DataTemplate x:DataType="m:LabSession"><TextBlock Text="{Binding Time}" /></DataTemplate>
              </ListBox.ItemTemplate>
            </ListBox>
            """;
        var page = await fixture.CompileAsync(Body, LabSessions.OneFull());
        var planned = ControlHarness.OrdinalBody(page, LabSessions.Six());
        var desktop = await fixture.OrdinalHtmlAsync(Body, LabSessions.Six());
        var texts = Regex.Matches(desktop, "<div class=\"([^\"]+)\">\\d\\d:\\d\\d</div>").Select(static text => text.Groups[1].Value).ToList();

        Assert.True(page.Reusable, page.Failure);
        Assert.Equal(desktop, planned);
        Assert.Equal(6, texts.Count);
        Assert.Single(texts.Distinct(StringComparer.Ordinal));
    }
}
