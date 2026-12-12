using System.Collections.Immutable;
using System.Globalization;
using Aioros.Avalonia.Controls;
using Aioros.Avalonia.Html;
using Aioros.Avalonia.Html.Variants;
using Aioros.Avalonia.Html.Writers;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Calendar = Avalonia.Controls.Calendar;

namespace Aioros.Avalonia.Forms;

/// <summary>
/// Every control of a page, its visual tree first, then what only its logical tree, its flyouts and its lists of controls
/// hold, each with its structural id, whether it and its ancestors up to the window are visible outside any bound list
/// (a button a post may press there, in a closed menu or a template too), and whether Avalonia shows it outside any
/// template (a field a post may name).
/// </summary>
internal sealed class PageTree
{
    private readonly Dictionary<Control, int> _ids = [];
    private readonly HashSet<Control> _shown = [];
    private readonly HashSet<Control> _visible = [];
    private readonly Dictionary<Control, int> _order = [];
    private readonly List<Control> _fields = [];
    private readonly List<Control> _buttons = [];

    private PageTree()
    {
    }

    public List<Control> Controls { get; } = [];

    /// <summary>The page's tree, or nothing when a list or a grid holds items the tree does not realize, whose fields only the write sees.</summary>
    public static PageTree? Of(Window window)
    {
        var tree = new PageTree();
        var seen = new HashSet<Visual>();
        var pending = new Stack<Place>();
        pending.Push(new Place(window, true, true));
        while (pending.TryPop(out var entry))
        {
            if (!seen.Add(entry.Visual))
            {
                continue;
            }

            if (entry.Visual is Control control && !tree.Take(control, entry, pending))
            {
                return null;
            }

            Children(entry, pending);
        }

        return tree;
    }

    /// <summary>Queues a visual's logical children, then its visual children, which the walk meets first.</summary>
    private static void Children(Place entry, Stack<Place> pending)
    {
        foreach (var child in ((ILogical)entry.Visual).LogicalChildren.OfType<Visual>().Reverse())
        {
            pending.Push(entry.Hidden(child));
        }

        var generated = entry.Visual is ItemsControl { ItemsSource: not null } or Calendar or CalendarItem;
        foreach (var child in entry.Visual.GetVisualChildren().Reverse())
        {
            pending.Push(generated ? new Place(child, false, false) : entry with { Visual = child, Visible = entry.Visible && child.IsVisible, Shown = entry.Shown && child.IsVisible });
        }
    }

    /// <summary>The field controls holding these ids, in the order of the page, or nothing when one is not found.</summary>
    public List<(Control Control, int Id)>? InOrder(List<int> ids)
    {
        var found = ids.Select(id => (Control: Field(id), Id: id)).ToList();
        return found.TrueForAll(static each => each.Control is not null) ? [.. found.Select(static each => (each.Control!, each.Id)).OrderBy(each => _order[each.Item1])] : null;
    }

    public int? Id(Control control) => _ids.TryGetValue(control, out var id) ? id : null;

    /// <summary>The one field control that holds the id, when it is shown; nothing when none or several do.</summary>
    public Control? Field(int id) => Single(_fields, id);

    /// <summary>The one button (a command source or a drop target) that holds the id, when it is visible outside any bound list.</summary>
    public Control? Button(int id) => Single(_buttons, id, _visible);

    private Control? Single(List<Control> controls, int id, HashSet<Control>? among = null)
    {
        var holders = controls.Where(control => _ids[control] == id).Take(2).ToList();
        return holders is [var single] && (among ?? _shown).Contains(single) ? single : null;
    }

    private bool Take(Control control, Place place, Stack<Place> pending)
    {
        if (!Realized(control))
        {
            return false;
        }

        if (control is ItemsControl { ItemsSource: not null } items)
        {
            foreach (var item in items.Items.OfType<Visual>())
            {
                pending.Push(place.Hidden(item));
            }
        }

        _order[control] = Controls.Count;
        Controls.Add(control);
        foreach (var hidden in Flyouts(control))
        {
            pending.Push(place.Hidden(hidden));
        }

        if (FieldIdentity.Of(control, null) is not { } id)
        {
            return true;
        }

        _ids[control] = id;
        if (place.Shown && control.TemplatedParent is null)
        {
            _shown.Add(control);
        }

        if (place.Visible)
        {
            _visible.Add(control);
        }

        if (FieldBinders.All.Any(binder => binder.Handles(control)))
        {
            _fields.Add(control);
        }

        if (control is ICommandSource || Drag.IsTarget(control))
        {
            _buttons.Add(control);
        }

        return true;
    }

    /// <summary>
    /// Whether every item of a list or a grid has its control in the tree, or is a control itself, which the walk then
    /// takes as not shown (a command bar's overflow); a combo box's options are never fields, nor a grid's that only shows texts.
    /// </summary>
    private static bool Realized(Control control) => control switch
    {
        ComboBox => true,
        DataGrid grid => grid.ItemsSource is null || !grid.ItemsSource.Cast<object>().Any() || Texts(grid),
        ItemsControl { ItemsSource: not null } list => list.ItemCount == list.GetRealizedContainers().Count() || list.Items.All(static item => item is Visual),
        _ => true,
    };

    /// <summary>
    /// Whether a grid only shows texts: read only, without row details, its columns text columns or template columns whose
    /// cell, built for the first item, holds only texts, panels, borders, images and shapes, so its rows hold no field and no button.
    /// </summary>
    public static bool Texts(DataGrid grid)
    {
        var first = grid.ItemsSource?.Cast<object?>().FirstOrDefault();
        return grid.IsReadOnly && grid.RowDetailsTemplate is null && grid.Columns.All(column => column switch
        {
            DataGridTextColumn => true,
            DataGridTemplateColumn { CellTemplate: { } template } => template.Build(first) is { } cell && cell.GetSelfAndLogicalDescendants().OfType<Control>().All(Inert),
            _ => false,
        });
    }

    private static bool Inert(Control control) =>
        control is TextBlock or Border or Panel or Image or global::Avalonia.Controls.Shapes.Shape or Viewbox && !FieldBinders.Writes(control);

    private static IEnumerable<Visual> Flyouts(Control control)
    {
        foreach (var flyout in new[] { FlyoutBase.GetAttachedFlyout(control), (control as Button)?.Flyout, control.ContextFlyout })
        {
            if (flyout is Flyout { Content: Visual content })
            {
                yield return content;
            }
            else if (flyout is MenuFlyout menu)
            {
                foreach (var item in menu.Items.OfType<Visual>())
                {
                    yield return item;
                }
            }
        }

        if (control.ContextMenu is { } menuControl)
        {
            yield return menuControl;
        }

        if (ToolTip.GetTip(control) is Visual tip)
        {
            yield return tip;
        }
    }

    /// <summary>Where the walk meets a visual: whether it and its ancestors are visible outside any bound list, and whether it stands in the shown tree.</summary>
    private sealed record Place(Visual Visual, bool Visible, bool Shown)
    {
        /// <summary>A visual only the logical tree, a flyout or a list of controls holds: visible as its owner is, never shown.</summary>
        public Place Hidden(Visual visual) => new(visual, Visible && visual.IsVisible, false);
    }
}
