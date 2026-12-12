using System.Collections.Immutable;
using Aioros.Avalonia.Controls;
using Aioros.Avalonia.Html;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Html.Templating;
using Aioros.Avalonia.Html.Writers;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Forms;

/// <summary>
/// The fields of a post that names fields its page numbers in write order, or that carries the mark of the page's lists
/// (<see cref="FieldLookup"/>): a table's header fields, then for each row, as its item of the bound list, its cells'
/// fields, column by column, the shown columns in their order, as <see cref="CollectionWriters"/> writes them, with the
/// list's place in the region's shape. The lookup holds every field of the page's tables and each other field the post
/// names, in the order of the page, and stands only when the post's own mark of the lists (their items, their buttons,
/// and the number of the first field in them) is the one the lookup computes and each name the post carries stands for one
/// of its fields. A table the walk cannot number exactly (a button, a nested list, a hidden or templated field in a
/// header or a cell, a theme of its own) and a button numbered in write order are left to the page's write. A grid that only
/// shows texts (<see cref="PageTree.Texts"/>) is a list without fields, which marks the region's lists as having one.
/// </summary>
internal static class ListedFields
{
    private static readonly string Shape = PlanForms.ShapeName(ViewTarget.Page);

    /// <summary>
    /// Realizes every item of the page's tables and list boxes, bound or written in the XAML, as their writes do
    /// (<see cref="ItemParts.Containers"/>), so a post binds their selection into realized items: an item a virtualizing
    /// panel has not realized keeps its own <c>IsSelected</c>, which selects it again once the write realizes it.
    /// </summary>
    public static void Realize(Window window)
    {
        foreach (var list in window.GetVisualDescendants().OfType<ItemsControl>().Where(static list => list is TableView or ListBox).ToList())
        {
            ItemParts.Containers(list);
        }
    }

    public static FormFields? Of(PageTree tree, ImmutableDictionary<string, string> form)
    {
        var tokens = form.Keys.Where(static name => name.StartsWith('f')).Select(static name => name[1..]).ToList();
        var pressed = form.GetValueOrDefault(PlanForms.ButtonField)?.Split('|')[0];
        if (form.Keys.Any(static name => !name.StartsWith('f') && name is not PlanForms.ButtonField and not PlanForms.ChangeField && name != Shape && !PlanForms.IsState(name))
            || (pressed is not null && FieldLookup.Structural(pressed) is null)
            || Walk(tree, [.. tokens.Select(FieldLookup.Structural).OfType<int>()]) is not { } found)
        {
            return null;
        }

        var indexes = Enumerable.Range(0, found.Count).ToList();
        var named = tokens.Append(form.GetValueOrDefault(PlanForms.ChangeField)).Where(static token => token is { Length: > 0 }).ToList();
        return found.Shape() == form.GetValueOrDefault(Shape, string.Empty)
            && named.TrueForAll(token => indexes.Exists(index => found.Named(index, token)))
            && (pressed is null || FieldLookup.Pressed(tree, found, (pressed, FieldLookup.Structural(pressed)!.Value, form[PlanForms.ButtonField])))
            && tree.Controls.TrueForAll(control => control.TemplatedParent is not null || found.Contains(control) || FieldLookup.Keeps(control))
            ? found
            : null;
    }


    /// <summary>The page's tables' fields and the named fields outside them, in the order of the page; nothing when a table cannot be numbered.</summary>
    private static FormFields? Walk(PageTree tree, HashSet<int> structural)
    {
        var found = new FormFields();
        var tables = new List<TableView>();
        foreach (var control in tree.Controls.Where(control => !tables.Exists(table => control.GetVisualAncestors().Contains(table))))
        {
            if (control is DataGrid { ItemsSource: not null } grid && LocalBindings.IsBound(grid, DataGrid.ItemsSourceProperty))
            {
                found.LeaveList(found.EnterList());
            }
            else if (control is TableView { ItemsSource: not null } table)
            {
                if (!Add(found, table))
                {
                    return null;
                }

                tables.Add(table);
            }
            else if (tree.Id(control) is { } id ? structural.Contains(id) && (!ReferenceEquals(tree.Field(id), control) || found.Add(control) != id) : Numbered(control))
            {
                return null;
            }
        }

        return found;
    }

