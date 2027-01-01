using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Markup;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Panels;

internal static class DockAreas
{
    /// <summary>Whether a panel is written as a <c>DockPanel</c>: one, or a library's panel that asks for it with <c>a:Web.Layout="Dock"</c>.</summary>
    public static bool Docks(Panel panel) => panel is DockPanel || Web.GetLayout(panel) == "Dock";

    private static readonly global::Avalonia.AttachedProperty<Border?> TracksProperty =
        global::Avalonia.AvaloniaProperty.RegisterAttached<Panel, Panel, Border?>("AiorosDockTracks");

    /// <summary>
    /// Whether a dock panel is a container that its own width queries restyle: CSS queries a container's descendants only,
    /// never the container, so its tracks, which its children's docks give, are an element inside it (LAYOUT-141).
    /// </summary>
    public static bool Requeried(Panel panel) => Variants.ContainerQueries.All(panel).Any();

    /// <summary>The stand-in the tracks element of a requeried dock panel is traced by, one per panel, so its look varies with the panel's queries as a descendant's does.</summary>
    public static Border Tracks(Panel panel)
    {
        if (panel.GetValue(TracksProperty) is { } tracks)
        {
            return tracks;
        }

        var made = new Border();
        panel.SetValue(TracksProperty, made);
        return made;
    }

    /// <summary>
    /// The mark of a dock panel with two children or more docked on one axis (<c>data-aioros-dock</c>, its counts of left,
    /// right, top and bottom children), whose tracks the fit module sizes where the docked children do not fit: Avalonia's
    /// <c>DockPanel</c> measures and arranges each docked child at the smaller of its desired size and the room the
    /// children before it left (<c>DockPanel.cs:125-207</c>, <c>:215-273</c>), so the first takes what it wants and the
    /// later ones the rest, where a grid shares the free room among its tracks equally (CSS Grid 1 §12.6, LAYOUT-292). A
    /// panel a container query restyles keeps its tracks in an element of its own, and one whose child claims the rest
    /// gives the room to that child, so neither is marked.
    /// </summary>
    public static string Shares(Control control)
    {
        if (control is not Panel panel || !Docks(panel) || Requeried(panel) || ViewportShells.Claimant(panel, down: false) >= 0 || ViewportShells.Claimant(panel, down: true) >= 0)
        {
            return string.Empty;
        }

        var (top, left, right, bottom) = Counts(panel, panel.Children.Count);
        return left + right < 2 && top + bottom < 2 ? string.Empty : string.Create(CultureInfo.InvariantCulture, $" data-aioros-dock=\"{left} {right} {top} {bottom}\"");
    }

    public static void Layout(Panel panel, StringBuilder style)
    {
        var columns = Tracks(panel, Dock.Left, Dock.Right, ViewportShells.Claimant(panel, down: false));
        var rows = Tracks(panel, Dock.Top, Dock.Bottom, ViewportShells.Claimant(panel, down: true));
        style.Append(CultureInfo.InvariantCulture, $"display:grid;{SelfAlignment.Floor(panel)}grid-template-columns:{columns};grid-template-rows:{rows};");
        if (panel is DockPanel dock)
        {
            style.Append(CultureInfo.InvariantCulture, $"column-gap:{CssValues.Px(dock.HorizontalSpacing)};row-gap:{CssValues.Px(dock.VerticalSpacing)};");
        }
    }

    public static string Area(Control child)
    {
        if (child.GetVisualParent() is not Panel panel || !Docks(panel))
        {
            return string.Empty;
        }

        var index = panel.Children.IndexOf(child);
        var (top, left, right, bottom) = Counts(panel, panel.Children.Count);
        var (topBefore, leftBefore, rightBefore, bottomBefore) = Counts(panel, index);
        var (rowStart, rowEnd) = (topBefore + 1, top + bottom + 2 - bottomBefore);
        var (columnStart, columnEnd) = (leftBefore + 1, left + right + 2 - rightBefore);
        switch (Side(panel, index))
        {
            case Dock.Top:
                rowEnd = rowStart + 1;
                break;
            case Dock.Bottom:
                rowStart = rowEnd - 1;
                break;
            case Dock.Left:
                columnEnd = columnStart + 1;
                break;
            case Dock.Right:
                columnStart = columnEnd - 1;
                break;
            default:
                break;
        }

        return string.Create(CultureInfo.InvariantCulture, $"grid-area:{rowStart}/{columnStart}/{rowEnd}/{columnEnd};{Unspaced(panel, child, index)}");
    }

