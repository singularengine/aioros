using System.Globalization;
using System.Text;
using Aioros.Avalonia.Plans;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>A control's own alignment in its parent's track or cell, as Avalonia's <c>Layoutable.ArrangeCore</c> places it in its slot.</summary>
internal static class SelfAlignment
{
    /// <summary>
    /// A control's place in a grid cell: its alignments, a stretched control with a size of its own centered, and a
    /// stretched control with a <c>MaxHeight</c> and no height as tall as its slot less its margins, up to its maximum,
    /// centered in it (LAYOUT-206), where CSS would leave it at the start of its area; a centered control without a height
    /// of its own taller than its cell starts at its top, as Avalonia arranges it at the smaller of its slot and its
    /// desired height (LAYOUT-230).
    /// </summary>
    public static void InCell(StringBuilder style, Control control)
    {
        if (Horizontal(control) is { } justify)
        {
            style.Append(CultureInfo.InvariantCulture, $"justify-self:{justify.Replace("flex-", string.Empty, StringComparison.Ordinal)};");
        }

        if (Vertical(control) is { } align)
        {
            style.Append(CultureInfo.InvariantCulture, $"align-self:{(align == "center" && double.IsNaN(control.Height) ? "safe " : string.Empty)}{align.Replace("flex-", string.Empty, StringComparison.Ordinal)};");
        }
        else if (double.IsFinite(control.MaxHeight) && double.IsNaN(control.Height) && !LocalBindings.IsBound(control, Layoutable.MaxHeightProperty) && !BoundStyles.Margin(control))
        {
            var sides = control.Margin.Top + control.Margin.Bottom;
            style.Append(sides == 0 ? "align-self:center;height:100%;" : $"align-self:center;height:calc(100% - {CssValues.Px(sides)});");
        }
    }

    public static string? Horizontal(Control control) =>
        control.HorizontalAlignment == HorizontalAlignment.Stretch && !double.IsNaN(control.Width) ? "center" : Horizontal(control.HorizontalAlignment);

    public static string? Vertical(Control control) =>
        control.VerticalAlignment == VerticalAlignment.Stretch && !double.IsNaN(control.Height) ? "center" : Vertical(control.VerticalAlignment);

    private static string? Horizontal(HorizontalAlignment alignment) => alignment switch
    {
        HorizontalAlignment.Left => "flex-start",
        HorizontalAlignment.Center => "center",
        HorizontalAlignment.Right => "flex-end",
        _ => null,
    };

    private static string? Vertical(VerticalAlignment alignment) => alignment switch
    {
        VerticalAlignment.Top => "flex-start",
        VerticalAlignment.Center => "center",
        VerticalAlignment.Bottom => "flex-end",
        _ => null,
    };
}
