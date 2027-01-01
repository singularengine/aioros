using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// The looks of a data grid's rows and cells as Avalonia's templates draw them: a row's background and its cells' height
/// (its <c>RowHeight</c>, or the Fluent cell's least height of 32, with the grid line under it), each cell's padding and a
/// text column's font; the row's look while it is selected and while the pointer is over it (its template's
/// <c>BackgroundRectangle</c>, Fluent's accent at 0.6), on its checked radio and on hover; the current cell's look
/// (<c>DataGridCell:current</c>, and with the grid focused <c>:focus</c>, its template's <c>FocusVisual</c>) on the cell the
/// grid module marks <c>data-current</c>; the lines between columns; and frozen columns (<c>FrozenColumnCount</c>) held at
/// the left as the grid scrolls sideways, with the headers held at the top as it scrolls down, as Avalonia keeps them out
/// of its rows' scrolling.
/// </summary>
internal static class DataGridLooks
{
    private const string Selected = ":has(>td>input:checked)";

    public static string Row(HtmlContext context, DataGrid grid, DataGridRow? row, IReadOnlyList<DataGridColumn> columns)
    {
        if (row is null)
        {
            return string.Empty;
        }

        var cells = columns.Select(column => column.GetCellContent(row)).ToList();
        var lined = grid.GridLinesVisibility.HasFlag(DataGridGridLinesVisibility.Horizontal) ? 1 : 0;
        var height = row.GetVisualDescendants().OfType<DataGridCellsPresenter>().FirstOrDefault() is { Bounds.Height: > 0 } presenter
            ? presenter.Bounds.Height + lined
            : cells.Select(content => content?.FindAncestorOfType<DataGridCell>()?.Bounds.Height ?? 0).DefaultIfEmpty(0).Max() + lined;
        var css = new StringBuilder($"{{background-color:{CssValues.Brush(row.Background) ?? "transparent"};background-image:var(--dgr,none)}}|>td{{height:{CssValues.Px(height)};padding:0}}");
        for (var index = 0; index < cells.Count; index++)
        {
            css.Append(Cell(cells[index], columns[index], index + 2));
        }

        css.Append(States(row));
        if (row.GetVisualDescendants().OfType<DataGridCell>().FirstOrDefault(cell => cell.IsVisible) is { } first)
        {
            css.Append(Current(first));
        }

        var name = "dr" + CssValues.Hash(css.ToString());
        context.Sheet.AddRule(name, string.Concat(css.ToString().Split('|').Select(rule => rule.StartsWith('[') ? rule.Replace(">td", "." + name + ">td", StringComparison.Ordinal) : "." + name + rule)) + "\n");
        return name;
    }

    private static string Cell(Control? content, DataGridColumn column, int place)
    {
        if (content?.FindAncestorOfType<DataGridCell>() is not { } cell)
        {
            return string.Empty;
        }

        var padding = cell.Padding + (column is DataGridTextColumn ? content.Margin : default);
        var font = content is TextBlock text && column is DataGridTextColumn
            ? $"font-size:{CssValues.Px(text.FontSize)};font-weight:{(int)text.FontWeight};color:{CssValues.Brush(text.Foreground) ?? "inherit"};{(text.TextTrimming == TextTrimming.None ? "text-overflow:clip;" : string.Empty)}"
            : string.Empty;
        return $"|>td:nth-child({place}){{{CssValues.Padding(padding)}{font}{Placed(content, cell, column)}}}";
    }

    /// <summary>
    /// Where a text column's line sits in its cell, as Avalonia arranges it: its presenter centers the line and rounds the
    /// offset to a whole pixel, to the even one at half a pixel (<c>Layoutable.ArrangeCore</c>, <c>LayoutHelper.RoundLayoutPoint</c>),
    /// where the cell's own centering keeps the half pixel.
    /// </summary>
    private static string Placed(Control content, DataGridCell cell, DataGridColumn column) =>
        column is DataGridTextColumn && content is TextBlock { VerticalAlignment: global::Avalonia.Layout.VerticalAlignment.Center, IsArrangeValid: true } && content.TranslatePoint(default, cell) is { } at
            ? string.Create(CultureInfo.InvariantCulture, $"padding-top:{CssValues.Px(at.Y)};vertical-align:top;align-content:start;")
            : string.Empty;

