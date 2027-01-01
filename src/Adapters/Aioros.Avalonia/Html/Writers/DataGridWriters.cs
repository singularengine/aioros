using System.Collections;
using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Html.Templating;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// A <c>DataGrid</c> as a native <c>&lt;table role="grid"&gt;</c> in its own scroll box: a <c>&lt;colgroup&gt;</c> of its
/// visible columns' widths, a <c>&lt;thead&gt;</c> of their headers and a <c>&lt;tbody&gt;</c> row per item, each cell as its
/// column builds it (a text column's text, a template column's content). Each row carries its item's place as a hidden
/// radio, the grid's field, which the grid module checks as the visitor picks a row and to which it adds the current
/// column and an edit's text (<see cref="DataGridPosts"/>); a long grid is written in a window, as Avalonia realizes only
/// the rows its viewport shows (<see cref="ListWindows"/>). Rows bound to the model, or shown by a control template from
/// its control's bound list, are one repeat learned from the first row; rows of a constant list, and grouped rows, are
/// written as rendered.
/// </summary>
internal static class DataGridWriters
{
    public static void WriteDataGrid(HtmlContext context, DataGrid grid, ParentKind parent)
    {
        var count = Items(grid).Count;
        var window = ListWindows.Reaching(count, grid.SelectedIndex);
        var top = DataGridPosts.Top(context, grid);
        var style = context.Box(grid, parent);
        BoxStyles.Font(style, grid.FontSize, grid.FontWeight, grid.Foreground);
        BoxStyles.Fill(style, grid.Background, grid.BorderBrush, grid.BorderThickness, grid.CornerRadius, default);
        style.Append("overflow:auto;outline:none;");
        using var realized = Realized(grid, window);
        var columns = grid.Columns.Where(column => column.IsVisible).OrderBy(column => column.DisplayIndex).ToList();
        style.Append(Intrinsic(grid, columns));
        var rows = Rows(grid, window);
        var headers = DataGridHeaders.Realized(grid, columns);
        var sorts = columns.Select(column => DataGridHeaders.Sort(grid, column, rows)).ToList();
        var table = TableClass(context, grid, columns, headers, sorts.Exists(sort => sort is not null));
        context.Fields.Add(grid);
        context.Plan.Literal($"<div class=\"{context.Classes(grid, "c", style)}\" data-aioros-grid tabindex=\"{(grid.IsTabStop ? TabOrder.Index(grid) ?? 0 : -1).ToString(CultureInfo.InvariantCulture)}\"{DataGridPosts.Change(grid, columns)}{top}>");
        context.Plan.Literal($"<table role=\"grid\" class=\"{table}\"{Least(grid, columns)}");
        DataGridHeaders.Unsorted(context, grid, sorts.Exists(sort => sort is not null));
        context.Plan.Literal($">{ColumnGroup(grid, columns)}");
        if (grid.HeadersVisibility.HasFlag(DataGridHeadersVisibility.Column))
        {
            DataGridHeaders.Write(context, grid, columns, headers, sorts);
        }

        context.Plan.Literal("<tbody>");
        WriteRows(context, grid, rows, new Cells(columns, sorts, realized.Mode), count, window);
        context.Plan.Literal("</div>");
    }

    /// <summary>
    /// The grid's width where its parent sizes it by its content: its columns' widths, its row headers' and its border's,
    /// as <c>DataGrid.MeasureOverride</c> desires them with unbounded room, where a table a percentage wide would be a
    /// million pixels wide in a row (<see cref="IntrinsicWidths"/>); nothing for a grid with a width of its own, or with a
    /// column that is not of a fixed width, whose width comes from the rows the model gives and is no part of the page's plan.
    /// </summary>
    private static string Intrinsic(DataGrid grid, List<DataGridColumn> columns) =>
        !double.IsNaN(grid.Width) || LocalBindings.IsBound(grid, Layoutable.WidthProperty) || !columns.TrueForAll(column => column.Width.IsAbsolute)
            ? string.Empty
            : IntrinsicWidths.Of(columns.Sum(column => column.Width.Value) + (grid.HeadersVisibility.HasFlag(DataGridHeadersVisibility.Row) && double.IsFinite(grid.RowHeaderWidth) ? grid.RowHeaderWidth : 0) + grid.BorderThickness.Left + grid.BorderThickness.Right);

