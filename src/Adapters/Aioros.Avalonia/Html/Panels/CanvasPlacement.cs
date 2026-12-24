using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Panels;

/// <summary>
/// The place of a child in a canvas that holds an items control's items (its <c>ItemsPanel</c>), whose children are
/// HTML boxes rather than shapes: an absolutely positioned box at <c>Canvas.Left</c>, else <c>Canvas.Right</c>, and
/// <c>Canvas.Top</c>, else <c>Canvas.Bottom</c>, as Avalonia's <c>Canvas.ArrangeChild</c> places it, in the canvas's
/// positioned box. A side its container's style binds to the item (<c>&lt;Setter Property="Canvas.Left" Value="{Binding X}"/&gt;</c>)
/// is written in the inline style from the item, so each item takes its own place.
/// </summary>
internal static class CanvasPlacement
{
    public static bool HoldsItems(Canvas canvas) => canvas.GetVisualParent() is ItemsPresenter { TemplatedParent: ItemsControl };

    public static string Of(Control control) =>
        "position:absolute;"
        + Side(control, Side(control, Canvas.LeftProperty, Canvas.RightProperty), "left", "right")
        + Side(control, Side(control, Canvas.TopProperty, Canvas.BottomProperty), "top", "bottom");

    /// <summary>The sides of the control's place its container's style binds to the item, written in its inline style.</summary>
    public static IEnumerable<InlineSlot> Slots(Control control) =>
        control.GetVisualParent() is Canvas canvas && HoldsItems(canvas)
            ? new[] { Side(control, Canvas.LeftProperty, Canvas.RightProperty), Side(control, Canvas.TopProperty, Canvas.BottomProperty) }
                .Where(side => StyleBindings.Of(control, side) is not null)
                .Select(side => new InlineSlot(Name(side), side, ValueFormat.CssNumber, "px") { Styled = true })
            : [];

    /// <summary>The side that places the control on an axis: the near one when it is set, else the far one.</summary>
    private static AttachedProperty<double> Side(Control control, AttachedProperty<double> near, AttachedProperty<double> far) =>
        !double.IsNaN(control.GetValue(near)) || double.IsNaN(control.GetValue(far)) ? near : far;

    private static string Side(Control control, AttachedProperty<double> side, string near, string far)
    {
        if (StyleBindings.Of(control, side) is not null)
        {
            return string.Empty;
        }

        var value = control.GetValue(side);
        return $"{(Name(side) == far ? far : near)}:{CssValues.Px(double.IsNaN(value) ? 0 : value)};";
    }

    private static string Name(AvaloniaProperty side) => side.Name.ToLowerInvariant();
}
