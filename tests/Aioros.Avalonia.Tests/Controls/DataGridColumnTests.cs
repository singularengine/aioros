using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class DataGridColumnTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ITEMS-394")]
    public async Task ADataGridsAutomaticColumnsAreMeasuredByTheBrowserNotThePlanAsync()
    {
        const string Body = """
            <DataGrid ItemsSource="{Binding Rows}" AutoGenerateColumns="False" IsReadOnly="True">
              <DataGrid.Columns>
                <DataGridTextColumn Header="Name" Binding="{Binding Name}" x:DataType="m:ConformanceRow" />
                <DataGridTextColumn Header="A header longer than its cells" Binding="{Binding Name}" Width="SizeToCells" x:DataType="m:ConformanceRow" />
                <DataGridTextColumn Header="N" Binding="{Binding Name}" Width="SizeToHeader" x:DataType="m:ConformanceRow" />
                <DataGridTextColumn Header="Fixed" Binding="{Binding Amount}" Width="60" x:DataType="m:ConformanceRow" />
                <DataGridTextColumn Header="Star" Binding="{Binding Amount}" Width="*" x:DataType="m:ConformanceRow" />
              </DataGrid.Columns>
            </DataGrid>
            """;

        var page = await fixture.PlansLikeAvaloniaAsync(Body, new ConformanceLedger(), ConformanceLedger.Lengthy);

        Assert.Contains("{display:grid;grid-template-columns:max-content max-content max-content 60px minmax(20px,1fr)}", page.Css, StringComparison.Ordinal);
        Assert.Contains(" thead th:nth-child(2){width:0;min-width:max(100%,20px);padding-left:min(12px,100%);", page.Css, StringComparison.Ordinal);
        Assert.Contains(" tbody>tr>td:nth-child(4){width:0;min-width:max(100%,20px)}", page.Css, StringComparison.Ordinal);
        Assert.Equal(Table(EngineFixture.Body(page, new ConformanceLedger())), Table(EngineFixture.Body(page, ConformanceLedger.Lengthy)));
    }

    private static string Table(string body) => Regex.Match(body, "<table role=\"grid\" class=\"([^\"]+)\"").Groups[1].Value;
}
