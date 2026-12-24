using System.Collections.Immutable;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace Aioros.Avalonia.Html.Variants;

/// <summary>
/// A control whose <c>IsHitTestVisible</c> is bound to the model, negated or not: written hit and passed through
/// (<see cref="StyleSheet.PassThrough"/>), and each render picks the one its value gives, as an overlay shown over a board only when
/// the game is over lets the pointer reach the board while it is hidden.
/// </summary>
internal static class HitTestStates
{
    public static bool Varies(Control control, HashSet<(Control, AvaloniaProperty)> expanding) =>
        !expanding.Contains((control, InputElement.IsHitTestVisibleProperty)) && LocalBindings.IsBound(control, InputElement.IsHitTestVisibleProperty);

    public static void WriteVariants(PlanRecorder plan, Control control, HashSet<(Control, AvaloniaProperty)> expanding, Action write)
    {
        var choices = FlagChoices.Of(plan, control, InputElement.IsHitTestVisibleProperty, fallback: true);
        expanding.Add((control, InputElement.IsHitTestVisibleProperty));
        try
        {
            if (choices is not var (yes, no))
            {
                write();
                return;
            }

            var hit = Variant(plan, control, hit: true, write);
            var through = Variant(plan, control, hit: false, write);
            plan.Add(new ConditionNode(yes.Getter, hit) { Source = yes.Spec });
            plan.Add(new ConditionNode(no.Getter, through) { Source = no.Spec });
        }
        finally
        {
            expanding.Remove((control, InputElement.IsHitTestVisibleProperty));
        }
    }

    private static ImmutableArray<IPlanNode> Variant(PlanRecorder plan, Control control, bool hit, Action write)
    {
        using (LocalBindings.Override(control, InputElement.IsHitTestVisibleProperty, hit))
        {
            plan.Begin(plan.Scope);
            write();
            return plan.End();
        }
    }
}
