using System.Net;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;
using Microsoft.AspNetCore.Builder;
using Microsoft.Playwright;

namespace Aioros.Avalonia.Tests.Controls;

public sealed partial class DataGridTests(EngineFixture fixture)
{
    internal const string Idle = "() => !document.querySelector('form[aria-busy=\"true\"]')";

    private const string Long = """
        <StackPanel>
          <DataGrid ItemsSource="{Binding Rows}" SelectedIndex="{Binding Selected}" Height="400" IsReadOnly="True" AutoGenerateColumns="False">
            <DataGrid.Columns>
              <DataGridTextColumn Header="Name" Binding="{Binding Name}" Width="*" x:DataType="m:ShelfRow" />
            </DataGrid.Columns>
          </DataGrid>
          <DataGrid ItemsSource="{Binding Few}" Height="200" IsReadOnly="True" AutoGenerateColumns="False">
            <DataGrid.Columns>
              <DataGridTextColumn Header="Name" Binding="{Binding Name}" Width="*" x:DataType="m:ShelfRow" />
            </DataGrid.Columns>
          </DataGrid>
        </StackPanel>
        """;

    [Fact]
    [Trait("AC", "ITEMS-194")]
    public async Task ALongDataGridIsWrittenInAWindowAsync()
    {
        var planned = await fixture.PlansLikeAvaloniaAsync(Long, new LongGrid(), new LongGrid { Selected = 150 });
        var first = EngineFixture.Body(planned, new LongGrid());
        var reaching = EngineFixture.Body(planned, new LongGrid { Selected = 150 });
        ListWindows.Use(200);
        var wider = await fixture.HtmlAsync(Long, new LongGrid());
        ListWindows.Chosen = null;

        Assert.Equal(100, Regex.Count(first, ">Row \\d+</td>"));
        Assert.Equal(40, Regex.Count(first, ">Few \\d+</td>"));
        Assert.Contains("</tbody></table><input type=\"hidden\" name=\"_win\" value=\"100\"><div data-aioros-more=\"200\" aria-hidden=\"true\"></div></div>", first, StringComparison.Ordinal);
        Assert.Equal(1, Regex.Count(first, "name=\"_win\""));
        Assert.Equal(200, Regex.Count(reaching, ">Row \\d+</td>"));
        Assert.Matches("aria-selected=\"true\" data-aioros-current><td hidden><input [^>]*value=\"150\" checked", reaching);
        Assert.Contains("name=\"_win\" value=\"200\"><div data-aioros-more=\"300\"", reaching, StringComparison.Ordinal);
        Assert.Equal(200, Regex.Count(wider, ">Row \\d+</td>"));
    }

