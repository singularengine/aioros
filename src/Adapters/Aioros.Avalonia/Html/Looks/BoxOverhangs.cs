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
    /// slot's left: each side less half of what overhangs, the slot's width being the margins' percentage base; a stack,
    /// which arranges a child at its desired width from its left, keeps it there (LAYOUT-139).
    /// </summary>
    public static string Overhang(Control control, ParentKind parent)
    {
        if (parent is not (ParentKind.Grid or ParentKind.Overlay or ParentKind.Dock or ParentKind.Single or ParentKind.Uniform)
            || control.HorizontalAlignment != HorizontalAlignment.Stretch || !double.IsNaN(control.Width) || InAutoColumn(control))
        {
            return string.Empty;
        }

        var (left, right) = (control.Margin.Left, control.Margin.Right);
        var half = string.Create(CultureInfo.InvariantCulture, $"min(0px,calc((100% - {CssValues.Px(left + right + control.MinWidth)}) / 2))");
        return left == 0 && right == 0
            ? $"margin-inline:{half};"
            : $"margin-left:calc({CssValues.Px(left)} + {half});margin-right:calc({CssValues.Px(right)} + {half});";
    }

    /// <summary>Whether the control sits in a single <c>Auto</c> column of a grid, which is never narrower than the control's minimum.</summary>
    private static bool InAutoColumn(Control control) =>
        control.GetVisualParent() is Grid grid && Grid.GetColumnSpan(control) == 1 && Grid.GetColumn(control) is var column
        && column < grid.ColumnDefinitions.Count && grid.ColumnDefinitions[column].Width.IsAuto;
}
