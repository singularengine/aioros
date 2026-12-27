using System.Collections.Immutable;
using System.Globalization;

namespace Aioros.Runtime.Rendering;

/// <summary>
/// The toggles of the page's own state whose change the page's code handles (a theme switch's <c>IsCheckedChanged</c>):
/// each bound as a switch's field, its state travelling as the state node of the same path; a post that changes one from
/// that state runs the handler, so the engine answers it, as ASP.NET Web Forms raised a change event only for a value
/// that differed from its view state (ENGINE-887).
/// </summary>
public static class HandledFields
{
    /// <summary>The kind of such a toggle's field.</summary>
    public const string Kind = "handled";

    /// <summary>Why the plan leaves the post to the engine: it changes such a toggle; nothing otherwise.</summary>
    internal static string? Refusal(FieldLog fields, ImmutableDictionary<string, string> form) =>
        Changed(fields, form) is { Count: > 0 } changed ? "it changes fields whose change the page's code handles: " + string.Join(", ", changed) : null;

    /// <summary>The names of the toggles the post changes from the state it carries for them.</summary>
    internal static List<string> Changed(FieldLog fields, ImmutableDictionary<string, string> form) =>
        [.. fields.Fields.Where(field => !field.Button && field.Field is { Kind: Kind } spec && Held(fields, spec, form) != form.ContainsKey(PlanForms.FieldName(field))).Select(PlanForms.FieldName).Distinct(StringComparer.Ordinal)];

    /// <summary>The state the post carries for the toggle, or the one the page wrote when it carries none.</summary>
    private static bool Held(FieldLog fields, SlotSpec spec, ImmutableDictionary<string, string> form) =>
        fields.States.FirstOrDefault(state => !state.Modal && state.Field.Path == spec.Path) is { } state && form.TryGetValue("_s" + state.Index.ToString(CultureInfo.InvariantCulture) + ItemKeys.Suffix(state.ItemKey), out var posted)
            ? bool.TryParse(posted, out var flag) && flag
            : Slots.LocalPaths.TryRead(spec.Path!, out var local) && local.Initial is true;
}
