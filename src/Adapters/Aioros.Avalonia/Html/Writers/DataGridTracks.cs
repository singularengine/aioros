using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// The columns of a data grid that sizes a column by its content, laid out as a CSS grid whose tracks size as Avalonia's
/// columns do (CSS Grid 2 <c>subgrid</c> rows, so a row keeps its box, its background and its lines). A column's width is
/// its <c>DataGridLength</c>: a pixel width as it is; a star's share of the room the other columns leave, as an
/// <c>fr</c>; and an automatic width grown to the widest of its header and its realized cells
/// (<c>DataGridCellsPresenter.MeasureOverride</c> for <c>Auto</c> and <c>SizeToCells</c>,
/// <c>DataGridColumnHeadersPresenter.MeasureOverride</c> for <c>Auto</c> and <c>SizeToHeader</c>, each through
/// <c>DataGrid.AutoSizeColumn</c>), as a <c>max-content</c> track that the excluded side does not reach; each within the
/// column's least and largest widths (<c>DataGridColumn.ActualMinWidth</c>, <c>ActualMaxWidth</c>, the grid's
/// <c>MinColumnWidth</c> of 20 by default), and the filler column taking what is left (Avalonia.Controls.DataGrid 12.1.2
/// <c>Primitives/DataGridCellsPresenter.cs:251-273</c>, <c>Primitives/DataGridColumnHeadersPresenter.cs:341-364</c>,
/// <c>DataGridColumns.cs:78-110</c>, <c>DataGridColumn.cs:112-132</c>). The browser measures the rows the model gives, so
/// the plan holds no width of a column sized by its content (ITEMS-393).
/// </summary>
internal static class DataGridTracks
{
    /// <summary>Whether a column of the grid sizes by its content, which lays its table out as a grid.</summary>
    public static bool Sized(IReadOnlyList<DataGridColumn> columns) =>
        columns.Any(static column => column.Width.IsAuto || column.Width.IsSizeToCells || column.Width.IsSizeToHeader);

    /// <summary>
    /// The grid's width where its parent sizes it by its content: its columns' widths, its row headers' and its border's,
    /// as <c>DataGrid.MeasureOverride</c> desires them with unbounded room, where a table a percentage wide would be a
    /// million pixels wide in a row (<see cref="IntrinsicWidths"/>); nothing for a grid with a width of its own, or with a
    /// column that is not of a fixed width, whose width comes from the rows the model gives and is no part of the page's plan.
    /// </summary>
    public static string Intrinsic(DataGrid grid, List<DataGridColumn> columns) =>
        !double.IsNaN(grid.Width) || LocalBindings.IsBound(grid, Layoutable.WidthProperty) || !columns.TrueForAll(column => column.Width.IsAbsolute)
            ? string.Empty
            : IntrinsicWidths.Of(columns.Sum(column => column.Width.Value) + (grid.HeadersVisibility.HasFlag(DataGridHeadersVisibility.Row) && double.IsFinite(grid.RowHeaderWidth) ? grid.RowHeaderWidth : 0) + grid.BorderThickness.Left + grid.BorderThickness.Right);

    /// <summary>
    /// Whether the grid's columns leave room at its right, which Avalonia fills with a column of no content that carries the
    /// rows' backgrounds and lines: always for columns all of a fixed width, which keep it at any width of the grid (ITEMS-371),
    /// and for a column sized by its content, whose width the browser gives (<see cref="Rules"/>).
    /// </summary>
    public static bool Filled(DataGrid grid, IReadOnlyList<DataGridColumn> columns) =>
        !columns.Any(column => column.Width.IsStar)
        && (columns.All(column => column.Width.IsAbsolute) || DataGridTracks.Sized(columns) || columns.Sum(column => column.ActualWidth) < grid.Bounds.Width - grid.BorderThickness.Left - grid.BorderThickness.Right - 1);

    /// <summary>The columns' widths, each column whose cells the visitor edits in place marked <c>data-aioros-edit</c> for the grid module.</summary>
    public static string ColumnGroup(DataGrid grid, IReadOnlyList<DataGridColumn> columns)
    {
        var stars = columns.Where(column => column.Width.IsStar).Sum(column => column.Width.Value);
        var html = new StringBuilder(DataGridParts.Indent(grid) is var indent and > 0 ? $"<colgroup><col style=\"width:{CssValues.Px(indent)}\">" : "<colgroup>");
        foreach (var column in columns)
        {
            var edit = DataGridParts.Editable(grid, column) ? " data-aioros-edit" : string.Empty;
            html.Append(column.Width switch
            {
                { IsAbsolute: true } width => $"<col{edit} style=\"width:{CssValues.Px(width.Value)}\">",
                { IsStar: true } width when stars > 0 => $"<col{edit} style=\"width:{TableColumns.Share(width.Value, stars)}\">",
                _ => $"<col{edit}>",
            });
        }

        return html.Append(Filled(grid, columns) ? "<col data-fill></colgroup>" : "</colgroup>").ToString();
    }

