using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Html.Templating;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// An <c>ItemsRepeater</c>, the virtualizing repeater of Avalonia's <c>Avalonia.Controls.ItemsRepeater</c> package: its
/// items in the window the page writes (<see cref="ListWindows"/>), realized through the repeater as its viewport would
/// realize them, laid out as its layout lays them: a <c>UniformGridLayout</c> as a CSS grid of as many columns of at least
/// <c>MinItemWidth</c> as fit, its rows at least <c>MinItemHeight</c> tall and never stretched over a taller viewer (ITEMS-372), a <c>StackLayout</c> as a stack, a
/// <c>WrapLayout</c> as a wrapping row, a layout of the app's where it arranged each element; a bound repeater is planned
/// as a repeat of its first item.
/// </summary>
internal static class RepeaterWriters
{
    public static void Write(HtmlContext context, ItemsRepeater repeater, ParentKind parent)
    {
        var count = repeater.ItemsSourceView?.Count ?? 0;
        var elements = Realized(repeater, count);
        Dispatcher.UIThread.RunJobs();
        repeater.UpdateLayout();
        for (var index = 0; index < elements.Count; index++)
        {
            if (repeater.GetElementIndex(elements[index]) == index)
            {
                context.Flags.Name(repeater, elements[index], "i", index);
            }
            else
            {
                context.Flags.Unname(elements[index]);
            }
        }

        var style = context.Box(repeater, parent);
        var kind = Layout(repeater.Layout, style);
        Room(repeater, style);
        if (kind == ParentKind.Arranged)
        {
            Arranged(context, repeater, style);
        }

        context.Plan.Literal($"<div role=\"list\" class=\"{context.Classes(repeater, null, style)}\">");
        var bound = LocalBindings.IsBound(repeater, ItemsRepeater.ItemsSourceProperty);
        if (context.Plan.Planning && context.Plan.BoundPath(repeater, ItemsRepeater.ItemsSourceProperty) is { } path)
        {
            Planned(context, repeater, elements, kind, path);
        }
        else
        {
            Written(context, repeater, elements, kind, bound);
            context.Plan.Literal(bound ? ListWindows.Tail(count) : string.Empty);
        }

        context.Plan.Literal("</div>");
    }

    /// <summary>
    /// The elements of the items in the window the page writes, the first asked for again last: each element asked for
    /// becomes the anchor the repeater's next measure starts from (<c>ViewportManager.OnMakeAnchor</c>), which only a
    /// rendered frame lets go, so the layout a resize runs next starts from the first item, as a window shown at its
    /// top does, not from the last, from which a reflowed <c>UniformGridLayout</c> throws (ENGINE-884).
    /// </summary>
    private static List<Control> Realized(ItemsRepeater repeater, int count)
    {
        var elements = Enumerable.Range(0, Math.Min(count, ListWindows.Current)).Select(index => Element(repeater, index)).ToList();
        if (elements.Count > 1)
        {
            repeater.GetOrCreateElement(0);
        }

        return elements;
    }

    /// <summary>
    /// The element of the item at <paramref name="index"/>, given the item as its data context: the element an earlier
    /// write realized is kept by the repeater for its index, and a command that replaced the item (<c>Patches[i] = …</c>)
    /// leaves it with the item it replaced, which Avalonia's layout, holding no such element, never shows (ENGINE-751).
    /// </summary>
    private static Control Element(ItemsRepeater repeater, int index)
    {
        var element = repeater.GetOrCreateElement(index);
        if (repeater.ItemsSourceView!.GetAt(index) is var item && item is not Control && !ReferenceEquals(element.DataContext, item))
        {
            element.SetCurrentValue(global::Avalonia.StyledElement.DataContextProperty, item);
        }

        return element;
    }

    private static void Planned(HtmlContext context, ItemsRepeater repeater, List<Control> elements, ParentKind kind, string path)
    {
        if (elements.Count == 0)
        {
            context.Plan.Fail("an empty ItemsRepeater: there is no item to learn the item template from");
            return;
        }

        context.Plan.Begin(elements[0].DataContext);
        context.Fields.EnterPlannedItem();
        Item(context, elements[0], kind);
        context.Fields.LeavePlannedItem();
        var body = context.Plan.End();
        TabOrder.Restart(context.Plan, repeater);
        context.Plan.Add(ItemIdentity.Keyed(context.Plan, new RepeatNode(PropertyPaths.Getter(path), body) { Source = SlotSpec.Bound(path), Windowed = true }, ItemIdentity.Path(repeater, elements[0].DataContext)));
    }

