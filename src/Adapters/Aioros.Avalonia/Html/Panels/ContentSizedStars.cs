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
/// given, and a horizontal stack, a wrap panel and a canvas measure a child with no width to share. The page is laid out
/// for a grid its parent may arrange narrower when its window settles, before anything of it is written (LAYOUT-233).
/// </summary>
internal static class ContentSizedStars
{
    public static bool Apply(Grid grid) =>
        Candidate(grid) && grid.Bounds.Width > 0
        && LayoutInformation.GetPreviousMeasureConstraint(grid) is { Width: var width } && width - grid.Margin.Left - grid.Margin.Right > grid.Bounds.Width + 0.5;

    /// <summary>
    /// Whether the window holds such a grid not laid out yet: the page is laid out before it is written, as a canvas written
    /// before the grid would otherwise draw unlaid on one render and laid out on the next (Reef, LAYOUT-233).
    /// </summary>
    public static bool Unmeasured(Window window) =>
        window.GetVisualDescendants().OfType<Grid>().Any(static grid => (grid.Bounds.Width == 0 || !grid.IsArrangeValid) && Candidate(grid));

    private static bool Candidate(Grid grid) =>
        grid.TemplatedParent is null && grid.ColumnDefinitions.Any(static definition => definition.Width.IsStar)
        && !grid.ColumnDefinitions.Any(static definition => LocalBindings.IsBound(definition, ColumnDefinition.WidthProperty))
        && !grid.Children.OfType<GridSplitter>().Any() && grid.FindLogicalAncestorOfType<ItemsControl>() is null
        && grid.GetSelfAndVisualAncestors().TakeWhile(static at => at is not TopLevel).OfType<Control>().Any(Narrowed)
        && !grid.GetVisualDescendants().Any(static text => text is TextBlock { TextWrapping: not TextWrapping.NoWrap } or TextBox { TextWrapping: not TextWrapping.NoWrap });

    private static bool Narrowed(Control control) =>
        control is { HorizontalAlignment: not HorizontalAlignment.Stretch } && double.IsNaN(control.Width)
        || control.GetVisualParent() is StackPanel { Orientation: Orientation.Horizontal } or WrapPanel or Canvas;

    public static string Tracks(Grid grid) =>
        string.Join(' ', grid.ColumnDefinitions.Select((definition, index) => definition.Width.IsStar
            ? $"minmax(min({CssValues.Px(Minimum(grid, index))},100%),{CssValues.Num(definition.Width.Value)}fr)"
            : definition.Width.IsAuto ? "max-content" : BoxStyles.Tracks([definition.Width])));

    public static string Contribution(Grid grid) =>
        $"contain:inline-size;contain-intrinsic-inline-size:{CssValues.Px(grid.DesiredSize.Width - grid.Margin.Left - grid.Margin.Right)};{SelfAlignment.Floor(grid)}";

    private static double Minimum(Grid grid, int column) =>
        grid.Children.Where(child => child.IsVisible && Grid.GetColumn(child) == column && Grid.GetColumnSpan(child) == 1)
            .Select(static child => child.DesiredSize.Width).DefaultIfEmpty(0).Max();
}
