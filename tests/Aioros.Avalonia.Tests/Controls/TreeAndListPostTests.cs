using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class TreeAndListPostTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ITEMS-208")]
    public async Task ATreeViewItemWhoseIsExpandedIsBoundPostsItsToggleAndTheLoadedChildrenArriveAsync()
    {
        var model = new Lineage();
        var plan = await fixture.CompileAsync("""<TreeView ItemsSource="{Binding Roots}"><TreeView.Styles><Style Selector="TreeViewItem" x:DataType="m:Kin"><Setter Property="IsExpanded" Value="{Binding IsExpanded, Mode=TwoWay}" /></Style></TreeView.Styles><TreeView.ItemTemplate><TreeDataTemplate ItemsSource="{Binding Children}" x:DataType="m:Kin"><TextBlock Text="{Binding Name}" /></TreeDataTemplate></TreeView.ItemTemplate></TreeView>""", new Lineage());
        await using var app = await PageServer.StartServedAsync(fixture, PageServer.Page("/kin", "Lineage", _ => model));
        await using var browser = await DataGridTests.LaunchAsync();
        var tab = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 800, Height = 600 } });
        await tab.GotoAsync(PageServer.Address(app) + "/kin");
        var marked = await tab.EvaluateAsync<string>("() => { const d = document.querySelector('ul.tv details'); return d.hasAttribute('data-change') + ',' + !!d.querySelector(':scope>summary+input[type=checkbox][hidden]') }");

        await tab.Locator("summary").First.ClickAsync();
        await tab.WaitForFunctionAsync("() => document.body.textContent.includes('Clara')");
        await tab.WaitForFunctionAsync(DataGridTests.Idle);
        var first = await tab.EvaluateAsync<string>("() => document.querySelector('ul.tv').innerText.replace(/\\s+/g, ' ').trim()");
        await tab.Locator("summary", new() { HasTextString = "Thomas" }).ClickAsync();
        await tab.WaitForFunctionAsync("() => document.body.textContent.includes('Maya')");
        await tab.WaitForFunctionAsync(DataGridTests.Idle);
        var second = await tab.EvaluateAsync<string>("() => [...document.querySelectorAll('ul.tv details')].map(d => d.open).join() + '|' + document.querySelector('ul.tv').textContent.includes('Loading')");

        Assert.Equal("true,true", marked);
        Assert.DoesNotContain("Loading", first, StringComparison.Ordinal);
        Assert.Contains("Thomas", first, StringComparison.Ordinal);
        Assert.Equal("true,true|false", second);
        Assert.True(model.Roots[0].IsExpanded);
        Assert.False(plan.Reusable);
        Assert.Contains("IsExpanded is bound two way", plan.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ITEMS-209")]
    public async Task ATreeViewPostsTheItemTheVisitorSelectsAsync()
    {
        var model = new Lineage();
        await using var app = await PageServer.StartServedAsync(fixture, PageServer.Page("/kin", "Lineage", _ => model));
        await using var browser = await DataGridTests.LaunchAsync();
        var tab = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 800, Height = 600 } });
        await tab.GotoAsync(PageServer.Address(app) + "/kin");

        await tab.Locator("summary").First.ClickAsync();
        await tab.WaitForFunctionAsync("() => document.body.textContent.includes('Clara')");
        await tab.WaitForFunctionAsync(DataGridTests.Idle);
        await tab.GetByText("Clara", new() { Exact = true }).ClickAsync();
        await tab.WaitForFunctionAsync("() => document.body.textContent.includes('picked Clara')");
        await tab.WaitForFunctionAsync(DataGridTests.Idle);
        var shown = await tab.EvaluateAsync<string>("() => { const tree = document.querySelector('ul.tv'), clara = [...tree.querySelectorAll('label.tvl')].find(l => l.textContent.trim() === 'Clara'); return tree.hasAttribute('data-change') + ',' + clara.querySelector('input[type=radio]').checked }");

        Assert.Equal("true,true", shown);
        Assert.Equal("Clara", model.Selected?.Name);
    }

    [Fact]
    [Trait("AC", "ITEMS-347")]
    public async Task ATreesPostedSelectionReplacesTheOneItsModelHoldsAsync()
    {
        const string Body = """
            <StackPanel>
              <TreeView ItemsSource="{Binding Rooms}" SelectedItem="{Binding Selected}">
                <TreeView.Styles><Style Selector="TreeViewItem"><Setter Property="IsExpanded" Value="True" /></Style></TreeView.Styles>
                <TreeView.DataTemplates>
                  <TreeDataTemplate DataType="m:ChoreRoom" ItemsSource="{Binding Children}"><TextBlock Text="{Binding Title}" /></TreeDataTemplate>
                  <DataTemplate DataType="m:ChoreLeaf"><TextBlock Text="{Binding Title}" /></DataTemplate>
                </TreeView.DataTemplates>
              </TreeView>
              <TextBlock Text="{Binding Selected.Title}" />
            </StackPanel>
            """;
        var model = new ChoreRota();
        var empty = new ChoreRota { Selected = null };

        var outcome = await fixture.PostInOrderAsync(Body, model, ("f0", "2"), ("_chg", "0"));
        await fixture.PostInOrderAsync(Body, empty, ("f0", "2"), ("_chg", "0"));

        Assert.Equal(PostStatus.Rendered, outcome.Status);
        Assert.Equal("Recycle", model.Selected?.Title);
        Assert.Equal("Recycle", empty.Selected?.Title);
    }

    [Fact]
    [Trait("AC", "ITEMS-210")]
    public async Task AListBoxInTheRemainingHeightOfADockPanelScrollsItsItemsAsync()
    {
        const string Body = """
            <Grid RowDefinitions="Auto,*" ColumnDefinitions="*,*,*">
              <TextBlock Text="Top" Height="100" />
              <DockPanel Grid.Row="1">
                <TextBlock DockPanel.Dock="Top" Text="Features" />
                <ListBox Classes="docked" ItemsSource="{Binding Few}">
                  <ListBox.ItemTemplate><DataTemplate x:DataType="m:ShelfRow"><TextBlock Text="{Binding Name}" /></DataTemplate></ListBox.ItemTemplate>
                </ListBox>
              </DockPanel>
              <ScrollViewer Grid.Row="1" Grid.Column="1">
                <StackPanel>
                  <ListBox Classes="stacked" ItemsSource="{Binding Few}">
                    <ListBox.ItemTemplate><DataTemplate x:DataType="m:ShelfRow"><TextBlock Text="{Binding Name}" /></DataTemplate></ListBox.ItemTemplate>
                  </ListBox>
                </StackPanel>
              </ScrollViewer>
              <ListBox Grid.Row="1" Grid.Column="2" Classes="still" ScrollViewer.VerticalScrollBarVisibility="Disabled" ItemsSource="{Binding Few}">
                <ListBox.ItemTemplate><DataTemplate x:DataType="m:ShelfRow"><TextBlock Text="{Binding Name}" /></DataTemplate></ListBox.ItemTemplate>
              </ListBox>
            </Grid>
            """;
        var model = new LongGrid();
        var page = await fixture.CompileAsync(Body, model);
        var laid = await BrowserLayout.EvaluateAsync(page, EngineFixture.Body(page, model), 800, 600, """
            () => {
              const lists = [...document.querySelectorAll('[role=radiogroup]')], at = l => [getComputedStyle(l).overflowY, l.scrollHeight > l.clientHeight + 1].join(':')
              return [document.documentElement.scrollHeight <= 600, ...lists.map(at)].join(',')
            }
            """);

        Assert.Equal("true,auto:true,auto:false,visible:true", laid);
    }
}
