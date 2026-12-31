using System.Text;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;

namespace Aioros.Avalonia.Html.Panels;

internal static class BoxFloors
{
    /// <summary>
    /// A box's border and padding held within its largest length on each axis, as Avalonia's <c>Layoutable</c> clamps
    /// the whole box, border and padding included, to its <c>MinMax</c> limits and its border draws at the edges of those
    /// bounds; CSS never makes a border box smaller than its border and padding (CSS Box Sizing 3, <c>box-sizing</c>), so
    /// a box held below them keeps its borders first and gives its padding what is left, top and left first (LAYOUT-285).
    /// </summary>
    public static (Thickness Border, Thickness Padding) Squeezed(Layoutable box, Thickness border, Thickness padding)
    {
        var (left, right, leftPad, rightPad) = Axis(Largest(box, horizontal: true), border.Left, border.Right, padding.Left, padding.Right);
        var (top, bottom, topPad, bottomPad) = Axis(Largest(box, horizontal: false), border.Top, border.Bottom, padding.Top, padding.Bottom);
        return (new Thickness(left, top, right, bottom), new Thickness(leftPad, topPad, rightPad, bottomPad));
    }

    /// <summary>
    /// The transitions of a box's padding and border widths, with the timing of the transition of its size or size limit,
    /// so what that size squeezes moves with it (MOTION-114); the list as it is for a box without either, or one whose
    /// padding or border already has its own.
    /// </summary>
    public static string? Following(Control control, string? transitions)
    {
        var (border, padding) = Of(control);
        var items = transitions is null ? [] : Items(transitions);
        if ((border == default && padding == default) || items.FirstOrDefault(Sizes) is not { } size
            || items.Any(static item => item.StartsWith("padding ", StringComparison.Ordinal) || item.StartsWith("border-width ", StringComparison.Ordinal)))
        {
            return transitions;
        }

        var timing = size[size.IndexOf(' ', StringComparison.Ordinal)..];
        return string.Join(',', items.Concat(new[] { padding == default ? null : "padding" + timing, border == default ? null : "border-width" + timing }.OfType<string>()));
    }

    /// <summary>The padding and border widths a key frame of a size or size limit squeezes the box to, as that frame's declarations; empty where the box fits (MOTION-115).</summary>
    public static string Frame(Control control, string property, object? frame)
    {
        var (border, padding) = Of(control);
        var horizontal = property.EndsWith("width", StringComparison.Ordinal);
        if ((border == default && padding == default) || frame is not double value || property is not ("width" or "height" or "max-width" or "max-height"))
        {
            return string.Empty;
        }

        var (length, minimum, maximum) = horizontal ? (control.Width, control.MinWidth, control.MaxWidth) : (control.Height, control.MinHeight, control.MaxHeight);
        var room = property.StartsWith("max-", StringComparison.Ordinal) ? Room(length, minimum, value) : Math.Max(Math.Min(value, maximum), minimum);
        var squeezed = horizontal
            ? Axis(room, border.Left, border.Right, padding.Left, padding.Right)
            : Axis(room, border.Top, border.Bottom, padding.Top, padding.Bottom);
        var (thickness, inside) = horizontal
            ? (new Thickness(squeezed.Start, border.Top, squeezed.End, border.Bottom), new Thickness(squeezed.StartPad, padding.Top, squeezed.EndPad, padding.Bottom))
            : (new Thickness(border.Left, squeezed.Start, border.Right, squeezed.End), new Thickness(padding.Left, squeezed.StartPad, padding.Right, squeezed.EndPad));
        var css = new StringBuilder();
        css.Append(thickness != border ? $"border-width:{BoxStyles.Rounded(thickness)};" : string.Empty);
        css.Append(inside != padding ? $"padding:{BoxStyles.Edges(inside)};" : string.Empty);
        return css.ToString();
    }

    private static List<string> Items(string transitions)
    {
        var (items, depth, start) = (new List<string>(), 0, 0);
        for (var index = 0; index < transitions.Length; index++)
        {
            depth += transitions[index] switch { '(' => 1, ')' => -1, _ => 0 };
            if (transitions[index] == ',' && depth == 0)
            {
                items.Add(transitions[start..index]);
                start = index + 1;
            }
        }

        items.Add(transitions[start..]);
        return items;
    }

    private static bool Sizes(string transition) =>
        transition.StartsWith("height ", StringComparison.Ordinal) || transition.StartsWith("width ", StringComparison.Ordinal)
        || transition.StartsWith("max-height ", StringComparison.Ordinal) || transition.StartsWith("max-width ", StringComparison.Ordinal);

    private static (Thickness Border, Thickness Padding) Of(Control control) => control switch
    {
        Border border => (border.BorderThickness, border.Padding),
        ContentPresenter presenter => (presenter.BorderThickness, presenter.Padding),
        Decorator decorator => (default, decorator.Padding),
        _ => (default, default),
    };

    private static double Largest(Layoutable box, bool horizontal)
    {
        var (length, minimum, maximum) = horizontal ? (box.Width, box.MinWidth, box.MaxWidth) : (box.Height, box.MinHeight, box.MaxHeight);
        var bound = horizontal
            ? LocalBindings.IsBound(box, Layoutable.WidthProperty) || LocalBindings.IsBound(box, Layoutable.MinWidthProperty) || LocalBindings.IsBound(box, Layoutable.MaxWidthProperty)
            : LocalBindings.IsBound(box, Layoutable.HeightProperty) || LocalBindings.IsBound(box, Layoutable.MinHeightProperty) || LocalBindings.IsBound(box, Layoutable.MaxHeightProperty);
        return bound ? double.PositiveInfinity : Room(length, minimum, maximum);
    }

    private static double Room(double length, double minimum, double maximum) =>
        Math.Max(double.IsNaN(length) ? maximum : Math.Min(length, maximum), minimum);

    private static (double Start, double End, double StartPad, double EndPad) Axis(double room, double start, double end, double startPad, double endPad)
    {
        if (start + end + startPad + endPad <= room)
        {
            return (start, end, startPad, endPad);
        }

        var first = Math.Min(start, room);
        var last = Math.Min(end, room - first);
        var firstPad = Math.Min(startPad, room - first - last);
        return (first, last, firstPad, Math.Min(endPad, room - first - last - firstPad));
    }
}
