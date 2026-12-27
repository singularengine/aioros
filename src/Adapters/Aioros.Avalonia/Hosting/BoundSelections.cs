using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.LogicalTree;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// Gives a page its model as a desktop window bound to that model shows it (ENGINE-990). A control that always keeps a
/// selection (a tab control) and gets its items from the model selects its first item as they arrive and writes it back
/// before it selects the one its binding deferred (<c>SelectingItemsControl.EndUpdating</c>, Avalonia 12.2.1): one whose
/// model holds a selection takes the model without keeping a selection, so it selects the model's own and writes nothing
/// else back; one whose model holds none takes it as Avalonia gives it, writing its first item back.
/// </summary>
internal static class BoundSelections
{
    public static void Show(Control control, object? model)
    {
        var held = model is null ? [] : Held(control, model);
        foreach (var (selecting, _) in held)
        {
            selecting.SetValue(Selections.Mode, selecting.GetValue(Selections.Mode) & ~SelectionMode.AlwaysSelected);
        }

        control.DataContext = model;
        foreach (var (selecting, mode) in held)
        {
            if (mode is { } local)
            {
                selecting.SetValue(Selections.Mode, local);
            }
            else
            {
                selecting.ClearValue(Selections.Mode);
            }
        }
    }

    private static List<(SelectingItemsControl Control, SelectionMode? Mode)> Held(Control control, object model) =>
        [.. control.GetSelfAndLogicalDescendants().OfType<SelectingItemsControl>()
            .Where(selecting => selecting.ItemCount == 0 && selecting.GetValue(Selections.Mode).HasFlag(SelectionMode.AlwaysSelected)
                && LocalBindings.HasBinding(selecting, ItemsControl.ItemsSourceProperty) && Inherits(selecting, control) && Chosen(selecting, model))
            .Select(selecting => (selecting, selecting.IsSet(Selections.Mode) ? selecting.GetValue(Selections.Mode) : (SelectionMode?)null))];

    private static bool Inherits(SelectingItemsControl selecting, Control control) =>
        selecting.GetSelfAndLogicalAncestors().OfType<StyledElement>().TakeWhile(element => !ReferenceEquals(element, control))
            .All(element => !element.IsSet(StyledElement.DataContextProperty) && !LocalBindings.HasBinding(element, StyledElement.DataContextProperty));

    private static bool Chosen(SelectingItemsControl selecting, object model) =>
        Value(selecting, SelectingItemsControl.SelectedItemProperty, model) is not null
        || Value(selecting, SelectingItemsControl.SelectedIndexProperty, model) is int index && index >= 0;

    private static object? Value(SelectingItemsControl selecting, AvaloniaProperty property, object model)
    {
        if (BindingOperations.GetBindingExpressionBase(selecting, property) is not IDescription { Description: { } path } || !ElementBindings.IsSimplePath(path))
        {
            return null;
        }

        try
        {
            return PropertyPaths.Getter(path)(model);
        }
        catch (Exception error) when (error is InvalidOperationException or NullReferenceException or ArgumentException)
        {
            return null;
        }
    }

    private sealed class Selections : SelectingItemsControl
    {
        public static StyledProperty<SelectionMode> Mode => SelectionModeProperty;
    }
}
