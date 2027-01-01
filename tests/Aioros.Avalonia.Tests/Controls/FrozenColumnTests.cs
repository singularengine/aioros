using System.Globalization;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>A data grid's frozen columns held where the browser lays out the columns before them, whatever rows the page's plan was compiled with.</summary>
public sealed class FrozenColumnTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ITEMS-398")]
    public async Task AFrozenColumnAfterAColumnSizedByItsContentStaysAtThatColumnsWidthAsync()
    {
        const string Body = """
            <DataGrid ItemsSource="{Binding Items}" IsReadOnly="True" AutoGenerateColumns="False" FrozenColumnCount="2" Width="300" Height="200" HorizontalAlignment="Left" VerticalAlignment="Top">
              <DataGrid.Columns>
                <DataGridTextColumn Header="Name" Binding="{Binding Name}" x:DataType="m:GridItem" />
                <DataGridTextColumn Header="Raw" Binding="{Binding Raw}" Width="100" x:DataType="m:GridItem" />
                <DataGridTextColumn Header="Shown" Binding="{Binding Shown}" Width="150" x:DataType="m:GridItem" />
                <DataGridTextColumn Header="Group" Binding="{Binding Group}" Width="150" x:DataType="m:GridItem" />
              </DataGrid.Columns>
            </DataGrid>
            """;
        var page = await fixture.CompileAsync(Body, new GridShelf());
        var longer = new GridShelf();
        longer.Items.Add(new GridItem("A name far longer than the plan's", "1", "Desk"));
        await using var browser = await DataGridTests.LaunchAsync();
        var tab = await BrowserLayout.ShowAsync(browser.Browser, page, EngineFixture.Body(page, longer), new() { ViewportSize = new() { Width = 400, Height = 300 } });
        await tab.AddScriptTagAsync(new() { Content = System.Text.Encoding.UTF8.GetString(Aioros.Targets.Ssr.Documents.GridScript.Bytes.Span), Type = "module" });
        await tab.WaitForFunctionAsync("() => [...document.head.querySelectorAll('style')].some(s => s.textContent.includes('td[data-editing]'))", null, new() { PollingInterval = 20 });
        var held = await tab.EvaluateAsync<string>("""
            () => {
              const g = document.querySelector('[data-aioros-grid]'), x = s => Math.round(g.querySelector(s).getBoundingClientRect().left - g.getBoundingClientRect().left)
              const name = Math.round(g.querySelector('thead th:nth-child(1)').getBoundingClientRect().width)
              g.scrollLeft = 120
              return [name, x('thead th:nth-child(2)'), x('tbody tr:nth-child(6) td:nth-child(3)')].join()
            }
            """);
        var values = held.Split(',').Select(value => int.Parse(value, CultureInfo.InvariantCulture)).ToArray();

        Assert.True(values[0] > 150, held);
        Assert.InRange(values[1], values[0] - 1, values[0] + 1);
        Assert.InRange(values[2], values[0] - 1, values[0] + 1);
    }
}
