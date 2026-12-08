using System.Collections.Immutable;

namespace Aioros.Runtime.Rendering;

/// <summary>The page's fields as a post leaves them: its local inputs bound in Avalonia's order, each as the inputs before it leave it (ENGINE-324).</summary>
internal static class SettledFields
{
    /// <summary>
    /// The page's fields once the post's values of its local inputs are written into the request's own state, one input at
    /// a time in the order Avalonia binds them (the page's order, the changed field last), the page described again after
    /// each whose value changed: an input another local input enables or disables (<c>IsEnabled="{Binding !#a.IsChecked}"</c>)
    /// is bound as it then is, its posted value dropped while it is disabled; each with the value posted under the name the
    /// browser gave it, as the engine binds each control by the name it was written with, though an input another hides or
    /// shows shifts the names of those after it; an input the browser did not show binds nothing.
    /// </summary>
    public static FieldLog Of(RenderPlan plan, ImmutableArray<object?> models, ImmutableDictionary<string, string> form, IFieldResolver resolver)
    {
        var fields = PlanForms.Fields(plan, models);
        if (!LocalValues.InEffect || PlanForms.ViewOf(form) is not { } target)
        {
            return fields;
        }

        var changed = form.TryGetValue(PlanForms.ChangeField, out var named) && named.Length > 0 ? named : null;
        var browser = Locals(fields, resolver).GroupBy(static local => local.Field.Token, StringComparer.Ordinal)
            .ToDictionary(static group => group.Key, static group => Key(group.First().Field), StringComparer.Ordinal);
        var shown = browser.GroupBy(static pair => pair.Value).ToDictionary(static group => group.Key, static group => group.Select(static pair => pair.Key).ToList());
        var current = fields;
        foreach (var token in browser.Keys.OrderBy(token => token == changed).ToList())
        {
            var key = browser[token];
            var now = Tokens(current, resolver, key).ElementAtOrDefault(shown[key].IndexOf(token));
            if (now is null || !Bound(Locals(current, resolver).Where(local => local.Field.Token == now).ToList(), target, Rename(form, now == token ? ImmutableDictionary<string, string>.Empty : ImmutableDictionary<string, string>.Empty.Add(now, token))))
            {
                continue;
            }

            current = PlanForms.Fields(plan, models);
            fields = current.Fields.Select(static field => field.Token).SequenceEqual(fields.Fields.Select(static field => field.Token)) ? current : fields;
        }

        Name(fields, shown, resolver);
        return fields;
    }

    /// <summary>Gives each local input's field of the settled page the name the browser gave the same field of that input, by position, or none when the browser did not show it.</summary>
    private static void Name(FieldLog fields, Dictionary<int, List<string>> shown, IFieldResolver resolver)
    {
        var names = Locals(fields, resolver).Select(static local => Key(local.Field)).Distinct()
            .SelectMany(key => Tokens(fields, resolver, key).Select((token, index) => (Token: token, Name: shown.TryGetValue(key, out var posted) ? posted.ElementAtOrDefault(index) : null)))
            .ToList();
        fields.Moved = [.. names.Where(static name => name.Name is null).Select(static name => name.Token)];
        fields.Renamed = names.Where(static name => name.Name is not null && name.Name != name.Token).ToImmutableDictionary(static name => name.Token, static name => name.Name!, StringComparer.Ordinal);
    }

    /// <summary>The post as the settled page's local inputs read it: each renamed input's value under the name it now has.</summary>
    public static ImmutableDictionary<string, string> Form(FieldLog fields, ImmutableDictionary<string, string> form) =>
        Rename(form, fields.Renamed);

    private static ImmutableDictionary<string, string> Rename(ImmutableDictionary<string, string> form, ImmutableDictionary<string, string> renamed)
    {
        if (renamed.IsEmpty)
        {
            return form;
        }

        var builder = form.ToBuilder();
        foreach (var token in renamed.Keys)
        {
            builder.Remove("f" + token);
        }

        foreach (var (token, name) in renamed)
        {
            if (form.TryGetValue("f" + name, out var value))
            {
                builder["f" + token] = value;
            }
        }

        if (form.TryGetValue(PlanForms.ChangeField, out var changed) && changed.Length > 0)
        {
            builder[PlanForms.ChangeField] = renamed.FirstOrDefault(pair => pair.Value == changed).Key ?? (renamed.ContainsKey(changed) ? string.Empty : changed);
        }

        return builder.ToImmutable();
    }

    /// <summary>The names of a local input's fields, in the page's order.</summary>
    private static List<string> Tokens(FieldLog fields, IFieldResolver resolver, int key) =>
        [.. Locals(fields, resolver).Where(local => Key(local.Field) == key).Select(static local => local.Field.Token).Distinct(StringComparer.Ordinal)];

    /// <summary>The key of the local input a field posts, which a field keeps while the page is described again.</summary>
    private static int Key(PlannedField field) => Slots.LocalPaths.TryRead(field.Field!.Path!, out var path) ? path.Key : -1;

    private static readonly object Unset = new();

    /// <summary>Binds one local input's field and says whether the request's own state took another value for it.</summary>
    private static bool Bound(List<(PlannedField Field, FieldBinding? Binding)> local, ViewTarget target, ImmutableDictionary<string, string> form)
    {
        if (local.Count == 0 || !Slots.LocalPaths.TryRead(local[0].Field.Field!.Path!, out var path))
        {
            return false;
        }

        var before = LocalValues.TryGet(path.Key, out var held) ? held : Unset;
        PlanForms.Bind(local, target, form, static _ => true);
        return !Equals(before, LocalValues.TryGet(path.Key, out var now) ? now : Unset);
    }

    /// <summary>The local inputs of the settled page the browser showed (<see cref="FieldLog.Moved"/>).</summary>
    public static List<(PlannedField Field, FieldBinding? Binding)> Posted(FieldLog fields, IFieldResolver resolver) =>
        [.. Locals(fields, resolver).Where(local => !fields.Moved.Contains(local.Field.Token))];

    public static List<(PlannedField Field, FieldBinding? Binding)> Locals(FieldLog fields, IFieldResolver resolver) =>
        [.. fields.Fields.Where(static field => !field.Button && field.Field is { Path: { } path } && Slots.LocalPaths.TryRead(path, out _)).Select(field => (field, resolver.Binding(field.Field!)))];
}
