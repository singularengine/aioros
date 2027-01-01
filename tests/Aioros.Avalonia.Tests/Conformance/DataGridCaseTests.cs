using Aioros.Avalonia.Tests.Hosting;

namespace Aioros.Avalonia.Tests.Conformance;

/// <summary>Data grids compared with Avalonia's render: the widths their columns' lengths give them, and their box bound to the model.</summary>
public sealed class DataGridCaseTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ITEMS-393")]
    public Task ADataGridsColumnsTakeTheWidthsTheirLengthsGiveThemAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"DataGrid","parent":"grid","width":1600}""",
            """{"control":"DataGrid","parent":"stack-h","width":1600}""",
            """{"control":"DataGrid","parent":"wrap","width":1600}""",
            """{"control":"DataGrid","parent":"canvas","width":1600}""",
            """{"control":"DataGrid","parent":"dock","width":1600,"sets":["HorizontalAlignment=Left"]}""",
            """{"control":"DataGrid","parent":"border","width":390}""",
            """{"control":"DataGrid","parent":"stack-v","width":390,"sets":["Width=150","HorizontalAlignment=Right"]}""",
            """{"control":"DataGrid","parent":"grid","width":1600,"xaml":"<DataGrid{a} ItemsSource=\"{Binding Rows}\" AutoGenerateColumns=\"False\"><DataGrid.Columns><DataGridTextColumn Header=\"Name\" Binding=\"{Binding Name}\" Width=\"SizeToHeader\" /><DataGridTextColumn Header=\"The amount of money\" Binding=\"{Binding Amount}\" Width=\"SizeToCells\" /></DataGrid.Columns></DataGrid>"}""",
            """{"control":"DataGrid","parent":"grid","width":1600,"xaml":"<DataGrid{a} ItemsSource=\"{Binding Rows}\" AutoGenerateColumns=\"False\"><DataGrid.Columns><DataGridTextColumn Header=\"N\" Binding=\"{Binding Name}\" Width=\"SizeToHeader\" /><DataGridTextColumn Header=\"Amount\" Binding=\"{Binding Amount}\" /></DataGrid.Columns></DataGrid>"}""",
            """{"control":"DataGrid","parent":"grid","width":1600,"xaml":"<DataGrid{a} ItemsSource=\"{Binding Rows}\" AutoGenerateColumns=\"False\"><DataGrid.Columns><DataGridTextColumn Header=\"Name\" Binding=\"{Binding Name}\" MinWidth=\"120\" /><DataGridTextColumn Header=\"Amount\" Binding=\"{Binding Amount}\" MaxWidth=\"50\" /></DataGrid.Columns></DataGrid>"}""",
            """{"control":"DataGrid","parent":"grid","width":1600,"xaml":"<DataGrid{a} ItemsSource=\"{Binding Rows}\" AutoGenerateColumns=\"False\"><DataGrid.Columns><DataGridTextColumn Header=\"Name\" Binding=\"{Binding Name}\" Width=\"60\" /><DataGridTextColumn Header=\"Amount\" Binding=\"{Binding Amount}\" /><DataGridTextColumn Header=\"One\" Binding=\"{Binding Name}\" Width=\"*\" /><DataGridTextColumn Header=\"Two\" Binding=\"{Binding Amount}\" Width=\"2*\" /></DataGrid.Columns></DataGrid>"}""",
            """{"control":"DataGrid","parent":"grid","width":390,"xaml":"<DataGrid{a} ItemsSource=\"{Binding Rows}\" AutoGenerateColumns=\"False\" FrozenColumnCount=\"1\"><DataGrid.Columns><DataGridTextColumn Header=\"Name\" Binding=\"{Binding Name}\" /><DataGridTextColumn Header=\"Amount\" Binding=\"{Binding Amount}\" /><DataGridTextColumn Header=\"Again\" Binding=\"{Binding Name}\" Width=\"300\" /></DataGrid.Columns></DataGrid>"}""",
            """{"control":"DataGrid","parent":"grid","width":1600,"xaml":"<DataGrid{a} ItemsSource=\"{Binding Rows}\" AutoGenerateColumns=\"False\" FlowDirection=\"RightToLeft\"><DataGrid.Columns><DataGridTextColumn Header=\"Name\" Binding=\"{Binding Name}\" /><DataGridTextColumn Header=\"Amount\" Binding=\"{Binding Amount}\" /></DataGrid.Columns></DataGrid>"}""",
        ]);

    [Fact]
    [Trait("AC", "ITEMS-395")]
    public Task ADataGridsBoxValuesBoundToTheModelHoldItsBoxAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"DataGrid","parent":"grid","width":390,"source":"bound","sets":["Height=40","MaxWidth=90","MaxHeight=24"]}""",
            """{"control":"DataGrid","parent":"stack-v","width":390,"source":"bound","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","Margin=10,4"]}""",
        ]);

    [Fact]
    [Trait("AC", "ITEMS-396")]
    public Task ADataGridsTextSitsInItsCellWhereAvaloniaArrangesItAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"DataGrid","parent":"viewbox","width":1600,"content":"short","source":"bound","sets":["HorizontalAlignment=Center","VerticalAlignment=Top"]}""",
            """{"control":"DataGrid","parent":"viewbox","width":1600,"content":"short","source":"local","sets":["ClipToBounds=False"]}""",
            """{"control":"DataGrid","parent":"viewbox","width":1600,"content":"short","source":"theme","sets":["HorizontalAlignment=Right","VerticalAlignment=Stretch","ClipToBounds=True"]}""",
        ]);

    [Fact]
    [Trait("AC", "ITEMS-397")]
    public Task ADataGridsStarColumnKeepsItsMaximumWidthAndLeavesTheRoomToTheOthersAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"DataGrid","parent":"grid","width":1600,"xaml":"<DataGrid{a} ItemsSource=\"{Binding Rows}\" AutoGenerateColumns=\"False\"><DataGrid.Columns><DataGridTextColumn Header=\"Name\" Binding=\"{Binding Name}\" Width=\"100\" /><DataGridTextColumn Header=\"Amount\" Binding=\"{Binding Amount}\" Width=\"*\" MaxWidth=\"100\" /><DataGridTextColumn Header=\"Again\" Binding=\"{Binding Name}\" Width=\"*\" /></DataGrid.Columns></DataGrid>"}""",
            """{"control":"DataGrid","parent":"grid","width":1600,"xaml":"<DataGrid{a} ItemsSource=\"{Binding Rows}\" AutoGenerateColumns=\"False\"><DataGrid.Columns><DataGridTextColumn Header=\"Name\" Binding=\"{Binding Name}\" Width=\"*\" /><DataGridTextColumn Header=\"Amount\" Binding=\"{Binding Amount}\" Width=\"2*\" MaxWidth=\"80\" /></DataGrid.Columns></DataGrid>"}""",
            """{"control":"DataGrid","parent":"grid","width":1600,"xaml":"<DataGrid{a} ItemsSource=\"{Binding Rows}\" AutoGenerateColumns=\"False\"><DataGrid.Columns><DataGridTextColumn Header=\"Name\" Binding=\"{Binding Name}\" Width=\"*\" MaxWidth=\"120\" /><DataGridTextColumn Header=\"Amount\" Binding=\"{Binding Amount}\" Width=\"*\" MaxWidth=\"80\" /></DataGrid.Columns></DataGrid>"}""",
        ]);
}
