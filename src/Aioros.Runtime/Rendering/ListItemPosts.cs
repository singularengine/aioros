using System.Collections.Immutable;

namespace Aioros.Runtime.Rendering;

/// <summary>The fields a post's items are bound on, and whether it binds only the field it names as changed.</summary>
public sealed record HeldItems(FieldLog Fields, bool ChangedOnly);

/// <summary>Whether the lists and the list items a post names still stand where the page wrote them (decision "List items posted by key").</summary>
public static class ListItemPosts
{
    /// <summary>The least structural id: a field named by its control's place takes an id from here up, above every numbered one.</summary>
    public const int Structural = 1 << 30;

    /// <summary>
    /// The page's fields once the post's lists are the ones its page wrote. Otherwise the fields written before the first
    /// list, which no list can shift, and the fields of list items the post names by their keys are bound (a list that follows a filter, or a category ticked above it) and the lists looked at again, the field the
    /// post names as changed left out, since the browser showed them before that change; when they still differ, a post
    /// that only changed such a field binds that field alone, and anything else is refused with what was bound put back.
    /// </summary>
    public static async ValueTask<HeldItems?> HoldsItemsAsync(RenderPlan plan, ImmutableArray<object?> models, ImmutableDictionary<string, string> form, IFieldResolver resolver, (FieldLog Fields, List<(PlannedField Field, FieldBinding? Binding)> Bindings, ViewTarget Target) post)
    {
        var (fields, bindings, target) = post;
        if (Holds(fields, form, target))
        {
            return new HeldItems(fields, false);
        }

        var changed = form.TryGetValue(PlanForms.ChangeField, out var named) && named.Length > 0 ? named : null;
        var limit = Limit(form, target, fields.ShapeOf(target));
        var opening = fields.Fields.TakeWhile(field => !field.Listed || field.Target != target).Select(static field => field.Token).ToHashSet(StringComparer.Ordinal);
        bool Early(PlannedField field) => !field.Button && !field.Listed && BeforeLists(field.Id, limit, opening.Contains(field.Token));
        bool Before(PlannedField field) => (Early(field) || Standing(field, form)) && !field.Named(changed);
        var undo = bindings.Exists(pair => pair.Field.Target == target && Before(pair.Field)) ? PlanForms.Kept(bindings, target, resolver, Before) : null;
        if (undo is not null)
        {
            PlanForms.Bind(bindings, target, form, Before);
            await PostClock.SettledAsync();
            var again = PlanForms.Fields(plan, models);
            if (Holds(again, form, target))
            {
                return new HeldItems(again, false);
            }
        }

        if (changed is not null && !form.ContainsKey(PlanForms.ButtonField) && bindings.Exists(pair => pair.Field.Target == target && Early(pair.Field) && pair.Field.Named(changed)))
        {
            return new HeldItems(fields, true);
        }

        undo?.Invoke();
        return null;
    }

    /// <summary>
    /// Whether a field of a list item is one the post names by its key and this render writes, so it stands for the same
    /// item whatever the lists around it hold: a category's check box ticked above the results it filters.
    /// </summary>
    private static bool Standing(PlannedField field, ImmutableDictionary<string, string> form) =>
        !field.Button && field.Listed && Named(field.Token, form);

    /// <summary>Whether the post names this keyed token as one of its fields.</summary>
    public static bool Named(string token, ImmutableDictionary<string, string> form)
    {
        ArgumentNullException.ThrowIfNull(token);
        ArgumentNullException.ThrowIfNull(form);
        return ItemKeys.Keyed(token) && form.ContainsKey("f" + token);
    }

    private static bool Holds(FieldLog fields, ImmutableDictionary<string, string> form, ViewTarget target) =>
        ShapeHolds(fields.ShapeOf(target), form, target) && !Stale(fields.Fields.Select(static field => field.Token), form, target);

    /// <summary>Whether the post carries no mark of its region's lists, or the mark of the lists this render wrote.</summary>
    public static bool ShapeHolds(string? mark, ImmutableDictionary<string, string> form, ViewTarget target)
    {
        ArgumentNullException.ThrowIfNull(form);
        return !form.TryGetValue(PlanForms.ShapeName(target), out var posted) || ItemKeys.ShapeDigest(posted).SequenceEqual(ItemKeys.ShapeDigest(mark));
    }

    /// <summary>The id below which a field stands before every list of the page the post came from and of this render.</summary>
    public static int Limit(ImmutableDictionary<string, string> form, ViewTarget target, string? mark)
    {
        ArgumentNullException.ThrowIfNull(form);
        return Math.Min(ItemKeys.ShapeFirst(form.GetValueOrDefault(PlanForms.ShapeName(target))), ItemKeys.ShapeFirst(mark));
    }

    /// <summary>
    /// Whether a field stands before every list of its region: a numbered field by its id below the lists' first, a field
    /// named by its structural id, which no list numbers, by being written before the region's first listed field.
    /// </summary>
    public static bool BeforeLists(int id, int limit, bool writtenBeforeLists) => id >= Structural ? writtenBeforeLists : id < limit;

    /// <summary>Whether the post carries a travelling state of a list item this render does not write.</summary>
    public static bool StatesGone(FieldLog fields, ImmutableDictionary<string, string> form)
    {
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(form);
        return form.Keys.Any(name => PlanForms.IsState(name) && ItemKeys.Keyed(name) && PlanStates.StateOf(fields, name) is null);
    }

    /// <summary>Whether the post names a list item of its view by a key the render does not write at that token: its fields, its button or the field it changed.</summary>
    public static bool Stale(IEnumerable<string> written, ImmutableDictionary<string, string> form, ViewTarget target)
    {
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(form);
        var named = KeyedTokens(form).Where(token => PlanForms.Parse(token + "|") is { } field && field.Target == target).ToList();
        if (named.Count == 0)
        {
            return false;
        }

        var tokens = written.ToHashSet(StringComparer.Ordinal);
        return !named.TrueForAll(tokens.Contains);
    }

    /// <summary>The tokens of the list items a post names: its fields', its button's and the changed field's.</summary>
    private static IEnumerable<string> KeyedTokens(ImmutableDictionary<string, string> form)
    {
        var posted = form.Keys.Where(static name => name.StartsWith('f') && ItemKeys.Keyed(name)).Select(static name => name[1..]);
        var button = form.GetValueOrDefault(PlanForms.ButtonField) is { } value && value.IndexOf('|', StringComparison.Ordinal) is var bar and > 0 ? value[..bar] : string.Empty;
        return posted.Concat(new[] { button, form.GetValueOrDefault(PlanForms.ChangeField) ?? string.Empty }.Where(static token => ItemKeys.Keyed(token)));
    }
}
