using System.Collections.Immutable;
using System.Net;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class NavigationControlsTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "NAVIGATION-01")]
    public async Task SplitViewPanesAreDrawersAsync()
    {
        var page = await fixture.CompileAsync("""
            <SplitView a:Web.Id="side" a:Web.CollapseBelow="700" OpenPaneLength="200" IsPaneOpen="True" DisplayMode="Inline">
              <SplitView.Pane><TextBlock Text="Pane" /></SplitView.Pane>
              <TextBlock Text="Main" />
            </SplitView>
            """);

        var html = EngineFixture.Body(page);
        Assert.Matches("<aside popover id=\"side\" class=\"pv[0-9a-f]+\"><div[^>]*>Pane</div></aside><div class=\"c\" style=\"flex:1 1 0;min-width:0\"><div[^>]*>Main</div>", html);
        Assert.Contains("@media (max-width:699.98px)", page.Css, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-02")]
    public async Task ExpandersAreDetailsAsync()
    {
        var html = await fixture.HtmlAsync("""
            <StackPanel>
              <Expander Header="Open" IsExpanded="True"><TextBlock Text="Shown" /></Expander>
              <Expander Header="Closed"><TextBlock Text="Hidden" /></Expander>
            </StackPanel>
            """);
        var styles = (global::Avalonia.Styling.Styles)global::Avalonia.Markup.Xaml.AvaloniaRuntimeXamlLoader.Load("""
            <Styles xmlns="https://github.com/avaloniaui">
              <Style Selector="Border.code"><Setter Property="Background" Value="#FF0000" /></Style>
              <Style Selector="SelectableTextBlock.source"><Setter Property="Foreground" Value="#00FF00" /></Style>
            </Styles>
            """);
        await fixture.Engine.InvokeAsync(() => global::Avalonia.Application.Current!.Styles.Add(styles), TestContext.Current.CancellationToken);
        Runtime.Rendering.CompiledPage styled;
        try
        {
            styled = await fixture.CompileAsync("""
                <Expander Header="Closed"><Border Classes="code" Padding="4"><SelectableTextBlock Classes="source" Text="code" /></Border></Expander>
                """);
        }
        finally
        {
            await fixture.Engine.InvokeAsync(() => global::Avalonia.Application.Current!.Styles.Remove(styles), TestContext.Current.CancellationToken);
        }

        Assert.Matches("<details class=\"c[^\"]*\" open><summary[^>]*>(?:(?!</summary>).)*>Open</div>(?:(?!</summary>).)*<svg [^>]*class=\"[^\"]*xfc[^\"]*\"(?:(?!</summary>).)*</summary><div class=\"c[^\"]*\"><div[^>]*>Shown</div></div></details>", html);
        Assert.Matches("<details class=\"c[^\"]*\"><summary[^>]*>(?:(?!</summary>).)*>Closed</div>(?:(?!</summary>).)*<svg [^>]*class=\"[^\"]*xfc[^\"]*\"", html);
        Assert.Contains("background:#ff0000", styled.Css, StringComparison.Ordinal);
        Assert.Contains("color:#00ff00", styled.Css, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-03")]
    public async Task MenusAreToolbarsOfPopoverMenusAsync()
    {
        var html = await fixture.HtmlAsync("""
            <Menu>
              <MenuItem Header="_File">
                <MenuItem Header="Docs" a:Web.Href="/docs" />
              </MenuItem>
              <MenuItem Header="Help" a:Web.Href="/help" />
            </Menu>
            """);

        Assert.Matches("^<menu role=\"menubar\" data-aioros-overlay id=\"aioros-through1\" class=\"mb[^\"]*\"><li role=\"none\"><button type=\"button\" role=\"menuitem\" aria-haspopup=\"menu\" class=\"mbi [^\"]+\" popovertarget=\"m1\" style=\"anchor-name:--m1\"><span class=\"olt\">File</span></button>"
            + "<div popover id=\"m1\" role=\"menu\" data-aioros-overlay data-aioros-outside=\"close\" data-aioros-through=\"aioros-through1\" class=\"menu k[0-9a-f]+\" style=\"position-anchor:--m1;position-area:bottom span-right;position-try-fallbacks:flip-inline,flip-block,flip-block flip-inline;\"><a role=\"menuitem\" tabindex=\"-1\" class=\"mi [^\"]+\" href=\"/docs\"><span class=\"mh olt\">Docs</span></a></div></li>"
            + "<li role=\"none\"><a role=\"menuitem\" class=\"mbi [^\"]+\" href=\"/help\"><span class=\"mh olt\">Help</span></a></li></menu>$", html);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-04")]
    public async Task MenuItemsWithCommandsSubmitThemAsync()
    {
        var editor = new Editor();
        const string Body = """
            <Button Content="Actions">
              <Button.Flyout>
                <MenuFlyout>
                  <MenuItem Header="Open" Command="{Binding OpenCommand}" CommandParameter="notes" />
                  <MenuItem Header="Delete" Command="{Binding DeleteCommand}" />
                </MenuFlyout>
              </Button.Flyout>
            </Button>
            """;

        var html = await fixture.HtmlAsync(Body, editor);
        var outcome = await fixture.PostAsync(Body, editor, ("_btn", "0|notes"));

        Assert.Matches("<button type=\"submit\" name=\"_btn\" value=\"0\\|notes\" role=\"menuitem\" tabindex=\"-1\" class=\"mi [^\"]+\"><span class=\"mh olt\">Open</span></button>", html);
        Assert.Matches("<button type=\"submit\" name=\"_btn\" value=\"1\\|\" role=\"menuitem\" tabindex=\"-1\" class=\"mi [^\"]+\" disabled><span class=\"mh olt\">Delete</span></button>", html);
        Assert.Equal(PostStatus.Rendered, outcome.Status);
        Assert.Equal("notes", editor.Opened);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-123")]
    public async Task ASubMenusCommandItemsTakeTheLookOfTheirCommandsStateAsync()
    {
        var page = await fixture.CompileAsync("""
            <Menu VerticalAlignment="Top">
              <MenuItem Header="_File">
                <MenuItem Header="Plain" />
                <MenuItem Header="Open" Command="{Binding OpenCommand}" CommandParameter="notes" />
                <MenuItem Header="Delete" Command="{Binding DeleteCommand}" />
              </MenuItem>
            </Menu>
            """, new Editor());

        var looks = await BrowserLayout.EvaluateAsync(page, EngineFixture.Body(page, new Editor()), 600, 300, """
            () => ['Plain', 'Open', 'Delete'].map(t => { const e = [...document.querySelectorAll('[role=menuitem]')].find(x => x.textContent.trim() === t); return getComputedStyle(e).color + (e.disabled ? ' disabled' : ''); }).join(' | ')
            """);
        var shown = looks.Split(" | ");

        Assert.Equal(shown[0], shown[1]);
        Assert.EndsWith(" disabled", shown[2], StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-486")]
    public async Task MenuItemsCommandsAreThePlansAsync()
    {
        const string Body = """
            <StackPanel>
              <Menu>
                <MenuItem Header="_File">
                  <MenuItem Header="Open" Command="{Binding OpenCommand}" CommandParameter="notes" />
                  <MenuItem Header="Third" Command="{Binding SaveCommand}"><MenuItem.CommandParameter><x:Int32>3</x:Int32></MenuItem.CommandParameter></MenuItem>
                  <MenuItem Header="High" Command="{Binding SaveCommand}" CommandParameter="{x:Static m:Level.High}" />
                </MenuItem>
              </Menu>
            </StackPanel>
            """;
        var page = await fixture.PlansLikeAvaloniaAsync(Body, new Editor());
        var html = EngineFixture.Body(page, new Editor());
        var open = Regex.Match(html, "name=\"_btn\" value=\"(\\d+\\|notes)\"").Groups[1].Value;
        var third = Regex.Match(html, "name=\"_btn\" value=\"(\\d+\\|3)\"").Groups[1].Value;
        var high = Regex.Match(html, "name=\"_btn\" value=\"(\\d+\\|High)\"").Groups[1].Value;
        var resolver = new Plans.AdapterSlotResolver();
        var editor = new Editor();

        var status = await PlanForms.ApplyAsync(page.Plan, [editor], ImmutableDictionary<string, string>.Empty.Add("_btn", open), resolver);

        Assert.Equal(PostStatus.Rendered, status);
        Assert.Equal("notes", editor.Opened);
        Assert.Null(PlanForms.Refusal(page.Plan, [new Editor()], ImmutableDictionary<string, string>.Empty.Add("_btn", open), resolver));
        var saving = new Editor();
        var saved = await PlanForms.ApplyAsync(page.Plan, [saving], ImmutableDictionary<string, string>.Empty.Add("_btn", third), resolver);
        Assert.Equal(PostStatus.Rendered, saved);
        Assert.Equal(1, saving.Saved);
        Assert.NotEmpty(high);
        Assert.Equal("a button it holds no command of: " + high, PlanForms.Refusal(page.Plan, [new Editor()], ImmutableDictionary<string, string>.Empty.Add("_btn", high), resolver));
    }

    [Fact]
    [Trait("AC", "NAVIGATION-05")]
    public async Task MenuItemsShowIconsGesturesChecksAndSeparatorsAsync()
    {
        var html = await fixture.HtmlAsync("""
            <Button Content="More">
              <Button.Flyout>
                <MenuFlyout>
                  <MenuItem Header="_Settings" a:Web.Href="/settings" InputGesture="Ctrl+OemComma">
                    <MenuItem.Icon><a:Icon Kind="settings" /></MenuItem.Icon>
                  </MenuItem>
                  <Separator />
                  <MenuItem Header="Word__wrap" ToggleType="CheckBox" IsChecked="True" />
                  <MenuItem Header="-" />
                </MenuFlyout>
              </Button.Flyout>
            </Button>
            """);

        Assert.Matches("<a role=\"menuitem\" tabindex=\"-1\" class=\"mi [^\"]+\" href=\"/settings\"><span class=\"mic\" style=\"[^\"]*flex:0 0 16px;[^\"]*\"><svg viewBox=\"0 0 24 24\" aria-hidden=\"true\" width=\"16\" height=\"16\"[^>]*>.*?</svg></span><span class=\"mh olt\">Settings</span><kbd class=\"kg\" style=\"[^\"]*\">Ctrl\\+,</kbd></a><hr class=\"k[0-9a-f]+\">", html);
        Assert.Matches("<button type=\"submit\" name=\"_btn\" value=\"0\\|\" role=\"menuitemcheckbox\" aria-checked=\"true\" tabindex=\"-1\" class=\"mi [^\"]+\"><svg aria-hidden=\"true\" style=\"position:absolute;[^\"]*\"[^>]*><g [^>]*><path d=\"[^\"]+\" fill=\"#000000\"[^>]*/></g></svg><span class=\"mh olt\">Word_wrap</span></button><hr class=\"k[0-9a-f]+\"></div>", html);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-06")]
    public async Task SubmenusAreNestedPopoversAsync()
    {
        var html = await fixture.HtmlAsync("""
            <Menu>
              <MenuItem Header="Edit">
                <MenuItem Header="Find">
                  <MenuItem Header="Next" a:Web.Href="/next" />
                </MenuItem>
              </MenuItem>
            </Menu>
            """);

        Assert.Matches("<button type=\"button\" role=\"menuitem\" aria-haspopup=\"menu\" tabindex=\"-1\" class=\"mi [^\"]+\" popovertarget=\"m2\" style=\"anchor-name:--m2\"><span class=\"mh olt\">Find</span><svg aria-hidden=\"true\" style=\"flex-shrink:0;margin-left:12px\"[^>]*>.*?</svg></button>"
            + "<div popover id=\"m2\" role=\"menu\" data-aioros-overlay class=\"menu k[0-9a-f]+\" style=\"position-anchor:--m2;position-area:right span-bottom;margin-left:-4px;position-try-fallbacks:flip-block,flip-inline,flip-inline flip-block;\"><a role=\"menuitem\" tabindex=\"-1\" class=\"mi [^\"]+\" href=\"/next\"><span class=\"mh olt\">Next</span></a></div></div>", html);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-07")]
    public async Task FlyoutsArePopoversWithThePresenterLookAsync()
    {
        var page = await fixture.CompileAsync("""
            <Button Content="Info">
              <Button.Flyout>
                <Flyout Placement="BottomEdgeAlignedRight"><TextBlock Text="Details" /></Flyout>
              </Button.Flyout>
            </Button>
            """);

        var html = EngineFixture.Body(page);
        Assert.Matches("<button type=\"button\" popovertarget=\"m1\" class=\"[^\"]+\" style=\"anchor-name:--m1\">Info</button>"
            + "<div popover id=\"m1\" role=\"dialog\" data-aioros-outside=\"close\" class=\"fly (k[0-9a-f]+)\" style=\"position-anchor:--m1;position-area:bottom span-left;position-try-fallbacks:flip-inline,flip-block,flip-block flip-inline;\"><div[^>]*>Details</div></div>", html);
        var look = System.Text.RegularExpressions.Regex.Match(html, "class=\"fly (k[0-9a-f]+)\"").Groups[1].Value;
        Assert.Matches($"\\.{look}\\{{width:max-content;min-width:96px;max-width:456px;background:#f2f2f2;border-color:[^;]+;border-width:1px 1px 1px 1px;border-style:solid;border-radius:5px 5px 5px 5px;padding:11px 12px 12px 12px;box-shadow:none;", page.Css);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-08")]
    public async Task ToolTipsAreCssBubblesAsync()
    {
        var page = await fixture.CompileAsync("""<Button Content="Save" ToolTip.Tip="Saves the file" ToolTip.ShowDelay="250" />""");

        var html = ControlHarness.OrdinalBody(page);
        Assert.Matches("^<span class=\"tip\" data-aioros-overlay data-between=\"100\"><button type=\"submit\" name=\"_btn\" value=\"0\\|\" aria-describedby=\"m1\"[^>]*>Save</button><span role=\"tooltip\" id=\"m1\" class=\"tt k[0-9a-f]+ k[0-9a-f]+\" style=\"[^\"]+\" data-aioros-tip-at=\"[0-9.]+ [0-9.]+\">Saves the file</span></span>$", html);
        Assert.Contains(".tip{display:contents;", page.Css, StringComparison.Ordinal);
        Assert.Contains(".tip:hover>.tt,.tip:has(:focus-visible)>.tt{opacity:1;visibility:visible;", page.Css, StringComparison.Ordinal);
        Assert.Matches("\\.k[0-9a-f]+\\{--tip-delay:250ms;\\}", page.Css);
        Assert.Matches("\\.k[0-9a-f]+\\{width:max-content;max-width:320px;background:#f2f2f2;border-color:[^;]+;border-width:1px 1px 1px 1px;border-style:solid;border-radius:5px 5px 5px 5px;padding:5px 8px 7px 8px;box-shadow:none;font-size:12px;", page.Css);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-47")]
    public async Task BoundToolTipsFollowTheirTextAsync()
    {
        const string Body = """<Border Padding="4" ToolTip.Tip="{Binding Description}"><TextBlock Text="Badge" /></Border>""";
        var models = new[] { new Described(null), new Described("A category") };
        foreach (var compiled in models)
        {
            var planned = await fixture.CompileAsync(Body, compiled);
            Assert.True(planned.Reusable, planned.Failure);
            foreach (var model in models)
            {
                Assert.Equal(EngineFixture.Body(await fixture.CompileAsync(Body, model), model), EngineFixture.Body(planned, model));
            }
        }

        Assert.Contains(">A category</span></span>", await fixture.HtmlAsync(Body, models[1]), StringComparison.Ordinal);
        Assert.DoesNotContain("tooltip", await fixture.HtmlAsync(Body, models[0]), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-71")]
    public async Task ConvertedToolTipsFollowTheirTextAsync()
    {
        const string Body = """<Border Padding="4" ToolTip.Tip="{Binding Description, Converter={x:Static m:Loud.Instance}}"><TextBlock Text="Badge" /></Border>""";
        var models = new[] { new Described(null), new Described("A category") };
        foreach (var compiled in models)
        {
            var planned = await fixture.CompileAsync(Body, compiled);
            var saved = PlansFile.Read(PlansFile.Write([new PlannedPage("/", "light", planned)]).Json, new Plans.AdapterSlotResolver()).Single().Page;
            Assert.True(planned.Reusable, planned.Failure);
            foreach (var model in models)
            {
                var expected = EngineFixture.Body(await fixture.CompileAsync(Body, model), model);
                Assert.Equal(expected, EngineFixture.Body(planned, model));
                Assert.Equal(expected, EngineFixture.Body(saved, model));
            }
        }

        Assert.Contains(">A CATEGORY</span></span>", await fixture.HtmlAsync(Body, models[1]), StringComparison.Ordinal);
        Assert.DoesNotContain("tooltip", await fixture.HtmlAsync(Body, models[0]), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-48")]
    public async Task ErrorsSetInTheXamlAreWrittenAsRenderedAsync()
    {
        const string Body = """
            <StackPanel>
              <TextBox Width="200" DataValidationErrors.Error="{x:Static m:NavigationSamples.Invalid}" />
              <NumericUpDown Width="200" DataValidationErrors.Error="{x:Static m:NavigationSamples.Invalid}" />
              <TextBlock Text="{Binding Text}" />
            </StackPanel>
            """;
        var planned = await fixture.CompileAsync(Body, Tile.On);

        Assert.True(planned.Reusable, planned.Failure);
        foreach (var model in new[] { Tile.On, Tile.Off })
        {
            var expected = EngineFixture.Body(await fixture.CompileAsync(Body, model), model);
            Assert.Equal(expected, EngineFixture.Body(planned, model));
            Assert.Equal(2, Alerts(expected).Count);
        }
    }

    [Fact]
    [Trait("AC", "NAVIGATION-09")]
    public async Task NotificationCardsAreStatusCardsAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <StackPanel.DataTemplates>
                <DataTemplate DataType="Notification"><StackPanel><TextBlock Text="{Binding Title}" /><TextBlock Text="{Binding Message}" /></StackPanel></DataTemplate>
              </StackPanel.DataTemplates>
              <NotificationCard NotificationType="Success" Content="{x:Static m:NavigationSamples.Saved}" />
              <NotificationCard NotificationType="Error" Content="Failed" />
            </StackPanel>
            """);

        var html = EngineFixture.Body(page);
        Assert.Contains(">Saved</div>", html, StringComparison.Ordinal);
        Assert.Contains(">The file was saved.</div>", html, StringComparison.Ordinal);
        Assert.Contains(">Failed</div>", html, StringComparison.Ordinal);
        Assert.Matches("height:4px;[^}]*background:#128b44;", page.Css);
        Assert.Matches("height:4px;[^}]*background:#f03916;", page.Css);
        Assert.Contains("box-shadow:0px 6px 8px 0px rgba(0,0,0,0.31);", page.Css, StringComparison.Ordinal);
        Assert.DoesNotMatch("opacity:0\\.0|transform:matrix\\(0\\.85", page.Css);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-13")]
    public async Task ValidationErrorsFollowTheirFieldsAsync()
    {
        var order = new ValidatedOrder();
        var registration = new Registration();

        var rejected = await fixture.PostInOrderAsync("""<TextBox Text="{Binding Quantity}" VerticalAlignment="Top" />""", order, ("f0", "0"));
        var planned = await fixture.CompileAsync("""<TextBox Text="{Binding Name}" VerticalAlignment="Top" />""", registration);
        var withButton = await fixture.CompileAsync("""<StackPanel><TextBox Text="{Binding Name}" /><Button Content="Save" Command="{Binding SubmitCommand}" /><Button Content="Hover me" ToolTip.Tip="A tip" /></StackPanel>""", new Registration());
        var invalid = await fixture.PostInOrderAsync("""<TextBox Text="{Binding Name}" VerticalAlignment="Top" />""", registration, ("f0", string.Empty));
        var applied = new Registration();
        var status = await Runtime.Rendering.PlanForms.ApplyAsync(planned.Plan, [applied], Names.On(planned, applied, ("f0", string.Empty)), new Plans.AdapterSlotResolver());

        Assert.Matches("^<div class=\"wb[^\"]*\"><input [^>]*name=\"f0\" data-change data-delay=\"300\" aria-invalid=\"true\" aria-describedby=\"e0\"[^>]*><div id=\"e0\" class=\"vw\"><div role=\"alert\" class=\"ve[0-9a-f]+\">Order at least one. \\(Parameter 'value'\\)</div></div></div>$", ControlHarness.OrdinalBody(rejected.Page!, order));
        Assert.Equal(1, order.Quantity);
        Assert.True(planned.Reusable, planned.Failure);
        Assert.DoesNotContain("role=\"alert\"", ControlHarness.OrdinalBody(planned, new Registration()), StringComparison.Ordinal);
        Assert.Matches("<div role=\"alert\" class=\"ve[0-9a-f]+\">A name is required.</div></div></div>$", ControlHarness.OrdinalBody(invalid.Page!, registration));
        Assert.Equal(Runtime.Rendering.PostStatus.Rendered, status);
        Assert.Equal(Alerts(EngineFixture.Body(invalid.Page!, registration)), Alerts(EngineFixture.Body(planned, applied)));
        Assert.Matches("\\[aria-invalid=\"true\"\\]\\{[^}]*border-color:[^}]+\\}", planned.Css);
        Assert.True(withButton.Reusable, withButton.Failure);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-46")]
    public async Task ValidatingModelsPlanTheErrorsOfEveryValidatedBindingAsync()
    {
        const string Body = """
            <StackPanel>
              <TextBox IsReadOnly="True" Text="{Binding Code, Mode=OneWay}" />
              <TextBox Text="{Binding Name}" />
              <CalendarDatePicker SelectedDate="{Binding Start}" />
              <ContentControl Tag="inner">
                <ContentControl.Template>
                  <ControlTemplate><TextBox Text="{TemplateBinding Tag}" /></ControlTemplate>
                </ContentControl.Template>
              </ContentControl>
            </StackPanel>
            """;
        var planned = await fixture.CompileAsync(Body, new Enrollment());
        var expected = EngineFixture.Body(await fixture.CompileAsync(Body, Enrollment.Invalid()), Enrollment.Invalid());

        Assert.True(planned.Reusable, planned.Failure);
        Assert.Equal(["A code has three letters.", "A name is required.", "A start is required."], Alerts(expected));
        Assert.Equal(Alerts(expected), Alerts(EngineFixture.Body(planned, Enrollment.Invalid())));
        Assert.Equal(EngineFixture.Body(await fixture.CompileAsync(Body, new Enrollment()), new Enrollment()), EngineFixture.Body(planned, new Enrollment()));
    }

    [Fact]
    [Trait("AC", "NAVIGATION-81")]
    public async Task TemplatePartsBoundToTheirControlShowNoModelErrorsAsync()
    {
        const string Body = """
            <StackPanel>
              <TextBox Text="{Binding Name}" />
              <ContentControl Tag="Blue">
                <ContentControl.Template>
                  <ControlTemplate>
                    <ComboBox ItemsSource="{x:Static m:Swatches.Names}" SelectedItem="{Binding RelativeSource={RelativeSource TemplatedParent}, Path=Tag, Mode=TwoWay}" />
                  </ControlTemplate>
                </ContentControl.Template>
              </ContentControl>
            </StackPanel>
            """;
        var planned = await fixture.CompileAsync(Body, new Enrollment());
        var expected = EngineFixture.Body(await fixture.CompileAsync(Body, Enrollment.Invalid()), Enrollment.Invalid());

        Assert.True(planned.Reusable, planned.Failure);
        Assert.Equal(["A name is required."], Alerts(expected));
        Assert.Equal(Alerts(expected), Alerts(EngineFixture.Body(planned, Enrollment.Invalid())));
        Assert.Equal(EngineFixture.Body(await fixture.CompileAsync(Body, new Enrollment()), new Enrollment()), EngineFixture.Body(planned, new Enrollment()));
    }

    [Fact]
    [Trait("AC", "NAVIGATION-10")]
    public async Task CommandBarsAreToolbarsAsync()
    {
        var editor = new Editor();
        const string Body = """
            <CommandBar>
              <CommandBar.Content><TextBlock Text="Document" /></CommandBar.Content>
              <CommandBarButton Label="Save" Command="{Binding SaveCommand}"><CommandBarButton.Icon><a:Icon Kind="check" /></CommandBarButton.Icon></CommandBarButton>
              <CommandBarSeparator />
              <CommandBar.SecondaryCommands>
                <CommandBarButton Label="Delete" Command="{Binding DeleteCommand}" />
                <CommandBarSeparator />
                <CommandBarButton Label="Open" Command="{Binding OpenCommand}" CommandParameter="recent" />
              </CommandBar.SecondaryCommands>
            </CommandBar>
            """;

        var html = await fixture.OrdinalHtmlAsync(Body, editor);
        await fixture.PostInOrderAsync(Body, editor, ("_btn", "2|recent"));

        Assert.Matches("^<menu class=\"cb k[0-9a-f]+\"><li class=\"cbc\"><div[^>]*>Document</div></li>"
            + "<li><button type=\"submit\" name=\"_btn\" value=\"0\\|\" class=\"cbb [^\"]+\"><svg [^>]*width=\"16\"[^>]*>.*?</svg><span class=\"cbl\">Save</span></button></li>"
            + "<li role=\"separator\" class=\"cbs\" style=\"background:[^\"]+\"></li>"
            + "<li><button type=\"button\" class=\"cbb cbm\" popovertarget=\"m1\" style=\"anchor-name:--m1;[^\"]*\" aria-label=\"More\"><svg[^>]*>.*?</svg></button>"
            + "<div popover id=\"m1\" data-aioros-outside=\"close\" class=\"menu mn[0-9a-f]+\" style=\"position-anchor:--m1;[^\"]*\"><button type=\"submit\" name=\"_btn\" value=\"1\\|\" class=\"mi\" disabled><span>Delete</span></button><hr>"
            + "<button type=\"submit\" name=\"_btn\" value=\"2\\|recent\" class=\"mi\"><span>Open</span></button></div></li></menu>$", html);
        Assert.Equal("recent", editor.Opened);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-11")]
    public async Task CommandBarToggleButtonsAreCheckboxFieldsAsync()
    {
        var editor = new Editor();
        const string Body = """<CommandBarToggleButton Label="Bold" IsChecked="{Binding Bold}"><CommandBarToggleButton.Icon><a:Icon Kind="zap" /></CommandBarToggleButton.Icon></CommandBarToggleButton>""";

        var html = await fixture.OrdinalHtmlAsync(Body, editor);
        await fixture.PostInOrderAsync(Body, editor);

        Assert.Matches("^<label class=\"cbb [^\"]*cbt[0-9a-f]+\"><input type=\"checkbox\" class=\"cbx\" name=\"f0\" value=\"on\" data-change checked><svg [^>]*>.*?</svg><span class=\"cbl\">Bold</span></label>$", html);
        Assert.False(editor.Bold);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-118")]
    public async Task ATransitioningControlsOwnTemplateShowsItsTextContentAsync()
    {
        var page = await fixture.PlansLikeAvaloniaAsync("""
            <StackPanel Orientation="Horizontal">
              <StackPanel.Styles><Style Selector="TextBlock.price"><Setter Property="FontSize" Value="52" /></Style></StackPanel.Styles>
              <TransitioningContentControl Content="{Binding Price}">
                <TransitioningContentControl.ContentTemplate>
                  <DataTemplate x:DataType="x:String"><TextBlock Classes="price" Text="{Binding}" /></DataTemplate>
                </TransitioningContentControl.ContentTemplate>
              </TransitioningContentControl>
              <TextBlock Text="/month" VerticalAlignment="Bottom" />
              <ContentControl Content="Static">
                <ContentControl.ContentTemplate><DataTemplate x:DataType="x:String"><TextBlock Classes="price" Text="{Binding}" /></DataTemplate></ContentControl.ContentTemplate>
              </ContentControl>
            </StackPanel>
            """, new PriceModel(), new PriceModel { Price = "$19" });
        var html = EngineFixture.Body(page, new PriceModel { Price = "$19" });
        var price = System.Text.RegularExpressions.Regex.Match(html, "data-aioros-transition=\"[^\"]+\"><div class=\"(k[0-9a-f]+)\">\\$19</div></div>");

        Assert.True(price.Success, html);
        Assert.Contains($"<div class=\"{price.Groups[1].Value}\">Static</div>", html, StringComparison.Ordinal);
        Assert.Matches($$"""\.{{price.Groups[1].Value}}\{[^}]*font-size:52px;""", page.Css);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-12")]
    public async Task TransitioningContentNamesItsTransitionAndEntersWithoutItAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <TransitioningContentControl><TextBlock Text="Faded" /></TransitioningContentControl>
              <TransitioningContentControl>
                <TransitioningContentControl.PageTransition><PageSlide Duration="0:0:0.3" /></TransitioningContentControl.PageTransition>
                <TextBlock Text="Slid" />
              </TransitioningContentControl>
              <TransitioningContentControl>
                <TransitioningContentControl.PageTransition><CrossFade Duration="0:0:0.35" FadeInEasing="CubicEaseOut" FadeOutEasing="QuadraticEaseIn" /></TransitioningContentControl.PageTransition>
                <TextBlock Text="Eased" />
              </TransitioningContentControl>
              <TransitioningContentControl IsTransitionReversed="True">
                <TransitioningContentControl.PageTransition><PageSlide Duration="0:0:0.2" Orientation="Vertical" /></TransitioningContentControl.PageTransition>
                <TextBlock Text="Back" />
              </TransitioningContentControl>
              <TransitioningContentControl PageTransition="{x:Null}"><TextBlock Text="Still" /></TransitioningContentControl>
            </StackPanel>
            """);

        var html = EngineFixture.Body(page);
        var marked = System.Text.RegularExpressions.Regex.Matches(html, "<div class=\"c (k[0-9a-f]+)\" data-aioros-transition=\"([^\"]+)\"><div[^>]*>(\\w+)</div></div>")
            .ToDictionary(match => match.Groups[3].Value, match => (Class: match.Groups[1].Value, Transition: match.Groups[2].Value));

        Assert.Equal(["Faded", "Slid", "Eased", "Back"], marked.Keys);
        Assert.Equal(
            ["fade 125 linear linear", "slide-x 300 linear linear 1", "fade 350 cubic-bezier(.11,0,.5,0) cubic-bezier(.33,1,.68,1)", "slide-y 200 linear linear 0"],
            marked.Values.Select(value => value.Transition));
        Assert.All(marked.Values, value => Assert.Matches($$"""\.{{value.Class}}\{[^}]*overflow:clip;[^}]*position:relative;[^}]*\}""", page.Css));
        Assert.DoesNotContain("animation", page.Css, StringComparison.Ordinal);
        Assert.DoesNotContain("@keyframes", page.Css, StringComparison.Ordinal);
        Assert.Matches("<div class=\"c( k[0-9a-f]+)?\"><div[^>]*>Still</div></div>", html);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-119")]
    public async Task ARotate3DTransitionTurnsThePagesAsAvaloniaDoesAsync()
    {
        var marks = await fixture.CompileAsync("""
            <StackPanel>
              <TransitioningContentControl>
                <TransitioningContentControl.PageTransition><Rotate3DTransition Duration="0:0:0.4" /></TransitioningContentControl.PageTransition>
                <TextBlock Text="Turned" />
              </TransitioningContentControl>
              <TransitioningContentControl IsTransitionReversed="True">
                <TransitioningContentControl.PageTransition><Rotate3DTransition Duration="0:0:0.25" Orientation="Vertical" Depth="600" SlideInEasing="CubicEaseOut" /></TransitioningContentControl.PageTransition>
                <TextBlock Text="Back" />
              </TransitioningContentControl>
            </StackPanel>
            """);
        var page = await fixture.CompileAsync("""
            <Border Width="300" Height="200" HorizontalAlignment="Left" VerticalAlignment="Top" Margin="50">
              <TransitioningContentControl>
                <TransitioningContentControl.PageTransition><Rotate3DTransition Duration="0:0:0.4" /></TransitioningContentControl.PageTransition>
                <Border Background="Red"><TextBlock Text="Earth" FontSize="40" HorizontalAlignment="Center" VerticalAlignment="Center" /></Border>
              </TransitioningContentControl>
            </Border>
            """);
        var web = await BrowserLayout.ClockedAsync(page, 400, 300, [], async tab =>
        {
            await tab.EvaluateAsync("source => import('data:text/javascript;base64,' + source).then(m => { window.turns = m.default })", Convert.ToBase64String(Aioros.Targets.Ssr.Documents.TransitionScript.Bytes.ToArray()));
            await tab.EvaluateAsync("""
                () => {
                  const t = document.querySelector('[data-aioros-transition]'), next = t.cloneNode(true);
                  next.querySelector('span, div > div').closest('div').style.background = 'blue';
                  next.innerHTML = next.innerHTML.replace('Earth', 'Mars');
                  const layer = window.turns.b(t, next);
                  t.innerHTML = next.innerHTML;
                  window.turns.a(t, layer);
                  document.getAnimations().forEach(a => { a.pause(); a.currentTime = 200; });
                }
                """);
            return await tab.ScreenshotAsync();
        });
        var desktop = await fixture.CaptureAsync("""
            <Grid Width="300" Height="200" HorizontalAlignment="Left" VerticalAlignment="Top" Margin="50" ClipToBounds="True">
              <Border Background="Blue"><Border.RenderTransform><Rotate3DTransform AngleY="45" Depth="300" CenterZ="-150" /></Border.RenderTransform><TextBlock Text="Mars" FontSize="40" HorizontalAlignment="Center" VerticalAlignment="Center" /></Border>
              <Border Background="Red"><Border.RenderTransform><Rotate3DTransform AngleY="-45" Depth="300" CenterZ="-150" /></Border.RenderTransform><TextBlock Text="Earth" FontSize="40" HorizontalAlignment="Center" VerticalAlignment="Center" /></Border>
            </Grid>
            """, null, 400, 300);

        var marked = Regex.Matches(EngineFixture.Body(marks), "data-aioros-transition=\"([^\"]+)\"").Select(match => match.Groups[1].Value);
        Assert.Equal(["turn-x 400 linear linear 1 _", "turn-y 250 linear cubic-bezier(.33,1,.68,1) 0 600"], marked);
        Assert.InRange(Pixels.Differing(desktop, web, 400, 300), 0, 0.03);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-114")]
    public async Task ABoundTransitioningContentKeepsThePlanAsync()
    {
        const string Body = """
            <StackPanel>
              <TransitioningContentControl Content="{Binding Selected}">
                <TransitioningContentControl.PageTransition><CrossFade Duration="0:0:0.35" /></TransitioningContentControl.PageTransition>
                <TransitioningContentControl.ContentTemplate>
                  <DataTemplate x:DataType="m:Planet">
                    <StackPanel><TextBlock Text="{Binding Name}" /><TextBlock Text="{Binding Kind}" /></StackPanel>
                  </DataTemplate>
                </TransitioningContentControl.ContentTemplate>
              </TransitioningContentControl>
              <Button Content="Pick" Command="{Binding PickCommand}" />
            </StackPanel>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, new Planets(), new Planets { Selected = Planets.Jupiter });
        var laid = await fixture.RenderAsync(EngineFixture.Page("Transitioned", "Pages/PlainShell/Layout.axaml"), "light", null, new Planets { Selected = Planets.Jupiter });
        var posted = new Planets();
        var answer = await fixture.PostInOrderAsync(Body, posted, ("_btn", "0|"));
        var shown = EngineFixture.Body(answer.Page!, posted);

        Assert.True(planned.Reusable, planned.Failure);
        Assert.Contains(">Jupiter<", EngineFixture.Body(planned, new Planets { Selected = Planets.Jupiter }), StringComparison.Ordinal);
        Assert.True(laid.Reusable, laid.Failure);
        Assert.Contains(">Gas giant<", EngineFixture.Body(laid, null, new Planets { Selected = Planets.Jupiter }), StringComparison.Ordinal);
        Assert.Same(Planets.Jupiter, posted.Selected);
        Assert.Contains(">Gas giant<", shown, StringComparison.Ordinal);
        Assert.DoesNotContain(">Rocky<", shown, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-127")]
    public async Task ACommandButtonInATransitioningContentsTemplateRunsInTheContentTheListSelectedAsync()
    {
        const string Body = """
            <StackPanel>
              <TransitioningContentControl Content="{Binding Selected}">
                <TransitioningContentControl.PageTransition><CrossFade Duration="0:0:0.35" /></TransitioningContentControl.PageTransition>
                <TransitioningContentControl.ContentTemplate>
                  <DataTemplate x:DataType="m:Planet">
                    <StackPanel>
                      <TextBlock Text="{Binding Name}" />
                      <Button Content="Play" Command="{Binding $parent[UserControl].((m:Arcade)DataContext).PlayCommand}" />
                    </StackPanel>
                  </DataTemplate>
                </TransitioningContentControl.ContentTemplate>
              </TransitioningContentControl>
              <ListBox ItemsSource="{Binding Games}" SelectedIndex="{Binding Index}">
                <ListBox.ItemTemplate><DataTemplate x:DataType="m:Planet"><TextBlock Text="{Binding Name}" /></DataTemplate></ListBox.ItemTemplate>
              </ListBox>
            </StackPanel>
            """;
        var shown = await fixture.HtmlAsync(Body, new Arcade());
        var list = Regex.Match(shown, "<input type=\"radio\"[^>]*name=\"(f[^\"]+)\"").Groups[1].Value;
        var picked = await fixture.PostAsync(Body, new Arcade(), (list, "1"), ("_chg", list[1..]));
        var answer = EngineFixture.Body(picked.Page!, new Arcade { Index = 1 });
        var play = Regex.Match(answer, "<button type=\"submit\" name=\"_btn\" value=\"([^\"]+)\"[^>]*>(?:(?!</button>).)*Play").Groups[1].Value;
        var model = new Arcade();

        var pressed = await fixture.PostAsync(Body, model, (list, "1"), ("_btn", play));

        Assert.Contains(">Jupiter<", answer, StringComparison.Ordinal);
        Assert.Equal((PostStatus.Rendered, "Jupiter", 1), (pressed.Status, model.Launched, model.Index));
    }

    [Fact]
    [Trait("AC", "NAVIGATION-14")]
    public async Task RefreshContainersWriteOnlyTheirContentAsync()
    {
        const string Rows = """
            <Grid RowDefinitions="Auto,*" Width="300" Height="300" HorizontalAlignment="Left" VerticalAlignment="Top">
              <TextBlock Text="Header" Margin="0,20" />
              <RefreshContainer Grid.Row="1"><ScrollViewer><TextBlock Text="Lines" /></ScrollViewer></RefreshContainer>
            </Grid>
            """;
        var html = await fixture.HtmlAsync("""<RefreshContainer><TextBlock Text="Feed" /></RefreshContainer>""");
        var desktop = (await fixture.CaptureInAsync(Rows, new CaptureOptions("light", 400, 400))).Texts.Single(text => text.Text == "Lines");
        var web = (await BrowserLayout.TextsAsync(await fixture.CompileAsync(Rows), 400, 400)).Single(text => text.Text == "Lines");

        Assert.Matches("^<div class=\"c k[0-9a-f]+\"><div class=\"k[0-9a-f]+\">Feed</div></div>$", html);
        Assert.InRange(web.Y, desktop.Y - 1, desktop.Y + 1);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-15")]
    public async Task ContentPagesAreSectionsWithTheirBarsAsync()
    {
        var page = await fixture.CompileAsync("""
            <ContentPage Header="Home">
              <ContentPage.TopCommandBar><TextBlock Text="Top" /></ContentPage.TopCommandBar>
              <TextBlock Text="Body" />
              <ContentPage.BottomCommandBar><TextBlock Text="Bottom" /></ContentPage.BottomCommandBar>
            </ContentPage>
            """);

        var html = EngineFixture.Body(page);
        Assert.Matches("^<section class=\"c (k[0-9a-f]+)\"><div[^>]*>Top</div><div class=\"c\" style=\"flex:1 0 auto\"><div[^>]*>Body</div></div><div[^>]*>Bottom</div></section>$", html);
        Assert.Matches("\\{overflow:clip;flex:1 1 0%;min-height:0;background:#ffffff;border-width:0;color:#000000;\\}", page.Css);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-16")]
    public async Task NavigationPagesHaveABarWithTitleAndBackLinkAsync()
    {
        var html = await fixture.HtmlAsync("""
            <StackPanel>
              <NavigationPage a:Web.Href="/back"><ContentPage Header="Inbox"><TextBlock Text="Messages" /></ContentPage></NavigationPage>
              <NavigationPage><ContentPage Header="Root"><TextBlock Text="Start" /></ContentPage></NavigationPage>
            </StackPanel>
            """);

        Assert.Matches("<div class=\"c[^\"]*\"><header class=\"nb[0-9a-f]+\"><a class=\"nbk\" href=\"/back\" aria-label=\"Back\"><svg[^>]*>.*?</svg></a><h1 class=\"nbt\">Inbox</h1></header><section class=\"c k[0-9a-f]+\"><div class=\"c\" style=\"flex:1 0 auto\"><div[^>]*>Messages</div></div></section></div>", html);
        Assert.Matches("<header class=\"nb[0-9a-f]+\"><h1 class=\"nbt\">Root</h1></header>", html);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-17")]
    public async Task TabbedPagesAreRadioTabsAsync()
    {
        var editor = new Editor();
        const string Body = """
            <TabbedPage SelectedIndex="{Binding Tab, Mode=TwoWay}">
              <ContentPage Header="One"><TextBlock Text="First" /></ContentPage>
              <ContentPage Header="Two"><TextBlock Text="Second" /></ContentPage>
            </TabbedPage>
            """;

        var page = await fixture.CompileAsync(Body, editor);
        var outcome = await fixture.PostInOrderAsync(Body, editor, ("f0", "0"));

        var html = ControlHarness.OrdinalBody(page, editor);
        Assert.Matches("^<div class=\"tp tl[0-9a-f]+[^\"]*\"><div role=\"tablist\" class=\"tps\"><label class=\"tpt\"><input type=\"radio\" class=\"cbx\" name=\"f0\" value=\"0\" checked><span>One</span></label>"
            + "<label class=\"tpt\"><input type=\"radio\" class=\"cbx\" name=\"f0\" value=\"1\"><span>Two</span></label></div>"
            + "<div role=\"tabpanel\" class=\"tpp\"><section[^>]*><div class=\"c\" style=\"flex:1 0 auto\"><div[^>]*>First</div></div></section></div>"
            + "<div role=\"tabpanel\" class=\"tpp\"><section[^>]*><div class=\"c\" style=\"flex:1 0 auto\"><div[^>]*>Second</div></div></section></div></div>$", html);
        Assert.Contains(".tp:has(>.tps>:nth-child(2) :checked)>.tpp:nth-child(3){display:flex}", page.Css, StringComparison.Ordinal);
        Assert.Equal(0, editor.Tab);
        Assert.Contains("value=\"0\" checked", ControlHarness.OrdinalBody(outcome.Page!, editor), StringComparison.Ordinal);
        Assert.True(page.Reusable, page.Failure);
        var applied = new Editor();
        var status = await Runtime.Rendering.PlanForms.ApplyAsync(page.Plan, [applied], Names.On(page, applied, ("f0", "0")), new Plans.AdapterSlotResolver());
        Assert.Equal((Runtime.Rendering.PostStatus.Rendered, 0), (status, applied.Tab));
    }

    [Fact]
    [Trait("AC", "NAVIGATION-18")]
    public async Task DrawerPagesArePopoverDrawersAsync()
    {
        var page = await fixture.CompileAsync("""
            <DrawerPage a:Web.Id="drawer" DrawerLayoutBehavior="Split" IsOpen="True" DrawerBreakpointLength="700" DrawerLength="260">
              <DrawerPage.DrawerHeader><TextBlock Text="Header" /></DrawerPage.DrawerHeader>
              <DrawerPage.Drawer><TextBlock Text="Links" /></DrawerPage.Drawer>
              <DrawerPage.DrawerFooter><TextBlock Text="Footer" /></DrawerPage.DrawerFooter>
              <ContentPage Header="Detail"><TextBlock Text="Main" /></ContentPage>
            </DrawerPage>
            """);

        var html = EngineFixture.Body(page);
        Assert.Matches("^<div class=\"k[0-9a-f]+\"><aside popover id=\"drawer\" class=\"pv[0-9a-f]+\"><div[^>]*>Header</div><div class=\"c\" style=\"flex:1 0 auto\"><div[^>]*>Links</div></div><div[^>]*>Footer</div></aside>"
            + "<div class=\"c\" style=\"flex:1 1 0;min-width:0\"><div class=\"db[0-9a-f]+\"><button type=\"button\" popovertarget=\"drawer\" class=\"dbm ha700\" aria-label=\"Toggle navigation drawer\"><svg[^>]*>.*?</svg></button><div class=\"dbt\">Detail</div></div>"
            + "<section[^>]*><div class=\"c\" style=\"flex:1 0 auto\"><div[^>]*>Main</div></div></section></div></div>$", html);
        Assert.Contains("@media (max-width:699.98px){.pv", page.Css, StringComparison.Ordinal);
        Assert.Contains("width:260px", page.Css, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-106")]
    public async Task DrawerPagesDockAsAvaloniaResolvesThemAsync()
    {
        string[] drawers =
        [
            "DrawerLayoutBehavior=\"Split\" IsOpen=\"True\"",
            "DrawerLayoutBehavior=\"CompactInline\" IsOpen=\"True\"",
            "DrawerBehavior=\"Locked\"",
            "DrawerBreakpointLength=\"700\" IsOpen=\"True\"",
            "DrawerLayoutBehavior=\"CompactOverlay\" IsOpen=\"True\"",
            "DrawerLayoutBehavior=\"Split\"",
            "DrawerLayoutBehavior=\"Split\" DrawerBehavior=\"Flyout\" IsOpen=\"True\"",
        ];
        var docked = new List<bool>();
        foreach (var drawer in drawers)
        {
            var page = await fixture.CompileAsync($"""<DrawerPage {drawer} DrawerLength="300"><DrawerPage.Drawer><TextBlock Text="Links" /></DrawerPage.Drawer><ContentPage><TextBlock Text="Main" /></ContentPage></DrawerPage>""");
            docked.Add(page.Css.Contains("@media (min-width:0px){.pv", StringComparison.Ordinal));
        }

        Assert.Equal([true, true, true, false, false, false, false], docked);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-19")]
    public async Task CarouselPagesAreScrollSnapStripsAsync()
    {
        var editor = new Editor();
        var page = await fixture.CompileAsync("""
            <CarouselPage SelectedIndex="{Binding Tab}">
              <ContentPage><TextBlock Text="Slide 1" /></ContentPage>
              <ContentPage><TextBlock Text="Slide 2" /></ContentPage>
            </CarouselPage>
            """, editor);

        var html = EngineFixture.Body(page, editor);
        Assert.Matches("^<div class=\"cp[^\"]*\"><div class=\"cpp\"><section[^>]*><div[^>]*><div[^>]*>Slide 1</div></div></section></div><div class=\"cpp cpi\"><section[^>]*><div[^>]*><div[^>]*>Slide 2</div></div></section></div></div>$", html);
        Assert.Contains(".cp{display:flex;flex-direction:row;scroll-snap-type:x mandatory;", page.Css, StringComparison.Ordinal);
        Assert.Matches("\\.k[0-9a-f]+\\{overflow:clip;[^}]*overflow-x:auto;\\}", page.Css);
        Assert.Contains(".cp>.cpp{flex:0 0 100%;min-width:0;scroll-snap-align:start;", page.Css, StringComparison.Ordinal);
        Assert.Contains(".cp>.cpi{scroll-initial-target:nearest}", page.Css, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-20")]
    public async Task PageNavigationHostsWriteTheirPageAsync()
    {
        var html = await fixture.HtmlAsync("""<PageNavigationHost><PageNavigationHost.Page><ContentPage><TextBlock Text="Hosted" /></ContentPage></PageNavigationHost.Page></PageNavigationHost>""");

        Assert.Matches("^<section class=\"c k[0-9a-f]+\"><div class=\"c\" style=\"flex:1 0 auto\"><div[^>]*>Hosted</div></div></section>$", html);
    }

    private static List<string> Alerts(string html) =>
        [.. System.Text.RegularExpressions.Regex.Matches(html, "<div role=\"alert\"[^>]*>([^<]*)</div>").Select(match => match.Groups[1].Value)];

    [Fact]
    [Trait("AC", "NAVIGATION-21")]
    public async Task LinksToTheCurrentPageAreStyledAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <StackPanel.Styles>
                <Style Selector="Border.nav:current"><Setter Property="Background" Value="#123456" /></Style>
                <Style Selector="Border.nav:current TextBlock"><Setter Property="Foreground" Value="#ABCDEF" /></Style>
                <Style Selector="Button.go:current"><Setter Property="Background" Value="#00FF00" /></Style>
                <Style Selector="HyperlinkButton:current"><Setter Property="FontWeight" Value="Medium" /></Style>
                <Style Selector="HyperlinkButton:current TextBlock"><Setter Property="Foreground" Value="#FF0000" /></Style>
              </StackPanel.Styles>
              <Border Classes="nav" a:Web.Href="/games"><TextBlock Text="Games" /></Border>
              <Border Classes="nav" a:Web.Href="{Binding Title}"><TextBlock Text="Bound" /></Border>
              <Border Classes="nav" a:Web.Href="/games/all" a:Web.Exact="True"><TextBlock Text="All" /></Border>
              <Border Classes="plain" a:Web.Href="/games"><TextBlock Text="Plain" /></Border>
              <Button Classes="go" Content="Go" a:Web.Href="/play" />
              <HyperlinkButton a:Web.Href="/play"><TextBlock Text="Templated" /></HyperlinkButton>
            </StackPanel>
            """, new Article("/crm"));
        var games = EngineFixture.BodyAt(page, "/games/12", new Article("/crm"));
        var crm = EngineFixture.BodyAt(page, "/crm", new Article("/crm"));

        Assert.True(page.Reusable, page.Failure);
        Assert.Matches("<a href=\"/games\" aria-current=\"page\"[^>]*class=\"[^\"]*\">", games);
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Count(games, "href=\"/games\" aria-current"));
        Assert.Matches("<a href=\"/games\" aria-current=\"page\" data-nav class=\"[^\"]*\"><div[^>]*>Plain</div></a>", games);
        Assert.DoesNotContain("href=\"/crm\" aria-current", games, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/games/all\" aria-current", EngineFixture.BodyAt(page, "/games/all/1", new Article("/crm")), StringComparison.Ordinal);
        Assert.Contains("href=\"/games/all\" aria-current", EngineFixture.BodyAt(page, "/games/all", new Article("/crm")), StringComparison.Ordinal);
        Assert.Contains("href=\"/crm\" aria-current=\"page\"", crm, StringComparison.Ordinal);
        Assert.Matches("\\[aria-current=\"page\"\\]\\{[^}]*background:#123456", page.Css);
        Assert.Matches("\\[aria-current=\"page\"\\] \\.d[0-9a-f]+\\{[^}]*color:#abcdef", page.Css);
        Assert.Matches("\\[aria-current=\"page\"\\]\\{[^}]*background:#00ff00", page.Css);
        Assert.Matches("\\[aria-current=\"page\"\\]\\{[^}]*font-weight:500", page.Css);
        Assert.Matches("\\[aria-current=\"page\"\\] \\.d[0-9a-f]+\\{[^}]*color:#ff0000", page.Css);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-22")]
    public async Task CommandBarIconsKeepTheirSizeAsync()
    {
        const string Body = """
            <StackPanel Orientation="Horizontal">
              <CommandBar><CommandBarButton Label="Small"><CommandBarButton.Icon><a:Icon Kind="plus" /></CommandBarButton.Icon></CommandBarButton></CommandBar>
              <CommandBar><CommandBarButton Label="Large"><CommandBarButton.Icon><a:Icon Kind="plus" Size="24" /></CommandBarButton.Icon></CommandBarButton></CommandBar>
            </StackPanel>
            """;

        var html = await fixture.HtmlAsync(Body);
        var laid = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", 300, 200))).Texts;

        Assert.Matches("<svg [^>]*width=\"16\" height=\"16\"[^>]*>.*?</svg><span class=\"cbl\">Small</span>", html);
        Assert.Matches("<svg [^>]*width=\"24\" height=\"24\"[^>]*>.*?</svg><span class=\"cbl\">Large</span>", html);
        var small = laid.Single(text => text.Text == "Small");
        var large = laid.Single(text => text.Text == "Large");
        Assert.Equal((24 - 16) / 2.0, large.Y - small.Y);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-23")]
    public async Task ContentPageThemesInsetTheContentAsync()
    {
        const string Body = """
            <StackPanel>
              <StackPanel.Resources>
                <ControlTheme x:Key="Inset" TargetType="ContentPage">
                  <Setter Property="Template">
                    <ControlTemplate>
                      <DockPanel>
                        <ScrollViewer Margin="20,20,5,0">
                          <ContentPresenter Name="PART_ContentPresenter" Content="{TemplateBinding Content}" />
                        </ScrollViewer>
                      </DockPanel>
                    </ControlTemplate>
                  </Setter>
                </ControlTheme>
              </StackPanel.Resources>
              <ContentPage Theme="{StaticResource Inset}" Height="60"><TextBlock Text="Inset" /></ContentPage>
              <ContentPage Height="60"><TextBlock Text="Plain" /></ContentPage>
            </StackPanel>
            """;

        var html = await fixture.HtmlAsync(Body);
        var laid = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", 300, 200))).Texts;

        Assert.Contains("<div class=\"c\" style=\"flex:1 0 auto;padding:20px 5px 0px 20px\"><div class=\"tu k", html, StringComparison.Ordinal);
        Assert.Matches("<div class=\"c\" style=\"flex:1 0 auto\"><div[^>]*>Plain</div>", html);
        Assert.Equal([(20.0, 20.0), (0.0, 60.0)], laid.Select(text => (text.X, text.Y)));
    }

    [Fact]
    [Trait("AC", "NAVIGATION-24")]
    public async Task SharedMenuFlyoutsRunTheirItemsCommandAsync()
    {
        const string Body = """
            <StackPanel x:Name="Root">
              <StackPanel.Resources>
                <MenuFlyout x:Key="Actions" x:DataType="m:MenuRow">
                  <MenuItem Header="Open" Command="{Binding #Root.((m:MenuRows)DataContext).OpenCommand}" CommandParameter="{Binding}" />
                </MenuFlyout>
              </StackPanel.Resources>
              <ItemsControl ItemsSource="{Binding Items}">
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="m:MenuRow">
                    <Button Content="{Binding Name}" Flyout="{StaticResource Actions}" />
                  </DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
            </StackPanel>
            """;
        var second = ("_btn", "1|" + Aioros.Runtime.Rendering.PlanValues.Parameter(new MenuRow("Second")));
        var rendered = new MenuRows();
        var page = await fixture.CompileAsync(Body, rendered);
        var posted = new MenuRows();

        var outcome = await fixture.PostAsync(Body, posted, second);

        Assert.Equal(3, System.Text.RegularExpressions.Regex.Count(EngineFixture.Body(page, rendered), "name=\"_btn\" value=\"[012]\\|"));
        Assert.Equal(PostStatus.Rendered, outcome.Status);
        Assert.Equal(["Second"], posted.Opened);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-70")]
    public async Task PopoversInListRowsAreNumberedPerRowAsync()
    {
        const string Body = """
            <StackPanel>
              <Button Content="Before"><Button.Flyout><MenuFlyout><MenuItem Header="One" /></MenuFlyout></Button.Flyout></Button>
              <ItemsControl ItemsSource="{Binding Items}">
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="m:MenuRow">
                    <Button Content="{Binding Name}">
                      <Button.Flyout><MenuFlyout><MenuItem Header="Open" /></MenuFlyout></Button.Flyout>
                    </Button>
                  </DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
              <DropDownButton Content="After"><DropDownButton.Flyout><Flyout><TextBlock Text="Inside" /></Flyout></DropDownButton.Flyout></DropDownButton>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body, new MenuRows("Solo"));
        var saved = PlansFile.Read(PlansFile.Write([new PlannedPage("/", "light", page)]).Json, new Plans.AdapterSlotResolver()).Single().Page;

        Assert.True(page.Reusable, page.Failure);
        foreach (var model in new[] { new MenuRows("Solo"), new MenuRows(), new MenuRows("A", "B", "C", "D") })
        {
            var expected = EngineFixture.Body(await fixture.CompileAsync(Body, model), model);
            Assert.Equal(expected, EngineFixture.Body(page, model));
            Assert.Equal(expected, EngineFixture.Body(saved, model));
        }

        var four = EngineFixture.Body(page, new MenuRows("A", "B", "C", "D"));
        Assert.Equal(6, Regex.Matches(four, "popovertarget=\"(m\\d+)\"").Select(match => match.Groups[1].Value).Distinct().Count());
        Assert.Contains("popovertarget=\"m6\"", four, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-98")]
    public async Task APostFromAFlyoutKeepsItOpenAsync()
    {
        const string Body = """
            <StackPanel>
              <Button Content="Sort">
                <Button.Flyout>
                  <Flyout>
                    <StackPanel>
                      <ComboBox ItemsSource="{Binding Options}" SelectedItem="{Binding Sort}" />
                      <Button Content="Apply" Command="{Binding ApplyCommand}" />
                      <Button Content="Step" />
                    </StackPanel>
                  </Flyout>
                </Button.Flyout>
              </Button>
              <Button Content="Outside" Command="{Binding ApplyCommand}" />
            </StackPanel>
            """;
        var html = await fixture.OrdinalHtmlAsync(Body, new SortChoice());
        string Id(string text) => System.Text.RegularExpressions.Regex.Match(html, "value=\"([0-9]+)\\|\"[^>]*>(<[^>]+>)*" + text).Groups[1].Value + "|";
        async Task<bool> OpenAsync(params (string, string)[] form)
        {
            var choice = new SortChoice();
            var outcome = await fixture.PostInOrderAsync(Body, choice, form);
            return EngineFixture.Body(outcome.Page!, choice).Contains("data-aioros-open", StringComparison.Ordinal);
        }

        const string Hiding = """
            <Border IsVisible="{Binding IsHeld}">
              <Button Content="Hand over">
                <Button.Flyout>
                  <Flyout><Button Content="Yes" Command="{Binding ReleaseCommand}" /></Flyout>
                </Button.Flyout>
              </Button>
            </Border>
            """;
        var handed = new HandOver();
        var yes = System.Text.RegularExpressions.Regex.Match(await fixture.OrdinalHtmlAsync(Hiding, new HandOver()), "value=\"([0-9]+)\\|\"[^>]*>(<[^>]+>)*Yes").Groups[1].Value + "|";
        var hidden = await fixture.PostInOrderAsync(Hiding, handed, ("_btn", yes));
        var planned = await fixture.CompileAsync(Hiding, new HandOver());
        var pressed = System.Text.RegularExpressions.Regex.Match(EngineFixture.Body(planned, new HandOver()), "value=\"([0-9]+)\\|\"[^>]*>Yes").Groups[1].Value + "|";

        Assert.Equal((true, true, false, true), (await OpenAsync(("f0", "1"), ("_btn", Id("Step"))), await OpenAsync(("f0", "1"), ("_chg", "0")), await OpenAsync(("f0", "1"), ("_btn", Id("Outside"))), await OpenAsync(("f0", "1"), ("_btn", Id("Apply")))));
        Assert.False(handed.IsHeld);
        Assert.Contains("data-aioros-open", EngineFixture.Body(hidden.Page!, handed), StringComparison.Ordinal);
        Assert.True(hidden.Shows);
        Assert.Equal("it presses a button inside a flyout, which its answer writes open: " + pressed, PlanForms.Refusal(planned.Plan, [new HandOver()], ImmutableDictionary<string, string>.Empty.Add("_btn", pressed), new Aioros.Avalonia.Plans.AdapterSlotResolver()));
    }

    [Fact]
    [Trait("AC", "NAVIGATION-25")]
    public async Task FlyoutFieldsBindWhenPostedAsync()
    {
        const string Body = """
            <Button Content="Sort">
              <Button.Flyout>
                <Flyout>
                  <StackPanel>
                    <ComboBox ItemsSource="{Binding Options}" SelectedItem="{Binding Sort}" />
                    <Button Content="Apply" Command="{Binding ApplyCommand}" />
                  </StackPanel>
                </Flyout>
              </Button.Flyout>
            </Button>
            """;
        var html = await fixture.OrdinalHtmlAsync(Body, new SortChoice());
        var choice = new SortChoice();

        var outcome = await fixture.PostInOrderAsync(Body, choice, ("f0", "1"), ("_btn", "0|"));

        Assert.Contains("<select name=\"f0\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"_btn\" value=\"0|\"", html, StringComparison.Ordinal);
        Assert.Equal(PostStatus.Rendered, outcome.Status);
        Assert.Equal("Title", choice.Sort);
        Assert.Equal(1, choice.Applied);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-26")]
    public async Task TemplatedControlsInFlyoutsAreWrittenWithTheirTemplateAsync()
    {
        const string Labeled = """
            <HeaderedContentControl Header="Sort by">
              <HeaderedContentControl.Template>
                <ControlTemplate>
                  <StackPanel Spacing="4">
                    <ContentPresenter Content="{TemplateBinding Header}" />
                    <ContentPresenter Content="{TemplateBinding Content}" />
                  </StackPanel>
                </ControlTemplate>
              </HeaderedContentControl.Template>
              <TextBlock Text="Due date" />
            </HeaderedContentControl>
            """;

        var outside = EngineFixture.Body(await fixture.CompileAsync(Labeled));
        var page = await fixture.CompileAsync($"<Button Content=\"Sort\"><Button.Flyout><Flyout>{Labeled}</Flyout></Button.Flyout></Button>");
        var inside = Regex.Match(EngineFixture.Body(page), "<div popover id=\"m1\"[^>]*>(?<content>.*)</div>$").Groups["content"].Value;

        Assert.True(page.Reusable, page.Failure);
        Assert.Contains(">Sort by<", inside, StringComparison.Ordinal);
        Assert.Contains(">Due date<", inside, StringComparison.Ordinal);
        Assert.Equal(Regex.Replace(outside, "class=\"[^\"]*\"", string.Empty), Regex.Replace(inside, "class=\"[^\"]*\"", string.Empty));
    }

    [Fact]
    [Trait("AC", "NAVIGATION-91")]
    public async Task ThemedExpandersAreWrittenThroughTheirTemplateAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <StackPanel.Resources>
                <ControlTheme x:Key="Trigger" TargetType="ToggleButton">
                  <Setter Property="Background" Value="Transparent" />
                  <Setter Property="Padding" Value="0,16" />
                  <Setter Property="HorizontalAlignment" Value="Stretch" />
                  <Setter Property="Template">
                    <ControlTemplate>
                      <Border Name="PART_Root" Background="{TemplateBinding Background}" Padding="{TemplateBinding Padding}">
                        <Grid ColumnDefinitions="*,Auto" ColumnSpacing="16">
                          <ContentPresenter Name="PART_ContentPresenter" Content="{TemplateBinding Content}" ContentTemplate="{TemplateBinding ContentTemplate}" />
                          <Viewbox Name="PART_Chevron" Grid.Column="1" Width="16" Height="16" RenderTransformOrigin="50%,50%">
                            <Path Data="M6 9 L12 15 L18 9" Stroke="#737373" StrokeThickness="2" />
                          </Viewbox>
                        </Grid>
                      </Border>
                    </ControlTemplate>
                  </Setter>
                  <Style Selector="^:checked /template/ Viewbox#PART_Chevron"><Setter Property="RenderTransform" Value="rotate(180deg)" /></Style>
                  <Style Selector="^:pointerover"><Setter Property="TextBlock.TextDecorations" Value="Underline" /></Style>
                </ControlTheme>
                <ControlTheme x:Key="Item" TargetType="Expander">
                  <Setter Property="BorderBrush" Value="#e5e5e5" />
                  <Setter Property="BorderThickness" Value="0,0,0,1" />
                  <Setter Property="HorizontalAlignment" Value="Stretch" />
                  <Setter Property="Template">
                    <ControlTemplate>
                      <Border BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}">
                        <StackPanel>
                          <ToggleButton Name="ExpanderHeader" Theme="{StaticResource Trigger}" IsChecked="{TemplateBinding IsExpanded, Mode=TwoWay}"
                                        Content="{TemplateBinding Header}" ContentTemplate="{TemplateBinding HeaderTemplate}" />
                          <ContentPresenter Name="PART_ContentPresenter" Content="{TemplateBinding Content}" ContentTemplate="{TemplateBinding ContentTemplate}"
                                            IsVisible="{TemplateBinding IsExpanded}" Padding="0,0,0,16" />
                        </StackPanel>
                      </Border>
                    </ControlTemplate>
                  </Setter>
                </ControlTheme>
              </StackPanel.Resources>
              <StackPanel a:Web.Exclusive="True">
                <Expander Theme="{StaticResource Item}" Header="Is it accessible?" IsExpanded="True" Content="Yes." />
                <Expander Theme="{StaticResource Item}" Header="Is it styled?" Content="Yes, too." />
              </StackPanel>
              <Expander Header="Fluent" Content="As before" />
            </StackPanel>
            """);

        var html = EngineFixture.Body(page);
        var items = Regex.Matches(html, "<details class=\"([^\"]+)\"( open)? name=\"([^\"]+)\"><summary class=\"([^\"]+)\">((?:(?!</summary>).)*)</summary><div class=\"([^\"]+)\">((?:(?!</details>).)*)</div></details>").ToList();
        Assert.Equal(2, items.Count);
        Assert.Equal(" open", items[0].Groups[2].Value);
        Assert.Equal(items[0].Groups[3].Value, items[1].Groups[3].Value);
        Assert.Matches("^(?!.*chev).*Is it accessible\\?.*<svg.*</svg>", items[0].Groups[5].Value);
        Assert.Contains("Yes.", items[0].Groups[7].Value, StringComparison.Ordinal);
        Assert.Matches("border-width:0px 0px 1px 0px", Rules(page, items[0].Groups[1].Value));
        Assert.Matches("padding:16px 0px 16px 0px;[^}]*display:block;", Rules(page, items[0].Groups[4].Value));
        Assert.Matches(":hover\\{[^}]*text-decoration:underline", Rules(page, items[0].Groups[4].Value));
        Assert.Matches("padding:0px 0px 16px 0px", Rules(page, items[0].Groups[6].Value));
        Assert.Matches("details\\[open\\]>summary \\.[a-z0-9]+\\{transform:[^}]+\\}", page.Css);
        Assert.Matches("<details class=\"c[^\"]*\"><summary[^>]*>(?:(?!</summary>).)*>Fluent</div>(?:(?!</summary>).)*<svg [^>]*class=\"[^\"]*xfc[^\"]*\"", html);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-92")]
    public async Task DataItemsOfExpanderListsTakeTheirTemplatesAsync()
    {
        const string Body = """
            <StackPanel>
              <StackPanel.Resources>
                <ControlTheme x:Key="Trigger" TargetType="ToggleButton">
                  <Setter Property="Background" Value="Transparent" />
                  <Setter Property="Padding" Value="0,16" />
                  <Setter Property="HorizontalAlignment" Value="Stretch" />
                  <Setter Property="Template">
                    <ControlTemplate>
                      <Border Name="PART_Root" Background="{TemplateBinding Background}" Padding="{TemplateBinding Padding}">
                        <Grid ColumnDefinitions="*,Auto" ColumnSpacing="16">
                          <ContentPresenter Name="PART_ContentPresenter" Content="{TemplateBinding Content}" ContentTemplate="{TemplateBinding ContentTemplate}" />
                          <Viewbox Name="PART_Chevron" Grid.Column="1" Width="16" Height="16" RenderTransformOrigin="50%,50%">
                            <Path Data="M6 9 L12 15 L18 9" Stroke="#737373" StrokeThickness="2" />
                          </Viewbox>
                        </Grid>
                      </Border>
                    </ControlTemplate>
                  </Setter>
                  <Style Selector="^:checked /template/ Viewbox#PART_Chevron"><Setter Property="RenderTransform" Value="rotate(180deg)" /></Style>
                  <Style Selector="^:pointerover"><Setter Property="TextBlock.TextDecorations" Value="Underline" /></Style>
                </ControlTheme>
                <ControlTheme x:Key="Item" TargetType="Expander">
                  <Setter Property="BorderBrush" Value="#e5e5e5" />
                  <Setter Property="BorderThickness" Value="0,0,0,1" />
                  <Setter Property="HorizontalAlignment" Value="Stretch" />
                  <Setter Property="Template">
                    <ControlTemplate>
                      <Border BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}">
                        <StackPanel>
                          <ToggleButton Name="ExpanderHeader" Theme="{StaticResource Trigger}" IsChecked="{TemplateBinding IsExpanded, Mode=TwoWay}"
                                        Content="{TemplateBinding Header}" ContentTemplate="{TemplateBinding HeaderTemplate}" />
                          <ContentPresenter Name="PART_ContentPresenter" Content="{TemplateBinding Content}" ContentTemplate="{TemplateBinding ContentTemplate}"
                                            IsVisible="{TemplateBinding IsExpanded}" Padding="0,0,0,16" />
                        </StackPanel>
                      </Border>
                    </ControlTemplate>
                  </Setter>
                </ControlTheme>
              </StackPanel.Resources>
              <StackPanel a:Web.Exclusive="True">
                <m:Folds ItemsSource="{Binding Crumbs}" ItemContainerTheme="{StaticResource Item}">
                  <m:Folds.ItemTemplate><DataTemplate x:DataType="m:Crumb"><TextBlock Text="{Binding Name, StringFormat='About {0}'}" /></DataTemplate></m:Folds.ItemTemplate>
                  <m:Folds.ContentTemplate><DataTemplate x:DataType="m:Crumb"><TextBlock Text="{Binding Href}" /></DataTemplate></m:Folds.ContentTemplate>
                </m:Folds>
              </StackPanel>
            </StackPanel>
            """;
        var models = new[] { new Trail(new Crumb("Docs", "/docs"), new Crumb("Blog", "/blog")), new Trail(new Crumb("Shop", "/shop")), new Trail(new Crumb("A", "/a"), new Crumb("B", "/b"), new Crumb("C", "/c")) };

        var page = await fixture.PlansLikeAvaloniaAsync(Body, models);

        var html = EngineFixture.Body(page, models[2]);
        Assert.Equal(3, Regex.Count(html, "<details [^>]*name=\"x1\""));
        Assert.Matches("<summary[^>]*>.*About B.*</summary><div[^>]*><div[^>]*>/b</div></div></details>", html);
        Assert.DoesNotContain("Crumb", html, StringComparison.Ordinal);
    }

    private static string Rules(Runtime.Rendering.CompiledPage page, string classes) =>
        string.Join('\n', page.Css.Split('\n').Where(rule => classes.Split(' ').Any(name => rule.StartsWith($".{name}{{", StringComparison.Ordinal) || rule.StartsWith($".{name}:", StringComparison.Ordinal))));

    [Fact]
    [Trait("AC", "NAVIGATION-95")]
    public async Task ACollapsibleIsWrittenThroughItsPanelTemplateAsync()
    {
        static string Collapsible(bool open) => $$"""
            <StackPanel>
              <StackPanel.Resources>
                <ResourceDictionary><ResourceDictionary.MergedDictionaries><ResourceInclude Source="avares://Aioros.Avalonia.Tests/Themes/CollapsibleTheme.axaml" /></ResourceDictionary.MergedDictionaries></ResourceDictionary>
              </StackPanel.Resources>
              <Expander Theme="{StaticResource CosmoCollapsible}" Width="350" Padding="0,0,16,0" IsExpanded="{{open}}">
                <Expander.Header><TextBlock Text="@peduarte starred 3 repositories" /></Expander.Header>
                <TextBlock Text="@radix-ui/colors" />
              </Expander>
            </StackPanel>
            """;

        var open = await fixture.CompileAsync(Collapsible(true));
        var closed = await fixture.CompileAsync(Collapsible(false));
        var html = EngineFixture.Body(open);
        var hover = Regex.Match(open.Css, @"details>summary:not\(:disabled\):hover \.(?<name>[a-z0-9]+)\{background:#f5f5f5!important;").Groups["name"].Value;
        var content = Regex.Match(html, "</summary><div class=\"(?<class>[^\"]+)\">").Groups["class"].Value.Split(' ')[^1];

        Assert.Matches("<details class=\"[^\"]+\" open><summary class=\"[^\"]+\">", html);
        Assert.DoesNotContain("chev", html, StringComparison.Ordinal);
        Assert.NotEmpty(hover);
        Assert.Matches($"<div class=\"[^\"]*{hover}[^\"]*\"><svg", html);
        Assert.Matches($"\\.{content}\\{{[^}}]*margin-top:8px", open.Css);
        Assert.Contains("@peduarte starred 3 repositories", html, StringComparison.Ordinal);
        Assert.DoesNotContain(" open>", EngineFixture.Body(closed), StringComparison.Ordinal);
    }
    [Fact]
    [Trait("AC", "NAVIGATION-107")]
    public async Task LinksWriteOnlySafeAddressesAsync()
    {
        const string Links = """<StackPanel><Border a:Web.Href="{Binding Name}"><TextBlock Text="box" /></Border><TextBlock><Run Text="see " /><Run a:Web.Href="{Binding Name}" Text="run" /></TextBlock><HyperlinkButton NavigateUri="javascript:alert(2)" Content="link" /></StackPanel>""";
        string[] addresses = ["/issues/7", "https://example.com/a?b=1", "mailto:ada@example.com", "tel:+15551234", "#top", "javascript:alert(1)", " JaVaScRiPt:alert(1)", "java\tscript:alert(1)", "java\nscript:alert(1)", "data:text/html,<script>alert(1)</script>", "vbscript:msgbox(1)"];
        var page = await fixture.PlansLikeAvaloniaAsync(Links, [.. addresses.Select(address => (object)new Editing { Name = address })]);

        var written = addresses.Select(address => Regex.Matches(EngineFixture.Body(page, new Editing { Name = address }), "href=\"([^\"]*)\"").Select(match => WebUtility.HtmlDecode(match.Groups[1].Value)).ToList()).ToList();

        Assert.All(written, hrefs => Assert.Equal(3, hrefs.Count));
        Assert.Equal(["/issues/7", "https://example.com/a?b=1", "mailto:ada@example.com", "tel:+15551234", "#top", "#", "#", "#", "#", "#", "#"], written.Select(hrefs => hrefs[0]));
        Assert.All(written, hrefs => Assert.Equal(hrefs[0], hrefs[1]));
        Assert.All(written, hrefs => Assert.Equal("#", hrefs[2]));
    }

    [Fact]
    [Trait("AC", "NAVIGATION-124")]
    public async Task AMenuItemsSubItemsFromItsItemsSourceAreStyledAsAvaloniaStylesThemAsync()
    {
        const string Body = """
            <Menu>
              <MenuItem Header="_File">
                <MenuItem Header="Recent" Classes="recent" ItemsSource="{Binding Commands}">
                  <MenuItem.Styles>
                    <Style Selector="MenuItem.recent > MenuItem" x:DataType="sys:String">
                      <Setter Property="Header" Value="{Binding}" />
                      <Setter Property="Command" Value="{Binding $parent[UserControl].((m:Editor)DataContext).OpenCommand}" />
                      <Setter Property="CommandParameter" Value="{Binding}" />
                    </Style>
                  </MenuItem.Styles>
                </MenuItem>
              </MenuItem>
            </Menu>
            """;
        var editor = new Editor();
        var html = await fixture.HtmlAsync(Body, editor);
        var items = System.Text.RegularExpressions.Regex.Matches(html, "<button type=\"submit\" name=\"_btn\" value=\"([^\"]+)\" role=\"menuitem\"[^>]*><span class=\"mh olt\">([^<]+)</span>");

        await fixture.PostAsync(Body, editor, ("_btn", items[^1].Groups[1].Value));

        Assert.Equal(["Open", "Close"], items.Select(static item => item.Groups[2].Value));
        Assert.EndsWith("|Close", items[^1].Groups[1].Value, StringComparison.Ordinal);
        Assert.Equal("Close", editor.Opened);
        await fixture.PlansLikeAvaloniaAsync(Body.Replace("Commands", "Recent", StringComparison.Ordinal), new Editor(), new Editor { Recent = ["Notes", "Draft", "Plan"] }, new Editor { Recent = [] });
    }

    [Fact]
    [Trait("AC", "NAVIGATION-125")]
    public async Task AMenuItemWhoseClickThePagesCodeHandlesRunsItsHandlerAsync()
    {
        var model = new Handling();
        var page = Hosting.PageServer.Page("/menued", "Menued", _ => model);
        var html = EngineFixture.Body(await fixture.RenderAsync(page, "light", model), model);
        var clear = System.Text.RegularExpressions.Regex.Match(html, "<button type=\"submit\" name=\"_btn\" value=\"([^\"]+)\" role=\"menuitem\"[^>]*><span class=\"mh olt\">Clear</span>");

        await fixture.PostInOrderAsync(page, model, ("_btn", clear.Groups[1].Value));

        Assert.True(clear.Success, html);
        Assert.Matches("<div role=\"menuitem\" tabindex=\"-1\" class=\"[^\"]+\"><span class=\"mh olt\">Plain</span></div>", html);
        Assert.Equal(["cleared"], model.Log);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-126")]
    public async Task AMenuItemWithACommandIsClickedAsAvaloniasMenuClicksItAsync()
    {
        var page = Hosting.PageServer.Page("/menued", "Menued", _ => new Handling());
        var compiled = await fixture.RenderAsync(page, "light", new Handling());
        var html = EngineFixture.Body(compiled, new Handling());
        string Pressed(string header) => System.Text.RegularExpressions.Regex.Match(html, "<button type=\"submit\" name=\"_btn\" value=\"([^\"]+)\" role=\"menuitem(?:checkbox)?\"[^>]*>(?:<[^>]+>)*?<span class=\"mh olt\">" + header + "</span>").Groups[1].Value;
        var (archived, pinned) = (new Handling(), new Handling());

        await fixture.PostInOrderAsync(page, archived, ("_btn", Pressed("Archive")));
        await fixture.PostInOrderAsync(page, pinned, ("_btn", Pressed("Pin")));
        var planned = new Handling();
        var archive = await PlanForms.ApplyAsync(compiled.Plan, [planned], System.Collections.Immutable.ImmutableDictionary<string, string>.Empty.Add("_btn", Pressed("Archive")), new Plans.AdapterSlotResolver());
        var pin = await PlanForms.ApplyAsync(compiled.Plan, [planned], System.Collections.Immutable.ImmutableDictionary<string, string>.Empty.Add("_btn", Pressed("Pin")), new Plans.AdapterSlotResolver());

        Assert.Equal(["archived", "seen True"], archived.Log);
        Assert.Equal(["pin True"], pinned.Log);
        Assert.True(pinned.Pinned);
        Assert.Null(archive);
        Assert.Null(pin);
        Assert.Empty(planned.Log);
    }

    [Fact]
    [Trait("AC", "ENGINE-576")]
    public async Task AWindowThePagesCodeOpensOnTheServerIsClosedAsync()
    {
        var model = new Handling();
        var page = Hosting.PageServer.Page("/menued", "Menued", _ => model);
        var html = EngineFixture.Body(await fixture.RenderAsync(page, "light", model), model);
        var glance = System.Text.RegularExpressions.Regex.Match(html, "<button type=\"submit\" name=\"_btn\" value=\"([^\"]+)\" role=\"menuitem\"[^>]*><span class=\"mh olt\">Glance</span>");

        var outcome = await fixture.PostInOrderAsync(page, model, ("_btn", glance.Groups[1].Value));

        Assert.True(glance.Success, html);
        Assert.Equal(["opened", "closed"], model.Log);
        Assert.NotNull(outcome.Page);
    }
}
