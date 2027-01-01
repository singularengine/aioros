using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>How a data grid's column sorts in the browser: the member it sorts by and whether its values sort as numbers (<c>n</c>) or as text (<c>t</c>).</summary>
internal sealed record DataGridSorting(string Path, char Kind);

/// <summary>
/// A <c>DataGrid</c>'s column headers: each as a <c>&lt;th&gt;</c> holding its header, its separator and, where the column
/// sorts, the mark the framework's sort module sorts the rows by when the header is clicked (ascending, then descending,
/// Shift adding the column to the sort, Ctrl clearing it), as Avalonia's <c>DataGridColumnHeader</c> sorts its grid's view,
/// with the glyph of the direction its template shows.
/// </summary>
internal static class DataGridHeaders
{
    public static void Write(HtmlContext context, DataGrid grid, List<DataGridColumn> columns, List<DataGridColumnHeader?> headers, List<DataGridSorting?> sorts)
    {
        var filler = DataGridTracks.Filled(grid, columns);
        var indented = DataGridParts.Indent(grid) > 0;
        var paths = columns.ConvertAll(SortPath);
        context.Plan.Literal("<thead><tr>");
        for (var index = 0; index < columns.Count; index++)
        {
            var header = columns[index].Header;
            var shared = paths[index] is { Length: > 0 } path && sorts.Exists(sort => sort is not null) && paths.Count(other => other == path) > 1
                ? string.Create(CultureInfo.InvariantCulture, $" {SortAttribute}-as=\"{paths.IndexOf(path)}\"")
                : string.Empty;
            var spans = indented && index == 0 ? " colspan=\"2\"" : string.Empty;
            context.Plan.Literal(sorts[index] is { } sort ? $"<th {SortAttribute}=\"{sort.Kind}\"{spans}{shared}{Direction(headers[index])}>" : $"<th{spans}{shared}{Direction(headers[index])}>");
            if (header is Control content)
            {
                context.Write(content, ParentKind.Single);
            }
            else
            {
                WriteText(context, header, Roomless(columns[index], headers[index]));
            }

            context.Plan.Literal("</th>");
        }

        context.Plan.Literal(filler ? "<th data-fill></th></tr></thead>" : "</tr></thead>");
    }

    private const string SortAttribute = "data-aioros-sort";

    /// <summary>A text header, in a span the header's content box clips, as the template's presenter clips it beside the glyph's room.</summary>
    private static void WriteText(HtmlContext context, object? header, bool roomless)
    {
        context.Plan.Literal(roomless ? "<span style=\"color:transparent\">" : "<span>");
        context.Plan.Text(PlanValues.Format(header));
        context.Plan.Literal("</span>");
    }

    /// <summary>
    /// The text a header's content presenter shows its string header in, which the app's <c>TextBlock</c> styles reach
    /// (Cellar's ink colored headers), made as the presenter makes it before its first measure: its color is the header's
    /// on the desktop, rather than the header's own foreground.
    /// </summary>
    public static TextBlock? Text(DataGridColumnHeader? header)
    {
        if (header?.GetVisualDescendants().OfType<ContentPresenter>().FirstOrDefault() is not { } presenter)
        {
            return null;
        }

        if (presenter.Child is null)
        {
            presenter.UpdateChild();
        }

        return presenter.Child as TextBlock;
    }

    /// <summary>
    /// How a header's text ends where it is too long for its column: clipped, as Avalonia clips a text block that does not
    /// trim (<c>ClipToBoundsProperty.OverrideDefaultValue&lt;TextBlock&gt;(true)</c>), unless the header's text trims with an ellipsis.
    /// </summary>
    public static string Cut(DataGridColumnHeader? header) => Text(header) is { TextTrimming: var trimming } && trimming == TextTrimming.None ? ";text-overflow:clip" : string.Empty;

    /// <summary>The direction a header shows its column sorted in when the page is written (a view sorted by the model), as <c>aria-sort</c>.</summary>
    private static string Direction(DataGridColumnHeader? header) =>
        header is null ? string.Empty
        : header.Classes.Contains(":sortascending") ? " aria-sort=\"ascending\""
        : header.Classes.Contains(":sortdescending") ? " aria-sort=\"descending\""
        : string.Empty;

