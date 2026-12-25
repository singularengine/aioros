using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// A control's place in the tab order as Avalonia's keyboard navigation gives it, written as <c>tabindex</c>: a
/// <c>TabIndex</c> the page sets orders the control before the ones it leaves at its default, by its value, as Avalonia
/// orders a container's elements by it (written one higher, since the web keeps 0 for the document's order); in a container
/// whose <c>KeyboardNavigation.TabNavigation</c> is <c>Once</c> only its first tab stop is one, as Tab enters such a
/// container once (the WAI-ARIA toolbar's roving tab stop), and in one whose mode is <c>None</c> none is.
/// </summary>
internal static class TabOrder
{
    public static string Attribute(Control control) => Index(control) is { } index ? string.Create(CultureInfo.InvariantCulture, $" tabindex=\"{index}\"") : string.Empty;

    /// <summary>The control's <c>tabindex</c>, or nothing when the document's order is Avalonia's.</summary>
    public static int? Index(Control control)
    {
        if (!control.Focusable || !control.IsTabStop)
        {
            return null;
        }

        if (Scope(control) is { } scope)
        {
            var mode = KeyboardNavigation.GetTabNavigation(scope);
            if (mode == KeyboardNavigationMode.None || (mode == KeyboardNavigationMode.Once && !ReferenceEquals(First(scope), control)))
            {
                return -1;
            }
        }

        return control.IsSet(KeyboardNavigation.TabIndexProperty) ? KeyboardNavigation.GetTabIndex(control) + 1 : null;
    }

    private static InputElement? Scope(Control control) =>
        control.GetVisualAncestors().OfType<InputElement>().FirstOrDefault(ancestor => ancestor.IsSet(KeyboardNavigation.TabNavigationProperty)
            && KeyboardNavigation.GetTabNavigation(ancestor) is KeyboardNavigationMode.Once or KeyboardNavigationMode.None);

    private static Control? First(InputElement scope) =>
        scope.GetVisualDescendants().OfType<Control>().Where(item => item.Focusable && item.IsTabStop && item.IsVisible && item.TemplatedParent is null)
            .Select((item, order) => (item, order))
            .OrderBy(pair => KeyboardNavigation.GetTabIndex(pair.item)).ThenBy(pair => pair.order)
            .Select(pair => pair.item)
            .FirstOrDefault();
}
