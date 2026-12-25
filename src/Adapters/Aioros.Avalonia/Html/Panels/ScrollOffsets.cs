using Aioros.Avalonia.Plans;
using Avalonia.Controls;

namespace Aioros.Avalonia.Html.Panels;

/// <summary>
/// A scroll viewer whose <c>Offset</c> the model gives: its scrolling element carries the offset (<c>data-aioros-offset</c>,
/// <c>x,y</c> in pixels) as a slot, and the scroll module scrolls it there when the page loads and whenever an answer
/// changes the offset, as Avalonia scrolls when the bound value changes and leaves the visitor's own scrolling alone
/// while it does not; the browser clamps the offset to the content as Avalonia coerces it.
/// </summary>
internal static class ScrollOffsets
{
    public static void Write(HtmlContext context, Control control)
    {
        if (control is not ScrollViewer scroll || !LocalBindings.IsBound(scroll, ScrollViewer.OffsetProperty))
        {
            return;
        }

        context.Plan.Literal(" data-aioros-offset=\"");
        context.Plan.ModelValue(scroll, ScrollViewer.OffsetProperty, ValueFormat.Offset);
        context.Plan.Literal("\"");
    }
}