    /// <summary>
    /// How a column sorts in the browser when its header is clicked, as Avalonia's header sorts it: the grid lets the user
    /// sort its columns, the column can be sorted (<c>CanUserSort</c>, a comparable member by default) without a comparer of
    /// its own, and it names the member it sorts by (<c>SortMemberPath</c>, or its binding's path); <c>n</c> when the
    /// member's values are numbers, dates, durations, flags or enums, which sort by their value, <c>t</c> for text, which
    /// sorts as the visitor's language orders it.
    /// </summary>
    public static DataGridSorting? Sort(DataGrid grid, DataGridColumn column, List<DataGridRow> rows)
    {
        if (!grid.CanUserSortColumns || column.CustomSortComparer is not null || SortPath(column) is not { Length: > 0 } path || !column.CanUserSort)
        {
            return null;
        }

        var getter = PropertyPaths.Getter(path);
        var sample = rows.Select(row => getter(row.DataContext)).FirstOrDefault(value => value is not null);
        return new DataGridSorting(path, Numeric(sample) ? 'n' : 't');
    }

    private static bool Numeric(object? value) =>
        value is bool or DateTime or DateTimeOffset or TimeSpan or Enum or byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal;

    /// <summary>The member a column sorts by, as Avalonia's <c>DataGridColumn.GetSortPropertyName</c> finds it.</summary>
    private static string? SortPath(DataGridColumn column) =>
        !string.IsNullOrEmpty(column.SortMemberPath) ? column.SortMemberPath
        : column is DataGridBoundColumn { Binding: CompiledBinding compiled } ? compiled.Path?.ToString()
        : column is DataGridBoundColumn { Binding: ReflectionBinding reflected } ? reflected.Path
        : null;

    /// <summary>A sorted column's cell's key, the value of the member it sorts by: a slot of the row's item in a planned row, its text in a written one.</summary>
    public static void WriteSortKey(HtmlContext context, DataGridSorting? sort, object? item, bool planned)
    {
        if (sort is null)
        {
            return;
        }

        var format = Slots.FormatOf("sort-key");
        context.Plan.Literal($" {SortAttribute}-key=\"");
        if (planned)
        {
            var slot = Slots.Path(sort.Path);
            context.Plan.Add(new ValueNode(slot.Getter, format.Formatter) { Source = slot.Spec, FormatSpec = format.Spec });
        }
        else
        {
            context.Plan.Text(format.Apply(PropertyPaths.Getter(sort.Path)(item)));
        }

        context.Plan.Literal("\"");
    }

    /// <summary>
    /// The column headers Avalonia realized, one per visible column in their order, each the header that shows its column's
    /// header, so the filler column's header after them and a grouped grid's indent header before them (20 px, with no
    /// content) are left out; none where headers are not shown.
    /// </summary>
    public static List<DataGridColumnHeader?> Realized(DataGrid grid, List<DataGridColumn> columns)
    {
        var realized = grid.GetVisualDescendants().OfType<DataGridColumnHeadersPresenter>().FirstOrDefault()?.Children.OfType<DataGridColumnHeader>()
            .Where(header => header.IsVisible).OrderBy(header => header.Bounds.X).ToList() ?? [];
        var found = new List<DataGridColumnHeader?>(columns.Count);
        foreach (var column in columns)
        {
            var header = realized.Find(header => Equals(header.Content, column.Header));
            realized.Remove(header!);
            found.Add(header);
        }

        return found;
    }

    /// <summary>
    /// Whether a column of fixed width leaves its header's text no room once its template takes its padding, the sort
    /// glyph's column and the separator: Fluent's template puts the presenter in a star column beside the glyph's
    /// (<c>MinWidth="{DynamicResource DataGridSortIconMinWidth}"</c>), so the star column is empty and the text block,
    /// which clips to its bounds, draws nothing, while CSS clips a cell at its padding box and would show the text in the
    /// padding (Regatta's <c>#</c> column, ITEMS-373).
    /// </summary>
    private static bool Roomless(DataGridColumn column, DataGridColumnHeader? header) =>
        header is not null && column.Width.IsAbsolute
        && column.Width.Value - header.Padding.Left - header.Padding.Right - GlyphRoom(header) - (header.AreSeparatorsVisible ? 1 : 0) <= 0;

    /// <summary>The room a header's template keeps at the right of its content for the sort glyph (<c>DataGridSortIconMinWidth</c>, 32 in Fluent).</summary>
    public static double GlyphRoom(DataGridColumnHeader? header) =>
        header?.GetVisualDescendants().OfType<global::Avalonia.Controls.Shapes.Path>().FirstOrDefault(path => path.Name == "SortIcon")?.Parent is Grid { ColumnDefinitions.Count: > 1 } icon
            ? Math.Max(icon.ColumnDefinitions[1].MinWidth, icon.ColumnDefinitions[1].ActualWidth)
            : 0;

