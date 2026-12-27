using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Aioros.Avalonia.Html.Panels;

/// <summary>
/// The star columns of a grid its parent arranges narrower than it measured it (a content-sized card, a stack aligned to
/// a side, sized by a wider sibling): Avalonia's <c>Grid.MeasureOverride</c> measures each star cell at its share of the
/// wider measure, the cell's desired width becomes its column's minimum (<c>DefinitionBase.UpdateMinSize</c> in
/// <c>MeasureCellsGroup</c>), the grid desires the sum of those minimums, and the arrange shares the narrower width it is
/// given by the stars without taking a column below its minimum (<c>MinSizeForArrange</c> in <c>Grid.SetFinalSize</c>), so a
/// wider field takes more than its half (Tailor's form, LAYOUT-231). Written as <c>minmax(minimum, fr)</c> tracks in a
/// grid whose own contribution to its parent's width is the width Avalonia desired for it, as CSS would size equal
/// flexible tracks at the widest content.
/// </summary>
internal static class ContentSizedStars
{
    public static bool Apply(Grid grid)
    {
        if (grid.ColumnDefinitions.Count(static definition => definition.Width.IsStar) < 2
            || grid.ColumnDefinitions.Any(static definition => LocalBindings.IsBound(definition, ColumnDefinition.WidthProperty)))
        {
            return false;
        }

        if (grid.Bounds.Width == 0 && TopLevel.GetTopLevel(grid) is Window window)
        {
            Hosting.Realization.Measure(window);
        }

        return LayoutInformation.GetPreviousMeasureConstraint(grid) is { Width: var width } && width - grid.Margin.Left - grid.Margin.Right > grid.Bounds.Width + 0.5;
    }

    public static string Tracks(Grid grid) =>
        string.Join(' ', grid.ColumnDefinitions.Select((definition, index) => definition.Width.IsStar
            ? $"minmax({CssValues.Px(Minimum(grid, index))},{CssValues.Num(definition.Width.Value)}fr)"
            : definition.Width.IsAuto ? "max-content" : BoxStyles.Tracks([definition.Width])));

    public static string Contribution(Grid grid) =>
        $"contain:inline-size;contain-intrinsic-inline-size:{CssValues.Px(grid.DesiredSize.Width - grid.Margin.Left - grid.Margin.Right)};min-width:0;";

    private static double Minimum(Grid grid, int column) =>
        grid.Children.Where(child => child.IsVisible && Grid.GetColumn(child) == column && Grid.GetColumnSpan(child) == 1)
            .Select(static child => child.DesiredSize.Width).DefaultIfEmpty(0).Max();
}
