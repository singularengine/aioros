using Avalonia;

namespace Aioros.Avalonia.Plans;

/// <summary>
/// The slots of a bound flag's two values, as Avalonia gives the binding to a <c>bool</c> property: its path with the
/// negations it is written with (<c>!Path</c>, <c>!!Path</c>), or the converter it runs.
/// </summary>
internal static class FlagChoices
{
    /// <summary>The slot that holds while the flag is true and the one that holds while it is false, or nothing for a binding the plan does not follow.</summary>
    public static (Slot Yes, Slot No)? Of(PlanRecorder plan, AvaloniaObject target, AvaloniaProperty property, bool fallback)
    {
        var inverse = plan.NegatedPath(target, property) is { } once ? "!" + once : plan.DoublyNegatedPath(target, property) is { } twice ? "!!" + twice : null;
        if (inverse is null && BoundConverters.Of(plan, target, property) is { } converted && BoundConverters.Of(plan, target, property, negate: true) is { } negated)
        {
            return (new Slot(converted.Getter, converted.Spec!), new Slot(negated.Getter, negated.Spec!));
        }

        return (inverse ?? plan.BoundPath(target, property)) is { } path ? (Flags.Logical(path, fallback), Flags.Logical(path, fallback, complement: true)) : null;
    }
}
