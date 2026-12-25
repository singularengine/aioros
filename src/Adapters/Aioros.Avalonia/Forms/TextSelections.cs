using System.Globalization;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;

namespace Aioros.Avalonia.Forms;

/// <summary>
/// A text box whose selection or caret is bound two way posts them with its text, as Avalonia's text box updates the
/// view model as the user selects: its field is marked <c>data-aioros-selection</c>, the script sends
/// <c>{field}!s</c> as <c>start,end</c>, and the post sets the caret at the selection's end, then <c>SelectionStart</c> and
/// <c>SelectionEnd</c>, after the text (Avalonia's caret collapses the selection), so a command that acts on the selection acts on what the visitor selected.
/// </summary>
internal static class TextSelections
{
    private static readonly AvaloniaProperty[] Properties = [TextBox.SelectionStartProperty, TextBox.SelectionEndProperty, TextBox.CaretIndexProperty];

    /// <summary>The mark of a text box whose selection posts, its selection properties followed by the plan, which writes none of them; nothing for another.</summary>
    public static string Mark(PlanRecorder plan, TextBox box)
    {
        if (!Posts(box))
        {
            return string.Empty;
        }

        foreach (var property in Properties)
        {
            plan.Follow(box, property);
        }

        return " data-aioros-selection";
    }

    /// <summary>Sets the posted selection of a text box that posts one; nothing for another control or a value that is not two offsets within the text.</summary>
    public static void Bind(Control control, string? value)
    {
        if (control is not TextBox box || !Posts(box) || value?.Split(',') is not [var first, var second]
            || !int.TryParse(first, NumberStyles.None, CultureInfo.InvariantCulture, out var start) || !int.TryParse(second, NumberStyles.None, CultureInfo.InvariantCulture, out var end))
        {
            return;
        }

        var length = box.Text?.Length ?? 0;
        (start, end) = (Math.Min(start, length), Math.Min(end, length));
        box.SetCurrentValue(TextBox.CaretIndexProperty, end);
        box.SetCurrentValue(TextBox.SelectionStartProperty, start);
        box.SetCurrentValue(TextBox.SelectionEndProperty, end);
    }

    private static bool Posts(TextBox box) =>
        Properties.Any(property => LocalBindings.Of(box, property) is { } binding && BindingModes.WritesToSource(binding));
}
