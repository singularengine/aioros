using Aioros.Markup;
using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Panels;

internal static class PanelLayouts
{
    /// <summary>A panel's layout: the CSS it adds to its box, its base class and how its children are placed in it.</summary>
    public static (string Classes, ParentKind Kind) Of(Control control, StringBuilder style, StyleSheet sheet)
    {
        switch (control)
        {
            case StackPanel stack:
                var kept = Kept(Stack(stack.Orientation, stack.Spacing, stack is ReversibleStackPanel { ReverseOrder: true }, style), sheet);
                return (CssValues.Join(kept.Classes, StackOverlaps.Class(stack, sheet)), kept.Kind);
            case VirtualizingStackPanel virtualizing:
                Realize(virtualizing);
                return Kept(Stack(virtualizing.Orientation, 0, false, style), sheet);
            case RelativePanel relative:
                RelativePlacement.Layout(relative, style);
                return (string.Empty, ParentKind.Relative);
            case UniformGrid uniform:
                PanelSurfaces.LayoutUniform(uniform, style);
                return (Stacked(uniform, sheet), ParentKind.Uniform);
            case WrapPanel wrap:
                style.Append(CultureInfo.InvariantCulture, $"flex-direction:row;flex-wrap:wrap;align-content:flex-start;column-gap:{CssValues.Px(wrap.ItemSpacing)};row-gap:{CssValues.Px(wrap.LineSpacing)};");
                return ("c", ParentKind.Wrap);
            case Grid grid:
                return (GridTracks(grid, style, sheet), ParentKind.Grid);
            case FlexPanel flex:
                FlexBoxes.Layout(flex, style);
                return ("c", ParentKind.Flex);
            case ScrollViewer framed when ScrollFrames.Frame(framed) is { } frame:
                return (CssValues.Join(CssValues.Join(ScrollFrames.Layout(framed, frame, style, sheet), ScrollEnds.Layout(framed, sheet)), ScrollFades.Mark(framed, sheet)), ParentKind.Single);
            case ScrollViewer scroll:
                style.Append(ScrollFrames.Scrolls(scroll.HorizontalScrollBarVisibility) ? "overflow-x:auto;" : string.Empty);
                style.Append(ViewportShells.Overflow(scroll));
                style.Append(ScrollSnaps.Type(scroll));
                style.Append(ScrollFrames.Barless(scroll) ? "scrollbar-width:none;" : string.Empty);
                return (CssValues.Join(CssValues.Join(CssValues.Join("c", Across(scroll, sheet)), ScrollEnds.Layout(scroll, sheet)), ScrollFades.Mark(scroll, sheet)), ParentKind.Single);
            case Canvas:
                style.Append("position:relative;isolation:isolate;");
                return (string.Empty, ParentKind.Canvas);
            case Panel docked when DockAreas.Docks(docked):
                style.Append(DockAreas.Requeried(docked) ? $"display:grid;{SelfAlignment.Floor(docked)}grid-template:minmax(0,1fr)/minmax(0,1fr);" : string.Empty);
                if (!DockAreas.Requeried(docked))
                {
                    DockAreas.Layout(docked, style);
                }

                return (string.Empty, ParentKind.Dock);
            case Panel arranged when ArrangedPanels.ByCode(arranged):
                ArrangedPanels.Layout(arranged, style);
                return (string.Empty, ParentKind.Arranged);
            case Panel panel:
                Realize(panel);
                style.Append(CultureInfo.InvariantCulture, $"display:grid;{SelfAlignment.Floor(panel)}grid-template:minmax(0,1fr)/minmax(0,1fr);");
                return (string.Empty, ParentKind.Overlay);
            default:
                return ("c", ParentKind.Single);
        }
    }

    /// <summary>
    /// The class of a scroll viewer that scrolls sideways, whose content is at least as wide as it desires to be: Avalonia's
    /// <c>ScrollContentPresenter</c> measures the content with an unbounded width and arranges it at the larger of that
    /// width and the viewport's, so a row of fixed-width items scrolls instead of being squeezed (Lanes, ITEMS-374).
    /// </summary>
    private static string? Across(ScrollViewer scroll, StyleSheet sheet)
    {
        if (!ScrollFrames.Scrolls(scroll.HorizontalScrollBarVisibility))
        {
            return null;
        }

        sheet.AddRule("hscroll", ".c.sx>*{min-width:max-content}\n");
        return "sx";
    }