    /// <summary>The row's look selected, pointed at, and both, as rules on the row whose radio is checked and on the row under the pointer.</summary>
    private static string States(DataGridRow row)
    {
        var classes = (IPseudoClasses)row.Classes;
        var css = new StringBuilder();
        var resting = Rest(row, classes, ":selected", ":pointerover");
        foreach (var (pseudo, selector) in new[] { (new[] { ":pointerover" }, ":hover"), (new[] { ":selected" }, Selected), (new[] { ":selected", ":pointerover" }, Selected + ":hover") })
        {
            pseudo.ToList().ForEach(classes.Add);
            var look = Fill(row);
            pseudo.ToList().ForEach(state => classes.Remove(state));
            if (look is not null)
            {
                css.Append(CultureInfo.InvariantCulture, $"|{selector}{{--dgr:linear-gradient({look},{look})}}");
            }
        }

        resting.ForEach(classes.Add);
        ThemeLooks.ExpandTemplates(row);
        return css.ToString();
    }

    /// <summary>The color the row's template paints over its background: its <c>BackgroundRectangle</c>'s fill at the rectangle's opacity.</summary>
    private static string? Fill(DataGridRow row)
    {
        ThemeLooks.ExpandTemplates(row);
        return row.GetVisualDescendants().OfType<Rectangle>().FirstOrDefault(rectangle => rectangle.Name == "BackgroundRectangle") is { Fill: ISolidColorBrush fill } rectangle
            && fill.Color.A > 0 && rectangle.Opacity > 0
                ? CssValues.Color(Color.FromArgb((byte)Math.Round(fill.Color.A * fill.Opacity * rectangle.Opacity), fill.Color.R, fill.Color.G, fill.Color.B))
                : null;
    }

    /// <summary>The current cell's look, and with the grid focused its focus look, as rings drawn inside the cell, which take no room.</summary>
    private static string Current(DataGridCell cell)
    {
        var classes = (IPseudoClasses)cell.Classes;
        var css = new StringBuilder();
        var resting = Rest(cell, classes, ":current", ":focus");
        foreach (var (pseudo, selector) in new[] { (new[] { ":current" }, ">td[data-current]"), (new[] { ":current", ":focus" }, ">td[data-current]") })
        {
            pseudo.ToList().ForEach(classes.Add);
            ThemeLooks.ExpandTemplates(cell);
            var rings = Rings(cell);
            pseudo.ToList().ForEach(state => classes.Remove(state));
            var focus = pseudo.Length > 1 ? "[data-aioros-grid]:focus " : string.Empty;
            css.Append(CultureInfo.InvariantCulture, $"|{focus}{selector}{{box-shadow:{(rings.Count == 0 ? "none" : string.Join(",", rings))}}}");
        }

        resting.ForEach(classes.Add);
        ThemeLooks.ExpandTemplates(cell);
        return css.ToString();
    }

    /// <summary>Clears the states the control is in among <paramref name="states"/>, so each state's look is measured from its rest look whichever row the grid has selected (ENGINE-977); the cleared states, to put back.</summary>
    private static List<string> Rest(Control control, IPseudoClasses classes, params string[] states)
    {
        var resting = states.Where(control.Classes.Contains).ToList();
        resting.ForEach(state => classes.Remove(state));
        return resting;
    }

    private static List<string> Rings(DataGridCell cell)
    {
        var rings = new List<(double Inset, string Ring)>();
        var edge = cell.BorderThickness.Left;
        if (edge > 0 && CssValues.Brush(cell.BorderBrush) is { } border)
        {
            rings.Add((edge, $"inset 0 0 0 {CssValues.Px(edge)} {border}"));
        }

        foreach (var rectangle in cell.GetVisualDescendants().OfType<Rectangle>().Where(rectangle => Shown(rectangle, cell) && rectangle.Name is not ("PART_RightGridLine" or "InvalidVisualElement") && rectangle.StrokeThickness > 0))
        {
            if (CssValues.Brush(rectangle.Stroke) is { } stroke)
            {
                var inset = edge + rectangle.Margin.Left + rectangle.StrokeThickness;
                rings.Add((inset, $"inset 0 0 0 {CssValues.Px(inset)} {stroke}"));
            }
        }

        return [.. rings.OrderBy(ring => ring.Inset).Select(ring => ring.Ring)];
    }

    /// <summary>Whether the cell's template shows the rectangle, whether or not the grid itself is shown (a grid in a tab not selected, written hidden).</summary>
    private static bool Shown(Visual rectangle, DataGridCell cell) =>
        rectangle.GetSelfAndVisualAncestors().TakeWhile(visual => !ReferenceEquals(visual, cell)).All(static visual => visual.IsVisible);

