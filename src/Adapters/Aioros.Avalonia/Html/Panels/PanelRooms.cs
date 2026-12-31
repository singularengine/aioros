using Aioros.Avalonia.Plans;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Aioros.Avalonia.Html.Panels;

internal static class PanelRooms
{
    /// <summary>
    /// The largest width of a wrap or relative panel's child without a width or a maximum of its own: the room the panel
    /// measures it with less its margins, as Avalonia's <c>WrapPanel</c> and <c>RelativePanel</c> measure each child in
    /// their room and <c>Layoutable.MeasureCore</c> never desires more than that room (LAYOUT-282, LAYOUT-284), where a
    /// flex item or a positioned box is never narrower than its min-content width; null for any other child.
    /// </summary>
    public static string? Clamp(Control control, ParentKind parent) =>
        parent is ParentKind.Wrap or ParentKind.Relative && double.IsNaN(control.Width) && double.IsPositiveInfinity(control.MaxWidth)
        && !LocalBindings.IsBound(control, Layoutable.WidthProperty) && !LocalBindings.IsBound(control, Layoutable.MaxWidthProperty)
            ? parent == ParentKind.Relative ? RelativePlacement.Room(control) : "stretch"
            : null;
}
