using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Vectors;

/// <summary>
/// The width a self-drawn control that stretches with the page is drawn at on the web: Avalonia runs its <c>Render</c>
/// again at every width its parent arranges it, so the drawing keeps its strokes, its margins and its labels at their size
/// (a chart's axis 34 px in, its last label at its right end), which no scaling of one recording does. The page is drawn at
/// the server's width, and the browser, which lays the control out at its own, posts the width it gives it
/// (<see cref="Events.HandledEvents.Drawn"/>) where the two differ, as it posts what a page's code watches of its viewport;
/// the server draws it again at that width and the width travels with the page's later posts (<see cref="Events.ControlEffects"/>),
/// as Phoenix LiveView's hooks push a measured size the server renders for.
/// </summary>
internal static class DrawnWidths
{
    private static readonly AttachedProperty<double> WidthProperty = AvaloniaProperty.RegisterAttached<Control, Control, double>("AiorosDrawnWidth", double.NaN);

    private const double Widest = 16384;

    /// <summary>Whether the control draws itself across a width the page gives it: stretched, with no width of its own or of an ancestor's under the window.</summary>
    public static bool Follows(Control control) =>
        Drawings.IsSelfDrawn(control) && double.IsNaN(control.Width) && control.HorizontalAlignment == HorizontalAlignment.Stretch
        && !control.GetVisualAncestors().OfType<Control>().TakeWhile(static ancestor => ancestor is not TopLevel).Any(static ancestor => !double.IsNaN(ancestor.Width));

    /// <summary>The width the browser gave the control, or nothing before it posted one.</summary>
    public static double? Of(Control control) => control.GetValue(WidthProperty) is var width && double.IsFinite(width) ? width : null;

    /// <summary>Takes the width the browser posted, which a control that does not follow the page refuses.</summary>
    public static bool Take(Control control, double width)
    {
        if (!Follows(control) || !double.IsFinite(width) || width < 1 || width > Widest)
        {
            return false;
        }

        control.SetValue(WidthProperty, Math.Round(width, 2));
        return true;
    }
}
