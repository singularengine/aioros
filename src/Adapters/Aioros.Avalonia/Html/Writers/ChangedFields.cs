using System.Globalization;
using Aioros.Avalonia.Plans;
using Aioros.Markup;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// The fields the framework's script posts as they change, as a two-way selection is (<c>data-change</c>): the fields of
/// a table bound two way (its row and header check boxes, TanStack Table's row selection), and a text box with
/// <c>a:Web.Delay</c> or bound two way with a <c>Delay</c>, posted that long after the visitor's last keystroke
/// (<c>data-delay</c>; LiveView's <c>phx-debounce</c>, WPF's and Avalonia's <c>Binding.Delay</c>).
/// </summary>
internal static class ChangedFields
{
    /// <summary><c> data-change</c> when a control of the container's own content (no template part) binds a property two way.</summary>
    public static string Posts(Control container) =>
        container.GetVisualDescendants().OfType<Control>().Any(control => control.TemplatedParent is null && TwoWay(control)) ? " data-change" : string.Empty;

    /// <summary>
    /// How long after the visitor's last keystroke a text box bound two way with no <c>Delay</c> posts its text, as
    /// Avalonia updates the source as the text changes and LiveView's <c>phx-debounce</c> waits for typing to pause.
    /// </summary>
    public const int TypingPause = 300;

    /// <summary>
    /// <c> data-change data-delay="…"</c>, in milliseconds, for a text box with <c>a:Web.Delay</c> above 0, or, without the
    /// hint, whose property is bound two way, after its binding's <c>Delay</c>, or <see cref="TypingPause"/> without one;
    /// <c> data-change</c> for a date picker's text box, posted when it changes as the picker parses its text when it
    /// loses the focus; nothing for a hint of 0.
    /// </summary>
    public static string Delayed(Control control, AvaloniaProperty property)
    {
        var hint = Web.GetDelay(control);
        var delay = !double.IsNaN(hint) ? hint
            : LocalBindings.Of(control, property) is { } binding && BindingModes.WritesToSource(binding) ? BindingModes.Delay(binding).TotalMilliseconds is > 0 and var delayed ? delayed : TypingPause
            : ElementReaders.Read(control, property) || Handled(control) ? TypingPause
            : 0;
        return delay > 0 ? string.Create(CultureInfo.InvariantCulture, $" data-change data-delay=\"{(long)delay}\"")
            : control is TextBox { Name: "PART_TextBox", TemplatedParent: CalendarDatePicker } ? " data-change"
            : string.Empty;
    }

    /// <summary>
    /// <c> data-change</c> for a check box, switch, radio button or toggle whose checked state is bound two way, so the
    /// browser posts it as it changes and the answer shows what Avalonia shows at once, its source updated as the state
    /// changes (a price that follows a yearly switch), as a two-way selection posts; nothing for a state bound one way or not at all.
    /// </summary>
    public static string Checked(Control toggle) => Checked(toggle, ToggleButton.IsCheckedProperty);

    /// <inheritdoc cref="Checked(Control)"/>
    public static string Checked(Control toggle, AvaloniaProperty property) =>
        (LocalBindings.Of(toggle, property) is { } binding && BindingModes.WritesToSource(binding)) || ElementReaders.Read(toggle, property) || Handled(toggle) ? " data-change" : string.Empty;

    /// <summary>Whether the page's code handles the field's change (<c>IsCheckedChanged</c>, <c>ValueChanged</c>), which runs as the post binds it (ENGINE-580).</summary>
    public static bool Handled(Control control) => Events.HandledEvents.Calls(control, Events.HandledEvents.Changed);

    /// <summary>The longest a dragged range waits before it posts the value it reached, while the pointer still holds it.</summary>
    public const int DragThrottle = 100;

    /// <summary>
    /// <c> data-change data-throttle="…"</c> for a slider whose value is bound two way: the browser posts the value it
    /// reaches at most every <see cref="DragThrottle"/> milliseconds while the thumb is dragged and the final one when it is
    /// released, as Avalonia updates the source as the thumb moves and LiveView's <c>phx-throttle</c> limits a range's
    /// events; nothing for a value bound one way or not at all.
    /// </summary>
    public static string Dragged(Control range, AvaloniaProperty property) =>
        Checked(range, property) is { Length: > 0 } posts ? string.Create(CultureInfo.InvariantCulture, $"{posts} data-throttle=\"{DragThrottle}\"") : string.Empty;

    private static bool TwoWay(Control control) =>
        AvaloniaPropertyRegistry.Instance.GetRegistered(control).Any(property => !property.IsReadOnly && LocalBindings.Of(control, property) is { } binding && BindingModes.WritesToSource(binding));
}
