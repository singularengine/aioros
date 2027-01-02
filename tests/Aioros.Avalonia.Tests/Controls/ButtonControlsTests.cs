using System.Text.RegularExpressions;
using Aioros.Avalonia.Html;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class ButtonControlsTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "BUTTONS-123")]
    public async Task StackedLinesInAButtonStartAtItsLeftAsync()
    {
        const string Body = """
            <Button Width="240" HorizontalContentAlignment="Stretch">
              <Button.Template>
                <ControlTemplate>
                  <Panel>
                    <Border Name="PART_Border" Padding="8,6">
                      <DockPanel>
                        <ContentPresenter Name="PART_ContentPresenter" Content="{TemplateBinding Content}" HorizontalContentAlignment="{TemplateBinding HorizontalContentAlignment}" />
                      </DockPanel>
                    </Border>
                  </Panel>
                </ControlTemplate>
              </Button.Template>
              <Button.Flyout><MenuFlyout><MenuItem Header="Account" /></MenuFlyout></Button.Flyout>
              <DockPanel>
                <Border DockPanel.Dock="Right" Width="16" Height="16" Margin="8,0,0,0" />
                <Border Width="32" Height="32" />
                <StackPanel Margin="8,0,0,0" VerticalAlignment="Center">
                  <TextBlock Text="shadcn" FontWeight="Medium" TextTrimming="CharacterEllipsis" />
                  <TextBlock Text="m@example.com" FontSize="12" TextTrimming="CharacterEllipsis" />
                </StackPanel>
              </DockPanel>
            </Button>
            """;
        var desktop = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", 400, 200))).Texts;
        var web = await BrowserLayout.TextsAsync(await fixture.CompileAsync(Body), 400, 200);
        static double Offset(System.Collections.Immutable.ImmutableArray<LaidOutText> texts) =>
            texts.Single(text => text.Text == "shadcn").X - texts.Single(text => text.Text == "m@example.com").X;

        Assert.Equal(0, Offset(desktop), 1);
        Assert.Equal(0, Offset(web), 1);
    }

    [Fact]
    [Trait("AC", "BUTTONS-01")]
    public async Task ButtonsSubmitTheirCommandAsync()
    {
        var html = await fixture.OrdinalHtmlAsync("""
            <StackPanel>
              <Button Content="Ping" Command="{Binding PingCommand}" CommandParameter="7" />
              <Button Content="Off" IsEnabled="False" />
            </StackPanel>
            """, new Profile());

        Assert.Matches("<button type=\"submit\" name=\"_btn\" value=\"0\\|7\" class=\"[^\"]+\">Ping</button>", html);
        Assert.Matches("<button type=\"submit\" name=\"_btn\" value=\"1\\|\" class=\"[^\"]+\" disabled>Off</button>", html);
    }

    [Fact]
    [Trait("AC", "BUTTONS-02")]
    public async Task HyperlinkButtonsAreLinksAsync()
    {
        var page = await fixture.CompileAsync("""<HyperlinkButton NavigateUri="https://avaloniaui.net/" Content="Avalonia" Foreground="#123456" />""");

        Assert.Matches("<a href=\"https://avaloniaui.net/\" class=\"lk [s0-9a-f ]*k[0-9a-f]+\">Avalonia</a>", EngineFixture.Body(page));
        Assert.Contains("color:#123456;", page.Css, StringComparison.Ordinal);
        Assert.Contains("text-decoration:underline;", page.Css, StringComparison.Ordinal);
        Assert.Matches("padding:[0-9.]+px", page.Css);
    }

    [Fact]
    [Trait("AC", "BUTTONS-03")]
    public async Task CheckBoxesAreCheckboxesAsync()
    {
        var profile = new Profile();
        const string Body = """<CheckBox Content="Agree" IsChecked="{Binding Agree}" />""";

        var html = await fixture.OrdinalHtmlAsync(Body, profile);
        await fixture.PostInOrderAsync(Body, profile);

        Assert.Matches("<label class=\"[^\"]+\"><input type=\"checkbox\" name=\"f0\" value=\"on\" data-change checked>Agree</label>", html);
        Assert.False(profile.Agree);
    }

    [Fact]
    [Trait("AC", "BUTTONS-04")]
    public async Task PopoverButtonsAreNotFieldsAsync()
    {
        var html = await fixture.OrdinalHtmlAsync("""
            <StackPanel>
              <Button a:Web.Toggles="nav" Content="Menu" />
              <Button Content="Account">
                <Button.Flyout>
                  <MenuFlyout>
                    <MenuItem Header="Profile" a:Web.Href="/profile" />
                  </MenuFlyout>
                </Button.Flyout>
              </Button>
              <TextBox Text="first field" />
            </StackPanel>
            """);

        Assert.Matches("<button type=\"button\" popovertarget=\"nav\" class=\"[^\"]+\">Menu</button>", html);
        Assert.Matches("<button type=\"button\" popovertarget=\"m1\" class=\"[^\"]+\" style=\"anchor-name:--m1\">Account</button><div popover id=\"m1\" role=\"menu\" data-aioros-overlay data-aioros-outside=\"close\" class=\"menu k[0-9a-f]+\"", html);
        Assert.Matches("<a role=\"menuitem\" tabindex=\"-1\" class=\"mi [^\"]+\" href=\"/profile\"><span class=\"mh olt\">Profile</span></a>", html);
        Assert.Contains("name=\"f0\"", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "BUTTONS-131")]
    public async Task APopoverTargetIsWrittenOnlyWhenItIsANameAsync()
    {
        const string Body = """
            <Button a:Web.Toggles="{Binding Value}" Content="Account">
              <Button.Flyout><MenuFlyout><MenuItem Header="Profile" /></MenuFlyout></Button.Flyout>
            </Button>
            """;

        var named = await fixture.HtmlAsync(Body, new WebValue("menu"));
        var forged = await fixture.HtmlAsync(Body, new WebValue("x\" data-forged=\"1"));

        Assert.Matches("<button type=\"button\" popovertarget=\"menu\" class=\"[^\"]+\" style=\"anchor-name:--menu\">Account</button>", named);
        Assert.Matches("<button type=\"button\" popovertarget=\"m1\" class=\"[^\"]+\" style=\"anchor-name:--m1\">Account</button>", forged);
        Assert.DoesNotContain("forged", forged, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "BUTTONS-05")]
    public async Task AccentButtonsHaveTheAccentLookAsync()
    {
        var page = await fixture.CompileAsync("""<Button Classes="accent" Content="Save" />""");

        var classes = Regex.Match(EngineFixture.Body(page), "<button[^>]* class=\"([^\"]+)\"").Groups[1].Value.Split(' ');
        var rules = string.Join('\n', page.Css.Split('\n').Where(rule => classes.Any(name => rule.StartsWith($".{name}", StringComparison.Ordinal))));
        Assert.Contains($"background:{await ColorAsync("AccentButtonBackground")};", rules, StringComparison.Ordinal);
        Assert.Contains($"color:{await ColorAsync("AccentButtonForeground")};", rules, StringComparison.Ordinal);
        Assert.Matches($":hover\\{{background:{Regex.Escape(await ColorAsync("AccentButtonBackgroundPointerOver"))}!important;", rules);
    }

    [Fact]
    [Trait("AC", "BUTTONS-124")]
    public async Task ButtonsWithAnAddressAreLinksAsync()
    {
        const string Body = """
            <StackPanel>
              <Button Content="Docs" a:Web.Href="/docs" />
              <Button Content="Profile" a:Web.Href="{Binding Name}" />
              <Button Content="Ping" Command="{Binding PingCommand}" a:Web.Href="/ping" />
              <Button Content="Centered" Height="36" a:Web.Href="/centered">
                <Button.Theme>
                  <ControlTheme TargetType="Button">
                    <Setter Property="Template">
                      <ControlTemplate>
                        <Border Name="PART_Border" Padding="16,0"><ContentPresenter Name="PART_ContentPresenter" Content="{TemplateBinding Content}" HorizontalContentAlignment="Center" VerticalContentAlignment="Center" /></Border>
                      </ControlTemplate>
                    </Setter>
                  </ControlTheme>
                </Button.Theme>
              </Button>
            </StackPanel>
            """;
        var model = new Profile { Name = "/people/ada" };
        var html = await fixture.HtmlAsync(Body, model);
        var page = await fixture.CompileAsync(Body, model);
        var centered = System.Text.RegularExpressions.Regex.Match(html, "<a href=\"/centered\"[^>]*class=\"([^\"]*)\"").Groups[1].Value.Split(' ');
        var rules = page.Css.Split('\n').Where(rule => centered.Any(name => rule.StartsWith("." + name + "{", StringComparison.Ordinal))).ToList();

        Assert.Matches("<a href=\"/docs\"[^>]*class=\"[^\"]*lk[^\"]*\"[^>]*>.*Docs.*?</a>", html);
        Assert.Matches("<a href=\"/people/ada\"[^>]*>.*Profile.*?</a>", html);
        Assert.Matches("<button type=\"submit\" name=\"_btn\"[^>]*>.*Ping.*?</button>", html);
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(html, "<button"));
        Assert.Contains(rules, rule => rule.Contains("display:grid;justify-items:safe center;align-items:safe center;text-align:center;", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "BUTTONS-06")]
    public async Task RepeatButtonsSubmitTheirCommandOnceAsync()
    {
        var toggles = new Toggles();
        const string Body = """<RepeatButton Content="More" Command="{Binding RepeatCommand}" />""";

        var html = await fixture.OrdinalHtmlAsync(Body, toggles);
        await fixture.PostInOrderAsync(Body, toggles, ("_btn", "0|"));

        Assert.Matches("<button type=\"submit\" name=\"_btn\" value=\"0\\|\" data-aioros-repeat=\"300 100\" class=\"[^\"]+\">More</button>", html);
        Assert.Equal(1, toggles.Repeats);
    }

    [Fact]
    [Trait("AC", "BUTTONS-07")]
    public async Task ToggleButtonsAreHiddenCheckboxesInLabelsAsync()
    {
        var toggles = new Toggles();
        const string Body = """
            <StackPanel>
              <ToggleButton Content="Bold" IsChecked="{Binding Bold}" />
              <ToggleButton Content="Italic" IsChecked="{Binding Italic}" />
            </StackPanel>
            """;

        var page = await fixture.CompileAsync(Body, toggles);
        await fixture.PostInOrderAsync(Body, toggles, ("f1", "on"));

        var html = ControlHarness.OrdinalBody(page, new Toggles());
        Assert.Matches("<label class=\"[^\"]+\"><input type=\"checkbox\" name=\"f0\" value=\"on\" data-change checked class=\"vh\">Bold</label>", html);
        Assert.Matches("<label class=\"[^\"]+\"><input type=\"checkbox\" name=\"f1\" value=\"on\" data-change class=\"vh\">Italic</label>", html);
        Assert.Matches($":has\\(>input:checked\\)\\{{background:{Regex.Escape(await ColorAsync("ToggleButtonBackgroundChecked"))}!important;", page.Css);
        Assert.True(page.Reusable);
        Assert.False(toggles.Bold);
        Assert.True(toggles.Italic);
    }

    [Fact]
    [Trait("AC", "BUTTONS-08")]
    public async Task RadioButtonsInAPanelShareOneNameAsync()
    {
        var choices = new Choices();
        const string Body = """
            <StackPanel>
              <TextBox Text="before" />
              <StackPanel>
                <RadioButton Content="Small" IsChecked="{Binding Small}" />
                <RadioButton Content="Medium" IsChecked="{Binding Medium}" />
                <RadioButton Content="Large" IsChecked="{Binding Large}" />
              </StackPanel>
            </StackPanel>
            """;

        var page = await fixture.CompileAsync(Body, choices);
        await fixture.PostInOrderAsync(Body, choices, ("f1", "2"));

        var html = ControlHarness.OrdinalBody(page, new Choices());
        Assert.Matches("<label class=\"[^\"]+\"><input type=\"radio\" name=\"f1\" value=\"0\" data-change><span class=\"olt\">Small</span></label>", html);
        Assert.Matches("<label class=\"[^\"]+\"><input type=\"radio\" name=\"f1\" value=\"1\" data-change checked><span class=\"olt\">Medium</span></label>", html);
        Assert.Matches("<label class=\"[^\"]+\"><input type=\"radio\" name=\"f1\" value=\"2\" data-change><span class=\"olt\">Large</span></label>", html);
        Assert.True(page.Reusable);
        Assert.Equal((false, false, true), (choices.Small, choices.Medium, choices.Large));
    }

    [Fact]
    [Trait("AC", "BUTTONS-125")]
    public async Task RadioGroupsAreAnsweredFromThePlanAsTheEngineAnswersThemAsync()
    {
        const string Bools = """
            <StackPanel>
              <RadioButton Content="Small" IsChecked="{Binding Small}" />
              <RadioButton Content="Medium" IsChecked="{Binding Medium}" />
              <RadioButton Content="Large" IsChecked="{Binding Large}" />
            </StackPanel>
            """;
        const string Converted = """
            <StackPanel>
              <StackPanel.Resources><m:SizeIs x:Key="Is" /></StackPanel.Resources>
              <RadioButton Content="Small" IsChecked="{Binding Size, Converter={StaticResource Is}, ConverterParameter=Small}" />
              <RadioButton Content="Medium" IsChecked="{Binding Size, Converter={StaticResource Is}, ConverterParameter=Medium}" />
              <RadioButton Content="Large" IsChecked="{Binding Size, Converter={StaticResource Is}, ConverterParameter=Large}" />
            </StackPanel>
            """;
        var bools = await fixture.PlansLikeAvaloniaAsync(Bools, new Choices());
        var converted = await fixture.PlansLikeAvaloniaAsync(Converted, new SizedChoice());
        var (planned, engine) = (new Choices(), new Choices());
        var (plannedSize, engineSize) = (new SizedChoice(), new SizedChoice());

        var bound = await PlanForms.ApplyAsync(bools.Plan, [planned], Names.On(bools, planned, ("_chg", "0"), ("f0", "2")), new Plans.AdapterSlotResolver());
        var sized = await PlanForms.ApplyAsync(converted.Plan, [plannedSize], Names.On(converted, plannedSize, ("_chg", "0"), ("f0", "2")), new Plans.AdapterSlotResolver());
        await fixture.PostInOrderAsync(Bools, engine, ("_chg", "0"), ("f0", "2"));
        await fixture.PostInOrderAsync(Converted, engineSize, ("_chg", "0"), ("f0", "2"));

        Assert.Equal(PostStatus.Rendered, bound);
        Assert.Equal(PostStatus.Rendered, sized);
        Assert.Equal((false, false, true), (planned.Small, planned.Medium, planned.Large));
        Assert.Equal((engine.Small, engine.Medium, engine.Large), (planned.Small, planned.Medium, planned.Large));
        Assert.Equal(Sized.Large, plannedSize.Size);
        Assert.Equal(engineSize.Size, plannedSize.Size);
        Assert.Matches("<input type=\"radio\" name=\"f0\" value=\"2\" data-change checked>", ControlHarness.OrdinalBody(converted, plannedSize));
    }

    [Fact]
    [Trait("AC", "BUTTONS-09")]
    public async Task RadioButtonGroupsSpanPanelsAsync()
    {
        var choices = new Choices();
        const string Body = """
            <StackPanel>
              <StackPanel>
                <RadioButton GroupName="size" Content="Small" IsChecked="{Binding Small}" />
                <RadioButton GroupName="color" Content="Red" IsChecked="{Binding Red}" />
              </StackPanel>
              <StackPanel>
                <RadioButton GroupName="size" Content="Large" IsChecked="{Binding Large}" />
                <RadioButton GroupName="color" Content="Blue" IsChecked="{Binding Blue}" />
              </StackPanel>
            </StackPanel>
            """;

        var html = await fixture.OrdinalHtmlAsync(Body, choices);
        await fixture.PostInOrderAsync(Body, choices, ("f0", "1"));

        Assert.Matches("name=\"f0\" value=\"0\" data-change[^>]*><span class=\"olt\">Small</span></label>.*name=\"f1\" value=\"0\" data-change checked[^>]*><span class=\"olt\">Red</span></label>.*name=\"f0\" value=\"1\" data-change[^>]*><span class=\"olt\">Large</span></label>.*name=\"f1\" value=\"1\" data-change[^>]*><span class=\"olt\">Blue</span></label>", html);
        Assert.Equal((false, true), (choices.Small, choices.Large));
        Assert.Equal((true, false), (choices.Red, choices.Blue));
    }

    [Fact]
    [Trait("AC", "BUTTONS-10")]
    public async Task ToggleSwitchesAreSwitchCheckboxesAsync()
    {
        var toggles = new Toggles();
        const string Body = """<ToggleSwitch Content="Wi-Fi" IsChecked="{Binding Bold}" />""";

        var page = await fixture.CompileAsync(Body, toggles);
        await fixture.PostInOrderAsync(Body, toggles);

        Assert.Matches("<label class=\"[^\"]+\"><span class=\"tsh\">Wi-Fi</span><span class=\"[^\"]+\"><input type=\"checkbox\" role=\"switch\" name=\"f0\" value=\"on\" data-change checked><span class=\"off\">Off</span><span class=\"on\">On</span></span></label>", ControlHarness.OrdinalBody(page, new Toggles()));
        Assert.Matches($"input:checked\\)>\\.tsr>input\\{{[^}}]*background-color:{Regex.Escape(await ColorAsync("ToggleSwitchFillOn"))};", page.Css);
        Assert.Matches("input:checked~\\.off,[^{]+input:not\\(:checked\\)~\\.on\\{visibility:hidden\\}", page.Css);
        Assert.False(toggles.Bold);
    }

    [Fact]
    [Trait("AC", "BUTTONS-11")]
    public async Task DropDownButtonsOpenTheirFlyoutAsync()
    {
        var html = await fixture.OrdinalHtmlAsync("""
            <StackPanel>
              <DropDownButton Content="Sort">
                <DropDownButton.Flyout>
                  <MenuFlyout>
                    <MenuItem Header="By name" a:Web.Href="?sort=name" />
                  </MenuFlyout>
                </DropDownButton.Flyout>
              </DropDownButton>
              <DropDownButton Content="Info">
                <DropDownButton.Flyout>
                  <Flyout><TextBlock Text="Hello" /></Flyout>
                </DropDownButton.Flyout>
              </DropDownButton>
              <TextBox Text="first field" />
            </StackPanel>
            """);

        Assert.Matches("<button type=\"button\" popovertarget=\"m1\" class=\"[^\"]+\" style=\"anchor-name:--m1\"><span class=\"ddt k[0-9a-f]+\">Sort</span><svg[^>]*><path d=\"M1939 486L2029 576L1024 1581L19 576L109 486L1024 1401L1939 486Z\"/></svg></button><div popover id=\"m1\" role=\"menu\" data-aioros-overlay data-aioros-outside=\"close\" class=\"menu k[0-9a-f]+\"", html);
        Assert.Matches("<a role=\"menuitem\" tabindex=\"-1\" class=\"mi [^\"]+\" href=\"\\?sort=name\"><span class=\"mh olt\">By name</span></a>", html);
        Assert.Matches("<button type=\"button\" popovertarget=\"m2\"[^>]*><span class=\"ddt k[0-9a-f]+\">Info</span><svg.*?</button><div popover id=\"m2\" role=\"dialog\" data-aioros-outside=\"close\" class=\"fly [^\"]+\" style=\"[^\"]+\"><div[^>]*>Hello</div></div>", html);
        Assert.Contains("name=\"f0\"", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "BUTTONS-12")]
    public async Task SplitButtonsSubmitAndOpenTheirFlyoutAsync()
    {
        var toggles = new Toggles();
        const string Body = """
            <StackPanel>
              <SplitButton Content="Send" Command="{Binding SendCommand}">
                <SplitButton.Flyout>
                  <MenuFlyout><MenuItem Header="Schedule" a:Web.Href="/schedule" /></MenuFlyout>
                </SplitButton.Flyout>
              </SplitButton>
              <SplitButton Content="Off" IsEnabled="False" />
            </StackPanel>
            """;

        var html = await fixture.OrdinalHtmlAsync(Body, toggles);
        await fixture.PostInOrderAsync(Body, toggles, ("_btn", "0|"));

        Assert.Matches("<div class=\"[^\"]+\" style=\"anchor-name:--m1\"><button type=\"submit\" name=\"_btn\" value=\"0\\|\" class=\"[^\"]+\">Send</button><span class=\"[^\"]+\"></span><button type=\"button\" popovertarget=\"m1\" class=\"[^\"]+\"><svg[^>]*><path d=\"M1939 [^\"]+\"/></svg></button></div><div popover id=\"m1\" role=\"menu\" data-aioros-overlay data-aioros-outside=\"close\" class=\"menu k[0-9a-f]+\"", html);
        Assert.Matches("<button type=\"submit\" name=\"_btn\" value=\"1\\|\" class=\"[^\"]+\" disabled>Off</button><span class=\"[^\"]+\"></span><button type=\"button\" class=\"[^\"]+\" disabled><svg", html);
        Assert.Equal(1, toggles.Sends);
    }

    [Fact]
    [Trait("AC", "BUTTONS-13")]
    public async Task ToggleSplitButtonsToggleAndOpenTheirFlyoutAsync()
    {
        var toggles = new Toggles();
        const string Body = """
            <ToggleSplitButton Content="Bold" IsChecked="{Binding Bold}">
              <ToggleSplitButton.Flyout>
                <MenuFlyout><MenuItem Header="Heavy" a:Web.Href="/heavy" /></MenuFlyout>
              </ToggleSplitButton.Flyout>
            </ToggleSplitButton>
            """;

        var page = await fixture.CompileAsync(Body, toggles);
        await fixture.PostInOrderAsync(Body, toggles);

        Assert.Matches("<div class=\"[^\"]+\" style=\"anchor-name:--m1\"><label class=\"[^\"]+\"><input type=\"checkbox\" name=\"f0\" value=\"on\" data-change checked class=\"vh\">Bold</label><span class=\"[^\"]+\"></span><button type=\"button\" popovertarget=\"m1\"", ControlHarness.OrdinalBody(page, new Toggles()));
        Assert.Matches($":has\\(>input:checked\\)\\{{background:{Regex.Escape(await ColorAsync("SplitButtonBackgroundChecked"))};", page.Css);
        Assert.False(toggles.Bold);
    }

    [Fact]
    [Trait("AC", "BUTTONS-14")]
    public async Task ButtonSpinnersPostTheirDirectionAsync()
    {
        var toggles = new Toggles();
        const string Body = """
            <StackPanel>
              <m:SpinProbe Content="7" ValidSpinDirection="Increase" />
              <ButtonSpinner Content="Left" ButtonSpinnerLocation="Left" AllowSpin="False" />
              <ButtonSpinner Content="Hidden" ShowButtonSpinner="False" />
            </StackPanel>
            """;

        var html = await fixture.OrdinalHtmlAsync(Body, toggles);
        await fixture.PostInOrderAsync(Body, toggles, ("f0", "increase"));
        await fixture.PostInOrderAsync(Body, toggles);
        await fixture.PostInOrderAsync(Body, toggles, ("f0", "decrease"));

        Assert.Matches("<div class=\"[^\"]+\"><div class=\"[^\"]+\">7</div><button type=\"submit\" name=\"f0\" value=\"increase\" class=\"[^\"]+\"><svg[^>]*>.*?</svg></button><button type=\"submit\" name=\"f0\" value=\"decrease\" class=\"[^\"]+\" disabled><svg", html);
        Assert.Matches("<div class=\"[^\"]+\"><button type=\"submit\" name=\"f1\" value=\"increase\" class=\"[^\"]+\" disabled><svg.*?</button><button type=\"submit\" name=\"f1\" value=\"decrease\" class=\"[^\"]+\" disabled><svg.*?</button><div class=\"[^\"]+\">Left</div></div>", html);
        Assert.Matches("<div class=\"[^\"]+\"><div class=\"[^\"]+\">Hidden</div></div>", html);
        Assert.Equal([SpinDirection.Increase], toggles.Spins);
    }

    [Fact]
    [Trait("AC", "BUTTONS-15")]
    public async Task ThreeStateCheckBoxesCycleThroughThreeRadiosAsync()
    {
        var toggles = new Toggles();
        const string Body = """<CheckBox IsThreeState="True" Content="All" IsChecked="{Binding Mixed}" />""";

        var page = await fixture.CompileAsync(Body, toggles);
        await fixture.PostInOrderAsync(Body, toggles, ("f0", "null"));

        var html = ControlHarness.OrdinalBody(page, new Toggles());
        Assert.Matches("<div class=\"tri [^\"]+\"><label class=\"u3 (mk[0-9a-f]+ k[0-9a-f]+)\"><input type=\"radio\" name=\"f0\" value=\"true\" data-change checked class=\"vh\"><span class=\"box\"></span>All</label><label class=\"c3 \\1\"><input type=\"radio\" name=\"f0\" value=\"null\" data-change class=\"vh\"><span class=\"box\"></span>All</label><label class=\"i3 \\1\"><input type=\"radio\" name=\"f0\" value=\"false\" data-change class=\"vh\"><span class=\"box\"></span>All</label></div>", html);
        Assert.Matches("\\.mk[0-9a-f]+\\.c3>\\.box\\{[^}]*background-image:url\\(", page.Css);
        Assert.Matches("\\.mk[0-9a-f]+\\.i3>\\.box\\{[^}]*background-image:url\\(", page.Css);
        Assert.Contains(":has(input[value=false]:checked)>.u3", page.Css, StringComparison.Ordinal);
        Assert.True(page.Reusable);
        Assert.Null(toggles.Mixed);
    }

    private async Task<string> ColorAsync(string key) =>
        await fixture.Engine.DispatchAsync(
            () => Application.Current!.TryFindResource(key, ThemeVariant.Light, out var value)
                ? value switch
                {
                    IBrush brush => CssValues.Brush(brush) ?? "transparent",
                    Color color => CssValues.Color(color),
                    _ => throw new InvalidOperationException(key),
                }
                : throw new InvalidOperationException(key),
            TestContext.Current.CancellationToken);

    [Fact]
    [Trait("AC", "BUTTONS-16")]
    public async Task ButtonsWithBoundTextContentArePlannedAsync()
    {
        var page = await fixture.CompileAsync("""<Button Content="{Binding Title}" />""", new Article("First"));
        var html = EngineFixture.Body(page, new Article("Fish & chips"));

        Assert.True(page.Reusable, page.Failure);
        Assert.Matches(">Fish &amp; chips</button>", html);
        Assert.DoesNotContain("First", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "BUTTONS-17")]
    public async Task ButtonsKeepTheirOwnPaddingAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <Button Content="Small" Padding="4" Background="#ff0000" />
              <Button Content="Large" Padding="20,10" Background="#0000ff" />
            </StackPanel>
            """);
        var html = EngineFixture.Body(page);
        string Rule(string text) => string.Concat(Regex.Match(html, "class=\"([^\"]+)\"[^>]*>" + text + "</button>").Groups[1].Value
            .Split(' ').Select(name => Regex.Match(page.Css, "\\." + name + "\\{([^}]*)\\}").Groups[1].Value));

        Assert.Contains("padding:" + BoxStyles.Edges(new Thickness(4)) + ";", Rule("Small"), StringComparison.Ordinal);
        Assert.Contains("background:#ff0000;", Rule("Small"), StringComparison.Ordinal);
        Assert.Contains("padding:" + BoxStyles.Edges(new Thickness(20, 10)) + ";", Rule("Large"), StringComparison.Ordinal);
        Assert.Contains("background:#0000ff;", Rule("Large"), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "PRODUCTION-12")]
    public async Task CommandsThePlanCannotFollowAreLeftToTheEngineAsync()
    {
        var editor = new Editor();
        var page = await fixture.CompileAsync("""
            <ItemsControl ItemsSource="{Binding Commands}">
              <ItemsControl.ItemTemplate>
                <DataTemplate x:DataType="x:String">
                  <Button Content="{Binding}" Command="{ReflectionBinding $parent[ListBox].DataContext.OpenCommand}" CommandParameter="{Binding}" />
                </DataTemplate>
              </ItemsControl.ItemTemplate>
            </ItemsControl>
            """, editor);
        var status = await Runtime.Rendering.PlanForms.ApplyAsync(page.Plan, [editor], System.Collections.Immutable.ImmutableDictionary<string, string>.Empty.Add("_btn", "0|Open"), new Plans.AdapterSlotResolver());

        Assert.Null(status);
    }

    [Fact]
    [Trait("AC", "BUTTONS-18")]
    public async Task CheckBoxesHaveFluentsBoxAndHeightAsync()
    {
        const string Body = """
            <StackPanel>
              <CheckBox Content="Agree" />
              <CheckBox Content="Tall" MinHeight="40" />
            </StackPanel>
            """;

        var page = await fixture.CompileAsync(Body);
        var laid = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", 300, 200))).Texts;

        var html = EngineFixture.Body(page);
        Assert.Equal(2, html.Split("<input type=\"checkbox\"").Length - 1);
        Assert.Matches(">input\\{appearance:none;[^}]*width:20px;height:20px;", page.Css);
        Assert.Matches("\\{[^}]*display:flex;flex-direction:row;align-items:center;gap:8px;min-height:32px;", page.Css);
        Assert.Matches("\\{[^}]*min-height:40px;", page.Css);
        Assert.Equal([28.0, 28.0], laid.Select(text => text.X));
        Assert.Equal([8.0, 32 + 12.0], laid.Select(text => text.Y));
    }

    [Fact]
    [Trait("AC", "BUTTONS-133")]
    public async Task ACheckBoxLookDoesNotTakeAnotherCheckBoxContentAsync()
    {
        await fixture.CompileAsync("""<StackPanel><CheckBox FontStyle="Italic"><Image /></CheckBox></StackPanel>""");

        var page = await fixture.CompileAsync("""
            <StackPanel>
              <CheckBox Content="Agree" />
              <CheckBox Content="Tall" MinHeight="40" />
            </StackPanel>
            """);

        Assert.Matches("\\{[^}]*display:flex;flex-direction:row;align-items:center;gap:8px;min-height:32px;", page.Css);
        Assert.DoesNotContain("margin:6px 0 6px 0", page.Css, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "BUTTONS-129")]
    public async Task AToggleBoundTwoWayPostsAsItChangesAsync()
    {
        const string Body = """
            <StackPanel>
              <CheckBox Content="Keep" IsChecked="{Binding Open}" />
              <ToggleSwitch IsChecked="{Binding Yearly}" />
              <ToggleButton Content="Pin" IsChecked="{Binding Shown}" />
              <CheckBox Content="Maybe" IsThreeState="True" IsChecked="{Binding Maybe}" />
              <ToggleSplitButton Content="Split" IsChecked="{Binding Split}" />
              <RadioButton Content="Small" IsChecked="{Binding Small}" />
              <RadioButton Content="Large" IsChecked="{Binding Large}" />
              <CheckBox Content="Shown" IsChecked="{Binding Bold, Mode=OneWay}" />
              <CheckBox Content="Alone" />
              <TextBlock Text="{Binding Price}" />
            </StackPanel>
            """;
        var model = new FollowedBox();

        var html = await fixture.OrdinalHtmlAsync(Body, model);
        var posted = await fixture.PostInOrderAsync(Body, model, ("f1", "on"));

        Assert.Equal(9, Regex.Count(html, "<input type=\"(checkbox|radio)\"[^>]* data-change"));
        Assert.Matches("<input type=\"checkbox\" name=\"f[0-9]+\"[^>]* value=\"on\">Shown", html);
        Assert.Matches("<input type=\"checkbox\" name=\"f[0-9]+\"[^>]* value=\"on\">Alone", html);
        Assert.True(model.Yearly);
        Assert.Contains("$90 a year", ControlHarness.OrdinalBody(posted.Page!, model), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "BUTTONS-19")]
    public async Task DisabledCheckBoxesLookDisabledAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <CheckBox Content="Off" IsEnabled="False" />
              <CheckBox Content="On" IsEnabled="False" IsChecked="True" />
            </StackPanel>
            """);

        var html = ControlHarness.OrdinalBody(page);
        Assert.Matches("<input type=\"checkbox\" name=\"f0\"(?: data-aioros-local=\"\")? value=\"on\" disabled>Off</label>", html);
        Assert.Matches("<input type=\"checkbox\" name=\"f1\"(?: data-aioros-local=\"\")? value=\"on\" checked disabled>On</label>", html);
        Assert.Matches("color:#000000;display:flex;[^}]*color:rgba\\(0,0,0,0\\.4\\);", page.Css);
    }

    [Fact]
    [Trait("AC", "BUTTONS-20")]
    public async Task HyperlinkButtonsHaveTheirStateLooksAsync()
    {
        var page = await fixture.CompileAsync("""<HyperlinkButton NavigateUri="/go" Content="Go" />""", theme: "dark");

        var classes = Regex.Match(EngineFixture.Body(page), "<a href=\"/go\" class=\"lk (s[0-9a-f]+) k[0-9a-f]+\">Go</a>");
        Assert.True(classes.Success);
        Assert.Matches($"\\.{classes.Groups[1].Value}:not\\(:disabled\\):hover\\{{background:rgba\\(255,255,255,0.059\\)!important;[^}}]*\\}}", page.Css);
        Assert.Matches($"\\.{classes.Groups[1].Value}:not\\(:disabled\\):active\\{{background:rgba\\(255,255,255,0.039\\)!important;[^}}]*color:#[0-9a-f]{{6}}!important;[^}}]*\\}}", page.Css);
    }

    [Fact]
    [Trait("AC", "BUTTONS-21")]
    public async Task UnboundContentTakesItsTypedTemplateAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <StackPanel.DataTemplates>
                <DataTemplate DataType="Geometry"><PathIcon Data="{Binding}" /></DataTemplate>
              </StackPanel.DataTemplates>
              <Button Command="{Binding PingCommand}"><StreamGeometry>M0,0 L10,0 L10,10 Z</StreamGeometry></Button>
              <Button Command="{Binding PingCommand}" Content="Plain" />
            </StackPanel>
            """, new Profile());

        var html = EngineFixture.Body(page, new Profile { Name = "Grace" });

        Assert.True(page.Reusable, page.Failure);
        Assert.Matches("<button type=\"submit\"[^>]*><svg[^>]*viewBox=\"0 0 10 10\"[^>]*><path d=\"M0 0L10 0L10 10L0 0Z\"", html);
        Assert.DoesNotContain("StreamGeometry", html, StringComparison.Ordinal);
        Assert.Matches("<button type=\"submit\"[^>]*>Plain</button>", html);
    }

    [Fact]
    [Trait("AC", "BUTTONS-42")]
    public async Task RadioButtonsCheckedThroughAConverterAsync()
    {
        const string Body = """
            <StackPanel>
              <RadioButton Content="Low" IsChecked="{Binding Priority, Mode=OneWay, Converter={x:Static m:LevelMatch.Instance}, ConverterParameter={x:Static m:Level.Low}}" />
              <RadioButton Content="High" IsChecked="{Binding Priority, Mode=OneWay, Converter={x:Static m:LevelMatch.Instance}, ConverterParameter={x:Static m:Level.High}}" />
            </StackPanel>
            """;
        var low = new Ticket("low", 1, null);
        var high = new Ticket("high", 3, null);
        var planned = await fixture.CompileAsync(Body, low);
        var saved = PlansFile.Read(PlansFile.Write([new PlannedPage("/", "light", planned)]).Json, new Plans.AdapterSlotResolver()).Single().Page;

        Assert.True(planned.Reusable, planned.Failure);
        foreach (var ticket in new[] { low, high })
        {
            var expected = EngineFixture.Body(await fixture.CompileAsync(Body, ticket), ticket);
            Assert.Equal(expected, EngineFixture.Body(planned, ticket));
            Assert.Equal(expected, EngineFixture.Body(saved, ticket));
        }

        Assert.Matches("value=\"1\" checked[^>]*><span class=\"olt\">High<", EngineFixture.Body(saved, high));
    }

    [Fact]
    [Trait("AC", "BUTTONS-77")]
    public async Task ButtonsTakeTheThemeAStyleSetsAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel Orientation="Horizontal">
              <StackPanel.Resources>
                <ControlTheme x:Key="Flat" TargetType="Button" BasedOn="{StaticResource {x:Type Button}}"><Setter Property="FontWeight" Value="Light" /></ControlTheme>
              </StackPanel.Resources>
              <StackPanel.Styles><Style Selector="Button"><Setter Property="Theme" Value="{DynamicResource Flat}" /></Style></StackPanel.Styles>
              <Button Content="One" />
              <Button Content="Two" Classes="accent" />
              <m:Marked>
                <m:Marked.Styles><Style Selector="Button:bare"><Setter Property="MinWidth" Value="40" /></Style></m:Marked.Styles>
              </m:Marked>
            </StackPanel>
            """);

        Assert.True(page.Reusable, page.Failure);
        Assert.Contains("font-weight:300;", page.Css, StringComparison.Ordinal);
        Assert.Contains("min-width:40px;", page.Css, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "BUTTONS-92")]
    public async Task BoundLinkAddressesArePlannedPerItemAsync()
    {
        const string Body = """
            <StackPanel>
              <HyperlinkButton Content="Home" a:Web.Href="/" />
              <ItemsControl ItemsSource="{Binding Crumbs}">
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="m:Crumb">
                    <StackPanel Orientation="Horizontal">
                      <HyperlinkButton Content="{Binding Name}" a:Web.Href="{Binding Href}" />
                      <Border a:Web.Href="{Binding Href}"><TextBlock Text="{Binding Name}" /></Border>
                    </StackPanel>
                  </DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
            </StackPanel>
            """;
        var models = new[] { new Trail(new Crumb("Docs", "/docs"), new Crumb("B", "/docs/b")), new Trail(new Crumb("Q", "/search?q=a&b=c")) };

        var page = await fixture.PlansLikeAvaloniaAsync(Body, models);

        var html = EngineFixture.BodyAt(page, "/docs/b", models[0]);
        Assert.Matches("<a href=\"/\" data-nav class=\"[^\"]*\">Home</a>", html);
        Assert.Matches("<a href=\"/docs\" aria-current=\"page\" data-nav class=\"[^\"]*\">Docs</a>", html);
        Assert.Matches("<a href=\"/docs/b\" aria-current=\"page\" data-nav class=\"[^\"]*\">B</a>", html);
        Assert.Matches("<a href=\"/docs/b\" aria-current=\"page\" data-nav class=\"[^\"]*\"><div[^>]*>B</div></a>", html);
        Assert.Matches("<a href=\"/search\\?q=a&amp;b=c\" data-nav class=\"[^\"]*\">Q</a>", EngineFixture.BodyAt(page, "/docs/b", models[1]));
    }

    [Fact]
    [Trait("AC", "BUTTONS-96")]
    public async Task HotKeysAreWrittenAsShortcutsAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <Button HotKey="Ctrl+S" Content="Save" />
              <Button HotKey="Ctrl+K" Content="Search"><Button.Flyout><Flyout><TextBlock Text="Find" /></Flyout></Button.Flyout></Button>
              <Button HotKey="Shift+F1" Content="Help" />
              <Button Content="Plain" />
            </StackPanel>
            """);
        var html = EngineFixture.Body(page, [null]);

        Assert.True(page.Reusable, page.Failure);
        Assert.DoesNotMatch("<button [^>]*hidden", html);
        Assert.Matches("<button type=\"submit\"[^>]* data-aioros-key=\"ctrl\\+KeyS\" aria-keyshortcuts=\"Control\\+S\"[^>]*>Save</button>", html);
        Assert.Matches("<button type=\"button\" popovertarget=\"[^\"]+\"[^>]* data-aioros-key=\"ctrl\\+KeyK\" aria-keyshortcuts=\"Control\\+K\"[^>]*>Search</button>", html);
        Assert.Matches("<button [^>]* data-aioros-key=\"shift\\+F1\" aria-keyshortcuts=\"Shift\\+F1\"[^>]*>Help</button>", html);
        Assert.Matches("<button (?![^>]*data-aioros-key)[^>]*>Plain</button>", html);
    }

    [Fact]
    [Trait("AC", "BUTTONS-116")]
    public async Task ChoiceHotKeysAreWrittenAsShortcutsAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <StackPanel.Resources>
                <ControlTheme x:Key="Card" TargetType="RadioButton">
                  <Setter Property="Template">
                    <ControlTemplate>
                      <Border Name="PART_Card" BorderBrush="#e5e5e5" BorderThickness="1" Padding="12">
                        <StackPanel Orientation="Horizontal" Spacing="8">
                          <Border Name="PART_Indicator" Width="16" Height="16" CornerRadius="8" Background="#e5e5e5" />
                          <ContentPresenter Name="PART_ContentPresenter" Content="{TemplateBinding Content}" />
                        </StackPanel>
                      </Border>
                    </ControlTemplate>
                  </Setter>
                </ControlTheme>
              </StackPanel.Resources>
              <RadioButton HotKey="B" Content="Bee" />
              <RadioButton Theme="{StaticResource Card}" HotKey="C" Content="Sea" />
              <CheckBox HotKey="Ctrl+D" Content="Dee" />
              <CheckBox Content="Plain" />
            </StackPanel>
            """);
        var html = EngineFixture.Body(page, [null]);

        Assert.True(page.Reusable, page.Failure);
        Assert.Matches("<input type=\"radio\"[^>]* data-aioros-key=\"KeyB\" aria-keyshortcuts=\"B\"[^>]*><span class=\"olt\">Bee", html);
        Assert.Matches("<input type=\"radio\"[^>]* data-aioros-key=\"KeyC\" aria-keyshortcuts=\"C\"[^>]*>", html);
        Assert.Matches("<input type=\"checkbox\"[^>]* data-aioros-key=\"ctrl\\+KeyD\" aria-keyshortcuts=\"Control\\+D\"[^>]*>Dee", html);
        Assert.Matches("<input type=\"checkbox\"(?![^>]*data-aioros-key)[^>]*>Plain", html);
    }

    [Fact]
    [Trait("AC", "BUTTONS-112")]
    public async Task LinksWriteTheirControlContentAsync()
    {
        var html = await fixture.HtmlAsync("""
            <StackPanel>
              <HyperlinkButton NavigateUri="/docs"><TextBlock Text="Read the docs" TextWrapping="Wrap" /></HyperlinkButton>
              <HyperlinkButton NavigateUri="/home" Content="Home" />
            </StackPanel>
            """);

        Assert.DoesNotContain("Avalonia.Controls.TextBlock", html, StringComparison.Ordinal);
        Assert.Matches("<a href=\"/docs\"[^>]*><div class=\"k[0-9a-f]+\"[^>]*>Read the docs</div></a>", html);
        Assert.Matches("<a href=\"/home\"[^>]*>Home</a>", html);
    }
    [Fact]
    [Trait("AC", "BUTTONS-121")]
    public async Task AButtonWaitingForAnAnswerIsMarkedAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel a:Web.Answers="True">
              <RadioButton GroupName="g" Content="A" />
              <Button a:Web.NeedsAnswer="True" IsEnabled="False" Content="Next" />
              <Button Content="Back" />
            </StackPanel>
            """);
        var html = EngineFixture.Body(page);

        Assert.Matches("<div[^>]* data-aioros-answers[ >]", html);
        Assert.Matches("<button[^>]* data-aioros-needs-answer[^>]*>(<[^>]+>)*Next<", html);
        Assert.DoesNotMatch("<button[^>]* data-aioros-needs-answer[^>]*>(<[^>]+>)*Back<", html);
    }
    [Fact]
    [Trait("AC", "BUTTONS-365")]
    public async Task AWrapperKeepsItsKeyScopeAndAnswersMarksAsync()
    {
        var html = await fixture.HtmlAsync("""
            <StackPanel>
              <UserControl a:Web.KeyScope="True">
                <Grid ColumnDefinitions="*,Auto"><TextBox Text="words" /><Button a:Web.Keys="Enter" Content="Send" /></Grid>
              </UserControl>
              <Border a:Web.Answers="True"><StackPanel><RadioButton Content="Yes" /></StackPanel></Border>
            </StackPanel>
            """);
        var plain = await fixture.HtmlAsync("""<StackPanel><UserControl><TextBlock Text="plain" /></UserControl></StackPanel>""");
        var bare = await fixture.HtmlAsync("""<StackPanel><TextBlock Text="plain" /></StackPanel>""");

        Assert.Matches("<div[^>]* data-aioros-keyscope[^>]*><div[^>]*><[^>]+>(?:(?!data-aioros-keyscope).)*data-aioros-keys=\"Enter\"", html);
        Assert.Matches("<div[^>]* data-aioros-answers[^>]*><div[^>]*>(?:(?!</label>).)*Yes", html);
        Assert.Equal(bare, plain);
    }

    [Fact]
    [Trait("AC", "BUTTONS-122")]
    public async Task AKeyScopesButtonsAreMarkedWithTheirKeysAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel a:Web.KeyScope="True">
              <Button a:Web.Keys="Ctrl+Enter Right" Content="Next" />
              <Button a:Web.Keys="Nope Left" Content="Previous" />
              <Button Content="Reset" />
            </StackPanel>
            """);
        var html = EngineFixture.Body(page);

        Assert.Matches("<div[^>]* data-aioros-keyscope[ >]", html);
        Assert.Matches("<button[^>]* data-aioros-keys=\"ctrl\\+Enter ArrowRight\"[^>]*>(<[^>]+>)*Next<", html);
        Assert.Matches("<button[^>]* data-aioros-keys=\"ArrowLeft\"[^>]*>(<[^>]+>)*Previous<", html);
        Assert.DoesNotMatch("<button[^>]* data-aioros-keys[^>]*>(<[^>]+>)*Reset<", html);
        Assert.Contains("[data-aioros-keys]", System.Text.Encoding.UTF8.GetString(Aioros.Targets.Ssr.Documents.Scripts.Bytes.Span), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "BUTTONS-126")]
    public async Task ALinkPlacesItsContentAsItsAlignmentSaysAsync()
    {
        const string Body = """
            <StackPanel Width="300" HorizontalAlignment="Left">
              <HyperlinkButton HorizontalAlignment="Stretch" HorizontalContentAlignment="Center" NavigateUri="/a" Content="Centered" />
              <HyperlinkButton HorizontalAlignment="Stretch" HorizontalContentAlignment="Right" NavigateUri="/b" Content="Right" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);

        var web = await BrowserLayout.TextsAsync(page, 500, 300);
        var desktop = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", 500, 300))).Texts;

        foreach (var text in new[] { "Centered", "Right" })
        {
            Assert.InRange(web.Single(found => found.Text == text).X, desktop.Single(found => found.Text == text).X - 3, desktop.Single(found => found.Text == text).X + 3);
        }
    }

    [Fact]
    [Trait("AC", "BUTTONS-132")]
    public async Task AButtonKeepsItsSetHeightWhenItsContentOverflowsAsync()
    {
        const string Body = """
            <StackPanel Width="200" HorizontalAlignment="Left">
              <StackPanel.Styles>
                <Style Selector="Button.side">
                  <Setter Property="Height" Value="48" />
                  <Setter Property="Padding" Value="8" />
                  <Setter Property="HorizontalAlignment" Value="Stretch" />
                  <Setter Property="HorizontalContentAlignment" Value="Stretch" />
                  <Setter Property="Template">
                    <ControlTemplate>
                      <Panel>
                        <Border Name="PART_Border" Padding="{TemplateBinding Padding}" ClipToBounds="True">
                          <DockPanel><ContentPresenter Name="PART_ContentPresenter" Content="{TemplateBinding Content}" HorizontalContentAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalContentAlignment="Center" /></DockPanel>
                        </Border>
                      </Panel>
                    </ControlTemplate>
                  </Setter>
                </Style>
              </StackPanel.Styles>
              <Button Classes="side">
                <DockPanel><Border Width="32" Height="32" Background="Gray" /><StackPanel Margin="8,0,0,0" VerticalAlignment="Center"><TextBlock Text="Harbor Operations Center" TextWrapping="Wrap" /><TextBlock Text="Version one" /></StackPanel></DockPanel>
                <Button.Flyout><MenuFlyout><MenuItem Header="Account" /></MenuFlyout></Button.Flyout>
              </Button>
              <TextBlock Text="After header" />
              <Button Classes="side">
                <DockPanel><Border Width="32" Height="32" Background="Gray" /><StackPanel Margin="8,0,0,0" VerticalAlignment="Center"><TextBlock Text="Harbor Field Services" TextWrapping="Wrap" /><TextBlock Text="Version two" /></StackPanel></DockPanel>
              </Button>
              <TextBlock Text="After item" />
              <Button Height="40" Padding="8" HorizontalContentAlignment="Left"><StackPanel><TextBlock Text="First line" /><TextBlock Text="Second line" /></StackPanel></Button>
              <TextBlock Text="After fluent" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var web = await BrowserLayout.TextsAsync(page, 400, 300);
        var desktop = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", 400, 300))).Texts;
        string[] texts = ["Harbor Operations Center", "After header", "Harbor Field Services", "After item", "First line", "After fluent"];
        static double Top(System.Collections.Immutable.ImmutableArray<LaidOutText> laid, string text) => laid.Single(found => found.Text == text).Y;

        Assert.Equal([8, 48, 73, 113, 139, 170], texts.Select(text => Math.Round(Top(desktop, text))));
        Assert.All(texts, text => Assert.InRange(Top(web, text), Top(desktop, text) - 1, Top(desktop, text) + 1));
    }

    [Fact]
    [Trait("AC", "BUTTONS-128")]
    public async Task LinksAndInvokerButtonsKeepTheirMinimumHeightAsync()
    {
        var page = await fixture.CompileAsync("""
            <Border Container.Name="card" Container.Sizing="Width">
              <Border.Styles>
                <ContainerQuery Name="card" Query="max-width:500">
                  <Style Selector="HyperlinkButton.touch"><Setter Property="MinHeight" Value="47" /></Style>
                </ContainerQuery>
              </Border.Styles>
              <StackPanel>
                <HyperlinkButton Content="Link" a:Web.Href="/x" MinHeight="44" MinWidth="45" />
                <Button Content="Close" a:Web.Closes="True" MinHeight="46" />
                <HyperlinkButton Classes="touch" Content="Touch" a:Web.Href="/y" />
              </StackPanel>
            </Border>
            """);

        Assert.Contains("min-width:45px;", page.Css, StringComparison.Ordinal);
        Assert.Contains("min-height:44px;", page.Css, StringComparison.Ordinal);
        Assert.Contains("min-height:46px;", page.Css, StringComparison.Ordinal);
        Assert.Contains("min-height:47px", page.Css, StringComparison.Ordinal);
    }

    private const string GatedBody = """
        <StackPanel>
          <CheckBox IsChecked="{Binding CanEdit}" Content="Edit" />
          <Button Content="Delete" Command="{Binding DeleteCommand}" CommandParameter="button" IsEnabled="{Binding CanEdit}" />
          <StackPanel IsEnabled="{Binding CanEdit}">
            <Button Content="Inside" Command="{Binding DeleteCommand}" CommandParameter="inside" />
          </StackPanel>
          <Menu>
            <MenuItem Header="_File">
              <MenuItem Header="Delete" Command="{Binding DeleteCommand}" CommandParameter="menu" IsEnabled="{Binding CanEdit}" />
            </MenuItem>
          </Menu>
        </StackPanel>
        """;

    private static readonly (string Pressed, bool Edits)[] GatedPresses = [("button", false), ("inside", false), ("menu", false), ("button", true), ("menu", true)];

    private static readonly (PostStatus? Status, string Deleted)[] GatedAnswers =
        [(PostStatus.Conflict, ""), (PostStatus.Conflict, ""), (PostStatus.Conflict, ""), (PostStatus.Rendered, "button"), (PostStatus.Rendered, "menu")];

    [Fact]
    [Trait("AC", "ENGINE-505")]
    public async Task TheEngineRefusesThePressOfADisabledButtonOrMenuItemAsync()
    {
        var html = await fixture.HtmlAsync(GatedBody, new Gated());
        var answers = new List<(PostStatus? Status, string Deleted)>();
        foreach (var (pressed, edits) in GatedPresses)
        {
            var model = new Gated();

            var outcome = await fixture.PostAsync(GatedBody, model, [.. GatedForm(html, pressed, edits).Select(static field => (field.Key, field.Value))]);

            answers.Add((outcome.Status, string.Join(',', model.Deleted)));
        }

        Assert.Equal(GatedAnswers, answers);
    }

    [Fact]
    [Trait("AC", "SSR-491")]
    public async Task ThePlanRefusesThePressOfADisabledButtonOrMenuItemAsync()
    {
        var page = await fixture.PlansLikeAvaloniaAsync(GatedBody, new Gated(), new Gated { CanEdit = true });
        var html = EngineFixture.Body(page, new Gated());
        var answers = new List<(PostStatus? Status, string Deleted)>();
        foreach (var (pressed, edits) in GatedPresses)
        {
            var model = new Gated();

            var status = await PlanForms.ApplyAsync(page.Plan, [model], GatedForm(html, pressed, edits), new Plans.AdapterSlotResolver());

            answers.Add((status, string.Join(',', model.Deleted)));
        }

        Assert.Equal(GatedAnswers, answers);
    }

    private const string LockedBody = """
        <StackPanel>
          <ComboBox IsEnabled="{Binding CanEdit}" SelectedIndex="{Binding Index}"><ComboBoxItem>a</ComboBoxItem><ComboBoxItem>b</ComboBoxItem><ComboBoxItem>c</ComboBoxItem></ComboBox>
          <StackPanel IsEnabled="{Binding CanEdit}">
            <ListBox SelectedIndex="{Binding Pick}"><ListBoxItem>a</ListBoxItem><ListBoxItem>b</ListBoxItem><ListBoxItem>c</ListBoxItem></ListBox>
            <Slider Minimum="0" Maximum="100" Value="{Binding Amount}" />
          </StackPanel>
          <CalendarDatePicker IsEnabled="{Binding CanEdit}" SelectedDate="{Binding Day}" />
          <ColorPicker IsEnabled="{Binding CanEdit}" Color="{Binding Tint}" />
          <RadioButton GroupName="g" IsChecked="{Binding First}" Content="A" />
          <RadioButton GroupName="g" IsEnabled="{Binding CanEdit}" IsChecked="{Binding Second}" Content="B" />
        </StackPanel>
        """;

    private static readonly (string Field, string Value)[] ForgedChoices = [("f0", "2"), ("f1", "2"), ("f2", "99"), ("f3", "2030-01-02"), ("f4", "#ff0000"), ("f5", "1"), ("f5", "0")];

    private static readonly string[] KeptChoices = [.. Enumerable.Repeat("0|0|1|2020-01-01|Blue|False|False", 6), "0|0|1|2020-01-01|Blue|True|False"];

    [Fact]
    [Trait("AC", "ENGINE-518")]
    public async Task TheEngineKeepsDisabledChoiceRangeDateAndColorInputsAsTheyAreAsync()
    {
        var shown = await fixture.HtmlAsync(LockedBody, new LockedChoices { CanEdit = true });
        var kept = new List<string>();
        foreach (var forged in ForgedChoices)
        {
            var model = new LockedChoices();

            await fixture.PostShownAsync(LockedBody, model, shown, forged);

            kept.Add(model.State);
        }

        Assert.Equal(KeptChoices, kept);
    }

    [Fact]
    [Trait("AC", "SSR-497")]
    public async Task ThePlanKeepsDisabledChoiceRangeDateAndColorInputsAsTheyAreAsync()
    {
        var page = await fixture.PlansLikeAvaloniaAsync(LockedBody, new LockedChoices(), new LockedChoices { CanEdit = true });
        var shown = await fixture.HtmlAsync(LockedBody, new LockedChoices { CanEdit = true });
        var kept = new List<(string State, PostStatus? Status)>();
        foreach (var forged in ForgedChoices)
        {
            var model = new LockedChoices();

            var status = await PlanForms.ApplyAsync(page.Plan, [model], Names.Form(shown, forged), new Plans.AdapterSlotResolver());

            kept.Add((model.State, status));
        }

        const string Following = """<StackPanel><CheckBox Name="edit" Content="Edit" /><ComboBox IsEnabled="{Binding #edit.IsChecked}" SelectedIndex="{Binding Index}"><ComboBoxItem>a</ComboBoxItem><ComboBoxItem>b</ComboBoxItem></ComboBox></StackPanel>""";
        var follows = new LockedChoices();
        var following = await fixture.CompileAsync(Following, follows);
        var left = await PlanForms.ApplyAsync(following.Plan, [follows], Names.On(following, follows, ("f1", "1")), new Plans.AdapterSlotResolver());

        Assert.Equal([.. KeptChoices.Select(static state => (state, (PostStatus?)PostStatus.Rendered))], kept);
        Assert.Null(left);
    }

    private static System.Collections.Immutable.ImmutableDictionary<string, string> GatedForm(string html, string pressed, bool edits) =>
        Names.Form(html, edits ? [("f0", "on")] : []).SetItem("_btn", Regex.Match(html, "name=\"_btn\" value=\"(\\d+\\|" + pressed + ")\"").Groups[1].Value);

    [Fact]
    [Trait("AC", "BUTTONS-140")]
    public async Task ADefaultButtonIsMarkedForTheKeyboardScriptAsync()
    {
        var html = await fixture.OrdinalHtmlAsync("""
            <StackPanel>
              <Button Content="Join" IsDefault="True" Command="{Binding PingCommand}" />
              <Button Content="Leave" Command="{Binding PingCommand}" />
            </StackPanel>
            """, new Profile());

        Assert.Matches("<button type=\"submit\" name=\"_btn\" value=\"0\\|\" data-aioros-default[^>]*>Join</button>", html);
        Assert.Matches("<button type=\"submit\" name=\"_btn\" value=\"1\\|\" class=\"[^\"]+\">Leave</button>", html);
    }

    [Fact]
    [Trait("AC", "BUTTONS-141")]
    public async Task AButtonBoundToAnItemPostsTheItemsDigestNotItsTextAsync()
    {
        const string Body = """
            <StackPanel>
              <ItemsControl ItemsSource="{Binding Notes}">
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="m:Note">
                    <Button Content="Reply" Command="{Binding $parent[ItemsControl].((m:Conversation)DataContext).ReplyCommand}" CommandParameter="{Binding}" />
                  </DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
              <Button Content="Ping" Command="{Binding PingCommand}" CommandParameter="7" />
            </StackPanel>
            """;
        var model = new Conversation();
        var page = await fixture.PlansLikeAvaloniaAsync(Body, model);
        var html = EngineFixture.Body(page, model);
        var values = Regex.Matches(html, "name=\"_btn\" value=\"[^|\"]*\\|([^\"]*)\"").Select(static match => match.Groups[1].Value).ToList();
        var engine = new Conversation();
        var planned = new Conversation();

        await fixture.PostInOrderAsync(Body, engine, ("_btn", "1|" + values[1]));
        await PlanForms.ApplyAsync(page.Plan, [planned], Names.On(page, planned, ("_btn", "1|" + values[1])), new Plans.AdapterSlotResolver());

        Assert.Equal(3, values.Count);
        Assert.All(values.Take(2), static value => Assert.Matches("^#[0-9a-f]{16}$", value));
        Assert.NotEqual(values[0], values[1]);
        Assert.Equal("7", values[2]);
        Assert.DoesNotContain("Fog is just", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Tavi", html, StringComparison.Ordinal);
        Assert.Equal(2, engine.Replied?.Id);
        Assert.Equal(2, planned.Replied?.Id);
    }

    [Fact]
    [Trait("AC", "BUTTONS-143")]
    public async Task AButtonClipsContentWiderThanItselfAsync()
    {
        const string Body = """
            <StackPanel Margin="10" HorizontalAlignment="Left">
              <Button Width="80" Height="40" Padding="0">
                <StackPanel Orientation="Horizontal"><Border Width="200" Height="20" Background="Red" /></StackPanel>
              </Button>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var web = await BrowserLayout.ScreenshotAsync(page, 300, 80);
        var desktop = await fixture.CaptureAsync(Body, width: 300, height: 80);

        Assert.Equal((255, 255, 255), Rgb(Pixels.At(desktop, 130, 30)));
        Assert.Equal((255, 255, 255), Rgb(Pixels.At(web, 130, 30)));
        Assert.Equal(255, Pixels.At(web, 50, 30).R);
        Assert.Equal(255, Pixels.At(desktop, 50, 30).R);
    }

    private static (int, int, int) Rgb((byte R, byte G, byte B) pixel) => (pixel.R, pixel.G, pixel.B);

    [Fact]
    [Trait("AC", "BUTTONS-144")]
    public async Task ACheckBoxWithACommandRunsItAsItIsClickedAsync()
    {
        const string Body = """<CheckBox IsChecked="{Binding Done, Mode=OneWay}" Content="Help centre" Command="{Binding ToggleCommand}" CommandParameter="s1" />""";
        var model = new Checklist();
        var html = await fixture.HtmlAsync(Body, model);
        var press = System.Text.RegularExpressions.Regex.Match(html, "<button type=\"submit\" name=\"_btn\" value=\"([^\"]+)\" hidden data-aioros-presses></button>");

        var outcome = await fixture.PostAsync(Body, model, ("_btn", press.Groups[1].Value));
        var after = EngineFixture.Body(outcome.Page!, model);

        Assert.True(press.Success, html);
        Assert.EndsWith("|s1", press.Groups[1].Value, StringComparison.Ordinal);
        Assert.DoesNotContain("data-change", html, StringComparison.Ordinal);
        Assert.Equal("s1", model.Toggled);
        Assert.Contains(" checked", after, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "TEXT-102")]
    public async Task ATextBoxsBoundSelectionTravelsWithAPressAsync()
    {
        const string Body = """
            <StackPanel>
              <TextBox Text="{Binding Text}" SelectionStart="{Binding SelectionStart, Mode=TwoWay}" SelectionEnd="{Binding SelectionEnd, Mode=TwoWay}" />
              <Button Content="Bold" Command="{Binding BoldCommand}" />
            </StackPanel>
            """;
        var html = await fixture.HtmlAsync(Body, new Manuscript());
        var field = System.Text.RegularExpressions.Regex.Match(html, "<input type=\"text\" name=\"(f[^\"]+)\"[^>]* data-aioros-selection");
        var button = System.Text.RegularExpressions.Regex.Match(html, "name=\"_btn\" value=\"([^\"]+)\"");
        var model = new Manuscript();

        var outcome = await fixture.PostAsync(Body, model, (field.Groups[1].Value, "hello world"), (field.Groups[1].Value + "!s", "6,11"), ("_btn", button.Groups[1].Value));
        var forged = new Manuscript();
        await fixture.PostAsync(Body, forged, (field.Groups[1].Value, "hello world"), (field.Groups[1].Value + "!s", "6;11"), ("_btn", button.Groups[1].Value));

        Assert.True(field.Success, html);
        var compiled = await fixture.CompileAsync(Body, new Manuscript());
        var planned = new Manuscript();
        var form = System.Collections.Immutable.ImmutableDictionary.CreateRange(new Dictionary<string, string> { [field.Groups[1].Value] = "hello world", [field.Groups[1].Value + "!s"] = "6,11", ["_btn"] = button.Groups[1].Value });
        Assert.True(compiled.Reusable, compiled.Failure);
        Assert.Null(await PlanForms.ApplyAsync(compiled.Plan, [planned], form, new Plans.AdapterSlotResolver()));
        Assert.Equal("hello world", planned.Text);
        Assert.Contains("hello **world**", EngineFixture.Body(outcome.Page!, model), StringComparison.Ordinal);
        Assert.Equal("****hello world", forged.Text);
    }
}
