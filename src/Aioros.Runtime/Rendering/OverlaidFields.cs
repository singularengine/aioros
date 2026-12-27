using System.Collections.Immutable;

namespace Aioros.Runtime.Rendering;

/// <summary>
/// The fields written inside a flyout's content: a post that changes one came from the flyout while the browser showed
/// it, and its answer writes the flyout open again (NAVIGATION-98), which the engine notes as it binds the post and a
/// plan, writing the flyout's popover as it was compiled, cannot; so the engine answers it (ENGINE-972).
/// </summary>
public static class OverlaidFields
{
    /// <summary>Why the plan leaves the post to the engine: it changes such a field; nothing otherwise.</summary>
    internal static string? Refusal(FieldLog fields, ImmutableDictionary<string, string> form) =>
        Changed(fields, form) is { } changed ? "it changes a field inside a flyout, which its answer writes open: " + changed : null;

    /// <summary>The name of the field inside a flyout the post names as its change, or nothing.</summary>
    internal static string? Changed(FieldLog fields, ImmutableDictionary<string, string> form) =>
        form.TryGetValue(PlanForms.ChangeField, out var changed) && fields.Fields.FirstOrDefault(field => !field.Button && field.Overlaid && field.Named(changed)) is { } field
            ? PlanForms.FieldName(field)
            : null;
}
