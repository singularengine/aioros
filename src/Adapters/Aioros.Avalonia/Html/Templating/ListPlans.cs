using System.Collections.Immutable;
using Aioros.Avalonia.Html.Variants;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;

namespace Aioros.Avalonia.Html.Templating;

/// <summary>A list bound to the model, or shown by a template from its control's bound list, planned as one repeat: from its first item, from stand-ins of its typed templates or of an app's template selector's, or from a stand-in when it is empty.</summary>
internal static class ListPlans
{
    /// <summary>
    /// Whether the list's items are planned as a repeat: its items source is bound to the model, or shown from its templated
    /// control's list that reads the model by an items control of Avalonia's (a library's own may give each item a look from
    /// its code, as Ursa's <c>Anchor</c> marks the item in view), and neither is learned by value with its control
    /// (<see cref="LibraryValues"/>).
    /// </summary>
    public static bool Applies(PlanRecorder plan, ItemsControl items) =>
        LocalBindings.IsBound(items, ItemsControl.ItemsSourceProperty)
            ? !ConstantBindings.IsLearnedConstant(items, ItemsControl.ItemsSourceProperty)
            : !LibraryValues.FromLibrary(items.GetType()) && plan.TemplateShown(items, ItemsControl.ItemsSourceProperty) is { } shown && !ConstantBindings.IsLearnedConstant(shown.Parent, shown.Property)
              && LocalBindings.Of(shown.Parent, shown.Property) is IDescription { Description: { } path } && ElementBindings.IsSimplePath(path);

    public static void Write(PlanRecorder plan, ItemsControl items, Panel panel, Func<Control, ImmutableArray<IPlanNode>> body, Func<Control, ImmutableArray<IPlanNode>> listed, BrowserFlags flags)
    {
        var path = plan.BoundPath(items, ItemsControl.ItemsSourceProperty) ?? Shown(plan, items);
        if (path is null)
        {
            plan.Fail("an ItemsControl without a bound ItemsSource");
            return;
        }

        if (ConstantBindings.IsBranch(items))
        {
            var children = SlotSpec.Bound(path);
            plan.Add(new BranchNode(Slots.Getter(children)) { Source = children });
            return;
        }

        if (TemplateSelectors.IsSelector(items.ItemTemplate))
        {
            ChosenItems.Write(plan, items, panel, path, body);
            return;
        }

        if (TypedItems.Templates(items) is { Count: > 1 } templates)
        {
            TypedItems.Write(plan, items, panel, path, templates, body);
            return;
        }

        if (panel.Children.FirstOrDefault() is Control first)
        {
            Learn(plan, items, path, first, body, listed, flags);
            return;
        }

        var filled = StandIns.Fill(items) ?? (StandIns.ItemType(plan.PathType(path)) is { } declared ? StandIns.Fill(items, declared) : null);
        using var standIn = flags.Keep(filled);
        if (filled is null || panel.Children.FirstOrDefault() is not Control learned)
        {
            plan.Fail("an empty list: there is no item to learn the item template from");
            return;
        }

        try
        {
            Learn(plan, items, path, learned, body, listed, flags);
        }
        catch (Exception error) when (error is not (OutOfMemoryException or Plans.PlanCompileException))
        {
            throw StandIns.Unlaid(items, items.Items, error);
        }
    }

    /// <summary>The path of a list its template shows from its templated control's bound list (<c>ItemsSource="{TemplateBinding Items}"</c>), followed.</summary>
    private static string? Shown(PlanRecorder plan, ItemsControl items)
    {
        if (plan.TemplateShown(items, ItemsControl.ItemsSourceProperty) is not { } shown)
        {
            return null;
        }

        plan.Follow(items, ItemsControl.ItemsSourceProperty);
        return plan.BoundPath(shown.Parent, shown.Property);
    }

    /// <summary>
    /// The item's body, from its first item, or by position when its look may depend on it and the positions differ. The
    /// stand-in lists realize the containers again, so under a panel's flags each container is named by its list and
    /// position, and the traces and the final write meet the same item under the same name (ENGINE-440, ENGINE-441).
    /// </summary>
    private static void Learn(PlanRecorder plan, ItemsControl items, string path, Control first, Func<Control, ImmutableArray<IPlanNode>> body, Func<Control, ImmutableArray<IPlanNode>> listed, BrowserFlags flags)
    {
        if (Hierarchies.Applies(first))
        {
            Hierarchies.Write(plan, items, path, listed);
            return;
        }

        var key = ItemIdentity.Path(items, first.DataContext);
        flags.Name(items, first, "i", 0);
        var traced = body(first);
        if (ItemPositions.Cycle(items, first) is { } cycle && ItemPositions.Places(items, first, body, flags, cycle.Count) is { IsEmpty: false } places)
        {
            plan.Add(ItemIdentity.Keyed(plan, ItemPositions.Same(places) ? new RepeatNode(PropertyPaths.Getter(path), traced) { Source = SlotSpec.Bound(path) } : new RepeatNode(PropertyPaths.Getter(path), places[0]) { Source = SlotSpec.Bound(path), Positions = places, Cycle = cycle.Cycle }, key, items));
            return;
        }

        if (ItemPositions.Matter(items) && ItemPositions.Learn(items, first, body, flags) is { IsEmpty: false } positions && !ItemPositions.Same(positions))
        {
            plan.Add(ItemIdentity.Keyed(plan, new RepeatNode(PropertyPaths.Getter(path), positions[0]) { Source = SlotSpec.Bound(path), Positions = positions }, key, items));
            return;
        }

        plan.Add(ItemIdentity.Keyed(plan, new RepeatNode(PropertyPaths.Getter(path), traced) { Source = SlotSpec.Bound(path) }, key, items));
    }
}