    private static void Written(HtmlContext context, ItemsRepeater repeater, List<Control> elements, ParentKind kind, bool bound)
    {
        var key = bound ? ItemIdentity.Getter(ItemIdentity.Path(repeater, elements.FirstOrDefault()?.DataContext)) : null;
        var outer = context.Fields.ItemKey;
        var mark = bound ? context.Fields.EnterList() : default;
        foreach (var element in elements)
        {
            if (bound)
            {
                context.EnterListItem(outer, key, element.DataContext);
            }

            Item(context, element, kind);
        }

        if (bound)
        {
            context.EnterItem(outer);
            context.Fields.LeaveList(mark);
        }
    }

    private static void Item(HtmlContext context, Control element, ParentKind kind)
    {
        context.Sheet.AddRule("li", ".li{display:contents}\n");
        context.Plan.Literal("<div role=\"listitem\" class=\"li\">");
        context.Write(element, kind);
        context.Plan.Literal("</div>");
    }

    /// <summary>The layout's CSS, and how its items are placed in it.</summary>
    private static ParentKind Layout(AttachedLayout? layout, StringBuilder style)
    {
        switch (layout)
        {
            case UniformGridLayout grid:
                var horizontal = grid.Orientation == Orientation.Horizontal;
                var width = CssValues.Px(Math.Max(grid.MinItemWidth, 0));
                var columns = grid.MaximumRowsOrColumns is > 0 and < int.MaxValue && horizontal
                    ? string.Create(CultureInfo.InvariantCulture, $"repeat(auto-fill,minmax(max({width},calc((100% - {grid.MaximumRowsOrColumns - 1} * {CssValues.Px(grid.MinColumnSpacing)}) / {grid.MaximumRowsOrColumns})),1fr))")
                    : $"repeat(auto-fill,minmax({width},{(grid.ItemsStretch == UniformGridLayoutItemsStretch.None ? width : "1fr")}))";
                style.Append(CultureInfo.InvariantCulture, $"display:grid;grid-template-columns:{columns};grid-auto-rows:{Rows(grid)};column-gap:{CssValues.Px(grid.MinColumnSpacing)};row-gap:{CssValues.Px(grid.MinRowSpacing)};align-content:start;");
                return ParentKind.Uniform;
            case WrapLayout wrap:
                style.Append(CultureInfo.InvariantCulture, $"display:flex;flex-wrap:wrap;flex-direction:{(wrap.Orientation == Orientation.Horizontal ? "row" : "column")};column-gap:{CssValues.Px(wrap.HorizontalSpacing)};row-gap:{CssValues.Px(wrap.VerticalSpacing)};align-items:flex-start;");
                return ParentKind.Wrap;
            case StackLayout { Orientation: Orientation.Horizontal } row:
                style.Append(CultureInfo.InvariantCulture, $"display:flex;flex-direction:row;column-gap:{CssValues.Px(row.Spacing)};");
                return ParentKind.Row;
            case StackLayout column:
                style.Append(CultureInfo.InvariantCulture, $"display:flex;flex-direction:column;row-gap:{CssValues.Px(column.Spacing)};");
                return ParentKind.Column;
            case null:
                style.Append("display:flex;flex-direction:column;");
                return ParentKind.Column;
            default:
                return ParentKind.Arranged;
        }
    }

