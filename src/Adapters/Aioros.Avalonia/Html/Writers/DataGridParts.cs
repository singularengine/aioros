using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Data.Core;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// The parts of a data grid's rows besides their cells: the hidden cell that holds the row's radio, the headers of its
/// groups (Avalonia's <c>DataGridRowGroupHeader</c>: a chevron that folds the group's rows in the browser and makes the
/// header the current slot, as the desktop's fold does, through the header's radio in the grid's field; its key and its
/// count of items), each row's details (<c>RowDetailsTemplate</c>) in a row of its own under it, shown always or only
/// while the row is selected as <c>RowDetailsVisibilityMode</c> says, the text an editable cell's editing template starts
/// from, and the context menu a row's style gives it.
/// </summary>
internal static class DataGridParts
{
    private static readonly ConditionalWeakTable<DataGridColumn, EditPath> Learned = [];

    /// <summary>
    /// A row's markup: its class, and the hidden cell that holds its radio, which the row's body closes; the selected row
    /// is the current cell's (<c>data-aioros-current</c>), in its first column unless the server's grid holds another.
    /// </summary>
    public static ChoiceMarkup Markup(HtmlContext context, string row) =>
        new($"<tr class=\"{row}\"><td hidden>", $"<tr class=\"{row}\" aria-selected=\"true\" data-aioros-current><td hidden>", ItemParts.Input(context, multiple: false), "</tr>");

    /// <summary>The selected row's markup naming the current cell's column, when it is not the first.</summary>
    public static ChoiceMarkup Current(ChoiceMarkup markup, int column) =>
        column <= 0 ? markup : new(markup.Open, markup.SelectedOpen.Replace(" data-aioros-current>", string.Create(CultureInfo.InvariantCulture, $" data-aioros-current=\"{column}\">"), StringComparison.Ordinal), markup.Input, markup.Close);

    /// <summary>Whether the visitor edits the column's cells in place: a grid and column that are not read-only, a bound text column or a template column with an editing template.</summary>
    public static bool Editable(DataGrid grid, DataGridColumn column) =>
        !grid.IsReadOnly && !column.IsReadOnly && column switch
        {
            DataGridTextColumn => true,
            DataGridTemplateColumn { CellEditingTemplate: not null } => Path(column) is not null,
            _ => false,
        };

    /// <summary>
    /// The text an editing template starts from, as <c>data-aioros-edit</c>: the value its text box's text is bound to,
    /// which the cell's own text may show formatted (a sum as <c>2,540</c>, its formula as <c>=SUM(B2:B13)</c>).
    /// </summary>
    public static void WriteEditText(HtmlContext context, DataGrid grid, DataGridColumn column, DataGridRow row, bool planned)
    {
        if (column is not DataGridTemplateColumn || !Editable(grid, column) || Path(column) is not { } path)
        {
            return;
        }

        context.Plan.Literal(" data-aioros-edit=\"");
        if (planned)
        {
            var slot = Slots.Path(path);
            context.Plan.Add(new ValueNode(slot.Getter) { Source = slot.Spec });
        }
        else
        {
            context.Plan.Text(PlanValues.Format(PropertyPaths.Getter(path)(row.DataContext)));
        }

        context.Plan.Literal("\"");
    }

    /// <summary>The path a template column's editing text box binds its text to, learned once from the template built for no item.</summary>
    private static string? Path(DataGridColumn column) => Learned.GetValue(column, static column => new EditPath(Learn((DataGridTemplateColumn)column))).Bound;

    private static string? Learn(DataGridTemplateColumn column)
    {
        if (column.CellEditingTemplate?.Build(null) is not { } built)
        {
            return null;
        }

        return built.GetSelfAndLogicalDescendants().OfType<TextBox>().FirstOrDefault() is { } box
            && BindingOperations.GetBindingExpressionBase(box, TextBox.TextProperty) is IDescription { Description: { } path }
            && ElementBindings.IsSimplePath(path)
                ? path
                : null;
    }

    /// <summary>
    /// The headers of a grouped view's groups, each written before the first row of its group as the start of a body of
    /// its own (<c>&lt;tbody&gt;</c>), which its chevron folds: its look from the header Avalonia realized (its background,
    /// foreground, font and least height), its texts (the property's name, the key and the count of items) as its template
    /// shows them.
    /// </summary>
    /// <summary>
    /// Names each row by its index while a panel around is being written, as a list's item containers are named
    /// (<see cref="Variants.BrowserFlags.Name"/>): the grid recycles its rows for other items as a trace lays it out at another
    /// width, so a trace and the final write meet each item's cells under the same name (LAYOUT-261).
    /// </summary>
    public static void Name(HtmlContext context, DataGrid grid, List<DataGridRow> rows)
    {
        foreach (var row in rows)
        {
            context.Flags.Name(grid, row, "r", row.Index);
        }
    }

