using System.Collections.Immutable;

namespace Aioros.Runtime.Rendering;

/// <summary>
/// Runs a pressed button's command ahead of its post, on a copy of the visitor's models that nothing keeps (an instant
/// answer's warm-up): the button is found among those the models' render writes, as a post finds it, no field is bound,
/// and its command runs only when <c>runs</c> takes it (one the generator proved only changes the view), it moves
/// nothing and it can execute.
/// </summary>
public static class AheadPresses
{
    /// <summary>Runs the button a post would press on <paramref name="models"/>; whether it ran.</summary>
    /// <param name="plan">The page's plan.</param>
    /// <param name="models">The copy of the visitor's models.</param>
    /// <param name="posted">The pressed button's value, <c>token|parameter</c>.</param>
    /// <param name="resolver">The plan's fields.</param>
    /// <param name="runs">Whether the button's command may run ahead.</param>
    /// <returns>Whether the command ran.</returns>
    public static async ValueTask<bool> RunAsync(RenderPlan plan, ImmutableArray<object?> models, string posted, IFieldResolver resolver, Func<SlotSpec, bool> runs)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(posted);
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(runs);
        if (PlanForms.Parse(posted) is not { } button
            || PlanForms.Find(PlanForms.Fields(plan, models), button, posted, resolver) is not { } pressed
            || pressed.Field.Field is not { } spec || DisabledButtons.Holds(spec) || pressed.Command.DropAsync is not null || !runs(spec) || !Enabled(pressed))
        {
            return false;
        }

        await PlanForms.RunAsync(pressed, posted);
        return true;
    }

    private static bool Enabled((PlannedField Field, FieldCommand Command, object? Parameter) pressed)
    {
        var outer = OuterScopes.Swap(pressed.Field.Outer);
        try
        {
            return pressed.Command.CanExecute(pressed.Field.Scope, pressed.Parameter);
        }
        finally
        {
            OuterScopes.Swap(outer);
        }
    }
}
