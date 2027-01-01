using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Panels;

/// <summary>
/// A canvas that places controls, written as a positioned box whose every child is its own writer's box placed where
/// Avalonia's <c>Canvas.ArrangeChild</c> places it: absolutely, at <c>Canvas.Left</c>, else <c>Canvas.Right</c>, and
/// <c>Canvas.Top</c>, else <c>Canvas.Bottom</c>, its <c>DoubleTransition</c>s on those properties easing it as CSS
/// transitions (<see cref="MotionStyles"/>). A side bound to the model, by the child or by its container's style
/// (<c>&lt;Setter Property="Canvas.Left" Value="{Binding X}"/&gt;</c>), is written in the child's inline style, so the
/// plan writes each model's place. A child without a width of its own is as wide as its content on one line
/// (<c>width:max-content</c>), as <c>Canvas.MeasureOverride</c> measures every child with infinite room and
/// <c>Canvas.ArrangeChild</c> arranges it at its desired size (Avalonia 12.2.1 <c>src/Avalonia.Controls/Canvas.cs:147-157</c>),
/// where CSS would hold a positioned box to its containing block's width (CSS 2.1 10.3.7, LAYOUT-290). In a canvas that
/// flows right to left a child's left and right sides are swapped, as Avalonia mirrors the canvas's space whatever the
/// child's own direction (<see cref="MirroredFlows"/>). A canvas of
/// shapes alone, whose places are the page's, is a drawing instead (<see cref="Writers.CanvasWriters"/>).
/// </summary>
internal static class CanvasPlacement
{
    private static readonly AttachedProperty<double>[] Sides = [Canvas.LeftProperty, Canvas.TopProperty, Canvas.RightProperty, Canvas.BottomProperty];

    public static bool HoldsItems(Canvas canvas) => canvas.GetVisualParent() is ItemsPresenter { TemplatedParent: ItemsControl };

    /// <summary>
    /// Whether the canvas places its children as boxes: it holds an items control's items, or, outside a control
    /// template (whose code places its children at run time), a child that is not a shape or a child placed by a binding.
    /// </summary>
    public static bool Positions(Canvas canvas) =>
        HoldsItems(canvas) || (canvas.TemplatedParent is null && canvas.Children.Any(child => child.IsVisible && (child is not Shape || Sides.Any(side => Bound(child, side)))));

    /// <summary>Whether the panel's children paint above the siblings after it, as positioned boxes do: a canvas that places boxes, or an items control whose items one places.</summary>
    public static bool Raises(Control control) => control is Canvas canvas ? Positions(canvas) : control is ItemsControl { ItemsPanelRoot: Canvas };

    public static string Of(Control control) =>
        "position:absolute;"
        + Side(control, Side(control, Canvas.LeftProperty, Canvas.RightProperty))
        + Side(control, Side(control, Canvas.TopProperty, Canvas.BottomProperty))
        + (double.IsNaN(control.Width) && !Bound(control, Layoutable.WidthProperty) ? "width:max-content;" : string.Empty);

    /// <summary>The sides of the control's place bound to the model, by itself or by its container's style, written in its inline style.</summary>
    public static IEnumerable<InlineSlot> Slots(Control control) =>
        control.GetVisualParent() is Canvas canvas && Positions(canvas)
            ? new[] { Side(control, Canvas.LeftProperty, Canvas.RightProperty), Side(control, Canvas.TopProperty, Canvas.BottomProperty) }
                .Where(side => Bound(control, side))
                .Select(side => new InlineSlot(Name(control, side), side, ValueFormat.CssNumber, "px") { Styled = !LocalBindings.IsBound(control, side) })
            : [];

    private static bool Bound(AvaloniaObject control, AvaloniaProperty side) => LocalBindings.IsBound(control, side) || StyleBindings.Of(control, side) is not null;

    /// <summary>The side that places the control on an axis: the near one when it is set or bound, else the far one when it is.</summary>
    private static AttachedProperty<double> Side(Control control, AttachedProperty<double> near, AttachedProperty<double> far) =>
        !double.IsNaN(control.GetValue(near)) || Bound(control, near) || (double.IsNaN(control.GetValue(far)) && !Bound(control, far)) ? near : far;

    private static string Side(Control control, AttachedProperty<double> side)
    {
        if (Bound(control, side))
        {
            return string.Empty;
        }

        var value = control.GetValue(side);
        return $"{Name(control, side)}:{CssValues.Px(double.IsNaN(value) ? 0 : value)};";
    }

    /// <summary>The CSS inset a side is written as: <c>Canvas.Left</c> and <c>Canvas.Right</c> swapped where the canvas flows right to left, as Avalonia draws its children in its mirrored space (<see cref="MirroredFlows"/>).</summary>
    public static string Name(Control control, AvaloniaProperty side) => MirroredFlows.Side(side.Name.ToLowerInvariant(), MirroredFlows.Mirrored(control));
}
