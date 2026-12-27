using System.Collections.Immutable;

namespace Aioros.Runtime.Rendering;

/// <summary>
/// The fields whose posted value the plan answers only when it is one the plan writes (<see cref="IFieldResolver.Holds"/>),
/// a calendar's hidden state among them (RANGES-177): a post carrying another value is left to the engine, which restores
/// what the value names, as ASP.NET Web Forms answered a post from the view state it carried.
/// </summary>
internal static class HeldFields
{
    /// <summary>Why the plan leaves the post to the engine: it carries such a value; nothing otherwise.</summary>
    public static string? Refusal(FieldLog fields, ImmutableDictionary<string, string> form, IFieldResolver resolver) =>
        Unheld(fields, form, resolver) is { Count: > 0 } unheld ? "fields whose posted state it does not write: " + string.Join(", ", unheld) : null;

    /// <summary>The names of the fields the post carries a value of that the plan does not answer.</summary>
    public static List<string> Unheld(FieldLog fields, ImmutableDictionary<string, string> form, IFieldResolver resolver)
    {
        var unheld = new List<string>();
        foreach (var field in fields.Fields)
        {
            if (field.Button || field.Field is not { } spec || !form.TryGetValue(PlanForms.FieldName(field), out var value))
            {
                continue;
            }

            var outer = OuterScopes.Swap(field.Outer);
            try
            {
                if (!resolver.Holds(spec, field.Scope, value))
                {
                    unheld.Add(PlanForms.FieldName(field));
                }
            }
            finally
            {
                OuterScopes.Swap(outer);
            }
        }

        return unheld;
    }
}
