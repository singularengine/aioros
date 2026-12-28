using System.Collections.Immutable;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Pages;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>What the lab's control batch 6 found: Donor, Burrow, Easel, Loft, Rink.</summary>
public sealed class BatchSixTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ITEMS-382")]
    public async Task AUniformGridLayoutsSetItemHeightHoldsItsRowsToItAsync()
    {
        const string Body = """
            <ItemsRepeater ItemsSource="{Binding Few}" Width="340" HorizontalAlignment="Left" VerticalAlignment="Top">
              <ItemsRepeater.Layout><UniformGridLayout MinItemWidth="100" MinItemHeight="40" MinColumnSpacing="8" MinRowSpacing="8" /></ItemsRepeater.Layout>
              <ItemsRepeater.ItemTemplate>
                <DataTemplate x:DataType="m:ShelfRow"><Border Background="#ddd" Padding="20"><TextBlock Text="{Binding Name}" /></Border></DataTemplate>
              </ItemsRepeater.ItemTemplate>
            </ItemsRepeater>
            """;
        var page = await fixture.CompileAsync(Body, new LongShelf());

        Assert.Equal("40 48", await BrowserLayout.EvaluateAsync(page, EngineFixture.Body(page, new LongShelf()), 800, 800, """
            () => { const t = [...document.querySelectorAll('[role=listitem]')].map(i => i.firstElementChild.getBoundingClientRect()); const next = t.find(r => r.y > t[0].y); return [t[0].height, next.y - t[0].y].map(Math.round).join(' '); }
            """));
    }

    [Fact]
    [Trait("AC", "ITEMS-383")]
    public async Task ASelectedItemsBorderThicknessIsDrawnAndSizesItsRowAsync()
    {
        var page = await fixture.CompileAsync("""
            <ListBox SelectedIndex="1" Width="300">
              <ListBox.Styles>
                <Style Selector="Border.card"><Setter Property="BorderThickness" Value="1" /><Setter Property="BorderBrush" Value="#CCCCCC" /><Setter Property="Padding" Value="8" /></Style>
                <Style Selector="ListBoxItem:selected Border.card"><Setter Property="BorderThickness" Value="2" /><Setter Property="BorderBrush" Value="#FF6600" /></Style>
              </ListBox.Styles>
              <ListBox.ItemTemplate><DataTemplate><Border Classes="card"><TextBlock Text="{Binding}" /></Border></DataTemplate></ListBox.ItemTemplate>
              <x:String>One</x:String>
              <x:String>Two</x:String>
            </ListBox>
            """);

        Assert.Equal("1px rgb(204, 204, 204) 2px rgb(255, 102, 0) 2", await BrowserLayout.EvaluateAsync(page, 800, 600, """
            () => { const c = [...document.querySelectorAll('label > input + div')]; const s = c.map(e => getComputedStyle(e)); return [s[0].borderTopWidth, s[0].borderTopColor, s[1].borderTopWidth, s[1].borderTopColor, Math.round(c[1].getBoundingClientRect().height - c[0].getBoundingClientRect().height)].join(' '); }
            """));
    }

    [Fact]
    [Trait("AC", "LAYOUT-241")]
    public async Task ALayoutTransformsScaleGrowsTheBoxItIsTheOnlyChildOfAsync()
    {
        const string Body = """
            <StackPanel Orientation="Horizontal" VerticalAlignment="Top" Spacing="20">
              <Border Classes="laid" Padding="10" Background="#eee" VerticalAlignment="Top">
                <LayoutTransformControl HorizontalAlignment="Center">
                  <LayoutTransformControl.LayoutTransform><ScaleTransform ScaleX="{Binding Zoom}" ScaleY="{Binding Zoom}" /></LayoutTransformControl.LayoutTransform>
                  <Canvas Width="220" Height="260" Background="#ccc" />
                </LayoutTransformControl>
              </Border>
              <Border Classes="drawn" Padding="10" Background="#eee" VerticalAlignment="Top">
                <Canvas Width="220" Height="260" Background="#ccc" RenderTransform="scale(1.25)" />
              </Border>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body, new Sketch());

        Assert.Equal("345 280", await BrowserLayout.EvaluateAsync(page, EngineFixture.Body(page, new Sketch()), 1000, 800, """
            () => [...document.body.querySelectorAll('div')].filter(e => getComputedStyle(e).backgroundColor === 'rgb(238, 238, 238)').map(e => Math.round(e.getBoundingClientRect().height)).join(' ')
            """));
    }

    [Fact]
    [Trait("AC", "ITEMS-384")]
    public async Task FoldingAGridsGroupByItsChevronMovesTheCurrentSlotToTheGroupsHeaderAsync()
    {
        const string Body = """
            <DataGrid ItemsSource="{Binding Wines}" SelectedItem="{Binding Selected}" AutoGenerateColumns="False" IsReadOnly="True" Width="400" Height="300" HorizontalAlignment="Left">
              <DataGrid.Columns>
                <DataGridTextColumn Header="Wine" Binding="{Binding Name}" x:DataType="m:CellarWine" />
              </DataGrid.Columns>
            </DataGrid>
            """;
        var model = new CellarRack();
        await using var app = await PageServer.StartServedAsync(fixture, PageServer.Page("/folded", "Folded", _ => model));
        using var playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var tab = await browser.NewPageAsync();
        await tab.GotoAsync(PageServer.Address(app) + "/folded");
        await using var free = await PageServer.StartServedAsync(fixture, PageServer.Page("/lofted", "Lofted", _ => new Pigeons()));
        var seen = new List<string>();
        Task<string> RowsAsync() => tab.EvaluateAsync<string>("() => document.querySelectorAll('tr:not(.dgh) input:checked').length + ' ' + document.querySelectorAll('td[data-current]').length");
        async Task ToggleAsync(bool posts)
        {
            var fold = tab.Locator("tr.dgh label").First;
            await (posts ? tab.RunAndWaitForResponseAsync(() => fold.ClickAsync(), static response => response.Request.Method == "POST") : fold.ClickAsync());
            seen.Add((model.Selected?.Name ?? "none") + " " + await tab.EvaluateAsync<string>("() => document.querySelectorAll('tr:not(.dgh) input:checked').length + ' ' + document.querySelectorAll('td[data-current]').length"));
        }

        var before = model.Selected?.Name;
        await ToggleAsync(posts: true);
        await ToggleAsync(posts: false);
        await tab.GotoAsync(PageServer.Address(free) + "/lofted");
        var unbound = await tab.EvaluateAsync<int>("() => document.querySelectorAll('tr:not(.dgh) input:checked').length");
        await tab.Locator("tr.dgh label").First.ClickAsync();
        var folded = await RowsAsync();
        await tab.RunAndWaitForResponseAsync(() => tab.GetByText("Press").ClickAsync(), static response => response.Request.Method == "POST");
        var pressed = await RowsAsync() + " " + await tab.EvaluateAsync<string>("() => [...document.querySelectorAll('input[data-aioros-head]:checked, tr.dgh input[data-aioros-fold]:not(:checked)')].map(i => i.value).join('/')");

        var page = await fixture.CompileAsync(Body, new CellarRack());
        var html = EngineFixture.Body(page, new CellarRack());
        var grid = System.Text.RegularExpressions.Regex.Match(html, "<input type=\"radio\"[^>]* name=\"([^\"]+)\" value=\"0\"").Groups[1].Value;
        var form = PostedForms.Of(html).SetItem(grid, "-1").SetItem("_chg", grid[1..]);
        var engine = new CellarRack();
        await fixture.PostAsync(Body, engine, [.. form.Select(static field => (field.Key, field.Value))]);
        var planned = new CellarRack();

        Assert.Equal("Pierres", before);
        Assert.Equal(["none 0 0", "none 0 0"], seen);
        Assert.Equal(1, unbound);
        Assert.Equal(["0 0", "0 0 -1/on"], [folded, pressed]);
        Assert.True(page.Reusable, page.Failure);
        Assert.Equal(PostStatus.Rendered, await PlanForms.ApplyAsync(page.Plan, [planned], form, new Plans.AdapterSlotResolver()));
        Assert.Equal<string?>([null, null], [engine.Selected?.Name, planned.Selected?.Name]);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-148")]
    public async Task AnUnselectedTabsContentIsLaidOutInTheRoomTheSelectedOneHasAsync()
    {
        const string Body = """
            <TabControl ItemsSource="{Binding Sessions}" SelectedIndex="{Binding SessionIndex}">
              <TabControl.ContentTemplate>
                <DataTemplate x:DataType="m:RinkSession">
                  <StackPanel>
                    <Grid Width="140" Height="140" HorizontalAlignment="Left">
                      <Arc Stroke="Gray" StrokeThickness="12" StartAngle="135" SweepAngle="270" />
                      <Arc Stroke="Blue" StrokeThickness="12" StartAngle="135" SweepAngle="{Binding Sweep}" />
                    </Grid>
                  </StackPanel>
                </DataTemplate>
              </TabControl.ContentTemplate>
            </TabControl>
            """;
        var page = await fixture.CompileAsync(Body, new Rinks());
        var sizes = System.Text.RegularExpressions.Regex.Matches(EngineFixture.Body(page, new Rinks()), "<svg width=\"([^\"]+)\" height=\"([^\"]+)\"").Select(static match => match.Groups[1].Value + "x" + match.Groups[2].Value);

        Assert.True(page.Reusable, page.Failure);
        Assert.Equal(["140x140", "140x140", "140x140", "140x140"], sizes);
    }
}
