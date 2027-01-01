using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// Whether a style's selector, as Avalonia writes it, applies to a control at rest: a type (exact, or <c>:is(Type)</c> for it
/// and the types derived from it), classes, a name and positions (<c>:nth-child</c>, <c>:nth-last-child</c>), joined by
/// descendant (a space) and child (<c>&gt;</c>) steps, with
/// <c>,</c> between alternatives. A state (<c>:pointerover</c>), a template step or a nesting selector applies to no control
/// at rest, as Avalonia matches them only while that state or that template holds.
/// </summary>
internal static partial class SelectorText
{
    public static bool Matches(string selector, Control control) => Matches(selector, control, bound: false);

    /// <summary>
    /// Whether the selector applies to the control at rest, or would for some value of the classes the model binds on it
    /// and its ancestors (<c>Classes.featured="{Binding}"</c>, <see cref="BoundClasses"/>): what one item of a list holds
    /// then holds for every item, whichever classes its model gives it.
    /// </summary>
    public static bool Matches(string selector, Control control, bool bound) =>
        selector.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Any(alternative => MatchesSteps(Steps(alternative), control, bound));

    /// <summary>
    /// The positions (<c>:nth-child</c>, <c>:nth-last-child</c>) the selector names a list container's place by: those of
    /// the steps that, with the steps before them and without their positions, match the container at rest or for some
    /// value of the classes the model binds; a position on another element (another list's items, an element inside the
    /// item) names none.
    /// </summary>
    public static IEnumerable<(bool FromEnd, string Argument)> Places(string selector, Control container) =>
        selector.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).SelectMany(alternative =>
        {
            var steps = Steps(alternative);
            return steps.Select((step, index) => (Step: step, Index: index))
                .Where(entry => Simple().Match(entry.Step.Simple) is { Success: true } match && match.Groups["position"].Success
                    && MatchesSteps([.. steps.Take(entry.Index), (Unplaced().Replace(entry.Step.Simple, string.Empty), entry.Step.Child)], container, bound: true))
                .SelectMany(entry => Simple().Match(entry.Step.Simple) is var match
                    ? match.Groups["position"].Captures.Select((capture, index) => (capture.Value == "nth-last-child", match.Groups["argument"].Captures[index].Value))
                    : []);
        });

    private static List<(string Simple, bool Child)> Steps(string selector)
    {
        var steps = new List<(string Simple, bool Child)>();
        var child = false;
        foreach (var token in Tokens().Matches(selector).Select(static match => match.Value))
        {
            if (token == ">")
            {
                child = true;
                continue;
            }

            steps.Add((token, child));
            child = false;
        }

        return steps;
    }

    private static bool MatchesSteps(List<(string Simple, bool Child)> steps, Control control, bool bound)
    {
        if (steps.Count == 0 || !MatchesSimple(steps[^1].Simple, control, bound))
        {
            return false;
        }

        StyledElement? current = control;
        for (var index = steps.Count - 2; index >= 0; index--)
        {
            var direct = steps[index + 1].Child;
            current = current?.Parent;
            while (current is Control ancestor && !MatchesSimple(steps[index].Simple, ancestor, bound))
            {
                if (direct)
                {
                    return false;
                }

                current = current.Parent;
            }

            if (current is null)
            {
                return false;
            }
        }

        return true;
    }

    private static bool MatchesSimple(string simple, Control control, bool bound)
    {
        var match = Simple().Match(simple);
        if (!match.Success)
        {
            return false;
        }

        var type = match.Groups["type"].Value;
        var derived = match.Groups["is"].Value;
        return (type.Length == 0 || control.GetType().Name == type)
            && (derived.Length == 0 || Lineage(control.GetType()).Contains(derived, StringComparer.Ordinal))
            && (match.Groups["name"].Value is not { Length: > 0 } name || control.Name == name)
            && match.Groups["class"].Captures.All(capture => control.Classes.Contains(capture.Value) || (bound && BoundClasses.Binds(control, capture.Value)))
            && match.Groups["position"].Captures.Select((capture, index) => (capture.Value, Argument: match.Groups["argument"].Captures[index].Value))
                .All(position => Position(control, position.Value == "nth-last-child", position.Argument));
    }

    /// <summary>Whether the control's place among its panel's children is one <c>:nth-child(an+b)</c> or <c>:nth-last-child(an+b)</c> names (MOTION-29).</summary>
    private static bool Position(Control control, bool fromEnd, string argument)
    {
        if (control.GetVisualParent() is not Panel panel)
        {
            return false;
        }

        var index = panel.Children.IndexOf(control);
        if (index < 0)
        {
            return false;
        }

        var place = fromEnd ? panel.Children.Count - index : index + 1;
        var (step, offset) = Linear(argument);
        return step == 0 ? place == offset : (place - offset) % step == 0 && (place - offset) / step >= 0;
    }

    /// <summary>The step and the offset of an <c>an+b</c> argument, <c>odd</c>, <c>even</c> or a place, as <see cref="Position"/> reads it.</summary>
    public static (int Step, int Offset) Linear(string text) => text.Replace(" ", string.Empty, StringComparison.Ordinal) switch
    {
        "odd" => (2, 1),
        "even" => (2, 0),
        var plain when plain.Contains('n', StringComparison.Ordinal) => Stepped(plain),
        var plain => (0, int.Parse(plain, System.Globalization.CultureInfo.InvariantCulture)),
    };

    private static (int Step, int Offset) Stepped(string text)
    {
        var parts = text.Split('n');
        var step = parts[0] switch { "" or "+" => 1, "-" => -1, var number => int.Parse(number, System.Globalization.CultureInfo.InvariantCulture) };
        return (step, parts[1].Length == 0 ? 0 : int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture));
    }

    private static IEnumerable<string> Lineage(Type? type)
    {
        for (; type is not null; type = type.BaseType)
        {
            yield return type.Name;
        }
    }

    [GeneratedRegex(@":nth-(?:last-)?child\([^)]+\)")]
    private static partial Regex Unplaced();

    [GeneratedRegex(@">|[^\s>]+")]
    private static partial Regex Tokens();

    [GeneratedRegex(@"^(?::is\((?:\w+\|)?(?<is>\w+)\))?(?:(?:\w+\|)?(?<type>\w+))?(?:\.(?<class>[\w-]+)|#(?<name>[\w-]+))*(?::(?<position>nth-child|nth-last-child)\((?<argument>[^)]+)\))*$")]
    private static partial Regex Simple();
}
