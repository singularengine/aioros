using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Panels;

/// <summary>
/// The star columns of a grid its parent arranges narrower than it measured it (a content-sized card, a stack aligned to
/// a side, sized by a wider sibling): Avalonia's <c>Grid.MeasureOverride</c> measures each star cell at its share of the
/// wider measure, the cell's desired width becomes its column's minimum (<c>DefinitionBase.UpdateMinSize</c> in
/// <c>MeasureCellsGroup</c>), the grid desires the sum of those minimums, and the arrange shares the narrower width it is
/// given by the stars without taking a column below its minimum (<c>MinSizeForArrange</c> in <c>Grid.SetFinalSize</c>), so a
/// wider field takes more than its half (Tailor's form, LAYOUT-231) and a slider's column shrinks to the slider's own
/// width in a card sized by its other content (Jury's score card, LAYOUT-232). Written as <c>minmax(minimum, fr)</c> tracks in a
/// grid whose own contribution to its parent's width is the width Avalonia desired for it, as CSS would size equal
/// flexible tracks at the widest content and a range input at its default width. A grid holding wrapping text, whose
/// desired width follows the width it is measured at, a grid a control's template or an item's template builds, laid out
/// only once realized, and a grid a splitter resizes keep CSS's flexible tracks. So does a grid that no control from it to
/// the page sizes to its content, as <c>Layoutable.ArrangeCore</c> arranges a stretched control at the whole width it is
/// given, and a horizontal stack, a wrap panel and a canvas measure a child with no width to share: the page is laid out
/// only for a grid its parent may arrange narrower (Reef's controls, LAYOUT-233).
/// </summary>
internal static class ContentSizedStars
{
    public static bool Apply(Grid grid)
    {
        if (grid.TemplatedParent is not null || grid.FindLogicalAncestorOfType<ItemsControl>() is not null || grid.Children.OfType<GridSplitter>().Any()
            || !grid.ColumnDefinitions.Any(static definition => definition.Width.IsStar)
            || grid.ColumnDefinitions.Any(static definition => LocalBindings.IsBound(definition, ColumnDefinition.WidthProperty))
            || grid.GetVisualDescendants().Any(static text => text is TextBlock { TextWrapping: not TextWrapping.NoWrap } or TextBox { TextWrapping: not TextWrapping.NoWrap })
            || !grid.GetSelfAndVisualAncestors().TakeWhile(static at => at is not TopLevel).OfType<Control>().Any(Narrowed))
        {
            return false;
        }

        if (grid.Bounds.Width == 0 && TopLevel.GetTopLevel(grid) is Window window)
        {
            Hosting.Realization.Measure(window);
        }

        return LayoutInformation.GetPreviousMeasureConstraint(grid) is { Width: var width } && width - grid.Margin.Left - grid.Margin.Right > grid.Bounds.Width + 0.5;
    }

    private static bool Narrowed(Control control) =>
        control is { HorizontalAlignment: not HorizontalAlignment.Stretch } && double.IsNaN(control.Width)
        || control.GetVisualParent() is StackPanel { Orientation: Orientation.Horizontal } or WrapPanel or Canvas;

    public static string Tracks(Grid grid) =>
        string.Join(' ', grid.ColumnDefinitions.Select((definition, index) => definition.Width.IsStar
            ? $"minmax(min({CssValues.Px(Minimum(grid, index))},100%),{CssValues.Num(definition.Width.Value)}fr)"
            : definition.Width.IsAuto ? "max-content" : BoxStyles.Tracks([definition.Width])));

    public static string Contribution(Grid grid) =>
        $"contain:inline-size;contain-intrinsic-inline-size:{CssValues.Px(grid.DesiredSize.Width - grid.Margin.Left - grid.Margin.Right)};min-width:0;";

    private static double Minimum(Grid grid, int column) =>
        grid.Children.Where(child => child.IsVisible && Grid.GetColumn(child) == column && Grid.GetColumnSpan(child) == 1)
            .Select(static child => child.DesiredSize.Width).DefaultIfEmpty(0).Max();
}
