using System.Globalization;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Panels;

/// <summary>
/// The columns of grids that share their sizes (<c>Grid.IsSharedSizeScope</c> with <c>SharedSizeGroup</c>): Avalonia sizes
/// every column of a group in a scope to the widest of them, across grids no CSS grid holds together, so each shared column
/// is written at the width Avalonia laid it out at, never narrower than its own content (<c>minmax(max-content, …)</c>), as
/// WPF and Avalonia measure a group's columns from all its members (LAYOUT-135).
/// </summary>
internal static class SharedSizes
{
    /// <summary>The grid's column tracks when one of its columns shares its size in a scope, otherwise none.</summary>
    public static string? Of(Grid grid)
    {
        if (!grid.ColumnDefinitions.Any(static definition => !string.IsNullOrEmpty(definition.SharedSizeGroup)) || !InScope(grid))
        {
            return null;
        }

        if (grid.ColumnDefinitions.Any(static definition => definition.ActualWidth == 0) && TopLevel.GetTopLevel(grid) is Window window)
        {
            Hosting.Realization.Measure(window);
        }

        var members = Scope(grid).GetVisualDescendants().OfType<Grid>().SelectMany(static other => other.ColumnDefinitions).ToList();
        return string.Join(' ', grid.ColumnDefinitions.Select(definition =>
            string.IsNullOrEmpty(definition.SharedSizeGroup) || definition.Width.IsStar
                ? definition.Width.IsAuto ? "max-content" : BoxStyles.Tracks([definition.Width])
                : string.Create(CultureInfo.InvariantCulture, $"minmax(max-content,{CssValues.Px(Widest(members, definition.SharedSizeGroup))})")));
    }

    /// <summary>The widest a group's columns are laid out at in the scope, which every member takes once Avalonia's deferred pass over the scope has run.</summary>
    private static double Widest(List<ColumnDefinition> members, string group) =>
        members.Where(member => member.SharedSizeGroup == group).Max(static member => member.ActualWidth);

    private static Control Scope(Grid grid) =>
        grid.GetVisualAncestors().OfType<Control>().Prepend(grid).First(static control => Grid.GetIsSharedSizeScope(control));

    /// <summary>Why the plan cannot write a grid whose shared columns size to the rows of a bound list, which change with each render.</summary>
    public static string? Unplanned(Grid grid) =>
        Of(grid) is not null && grid.GetVisualAncestors().OfType<ItemsControl>().Any(static items => LocalBindings.IsBound(items, ItemsControl.ItemsSourceProperty))
            ? "a Grid's SharedSizeGroup columns take the width of the widest member of their group, which the rows of a bound list change with each render"
            : null;

    private static bool InScope(Grid grid) =>
        grid.GetVisualAncestors().OfType<Control>().Prepend(grid).Any(static control => Grid.GetIsSharedSizeScope(control));
}