    /// <summary>Whether the write numbers the control as a field in write order: a field of an item of a list other than a table's, which the walk does not number.</summary>
    private static bool Numbered(Control control) => control.TemplatedParent is null && FieldBinders.Writes(control);

    /// <summary>Adds a table's fields as the write numbers them; false when only the write can.</summary>
    private static bool Add(FormFields found, TableView table)
    {
        var columns = table.Columns.Where(static column => column.IsVisible).ToList();
        if (!FluentThemes.Owns(table, typeof(TableView)) || !Headers(found, table, columns))
        {
            return false;
        }

        return Rows(found, table, columns);
    }

    /// <summary>Adds the rows' fields, each row an item of the bound list with its key, as the write numbers them.</summary>
    private static bool Rows(FormFields found, TableView table, List<TableViewColumn> columns)
    {
        var containers = ItemParts.Containers(table);
        var bound = LocalBindings.IsBound(table, ItemsControl.ItemsSourceProperty);
        var key = bound ? ItemIdentity.Getter(ItemIdentity.Path(table, containers.Count == 0 ? null : containers[0].DataContext)) : null;
        var mark = bound ? found.EnterList() : default;
        var outer = found.ItemKey;
        foreach (var container in containers)
        {
            Item(found, bound, outer, key, container);
            var cells = Cells(found, container, columns);
            found.ItemKey = outer;
            if (!cells)
            {
                return false;
            }
        }

        if (bound)
        {
            found.LeaveList(mark);
        }

        return true;
    }

    /// <summary>Starts a row as an item of the bound list, its key in the names of its fields and in the shape, as the write's <c>EnterListItem</c> does.</summary>
    private static void Item(FormFields found, bool bound, UInt128? outer, ValueGetter? key, Control container)
    {
        if (bound)
        {
            found.ItemKey = key is null ? outer : ItemKeys.Combine(outer, key(container.DataContext));
            found.ListItem(key is null ? null : found.ItemKey);
        }
    }

    private static bool Headers(FormFields found, TableView table, List<TableViewColumn> columns)
    {
        var headers = table.GetVisualDescendants().OfType<TableViewColumnHeader>().ToList();
        return columns.TrueForAll(column => headers.Find(header => header.Column == column) is { } header
            ? Content(found, TableColumns.Presenter(header)?.Child)
            : column.Header is not Control);
    }

    private static bool Cells(FormFields found, Control container, List<TableViewColumn> columns)
    {
        var cells = container.GetVisualDescendants().OfType<TableViewCell>().ToList();
        return columns.TrueForAll(column => column.CellTemplate is null || cells.Find(cell => cell.Column == column) is not { } cell || Content(found, TableColumns.Presenter(cell)?.Child));
    }

    /// <summary>
    /// Adds the fields of a header's or a cell's content in the order of its tree; false when it holds anything else a post
    /// names (a button, a drop target, a list, a flyout) or a field the write might not write (one hidden there or by an ancestor up to the window); a template's parts are written by their control.
    /// </summary>
    private static bool Content(FormFields found, Control? content)
    {
        foreach (var control in content?.GetSelfAndVisualDescendants().OfType<Control>().Where(static control => control.TemplatedParent is null) ?? [])
        {
            var field = FieldBinders.Writes(control);
            if ((control is ICommandSource source && (!field || source.Command is not null)) || Drag.IsTarget(control) || control is ItemsControl { ItemsSource: not null } || Flyouts(control)
                || (field && !Shown(control)))
            {
                return false;
            }

            if (field)
            {
                found.Add(control);
            }
        }

        return true;
    }

    /// <summary>Whether the control and every visual ancestor up to its window are visible, as the write needs to write it; the window itself is never shown on the engine.</summary>
    private static bool Shown(Control control)
    {
        for (Visual? visual = control; visual is not null; visual = visual.GetVisualParent())
        {
            if (visual is Window)
            {
                return true;
            }

            if (!visual.IsVisible)
            {
                return false;
            }
        }

        return false;
    }

    private static bool Flyouts(Control control) =>
        FlyoutBase.GetAttachedFlyout(control) is not null || control.ContextFlyout is not null || control.ContextMenu is not null || ToolTip.GetTip(control) is Visual;
}
