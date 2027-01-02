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
    /// desired height (LAYOUT-230), and an aligned control without a height of its own is no taller than its cell, as
    /// Avalonia arranges it at the smaller of its desired height and its slot (LAYOUT-275).
    /// </summary>
    /// <summary>
    /// Whether a stretched control with a <c>MaxWidth</c> is centered in its cell by <c>justify-self</c>, its margins kept
    /// in pixels: a grid item's <c>auto</c> margins add nothing to an auto track, which then holds only the maximum where
    /// Avalonia's grid sizes the column to the control and its margins (LAYOUT-277). A shape in a column sized by its content
    /// is not: its SVG's percentage width gives the track its <c>max-width</c>, where Avalonia sizes the column to the
    /// shape's geometry.
    /// </summary>
    public static bool CentersInCell(Control control) =>
        Horizontal(control) is null && double.IsFinite(control.MaxWidth) && double.IsNaN(control.Width) && !BoundStyles.Margin(control)
        && !(control is global::Avalonia.Controls.Shapes.Shape && Writers.MeasureRoom.Unbounded(control, horizontal: true));

    public static void InCell(StringBuilder style, Control control)
    {
        if (Horizontal(control) is { } justify)
        {
            style.Append(CultureInfo.InvariantCulture, $"justify-self:{justify.Replace("flex-", string.Empty, StringComparison.Ordinal)};");
        }
        else if (CentersInCell(control))
        {
            var sides = control.Margin.Left + control.Margin.Right;
            style.Append(sides == 0 ? "justify-self:center;width:100%;" : $"justify-self:center;width:calc(100% - {CssValues.Px(sides)});");
        }

        if (Vertical(control) is { } align)
        {
            style.Append(CultureInfo.InvariantCulture, $"align-self:{(align == "center" && double.IsNaN(control.Height) ? "safe " : string.Empty)}{align.Replace("flex-", string.Empty, StringComparison.Ordinal)};");
            style.Append(double.IsNaN(control.Height) && !double.IsFinite(control.MaxHeight) ? "max-height:100%;" : string.Empty);
        }
        else
        {
            style.Append(Capped(control));
        }
    }

    /// <summary>
    /// A stretched control with a <c>MaxHeight</c> and no height of its own, in a row or a cell: as tall as its slot less
    /// its margins, up to its maximum, centered in it, as Avalonia's <c>Layoutable.ArrangeCore</c> centers a stretched
    /// control its maximum keeps smaller than its slot; empty otherwise.
    /// </summary>
    public static string Capped(Control control)
    {
        if (control.VerticalAlignment != VerticalAlignment.Stretch || !Capping(control) || !double.IsNaN(control.Height) || BoundStyles.Margin(control))
        {
            return string.Empty;
        }

        var sides = control.Margin.Top + control.Margin.Bottom;
        return sides == 0 ? "align-self:center;height:100%;" : $"align-self:center;height:calc(100% - {CssValues.Px(sides)});";
    }

    /// <summary>
    /// The least width of a panel's element: the control's own <c>MinWidth</c>, or none, where a flex or grid item's
    /// automatic minimum would hold it to its content, as Avalonia measures a panel no wider than its slot.
    /// </summary>
    public static string Floor(Control control) =>
        control.MinWidth > 0 ? $"min-width:{CssValues.Px(control.MinWidth)};" : "min-width:0;";

    public static string? Horizontal(Control control) =>
        Fitted(control) ? null
        : control.HorizontalAlignment == HorizontalAlignment.Stretch && !double.IsNaN(control.Width) ? "center" : Horizontal(control.HorizontalAlignment);

    public static string? Vertical(Control control) =>
        Fitted(control) ? null
        : control.VerticalAlignment == VerticalAlignment.Stretch && !double.IsNaN(control.Height) ? "center" : Vertical(control.VerticalAlignment);

    /// <summary>
    /// Whether the control is a viewbox's child, which <c>Viewbox.MeasureOverride</c> measures with infinite room and
    /// <c>ArrangeOverride</c> arranges at its own desired size (<c>child.Arrange(new Rect(childSize))</c>), so it fills
    /// that size whatever its alignment, is never wider than its slot and gets no bound from its parent.
    /// </summary>
    public static bool Fitted(Control control) => control.Parent is Viewbox;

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

    /// <summary>
    /// The most height of an aligned only child without a height of its own: no taller than its parent's room less its
    /// margins, as <c>Layoutable.MeasureCore</c> clamps a desired size to the room it is measured in and <c>ArrangeCore</c>
    /// arranges an aligned control at the smaller of that and its slot (LAYOUT-311), its content running past; a child a
    /// scroll viewer or a viewbox measures with infinite room, one that stretches, or one whose height or margins are bound
    /// is not held.
    /// </summary>
    public static string Within(Control control, VerticalAlignment placed, bool scrolled)
    {
        if (placed == VerticalAlignment.Stretch || scrolled || Fitted(control) || !double.IsNaN(control.Height) || LocalBindings.IsBound(control, Layoutable.HeightProperty)
            || LocalBindings.IsBound(control, Layoutable.MaxHeightProperty) || BoundStyles.Margin(control) || control.Parent is global::Avalonia.Controls.TopLevel)
        {
            return string.Empty;
        }

        var sides = control.Margin.Top + control.Margin.Bottom;
        var room = sides == 0 ? "100%" : $"calc(100% - {CssValues.Px(sides)})";
        return double.IsFinite(control.MaxHeight) ? $"max-height:min({room}, {CssValues.Px(control.MaxHeight)});" : $"max-height:{room};";
    }

    /// <summary>
    /// The place of a stretched only child its <c>MaxHeight</c> holds below its slot: centered, as <c>ArrangeCore</c>
    /// centers a stretched control in its slot, where a growing flex item stays at the top (LAYOUT-306).
    /// </summary>
    public static string Held(Control control, bool scrolled) =>
        !Capping(control) ? string.Empty
        : control.Margin.Top == 0 && control.Margin.Bottom == 0 ? "margin-top:auto;margin-bottom:auto;"
        : scrolled ? BoxStyles.CenteredMark
        : string.Empty;

    /// <summary>Whether a <c>MaxHeight</c> may hold the control below its slot: a finite one, or a bound one, whose centering holds for any value the binding gives, a growing item filling its slot where the value is infinite.</summary>
    private static bool Capping(Control control) =>
        double.IsFinite(control.MaxHeight) || LocalBindings.IsBound(control, Layoutable.MaxHeightProperty);
}
