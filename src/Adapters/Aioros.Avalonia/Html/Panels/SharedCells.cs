using Avalonia.Controls;

namespace Aioros.Avalonia.Html.Panels;

/// <summary>The grids whose children share a cell, which the web layers in their order as Avalonia paints them (LAYOUT-247).</summary>
internal static class SharedCells
{
    /// <summary>
    /// Whether two children of a grid share a cell, shown or not, so every model lifts the same children: Avalonia paints each, and everything it draws, in its own turn
    /// (<c>Visual.Render</c> walks the children in their order), so a later child covers what an earlier one draws there,
    /// a transformed chevron its writer draws inside a tree's item included (LAYOUT-247), where CSS paints any transformed
    /// or positioned box after the boxes that are not; each child of such a grid takes its own layer, in their order.
    /// </summary>
    public static bool Any(Panel panel)
    {
        if (panel is not Grid grid)
        {
            return false;
        }

        var (columns, rows) = (Math.Max(1, grid.ColumnDefinitions.Count), Math.Max(1, grid.RowDefinitions.Count));
        var cells = grid.Children.Select(child =>
        {
            var (column, row) = (Math.Clamp(Grid.GetColumn(child), 0, columns - 1), Math.Clamp(Grid.GetRow(child), 0, rows - 1));
            return (Column: column, Row: row, Right: column + Math.Clamp(Grid.GetColumnSpan(child), 1, columns - column), Bottom: row + Math.Clamp(Grid.GetRowSpan(child), 1, rows - row));
        }).ToList();
        return cells.Select((cell, at) => cells.Skip(at + 1).Any(other => cell.Column < other.Right && other.Column < cell.Right && cell.Row < other.Bottom && other.Row < cell.Bottom)).Any(static shares => shares);
    }
}
