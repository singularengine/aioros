using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>What the lab's control batch 3 found drawn wrong: Marquee, Spoke, Setlist, Regatta, Jury, Fern, Mash, Lanes, Tailor.</summary>
public sealed class BatchThreeLayoutTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "MEDIA-278")]
    public async Task AUniformlyStretchedPathWithAMarginFitsTheSlotInsideItsMarginAsync()
    {
        const string Body = """
            <Border Width="42" Height="42" Background="Red" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Path Stretch="Uniform" Margin="10" Stroke="White" StrokeThickness="1.6" Data="M3,6 L21,6 L21,18 L3,18 Z" />
            </Border>
            """;
        var page = await fixture.CompileAsync(Body);

        Assert.Equal("10,10,22,15", await BrowserLayout.EvaluateAsync(page, 400, 300, """
            () => { const b = document.querySelector("svg path").getBoundingClientRect(); return [b.x, b.y, b.width, b.height].map(Math.round).join(','); }
            """));
    }

    [Fact]
    [Trait("AC", "ITEMS-373")]
    public async Task AHeaderInAColumnNarrowerThanItsSortRoomIsClippedAwayAsync()
    {
        const string Body = """
            <DataGrid AutoGenerateColumns="False" HeadersVisibility="Column" Width="300" Height="100" HorizontalAlignment="Left" VerticalAlignment="Top">
              <DataGrid.Columns>
                <DataGridTextColumn Header="#" Width="44" />
                <DataGridTextColumn Header="Boat" Width="120" />
              </DataGrid.Columns>
            </DataGrid>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = await fixture.CaptureAsync(Body, width: 400, height: 200);
        var web = await BrowserLayout.ScreenshotAsync(page, 400, 200);

        Assert.Equal((0, true), (Pixels.Dark(desktop, 0, 0, 44, 32), Pixels.Dark(desktop, 44, 0, 120, 32) > 0));
        Assert.Equal((0, true), (Pixels.Dark(web, 0, 0, 44, 32), Pixels.Dark(web, 44, 0, 120, 32) > 0));
    }

    [Fact]
    [Trait("AC", "LAYOUT-231")]
    public async Task AStarColumnMeasuredByItsContentKeepsTheContentsWidthAsync()
    {
        const string Body = """
            <StackPanel HorizontalAlignment="Left" VerticalAlignment="Top" Margin="10">
              <Border Width="240" Height="10" Background="Gray" />
              <Grid ColumnDefinitions="*,*" ColumnSpacing="14">
                <TextBlock Text="Short" />
                <TextBlock Grid.Column="1" Text="A much longer label here" />
              </Grid>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", 500, 200))).Texts;
        var web = await BrowserLayout.TextsAsync(page, 500, 200);

        var placed = desktop.First(laid => laid.Text.StartsWith("A much", StringComparison.Ordinal)).X;
        Assert.InRange(placed, 10 + 14 + 40, 10 + 113);
        Assert.Equal(Math.Round(placed), Math.Round(web.First(laid => laid.Text.StartsWith("A much", StringComparison.Ordinal)).X));
    }

    [Fact]
    [Trait("AC", "LAYOUT-233")]
    public async Task AStarGridWrittenAfterACanvasLeavesThePagesLayoutAsTheEngineFoundItAsync()
    {
        const string Body = """
            <Grid ColumnDefinitions="*,380" a:Web.StackBelow="1000" Classes.night="{Binding IsReady}">
              <Panel ClipToBounds="True">
                <Panel.Styles>
                  <Style Selector="Grid.night Canvas"><Setter Property="Opacity" Value="0.15" /></Style>
                </Panel.Styles>
                <Canvas IsHitTestVisible="False">
                  <Polygon Fill="#33FFFFFF" Points="160,0 300,0 520,980 260,980" />
                  <Polygon Fill="#33FFFFFF" Points="1040,0 1100,0 1260,980 1150,980" />
                </Canvas>
              </Panel>
              <Border Grid.Column="1" Padding="20">
                <StackPanel Spacing="18" HorizontalAlignment="{0}">
                  <Grid ColumnDefinitions="*,*">
                    <Button Content="Feed the tank" />
                    <ToggleSwitch Grid.Column="1" OnContent="Night lights" OffContent="Day lights" HorizontalAlignment="Right" />
                  </Grid>
                  <TextBlock Text="Feed them twice a day, and turn the lights down at night." TextWrapping="Wrap" />
                </StackPanel>
              </Border>
            </Grid>
            """;
        var stretched = await fixture.CompileAsync(Body.Replace("{0}", "Stretch", StringComparison.Ordinal), new LabTicket("A", false));
        var sized = await fixture.CompileAsync(Body.Replace("{0}", "Left", StringComparison.Ordinal), new LabTicket("A", false));

        Assert.True(stretched.Reusable, stretched.Failure);
        Assert.True(sized.Reusable, sized.Failure);
    }

    [Fact]
    [Trait("AC", "BUTTONS-335")]
    public async Task AToggleSwitchIsAsWideAsTheWiderOfItsOnAndOffContentsAsync()
    {
        const string Body = """
            <StackPanel Orientation="Horizontal" HorizontalAlignment="Left" VerticalAlignment="Top" Margin="10">
              <ToggleSwitch IsChecked="True" OnContent="Encore" OffContent="No encore at all" />
              <TextBlock Text="After" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", 500, 200))).Texts;
        var web = await BrowserLayout.TextsAsync(page, 500, 200);

        Assert.Equal(Math.Round(desktop.First(laid => laid.Text == "After").X), Math.Round(web.First(laid => laid.Text == "After").X));
    }

    [Fact]
    [Trait("AC", "BUTTONS-336")]
    public async Task ALinksLongTextStaysOnOneLineInANarrowColumnAsync()
    {
        const string Body = """
            <StackPanel Width="120" HorizontalAlignment="Left" VerticalAlignment="Top" Margin="10">
              <HyperlinkButton NavigateUri="/entry/1" Content="A pendulum that keeps time" />
              <TextBlock Text="Below" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", 400, 200))).Texts;
        var web = await BrowserLayout.TextsAsync(page, 400, 200);

        Assert.Equal(Math.Round(desktop.First(laid => laid.Text == "Below").Y), Math.Round(web.First(laid => laid.Text == "Below").Y));
        Assert.Equal("1", await BrowserLayout.EvaluateAsync(page, 400, 200, "() => String(document.querySelector('a').getClientRects().length === 1 && document.querySelector('a').getBoundingClientRect().width <= 120 ? 1 : 0)"));
    }

    [Fact]
    [Trait("AC", "LAYOUT-232")]
    public async Task AStarColumnsSliderGivesAContentSizedCardNoMoreWidthThanOnTheDesktopAsync()
    {
        const string Body = """
            <StackPanel HorizontalAlignment="Left" VerticalAlignment="Top" Margin="10">
              <Border Padding="20" BorderBrush="Gray" BorderThickness="1">
                <StackPanel Spacing="12">
                  <Grid ColumnDefinitions="140,*,40" ColumnSpacing="14">
                    <TextBlock Text="Method" />
                    <Slider Grid.Column="1" Minimum="0" Maximum="10" Value="5" />
                    <TextBlock Grid.Column="2" Text="5" />
                  </Grid>
                  <TextBlock Text="Recommend or not, say it" />
                  <TextBlock Text="End" HorizontalAlignment="Right" />
                </StackPanel>
              </Border>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", 600, 300))).Texts;
        var web = await BrowserLayout.TextsAsync(page, 600, 300);

        Assert.Equal(Math.Round(desktop.First(laid => laid.Text == "End").X), Math.Round(web.First(laid => laid.Text == "End").X), 1.0);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-144")]
    public async Task AnInlineSplitViewSqueezesItsContentInANarrowWindowAsync()
    {
        const string Body = """
            <SplitView DisplayMode="Inline" IsPaneOpen="True" OpenPaneLength="260" Height="200" VerticalAlignment="Top">
              <SplitView.Pane><TextBlock Text="Batches" /></SplitView.Pane>
              <TextBlock Text="Reading" />
            </SplitView>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", 390, 300))).Texts;
        var web = await BrowserLayout.TextsAsync(page, 390, 300);

        Assert.Equal(260, Math.Round(desktop.First(laid => laid.Text == "Reading").X));
        Assert.Equal(260, Math.Round(web.First(laid => laid.Text == "Reading").X));
    }

    private const string Lanes = """
        <ScrollViewer HorizontalScrollBarVisibility="Auto" VerticalScrollBarVisibility="Disabled" VerticalAlignment="Top">
          <ItemsControl ItemsSource="{Binding Lanes}">
            <ItemsControl.ItemTemplate>
              <DataTemplate x:DataType="m:LabLane">
                <Grid ColumnDefinitions="86,*">
                  <TextBlock Text="{Binding Number, StringFormat='Lane {0}'}" VerticalAlignment="Center" />
                  <ListBox Grid.Column="1" Classes="slots" ItemsSource="{Binding Slots}" Background="Transparent">
                    <ListBox.ItemsPanel><ItemsPanelTemplate><StackPanel Orientation="Horizontal" Spacing="6" /></ItemsPanelTemplate></ListBox.ItemsPanel>
                    <ListBox.Styles>
                      <Style Selector="ListBox.slots > ListBoxItem" x:DataType="m:LabSlot"><Setter Property="IsEnabled" Value="{Binding IsFree}" /></Style>
                      <Style Selector="ListBox.slots > ListBoxItem"><Setter Property="Width" Value="70" /><Setter Property="Padding" Value="0,10" /><Setter Property="Background" Value="#CCE5FF" /><Setter Property="HorizontalContentAlignment" Value="Center" /></Style>
                      <Style Selector="ListBox.slots > ListBoxItem:disabled /template/ ContentPresenter"><Setter Property="Background" Value="#FF0000" /></Style>
                    </ListBox.Styles>
                    <ListBox.ItemTemplate><DataTemplate x:DataType="m:LabSlot"><TextBlock Text="{Binding Label}" /></DataTemplate></ListBox.ItemTemplate>
                  </ListBox>
                </Grid>
              </DataTemplate>
            </ItemsControl.ItemTemplate>
          </ItemsControl>
        </ScrollViewer>
        """;

    [Fact]
    [Trait("AC", "ITEMS-374")]
    public async Task ItemsOfAFixedWidthInAHorizontalScrollViewerKeepTheirWidthAndScrollAsync()
    {
        var page = await fixture.CompileAsync(Lanes, new LabPool());
        var desktop = (await fixture.CaptureInAsync(Lanes, new CaptureOptions("light", 390, 300), new LabPool())).Texts;
        var web = await BrowserLayout.TextsAsync(page, EngineFixture.Body(page, new LabPool()), 390, 300);

        Assert.Equal(Math.Round(desktop.First(laid => laid.Text == "09:00").X), Math.Round(web.First(laid => laid.Text == "09:00").X));
        Assert.Equal("true", await BrowserLayout.EvaluateAsync(page, EngineFixture.Body(page, new LabPool()), 390, 300, """
            () => { const scroller = [...document.querySelectorAll('div')].find(e => getComputedStyle(e).overflowX === 'auto'); return String(scroller.scrollWidth >= 86 + 8 * 76 - 6); }
            """));
    }

    [Fact]
    [Trait("AC", "ITEMS-375")]
    public async Task ADisabledListItemTakesItsDisabledStylesLookAsync()
    {
        var page = await fixture.CompileAsync(Lanes, new LabPool());
        var desktop = await fixture.CaptureAsync(Lanes, new LabPool(), 1200, 300);
        var web = await BrowserLayout.ScreenshotAsync(page, EngineFixture.Body(page, new LabPool()), 1200, 300);

        Assert.Equal((true, true), (Pixels.Red(desktop) > 500, Pixels.Red(web) > 500));
    }

    [Fact]
    [Trait("AC", "RANGES-180")]
    public async Task ACalendarWithABoundDisplayRangeIsPlannedForEachRenderAsync()
    {
        const string Body = """
            <Calendar SelectedDate="{Binding Day}" DisplayDate="{Binding Month}" DisplayDateStart="{Binding Opens}" DisplayDateEnd="{Binding Closes}" HorizontalAlignment="Left" />
            """;

        var planned = await fixture.PlansLikeAvaloniaAsync(Body, LabLaneDays.First, LabLaneDays.Other);
        var body = EngineFixture.Body(planned, LabLaneDays.Other);

        Assert.Contains("value=\"2026-03-01|Month|||2026-03-14\"", EngineFixture.Body(planned, LabLaneDays.First), StringComparison.Ordinal);

        Assert.Matches("<td class=\"z\"><button type=\"submit\" name=\"_btn\" value=\"\\d+\\|\" tabindex=\"-1\" disabled>9</button></td>", body);
        Assert.Equal([false, true], System.Text.RegularExpressions.Regex.Matches(body, "class=\"nb\"( disabled)?").Select(static match => match.Groups[1].Length > 0));
    }

    [Fact]
    [Trait("AC", "RANGES-179")]
    public async Task ACalendarLeavesTheDaysOutsideItsDisplayRangeBlankAsync()
    {
        var page = await fixture.CompileAsync("""
            <Calendar DisplayDate="2027-02-15" DisplayDateStart="2027-02-01" DisplayDateEnd="2027-02-21" HorizontalAlignment="Left" VerticalAlignment="Top" />
            """);

        Assert.Equal("1:visible 21:visible 22:hidden 28:hidden, cell visible", await BrowserLayout.EvaluateAsync(page, 500, 500, """
            () => { const days = [...document.querySelectorAll('tbody td')].filter(td => !td.classList.contains('o')), day = n => days.find(td => td.textContent === n);
              return ['1', '21', '22', '28'].map(n => n + ':' + getComputedStyle(day(n).firstElementChild).visibility).join(' ') + ', cell ' + getComputedStyle(day('22')).visibility; }
            """));
    }

    [Fact]
    [Trait("AC", "ITEMS-376")]
    public async Task ARowAddedToASortedGridTakesThePlaceAvaloniasViewInsertsItAtAsync()
    {
        const string Body = """
            <DataGrid ItemsSource="{Binding Jobs}" IsReadOnly="True" AutoGenerateColumns="False" Width="300" Height="300" HorizontalAlignment="Left" VerticalAlignment="Top">
              <DataGrid.Columns>
                <DataGridTextColumn Header="Ticket" Binding="{Binding Id}" Width="100" x:DataType="m:LabJob" />
                <DataGridTextColumn Header="Hours" Binding="{Binding Hours}" Width="100" x:DataType="m:LabJob" />
              </DataGrid.Columns>
            </DataGrid>
            """;
        var jobs = new System.Collections.ObjectModel.ObservableCollection<LabJob>(LabBoard.Seed);
        var view = new global::Avalonia.Collections.DataGridCollectionView(jobs);
        view.SortDescriptions.Add(global::Avalonia.Collections.DataGridSortDescription.FromPath(nameof(LabJob.Hours)));
        jobs.Add(new("J5", 0.5));
        var desktop = string.Join(',', view.Cast<LabJob>().Select(static job => job.Id));
        var before = new LabBoard(LabBoard.Seed);
        var after = new LabBoard([.. LabBoard.Seed, new("J5", 0.5)]);
        var page = await fixture.CompileAsync(Body, before);
        var added = EngineFixture.Body(await fixture.CompileAsync(Body, after), after);
        await using var browser = await DataGridTests.LaunchAsync();
        var tab = await BrowserLayout.ShowAsync(browser.Browser, page, EngineFixture.Body(page, before), new() { ViewportSize = new() { Width = 400, Height = 400 } });
        var script = System.Text.Encoding.UTF8.GetString(Aioros.Targets.Ssr.Documents.SortScript.Bytes.Span);
        await tab.EvaluateAsync("async s => { window.sorting = await import(URL.createObjectURL(new Blob([s], { type: 'text/javascript' }))); }", script);
        await tab.ClickAsync("thead th:nth-child(2)");
        await tab.WaitForFunctionAsync("() => document.querySelector('th[aria-sort=ascending]')");
        var web = await tab.EvaluateAsync<string>("""
            html => { const t = document.createElement('template'); t.innerHTML = html; const body = document.querySelector('tbody');
              body.replaceChildren(...t.content.querySelector('tbody').children); window.sorting.default.i();
              return [...body.rows].map(r => r.cells[1].textContent).join(); }
            """, added);

        Assert.Equal("J2,J5,J4,J1,J3", desktop);
        Assert.Equal(desktop, web);
    }

    [Fact]
    [Trait("AC", "ITEMS-378")]
    public async Task AnAnswerToASortedGridLeavesTheMenuOpenInItsRowsOpenAsync()
    {
        var model = new LabShop();
        await using var app = await PageServer.StartServedAsync(fixture, PageServer.Page("/shop", "Shopped", _ => model));
        await using var browser = await DataGridTests.LaunchAsync();
        var tab = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 600, Height = 500 } });
        await tab.GotoAsync(PageServer.Address(app) + "/shop");
        var sorted = tab.WaitForResponseAsync(response => response.Request.Method == "POST");
        await tab.ClickAsync("thead th:nth-child(2)");
        await tab.WaitForFunctionAsync("() => document.querySelector('th[aria-sort=ascending]')");
        await sorted.WaitAsync(TestContext.Current.CancellationToken);
        await tab.WaitForFunctionAsync("() => !document.querySelector('form').hasAttribute('aria-busy')");

        var posted = tab.WaitForResponseAsync(response => response.Request.Method == "POST");
        await tab.Locator("tbody tr", new() { HasText = "J4" }).Locator("td:nth-child(2)").ClickAsync(new() { Button = global::Microsoft.Playwright.MouseButton.Right });
        await posted.WaitAsync(TestContext.Current.CancellationToken);
        await tab.WaitForFunctionAsync("() => !document.querySelector('form').hasAttribute('aria-busy')");
        var open = await tab.Locator("[popover]:popover-open").AllInnerTextsAsync();
        var order = await tab.EvaluateAsync<string>("() => [...document.querySelectorAll('tbody tr')].map(r => r.cells[2].textContent).join()");

        Assert.Same(model.Jobs[3], model.Selected);
        Assert.Equal("Hold J4", Assert.Single(open).Trim());
        Assert.Equal("0.5,0.5,1,2", order);
    }

    [Fact]
    [Trait("AC", "ITEMS-377")]
    public async Task AStarColumnSqueezedByFixedColumnsKeepsTheGridsMinimumColumnWidthAsync()
    {
        var page = await fixture.CompileAsync("""
            <DataGrid AutoGenerateColumns="False" HeadersVisibility="Column" Width="390" Height="200" HorizontalAlignment="Left" VerticalAlignment="Top">
              <DataGrid.Columns>
                <DataGridTextColumn Header="Ticket" Width="90" />
                <DataGridTextColumn Header="Work" Width="*" />
                <DataGridTextColumn Header="Mechanic" Width="200" />
                <DataGridTextColumn Header="Hours" Width="150" />
              </DataGrid.Columns>
            </DataGrid>
            """);

        Assert.Equal("90,20,200,150", await BrowserLayout.EvaluateAsync(page, 500, 300, """
            () => [...document.querySelectorAll('thead th')].filter(h => !h.hasAttribute('data-fill')).map(h => Math.round(h.getBoundingClientRect().width)).join(',')
            """));
    }

    [Fact]
    [Trait("AC", "NAVIGATION-145")]
    public async Task AnEdgeAlignedFlyoutWithoutRoomOnItsSideFlipsAcrossAsync()
    {
        var page = await fixture.CompileAsync("""
            <Grid ColumnDefinitions="Auto,*,Auto" VerticalAlignment="Top" Margin="0,100,0,0">
              <Button Content="Water" Margin="10,0,0,0">
                <Button.Flyout><Flyout Placement="BottomEdgeAlignedRight"><Border Width="220" Height="60" /></Flyout></Button.Flyout>
              </Button>
              <Button Grid.Column="2" Content="Water" Margin="0,0,10,0">
                <Button.Flyout><Flyout Placement="BottomEdgeAlignedRight"><Border Width="220" Height="60" /></Flyout></Button.Flyout>
              </Button>
            </Grid>
            """);

        Assert.Equal("0 0", await BrowserLayout.EvaluateAsync(page, 1600, 600, """
            () => {
              const [a, b] = [...document.querySelectorAll('[popover]')], [x, y] = [...document.querySelectorAll('button')].filter(e => e.textContent === 'Water');
              a.showPopover();
              const left = Math.round(a.getBoundingClientRect().left - x.getBoundingClientRect().left);
              b.showPopover();
              return left + ' ' + Math.round(b.getBoundingClientRect().right - y.getBoundingClientRect().right);
            }
            """));
    }

    [Fact]
    [Trait("AC", "ENGINE-975")]
    public async Task AContextMenuItemWithANegatedBoundIsEnabledAndAnAncestorsCommandIsPlannedPerItemAsync()
    {
        const string Body = """
            <DataGrid ItemsSource="{Binding Tickets}" IsReadOnly="True" AutoGenerateColumns="False" Width="300" Height="200">
              <DataGrid.Columns>
                <DataGridTemplateColumn Header="Ticket" Width="*">
                  <DataGridTemplateColumn.CellTemplate>
                    <DataTemplate x:DataType="m:LabTicket">
                      <StackPanel Background="Transparent">
                        <StackPanel.ContextMenu>
                          <ContextMenu>
                            <MenuItem Header="Mark ready" IsEnabled="{Binding !IsReady}"
                                      Command="{Binding $parent[DataGrid].((m:LabBench)DataContext).MarkReadyCommand}" CommandParameter="{Binding}" />
                          </ContextMenu>
                        </StackPanel.ContextMenu>
                        <TextBlock Text="{Binding Id}" />
                      </StackPanel>
                    </DataTemplate>
                  </DataGridTemplateColumn.CellTemplate>
                </DataGridTemplateColumn>
              </DataGrid.Columns>
            </DataGrid>
            """;

        var planned = await fixture.PlansLikeAvaloniaAsync(Body, LabBench.First, LabBench.Other);

        Assert.Equal(["true", "false", "true"], System.Text.RegularExpressions.Regex.Matches(EngineFixture.Body(planned, LabBench.Other), "role=\"menuitem\"[^>]*?( disabled)?>").Select(static match => (match.Groups[1].Length > 0).ToString().ToLowerInvariant()));
    }

    [Fact]
    [Trait("AC", "ENGINE-976")]
    public async Task ATabHeadersTextStyledBySelectedAndUnselectedTabsIsPlannedPerTabAsync()
    {
        const string Body = """
            <TabControl Classes="days" ItemsSource="{Binding Days}" SelectedIndex="{Binding DayIndex}">
              <TabControl.Styles>
                <Style Selector="TabControl.days TabItem TextBlock"><Setter Property="Foreground" Value="#6B6B6B" /></Style>
                <Style Selector="TabControl.days TabItem:selected TextBlock"><Setter Property="Foreground" Value="#C8102E" /></Style>
              </TabControl.Styles>
              <TabControl.ItemTemplate>
                <DataTemplate x:DataType="m:LabDay"><TextBlock Text="{Binding Name}" /></DataTemplate>
              </TabControl.ItemTemplate>
              <TabControl.ContentTemplate>
                <DataTemplate x:DataType="m:LabDay"><TextBlock Text="{Binding Name}" /></DataTemplate>
              </TabControl.ContentTemplate>
            </TabControl>
            """;

        var planned = await fixture.PlansLikeAvaloniaAsync(Body, new LabWeek(0), new LabWeek(1));
        var colors = await BrowserLayout.EvaluateAsync(planned, EngineFixture.Body(planned, new LabWeek(1)), 600, 300, "() => [...document.querySelectorAll('[role=tab] div')].map(e => getComputedStyle(e).color).join()");

        Assert.Equal("rgb(107, 107, 107),rgb(200, 16, 46),rgb(107, 107, 107)", colors);
    }

    [Fact]
    [Trait("AC", "ENGINE-977")]
    public async Task ADataGridsRowLooksArePlannedWhicheverRowIsSelectedAsync()
    {
        const string Body = """
            <DataGrid ItemsSource="{Binding Finishes}" SelectedItem="{Binding Picked}" AutoGenerateColumns="False" IsReadOnly="True"
                      HeadersVisibility="Column" GridLinesVisibility="Horizontal" RowBackground="Transparent" Height="200">
              <DataGrid.Columns>
                <DataGridTextColumn x:DataType="m:LabFinish" Header="#" Binding="{Binding Place}" Width="44" />
                <DataGridTextColumn x:DataType="m:LabFinish" Header="Boat" Binding="{Binding Name}" Width="*" />
              </DataGrid.Columns>
            </DataGrid>
            """;
        var finishes = new LabFinish[] { new(1, "Kestrel"), new(2, "Puffin"), new(3, "Tern") };

        var planned = await fixture.PlansLikeAvaloniaAsync(Body, new LabRace("Race 1", finishes, 0), new LabRace("Race 2", finishes, 1));

        Assert.Single(System.Text.RegularExpressions.Regex.Matches(EngineFixture.Body(planned, new LabRace("Race 2", finishes, 1)), "<tr class=\"(dr[0-9a-f]+)\"").Select(static match => match.Groups[1].Value).Distinct());
    }

    [Fact]
    [Trait("AC", "ENGINE-979")]
    public async Task ADataGridInATabIsPlannedWhicheverTabIsSelectedAsync()
    {
        const string Tabs = """
            <TabControl ItemsSource="{Binding Races}" SelectedIndex="{Binding RaceIndex}">
              <TabControl.ItemTemplate>
                <DataTemplate x:DataType="m:LabRace"><TextBlock Text="{Binding Name}" /></DataTemplate>
              </TabControl.ItemTemplate>
              <TabControl.ContentTemplate>
                <DataTemplate x:DataType="m:LabRace">
                  <DataGrid ItemsSource="{Binding Finishes}" SelectedItem="{Binding Picked}" AutoGenerateColumns="False" IsReadOnly="True"
                            HeadersVisibility="Column" GridLinesVisibility="Horizontal" Height="200">
                    <DataGrid.Columns>
                      <DataGridTextColumn x:DataType="m:LabFinish" Header="#" Binding="{Binding Place}" Width="44" />
                      <DataGridTextColumn x:DataType="m:LabFinish" Header="Boat" Binding="{Binding Name}" Width="*" />
                    </DataGrid.Columns>
                  </DataGrid>
                </DataTemplate>
              </TabControl.ContentTemplate>
            </TabControl>
            """;
        const string Sized = """
            <StackPanel Container.Name="races" Container.Sizing="Width">
              <StackPanel.Styles>
                <ContainerQuery Name="races" Query="max-width:500"><Style Selector="TabControl"><Setter Property="Padding" Value="4" /></Style></ContainerQuery>
              </StackPanel.Styles>
            """ + Tabs + "</StackPanel>";
        var finishes = new LabFinish[] { new(1, "Kestrel"), new(2, "Puffin"), new(3, "Tern") };
        LabSeries Series(int index) => new([new LabRace("Race 1", finishes, 0), new LabRace("Race 2", finishes, 1)], index);
        var first = Series(0);

        await fixture.PlansLikeAvaloniaAsync(Tabs, first, Series(1));
        var sized = await fixture.PlansLikeAvaloniaAsync(Sized, Series(0), Series(1));

        Assert.Equal(finishes[1], first.Races[1].Picked);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(EngineFixture.Body(sized, Series(1)), "<tr class=\"(dr[0-9a-f]+)\"").Select(static match => match.Groups[1].Value).Distinct());
    }

    [Fact]
    [Trait("AC", "LAYOUT-234")]
    public async Task AScrollViewerInABorderAContainerQueryBoundsScrollsInsideItAsync()
    {
        const string Body = """
            <Border Padding="4">
            <DockPanel Container.Name="leaf" Container.Sizing="Width">
              <DockPanel.Styles>
                <ContainerQuery Name="leaf" Query="max-width:600"><Style Selector="Border.detail"><Setter Property="MaxHeight" Value="120" /></Style></ContainerQuery>
              </DockPanel.Styles>
              <Border Classes="detail" DockPanel.Dock="Right" Width="200" VerticalAlignment="Top" BorderBrush="Gray" BorderThickness="1" Padding="10">
                <ScrollViewer>
                  <StackPanel Spacing="10">
                    <TextBlock Text="One" /><TextBlock Text="Two" /><TextBlock Text="Three" /><TextBlock Text="Four" /><TextBlock Text="Five" />
                    <TextBlock Text="Six" /><TextBlock Text="Seven" /><TextBlock Text="Eight" /><TextBlock Text="Last" />
                  </StackPanel>
                </ScrollViewer>
              </Border>
              <TextBlock Text="Plants" />
            </DockPanel>
            </Border>
            """;
        var page = await fixture.CompileAsync(Body);

        Assert.Equal("120 true, true false", await BrowserLayout.EvaluateAsync(page, 400, 600, """
            () => {
              const last = [...document.querySelectorAll("*")].find(e => e.childElementCount === 0 && e.textContent === "Last");
              let detail = last; while (detail && getComputedStyle(detail).borderTopWidth !== "1px") detail = detail.parentElement;
              const scroller = [...detail.querySelectorAll("*")].find(e => getComputedStyle(e).overflowY === "auto");
              return Math.round(detail.getBoundingClientRect().height) + " " + (!!scroller && scroller.scrollHeight > scroller.clientHeight);
            }
            """) + ", " + await BrowserLayout.EvaluateAsync(page, 800, 600, """
            () => {
              const last = [...document.querySelectorAll("*")].find(e => e.childElementCount === 0 && e.textContent === "Last");
              let detail = last; while (detail && getComputedStyle(detail).borderTopWidth !== "1px") detail = detail.parentElement;
              const scroller = [...detail.querySelectorAll("*")].find(e => getComputedStyle(e).overflowY === "auto");
              return (detail.getBoundingClientRect().height > 200) + " " + (!!scroller && scroller.scrollHeight > scroller.clientHeight);
            }
            """));
    }

    [Fact]
    [Trait("AC", "LAYOUT-235")]
    public async Task ABoxSizedByAWrappedTextTakesItsWidestLineAsync()
    {
        const string Body = """
            <DockPanel Width="380" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Border DockPanel.Dock="Left" Padding="20" BorderBrush="Gray" BorderThickness="1" VerticalAlignment="Top">
                <StackPanel HorizontalAlignment="Center" Spacing="8">
                  <Border Width="100" Height="20" Background="SteelBlue" />
                  <TextBlock Text="Recommended for the regional final" TextWrapping="Wrap" TextAlignment="Center" MaxWidth="200" />
                </StackPanel>
              </Border>
              <StackPanel>
                <TextBlock Text="Abstract" />
                <TextBlock Text="Color is locked and the sound mix comes back on Thursday" TextWrapping="Wrap" MaxWidth="120" HorizontalAlignment="Left" />
              </StackPanel>
            </DockPanel>
            """;
        const string Lede = "Color is locked and the sound mix comes back on Thursday";
        var page = await fixture.CompileAsync(Body);
        var desktop = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", 400, 300))).Texts;
        var web = await BrowserLayout.TextsAsync(page, EngineFixture.Body(page), 400, 300, [Aioros.Targets.Ssr.Documents.FitScript.Bytes]);
        var (abstractOnDesktop, abstractOnWeb) = (desktop.Single(static text => text.Text == "Abstract"), web.Single(static text => text.Text == "Abstract"));

        Assert.True(abstractOnDesktop.X < 200, $"the desktop at {abstractOnDesktop.X:0}");
        Assert.True(Math.Abs(abstractOnDesktop.X - abstractOnWeb.X) <= 2, $"the desktop at {abstractOnDesktop.X:0}, the web at {abstractOnWeb.X:0}");
        Assert.True(web.Single(static text => text.Text == Lede).Width <= 121, $"the lede is {web.Single(static text => text.Text == Lede).Width:0} px wide");
    }

    [Fact]
    [Trait("AC", "ENGINE-978")]
    public async Task AGeometryConvertedFromAValueWhoseScopeIsGoneIsPlannedEmptyAsync()
    {
        const string Body = """
            <Border DataContext="{Binding Picked}" x:DataType="m:LabPlant" Width="200">
              <StackPanel>
                <Path Width="20" Height="20" Fill="Green" Data="{Binding Leaf, Converter={x:Static m:LabLeaves.Shape}}" />
                <TextBlock Text="{Binding Name}" />
              </StackPanel>
            </Border>
            """;

        var planned = await fixture.PlansLikeAvaloniaAsync(Body, new LabGarden(new("Sid", LabLeaf.Fern)), new LabGarden(null));

        Assert.True(planned.Reusable);
    }
}
