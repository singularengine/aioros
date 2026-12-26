using System.Collections;
using System.Collections.Immutable;
using System.Reflection;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Diagnostics;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Variants;

/// <summary>
/// The <c>DataTriggerBehavior</c>s of Avalonia's XAML behaviors a control holds, each comparing its bound value with its
/// <c>Value</c> and running its <c>ChangePropertyAction</c>s when the comparison holds. An action sets its target's
/// property and nothing sets it back, so a render is what its triggers' conditions, in their order, make of the control
/// as it was before them: the plan writes the control once per combination of the conditions, each replayed by the
/// actions themselves on the control as it was before them (their properties' local values cleared), and each render
/// picks the one its values give (<see cref="LearnedNode"/>, one per trigger, keyed by its bound value: a flag's two, an
/// enum's, or those the compiled page's instances hold, so another value is answered by the engine). The library is
/// not referenced, so its types are known by name and its comparison is the library's own, reached by reflection while
/// the page is compiled, never on the request path.
/// </summary>
internal static class BehaviorTriggers
{
    private const int MostTriggers = 4;
    private const string Trigger = "Avalonia.Xaml.Interactions.Core.DataTriggerBehavior";
    private const string ChangeProperty = "Avalonia.Xaml.Interactions.Core.ChangePropertyAction";

    public static AvaloniaProperty? Next(Control control, HashSet<(Control, AvaloniaProperty)> expanding) =>
        Behaviors(control) is { } behaviors && !expanding.Contains((control, behaviors)) && Triggers(control, behaviors).Count > 0 ? behaviors : null;

    public static void WriteVariants(PlanRecorder plan, Control control, AvaloniaProperty behaviors, HashSet<(Control, AvaloniaProperty)> expanding, Action write)
    {
        expanding.Add((control, behaviors));
        try
        {
            if (Replayed(plan, control, Triggers(control, behaviors)) is not { } triggers)
            {
                write();
                return;
            }

            var compiled = triggers.Select(trigger => trigger.Holds(trigger.Owner.GetValue(trigger.Binding))).ToArray();
            var before = triggers.SelectMany(trigger => trigger.Changes).Distinct().ToDictionary(change => change, change => change.Target.GetValue(change.Property));
            var baselines = Baselines(control, triggers);
            Apply(control, triggers, baselines, compiled);
            if (before.FirstOrDefault(entry => !Same(entry.Key.Target.GetValue(entry.Key.Property), entry.Value)) is { Key: { } differs })
            {
                plan.Fail($"a DataTriggerBehavior's {differs.Property.Name} on {Named(differs.Target)} is not what its triggers make of it, which the plan cannot replay");
                write();
                return;
            }

            foreach (var trigger in triggers)
            {
                plan.Follow(trigger.Owner, trigger.Binding);
            }

            var bodies = new Dictionary<string, ImmutableArray<IPlanNode>>(StringComparer.Ordinal);
            try
            {
                foreach (var node in Nested(plan, control, triggers, baselines, [], bodies, write))
                {
                    plan.Add(node);
                }
            }
            finally
            {
                Apply(control, triggers, baselines, compiled);
                Settled.Rebuilt(control);
            }
        }
        finally
        {
            expanding.Remove((control, behaviors));
        }
    }

    private static ImmutableArray<IPlanNode> Nested(PlanRecorder plan, Control control, List<Replay> triggers, Dictionary<Change, Baseline> baselines, List<bool> conditions, Dictionary<string, ImmutableArray<IPlanNode>> bodies, Action write)
    {
        if (conditions.Count == triggers.Count)
        {
            var key = string.Concat(conditions.Select(static condition => condition ? '1' : '0'));
            if (!bodies.TryGetValue(key, out var body))
            {
                Apply(control, triggers, baselines, [.. conditions]);
                Settled.Rebuilt(control);
                plan.Begin(plan.Scope);
                write();
                body = plan.End();
                bodies[key] = body;
            }

            return body;
        }

        var trigger = triggers[conditions.Count];
        var cases = trigger.Values.Select(value => Nested(plan, control, triggers, baselines, [.. conditions, trigger.Holds(value)], bodies, write)).ToImmutableArray();
        return [new LearnedNode(Slots.Getter(trigger.Source), [.. trigger.Values.Select(LearnedNode.KeyOf)], cases) { Source = trigger.Source }];
    }

    /// <summary>The control as its triggers make it for these conditions: each changed property as it was before them, then the actions of each trigger that holds, in order.</summary>
    private static void Apply(Control control, List<Replay> triggers, Dictionary<Change, Baseline> baselines, bool[] conditions)
    {
        foreach (var (change, baseline) in baselines)
        {
            if (baseline.Local)
            {
                change.Target.SetValue(change.Property, baseline.Value);
            }
            else
            {
                change.Target.ClearValue(change.Property);
            }
        }

        for (var index = 0; index < triggers.Count; index++)
        {
            if (conditions[index])
            {
                foreach (var action in triggers[index].Actions)
                {
                    Execute(action, control);
                }
            }
        }
    }

