using System.Collections.Immutable;

namespace Aioros.Runtime.Rendering;

/// <summary>
/// The fields and buttons written inside a flyout's content: a post that changes or presses one came from the flyout
/// while the browser showed it, and its answer writes the flyout open again (NAVIGATION-98), which the engine notes as it
/// binds the post and the plan notes for the request (<see cref="LocalValues.KeepOpen"/>), writing the popover of a flyout
/// it knows open (<see cref="KeptOpenNode"/>, ENGINE-1004). A flyout in a list's item, or whose target a binding may
/// hide (the engine then writes the flyout on its own), has no key the plan keeps, and the engine answers its posts
/// (ENGINE-972).
/// </summary>
public static class OverlaidFields
{
    /// <summary>Why the plan leaves the post to the engine: it changes or presses such a field the plan cannot keep the flyout of open; nothing otherwise.</summary>
    internal static string? Refusal(FieldLog fields, ImmutableDictionary<string, string> form) =>
        ChangedField(fields, form) is { } changed && !Keeps(changed) ? "it changes a field inside a flyout, which its answer writes open: " + PlanForms.FieldName(changed)
        : PressedField(fields, form) is { } pressed && !Keeps(pressed) ? "it presses a button inside a flyout, which its answer writes open: " + form[PlanForms.ButtonField]
        : null;

    /// <summary>Keeps open, for the request, the flyout the post changed or pressed a field of, and tells whether it could: false, keeping none, for a post from a flyout the plan cannot keep open (<see cref="Refusal"/>).</summary>
    internal static bool Keep(FieldLog fields, ImmutableDictionary<string, string> form)
    {
        if (Refusal(fields, form) is not null)
        {
            return false;
        }

        foreach (var field in new[] { ChangedField(fields, form), PressedField(fields, form) })
        {
            if (field?.Overlay is { } flyout)
            {
                LocalValues.KeepOpen(flyout);
            }
        }

        return true;
    }

    /// <summary>Whether the plan writes the field's flyout open for the request: a flyout it knows, out of any list, with the request's own state to note it in.</summary>
    private static bool Keeps(PlannedField field) => field.Overlay is not null && !field.Listed && LocalValues.InEffect;

    private static PlannedField? PressedField(FieldLog fields, ImmutableDictionary<string, string> form) =>
        form.TryGetValue(PlanForms.ButtonField, out var posted) && PlanForms.Parse(posted) is { } button && PlanForms.Pressed(fields, button) is { Overlaid: true } pressed
            ? pressed
            : null;

    private static PlannedField? ChangedField(FieldLog fields, ImmutableDictionary<string, string> form) =>
        form.TryGetValue(PlanForms.ChangeField, out var changed) ? fields.Fields.FirstOrDefault(field => !field.Button && field.Overlaid && field.Named(changed)) : null;
}
