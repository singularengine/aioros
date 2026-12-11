using System.Collections.Immutable;

namespace Aioros.Runtime.Rendering;

/// <summary>
/// The fields of buttons, menu items and drop targets a render wrote disabled (their own <c>IsEnabled</c> false, or a
/// disabled ancestor's): their command's description under a kind that runs nothing. A post pressing one is bound and
/// the page looked at again, as the engine checks the control once the post is bound, since its enabled state may follow
/// a posted input: a button that is then enabled runs; one still disabled is refused (<c>409</c>), as the browser sends no
/// disabled button and the desktop control takes no click, unless its command cannot execute, which disables it as well
/// and leaves the post to the engine, which tells the two apart (SSR-491).
/// </summary>
public static class DisabledButtons
{
    private const string Prefix = "disabled-";

    /// <summary>The field of a button written disabled, from the field it has when enabled.</summary>
    public static SlotSpec Of(SlotSpec field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return Holds(field) ? field : field with { Kind = Prefix + field.Kind };
    }

    /// <summary>Whether the field is a button written disabled.</summary>
    public static bool Holds(SlotSpec? field) => field?.Kind.StartsWith(Prefix, StringComparison.Ordinal) == true;

    /// <summary>The field a button written disabled has when enabled, which describes its command; any other field as it is.</summary>
    public static SlotSpec Enabled(SlotSpec field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return Holds(field) ? field with { Kind = field.Kind[Prefix.Length..] } : field;
    }

    internal static async ValueTask<PostStatus?> PressAsync(RenderPlan plan, ImmutableArray<object?> models, ImmutableDictionary<string, string> form, IFieldResolver resolver, Func<SlotSpec, bool> runs,
        (List<(PlannedField Field, FieldBinding? Binding)> Bindings, ViewTarget Target, (ViewTarget Target, int Id) Button, string Posted) post)
    {
        var (bindings, target, button, posted) = post;
        if (PlanForms.Kept(bindings, target, resolver, static _ => true) is not { } undo)
        {
            return null;
        }

        PlanForms.Bind(bindings, target, form, static _ => true);
        var found = PlanForms.Find(PlanForms.Fields(plan, models), button, posted, resolver);
        if (found is { } enabled && !Holds(enabled.Field.Field) && runs(enabled.Field.Field!))
        {
            return await PlanForms.RunAsync(enabled, posted);
        }

        undo();
        return found is { } disabled && Holds(disabled.Field.Field) ? Refused(disabled) : null;
    }

    /// <summary>A disabled button's press: refused while its command could run, left to the engine when it cannot execute.</summary>
    internal static PostStatus? Refused((PlannedField Field, FieldCommand Command, object? Parameter) pressed)
    {
        var outer = OuterScopes.Swap(pressed.Field.Outer);
        try
        {
            return pressed.Command.CanExecute(pressed.Field.Scope, pressed.Parameter) ? PostStatus.Conflict : null;
        }
        finally
        {
            OuterScopes.Swap(outer);
        }
    }
}
