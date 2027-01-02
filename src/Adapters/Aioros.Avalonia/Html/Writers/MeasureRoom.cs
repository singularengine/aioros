using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// Whether Avalonia measures a control with unbounded room along an axis, read from the tree rather than from a layout
/// pass, which a compiled page may not have had: the first ancestor that bounds the axis (a length or a maximum of its
/// own, a grid's fixed column or row, the window) gives room, and the first that measures its children without bounds
/// along it (a stack panel along its orientation, a canvas, a viewbox, a scrolling presenter, a grid's automatic tracks)
/// gives none, as their <c>MeasureOverride</c>s do.
/// </summary>
internal static class MeasureRoom
{
    public static bool Unbounded(Control control, bool horizontal)
    {
        Visual child = control;
        for (var parent = control.GetVisualParent(); parent is not null; child = parent, parent = parent.GetVisualParent())
        {
            if (child is Layoutable sized && child != control && Bounds(sized, horizontal))
            {
                return false;
            }

            if (Opens(parent, child, horizontal) is { } open)
            {
                return open;
            }
        }

        return false;
    }

    /// <summary>
    /// The length of the first ancestor that bounds the axis with a length or a maximum of its own, or of a grid's fixed
    /// tracks, where Avalonia measures the control with room: the most room it can be given, which a parent the browser
    /// sizes by its content is clamped to as Avalonia's is; NaN where the room comes from the window, from the model or none is given.
    /// </summary>
    public static double Bound(Control control, bool horizontal)
    {
        Visual child = control;
        for (var parent = control.GetVisualParent(); parent is not null; child = parent, parent = parent.GetVisualParent())
        {
            if (child is Layoutable sized and not TopLevel && child != control && Bounds(sized, horizontal))
            {
                return Length(sized, horizontal);
            }

            if (Opens(parent, child, horizontal) is { } open)
            {
                return open ? double.NaN : Fixed(parent, child, horizontal);
            }
        }

        return double.NaN;
    }

    private static double Length(Layoutable sized, bool horizontal) =>
        LocalBindings.IsBound(sized, horizontal ? Layoutable.WidthProperty : Layoutable.HeightProperty) || LocalBindings.IsBound(sized, horizontal ? Layoutable.MaxWidthProperty : Layoutable.MaxHeightProperty) ? double.NaN
        : (horizontal ? sized.Width : sized.Height) is var length && double.IsNaN(length) ? (horizontal ? sized.MaxWidth : sized.MaxHeight) : length;

    private static double Fixed(Visual parent, Visual child, bool horizontal) =>
        parent is Grid grid && child is Control cell
            ? (horizontal ? grid.ColumnDefinitions.Select(static column => column.Width).ToList() : grid.RowDefinitions.Select(static row => row.Height).ToList())
                .Skip(Math.Max(0, horizontal ? Grid.GetColumn(cell) : Grid.GetRow(cell))).Take(Math.Max(1, horizontal ? Grid.GetColumnSpan(cell) : Grid.GetRowSpan(cell)))
                .Where(static length => length.IsAbsolute).Sum(static length => length.Value)
            : double.NaN;

    /// <summary>
    /// The width below which a grid the control's height comes from stacks its cells (<c>a:Web.StackBelow</c>), or NaN:
    /// below it the grid's rows are sized by their content, so the control is measured with unbounded height there, as
    /// Avalonia measures a vertical stack's children, unless an ancestor between them bounds the height.
    /// </summary>
    public static double StackedBelow(Control control)
    {
        Visual child = control;
        for (var parent = control.GetVisualParent(); parent is not null; child = parent, parent = parent.GetVisualParent())
        {
            if (child is Layoutable sized && child != control && Bounds(sized, horizontal: false))
            {
                return double.NaN;
            }

            if (parent is Grid grid && Markup.Web.GetStackBelow(grid) is var below && !double.IsNaN(below))
            {
                return below;
            }

            if (Opens(parent, child, horizontal: false) is not null)
            {
                return double.NaN;
            }
        }

        return double.NaN;
    }

    private static bool Bounds(Layoutable layoutable, bool horizontal) =>
        horizontal ? !double.IsNaN(layoutable.Width) || !double.IsInfinity(layoutable.MaxWidth) : !double.IsNaN(layoutable.Height) || !double.IsInfinity(layoutable.MaxHeight);

    /// <summary>
    /// Whether a parent measures a child without bounds along the axis (true), within its own fixed room (false), or within
    /// the room it was given (null). A scroll presenter whose content scrolls itself, a carousel's or a virtualizing list's
    /// panel, measures it within its own room and leaves the scrolling to it (Avalonia 12.2.1
    /// <c>src/Avalonia.Controls/Presenters/ScrollContentPresenter.cs:422-427</c>, <c>:870-872</c>), also once the writer has
    /// realized the list's items in a stack (<see cref="Panels.RealizedItems"/>); a carousel's panel measures each slide
    /// within the carousel's room, not along a stack (<c>VirtualizingCarouselPanel.MeasureOverride</c>; LAYOUT-289).
    /// </summary>
    private static bool? Opens(Visual parent, Visual child, bool horizontal) => parent switch
    {
        StackPanel { TemplatedParent: Carousel } => null,
        StackPanel stack => (stack.Orientation == Orientation.Horizontal) == horizontal ? true : null,
        VirtualizingStackPanel stack => (stack.Orientation == Orientation.Horizontal) == horizontal ? true : null,
        Canvas or Viewbox => true,
        ScrollContentPresenter presenter when SelfScrolled(presenter) => null,
        ScrollContentPresenter presenter => (horizontal ? presenter.CanHorizontallyScroll : presenter.CanVerticallyScroll) ? true : null,
        Grid grid when child is Control cell => Track(grid, cell, horizontal),
        _ => null,
    };

    private static bool SelfScrolled(ScrollContentPresenter presenter) =>
        presenter.Child is ILogicalScrollable { IsLogicalScrollEnabled: true } or ItemsPresenter { TemplatedParent: ItemsControl { ItemsPanel: Panels.RealizedItems } };

    private static bool? Track(Grid grid, Control cell, bool horizontal)
    {
        var lengths = horizontal
            ? grid.ColumnDefinitions.Select(static column => column.Width).ToList()
            : grid.RowDefinitions.Select(static row => row.Height).ToList();
        if (lengths.Count == 0)
        {
            return null;
        }

        var first = Math.Clamp(horizontal ? Grid.GetColumn(cell) : Grid.GetRow(cell), 0, lengths.Count - 1);
        var spanned = lengths.Skip(first).Take(Math.Max(1, horizontal ? Grid.GetColumnSpan(cell) : Grid.GetRowSpan(cell))).ToList();
        return spanned.Exists(static length => length.IsAbsolute) ? false : spanned.Exists(static length => length.IsStar) ? null : true;
    }
}
