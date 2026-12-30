using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;

namespace Aioros.Avalonia.Forms;

/// <summary>
/// The fields a page may hide whose values travel as control states (<see cref="ControlStates"/>): a field whose value
/// is bound two way to its model, on a control the page's XAML holds, that is or sits in an element whose visibility is
/// bound, also while the plan shows that element to learn what it holds. On the desktop its view model keeps what the
/// field gave it while the field is hidden; on the web the model is created again for every post and a hidden field is
/// neither written nor posted, so its value travels sealed, as ASP.NET Web Forms' view state carries a hidden panel's fields, and a post that shows the field binds its own value
/// over it (ENGINE-577). A masked box whose visitor typed nothing seals no text, as its model holds none, though its
/// text holds the mask's prompt (<see cref="Unfilled"/>). A field whose change the page's code handles travels the same way, so a post binds the
/// visitor's change over the value it had and raises its change event as the desktop does (ENGINE-582).
/// </summary>
internal static class HeldFields
{
    /// <summary>The control's value property when it is such a field, or nothing.</summary>
    public static AvaloniaProperty? Of(Control control) =>
        control.TemplatedParent is null && Value(control) is { } property && ControlStates.Parses(property.PropertyType)
        && (Html.Writers.ChangedFields.Handled(control) || (LocalBindings.Of(control, property) is { } binding && BindingModes.WritesToSource(binding)
            && control.GetLogicalAncestors().OfType<Control>().Prepend(control).Any(static shown => LocalBindings.HasBinding(shown, Visual.IsVisibleProperty) || LocalBindings.IsHeld(shown, Visual.IsVisibleProperty))))
            ? property
            : null;

    /// <summary>Whether the control is a masked box the visitor typed nothing in: its text is the mask's prompt alone, and its model holds no text.</summary>
    public static bool Unfilled(Control control, AvaloniaProperty property) =>
        control is MaskedTextBox { MaskProvider: { AssignedEditPositionCount: 0 } } && property == TextBox.TextProperty;

    /// <summary>Whether the property is a held field's value, restored as the field's binder takes a post.</summary>
    public static bool Holds(Control control, AvaloniaProperty property) => Of(control) == property;

    private static AvaloniaProperty? Value(Control control) => control switch
    {
        AutoCompleteBox => AutoCompleteBox.TextProperty,
        TextBox => TextBox.TextProperty,
        NumericUpDown => NumericUpDown.ValueProperty,
        RadioButton => null,
        ToggleButton => ToggleButton.IsCheckedProperty,
        Slider => RangeBase.ValueProperty,
        ComboBox or ListBox => SelectingItemsControl.SelectedIndexProperty,
        _ => null,
    };
}
