using System.Globalization;
using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// What a data grid's field posts and how the post is bound, as the WAI-ARIA grid pattern moves a grid's current cell
/// and Avalonia's <c>DataGrid</c> selects, edits and commits: the checked row's radio carries the row's place, the grid
/// module adds the current column (<c>row,column</c>) as the visitor clicks a cell or moves with the arrows, Home and
/// End, and an edit the visitor commits in the cell's editor with how it ended (<c>row,column,key,text</c>: <c>d</c> by
/// Enter, which moves down, <c>r</c> and <c>l</c> by Tab and Shift+Tab, which move sideways, <c>n</c> by leaving the
/// cell). The engine binds it as the desktop's grid takes the same input: it selects the row, makes the column current
/// (raising <c>CurrentCellChanged</c>), begins the edit (<c>BeginningEdit</c>, <c>PreparingCellForEdit</c>), puts the
/// text in the editing template's text box, which writes it through its binding, commits it (<c>CellEditEnded</c>)
/// and moves the current cell as the key does.
/// </summary>
internal static class DataGridPosts
{
    /// <summary><c> data-change</c> when the grid's selection is bound two way or handled, its current cell is handled, or a cell can be edited, so the browser posts it as it changes.</summary>
    public static string Change(DataGrid grid, IReadOnlyList<DataGridColumn> columns) =>
        new AvaloniaProperty[] { DataGrid.SelectedIndexProperty, DataGrid.SelectedItemProperty }.Any(property => LocalBindings.Of(grid, property) is { } binding && BindingModes.WritesToSource(binding))
        || ChangedFields.Handled(grid) || columns.Any(column => DataGridParts.Editable(grid, column))
            ? " data-change"
            : string.Empty;

    /// <summary>
    /// The row a grid the page's code scrolled (<c>ScrollIntoView</c>) shows at its top, as <c>data-aioros-top</c>, which
    /// the grid module scrolls to when it changes, read before the grid is laid out to be written.
    /// </summary>
    public static string Top(HtmlContext context, DataGrid grid) =>
        context.Plan.Planning || grid.Bounds.Height <= 0
            ? string.Empty
            : grid.GetVisualDescendants().OfType<DataGridRow>().Where(row => row.IsVisible && row.Index >= 0 && row.Bounds.Bottom > 0).OrderBy(row => row.Bounds.Top).FirstOrDefault() is { Index: > 0 } top
                ? string.Create(CultureInfo.InvariantCulture, $" data-aioros-top=\"{top.Index}\"")
                : string.Empty;

    /// <summary>What a group header's radio posts when a fold made the header the current slot: no row is selected.</summary>
    public const string Header = Runtime.Slots.FieldValues.NoRow;

    public static void Bind(DataGrid grid, string? value)
    {
        if (value == Header)
        {
            grid.SelectedItem = null;
            Dispatcher.UIThread.RunJobs();
            return;
        }

        var parts = (value ?? string.Empty).Split(',', 4);
        var items = DataGridWriters.Items(grid);
        if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var row) || row >= items.Count)
        {
            return;
        }

        var columns = grid.Columns.Where(column => column.IsVisible).OrderBy(column => column.DisplayIndex).ToList();
        var column = parts.Length > 1 && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var at) && at < columns.Count ? columns[at] : null;
        Select(grid, items[row], column);
        if (parts.Length == 4 && column is not null && DataGridParts.Editable(grid, column))
        {
            Commit(grid, items, row, columns, column, parts[2], parts[3]);
        }
    }

    private static void Select(DataGrid grid, object? item, DataGridColumn? column)
    {
        if (!ReferenceEquals(grid.SelectedItem, item))
        {
            grid.SelectedItem = item;
        }

        if (column is not null && !ReferenceEquals(grid.CurrentColumn, column))
        {
            grid.CurrentColumn = column;
        }

        Dispatcher.UIThread.RunJobs();
    }

    private static void Commit(DataGrid grid, System.Collections.IList items, int row, List<DataGridColumn> columns, DataGridColumn column, string key, string text)
    {
        if (!grid.BeginEdit())
        {
            return;
        }

        Dispatcher.UIThread.RunJobs();
        if (column.GetCellContent(items[row]) is { } editing && editing.GetSelfAndLogicalDescendants().OfType<TextBox>().FirstOrDefault() is { } box)
        {
            box.SetCurrentValue(TextBox.TextProperty, text);
        }

        grid.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true);
        Dispatcher.UIThread.RunJobs();
        var place = columns.IndexOf(column);
        switch (key)
        {
            case "d" when row + 1 < items.Count:
                Select(grid, items[row + 1], column);
                break;
            case "r":
                Move(grid, items, row, columns, place, 1);
                break;
            case "l":
                Move(grid, items, row, columns, place, -1);
                break;
        }
    }

    /// <summary>Moves the current cell to the next or previous editable column, on to the next or previous row past the last or first, as Tab does in Avalonia's grid while it edits.</summary>
    private static void Move(DataGrid grid, System.Collections.IList items, int row, List<DataGridColumn> columns, int place, int step)
    {
        var cells = items.Count * columns.Count;
        for (var cell = (row * columns.Count) + place + step; cell >= 0 && cell < cells; cell += step)
        {
            if (DataGridParts.Editable(grid, columns[cell % columns.Count]))
            {
                Select(grid, items[cell / columns.Count], columns[cell % columns.Count]);
                return;
            }
        }
    }
}