    /// <summary>
    /// The width a uniform grid desires, which its CSS grid does not give a box sized by its content (LAYOUT-245):
    /// Avalonia's <c>UniformGridLayout</c> extent is the room it is given, or as many columns as fit it, however few its
    /// items, and every item in one row only when the room is infinite (<c>UniformGridLayout.cs:353-368</c>). A finite
    /// room is a contribution as wide as the viewport held to the parent's width, both less the repeater's margins; an infinite one lays the items in a row.
    /// </summary>
    private static void Room(ItemsRepeater repeater, StringBuilder style)
    {
        if (repeater.Layout is not UniformGridLayout { Orientation: Orientation.Horizontal } grid || !double.IsNaN(repeater.Width) || !double.IsInfinity(repeater.MaxWidth))
        {
            return;
        }

        style.Append(Unbounded(repeater)
            ? string.Create(CultureInfo.InvariantCulture, $"grid-template-columns:none;grid-auto-flow:column;grid-auto-columns:minmax({CssValues.Px(Math.Max(grid.MinItemWidth, 0))},1fr);")
            : string.Create(CultureInfo.InvariantCulture, $"width:calc(100vw - {CssValues.Px(repeater.Margin.Left + repeater.Margin.Right)});max-width:calc(100% - {CssValues.Px(repeater.Margin.Left + repeater.Margin.Right)});"));
    }

    /// <summary>
    /// Whether the repeater is measured with an infinite width: under a horizontal stack, a canvas or a scroll viewer that
    /// scrolls across, through the parents that hand their width on (a border, a presenter, a vertical stack, a panel).
    /// </summary>
    private static bool Unbounded(Control control)
    {
        for (var parent = control.GetVisualParent(); parent is Control held && double.IsNaN(held.Width); parent = held.GetVisualParent())
        {
            switch (held)
            {
                case StackPanel { Orientation: Orientation.Horizontal } or Canvas or ScrollViewer { HorizontalScrollBarVisibility: not global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled }:
                    return true;
                case Decorator or global::Avalonia.Controls.Presenters.ContentPresenter or StackPanel or ContentControl or Panel and not Grid and not DockPanel and not WrapPanel:
                    continue;
                default:
                    return false;
            }
        }

        return false;
    }

    /// <summary>
    /// The rows of a uniform grid: <c>MinItemHeight</c>, once it is not 0, is the items' height and holds every row to it, as
    /// Avalonia's <c>UniformGridLayoutState.SetSize</c> does; a uniformly stretched item grows with its width, and a zero
    /// height follows the items.
    /// </summary>
    private static string Rows(UniformGridLayout grid) =>
        grid.MinItemHeight != 0 && grid.ItemsStretch != UniformGridLayoutItemsStretch.Uniform
            ? CssValues.Px(Math.Max(grid.MinItemHeight, 0))
            : $"minmax({CssValues.Px(Math.Max(grid.MinItemHeight, 0))},auto)";

    /// <summary>
    /// A repeater laid out by a layout of the app's (a <c>VirtualizingLayout</c> or <c>NonVirtualizingLayout</c> of its
    /// own), whose <c>MeasureOverride</c> and <c>ArrangeOverride</c> the browser cannot run: written as a panel of the app's
    /// that arranges its children (LAYOUT-121), each element where the layout arranged it at the page's size and the repeater held to the size it arranged (LAYOUT-268); a bound
    /// repeater's items are the engine's to place for each render, and one without a width of its own warns that its
    /// places do not follow another width (LAYOUT-142).
    /// </summary>
    private static void Arranged(HtmlContext context, ItemsRepeater repeater, StringBuilder style)
    {
        var name = repeater.Layout!.GetType().Name;
        Panels.ArrangedPanels.LaidOut(repeater);
        var height = CssValues.Px(repeater.Bounds.Height);
        style.Append(CultureInfo.InvariantCulture, $"position:relative;isolation:isolate;height:{height};min-height:{height};min-width:{CssValues.Px(repeater.Bounds.Width)};");
        style.Append(double.IsNaN(repeater.Width) && repeater.HorizontalAlignment != HorizontalAlignment.Stretch ? $"width:{CssValues.Px(repeater.Bounds.Width)};" : string.Empty);
        if (context.Plan.Planning && LocalBindings.IsBound(repeater, ItemsRepeater.ItemsSourceProperty))
        {
            context.Plan.Fail($"an ItemsRepeater laid out by {name}, which places the items of a bound list in its ArrangeOverride, which the plan cannot run for each render's items");
        }

        if (double.IsNaN(repeater.Width))
        {
            context.Plan.Warn($"an ItemsRepeater laid out by {name} arranges its items in the layout's ArrangeOverride, which the browser cannot run, so the web places them where Avalonia arranges them at the page's size ({CssValues.Px(repeater.Bounds.Width)} wide) and they do not follow another width");
        }
    }
}
