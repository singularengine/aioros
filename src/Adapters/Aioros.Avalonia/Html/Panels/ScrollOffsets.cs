using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Panels;

/// <summary>
/// A scroll viewer whose <c>Offset</c> the model gives: its scrolling element carries the offset (<c>data-aioros-offset</c>,
/// <c>x,y</c> in pixels) as a slot, and the scroll module scrolls it there when the page loads and whenever an answer
/// changes the offset, as Avalonia scrolls when the bound value changes and leaves the visitor's own scrolling alone
/// while it does not; the browser clamps the offset to the content as Avalonia coerces it. An offset the app's code sets
/// as the page loads is written as the viewer's first position, as the engine measured it (<see cref="Unmeasured"/>). A viewer
/// the app's code keeps at another's offset (GENERATOR-687) names the one it follows (<c>data-aioros-follows</c>, on its
/// axes), which names itself (<c>data-aioros-leads</c>), and the scroll module keeps it there (HANDLERS-23).
/// </summary>
internal static class ScrollOffsets
{
    /// <summary>
    /// Whether a scroll viewer of the window has an offset the app's code set (as the page loads, in its <c>Loaded</c>
    /// handler) that Avalonia could only coerce to an empty extent, the engine laying nothing out: Avalonia raises
    /// <c>Loaded</c> after its first layout pass, and coerces the offset set before an extent exists again as the extent
    /// arrives, which one layout pass then gives.
    /// </summary>
    public static bool Unmeasured(Window window) =>
        window.GetVisualDescendants().OfType<ScrollViewer>().Any(static scroll => Set(scroll) && scroll.Extent == default);

    private static bool Set(ScrollViewer scroll) =>
        scroll.TemplatedParent is null && scroll.IsSet(ScrollViewer.OffsetProperty) && !LocalBindings.IsBound(scroll, ScrollViewer.OffsetProperty);

    /// <summary>Writes the scrolling marks of the control's element: an element brought into view (<see cref="IntoView"/>), a panel giving snap points (<see cref="ScrollSnaps"/>), a viewer's offset.</summary>
    public static void Write(HtmlContext context, Control control)
    {
        context.Plan.Literal(IntoView.Attribute(control, context.Plan) + ScrollSnaps.Attribute(control, context.Sheet));
        if (control is not ScrollViewer scroll)
        {
            return;
        }

        if (Events.HandledEvents.Follows(scroll) is { } follows)
        {
            context.Plan.Literal($" data-aioros-follows=\"{CssValues.Encode(follows.Key)}\" data-aioros-follows-axes=\"{follows.Axes}\"");
        }

        if (Events.HandledEvents.Leads(scroll) is { } key)
        {
            context.Plan.Literal($" data-aioros-leads=\"{CssValues.Encode(key)}\"");
        }

        if (!LocalBindings.IsBound(scroll, ScrollViewer.OffsetProperty))
        {
            if (Set(scroll) && scroll.Offset != default)
            {
                context.Plan.Literal($" data-aioros-offset=\"{CssValues.Num(scroll.Offset.X)},{CssValues.Num(scroll.Offset.Y)}\"");
            }

            return;
        }

        context.Plan.Literal(" data-aioros-offset=\"");
        context.Plan.ModelValue(scroll, ScrollViewer.OffsetProperty, ValueFormat.Offset);
        context.Plan.Literal("\"");
    }
}