    public static Dictionary<DataGridRow, string> Groups(DataGrid grid, List<DataGridRow> rows, int columns)
    {
        var headers = new Dictionary<DataGridRow, string>();
        if (grid.ItemsSource is not DataGridCollectionView { GroupDescriptions.Count: > 0 })
        {
            return headers;
        }

        foreach (var (header, group) in Headers(grid))
        {
            if (First(group) is not { } item || rows.Find(row => ReferenceEquals(row.DataContext, item)) is not { } row)
            {
                continue;
            }

            headers[row] = headers.GetValueOrDefault(row) + Header(header, group, columns, CssValues.Encode(PlanValues.Format(group.Key)), Count(group));
        }

        return headers;
    }

    /// <summary>
    /// The header of a grouped grid's groups as a plan writes it for each group (<see cref="ChoiceNode.GroupHeader"/>),
    /// learned from the first group's header, its key's and its count's texts marked where they go, and checked against
    /// the next group's when there is one; nothing when the grid's view groups by more than one level, or when a text of
    /// the header shows its key or count in a way the plan cannot rebuild.
    /// </summary>
    public static string? GroupHeader(DataGrid grid, int columns)
    {
        if (grid.ItemsSource is not DataGridCollectionView { GroupDescriptions.Count: 1 } || Headers(grid).Take(2).ToList() is not [var (header, group), ..] realized)
        {
            return null;
        }

        var template = Header(header, group, columns, ChoiceNode.GroupKey.ToString(), ChoiceNode.GroupCount.ToString());
        return realized is [_, var (other, next)]
            && Header(other, next, columns, CssValues.Encode(PlanValues.Format(next.Key)), Count(next)) != Filled(template, next)
            ? null
            : template;
    }

    private static string Filled(string template, DataGridCollectionViewGroup group) =>
        template.Replace(ChoiceNode.GroupKey.ToString(), CssValues.Encode(PlanValues.Format(group.Key)), StringComparison.Ordinal)
            .Replace(ChoiceNode.GroupCount.ToString(), Count(group), StringComparison.Ordinal);

    private static string Count(DataGridCollectionViewGroup group) => group.ItemCount.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The header of each group of the grid's view, in the view's order: the one it shows for the group, or one it realized
    /// for the group and keeps hidden, as it does with the headers it recycles when a post refreshes its view into the
    /// groups it had; a header it holds for a group the view no longer has is none.
    /// </summary>
    private static IEnumerable<(DataGridRowGroupHeader Header, DataGridCollectionViewGroup Group)> Headers(DataGrid grid)
    {
        var realized = grid.GetVisualDescendants().OfType<DataGridRowGroupHeader>().ToList();
        foreach (var group in (grid.ItemsSource as DataGridCollectionView)?.Groups?.OfType<DataGridCollectionViewGroup>() ?? [])
        {
            var mine = realized.FindAll(header => ReferenceEquals(header.DataContext, group));
            if ((mine.Find(header => header.IsVisible) ?? mine.FirstOrDefault()) is { } header)
            {
                yield return (header, group);
            }
        }
    }

