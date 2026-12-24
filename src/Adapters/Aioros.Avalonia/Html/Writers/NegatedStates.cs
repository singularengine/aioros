using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// A check, a switch's or an expansion's <c>bool</c> state bound through Avalonia's logical not (<c>{Binding !Path}</c>,
/// <c>{Binding !!Path}</c>), written where the plan reads it as Avalonia converts the value, a value it cannot convert
/// leaving the state's default, false (ENGINE-548, ENGINE-549).
/// </summary>
internal static class NegatedStates
{
    /// <summary>
    /// Writes <paramref name="text"/> while the negated state holds (<paramref name="test"/> <c>true</c>) or while it does
    /// not (<c>false</c>), never for an indeterminate test, which a negated state cannot be; false when the state is not
    /// bound through a negation or the page is not planned.
    /// </summary>
    public static bool Write(HtmlContext context, AvaloniaObject control, AvaloniaProperty property, string text, string test = "true")
    {
        if (!context.Plan.Planning || context.Plan.Negations(control, property) is not { } path)
        {
            return false;
        }

        if (test is "true" or "false")
        {
            var slot = Flags.Logical(path, fallback: false, complement: test == "false");
            context.Plan.Add(new ConditionNode(slot.Getter, [new LiteralNode(text)]) { Source = slot.Spec });
        }

        return true;
    }
}
