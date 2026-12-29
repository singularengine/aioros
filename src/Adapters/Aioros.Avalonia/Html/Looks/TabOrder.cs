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
/// container once (the WAI-ARIA toolbar's roving tab stop), as an <c>ItemsRepeater</c> is (FOCUS-56), and in one whose mode is <c>None</c> none is.
/// </summary>
internal static class TabOrder
{
    /// <summary>
    /// Writes the control's <c>tabindex</c>; for the tab stop of a list's items in a container Tab enters once, whose first
    /// tab stop is the first item's, a node that writes <c>-1</c> for every item but the first, since the plan writes the
    /// items from one template.
    /// </summary>
    public static void Write(Plans.PlanRecorder plan, Control control)
    {
        if (ListedKey(control) is { } key)
        {
            plan.Add(new Runtime.Rendering.AfterFirstNode(key, " tabindex=\"-1\""));
            return;
        }

        plan.Literal(Attribute(control));
    }

    /// <summary>Starts the count of a repeater's tab stops again where the plan writes it, when Tab enters it once, so the first item of each of its renders is its tab stop (ENGINE-962).</summary>
    public static void Restart(Plans.PlanRecorder plan, Control list)
    {
        if (KeyboardNavigation.GetTabNavigation(list) == KeyboardNavigationMode.Once)
        {
            plan.Add(new Runtime.Rendering.MembersRestartNode(Key(list)));
        }
    }

    private static string Key(InputElement scope) => "tabs" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(scope).ToString(CultureInfo.InvariantCulture);

    private static string? ListedKey(Control control) =>
        control.Focusable && control.IsTabStop && KeyboardNavigation.GetTabIndex(control) == int.MaxValue
        && Scope(control) is { } scope && KeyboardNavigation.GetTabNavigation(scope) == KeyboardNavigationMode.Once
        && ItemOf(control) is { } item && Listed(item) is { } listed && (ReferenceEquals(listed.Owner, scope) || listed.Owner.GetVisualAncestors().Contains(scope))
        && First(scope) is { } first && ItemOf(first) is { } firstItem && Listed(firstItem) is { Index: 0 } head && ReferenceEquals(head.Owner, listed.Owner)
        && Path(item, control).SequenceEqual(Path(firstItem, first))
            ? Key(scope)
            : null;

    /// <summary>The child indices from an item down to one of its elements, which find the same element in every item the template writes.</summary>
    private static IEnumerable<int> Path(Control item, Control element) =>
        element.GetSelfAndVisualAncestors().TakeWhile(ancestor => !ReferenceEquals(ancestor, item))
            .Select(static ancestor => ancestor.GetVisualParent() is { } parent ? parent.GetVisualChildren().ToList().IndexOf(ancestor) : -1)
            .Reverse();

    private static Control? ItemOf(Control control) =>
        control.GetSelfAndVisualAncestors().OfType<Control>().FirstOrDefault(static ancestor => ancestor.GetVisualParent() is Panel { IsItemsHost: true } or ItemsRepeater);

    private static (Visual Owner, int Index)? Listed(Control item) =>
        item.GetVisualParent() is ItemsRepeater repeater ? (repeater, repeater.GetElementIndex(item))
        : ItemsControl.ItemsControlFromItemContainer(item) is { } list ? (list, list.IndexFromContainer(item))
        : null;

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

        return KeyboardNavigation.GetTabIndex(control) is var index and not int.MaxValue ? index + 1 : null;
    }

    private static InputElement? Scope(Control control) =>
        control.GetVisualAncestors().OfType<InputElement>().FirstOrDefault(ancestor => KeyboardNavigation.GetTabNavigation(ancestor) is KeyboardNavigationMode.Once or KeyboardNavigationMode.None);

    private static Control? First(InputElement scope) =>
        Descendants(scope).OfType<Control>().Where(item => item.Focusable && item.IsTabStop && item.IsVisible && item.TemplatedParent is null)
            .Select((item, order) => (item, order))
            .OrderBy(pair => KeyboardNavigation.GetTabIndex(pair.item)).ThenBy(pair => pair.order)
            .Select(pair => pair.item)
            .FirstOrDefault();

    /// <summary>The visual descendants in document order, a repeater's elements by their items' indices, as it recycles an element for another item and keeps its children in the order it realized them.</summary>
    private static IEnumerable<Visual> Descendants(Visual visual)
    {
        var children = visual is ItemsRepeater repeater
            ? visual.GetVisualChildren().OrderBy(child => child is Control element && repeater.GetElementIndex(element) is >= 0 and var index ? index : int.MaxValue)
            : visual.GetVisualChildren();
        foreach (var child in children)
        {
            yield return child;
            foreach (var descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }
}