    /// <summary>The items the grid shows, in its view's order: its collection view's, or its list's.</summary>
    public static IList Items(DataGrid grid) => grid.ItemsSource switch
    {
        null => Array.Empty<object>(),
        DataGridCollectionView view => view.Cast<object?>().ToList(),
        var items => ListWindows.Listed(items),
    };

    private static void WriteRows(HtmlContext context, DataGrid grid, List<DataGridRow> rows, Cells cells, int count, int window)
    {
        DataGridParts.Name(context, grid, rows);
        WriteBody(context, grid, rows, cells, count, window);
        DataGridParts.WriteEditors(context, grid, cells.Columns);
    }

    private static void WriteBody(HtmlContext context, DataGrid grid, List<DataGridRow> rows, Cells cells, int count, int window)
    {
        var columns = cells.Columns;
        var shown = context.Plan.Planning ? context.Plan.TemplateShown(grid, DataGrid.ItemsSourceProperty) : null;
        var markup = DataGridParts.Markup(context, DataGridLooks.Row(context, grid, rows.FirstOrDefault(), columns));
        if (!context.Plan.Planning || (!LocalBindings.IsBound(grid, DataGrid.ItemsSourceProperty) && shown is null))
        {
            WriteLiteralRows(context, grid, rows, cells, markup);
            context.Plan.Literal("</tbody></table>" + ListWindows.Tail(count, window));
            return;
        }

        var grouped = grid.ItemsSource is DataGridCollectionView { GroupDescriptions.Count: > 0 };
        var header = grouped ? DataGridParts.GroupHeader(grid, Span(grid, columns)) : null;
        if (grouped && header is null)
        {
            Unplanned(context, "DataGrid.ItemsSource is grouped by more than one level, or its group header shows its key or count in a text the plan cannot rebuild");
            return;
        }

        if ((shown is { } templated ? Shown(context.Plan, grid, templated) : context.Plan.BoundPath(grid, DataGrid.ItemsSourceProperty)) is not { } path)
        {
            Unplanned(context, "DataGrid.ItemsSource is bound to a path the plan cannot follow");
            return;
        }

        if (rows.FirstOrDefault() is not { } first)
        {
            Unplanned(context, "a DataGrid bound to an empty list: there is no row to learn its cells from");
            return;
        }

        var (selected, selection) = Selection(context, grid);
        context.Plan.Begin(first.DataContext);
        WriteRow(context, grid, first, cells, planned: true);
        var body = context.Plan.End();
        var source = Slots.Path(path);
        var groups = header is null ? null : new SlotSpec(DataGridParts.GroupsKind, path);
        var choice = new ChoiceNode(source.Getter, selected, markup, [body])
        {
            ItemsSource = source.Spec, Selection = selection, Field = Forms.FieldSpecs.Of(context.Plan, grid), Fixed = context.Fields.FixedOf(grid), Windowed = true, Grows = true, AfterItems = "</tbody></table>",
            GroupsSource = groups, Groups = groups is null ? null : Slots.Getter(groups), GroupHeader = header,
        };
        context.Plan.Add(shown is null ? ItemIdentity.Keyed(context.Plan, choice, grid, rows) : choice);
    }

    private static void Unplanned(HtmlContext context, string reason)
    {
        context.Plan.Fail(reason);
        context.Plan.Literal("</tbody></table>");
    }

