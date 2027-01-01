using Aioros.Avalonia.Html.Looks;
using Avalonia.Controls;

namespace Aioros.Avalonia.Html.Panels;

/// <summary>The bound declarations of a control's place in its panel: its place in a canvas, and the spacing an overlapping stack adds to its bound margin (<see cref="StackOverlaps"/>).</summary>
internal static class PanelPlacements
{
    public static IEnumerable<InlineSlot> Slots(Control control) =>
        CanvasPlacement.Slots(control).Concat(BoundStyles.Margin(control) ? StackOverlaps.Slots(control) : []);
}