    /// <summary>
    /// The grid's lines between rows (<c>HorizontalGridLinesBrush</c>, under each row) and between columns
    /// (<c>VerticalGridLinesBrush</c>, at each cell's right edge, as its template's <c>PART_RightGridLine</c>, the last
    /// but the filler column Avalonia adds after them), as <c>GridLinesVisibility</c> shows them.
    /// </summary>
    public static string Lines(DataGrid grid)
    {
        var rows = grid.GridLinesVisibility.HasFlag(DataGridGridLinesVisibility.Horizontal) ? CssValues.Brush(grid.HorizontalGridLinesBrush) : null;
        var lines = grid.GridLinesVisibility.HasFlag(DataGridGridLinesVisibility.Vertical) ? CssValues.Brush(grid.VerticalGridLinesBrush) : null;
        var below = rows is null ? null : $"inset 0 -1px 0 {rows}";
        var css = new StringBuilder();
        if (below is not null)
        {
            css.Append(CultureInfo.InvariantCulture, $"| tbody>tr>td{{box-shadow:{below}}}");
        }

        if (lines is not null)
        {
            css.Append(CultureInfo.InvariantCulture, $"| tbody>tr>td:not(:last-child){{box-shadow:inset -1px 0 0 {lines}{(below is null ? string.Empty : "," + below)}}}");
        }

        return css.ToString();
    }

    /// <summary>
    /// The headers held at the top as the rows scroll, and the frozen columns' cells held at the left (at the right in a
    /// grid that flows right to left, which Avalonia draws mirrored), each at the width of the columns before it, over an
    /// opaque background: the widths of columns of a fixed width, and, past a column whose width the rows or the room give,
    /// the widths the grid module measures in the browser (<see cref="Measured"/>), so the page's plan holds no width of a
    /// column sized by its content.
    /// </summary>
    public static string Frozen(DataGrid grid, IReadOnlyList<DataGridColumn> columns)
    {
        var background = Opaque(grid);
        var side = MirroredFlows.Side("left", grid.FlowDirection == global::Avalonia.Media.FlowDirection.RightToLeft);
        var css = new StringBuilder("| thead th{position:sticky;top:0;z-index:2}");
        var left = 0.0;
        var measured = false;
        for (var index = 0; index < Math.Min(grid.FrozenColumnCount, columns.Count); index++)
        {
            var offset = measured ? $"var(--dgf{index.ToString(CultureInfo.InvariantCulture)})" : CssValues.Px(left);
            css.Append(CultureInfo.InvariantCulture, $"| tbody>tr>td:nth-child({index + 2}){{position:sticky;{side}:{offset};z-index:1;background-color:{background};background-image:var(--dgr,none)}}");
            css.Append(CultureInfo.InvariantCulture, $"| thead th:nth-child({index + 1}){{{side}:{offset};z-index:3}}");
            left += columns[index].ActualWidth;
            measured |= !columns[index].Width.IsAbsolute;
        }

        return css.ToString();
    }

    /// <summary>
    /// The mark that has the grid module hold the frozen columns at the widths the browser gives the columns before them,
    /// as <c>--dgf1</c>, <c>--dgf2</c> and on, where a frozen column follows one sized by its content or by a star.
    /// </summary>
    public static string Measured(DataGrid grid, IReadOnlyList<DataGridColumn> columns)
    {
        var frozen = Math.Min(grid.FrozenColumnCount, columns.Count);
        return Enumerable.Range(0, Math.Max(frozen - 1, 0)).Any(index => !columns[index].Width.IsAbsolute)
            ? string.Create(CultureInfo.InvariantCulture, $" data-aioros-frozen=\"{frozen}\"")
            : string.Empty;
    }

    /// <summary>The first opaque background behind the grid, its own or an ancestor's, else the window's.</summary>
    public static string Opaque(DataGrid grid)
    {
        foreach (var visual in grid.GetSelfAndVisualAncestors())
        {
            var brush = visual switch
            {
                TemplatedControl control => control.Background,
                Panel panel => panel.Background,
                Border border => border.Background,
                _ => null,
            };
            if (brush is ISolidColorBrush { Color.A: 255, Opacity: >= 1 } solid)
            {
                return CssValues.Color(solid.Color);
            }
        }

        return "Canvas";
    }
}