    private static string GridTracks(Grid grid, StringBuilder style, StyleSheet sheet)
    {
        var shared = SharedSizes.Of(grid);
        var sized = shared is null && ContentSizedStars.Apply(grid);
        style.Append(sized ? $"display:grid;{ContentSizedStars.Contribution(grid)}" : $"display:grid;{SelfAlignment.Floor(grid)}");
        style.Append(CultureInfo.InvariantCulture, $"grid-template-columns:{(sized ? ContentSizedStars.Tracks(grid) : null) ?? (shared ?? Tracks(grid.ColumnDefinitions.Select(static definition => (definition.Width, LocalBindings.IsBound(definition, ColumnDefinition.WidthProperty))), "c"))};");
        style.Append(CultureInfo.InvariantCulture, $"grid-template-rows:{Tracks(grid.RowDefinitions.Select(static definition => (definition.Height, LocalBindings.IsBound(definition, RowDefinition.HeightProperty))), "r")};");

        style.Append(grid.ColumnDefinitions.Count > 0 && grid.ColumnDefinitions.All(static definition => !definition.Width.IsStar) ? "justify-content:start;" : string.Empty);
        style.Append(grid.RowDefinitions.Count > 0 && grid.RowDefinitions.All(static definition => !definition.Height.IsStar) ? "align-content:start;" : string.Empty);
        style.Append(CultureInfo.InvariantCulture, $"column-gap:{CssValues.Px(grid.ColumnSpacing)};row-gap:{CssValues.Px(grid.RowSpacing)};");
        return CssValues.Join(Stacked(grid, sheet), grid.RowSpacing == 0 && grid.ColumnSpacing > 0 && Web.GetStackBelow(grid) is var stack && !double.IsNaN(stack) ? sheet.StackGap(stack, grid.ColumnSpacing) : null);
    }

    /// <summary>
    /// A grid's tracks, a bound one read from the custom property its inline style writes (<see cref="BoundStyles.Track"/>); an <c>Auto</c> column is <c>max-content</c>, as Avalonia's <c>Grid</c> measures the children of an
    /// <c>Auto</c> column with an unbounded width, so a text there takes its whole width (or its <c>MaxWidth</c>) and the
    /// column does not shrink to the grid as a CSS <c>auto</c> track does (LAYOUT-134).
    /// </summary>
    private static string Tracks(IEnumerable<(GridLength Length, bool Bound)> tracks, string axis)
    {
        var list = tracks.ToList();
        return list.Count == 0 ? BoxStyles.Tracks([]) : string.Join(' ', list.Select((track, index) => track.Bound ? $"var({BoundStyles.Track(axis, index)})" : track.Length.IsAuto && axis == "c" ? "max-content" : BoxStyles.Tracks([track.Length])));
    }

    private static string Stacked(Control grid, StyleSheet sheet) => Web.GetStackBelow(grid) is var stack && double.IsNaN(stack) ? string.Empty : sheet.StackBelow(stack, Edge(grid));

    /// <summary>Whether a grid is docked to a side of its dock panel rather than filling it, so stacking it only makes it taller.</summary>
    private static bool Edge(Control grid) =>
        grid.GetVisualParent() is DockPanel dock && !(dock.LastChildFill && ReferenceEquals(dock.Children.LastOrDefault(), grid));

    /// <summary>
    /// The rule of a horizontal stack (class <c>hs</c>) that keeps its children, and those of its items and tooltip hosts
    /// (<c>.tip</c>) written <c>display:contents</c>, at their width, as Avalonia's <c>StackPanel</c> measures each with an
    /// unbounded width (Rota's "Pass it on" button, which has a tooltip, kept on one line and clipped by its panel).
    /// </summary>
    private const string KeptChildren = ".c.hs>*,.c.hs>:is(.li,.tip,[style*=\"display:contents\"])>*,.c.hs>:is(.li,.tip,[style*=\"display:contents\"])>:is(.li,.tip,[style*=\"display:contents\"])>*{flex-shrink:0}\n";