    private static List<Replay>? Replayed(PlanRecorder plan, Control control, List<AvaloniaObject> found)
    {
        if (found.Count > MostTriggers)
        {
            plan.Fail($"{control.GetType().Name} holds {found.Count} DataTriggerBehaviors, more than the {MostTriggers} whose conditions the plan writes in every combination");
            return null;
        }

        var replays = new List<Replay>();
        foreach (var trigger in found)
        {
            var binding = Registered(trigger, "Binding")!;
            var expression = LocalBindings.Of(trigger, binding)!;
            if (BindingFormats.Converter(expression) is not null || plan.PathOf(trigger, binding) is not { } path || path.StartsWith('^'))
            {
                plan.Fail($"a DataTriggerBehavior on {control.GetType().Name} is bound through a converter or outside the current scope, which the plan cannot learn");
                return null;
            }

            var changes = new List<Change>();
            var actions = new List<AvaloniaObject>();
            foreach (var action in Items(trigger.GetValue(Registered(trigger, "Actions")!)))
            {
                if (Changed(plan, control, action) is not { } change)
                {
                    return null;
                }

                changes.Add(change);
                actions.Add((AvaloniaObject)action!);
            }

            var compare = Comparison(trigger);
            if (compare is null)
            {
                plan.Fail("a DataTriggerBehavior whose comparison this version of Avalonia's XAML behaviors does not let the plan run");
                return null;
            }

            var condition = trigger.GetValue(Registered(trigger, "ComparisonCondition")!);
            var operand = trigger.GetValue(Registered(trigger, "Value")!);
            replays.Add(new Replay(trigger, binding, SlotSpec.Bound(path), Domain(control, trigger, binding, found.IndexOf(trigger), found.Count, [.. found.Select(each => Description(each, Registered(each, "Binding")!))]), value => compare(value, condition, operand), changes, actions));
        }

        return replays;
    }

    private static Change? Changed(PlanRecorder plan, Control control, object? action)
    {
        if (action is not AvaloniaObject owner || action.GetType().FullName != ChangeProperty)
        {
            plan.Fail($"a DataTriggerBehavior on {control.GetType().Name} runs a {action?.GetType().Name}, an action the plan cannot replay");
            return null;
        }

        var target = owner.GetValue(Registered(owner, "TargetObject")!) as AvaloniaObject ?? control;
        var name = owner.GetValue(Registered(owner, "PropertyName")!) as string;
        if (Placed(control, target) is not { } place)
        {
            plan.Fail($"a DataTriggerBehavior's ChangePropertyAction changes {Named(target)}, outside the {control.GetType().Name} that holds it, which the plan wrote before it");
            return null;
        }

        if (name is null || AvaloniaPropertyRegistry.Instance.GetRegistered(target).Concat(AvaloniaPropertyRegistry.Instance.GetRegisteredAttached(target.GetType())).FirstOrDefault(property => property.Name == name) is not { } changed
            || LocalBindings.Of(target, changed) is not null || BindingOperations.GetBindingExpressionBase(target, changed) is not null)
        {
            plan.Fail($"a DataTriggerBehavior's ChangePropertyAction changes {Named(target)}.{name}, a property that is bound or that Avalonia does not register, which the plan cannot replay");
            return null;
        }

        return new Change(target, changed, place);
    }

    /// <summary>The target's place under the control, as the index of each logical child down to it, or nothing when it is not the control or one of its logical descendants.</summary>
    private static string? Placed(Control control, AvaloniaObject target)
    {
        var steps = new List<int>();
        for (var current = target as ILogical; current is not null; current = current.LogicalParent)
        {
            if (ReferenceEquals(current, control))
            {
                steps.Reverse();
                return string.Join('/', steps);
            }

            if (current.LogicalParent is { } parent)
            {
                steps.Add(parent.LogicalChildren.ToList().IndexOf(current));
            }
        }

        return null;
    }

    private static ILogical? At(ILogical root, string place)
    {
        var current = root;
        foreach (var step in place.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse))
        {
            if (step < 0 || step >= current.LogicalChildren.Count)
            {
                return null;
            }

            current = current.LogicalChildren[step];
        }

