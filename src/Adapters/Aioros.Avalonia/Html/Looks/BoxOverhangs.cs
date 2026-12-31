using System.Globalization;
using Aioros.Avalonia.Html.Panels;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>Where a stretched control larger than its slot sits, as Avalonia's arrange places it.</summary>
internal static class BoxOverhangs
{
    /// <summary>
    /// The margins that center a stretched control in a slot narrower than its <c>MinWidth</c>, as Avalonia's arrange
    /// centers a stretched child larger than its slot (<c>Layoutable.ArrangeCore</c>), where CSS would start it at the
    /// slot's left: each side less half of what overhangs, the slot's width being the margins' percentage base (LAYOUT-139).
    /// A vertical stack's slot is its own width too, since a child's desired size never exceeds the size it was measured
    /// in (Avalonia 12.2.1 <c>Layoutable.MeasureCore</c>, <c>src/Avalonia.Base/Layout/Layoutable.cs:609-610</c>), so the
    /// stack's <c>Math.Max(finalSize.Width, child.DesiredSize.Width)</c> is its width and the child is centered on it (RANGES-181).
    /// A bound margin is the control's inline style, which a class's margins never override. A viewbox's child never
    /// overhangs: <c>Viewbox.ArrangeOverride</c> arranges it at its own desired size.
    /// </summary>
    public static string Overhang(Control control, ParentKind parent)
    {
        if (!(parent is ParentKind.Grid or ParentKind.Overlay or ParentKind.Dock or ParentKind.Single or ParentKind.Uniform
                || (parent == ParentKind.Column && control.GetVisualParent() is StackPanel { Orientation: Orientation.Vertical } stack && Bounded(stack)))
            || control.HorizontalAlignment != HorizontalAlignment.Stretch || !double.IsNaN(control.Width) || InAutoColumn(control) || BoundStyles.Margin(control) || SelfAlignment.Fitted(control))
        {
            return string.Empty;
        }

        var (left, right) = (control.Margin.Left, control.Margin.Right);
        if (BoxStyles.CentersByMaxWidth(control))
        {
            return Held(control, left, right);
        }

        var half = string.Create(CultureInfo.InvariantCulture, $"min(0px,calc((100% - {CssValues.Px(left + right + control.MinWidth)}) / 2))");
        return left == 0 && right == 0
            ? $"margin-inline:{half};"
            : $"margin-left:calc({CssValues.Px(left)} + {half});margin-right:calc({CssValues.Px(right)} + {half});";
    }

    /// <summary>
    /// The margins of a stretched control held between its <c>MinWidth</c> and its <c>MaxWidth</c>: centered in its slot,
    /// the parent's width less its margins, at the width its limits give it there, wider or narrower than the slot, as
    /// Avalonia's arrange centers a stretched child of another width than its slot (<c>Layoutable.ArrangeCore</c>) (LAYOUT-237).
    /// </summary>
    private static string Held(Control control, double left, double right)
    {
        var room = left + right == 0 ? "100%" : string.Create(CultureInfo.InvariantCulture, $"(100% - {CssValues.Px(left + right)})");
        var half = $"({room} - clamp({CssValues.Px(control.MinWidth)},{room},{CssValues.Px(control.MaxWidth)})) / 2";
        return left == 0 && right == 0
            ? $"margin-inline:calc({half});"
            : $"margin-left:calc({CssValues.Px(left)} + {half});margin-right:calc({CssValues.Px(right)} + {half});";
    }

    /// <summary>
    /// Whether a stack's width comes from outside it: stretched, in no <c>Auto</c> column and in no panel that measures its
    /// children with an infinite width (a horizontal stack, a wrap panel, a canvas), else Avalonia measures it so and it is
    /// as wide as its widest child (RANGES-181).
    /// </summary>
    private static bool Bounded(StackPanel stack) =>
        !double.IsNaN(stack.Width)
        || (stack.HorizontalAlignment == HorizontalAlignment.Stretch && !InAutoColumn(stack)
            && stack.GetVisualParent() is not (StackPanel { Orientation: Orientation.Horizontal } or WrapPanel or Canvas));

    /// <summary>Whether the control sits in a single <c>Auto</c> column of a grid, which is never narrower than the control's minimum.</summary>
    private static bool InAutoColumn(Control control) =>
        control.GetVisualParent() is Grid grid && Grid.GetColumnSpan(control) == 1 && Grid.GetColumn(control) is var column
        && column < grid.ColumnDefinitions.Count && grid.ColumnDefinitions[column].Width.IsAuto;
}