    private static void WriteLiteralRows(HtmlContext context, DataGrid grid, List<DataGridRow> rows, Cells cells, ChoiceMarkup markup)
    {
        var columns = cells.Columns;
        var bound = LocalBindings.IsBound(grid, DataGrid.ItemsSourceProperty);
        var key = bound ? ItemIdentity.Getter(ItemIdentity.Path(grid, rows.FirstOrDefault()?.DataContext)) : null;
        var outer = context.Fields.ItemKey;
        var mark = bound ? context.Fields.EnterList() : default;
        var groups = DataGridParts.Groups(grid, rows, Span(grid, columns));
        var bodies = ImmutableArray.CreateBuilder<ImmutableArray<IPlanNode>>(rows.Count);
        var each = ImmutableArray.CreateBuilder<ChoiceMarkup>(rows.Count);
        var selectedRow = grid.SelectedIndex;
        var current = grid.CurrentColumn is { } column ? columns.ToList().IndexOf(column) : -1;
        foreach (var row in rows)
        {
            context.Plan.Begin(context.Plan.Scope);
            if (bound)
            {
                context.EnterListItem(outer, key, row.DataContext);
            }

            WriteRow(context, grid, row, cells, planned: false);
            if (bound)
            {
                context.EnterItem(outer);
            }

            bodies.Add(context.Plan.End());
            each.Add(Own(row.Index == selectedRow ? DataGridParts.Current(markup, current) : markup, groups.GetValueOrDefault(row)));
        }

        if (bound)
        {
            context.Fields.LeaveList(mark);
        }

        var selected = rows.ConvertAll(row => row.Index == selectedRow);
        context.Plan.Add(new ChoiceNode(null, (_, index, _) => index < selected.Count && selected[index], markup, bodies.ToImmutable())
        {
            Selection = new SlotSpec("indexes") { Values = [selectedRow.ToString(CultureInfo.InvariantCulture)] }, Fixed = context.Fields.FixedOf(grid), Each = groups.Count == 0 && current <= 0 ? [] : each.ToImmutable(),
        });
    }

    private static ChoiceMarkup Own(ChoiceMarkup markup, string? header) =>
        header is null ? markup : new(header + markup.Open, header + markup.SelectedOpen, markup.Input, markup.Close);

    /// <summary>The selected row of a planned grid: its bound index or item, or the row selected as it was compiled.</summary>
    private static (ChoicePredicate Predicate, SlotSpec Spec) Selection(HtmlContext context, DataGrid grid)
    {
        var spec = context.Plan.BoundPath(grid, DataGrid.SelectedIndexProperty) is { } index ? new SlotSpec("index-path", index)
            : context.Plan.BoundPath(grid, DataGrid.SelectedItemProperty) is { } item ? new SlotSpec("item-path", item)
            : new SlotSpec("indexes") { Values = [grid.SelectedIndex.ToString(CultureInfo.InvariantCulture)] };
        return (Slots.Predicate(spec), spec);
    }

    /// <summary>The path of the list a grid in a control template shows from its control's bound list (<c>ItemsSource="{TemplateBinding Rows}"</c>), followed.</summary>
    private static string? Shown(PlanRecorder plan, DataGrid grid, (StyledElement Parent, AvaloniaProperty Property) shown)
    {
        plan.Follow(grid, DataGrid.ItemsSourceProperty);
        return plan.BoundPath(shown.Parent, shown.Property);
    }

    private static List<DataGridRow> Rows(DataGrid grid, int window) =>
        [.. grid.GetVisualDescendants().OfType<DataGridRow>().Where(row => row.IsVisible && row.DataContext is not null && row.Index >= 0 && row.Index < window).DistinctBy(row => row.Index).OrderBy(row => row.Index)];

    /// <summary>
    /// Lays the grid out tall enough for the rows it writes to be realized, from its first row, as a table shows them (a
    /// page is written without a layout, and a laid-out grid realizes only the rows its height shows, from where it is
    /// scrolled), with each row's details realized so every row can show them; the layout it had comes back after.
    /// </summary>
    private static Restored Realized(DataGrid grid, int window)
    {
        var width = grid.Bounds.Width > 0 ? grid.Bounds.Width : TopLevel.GetTopLevel(grid)?.Width is > 0 and var top ? top : 1280;
        var mode = grid.RowDetailsVisibilityMode;
        if (grid.RowDetailsTemplate is not null && mode == DataGridRowDetailsVisibilityMode.VisibleWhenSelected)
        {
            grid.SetCurrentValue(DataGrid.RowDetailsVisibilityModeProperty, DataGridRowDetailsVisibilityMode.Visible);
        }

        var items = Items(grid);
        if (items.Count > 0)
        {
            grid.ScrollIntoView(items[0], null);
        }

        var restored = new Restored(grid, mode, grid.IsSet(Layoutable.HeightProperty) ? grid.Height : null, grid.IsSet(Layoutable.MaxHeightProperty) ? grid.MaxHeight : null);
        var wanted = Math.Min(window, items.Count);
        var height = 64 + (wanted * (double.IsNaN(grid.RowHeight) ? 33 : grid.RowHeight));
        for (var tries = 0; tries < 8; tries++)
        {
            grid.SetCurrentValue(Layoutable.HeightProperty, height);
            grid.SetCurrentValue(Layoutable.MaxHeightProperty, double.PositiveInfinity);
            grid.Measure(new Size(width, height));
            grid.Arrange(new Rect(0, 0, width, height));
            Dispatcher.UIThread.RunJobs();
            ThemeLooks.ExpandTemplates(grid);
            if (Rows(grid, window).Count >= wanted)
            {
                break;
            }

            height *= 2;
        }

        return restored;
    }

