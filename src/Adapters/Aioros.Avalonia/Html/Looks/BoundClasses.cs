using System.Collections.Immutable;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// Avalonia's <c>Classes.name="{Binding}"</c>: each bound class is an Avalonia property named with a reserved prefix,
/// which toggles the class when its value changes.
/// </summary>
internal static class BoundClasses
{
    private const string Prefix = "__AvaloniaReserved::Classes::";

    public static (AvaloniaProperty Property, string Name)? Next(Control control, HashSet<(Control, AvaloniaProperty)> expanding) =>
        AvaloniaPropertyRegistry.Instance.GetRegistered(control)
            .Where(property => property.Name.StartsWith(Prefix, StringComparison.Ordinal) && !expanding.Contains((control, property))
                && Plans.LocalBindings.Of(control, property) is not null)
            .Select(property => ((AvaloniaProperty, string)?)(property, property.Name[Prefix.Length..]))
            .FirstOrDefault();

    /// <summary>Whether the model binds the class on the control (<c>Classes.name="{Binding}"</c>).</summary>
    public static bool Binds(Control control, string name) =>
        AvaloniaPropertyRegistry.Instance.FindRegistered(control, Prefix + name) is { } property && Plans.LocalBindings.Of(control, property) is not null;

    /// <summary>Writes the control with the class and without it, each as Avalonia styles it, chosen by the bound value.</summary>
    public static void WriteVariants(PlanRecorder plan, Control control, (AvaloniaProperty Property, string Name) bound, HashSet<(Control, AvaloniaProperty)> expanding, Action write)
    {
        var choices = FlagChoices.Of(plan, control, bound.Property, fallback: false);
        expanding.Add((control, bound.Property));
        if (choices is not { } chosen)
        {
            write();
            expanding.Remove((control, bound.Property));
            return;
        }

        var had = control.Classes.Contains(bound.Name);
        var kept = LocalValues.Of(control);
        try
        {
            var on = Variant(plan, control, bound.Name, true, kept, write);
            var off = Variant(plan, control, bound.Name, false, kept, write);
            var (yes, no) = chosen;
            plan.Add(new ConditionNode(yes.Getter, on) { Source = yes.Spec });
            plan.Add(new ConditionNode(no.Getter, off) { Source = no.Spec });
        }
        finally
        {
            Toggle(control, bound.Name, had, kept);
            expanding.Remove((control, bound.Property));
        }
    }

    private static void Toggle(Control control, string name, bool value, LocalValues kept) => Settled.Change(control, () =>
    {
        control.Classes.Set(name, value);
        if (!value)
        {
            kept.Restore();
        }
    });

    private static ImmutableArray<IPlanNode> Variant(PlanRecorder plan, Control control, string name, bool value, LocalValues kept, Action write)
    {
        Toggle(control, name, value, kept);
        plan.Begin(plan.Scope);
        write();
        return plan.End();
    }
}