    /// <summary>
    /// The rule of a vertical stack (class <c>ks</c>) that keeps its children, and those of its items written
    /// <c>display:contents</c>, at their height, as Avalonia's <c>StackPanel</c> measures each with an unbounded height, so
    /// a stack bounded by its slot (a star row, the viewport) lets them overflow instead of shrinking them (LAYOUT-107).
    /// </summary>
    private const string KeptRows = ".c.ks>*,.c.ks>:is(.li,.tip,[style*=\"display:contents\"])>*,.c.ks>:is(.li,.tip,[style*=\"display:contents\"])>:is(.li,.tip,[style*=\"display:contents\"])>*{flex-shrink:0}\n";

    /// <summary>A list's layout class with the one that overlaps its items when its panel is a stack with a negative spacing (<see cref="StackOverlaps"/>).</summary>
    public static string? Overlapped(string? classes, Panel? panel, StyleSheet sheet) => StackOverlaps.Class(panel, sheet) is { } overlap ? CssValues.Join(classes, overlap) : classes;

    /// <summary>The class, with its rule, that keeps the items of a list whose panel stacks them down at their height, as a stack panel's own children are kept; the list's element is the stack's.</summary>
    public static string KeepsRows(StyleSheet sheet)
    {
        sheet.AddRule("ks", KeptRows);
        return "c ks";
    }

    /// <summary>The class, with its rule, that keeps the items of a list whose panel stacks them across at their width, as a horizontal stack panel's own children are kept (Lanes' hours, ITEMS-374).</summary>
    public static string KeepsColumns(StyleSheet sheet)
    {
        sheet.AddRule("hs", KeptChildren);
        return "c hs";
    }

    /// <summary>
    /// A horizontal stack's layout with the shared class whose one rule keeps its children at their width, as Avalonia's
    /// <c>StackPanel</c> arranges each at its desired width whatever the room, so no child needs a style, and an element,
    /// of its own for it.
    /// </summary>
    private static (string Classes, ParentKind Kind) Kept((string Classes, ParentKind Kind) layout, StyleSheet sheet)
    {
        if (layout.Kind != ParentKind.Row)
        {
            sheet.AddRule("ks", KeptRows);
            return (layout.Classes + " ks", layout.Kind);
        }

        sheet.AddRule("hs", KeptChildren);
        return (layout.Classes + " hs", layout.Kind);
    }

    public static (string Classes, ParentKind Kind) Stack(Orientation orientation, double spacing, bool reverse, StringBuilder style)
    {
        var row = orientation == Orientation.Horizontal;
        style.Append((row, reverse) switch
        {
            (true, true) => "flex-direction:row-reverse;justify-content:flex-end;",
            (true, false) => "flex-direction:row;",
            (false, true) => "flex-direction:column-reverse;justify-content:flex-end;",
            _ => string.Empty,
        });
        style.Append(spacing > 0 ? string.Create(CultureInfo.InvariantCulture, $"gap:{CssValues.Px(spacing)};") : string.Empty);
        return ("c", row ? ParentKind.Row : ParentKind.Column);
    }

    public static void Realize(Panel panel)
    {
        if (panel is not (VirtualizingStackPanel or VirtualizingCarouselPanel) || panel.Children.Count > 0
            || panel.GetVisualParent() is not ItemsPresenter { TemplatedParent: ItemsControl items })
        {
            return;
        }

        var indexes = items is Carousel carousel
            ? carousel.SelectedIndex >= 0 && carousel.SelectedIndex < items.ItemCount ? [carousel.SelectedIndex] : []
            : Enumerable.Range(0, items.ItemCount);
        var generator = items.ItemContainerGenerator;
        foreach (var index in indexes)
        {
            var item = items.Items[index];
            var container = generator.NeedsContainer(item, index, out var recycleKey) ? generator.CreateContainer(item, index, recycleKey) : (Control)item!;
            generator.PrepareItemContainer(container, item, index);
            panel.Children.Add(container);
            generator.ItemContainerPrepared(container, item, index);
        }

        ThemeLooks.ExpandTemplates(panel);
    }
}