        return current;
    }

    /// <summary>
    /// Each changed property as it was before the triggers ran: as an instance of the same control whose triggers on that
    /// property do not hold shows it (a local value of its XAML, or none), else unset, as the control's styles give it.
    /// </summary>
    private static Dictionary<Change, Baseline> Baselines(Control control, List<Replay> triggers)
    {
        var instances = Instances(control, triggers.Count, triggers.Select(trigger => Description(trigger.Owner, trigger.Binding)).ToList()).ToList();
        var baselines = new Dictionary<Change, Baseline>();
        foreach (var change in triggers.SelectMany(trigger => trigger.Changes).Distinct())
        {
            var changing = triggers.Select((trigger, index) => (trigger, index)).Where(entry => entry.trigger.Changes.Any(other => other.Place == change.Place && other.Property == change.Property)).ToList();
            var evidence = instances.FirstOrDefault(instance => changing.All(entry => !entry.trigger.Holds(instance.Triggers[entry.index].GetValue(entry.trigger.Binding))));
            baselines[change] = evidence.Control is { } shown && At(shown, change.Place) is AvaloniaObject target && target.GetDiagnostic(change.Property) is { Priority: BindingPriority.LocalValue } local
                ? new Baseline(true, local.Value)
                : new Baseline(false, null);
        }

        return baselines;
    }

    /// <summary>The page's controls of the control's type that hold the same triggers, bound the same way, the control first.</summary>
    private static IEnumerable<(Control Control, List<AvaloniaObject> Triggers)> Instances(Control control, int count, List<string?> descriptions)
    {
        var root = (Visual?)TopLevel.GetTopLevel(control) ?? control;
        foreach (var instance in root.GetVisualDescendants().OfType<Control>().Where(candidate => !ReferenceEquals(candidate, control)).Prepend(control).Where(candidate => candidate.GetType() == control.GetType()))
        {
            if (Behaviors(instance) is { } behaviors && Triggers(instance, behaviors) is { } found && found.Count == count
                && found.Select((trigger, index) => Description(trigger, Registered(trigger, "Binding")!) == descriptions[index]).All(static same => same))
            {
                yield return (instance, found);
            }
        }
    }

    private static string? Description(AvaloniaObject trigger, AvaloniaProperty binding) => (LocalBindings.Of(trigger, binding) as IDescription)?.Description;

    /// <summary>The values a trigger's binding can take: a flag's two, an enum's, else those the page's instances of the same trigger hold.</summary>
    private static ImmutableArray<object?> Domain(Control control, AvaloniaObject trigger, AvaloniaProperty binding, int index, int count, List<string?> descriptions)
    {
        var current = trigger.GetValue(binding);
        if (current is bool)
        {
            return [false, true];
        }

        if (current is Enum value)
        {
            return [.. Enum.GetValues(value.GetType()).Cast<object?>()];
        }

        var keys = new HashSet<string>(StringComparer.Ordinal);
        var found = ImmutableArray.CreateBuilder<object?>();
        foreach (var (_, triggers) in Instances(control, count, descriptions))
        {
            if (triggers[index].GetValue(binding) is var held && keys.Add(LearnedNode.KeyOf(held)))
            {
                found.Add(held);
            }
        }

        return found.ToImmutable();
    }

    private static AvaloniaProperty? Behaviors(Control control) =>
        AvaloniaPropertyRegistry.Instance.GetRegisteredAttached(control.GetType()).FirstOrDefault(static property => property.Name == "Behaviors" && property.OwnerType.FullName == "Avalonia.Xaml.Interactivity.Interaction");

    private static List<AvaloniaObject> Triggers(Control control, AvaloniaProperty behaviors) =>
        [.. Items(control.GetValue(behaviors)).OfType<AvaloniaObject>().Where(behavior => behavior.GetType().FullName == Trigger && Registered(behavior, "Binding") is { } binding && LocalBindings.Of(behavior, binding) is not null)];

    private static IEnumerable<object?> Items(object? value) => value is IEnumerable items ? items.Cast<object?>() : [];

    private static AvaloniaProperty? Registered(AvaloniaObject owner, string name) =>
        AvaloniaPropertyRegistry.Instance.GetRegistered(owner).FirstOrDefault(property => property.Name == name);

    private static void Execute(AvaloniaObject action, Control sender) =>
        action.GetType().GetMethod("Execute", BindingFlags.Public | BindingFlags.Instance, [typeof(object), typeof(object)])?.Invoke(action, [sender, null]);

    /// <summary>The library's own comparison (<c>ComparisonConditionTypeHelper.Compare</c>), which its trigger runs on its bound value and its <c>Value</c>.</summary>
    private static Func<object?, object?, object?, bool>? Comparison(AvaloniaObject trigger)
    {
        var helper = Bases(trigger.GetType()).Select(static type => type.Assembly.GetType("Avalonia.Xaml.Interactivity.ComparisonConditionTypeHelper")).FirstOrDefault(static found => found is not null);
        return helper?.GetMethod("Compare", BindingFlags.Public | BindingFlags.Static) is { } compare
            ? (value, condition, operand) => compare.Invoke(null, [value, condition, operand]) is true
            : null;
    }

    private static IEnumerable<Type> Bases(Type type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            yield return current;
        }
    }

    private static bool Same(object? left, object? right) =>
        Equals(left, right) || (left is ISolidColorBrush first && right is ISolidColorBrush second && first.Color == second.Color && Math.Abs(first.Opacity - second.Opacity) < 1e-9);

    private static string Named(AvaloniaObject target) => target is StyledElement { Name: { Length: > 0 } name } ? name : target.GetType().Name;

    private sealed record Change(AvaloniaObject Target, AvaloniaProperty Property, string Place);

    private sealed record Baseline(bool Local, object? Value);

    private sealed record Replay(AvaloniaObject Owner, AvaloniaProperty Binding, SlotSpec Source, ImmutableArray<object?> Values, Func<object?, bool> Holds, List<Change> Changes, List<AvaloniaObject> Actions);
}