    [Fact]
    [Trait("AC", "ITEMS-195")]
    public async Task ADataGridPostsTheRowTheVisitorSelectsAsync()
    {
        var model = new GridShelf();
        await using var app = await PageServer.StartServedAsync(fixture, PageServer.Page("/grid", "Gridded", _ => model));
        await using var browser = await LaunchAsync();
        var tab = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 800, Height = 900 } });
        var posted = Posted(tab);
        await tab.GotoAsync(PageServer.Address(app) + "/grid");

        await Cell(tab, 0, 2, 1).ClickAsync();
        await tab.WaitForFunctionAsync("() => document.querySelector('[data-aioros-grid] tbody tr:nth-child(3)[aria-selected=true]')");
        await tab.WaitForFunctionAsync(Idle);
        var checkedRow = await tab.EvaluateAsync<string>("() => document.querySelector('[data-aioros-grid] tbody tr:nth-child(3) input').checked + ''");
        var plain = await tab.EvaluateAsync<string>("() => [...document.querySelectorAll('[data-aioros-grid]')].map(g => g.hasAttribute('data-change')).join(',')");
        await Cell(tab, 1, 1, 0).ClickAsync();
        var plainChecked = await tab.EvaluateAsync<bool>("() => document.querySelectorAll('[data-aioros-grid]')[1].querySelector('tbody tr:nth-child(2) input').checked");

        Assert.Contains(posted, field => field.EndsWith("=2,1", StringComparison.Ordinal));
        Assert.Same(model.Items[2], model.Selected);
        Assert.Equal("true", checkedRow);
        Assert.Equal("true,false,false", plain);
        Assert.True(plainChecked);
        Assert.Single(posted);
    }

    [Fact]
    [Trait("AC", "ITEMS-197")]
    public async Task AClickMakesADataGridCellCurrentAndRunsCurrentCellChangedAsync()
    {
        var model = new GridShelf();
        await using var app = await PageServer.StartServedAsync(fixture, PageServer.Page("/grid", "Gridded", _ => model));
        await using var browser = await LaunchAsync();
        var tab = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 800, Height = 900 } });
        await tab.GotoAsync(PageServer.Address(app) + "/grid");

        await Cell(tab, 0, 1, 2).ClickAsync();
        var marked = await tab.EvaluateAsync<string>("() => { const g = document.querySelector('[data-aioros-grid]'), td = g.querySelector('tbody tr:nth-child(2) td:nth-child(4)'); return [td.hasAttribute('data-current'), document.activeElement === g, g.querySelectorAll('td[data-current]').length].join(',') }");
        await tab.WaitForFunctionAsync("() => document.body.textContent.includes('Group 1')");
        await tab.WaitForFunctionAsync(Idle);
        var ring = await tab.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('[data-aioros-grid] td[data-current]')).boxShadow");
        var after = await tab.EvaluateAsync<string>("() => [...document.querySelectorAll('[data-aioros-grid]')[0].querySelectorAll('td[data-current]')].map(td => td.parentElement.rowIndex + ':' + td.cellIndex).join()");

        Assert.Equal("true,true,1", marked);
        Assert.Contains("rgb(31, 138, 91) 0px 0px 0px 2px inset", ring, StringComparison.Ordinal);
        Assert.Equal("2:3", after);
        Assert.Equal("2", await tab.EvaluateAsync<string>("() => document.querySelector('[data-aioros-grid] tr[data-aioros-current]').getAttribute('data-aioros-current')"));
    }

    [Fact]
    [Trait("AC", "ITEMS-198")]
    public async Task TheKeyboardMovesADataGridsCurrentCellAsync()
    {
        var model = new GridShelf();
        await using var app = await PageServer.StartServedAsync(fixture, PageServer.Page("/grid", "Gridded", _ => model));
        await using var browser = await LaunchAsync();
        var tab = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 800, Height = 900 } });
        await tab.GotoAsync(PageServer.Address(app) + "/grid");
        const string At = "() => { const g = document.querySelector('[data-aioros-grid]'), td = g.querySelector('td[data-current]'); return (td.parentElement.querySelector('input').value.split(',')[0]) + ',' + (td.cellIndex - 1) + (td.parentElement.querySelector('input').checked ? '' : '!') + (document.activeElement === g ? '' : '?') }";
        await Cell(tab, 0, 0, 0).ClickAsync();
        var seen = new List<string>();
        foreach (var key in new[] { "ArrowRight", "ArrowDown", "ArrowDown", "End", "Control+End", "Home", "Control+Home", "Enter", "ArrowLeft" })
        {
            await tab.Keyboard.PressAsync(key);
            seen.Add(await tab.EvaluateAsync<string>(At));
        }

        await tab.WaitForFunctionAsync(Idle);
        await tab.WaitForFunctionAsync("() => document.body.textContent.includes('Name 1')");
        var settled = await tab.EvaluateAsync<string>(At);

        Assert.Equal(["0,1", "1,1", "2,1", "2,2", "4,2", "4,0", "0,0", "1,0", "1,0"], seen);
        Assert.Equal("1,0", settled);
        Assert.Same(model.Items[1], model.Selected);
    }

    [Fact]
    [Trait("AC", "ITEMS-199")]
    public async Task ADataGridCellIsEditedInPlaceAsync()
    {
        var model = new GridShelf();
        await using var app = await PageServer.StartServedAsync(fixture, PageServer.Page("/grid", "Gridded", _ => model));
        await using var browser = await LaunchAsync();
        var tab = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 800, Height = 900 } });
        var posted = Posted(tab);
        await tab.GotoAsync(PageServer.Address(app) + "/grid");
        const string Editor = "() => { const e = document.querySelector('.aioros-editor, input.aioros-edited, .aioros-edited input'); return e ? e.value + '|' + e.selectionStart + '-' + e.selectionEnd : 'none' }";

        await Cell(tab, 0, 0, 0).ClickAsync();
        await tab.WaitForFunctionAsync(Idle);
        await tab.Keyboard.PressAsync("F2");
        var byF2 = await tab.EvaluateAsync<string>(Editor);
        await tab.Keyboard.TypeAsync("s");
        await tab.Keyboard.PressAsync("Enter");
        await tab.WaitForFunctionAsync("() => document.body.textContent.includes('ended Name;')");
        await tab.WaitForFunctionAsync(Idle);
        await Cell(tab, 0, 0, 1).ClickAsync();
        await tab.WaitForFunctionAsync(Idle);
        await Cell(tab, 0, 0, 1).ClickAsync();
        var byClick = await tab.EvaluateAsync<string>(Editor);
        await tab.Keyboard.TypeAsync("2500");
        await tab.Keyboard.PressAsync("Tab");
        await tab.WaitForFunctionAsync("() => document.body.textContent.includes('2,500')");
        await tab.WaitForFunctionAsync(Idle);
        var afterTab = await tab.EvaluateAsync<string>("() => { const td = document.querySelector('[data-aioros-grid] td[data-current]'); return td.parentElement.rowIndex + ':' + td.cellIndex }");
        await tab.Keyboard.PressAsync("F2");
        await tab.Keyboard.TypeAsync("zzz");
        await tab.Keyboard.PressAsync("Escape");
        var cancelled = await tab.EvaluateAsync<string>(Editor);
        await Cell(tab, 1, 0, 0).ClickAsync();
        await Cell(tab, 1, 0, 0).ClickAsync();
        var readOnly = await tab.EvaluateAsync<string>(Editor);

        Assert.Equal("Pens|4-4", byF2);
        Assert.Equal("1200|0-4", byClick);
        Assert.Equal("Penss", model.Items[0].Name);
        Assert.Equal("2500", model.Items[0].Raw);
        Assert.Equal("ended Name;ended Stock;", model.Log);
        Assert.Equal("2:1", afterTab);
        Assert.Equal("none", cancelled);
        Assert.Equal("none", readOnly);
        Assert.Contains(posted, field => field.EndsWith("=0,0,d,Penss", StringComparison.Ordinal));
        Assert.Contains(posted, field => field.EndsWith("=0,1,r,2500", StringComparison.Ordinal));
        Assert.DoesNotContain(posted, field => field.Contains("zzz", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "ITEMS-338")]
    public async Task ACellsEditorStaysOpenWhenAPostsAnswerArrivesAsync()
    {
        var model = new GridShelf();
        await using var app = await PageServer.StartServedAsync(fixture, PageServer.Page("/grid", "Gridded", _ => model));
        await using var browser = await LaunchAsync();
        var tab = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 800, Height = 900 } });
        var errors = new List<string>();
        tab.PageError += (_, error) => errors.Add(error);
        var posted = Posted(tab);
        await tab.GotoAsync(PageServer.Address(app) + "/grid");
        var held = new TaskCompletionSource<IRoute>(TaskCreationOptions.RunContinuationsAsynchronously);
        await tab.RouteAsync("**/grid", route =>
        {
            if (route.Request.Method == "POST" && !held.Task.IsCompleted)
            {
                held.SetResult(route);
                return Task.CompletedTask;
            }

            return route.ContinueAsync();
        });

        await Cell(tab, 0, 0, 1).ClickAsync();
        var route = await held.Task;
        await Cell(tab, 0, 0, 1).ClickAsync();
        await tab.WaitForFunctionAsync("() => !!document.querySelector('td[data-editing] .aioros-edited, td[data-editing]>.aioros-edited')");
        await route.ContinueAsync();
        await tab.WaitForFunctionAsync(Idle);
        var editor = await tab.EvaluateAsync<string>("() => { const box = document.querySelector('td[data-editing]>.aioros-edited'), input = box && (box.matches('input') ? box : box.querySelector('input')); return input ? input.value + '|' + (document.activeElement === input) : 'none' }");
        await tab.Keyboard.TypeAsync("2500");
        await tab.Keyboard.PressAsync("Enter");
        await tab.WaitForFunctionAsync("() => document.body.textContent.includes('2,500')");

        Assert.Equal("1200|true", editor);
        Assert.Empty(errors);
        Assert.Equal("2500", model.Items[0].Raw);
        Assert.Contains(posted, field => field.EndsWith("=0,1,d,2500", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "ITEMS-306")]
    public async Task ATemplateColumnsCellIsEditedThroughItsEditingTemplateAsync()
    {
        var model = new GridShelf();
        await using var app = await PageServer.StartServedAsync(fixture, PageServer.Page("/grid", "Gridded", _ => model));
        await using var browser = await LaunchAsync();
        var tab = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 800, Height = 900 } });
        var posted = Posted(tab);
        await tab.GotoAsync(PageServer.Address(app) + "/grid");
        var templates = await tab.EvaluateAsync<string>("() => [...document.querySelectorAll('[data-aioros-grid]>template')].map(t => t.dataset.aiorosEditor + ':' + !!t.content.querySelector('input')).join(',')");

        await Cell(tab, 0, 0, 1).ClickAsync();
        await tab.WaitForFunctionAsync(Idle);
        await Cell(tab, 0, 0, 1).ClickAsync();
        var editor = await tab.EvaluateAsync<string>("""
            () => {
              const box = document.querySelector('td[data-editing]>.aioros-edited'), input = box.matches('input') ? box : box.querySelector('input'), td = box.parentElement;
              const [b, c, s] = [box.getBoundingClientRect(), td.getBoundingClientRect(), getComputedStyle(box)];
              return [input.value, input.selectionStart + '-' + input.selectionEnd, s.fontSize, s.padding, input.hasAttribute('name') || input.hasAttribute('data-change'), Math.abs(b.width - c.width) < 1 && Math.abs(b.height - c.height) < 1].join('|');
            }
            """);
        await tab.Keyboard.TypeAsync("2500");
        await tab.Keyboard.PressAsync("Enter");
        await tab.WaitForFunctionAsync("() => document.body.textContent.includes('2,500')");

        var planned = await fixture.PlansLikeAvaloniaAsync("""
            <DataGrid Name="Sheet" ItemsSource="{Binding Rows}" AutoGenerateColumns="False" Width="400">
              <DataGrid.Columns>
                <DataGridTemplateColumn Header="A" Width="200" x:DataType="m:GridLine">
                  <DataGridTemplateColumn.CellTemplate><DataTemplate x:DataType="m:GridLine"><TextBlock Text="{Binding Cells[0].Raw}" /></DataTemplate></DataGridTemplateColumn.CellTemplate>
                  <DataGridTemplateColumn.CellEditingTemplate><DataTemplate x:DataType="m:GridLine"><TextBox Text="{Binding Cells[0].Raw}" Watermark="{Binding $parent[DataGrid].Name}" /></DataTemplate></DataGridTemplateColumn.CellEditingTemplate>
                </DataGridTemplateColumn>
              </DataGrid.Columns>
            </DataGrid>
            """, new GridSheet());

        Assert.Equal("1:true", templates);
        Assert.Contains("<template data-aioros-editor=\"0\">", EngineFixture.Body(planned, new GridSheet()), StringComparison.Ordinal);
        Assert.Equal("1200|0-4|12.5px|3px 7px|false|true", editor);
        Assert.Equal("2500", model.Items[0].Raw);
        Assert.Contains(posted, field => field.EndsWith("=0,1,d,2500", StringComparison.Ordinal));
        Assert.DoesNotContain(posted, field => field.EndsWith("=2500", StringComparison.Ordinal) && !field.Contains(",d,", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "ITEMS-207")]
    public async Task ADataGridFollowsTheRowItsCodeScrollsIntoViewAsync()
    {
        var model = new GridShelf();
        await using var app = await PageServer.StartServedAsync(fixture, PageServer.Page("/grid", "Gridded", _ => model));
        await using var browser = await LaunchAsync();
        var tab = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 800, Height = 1200 } });
        await tab.GotoAsync(PageServer.Address(app) + "/grid");

        await tab.GetByText("Jump", new() { Exact = true }).ClickAsync();
        await tab.WaitForFunctionAsync("() => document.querySelectorAll('[data-aioros-grid]')[2].querySelector('td[data-current]')");
        await tab.WaitForFunctionAsync(Idle);
        var shown = await tab.EvaluateAsync<string>("""
            () => {
              const g = document.querySelectorAll('[data-aioros-grid]')[2], td = g.querySelector('td[data-current]'), box = g.getBoundingClientRect(), cell = td.getBoundingClientRect()
              return [td.parentElement.querySelector('input').value, td.cellIndex, td.parentElement.getAttribute('aria-selected'), g.hasAttribute('data-aioros-top'), g.scrollTop > 0, cell.top >= box.top && cell.bottom <= box.bottom].join(',')
            }
            """);

        Assert.Equal("45,2,true,true,true,true", shown);
    }

    [Fact]
    [Trait("AC", "ITEMS-206")]
    public async Task AContextMenuADataGridRowsStyleGivesItOpensOnTheRowAsync()
    {
        var model = new GridShelf();
        await using var app = await PageServer.StartServedAsync(fixture, PageServer.Page("/grid", "Gridded", _ => model));
        await using var browser = await LaunchAsync();
        var tab = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 800, Height = 900 } });
        await tab.GotoAsync(PageServer.Address(app) + "/grid");
        var marks = await tab.EvaluateAsync<string>("() => { const r = document.querySelector('[data-aioros-grid] tbody tr:nth-child(2)'); const cells = [...r.cells].slice(1).filter(td => !td.hasAttribute('data-fill')); return cells.map(td => td.getAttribute('data-aioros-context') === cells[0].getAttribute('data-aioros-context')).join() + ',' + !!cells[cells.length - 1].querySelector('[popover]') }");

        await Cell(tab, 0, 1, 0).ClickAsync(new() { Button = MouseButton.Right });
        await tab.Locator("[popover]:popover-open").GetByText("Remove").ClickAsync();
        await tab.WaitForFunctionAsync("() => document.body.textContent.includes('removed Ink')");

        Assert.Equal("true,true,true,true", marks);
        Assert.Equal("removed Ink;", model.Log);
    }

    [Fact]
    [Trait("AC", "OVERLAY-24")]
    public async Task ARightClickSelectsTheDataGridRowUnderItAsync()
    {
        var model = new GridShelf();
        await using var app = await PageServer.StartServedAsync(fixture, PageServer.Page("/grid", "Gridded", _ => model));
        await using var browser = await LaunchAsync();
        var tab = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 800, Height = 900 } });
        await tab.GotoAsync(PageServer.Address(app) + "/grid");

        var posted = tab.WaitForResponseAsync(response => response.Request.Method == "POST");
        await Cell(tab, 0, 2, 0).ClickAsync(new() { Button = MouseButton.Right });
        await posted.WaitAsync(TestContext.Current.CancellationToken);
        await tab.WaitForFunctionAsync("() => !document.querySelector('form').hasAttribute('aria-busy')");
        var open = await tab.Locator("[popover]:popover-open").CountAsync();

        Assert.Same(model.Items[2], model.Selected);
        Assert.Equal(1, open);
    }

    [Fact]
    [Trait("AC", "ITEMS-200")]
    public async Task ADataGridsPostedEditIsCommittedAsTheDesktopCommitsItAsync()
    {
        const string Body = """
            <DataGrid ItemsSource="{Binding Items}" SelectedItem="{Binding Selected}" Height="300" AutoGenerateColumns="False">
              <DataGrid.Columns>
                <DataGridTextColumn Header="Name" Binding="{Binding Name}" Width="*" x:DataType="m:GridItem" />
                <DataGridTextColumn Header="Group" Binding="{Binding Group}" IsReadOnly="True" Width="100" x:DataType="m:GridItem" />
              </DataGrid.Columns>
            </DataGrid>
            """;
        var model = new GridShelf();
        var html = await fixture.HtmlAsync(Body, model);
        var field = Regex.Match(html, "<td hidden><input [^>]*name=\"(f\\d+)\"").Groups[1].Value;

        await fixture.PostAsync(Body, model, (field, "1,0,d,Brushes"));
        var afterEnter = (model.Items[1].Name, model.Selected);
        await fixture.PostAsync(Body, model, (field, "3,0,r,Glue"));
        var afterTab = (model.Items[3].Name, model.Selected);
        await fixture.PostAsync(Body, model, (field, "9,0,d,x"));

        Assert.Equal(("Brushes", model.Items[2]), afterEnter);
        Assert.Equal(("Glue", model.Items[4]), afterTab);
        Assert.Same(model.Items[4], model.Selected);
        Assert.DoesNotContain(model.Items, item => item.Name == "x");
    }

    [Fact]
    [Trait("AC", "ITEMS-196")]
    public async Task ASelectedAndAHoveredDataGridRowLookAsAvaloniaDrawsThemAsync()
    {
        const string Body = """
            <Border Width="360" Height="180" Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top">
              <DataGrid ItemsSource="{Binding Items}" SelectedItem="{Binding Selected}" IsReadOnly="True" AutoGenerateColumns="False" CanUserSortColumns="False">
                <DataGrid.Columns>
                  <DataGridTextColumn Header="Name" Binding="{Binding Name}" Width="*" x:DataType="m:GridItem" />
                  <DataGridTextColumn Header="Group" Binding="{Binding Group}" Width="100" x:DataType="m:GridItem" />
                </DataGrid.Columns>
              </DataGrid>
            </Border>
            """;
        var model = new GridShelf();
        model.Selected = model.Items[1];
        var page = await fixture.CompileAsync(Body, model);
        var html = EngineFixture.Body(page, model);
        var desktop = await fixture.CaptureAsync(Body, model, 400, 220);
        var web = await BrowserLayout.ScreenshotAsync(page, html, 400, 220);
        await using var browser = await LaunchAsync();
        var tab = await BrowserLayout.ShowAsync(browser.Browser, page, html, new() { ViewportSize = new() { Width = 400, Height = 220 } });
        var plain = await tab.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('tbody tr:nth-child(3)')).backgroundImage");
        await tab.HoverAsync("tbody tr:nth-child(3) td:nth-child(2)");
        var hovered = await tab.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('tbody tr:nth-child(3)')).backgroundImage");
        var selected = await tab.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('tbody tr:nth-child(2)')).backgroundImage");

        Assert.Equal("none", plain);
        Assert.StartsWith("linear-gradient", hovered, StringComparison.Ordinal);
        Assert.StartsWith("linear-gradient", selected, StringComparison.Ordinal);
        Assert.NotEqual(hovered, selected);
        Assert.InRange(Pixels.Differing(desktop, web, 400, 220), 0, 0.03);
    }

    [Fact]
    [Trait("AC", "ITEMS-201")]
    public async Task AGroupedDataGridWritesItsGroupsHeadersWhichFoldTheirRowsAsync()
    {
        const string Body = """
            <Border Width="360" Height="260" Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top">
              <DataGrid ItemsSource="{Binding Grouped}" IsReadOnly="True" AutoGenerateColumns="False" CanUserSortColumns="False">
                <DataGrid.Columns>
                  <DataGridTextColumn Header="Name" Binding="{Binding Name}" Width="*" x:DataType="m:GridItem" />
                </DataGrid.Columns>
              </DataGrid>
            </Border>
            """;
        var model = new GridShelf();
        var page = await fixture.CompileAsync(Body, model);
        var html = EngineFixture.Body(page, model);
        var desktop = await fixture.CaptureAsync(Body, model, 400, 300);
        var web = await BrowserLayout.ScreenshotAsync(page, html, 400, 300);
        await using var browser = await LaunchAsync();
        var tab = await BrowserLayout.ShowAsync(browser.Browser, page, html, new() { ViewportSize = new() { Width = 400, Height = 300 } });
        const string Shown = "() => [...document.querySelectorAll('tbody tr:not([data-aioros-group])')].filter(r => r.getClientRects().length).map(r => r.cells[1].textContent).join()";
        var all = await tab.EvaluateAsync<string>(Shown);
        await tab.Locator("tr[data-aioros-group] label").First.ClickAsync();
        var folded = await tab.EvaluateAsync<string>(Shown);
        await tab.Locator("tr[data-aioros-group] label").First.ClickAsync();
        var unfolded = await tab.EvaluateAsync<string>(Shown);

        Assert.True(page.Reusable, page.Failure);
        Assert.Equal(2, Regex.Count(html, "<tbody class=\"dgb\"><tr class=\"dgh\" data-aioros-group"));
        Assert.Matches("<th colspan=\"2\"><input type=\"radio\" hidden value=\"-1\" data-aioros-head><label><input type=\"checkbox\" checked hidden data-aioros-fold aria-label=\"Desk\"></label><span>Desk</span>", html);
        Assert.Equal("Pens,Ink,Clips,Paper,Glue", all);
        Assert.Equal("Paper,Glue", folded);
        Assert.Equal(all, unfolded);
        Assert.InRange(Pixels.Differing(desktop, web, 400, 300), 0, 0.03);
    }

    [Fact]
    [Trait("AC", "ITEMS-202")]
    public async Task ADataGridWritesItsRowsDetailsAsync()
    {
        static string Body(string mode) => $$"""
            <DataGrid ItemsSource="{Binding Items}" SelectedItem="{Binding Selected}" IsReadOnly="True" AutoGenerateColumns="False" RowDetailsVisibilityMode="{{mode}}" Width="360" Height="400" HorizontalAlignment="Left" VerticalAlignment="Top">
              <DataGrid.Columns>
                <DataGridTextColumn Header="Name" Binding="{Binding Name}" Width="*" x:DataType="m:GridItem" />
              </DataGrid.Columns>
              <DataGrid.RowDetailsTemplate>
                <DataTemplate x:DataType="m:GridItem"><TextBlock Text="{Binding Raw, StringFormat='About {0}'}" Margin="8" /></DataTemplate>
              </DataGrid.RowDetailsTemplate>
            </DataGrid>
            """;
        var model = new GridShelf();
        model.Selected = model.Items[1];
        var selected = await fixture.CompileAsync(Body("VisibleWhenSelected"), model);
        var always = await fixture.CompileAsync(Body("Visible"), model);
        var selectedHtml = EngineFixture.Body(selected, model);
        await using var browser = await LaunchAsync();
        const string Shown = "() => [...document.querySelectorAll('tr[data-aioros-detail]')].filter(r => r.getClientRects().length).map(r => r.textContent.trim()).join()";
        var tab = await BrowserLayout.ShowAsync(browser.Browser, selected, selectedHtml, new() { ViewportSize = new() { Width = 400, Height = 440 } });
        await tab.AddScriptTagAsync(new() { Content = System.Text.Encoding.UTF8.GetString(Aioros.Targets.Ssr.Documents.GridScript.Bytes.Span), Type = "module" });
        await tab.WaitForFunctionAsync("() => document.querySelector('[data-aioros-grid] td[data-current]')");
        var whenSelected = await tab.EvaluateAsync<string>(Shown);
        await tab.Locator("tbody tr[class]:not([data-aioros-detail])").First.Locator("td").Nth(1).ClickAsync();
        var afterClick = await tab.EvaluateAsync<string>(Shown);
        var other = await BrowserLayout.ShowAsync(browser.Browser, always, EngineFixture.Body(always, model), new() { ViewportSize = new() { Width = 400, Height = 440 } });
        var everyRow = await other.EvaluateAsync<string>(Shown);
        await other.AddScriptTagAsync(new() { Content = System.Text.Encoding.UTF8.GetString(Aioros.Targets.Ssr.Documents.SortScript.Bytes.Span), Type = "module" });
        await other.WaitForFunctionAsync("() => document.querySelector('th[aria-sort]') === null");
        await other.ClickAsync("thead th:nth-child(1)");
        await other.WaitForFunctionAsync("() => document.querySelector('th[aria-sort=ascending]')");
        var sorted = await other.EvaluateAsync<string>("() => [...document.querySelectorAll('tbody tr')].map(r => r.hasAttribute('data-aioros-detail') ? r.textContent.trim() : r.cells[1].textContent).join()");

        Assert.Equal(5, Regex.Count(selectedHtml, "data-aioros-detail><td colspan=\"1\" style=\"padding:8px 0 8px\">"));
        Assert.Equal("About 3", whenSelected);
        Assert.Equal("About 1200", afterClick);
        Assert.Equal("About 1200,About 3,About 500,About 12,About 7", everyRow);
        Assert.Equal("Clips,About 12,Glue,About 7,Ink,About 3,Paper,About 500,Pens,About 1200", sorted);
    }

    [Fact]
    [Trait("AC", "ITEMS-203")]
    public async Task ADataGridsFrozenColumnsStayAtTheLeftAsItScrollsSidewaysAsync()
    {
        const string Body = """
            <DataGrid ItemsSource="{Binding Many}" IsReadOnly="True" AutoGenerateColumns="False" FrozenColumnCount="1" Width="300" Height="300" HorizontalAlignment="Left" VerticalAlignment="Top">
              <DataGrid.Columns>
                <DataGridTextColumn Header="Name" Binding="{Binding Name}" Width="150" x:DataType="m:GridItem" />
                <DataGridTextColumn Header="Raw" Binding="{Binding Raw}" Width="150" x:DataType="m:GridItem" />
                <DataGridTextColumn Header="Shown" Binding="{Binding Shown}" Width="150" x:DataType="m:GridItem" />
                <DataGridTextColumn Header="Group" Binding="{Binding Group}" Width="150" x:DataType="m:GridItem" />
              </DataGrid.Columns>
            </DataGrid>
            """;
        var model = new GridShelf();
        var page = await fixture.CompileAsync(Body, model);
        var moved = await BrowserLayout.EvaluateAsync(page, EngineFixture.Body(page, model), 400, 400, """
            () => {
              const g = document.querySelector('[data-aioros-grid]'), at = s => { const b = g.querySelector(s).getBoundingClientRect(); return Math.round(b.left) + ':' + Math.round(b.top) }
              const before = [at('thead th:nth-child(1)'), at('tbody tr:nth-child(1) td:nth-child(2)'), at('thead th:nth-child(2)')]
              g.scrollLeft = 200; g.scrollTop = 200
              const after = [at('thead th:nth-child(1)'), at('thead th:nth-child(2)'), at('tbody tr:nth-child(10) td:nth-child(2)'), at('tbody tr:nth-child(10) td:nth-child(3)')]
              const fill = getComputedStyle(g.querySelector('tbody tr:nth-child(10) td:nth-child(2)')).backgroundColor
              const head = getComputedStyle(g.querySelector('thead th:nth-child(1)')).backgroundColor
              return before.join() + '|' + after.join() + '|' + fill + '|' + head
            }
            """);
        var parts = moved.Split('|');
        var before = parts[0].Split(',');
        var after = parts[1].Split(',');

        Assert.Equal(before[0], after[0]);
        Assert.Equal(before[1].Split(':')[0], after[2].Split(':')[0]);
        Assert.Equal(before[0].Split(':')[1], after[1].Split(':')[1]);
        Assert.Equal(int.Parse(before[2].Split(':')[0], System.Globalization.CultureInfo.InvariantCulture) - 200, int.Parse(after[1].Split(':')[0], System.Globalization.CultureInfo.InvariantCulture));
        Assert.DoesNotContain("rgba(0, 0, 0, 0)", parts[2], StringComparison.Ordinal);
        Assert.DoesNotContain("rgba(0, 0, 0, 0)", parts[3], StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ITEMS-204")]
    public async Task ADataGridsRowHeightVerticalLinesAndHeaderAlignmentAreWrittenAsync()
    {
        const string Body = """
            <Border Width="360" Height="180" Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top">
              <Border.Styles>
                <Style Selector="DataGridColumnHeader"><Setter Property="HorizontalContentAlignment" Value="Center" /></Style>
              </Border.Styles>
              <DataGrid ItemsSource="{Binding Items}" IsReadOnly="True" AutoGenerateColumns="False" CanUserSortColumns="False" RowHeight="28" GridLinesVisibility="All" HorizontalGridLinesBrush="#C0C4CC" VerticalGridLinesBrush="#C0C4CC">
                <DataGrid.Columns>
                  <DataGridTextColumn Header="Name" Binding="{Binding Name}" Width="120" x:DataType="m:GridItem" />
                  <DataGridTextColumn Header="Group" Binding="{Binding Group}" Width="120" x:DataType="m:GridItem" />
                </DataGrid.Columns>
              </DataGrid>
            </Border>
            """;
        var model = new GridShelf();
        var page = await fixture.CompileAsync(Body, model);
        var html = EngineFixture.Body(page, model);
        var desktop = await fixture.CaptureAsync(Body, model, 400, 220);
        var web = await BrowserLayout.ScreenshotAsync(page, html, 400, 220);
        var laid = await BrowserLayout.EvaluateAsync(page, html, 400, 220, """
            () => {
              const r = document.querySelector('tbody tr'), th = document.querySelector('thead th')
              return [r.nextElementSibling.getBoundingClientRect().top - r.getBoundingClientRect().top, getComputedStyle(r.cells[1]).boxShadow, getComputedStyle(th).textAlign].join('|')
            }
            """);

        Assert.Equal("29|rgb(192, 196, 204) -1px 0px 0px 0px inset, rgb(192, 196, 204) 0px -1px 0px 0px inset|center", laid);
        Assert.InRange(Pixels.Differing(desktop, web, 400, 220), 0, 0.03);
    }

    [Fact]
    [Trait("AC", "ITEMS-205")]
    public async Task ADataGridsTemplateCellFillsTheRowsHeightAndHoldsItsHiddenPartsPlaceAsync()
    {
        const string Body = """
            <Border Width="360" Height="220" Margin="10" HorizontalAlignment="Left" VerticalAlignment="Top">
              <DataGrid ItemsSource="{Binding Items}" IsReadOnly="True" AutoGenerateColumns="False" CanUserSortColumns="False">
                <DataGrid.Columns>
                  <DataGridTemplateColumn Header="Name" Width="160">
                    <DataGridTemplateColumn.CellTemplate>
                      <DataTemplate x:DataType="m:GridItem">
                        <StackPanel Orientation="Horizontal" VerticalAlignment="Center" Spacing="4">
                          <Path Data="M0,0 L10,0 L10,10 Z" Fill="Black" Width="10" Height="10" IsVisible="{Binding Noted}" />
                          <TextBlock Text="{Binding Name}" />
                        </StackPanel>
                      </DataTemplate>
                    </DataGridTemplateColumn.CellTemplate>
                  </DataGridTemplateColumn>
                  <DataGridTemplateColumn Header="Group" Width="*">
                    <DataGridTemplateColumn.CellTemplate>
                      <DataTemplate x:DataType="m:GridItem"><Border Background="#DDE6F0"><TextBlock Text="{Binding Group}" VerticalAlignment="Center" /></Border></DataTemplate>
                    </DataGridTemplateColumn.CellTemplate>
                  </DataGridTemplateColumn>
                </DataGrid.Columns>
              </DataGrid>
            </Border>
            """;
        var model = new GridShelf();
        var page = await fixture.CompileAsync(Body, model);
        var html = EngineFixture.Body(page, model);
        var desktop = await fixture.CaptureAsync(Body, model, 400, 260);
        var web = await BrowserLayout.ScreenshotAsync(page, html, 400, 260);
        var laid = await BrowserLayout.EvaluateAsync(page, html, 400, 260, """
            () => {
              const rows = [...document.querySelectorAll('tbody tr')], text = r => { const range = document.createRange(); range.selectNodeContents([...r.cells[1].querySelectorAll('*')].find(e => e.textContent === r.cells[1].textContent.trim() && !e.children.length)); return Math.round(range.getBoundingClientRect().left - r.cells[1].getBoundingClientRect().left) }
              const fill = r => { const b = r.cells[2].querySelector('div.c>div').getBoundingClientRect(); return Math.round(b.height) + '/' + Math.round(r.cells[2].getBoundingClientRect().height) }
              return [text(rows[0]), text(rows[1]), fill(rows[1])].join(',')
            }
            """);
        var parts = laid.Split(',');

        Assert.True(int.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture) > int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(parts[2].Split('/')[1], parts[2].Split('/')[0]);
        Assert.InRange(Pixels.Differing(desktop, web, 400, 260), 0, 0.03);
    }

    private static ILocator Cell(IPage tab, int grid, int row, int column) =>
        tab.Locator("[data-aioros-grid]").Nth(grid).Locator("tbody tr[class]").Nth(row).Locator("td").Nth(column + 1);

    private static List<string> Posted(IPage tab)
    {
        var posted = new List<string>();
        tab.Request += (_, request) =>
        {
            if (request.Method == "POST")
            {
                posted.AddRange(WebUtility.UrlDecode(request.PostData ?? string.Empty).Split('&').Where(static field => Regex.IsMatch(field, "^f\\d+=\\d+,")));
            }
        };
        return posted;
    }

    internal static async Task<BrowserSession> LaunchAsync()
    {
        var playwright = await Playwright.CreateAsync();
        var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        return new BrowserSession(playwright, browser);
    }

    internal sealed class BrowserSession(IPlaywright playwright, IBrowser browser) : IAsyncDisposable
    {
        public IBrowser Browser => browser;

        public Task<IPage> NewPageAsync(BrowserNewPageOptions options) => browser.NewPageAsync(options);

        public async ValueTask DisposeAsync()
        {
            await browser.DisposeAsync();
            playwright.Dispose();
        }
    }
}