    /// <summary>
    /// Without a filling child, the grid's free track between the sides would add one spacing more than Avalonia, which
    /// takes the spacing after the last docked child off: the child next to that track gives it back through a negative
    /// margin, the last top child (or else the innermost bottom one) vertically and the last left child (or else the
    /// innermost right one) horizontally, so the panel's content is as tall and wide as Avalonia measures it and a free
    /// track keeps its place.
    /// </summary>
    private static string Unspaced(Panel panel, Control child, int index)
    {
        if (panel is not DockPanel dock || Side(panel, panel.Children.Count - 1) is null)
        {
            return string.Empty;
        }

        var sides = Enumerable.Range(0, panel.Children.Count).Select(at => Side(panel, at)).ToList();
        var style = new StringBuilder();
        if (dock.VerticalSpacing > 0 && Inner(sides, Dock.Top, Dock.Bottom) is var (vertical, top) && vertical == index)
        {
            style.Append(CultureInfo.InvariantCulture, $"margin-{(top ? "bottom" : "top")}:{CssValues.Px((top ? child.Margin.Bottom : child.Margin.Top) - dock.VerticalSpacing)};");
        }

        if (dock.HorizontalSpacing > 0 && Inner(sides, Dock.Left, Dock.Right) is var (horizontal, left) && horizontal == index)
        {
            style.Append(CultureInfo.InvariantCulture, $"margin-{(left ? "right" : "left")}:{CssValues.Px((left ? child.Margin.Right : child.Margin.Left) - dock.HorizontalSpacing)};");
        }

        return style.ToString();
    }

    /// <summary>The child next to the free track on an axis: the last docked at its start, or else the last docked at its end; -1 for none.</summary>
    private static (int Index, bool Start) Inner(List<Dock?> sides, Dock start, Dock end) =>
        sides.LastIndexOf(start) is >= 0 and var first ? (first, true) : (sides.LastIndexOf(end), false);

    private static Dock? Side(Panel panel, int index) =>
        (panel as DockPanel)?.LastChildFill != false && index == panel.Children.Count - 1 ? null : DockPanel.GetDock(panel.Children[index]);

    private static (int Top, int Left, int Right, int Bottom) Counts(Panel panel, int count)
    {
        var sides = Enumerable.Range(0, count).Select(index => Side(panel, index)).ToList();
        return (sides.Count(side => side == Dock.Top), sides.Count(side => side == Dock.Left), sides.Count(side => side == Dock.Right), sides.Count(side => side == Dock.Bottom));
    }

    /// <summary>
    /// A docked child's track: as wide as the child where it fits, and never more than the room left to it where it does
    /// not, as Avalonia's <c>DockPanel</c> arranges a docked child at the smaller of its desired size and the room the
    /// children before it left (LAYOUT-283), where an <c>auto</c> track's minimum is its child's min-content width.
    /// </summary>
    private const string SideTrack = "minmax(0,max-content)";

    /// <summary>
    /// The tracks on one axis: one per child docked at its start, the free track, one per child docked at its end from the
    /// innermost out; a child that claims the rest (<see cref="ViewportShells.Claimant"/>) takes the free room, and the
    /// children after it, the free track included, get none, as Avalonia measures them with the room left.
    /// </summary>
    private static string Tracks(Panel panel, Dock start, Dock end, int claimant)
    {
        string Track(int index) => claimant < 0 || index < claimant ? SideTrack : index == claimant ? "1fr" : "0px";
        var sides = Enumerable.Range(0, panel.Children.Count).Select(index => (Index: index, Side: Side(panel, index))).ToList();
        return string.Join(' ', sides.Where(entry => entry.Side == start).Select(entry => Track(entry.Index))
            .Append(claimant < 0 ? "minmax(0,1fr)" : "0px")
            .Concat(sides.Where(entry => entry.Side == end).Reverse().Select(entry => Track(entry.Index))));
    }
}