    private sealed class Restored(DataGrid grid, DataGridRowDetailsVisibilityMode mode, double? height, double? maxHeight) : IDisposable
    {
        public DataGridRowDetailsVisibilityMode Mode => mode;

        public void Dispose()
        {
            Put(Layoutable.HeightProperty, height);
            Put(Layoutable.MaxHeightProperty, maxHeight);
            if (grid.RowDetailsVisibilityMode != mode)
            {
                grid.SetCurrentValue(DataGrid.RowDetailsVisibilityModeProperty, mode);
            }

            grid.InvalidateMeasure();
            TopLevel.GetTopLevel(grid)?.UpdateLayout();
        }

        private void Put(StyledProperty<double> property, double? value)
        {
            if (value is { } set)
            {
                grid.SetCurrentValue(property, set);
            }
            else
            {
                grid.ClearValue(property);
            }
        }
    }

    private static void WriteRow(HtmlContext context, DataGrid grid, DataGridRow row, Cells cells, bool planned)
    {
        var (columns, sorts, details) = cells;
        var menu = DataGridParts.Menu(context, row);
        context.Plan.Literal("</td>");
        for (var index = 0; index < columns.Count; index++)
        {
            var column = columns[index];
            context.Plan.Literal("<td");
            DataGridHeaders.WriteSortKey(context, sorts[index], row.DataContext, planned);
            DataGridParts.WriteEditText(context, grid, column, row, planned);
            context.Plan.Literal(menu is null ? ">" : $" data-aioros-overlay data-aioros-context=\"{menu}\">");
            switch (column.GetCellContent(row))
            {
                case TextBlock text when column is DataGridTextColumn:
                    context.Plan.Value(text, TextBlock.TextProperty);
                    break;
                case Control content:
                    context.Plan.Literal("<div class=\"c\">");
                    context.Write(content, ParentKind.Single);
                    context.Plan.Literal("</div>");
                    break;
            }

            if (menu is not null && index == columns.Count - 1)
            {
                DataGridParts.WriteMenu(context, menu, row);
            }

            context.Plan.Literal("</td>");
        }

        if (Filled(grid, columns))
        {
            context.Plan.Literal("<td data-fill></td>");
        }

        DataGridParts.WriteDetails(context, grid, row, details, Span(grid, columns));
    }

    /// <summary>
    /// Whether the grid's columns leave room at its right, which Avalonia fills with a column of no content that carries the
    /// rows' backgrounds and lines: always for columns all of a fixed width, which keep it at any width of the grid (ITEMS-371).
    /// </summary>
    public static bool Filled(DataGrid grid, IReadOnlyList<DataGridColumn> columns) =>
        !columns.Any(column => column.Width.IsStar)
        && (columns.All(column => column.Width.IsAbsolute) || columns.Sum(column => column.ActualWidth) < grid.Bounds.Width - grid.BorderThickness.Left - grid.BorderThickness.Right - 1);

    /// <summary>The cells a row spans, its columns', the filler's and a grouped grid's indent.</summary>
    public static int Span(DataGrid grid, IReadOnlyList<DataGridColumn> columns) => columns.Count + (Filled(grid, columns) ? 1 : 0) + (DataGridParts.Indent(grid) > 0 ? 1 : 0);

