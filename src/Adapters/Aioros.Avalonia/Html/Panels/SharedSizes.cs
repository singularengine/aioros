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
/// WPF and Avalonia measure a group's columns from all its members (LAYOUT-135). In a scope where a bound list holds
/// members, whose rows change with each render, the width is the custom property the share module sets on the scope to
/// the widest of the members' tracks as the browser lays them out (LAYOUT-205).
/// </summary>
internal static class SharedSizes
{
    /// <summary>The grid's column tracks when one of its columns shares its size in a scope, otherwise none.</summary>
    public static string? Of(Grid grid)
    {
        if (!Shares(grid) || !InScope(grid))
        {
            return null;
        }

        if (Listed(Scope(grid)))
        {
            return string.Join(' ', grid.ColumnDefinitions.Select(static definition =>
                Shared(definition) ? $"minmax(max-content,var({Variable(definition.SharedSizeGroup!)},0px))" : Unshared(definition)));
        }

        if (grid.ColumnDefinitions.Any(static definition => definition.ActualWidth == 0) && TopLevel.GetTopLevel(grid) is Window window)
        {
            Hosting.Realization.Measure(window);
        }

        var members = Scope(grid).GetVisualDescendants().OfType<Grid>().SelectMany(static other => other.ColumnDefinitions).ToList();
        return string.Join(' ', grid.ColumnDefinitions.Select(definition =>
            Shared(definition)
                ? string.Create(CultureInfo.InvariantCulture, $"minmax(max-content,{CssValues.Px(Widest(members, definition.SharedSizeGroup!))})")
                : Unshared(definition)));
    }

    /// <summary>
    /// The marks the share module reads: on a member grid of a scope a bound list holds members in, each column's group
    /// (<c>-</c> for one it does not share), and on such a scope that it is one.
    /// </summary>
    public static string Attributes(Control control)
    {
        var member = control is Grid grid && Shares(grid) && InScope(grid) && Listed(Scope(grid))
            ? $" data-aioros-shares=\"{string.Join(' ', grid.ColumnDefinitions.Select(static definition => Shared(definition) ? definition.SharedSizeGroup : "-"))}\""
            : string.Empty;
        return member + (Grid.GetIsSharedSizeScope(control) && Listed(control) ? " data-aioros-share" : string.Empty);
    }

    /// <summary>The custom property that holds a group's width on its scope.</summary>
    public static string Variable(string group) => "--aioros-share-" + group;

    private static bool Shares(Grid grid) => grid.ColumnDefinitions.Any(Shared);

    private static bool Shared(ColumnDefinition definition) => !string.IsNullOrEmpty(definition.SharedSizeGroup) && !definition.Width.IsStar;

    private static string Unshared(ColumnDefinition definition) => definition.Width.IsAuto ? "max-content" : BoxStyles.Tracks([definition.Width]);

    /// <summary>The widest a group's columns are laid out at in the scope, which every member takes once Avalonia's deferred pass over the scope has run.</summary>
    private static double Widest(List<ColumnDefinition> members, string group) =>
        members.Where(member => member.SharedSizeGroup == group).Max(static member => member.ActualWidth);

    private static Control Scope(Grid grid) =>
        grid.GetVisualAncestors().OfType<Control>().Prepend(grid).First(static control => Grid.GetIsSharedSizeScope(control));

    /// <summary>Whether a member of the scope's groups is written for an item of a bound list, whose rows change with each render.</summary>
    private static bool Listed(Control scope) =>
        scope.GetVisualDescendants().OfType<Grid>().Prepend(scope as Grid).OfType<Grid>()
            .Any(member => Shares(member) && ReferenceEquals(Scope(member), scope) && member.GetVisualAncestors().OfType<ItemsControl>().Any(static items => LocalBindings.IsBound(items, ItemsControl.ItemsSourceProperty)));

    private static bool InScope(Grid grid) =>
        grid.GetVisualAncestors().OfType<Control>().Prepend(grid).Any(static control => Grid.GetIsSharedSizeScope(control));
}