    /// <summary>
    /// The lines Avalonia's templates draw on the headers: each header's separator, a 1 px line of its <c>SeparatorBrush</c>
    /// at its right edge where <c>AreSeparatorsVisible</c> (which Avalonia turns off for the last column), and the grid's
    /// line between its headers and its rows (<c>PART_ColumnHeadersAndRowsSeparator</c>, 1 px at the headers' bottom), as
    /// inset shadows, which take no room.
    /// </summary>
    public static string Separators(DataGrid grid, List<DataGridColumnHeader?> headers)
    {
        var below = grid.GetVisualDescendants().OfType<global::Avalonia.Controls.Shapes.Rectangle>().FirstOrDefault(line => line.Name == "PART_ColumnHeadersAndRowsSeparator") is { IsVisible: true } line
            && CssValues.Brush(line.Fill) is { } fill ? $"inset 0 -1px 0 {fill}" : null;
        var css = new StringBuilder(below is null ? string.Empty : $"| thead th{{box-shadow:{below}}}");
        for (var index = 0; index < headers.Count; index++)
        {
            if (headers[index] is { AreSeparatorsVisible: true } header && CssValues.Brush(header.SeparatorBrush) is { } brush)
            {
                css.Append(CultureInfo.InvariantCulture, $"| thead th:nth-child({index + 1}){{box-shadow:inset -1px 0 0 {brush}{(below is null ? string.Empty : "," + below)}}}");
            }
        }

        return css.ToString();
    }

    /// <summary>
    /// The glyph of a sorted header, as Avalonia's template shows its <c>SortIcon</c>: its theme's path for the direction
    /// (<c>DataGridSortIconAscendingPath</c>, <c>DataGridSortIconDescendingPath</c>) 12 px high, scaled uniformly and
    /// centered in the room kept for it, in the header's foreground.
    /// </summary>
    public static string Glyphs(DataGrid grid, DataGridColumnHeader? header)
    {
        var room = GlyphRoom(header);
        var separator = header is { AreSeparatorsVisible: true } ? 1 : 0;
        var css = new StringBuilder("| thead th[aria-sort]{position:relative}");
        foreach (var (direction, key) in new[] { ("ascending", "DataGridSortIconAscendingPath"), ("descending", "DataGridSortIconDescendingPath") })
        {
            if (!grid.TryFindResource(key, grid.ActualThemeVariant, out var found) || found is not Geometry glyph || Vectors.SkiaGeometry.Path(glyph) is not { } path || glyph.Bounds is not { Height: > 0 } bounds)
            {
                continue;
            }

            var width = 12 * bounds.Width / bounds.Height;
            var svg = $"<svg xmlns='http://www.w3.org/2000/svg' viewBox='{CssValues.Num(bounds.X)} {CssValues.Num(bounds.Y)} {CssValues.Num(bounds.Width)} {CssValues.Num(bounds.Height)}'><path d='{path.Data}'{(path.EvenOdd ? " fill-rule='evenodd'" : string.Empty)}/></svg>";
            var mask = $"url(\"data:image/svg+xml,{Uri.EscapeDataString(svg)}\") center/100% 100% no-repeat";
            css.Append(CultureInfo.InvariantCulture, $"| thead th[aria-sort={direction}]::after{{content:\"\";position:absolute;top:50%;right:{CssValues.Px(separator + ((room - width) / 2))};width:{CssValues.Px(width)};height:12px;margin-top:-6px;background:currentColor;-webkit-mask:{mask};mask:{mask}}}");
        }

        return css.ToString();
    }

    /// <summary>
    /// Marks a sortable grid whose list the current post replaced (<c>data-aioros-unsort</c>), on which the sort module drops
    /// the sort its visitor chose, as Avalonia's grid shows a new list through a new collection view with no sort (ITEMS-380):
    /// a slot of its bound list when planned, the engine's mark otherwise; and a grid whose list the post reset
    /// (<c>data-aioros-reset</c>, with the number of items the list then held), whose rows the module places as Avalonia's
    /// view does after a reset (ITEMS-387).
    /// </summary>
    public static void Unsorted(HtmlContext context, DataGrid grid, bool sortable)
    {
        const string Mark = " data-aioros-unsort";
        if (!sortable)
        {
            return;
        }

        if (context.Plan.BoundPath(grid, DataGrid.ItemsSourceProperty) is { } path)
        {
            var replaced = Slots.Replaced(path);
            var reset = Slots.Reset(path);
            context.Plan.Add(new ConditionNode(replaced.Getter, [new LiteralNode(Mark)]) { Source = replaced.Spec });
            context.Plan.Add(new ValueNode(reset.Getter, Raw: true) { Source = reset.Spec });
            return;
        }

        var lists = Runtime.Rendering.ReplacedLists.Current;
        context.Plan.Literal(lists?.Marked(grid) == true ? Mark : string.Empty);
        context.Plan.Literal(lists?.ResetOf(grid.ItemsSource) is { } held ? string.Create(CultureInfo.InvariantCulture, $" data-aioros-reset=\"{held}\"") : string.Empty);
    }
}