    /// <summary>
    /// The table's least width where it has star columns: its fixed columns' widths and each star column's minimum
    /// (<c>DataGridColumn.MinWidth</c>, else the grid's <c>MinColumnWidth</c>, 20 by default), so a star column the fixed
    /// ones squeeze keeps that minimum, as Avalonia's star sizing keeps it (<c>DataGridColumn.ActualMinWidth</c>), where a
    /// fixed table would give it nothing (ITEMS-377).
    /// </summary>
    public static string Least(DataGrid grid, IReadOnlyList<DataGridColumn> columns) =>
        !columns.Any(static column => column.Width.IsStar) || columns.Any(static column => column.Width.IsAuto || column.Width.IsSizeToCells || column.Width.IsSizeToHeader)
            ? string.Empty
            : $" style=\"min-width:{CssValues.Px(DataGridParts.Indent(grid) + columns.Sum(column => column.Width.IsStar ? (column.MinWidth > 0 ? column.MinWidth : grid.MinColumnWidth) : column.Width.Value))}\"";
    /// <summary>The rules of the grid's layout, for the table's class, and nothing for a grid whose columns have widths of their own.</summary>
    public static string Rules(DataGrid grid, IReadOnlyList<DataGridColumn> columns, Thickness padding)
    {
        if (!Sized(columns))
        {
            return string.Empty;
        }

        var css = new StringBuilder(
            $"| {{display:grid;grid-template-columns:{Tracks(grid, columns)}}}| >colgroup{{display:none}}" +
            "| thead{display:grid;grid-column:1/-1;grid-template-columns:subgrid;position:sticky;top:0;z-index:2}| tbody{display:contents}" +
            "| tr{display:grid;grid-column:1/-1;grid-template-columns:subgrid}| :is(td,th){align-content:center}" +
            "| :is(td,th)[colspan]{grid-column:1/-1}| thead th[colspan]{grid-column:span 2}| [data-fill]{padding:0}");
        for (var index = 0; index < columns.Count; index++)
        {
            var width = columns[index].Width;
            var header = $"| thead th:nth-child({index + 1}){{";
            var least = CssValues.Px(Least(grid, columns[index]));
            if (width.IsAbsolute)
            {
                css.Append(CultureInfo.InvariantCulture, $"{header}{Squeezed(padding)}}}");
            }
            else if (!width.IsStar)
            {
                css.Append(CultureInfo.InvariantCulture, $"{header}{(width.IsSizeToCells ? $"width:0;min-width:max(100%,{least});{Squeezed(padding)}" : Rounded(least))}}}");
                css.Append(CultureInfo.InvariantCulture, $"| tbody>tr>td:nth-child({index + 2}){{{(width.IsSizeToHeader ? $"width:0;min-width:max(100%,{least})" : Rounded(least))}}}");
            }

            if (!width.IsAbsolute && !width.IsStar && Largest(grid, columns[index]) is var most && double.IsFinite(most))
            {
                css.Append(CultureInfo.InvariantCulture, $"| :is(thead th:nth-child({index + 1}),tbody>tr>td:nth-child({index + 2})){{max-width:{CssValues.Px(most)}}}");
            }
        }

        return css.ToString();
    }

    /// <summary>The grid's tracks: a grouped grid's indent, each column's width, and the filler's where no star column takes the room left.</summary>
    private static string Tracks(DataGrid grid, IReadOnlyList<DataGridColumn> columns)
    {
        var tracks = new List<string>();
        if (DataGridParts.Indent(grid) is var indent and > 0)
        {
            tracks.Add(CssValues.Px(indent));
        }

        foreach (var column in columns)
        {
            var least = Least(grid, column);
            tracks.Add(column.Width switch
            {
                { IsAbsolute: true } width => CssValues.Px(Math.Max(Math.Min(width.Value, Largest(grid, column)), least)),
                { IsStar: true } width => $"minmax({CssValues.Px(least)},{CssValues.Num(width.Value)}fr)",
                _ => "max-content",
            });
        }

        if (Filled(grid, columns))
        {
            tracks.Add("minmax(0,1fr)");
        }

        return string.Join(' ', tracks);
    }

    /// <summary>
    /// A header's padding where its column does not grow to it, which gives way as the column narrows, as the template's
    /// grid clips its content and the glyph's room: the percentages resolve against the column, and count as nothing in
    /// what the header asks of it.
    /// </summary>
    private static string Squeezed(Thickness padding) =>
        $"padding-left:min({CssValues.Px(padding.Left)},100%);padding-right:max(0px,min({CssValues.Px(padding.Right)},100% - {CssValues.Px(padding.Left)}))";

    /// <summary>
    /// What a header or a cell asks of its column: its width rounded up to a whole pixel, as <c>Layoutable.MeasureCore</c>
    /// rounds every desired size up (<c>LayoutHelper.RoundLayoutSizeUp</c>), so columns add up as on the desktop (CSS Values 5
    /// <c>calc-size()</c>), and at least the column's least width; it fills its column at layout.
    /// </summary>
    private static string Rounded(string least) => $"width:calc-size(max-content,round(up,size,1px));min-width:max(100%,{least})";

    private static double Least(DataGrid grid, DataGridColumn column) => column.MinWidth > 0 ? column.MinWidth : grid.MinColumnWidth;

    private static double Largest(DataGrid grid, DataGridColumn column) => double.IsFinite(column.MaxWidth) ? column.MaxWidth : grid.MaxColumnWidth;
}
