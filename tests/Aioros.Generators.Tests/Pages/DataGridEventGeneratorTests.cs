using System.Globalization;

namespace Aioros.Generators.Tests.Pages;

public sealed class DataGridEventGeneratorTests
{
    private const string Grid = """
        namespace Avalonia.Controls
        {
            public class DataGridCellEditEndedEventArgs : System.EventArgs { }
            public class DataGridPreparingCellForEditEventArgs : System.EventArgs { }
            public class DataGridColumnEventArgs : System.EventArgs { }
            public class DataGrid : Control
            {
                public event System.EventHandler<System.EventArgs>? CurrentCellChanged;
                public event System.EventHandler<DataGridPreparingCellForEditEventArgs>? PreparingCellForEdit;
                public event System.EventHandler<DataGridCellEditEndedEventArgs>? CellEditEnded;
                public event System.EventHandler<DataGridColumnEventArgs>? Sorting;
                public void ScrollIntoView(object? item, object? column) { }
            }
            public class StackPanel : Control { }
        }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-530")]
    public void ADataGridsCurrentCellAndEditingHandlersAreNamedAndItsSortingHandlersAreReported()
    {
        var result = new GeneratorHarness()
            .Source(WebEventGeneratorTests.Avalonia)
            .Source(Grid)
            .Source("""
                using Avalonia.Controls;

                namespace App.Pages;

                public partial class HomePage : UserControl
                {
                    private readonly DataGrid Sheet = new();

                    public HomePage() => Sheet.Sorting += (_, _) => { };

                    private void OnCurrent(object? sender, System.EventArgs e) { }

                    private void OnPreparing(object? sender, DataGridPreparingCellForEditEventArgs e) { }

                    private void OnEnded(object? sender, DataGridCellEditEndedEventArgs e) { }
                }
                """, "Pages/Page.axaml.cs")
            .Xaml("Pages/Page.axaml", """
                <StackPanel>
                  <DataGrid Name="Sheet" CurrentCellChanged="OnCurrent" PreparingCellForEdit="OnPreparing" CellEditEnded="OnEnded" />
                </StackPanel>
                """, extra: " x:Class=\"App.Pages.HomePage\"")
            .Run();
        var generated = result.Sources.Single(source => source.Contains("class AiorosHandlers", StringComparison.Ordinal));
        var sites = generated.Split('\n').Select(static line => line.Trim()).Where(static line => line.StartsWith("new(typeof(", StringComparison.Ordinal)).Distinct().ToList();
        var warnings = result.Diagnostics.Where(static diagnostic => diagnostic.Id is "AIOROS066" or "AIOROS067").Select(static diagnostic => diagnostic.GetMessage(CultureInfo.InvariantCulture)).ToList();

        Assert.Equal(["new(typeof(global::App.Pages.HomePage), 'C') { File = @\"/app/Pages/Page.axaml\", Line = 4, Column = 4 },"], sites);
        var sorting = Assert.Single(warnings);
        Assert.Contains("'Sorting'", sorting, StringComparison.Ordinal);
        Assert.Contains("the browser sorts a data grid's rows by its headers", sorting, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "GENERATOR-531")]
    public void ADataGridsScrollIntoViewIsFollowedAndItsFocusIsStillReported()
    {
        var result = new GeneratorHarness()
            .Source(WebEventGeneratorTests.Avalonia)
            .Source(Grid)
            .Source("""
                using Avalonia.Controls;

                namespace App.Pages;

                public partial class HomePage : UserControl
                {
                    private readonly DataGrid Sheet = new();

                    public HomePage()
                    {
                        Tapped += (_, _) => Sheet.ScrollIntoView(null, null);
                        Tapped += (_, _) => Sheet.Focus();
                    }
                }
                """, "Pages/Page.axaml.cs")
            .Xaml("Pages/Page.axaml", """
                <StackPanel>
                  <DataGrid Name="Sheet" />
                </StackPanel>
                """, extra: " x:Class=\"App.Pages.HomePage\"")
            .Run();
        var warnings = result.Diagnostics.Where(static diagnostic => diagnostic.Id == "AIOROS069").Select(static diagnostic => diagnostic.GetMessage(CultureInfo.InvariantCulture)).ToList();

        Assert.StartsWith("'Sheet.Focus()' does not run in the browser", Assert.Single(warnings), StringComparison.Ordinal);
    }
}
