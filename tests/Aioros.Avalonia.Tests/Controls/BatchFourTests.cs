using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>What the lab's control batch 4 found: Pitch, Bib, Shed, Ladder, Rinse, Allot, Cipher, Platen, Catch.</summary>
public sealed class BatchFourTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "BUTTONS-337")]
    public async Task AToggleWhoseClickThePagesCodeHandlesPostsItsPressAsync()
    {
        var page = Hosting.PageServer.Page("/toggled", "Toggled", _ => new Handling());
        var html = EngineFixture.Body(await fixture.RenderAsync(page, "light", new Handling()), new Handling());
        string Pressed(string label) => Regex.Match(html, "<button type=\"submit\" name=\"_btn\"(?: role=\"radio\")? value=\"([^\"]+)\"[^>]*>(?:</button>)?(?:<span class=\"olt\">)?" + label).Groups[1].Value;
        string Field(string label) => Regex.Match(html, "<input type=\"checkbox\"[^>]* name=\"(f\\d+)\"[^>]*>(?:<button[^>]*></button>)?" + label).Groups[1].Value;
        var (night, wrap, wide) = (new Handling(), new Handling(), new Handling());

        await fixture.PostInOrderAsync(page, night, ("_btn", Pressed("Night")));
        await fixture.PostInOrderAsync(page, night, (Field("Night"), "on"), ("_btn", Pressed("Night")));
        await fixture.PostInOrderAsync(page, wide, ("_btn", Pressed("Wide")));
        await fixture.PostInOrderAsync(page, wrap, (Field("Wrap"), "on"), ("_btn", Regex.Match(html, "name=\"_btn\" value=\"([^\"]+)\" hidden data-aioros-presses></button>Wrap").Groups[1].Value));
        await fixture.PostInOrderAsync(page, wrap, ("_btn", Regex.Match(html, "name=\"_btn\" value=\"([^\"]+)\" hidden data-aioros-presses></button>Wrap").Groups[1].Value));

        Assert.DoesNotContain("data-aioros-local", html, StringComparison.Ordinal);
        Assert.Equal(["Night True", "Night False"], night.Log);
        Assert.Equal(["Wide True"], wide.Log);
        Assert.Equal(["Wrap True", "Wrap False"], wrap.Log);
    }

    [Fact]
    [Trait("AC", "LAYOUT-236")]
    public async Task AnAlignedPanelInAVerticalScrollViewerIsHeldToItsWidthAsync()
    {
        const string Body = """
            <ScrollViewer Width="300" Height="300" HorizontalAlignment="Left" VerticalAlignment="Top">
              <StackPanel MaxWidth="980" HorizontalAlignment="Left" Margin="14,0">
                <Border Width="600" Height="20" Background="Gray" />
                <TextBlock Text="One two three four five six seven eight nine ten eleven twelve" TextWrapping="Wrap" />
                <TextBlock Text="Below" />
              </StackPanel>
            </ScrollViewer>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", 400, 300))).Texts;
        var web = await BrowserLayout.TextsAsync(page, 400, 300);
        var (onDesktop, onWeb) = (desktop.Single(static text => text.Text == "Below").Y, web.Single(static text => text.Text == "Below").Y);

        Assert.True(onDesktop > 50, $"the desktop at {onDesktop:0}");
        Assert.True(Math.Abs(onDesktop - onWeb) <= 2, $"the desktop at {onDesktop:0}, the web at {onWeb:0}");
    }

    [Fact]
    [Trait("AC", "LAYOUT-237")]
    public async Task AStretchedControlHeldBelowItsStarColumnIsCenteredInItAsync()
    {
        const string Body = """
            <Grid ColumnDefinitions="*,Auto" ColumnSpacing="16" Width="760" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Grid.Styles>
                <Style Selector="TextBox.search"><Setter Property="MaxWidth" Value="360" /><Setter Property="HorizontalAlignment" Value="Stretch" /></Style>
              </Grid.Styles>
              <TextBox Classes="search" PlaceholderText="Search tools" />
              <TextBlock Grid.Column="1" Text="Everything" VerticalAlignment="Center" />
            </Grid>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", 800, 200))).Texts;
        var onWeb = double.Parse(await BrowserLayout.EvaluateAsync(page, 800, 200, """
            () => { const i = document.querySelector("input"), c = getComputedStyle(i); return String(i.getBoundingClientRect().x + parseFloat(c.borderLeftWidth) + parseFloat(c.paddingLeft)); }
            """), System.Globalization.CultureInfo.InvariantCulture);
        var onDesktop = desktop.Single(static text => text.Text == "Search tools").X;

        Assert.True(onDesktop > 100, $"the desktop at {onDesktop:0}");
        Assert.True(Math.Abs(onDesktop - onWeb) <= 2, $"the desktop at {onDesktop:0}, the web at {onWeb:0}");
    }

    [Fact]
    [Trait("AC", "LAYOUT-238")]
    public async Task AScrollViewerFillingATabItemScrollsInsideTheWindowAsync()
    {
        const string Body = """
            <DockPanel>
              <Border DockPanel.Dock="Top" Height="40" Background="Gray" />
              <TabControl>
                <TabItem Header="Catalogue">
                  <DockPanel>
                    <TextBlock DockPanel.Dock="Top" Text="Filters" />
                    <ScrollViewer>
                      <StackPanel Spacing="10">
                        <Border Height="200" Background="SteelBlue" /><Border Height="200" Background="SteelBlue" /><Border Height="200" Background="SteelBlue" />
                        <Border Height="200" Background="SteelBlue" /><TextBlock Text="Last" />
                      </StackPanel>
                    </ScrollViewer>
                  </DockPanel>
                </TabItem>
                <TabItem Header="Loans"><TextBlock Text="Loans" /></TabItem>
              </TabControl>
            </DockPanel>
            """;
        var page = await fixture.CompileAsync(Body);

        Assert.Equal("400 true 0", await BrowserLayout.EvaluateAsync(page, 600, 400, """
            () => {
              const last = [...document.querySelectorAll("*")].find(e => e.childElementCount === 0 && e.textContent === "Last");
              let scroller = last; while (scroller && getComputedStyle(scroller).overflowY !== "auto") scroller = scroller.parentElement;
              const grown = [...document.querySelectorAll("[role=tab]")].filter(tab => getComputedStyle(tab).flexGrow !== "0").length;
              return document.scrollingElement.scrollHeight + " " + (!!scroller && scroller.scrollHeight > scroller.clientHeight) + " " + grown;
            }
            """));
    }

    [Fact]
    [Trait("AC", "TEXT-231")]
    public async Task ALabelGivesItsTargetNeitherItsHoverNorItsPressAsync()
    {
        const string Body = """
            <StackPanel Width="300" HorizontalAlignment="Left" VerticalAlignment="Top" Spacing="8">
              <Label Name="VolumeLabel" Content="_Volume" Target="Volume" />
              <Slider Name="Volume" Minimum="0" Maximum="10" Value="4" />
              <Label Content="_Wrap" Target="Wrap" />
              <CheckBox Name="Wrap" Content="Wrap lines" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        await using var browser = await DataGridTests.LaunchAsync();
        var tab = await BrowserLayout.ShowAsync(browser.Browser, page, EngineFixture.Body(page), new() { ViewportSize = new() { Width = 400, Height = 300 } });
        await tab.HoverAsync("label >> text=Volume");
        var hovered = await tab.EvaluateAsync<string>("() => String(document.querySelector('input[type=range]').matches(':hover'))");
        await tab.ClickAsync("label >> text=Wrap");
        var named = await tab.EvaluateAsync<string>("() => { const v = document.querySelector('input[type=range]'); return document.getElementById(v.getAttribute('aria-labelledby'))?.textContent ?? ''; }");

        Assert.Equal(("false", false, "Volume"), (hovered, await tab.IsCheckedAsync("input[type=checkbox]"), named));
    }

    [Fact]
    [Trait("AC", "NAVIGATION-146")]
    public async Task ATreeItemOfTwoLinesIsAsTallAsOnTheDesktopAsync()
    {
        const string Body = """
            <TreeView ItemsSource="{Binding Aisles}" Width="300" HorizontalAlignment="Left" VerticalAlignment="Top">
              <TreeView.Styles>
                <Style Selector="TreeViewItem"><Setter Property="IsExpanded" Value="True" /></Style>
                <Style Selector="TextBlock.small"><Setter Property="FontSize" Value="12" /></Style>
              </TreeView.Styles>
              <TreeView.DataTemplates>
                <TreeDataTemplate DataType="m:Aisle" ItemsSource="{Binding Errands}"><TextBlock Text="{Binding Title}" /></TreeDataTemplate>
                <DataTemplate DataType="m:Errand">
                  <StackPanel Spacing="1">
                    <TextBlock Text="{Binding Title}" FontWeight="SemiBold" />
                    <TextBlock Classes="small" Text="due today" />
                  </StackPanel>
                </DataTemplate>
              </TreeView.DataTemplates>
            </TreeView>
            """;
        var page = await fixture.CompileAsync(Body, Errands.Flat);
        static double Hall(IEnumerable<LaidOutText> texts) => texts.Single(static text => text.Text == "Hall").Y;

        var desktop = Hall((await fixture.CaptureInAsync(Body, new CaptureOptions("light", 340, 300), Errands.Flat)).Texts);
        var web = Hall(await BrowserLayout.TextsAsync(page, EngineFixture.Body(page, Errands.Flat), 340, 300));

        Assert.True(Math.Abs(desktop - web) <= 1, $"the desktop at {desktop:0}, the web at {web:0}");
        Assert.DoesNotContain(":focus-visible", page.Css.Split('\n').Single(static rule => rule.StartsWith(".it", StringComparison.Ordinal) && rule.Contains("border-width:1px", StringComparison.Ordinal)), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-147")]
    public async Task ASplitViewsPaneLengthFollowsAContainerQueryAsync()
    {
        const string Body = """
            <DockPanel Container.Name="allot" Container.Sizing="Width">
              <DockPanel.Styles>
                <Style Selector="SplitView.split"><Setter Property="OpenPaneLength" Value="260" /></Style>
                <ContainerQuery Name="allot" Query="max-width:760">
                  <Style Selector="SplitView.split"><Setter Property="OpenPaneLength" Value="150" /></Style>
                </ContainerQuery>
              </DockPanel.Styles>
              <SplitView Classes="split" IsPaneOpen="True" DisplayMode="Inline">
                <SplitView.Pane><TextBlock Text="Beds" /></SplitView.Pane>
                <TextBlock Text="Plot" />
              </SplitView>
            </DockPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        static double Plot(IEnumerable<LaidOutText> texts) => texts.Single(static text => text.Text == "Plot").X;

        var desktop = new[] { Plot((await fixture.CaptureInAsync(Body, new CaptureOptions("light", 600, 300))).Texts), Plot((await fixture.CaptureInAsync(Body, new CaptureOptions("light", 1000, 300))).Texts) };
        var web = new[] { Plot(await BrowserLayout.TextsAsync(page, 600, 300)), Plot(await BrowserLayout.TextsAsync(page, 1000, 300)) };

        Assert.Equal([150, 260], desktop.Select(static x => Math.Round(x)));
        Assert.Equal([150, 260], web.Select(static x => Math.Round(x)));
    }

    [Fact]
    [Trait("AC", "LAYOUT-239")]
    public async Task ALeftAlignedGridsStarColumnTakesItsContentsWidthAsync()
    {
        const string Body = """
            <ScrollViewer>
              <Grid ColumnDefinitions="*,320" ColumnSpacing="18" MaxWidth="1100" HorizontalAlignment="Left" Margin="24,0">
                <Border Padding="20" Background="LightGray" VerticalAlignment="Top">
                  <DockPanel>
                    <Button DockPanel.Dock="Bottom" Content="Next room" />
                    <Carousel Height="120">
                      <Grid ColumnDefinitions="Auto,*" ColumnSpacing="20">
                        <Border Width="80" Height="80" Background="Gray" />
                        <StackPanel Grid.Column="1" Spacing="6">
                          <TextBlock Text="The Vault" FontSize="20" />
                          <TextBlock Text="A bank job gone quiet, two to six players." TextWrapping="Wrap" />
                        </StackPanel>
                      </Grid>
                      <TextBlock Text="Second" />
                    </Carousel>
                  </DockPanel>
                </Border>
                <Border Grid.Column="1" Padding="20" Background="LightGray"><TextBlock Text="Booking" /></Border>
              </Grid>
            </ScrollViewer>
            """;
        var page = await fixture.CompileAsync(Body);
        static double Booking(IEnumerable<LaidOutText> texts) => texts.Single(static text => text.Text == "Booking").X;

        var desktop = Booking((await fixture.CaptureInAsync(Body, new CaptureOptions("light", 1400, 400))).Texts);
        var web = Booking(await BrowserLayout.TextsAsync(page, 1400, 400));

        Assert.True(desktop < 900, $"the desktop at {desktop:0}");
        Assert.True(Math.Abs(desktop - web) <= 2, $"the desktop at {desktop:0}, the web at {web:0}");
    }

    [Fact]
    [Trait("AC", "ITEMS-379")]
    public async Task ARowsDetailsKeepTheirTextsMarginsAsync()
    {
        const string Body = """
            <DataGrid ItemsSource="{Binding Items}" SelectedItem="{Binding Selected}" IsReadOnly="True" AutoGenerateColumns="False" Width="360" Height="400" HorizontalAlignment="Left" VerticalAlignment="Top">
              <DataGrid.Columns>
                <DataGridTextColumn Header="Name" Binding="{Binding Name}" Width="*" x:DataType="m:GridItem" />
              </DataGrid.Columns>
              <DataGrid.RowDetailsTemplate>
                <DataTemplate x:DataType="m:GridItem"><TextBlock Text="{Binding Raw, StringFormat='About {0}'}" Margin="12,0,12,10" FontStyle="Italic" /></DataTemplate>
              </DataGrid.RowDetailsTemplate>
            </DataGrid>
            """;
        var model = new GridShelf();
        model.Selected = model.Items[1];
        var page = await fixture.CompileAsync(Body, model);
        static double Paper(IEnumerable<LaidOutText> texts) => texts.Single(static text => text.Text == "Paper").Y;

        var desktop = Paper((await fixture.CaptureInAsync(Body, new CaptureOptions("light", 400, 440), model)).Texts);
        var web = Paper(await BrowserLayout.TextsAsync(page, EngineFixture.Body(page, model), 400, 440));

        Assert.True(Math.Abs(desktop - web) <= 1, $"the desktop at {desktop:0}, the web at {web:0}");
    }

    [Fact]
    [Trait("AC", "RANGES-181")]
    public async Task AProgressBarWiderThanItsStackIsCenteredOnItAsync()
    {
        const string Body = """
            <DataGrid ItemsSource="{Binding Items}" IsReadOnly="True" AutoGenerateColumns="False" Width="360" Height="200" HorizontalAlignment="Left" VerticalAlignment="Top">
              <DataGrid.Columns>
                <DataGridTemplateColumn Header="Stage" Width="170" x:DataType="m:GridItem">
                  <DataGridTemplateColumn.CellTemplate>
                    <DataTemplate x:DataType="m:GridItem">
                      <StackPanel Margin="12,0" VerticalAlignment="Center" Spacing="4">
                        <TextBlock Text="{Binding Name}" />
                        <ProgressBar Value="50" Foreground="Red" />
                      </StackPanel>
                    </DataTemplate>
                  </DataGridTemplateColumn.CellTemplate>
                </DataGridTemplateColumn>
              </DataGrid.Columns>
            </DataGrid>
            """;
        var model = new GridShelf();
        var page = await fixture.CompileAsync(Body, model);

        var desktop = Pixels.Red((await fixture.CaptureInAsync(Body, new CaptureOptions("light", 400, 240), model)).Png);
        var web = Pixels.Red(await BrowserLayout.ScreenshotAsync(page, EngineFixture.Body(page, model), 400, 240));

        const string Sized = """
            <Grid ColumnDefinitions="Auto,Auto" Margin="20" HorizontalAlignment="Left" VerticalAlignment="Top">
              <StackPanel Spacing="4">
                <TextBlock Text="Stage" />
                <ProgressBar Value="50" Foreground="Red" />
              </StackPanel>
              <TextBlock Grid.Column="1" Text="Next" />
            </Grid>
            """;
        var sized = await fixture.CompileAsync(Sized);
        var (sizedDesktop, sizedWeb) = (Pixels.Red((await fixture.CaptureInAsync(Sized, new CaptureOptions("light", 400, 240))).Png), Pixels.Red(await BrowserLayout.ScreenshotAsync(sized, EngineFixture.Body(sized), 400, 240)));

        Assert.True(desktop > 0 && sizedDesktop > 0, "the desktop draws no fill");
        Assert.True(Math.Abs(desktop - web) <= desktop / 20, $"the desktop's fill is {desktop} px, the web's {web} px");
        Assert.True(Math.Abs(sizedDesktop - sizedWeb) <= sizedDesktop / 20, $"in an auto column the desktop's fill is {sizedDesktop} px, the web's {sizedWeb} px");
    }

    [Fact]
    [Trait("AC", "ENGINE-980")]
    public async Task AButtonInATemplateASelectorPicksForAContentIsPlannedAsAvaloniaNamesItAsync()
    {
        const string Body = """
            <Border>
              <ContentControl Content="{Binding Lead}">
                <ContentControl.ContentTemplate>
                  <m:NoticeTemplates>
                    <DataTemplate x:Key="info" x:DataType="m:Notice">
                      <StackPanel><TextBlock Text="{Binding Text}" /><Button Content="Dismiss" Command="{Binding $parent[UserControl].((m:NoticeDesk)DataContext).DismissCommand}" CommandParameter="{Binding}" /></StackPanel>
                    </DataTemplate>
                    <DataTemplate x:Key="warn" x:DataType="m:Notice">
                      <StackPanel><TextBlock Text="{Binding Text}" FontWeight="Bold" /><Button Content="Offer" Command="{Binding $parent[UserControl].((m:NoticeDesk)DataContext).DismissCommand}" CommandParameter="{Binding}" /></StackPanel>
                    </DataTemplate>
                  </m:NoticeTemplates>
                </ContentControl.ContentTemplate>
              </ContentControl>
            </Border>
            """;

        await fixture.PlansLikeAvaloniaAsync(Body, new NoticeDesk(new Notice("info", "a")), new NoticeDesk(new Notice("warn", "b")));
    }

    [Fact]
    [Trait("AC", "ITEMS-380")]
    public async Task AGridWhoseListAPostReplacedIsMarkedUnsortedAsync()
    {
        const string Body = """
            <StackPanel>
              <Button Content="Add" Command="{Binding AddCommand}" />
              <Button Content="Note" Command="{Binding NoteCommand}" />
              <DataGrid ItemsSource="{Binding Shown}" SelectedItem="{Binding Selected}" IsReadOnly="True" AutoGenerateColumns="False" Height="200">
                <DataGrid.Columns>
                  <DataGridTextColumn Header="Runner" Binding="{Binding Name}" x:DataType="m:Finisher" />
                  <DataGridTextColumn Header="Place" Binding="{Binding Place}" x:DataType="m:Finisher" />
                </DataGrid.Columns>
              </DataGrid>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body, new Finishers());
        var html = EngineFixture.Body(page, new Finishers());
        string Pressed(string label) => Regex.Match(html, "name=\"_btn\" value=\"([^\"]+)\"[^>]*>(?:<[^>]+>)*" + label + "<").Groups[1].Value;
        async Task<bool> EngineAsync(string label)
        {
            var model = new Finishers();
            PostClock.Watch();
            var outcome = await fixture.PostAsync(Body, model, ("_btn", Pressed(label)));
            return EngineFixture.Body(outcome.Page!, model).Contains("data-aioros-unsort", StringComparison.Ordinal);
        }

        async Task<bool> PlannedAsync(string label)
        {
            var model = new Finishers();
            PostClock.Watch();
            var shape = Regex.Match(html, "name=\"_shape\" value=\"([^\"]*)\"").Groups[1].Value;
            Assert.Equal(PostStatus.Rendered, await PlanForms.ApplyAsync(page.Plan, [model], ImmutableDictionary<string, string>.Empty.Add("_btn", Pressed(label)).Add("_shape", shape), new Plans.AdapterSlotResolver()));
            return EngineFixture.Body(page, model).Contains("data-aioros-unsort", StringComparison.Ordinal);
        }

        var marks = (await EngineAsync("Add"), await EngineAsync("Note"), await PlannedAsync("Add"), await PlannedAsync("Note"));
        var added = new Finishers();
        added.AddCommand.Execute(null);
        var answer = EngineFixture.Body(page, added).Replace("<table role=\"grid\"", "<table data-aioros-unsort role=\"grid\"", StringComparison.Ordinal);
        await using var browser = await DataGridTests.LaunchAsync();
        var tab = await BrowserLayout.ShowAsync(browser.Browser, page, html, new() { ViewportSize = new() { Width = 400, Height = 400 } });
        var script = System.Text.Encoding.UTF8.GetString(Aioros.Targets.Ssr.Documents.SortScript.Bytes.Span);
        await tab.EvaluateAsync("async s => { window.sorting = await import(URL.createObjectURL(new Blob([s], { type: 'text/javascript' }))); }", script);
        await tab.ClickAsync("thead th:nth-child(1)");
        await tab.WaitForFunctionAsync("() => document.querySelector('th[aria-sort=ascending]')");
        var web = await tab.EvaluateAsync<string>("""
            html => { const t = document.createElement('template'); t.innerHTML = html; const table = document.querySelector('table'), body = table.tBodies[0];
              t.content.querySelector('table').hasAttribute('data-aioros-unsort') && table.setAttribute('data-aioros-unsort', '');
              body.replaceChildren(...t.content.querySelector('tbody').children); window.sorting.default.i();
              return [...body.rows].map(r => r.cells[1].textContent).join() + ' ' + !!document.querySelector('th[aria-sort]'); }
            """, answer);

        Assert.True(page.Reusable, page.Failure);
        Assert.DoesNotContain("data-aioros-unsort", html, StringComparison.Ordinal);
        Assert.Equal((true, false, true, false), marks);
        Assert.Equal("Cara,Abe,Bo,Dee false", web);
    }

    [Fact]
    [Trait("AC", "TEXT-232")]
    public async Task AnAutoCompleteBoxSaysWhenItsSuggestionsShowAsync()
    {
        var html = await fixture.HtmlAsync("""
            <StackPanel>
              <AutoCompleteBox ItemsSource="{Binding Items}" />
              <AutoCompleteBox ItemsSource="{Binding Items}" MinimumPrefixLength="2" FilterMode="Contains" />
              <AutoCompleteBox ItemsSource="{Binding Items}" MinimumPrefixLength="0" FilterMode="None" />
            </StackPanel>
            """, new GridShelf());

        Assert.Equal(["1 s", "2 c", "0 n"], Regex.Matches(html, "data-aioros-suggest=\"([^\"]+)\"").Select(static match => match.Groups[1].Value));
    }
}