    /// <summary>
    /// The table's look: its cells', its headers' from the first header Avalonia realized (its font, height, padding,
    /// colors, the text its content presenter shows and how that text is cut, and content alignment, and the room its template keeps at the right for the sort glyph and the separator),
    /// each header's separator as its template draws it, the grid's lines between rows and between columns, the frozen
    /// columns held at the left as the grid scrolls sideways, and, where a column sorts, the glyph of its direction.
    /// </summary>
    private static string TableClass(HtmlContext context, DataGrid grid, List<DataGridColumn> columns, List<DataGridColumnHeader?> headers, bool sorted)
    {
        var header = headers.FirstOrDefault(part => part is not null) ?? grid.GetVisualDescendants().OfType<DataGridColumnHeader>().FirstOrDefault(part => part.IsVisible);
        var padding = (header?.Padding ?? default) + new Thickness(0, 0, DataGridHeaders.GlyphRoom(header) + (header is { AreSeparatorsVisible: true } ? 1 : 0), 0);
        var css =
            "{border-collapse:collapse;border-spacing:0;table-layout:fixed;width:100%}" +
            "| :is(td,th){overflow:hidden;text-overflow:ellipsis;white-space:nowrap;text-align:left;vertical-align:middle}" +
            $"| thead th{{font-weight:{(int)(header?.FontWeight ?? global::Avalonia.Media.FontWeight.SemiBold)};font-size:{CssValues.Px(header?.FontSize ?? grid.FontSize)};height:{CssValues.Px(header?.Bounds.Height ?? 32)};padding:{Padding(header is null ? default : padding)};" +
            $"background:{CssValues.Brush(header?.Background) ?? DataGridLooks.Opaque(grid)};color:{CssValues.Brush(DataGridHeaders.Text(header)?.Foreground ?? header?.Foreground) ?? "inherit"}{Align(header)}{DataGridHeaders.Cut(header)}}}" +
            "| td>div.c{height:100%}" +
            DataGridHeaders.Separators(grid, headers) +
            (sorted ? DataGridHeaders.Glyphs(grid, header) : string.Empty) +
            DataGridLooks.Lines(grid) +
            DataGridParts.GroupRules(grid, padding) +
            DataGridLooks.Frozen(grid, columns);
        var name = "dg" + CssValues.Hash(css);
        context.Sheet.AddRule(name, string.Concat(css.Split('|').Select(rule => "." + name + rule)) + "\n");
        return name;
    }

    /// <summary>A header's text alignment, from its <c>HorizontalContentAlignment</c>, as its template's presenter places its content.</summary>
    private static string Align(DataGridColumnHeader? header) => header?.HorizontalContentAlignment switch
    {
        global::Avalonia.Layout.HorizontalAlignment.Center => ";text-align:center",
        global::Avalonia.Layout.HorizontalAlignment.Right => ";text-align:right",
        _ => string.Empty,
    };

    /// <summary>What a row's cells are written from: the visible columns, their sorts, and the grid's own details mode, which realizing every row's details sets aside while the rows are written.</summary>
    private readonly record struct Cells(IReadOnlyList<DataGridColumn> Columns, IReadOnlyList<DataGridSorting?> Sorts, DataGridRowDetailsVisibilityMode Details);

    public static string Padding(Thickness padding) =>
        $"{CssValues.Px(padding.Top)} {CssValues.Px(padding.Right)} {CssValues.Px(padding.Bottom)} {CssValues.Px(padding.Left)}";

    /// <summary>The columns' widths, each column whose cells the visitor edits in place marked <c>data-aioros-edit</c> for the grid module.</summary>
    private static string ColumnGroup(DataGrid grid, IReadOnlyList<DataGridColumn> columns)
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
    private static string Least(DataGrid grid, IReadOnlyList<DataGridColumn> columns) =>
        !columns.Any(static column => column.Width.IsStar) || columns.Any(static column => column.Width.IsAuto || column.Width.IsSizeToCells || column.Width.IsSizeToHeader)
            ? string.Empty
            : $" style=\"min-width:{CssValues.Px(DataGridParts.Indent(grid) + columns.Sum(column => column.Width.IsStar ? (column.MinWidth > 0 ? column.MinWidth : grid.MinColumnWidth) : column.Width.Value))}\"";
}