    /// <summary>A group's header, its key's text written as <paramref name="key"/> and its count's digits as <paramref name="count"/>.</summary>
    private static string Header(DataGridRowGroupHeader header, DataGridCollectionViewGroup group, int columns, string key, string count)
    {
        var shown = CssValues.Encode(PlanValues.Format(group.Key));
        var number = Count(group);
        var texts = header.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsVisible && !string.IsNullOrEmpty(text.Text))
            .Select(text => CssValues.Encode(text.Text) is var encoded && encoded == shown ? key : text.Name == "PART_ItemCountElement" ? encoded.Replace(number, count, StringComparison.Ordinal) : encoded)
            .DefaultIfEmpty(key);
        return new StringBuilder()
            .Append(CultureInfo.InvariantCulture, $"</tbody><tbody class=\"dgb\"><tr class=\"dgh\" data-aioros-group style=\"background:{CssValues.Brush(header.Background) ?? "transparent"};color:{CssValues.Brush(header.Foreground) ?? "inherit"};font-size:{CssValues.Px(header.FontSize)};height:{CssValues.Px(Math.Max(header.MinHeight, header.Bounds.Height))}\">")
            .Append(CultureInfo.InvariantCulture, $"<th colspan=\"{columns}\"><input type=\"radio\" hidden value=\"{DataGridPosts.Header}\" data-aioros-head><label><input type=\"checkbox\" checked hidden data-aioros-fold aria-label=\"{key}\"></label><span>{string.Join(" ", texts)}</span></th></tr>")
            .ToString();
    }

    /// <summary>The groups of a grid's view, each with its count of items, in the view's order (<see cref="ChoiceNode.Groups"/>); nothing for a view that is not grouped.</summary>
    public static ValueGetter GroupsGetter(SlotSpec spec, Runtime.Slots.MemberPaths paths)
    {
        var get = paths.Getter(spec.Path!);
        return scope => get(scope) is DataGridCollectionView { Groups: { } groups }
            ? groups.OfType<DataGridCollectionViewGroup>().Select(static group => new ItemGroup(group.Key, group.ItemCount)).ToList()
            : null;
    }

    public const string GroupsKind = "grid-groups";

    private static object? First(DataGridCollectionViewGroup group) =>
        group.Items.Cast<object?>().FirstOrDefault() switch
        {
            DataGridCollectionViewGroup inner => First(inner),
            var item => item,
        };

    /// <summary>
    /// The room a grouped grid keeps at the left of its column headers and rows, under its group headers: the sublevel
    /// indent of each level of groups (<c>DataGridRowGroupHeader.SublevelIndent</c>, 20 by default), by which Avalonia's
    /// grid places its headers and cells right of the group headers (Cellar's wines grouped by country); nothing for a
    /// grid that is not grouped.
    /// </summary>
    public static double Indent(DataGrid grid) =>
        grid.ItemsSource is DataGridCollectionView { GroupDescriptions.Count: var levels and > 0 }
            ? levels * (grid.GetVisualDescendants().OfType<DataGridRowGroupHeader>().FirstOrDefault()?.SublevelIndent ?? 20)
            : 0;

    /// <summary>
    /// The rules of a grouped grid's headers: the chevron Avalonia's template draws, open while the group shows its rows,
    /// the group's rows folded while it is closed, and the indent (<see cref="Indent"/>) its rows' hidden first cell and
    /// its first column header take.
    /// </summary>
    public static string GroupRules(DataGrid grid, Thickness padding)
    {
        if (grid.ItemsSource is not DataGridCollectionView { GroupDescriptions.Count: > 0 })
        {
            return string.Empty;
        }

        var indent = Indent(grid);
        var css = new StringBuilder("| tbody.dgb:has(>tr.dgh input[type=checkbox]:not(:checked))>tr:not(.dgh){display:none}| tr.dgh>th{text-align:left;font-weight:inherit;padding:0}| tr.dgh label{display:inline-block;width:12px;height:12px;margin:0 0 0 12px;vertical-align:middle;cursor:pointer;background:currentColor}| tr.dgh span{margin-left:16px}");
        css.Append(indent > 0 ? $"| tbody>tr:not(.dgh)>td[hidden]:first-child{{display:table-cell;padding:0}}| thead th:first-child{{padding-left:{CssValues.Px(padding.Left + indent)}}}" : string.Empty);
        foreach (var (state, key) in new[] { (":has(>input:not(:checked))", "DataGridRowGroupHeaderIconClosedPath"), (":has(>input:checked)", "DataGridRowGroupHeaderIconOpenedPath") })
        {
            if (grid.TryFindResource(key, grid.ActualThemeVariant, out var found) && found is Geometry glyph && Vectors.SkiaGeometry.Path(glyph) is { } path && glyph.Bounds is { Width: > 0, Height: > 0 } bounds)
            {
                var svg = $"<svg xmlns='http://www.w3.org/2000/svg' viewBox='{CssValues.Num(bounds.X)} {CssValues.Num(bounds.Y)} {CssValues.Num(bounds.Width)} {CssValues.Num(bounds.Height)}'><path d='{path.Data}'/></svg>";
                var mask = $"url(\"data:image/svg+xml,{Uri.EscapeDataString(svg)}\") right center/contain no-repeat";
                css.Append(CultureInfo.InvariantCulture, $"| tr.dgh label{state}{{-webkit-mask:{mask};mask:{mask}}}");
            }
        }

        return css.ToString();
    }

    /// <summary>
    /// A row's details, in a row of their own under it spanning its columns, as Avalonia's row shows its
    /// <c>DataGridDetailsPresenter</c> under its cells: written for every row, shown only under the selected one when the
    /// grid's mode is <c>VisibleWhenSelected</c>. The row gives its details their content's desired height, which holds the
    /// content's margins, plus those vertical margins again (<c>DataGridRow.DetailsContent_LayoutUpdated</c>), so the cell
    /// adds them as its padding (ITEMS-379).
    /// </summary>
    public static void WriteDetails(HtmlContext context, DataGrid grid, DataGridRow row, DataGridRowDetailsVisibilityMode mode, int columns)
    {
        if (grid.RowDetailsTemplate is null || mode == DataGridRowDetailsVisibilityMode.Collapsed
            || row.GetVisualDescendants().OfType<DataGridDetailsPresenter>().FirstOrDefault() is not { } presenter
            || presenter.Children.OfType<Control>().FirstOrDefault() is not { } content)
        {
            return;
        }

        var name = "dd" + CssValues.Hash(CssValues.Brush(presenter.Background) + mode);
        var hidden = mode == DataGridRowDetailsVisibilityMode.VisibleWhenSelected ? $"tr:not(:has(>td>input:checked))+.{name}{{display:none}}" : string.Empty;
        context.Sheet.AddRule(name, $".{name}{{background:{CssValues.Brush(presenter.Background) ?? "transparent"}}}.{name}>td{{padding:0;white-space:normal}}{hidden}\n");
        var again = content.Margin.Top + content.Margin.Bottom > 0 && double.IsNaN(content.Height) ? $" style=\"padding:{CssValues.Px(content.Margin.Top)} 0 {CssValues.Px(content.Margin.Bottom)}\"" : string.Empty;
        context.Plan.Literal(string.Create(CultureInfo.InvariantCulture, $"</tr><tr class=\"{name}\" data-aioros-detail><td colspan=\"{columns}\"{again}>"));
        context.Write(content, ParentKind.Single);
        context.Plan.Literal("</td>");
    }

    /// <summary>
    /// The editing templates of the grid's editable template columns, each written once after the table as a
    /// <c>&lt;template data-aioros-editor&gt;</c> of its column, its parts realized as Avalonia shows the template in a cell
    /// (its styles, its text box's theme and font) for no item, so it reads no model: the grid module shows a copy in the
    /// cell it edits, its text box holding the cell's <c>data-aioros-edit</c>, as Avalonia swaps a cell's content for the
    /// column's <c>CellEditingTemplate</c>. Its fields are inert, as the browser sends nothing from a template.
    /// </summary>
    public static void WriteEditors(HtmlContext context, DataGrid grid, IReadOnlyList<DataGridColumn> columns)
    {
        for (var index = 0; index < columns.Count; index++)
        {
            if (columns[index] is not DataGridTemplateColumn { CellEditingTemplate: { } template } || !Editable(grid, columns[index]) || template.Build(null) is not { } built)
            {
                continue;
            }

            built.DataContext = null;
            var at = index;
            Probes.With(grid, built, surface =>
            {
                if (surface is null)
                {
                    return;
                }

                var inert = context.Fields.Inert;
                context.Fields.Inert = true;
                try
                {
                    context.Plan.Literal(string.Create(CultureInfo.InvariantCulture, $"<template data-aioros-editor=\"{at}\">"));
                    context.Plan.WriteUnread(() => context.Write(surface, ParentKind.Single));
                    context.Plan.Literal("</template>");
                }
                finally
                {
                    context.Fields.Inert = inert;
                }
            });
        }
    }

    /// <summary>The popover of the context menu a row's style gives it, or nothing.</summary>
    public static string? Menu(HtmlContext context, DataGridRow row) => AttachedWriters.HasContextMenu(row) ? context.NextPopover() : null;

    public static void WriteMenu(HtmlContext context, string menu, DataGridRow row)
    {
        context.Sheet.AddRule("attached-menu", "[popover].cm{position:fixed;inset:auto;left:var(--aioros-x,0);top:var(--aioros-y,0);margin:0}\n");
        AttachedWriters.WriteContextMenu(context, menu, row);
    }

    /// <summary>The items a grid's view shows, as a list.</summary>
    public static IList Shown(DataGrid grid) => DataGridWriters.Items(grid);

    private sealed record EditPath(string? Bound);
}
