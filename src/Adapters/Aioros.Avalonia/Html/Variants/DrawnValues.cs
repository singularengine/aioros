using System.Collections;
using System.Collections.Immutable;
using Aioros.Avalonia.Html.Vectors;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Variants;

/// <summary>
/// The bound properties of a control that draws itself (an activity ring's <c>Move</c>, a chart's <c>Candles</c>), whose
/// drawing only its <c>Render</c> knows: the drawing is recorded for each combination of the values the page's controls of
/// its type bound the same way hold (each item of a bound list included), and each item a list's selection can give a path
/// through it, and each render writes the drawing recorded for its values (<see cref="LearnedNode"/>, nested one property per level), so other values are rendered by the engine.
/// A value has a key when it is a text, a number, a date, an enum, a record of those or a list of any of them. Each value
/// is drawn with the control's transitions held, as the page draws a value its binding gives it first, never eased in.
/// </summary>
internal static class DrawnValues
{
    /// <summary>
    /// The control's bound properties of its own type, which its drawing may read, or none; none for a control a slot
    /// writer writes on the web (a chart), whose writer draws each render's values (<see cref="Templating.WrittenSlots"/>).
    /// </summary>
    public static ImmutableArray<AvaloniaProperty> Next(Control control, HashSet<(Control, AvaloniaProperty)> expanding) =>
        Drawings.IsSelfDrawn(control) && !Templating.WrittenSlots.Handles(control) && !expanding.Any(entry => ReferenceEquals(entry.Item1, control))
            ? [.. AvaloniaPropertyRegistry.Instance.GetRegistered(control).Where(property => LibraryValues.FromLibrary(property) && LocalBindings.IsBound(control, property))]
            : [];

    public static void Write(PlanRecorder plan, Control control, ImmutableArray<AvaloniaProperty> properties, HashSet<(Control, AvaloniaProperty)> expanding, Action write)
    {
        var paths = properties.Select(property => plan.PathOf(control, property)).ToList();
        if (paths.FindIndex(path => path is null || path.StartsWith('^')) is var outside and >= 0)
        {
            plan.Fail($"{control.GetType().Name}.{properties[outside].Name} is bound to a value outside the current scope, which the plan cannot record the drawing for");
            return;
        }

        var cases = Cases(control, properties, [.. paths.Select(path => path!)]);
        if (cases is null)
        {
            plan.Fail($"{control.GetType().Name} draws itself from bound values that have no key (a text, a number, a date, an enum, a record or a list of them) the plan can record its drawing by");
            return;
        }

        foreach (var property in properties)
        {
            expanding.Add((control, property));
            plan.Follow(control, property);
        }

        try
        {
            var bodies = cases.Select(drawn => (drawn.Keys, Body: Recorded(plan, control, properties, drawn.Values, write))).ToList();
            foreach (var node in Nested(paths!, bodies, 0))
            {
                plan.Add(node);
            }
        }
        finally
        {
            foreach (var property in properties)
            {
                expanding.Remove((control, property));
            }
        }
    }

    private static ImmutableArray<IPlanNode> Recorded(PlanRecorder plan, Control control, ImmutableArray<AvaloniaProperty> properties, object?[] values, Action write)
    {
        using var still = control.SetValue(global::Avalonia.Animation.Animatable.TransitionsProperty, null, BindingPriority.Animation);
        var leases = properties.Select((property, index) => LocalBindings.Override(control, property, values[index])).ToList();
        try
        {
            plan.Begin(plan.Scope);
            write();
            return plan.End();
        }
        finally
        {
            leases.ForEach(lease => lease?.Dispose());
        }
    }

    /// <summary>The learned nodes for the cases, keyed by the first path's value, each case's body under the nodes of the paths after it.</summary>
    private static ImmutableArray<IPlanNode> Nested(List<string?> paths, List<(string[] Keys, ImmutableArray<IPlanNode> Body)> cases, int level)
    {
        if (level == paths.Count)
        {
            return cases[0].Body;
        }

        var groups = cases.GroupBy(drawn => drawn.Keys[level], StringComparer.Ordinal).ToList();
        var source = SlotSpec.Bound(paths[level]!);
        return [new LearnedNode(Slots.Getter(source), [.. groups.Select(group => group.Key)], [.. groups.Select(group => Nested(paths, [.. group], level + 1))]) { Source = source }];
    }

