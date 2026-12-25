using System.Globalization;
using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.LogicalTree;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>A property of an item's content bound to its item's selection, with its value when the item is selected and when it is not.</summary>
internal sealed record SelectedBinding(Control Element, AvaloniaProperty Property, object? Unselected, object? Selected);

/// <summary>
/// The properties of an item's content bound to the selection of their own item (<c>$parent[ListBoxItem].IsSelected</c>,
/// with its converter), as Avalonia evaluates them for either state, so the content is written at its unselected value
/// and its selected value is a rule under the item's checked label (<see cref="ItemStates"/>).
/// </summary>
internal static class SelectedBindings
{
    public static List<SelectedBinding> Of(Control container, List<Control> elements) =>
        [.. elements.SelectMany(element => RegisteredProperties.Of(element.GetType()).Select(property => Bound(container, element, property))).OfType<SelectedBinding>()];

    /// <summary>Sets each property to its value in the given state above its binding, until disposed.</summary>
    public static IDisposable Hold(IReadOnlyList<SelectedBinding> bound, bool selected)
    {
        var leases = bound.Select(binding => LocalBindings.Override(binding.Element, binding.Property, selected ? binding.Selected : binding.Unselected)).ToList();
        return new Leases(leases);
    }

    private static SelectedBinding? Bound(Control container, Control element, AvaloniaProperty property)
    {
        if (property.IsReadOnly || LocalBindings.Of(element, property) is not IDescription { Description: { } description }
            || !description.Contains("IsSelected", StringComparison.Ordinal) || !description.Contains("ListBoxItem", StringComparison.Ordinal)
            || !ReferenceEquals(element.GetLogicalAncestors().OfType<ListBoxItem>().FirstOrDefault(), container)
            || BindingOperations.GetBindingExpressionBase(element, property) is not { } expression)
        {
            return null;
        }

        var converter = BindingFormats.Converter(expression);
        var parameter = BindingFormats.Parameter(expression);
        object? Value(bool selected) => converter is null ? selected : converter.Convert(selected, property.PropertyType, parameter, CultureInfo.CurrentCulture);
        var (unselected, chosen) = (Value(false), Value(true));
        return unselected is BindingNotification || chosen is BindingNotification || ReferenceEquals(unselected, AvaloniaProperty.UnsetValue) || ReferenceEquals(chosen, AvaloniaProperty.UnsetValue)
            || !property.IsValidValue(unselected) || !property.IsValidValue(chosen)
            ? null
            : new SelectedBinding(element, property, unselected, chosen);
    }

    private sealed class Leases(List<IDisposable?> leases) : IDisposable
    {
        public void Dispose() => leases.ForEach(static lease => lease?.Dispose());
    }
}