    /// <summary>
    /// Each distinct combination of the keys of the paths' values among the page's controls of the control's type bound the
    /// same way, with the values their bindings gave them; null when a value has no key.
    /// </summary>
    private static List<(string[] Keys, object?[] Values)>? Cases(Control control, ImmutableArray<AvaloniaProperty> properties, string[] paths)
    {
        var descriptions = properties.Select(property => (LocalBindings.Of(control, property) as IDescription)?.Description).ToArray();
        var getters = paths.Select(PropertyPaths.Getter).ToArray();
        var root = (Visual?)TopLevel.GetTopLevel(control) ?? control;
        var found = new List<(string[] Keys, object?[] Values)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var instance in root.GetVisualDescendants().OfType<Control>().Prepend(control).Where(candidate => candidate.GetType() == control.GetType()))
        {
            if (!properties.Select((property, index) => (LocalBindings.Of(instance, property) as IDescription)?.Description == descriptions[index]).All(same => same))
            {
                continue;
            }

            var sources = getters.Select(getter => getter(instance.DataContext)).ToArray();
            if (!sources.All(Keyed))
            {
                return null;
            }

            var keys = sources.Select(LearnedNode.KeyOf).ToArray();
            if (seen.Add(string.Join('\u001E', keys)))
            {
                found.Add((keys, [.. properties.Select(instance.GetValue)]));
            }
        }

        foreach (var sources in Selectable(control, root, properties, paths))
        {
            var keys = sources.Select(LearnedNode.KeyOf).ToArray();
            if (found.Count < MostSelected && seen.Add(string.Join('\u001E', keys)))
            {
                found.Add((keys, sources));
            }
        }

        return found;
    }

    private const int MostSelected = 64;

    /// <summary>
    /// The paths' values for each item a list's selection can take, when the paths go through a selection (<c>Selected.Profile</c>
    /// where a list's <c>SelectedItem</c> is bound to <c>Selected</c> in the same scope): Avalonia's selection holds one of the
    /// list's items only, so those are the values the paths can hold. Nothing when a property converts its value, or a value has no key.
    /// </summary>
    private static IEnumerable<object?[]> Selectable(Control control, Visual root, ImmutableArray<AvaloniaProperty> properties, string[] paths)
    {
        if (control.DataContext is not { } scope || properties.Any(property => LocalBindings.Of(control, property) is not { } binding || BindingFormats.Converter(binding) is not null))
        {
            return [];
        }

        return root.GetVisualDescendants().OfType<global::Avalonia.Controls.Primitives.SelectingItemsControl>()
            .Where(list => ReferenceEquals(list.DataContext, scope))
            .SelectMany(list => Selected(list) is { } selected && paths.Any(path => path.StartsWith(selected + ".", StringComparison.Ordinal)) && list.ItemsSource is IEnumerable items
                ? items.Cast<object?>().Take(MostSelected).Select(item => Through(paths, selected, item, scope))
                : [])
            .Where(sources => sources.All(Keyed) && sources.Select((source, index) => source is null || properties[index].PropertyType.IsInstanceOfType(source)).All(static fits => fits));
    }

    private static string? Selected(global::Avalonia.Controls.Primitives.SelectingItemsControl list) =>
        (LocalBindings.Of(list, global::Avalonia.Controls.Primitives.SelectingItemsControl.SelectedItemProperty) as IDescription)?.Description;

    /// <summary>The paths' values with the selection holding the item: a path through it read from the item, any other from the scope.</summary>
    private static object?[] Through(string[] paths, string selected, object? item, object scope) =>
        [.. paths.Select(path => path.StartsWith(selected + ".", StringComparison.Ordinal) ? PropertyPaths.Getter(path[(selected.Length + 1)..])(item) : PropertyPaths.Getter(path)(scope))];

    /// <summary>Whether a value's key names it alone: nothing, a text, a number, a date or time, an enum, a record of those, or a list of any of them.</summary>
    public static bool Keyed(object? value) => value switch
    {
        null or string or Enum or Guid or TimeSpan or DateTime or DateTimeOffset or DateOnly or TimeOnly or decimal => true,
        _ when value.GetType().IsPrimitive => true,
        IEnumerable items => items.Cast<object?>().All(Keyed),
        _ => Record(value),
    };

    /// <summary>A record class whose every public property is a scalar with a key, which its printed text names in full.</summary>
    private static bool Record(object value) =>
        value.GetType() is var type && type.GetMethod("<Clone>$") is not null
        && type.GetProperties().Where(property => property.GetIndexParameters().Length == 0 && property.Name != "EqualityContract").All(property => property.GetValue(value) is var held && held is not IEnumerable or string && Keyed(held));
}
