using System.Collections.Immutable;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Variants;

/// <summary>
/// A library's control in the items of a bound list whose own bound values its template or its code reads (the lab's
/// Nimbus <c>SeatTile.IsOccupied</c>, which sets a pseudo-class, Conductor's <c>StatusPill.Tone</c>): the plan writes the
/// list's item once, so each such value is learned per value the item can take, as <see cref="LearnedValues"/> learns a
/// converted geometry from the page's instances: a flag for both its values, any other keyed value for each value an
/// item of the compiled page holds, the control written with that value set above its binding as Avalonia renders it;
/// each item's render picks the body of its own values (<see cref="LearnedNode"/>), and a value no item of the compiled
/// page held is answered by the engine. Those its template only shows are slots, as outside a list
/// (<see cref="LibraryValues"/>), and those bound outside the item's scope (an ancestor's) are left to what follows them. The bodies are the product of the values' sets, at most <see cref="MostBodies"/>.
/// </summary>
internal static class ItemValues
{
    private const int MostBodies = 64;

    public static void Write(PlanRecorder plan, Control control, ImmutableArray<AvaloniaProperty> candidates, Action write) =>
        Write(plan, control, candidates, [], static () => [], write, static () => null, static _ => false);

    /// <summary>
    /// Learns the candidates by the values the items take, those the template may show (<paramref name="showable"/>) as
    /// slots wherever the values learned before them let the template show them (<paramref name="shown"/>,
    /// <paramref name="slotted"/>: a seat's letter, which a taken seat's style replaces with a cross), else by value too.
    /// </summary>
    public static void Write(PlanRecorder plan, Control control, ImmutableArray<AvaloniaProperty> candidates, IReadOnlyCollection<AvaloniaProperty> showable, Func<IReadOnlyCollection<AvaloniaProperty>> shown, Action write, Func<ImmutableArray<IPlanNode>?> slotted, Func<AvaloniaProperty, bool> unread)
    {
        if (candidates.Length > 0 && Unlearnable(control) is { } reason)
        {
            plan.Fail($"{control.GetType().Name}.{candidates[0].Name} is bound {reason}, which the plan cannot learn per item");
            write();
            return;
        }

        var learned = new List<Entry>();
        foreach (var property in candidates)
        {
            if (plan.PathOf(control, property) is { } path && !path.StartsWith('^'))
            {
                learned.Add(new Entry(property, path, Values(control, property, path)));
            }
        }

        if (TooMany(plan, control, [.. learned.Where(entry => !showable.Contains(entry.Property))]))
        {
            write();
            return;
        }

        var held = candidates.Where(property => !showable.Contains(property)).Select(property => ConstantBindings.LearnedConstant(control, property)).ToList();
        try
        {
            foreach (var node in Bodies(new Learning(plan, control, showable, shown, write, slotted) { Unread = unread }, learned, tried: false))
            {
                plan.Add(node);
            }
        }
        finally
        {
            held.ForEach(lease => lease.Dispose());
            Settled.Rebuilt(control);
        }
    }

    private sealed record Learning(PlanRecorder Plan, Control Control, IReadOnlyCollection<AvaloniaProperty> Showable, Func<IReadOnlyCollection<AvaloniaProperty>> ShownNow, Action WriteControl, Func<ImmutableArray<IPlanNode>?> Slotted)
    {
        /// <summary>Whether the control writes the same for another value of a property its template does not show for the values set so far (a taken seat's letter, under its cross), so it is not learned there.</summary>
        public required Func<AvaloniaProperty, bool> Unread { get; init; }
    }

    /// <summary>
    /// The bodies for the values still to learn: those the template does not show for the values set so far first, then
    /// the shown ones as slots when the control traces the same for another value of them (<see cref="Learning.Slotted"/>),
    /// else by value too.
    /// </summary>
    private static ImmutableArray<IPlanNode> Bodies(Learning learning, List<Entry> remaining, bool tried)
    {
        if (remaining.Count == 0)
        {
            learning.Plan.Begin(learning.Plan.Scope);
            learning.WriteControl();
            return learning.Plan.End();
        }

        if (tried || !remaining.TrueForAll(entry => learning.Showable.Contains(entry.Property)))
        {
            var next = remaining.Find(entry => !learning.Showable.Contains(entry.Property)) ?? remaining[0];
            return Learned(learning, next, [.. remaining.Where(entry => entry != next)], tried);
        }

        var shown = learning.ShownNow();
        if (remaining.Find(entry => !shown.Contains(entry.Property)) is { } unshown)
        {
            List<Entry> rest = [.. remaining.Where(entry => entry != unshown)];
            if (!learning.Unread(unshown.Property))
            {
                return Learned(learning, unshown, rest, tried: false);
            }

            using (ConstantBindings.LearnedConstant(learning.Control, unshown.Property))
            {
                return Bodies(learning, rest, tried: false);
            }
        }

        if (learning.Slotted() is { } body)
        {
            return body;
        }

        if (TooMany(learning.Plan, learning.Control, remaining))
        {
            learning.Plan.Begin(learning.Plan.Scope);
            learning.WriteControl();
            return learning.Plan.End();
        }

        var held = remaining.ConvertAll(entry => ConstantBindings.LearnedConstant(learning.Control, entry.Property));
        try
        {
            return Bodies(learning, remaining, tried: true);
        }
        finally
        {
            held.ForEach(lease => lease?.Dispose());
        }
    }

    /// <summary>Whether the values take more than <see cref="MostBodies"/> combinations, which fails the plan.</summary>
    private static bool TooMany(PlanRecorder plan, Control control, List<Entry> entries)
    {
        if (entries.Aggregate(1L, static (product, entry) => product * Math.Max(1, entry.Taken.Count)) <= MostBodies)
        {
            return false;
        }

        plan.Fail($"{control.GetType().Name} takes more than {MostBodies} combinations of its bound values ({string.Join(", ", entries.Select(entry => entry.Property.Name))}) in the items of its list, which the plan does not learn one by one");
        return true;
    }

    private sealed record Entry(AvaloniaProperty Property, string Path, List<object?> Taken);

    private static ImmutableArray<IPlanNode> Learned(Learning learning, Entry entry, List<Entry> rest, bool tried)
    {
        var (plan, control, _, _, _, _) = learning;
        var (property, path, values) = entry;
        var keys = ImmutableArray.CreateBuilder<string>();
        var bodies = ImmutableArray.CreateBuilder<ImmutableArray<IPlanNode>>();
        using (plan.Learning(control, property))
        {
            foreach (var value in values)
            {
                using (LocalBindings.Override(control, property, value))
                {
                    Settled.Rebuilt(control);
                    keys.Add(LearnedNode.KeyOf(KeyOf(value) ?? value));
                    bodies.Add(Bodies(learning, rest, tried));
                }
            }
        }

        var source = values.All(value => KeyOf(value) is null) ? SlotSpec.Bound(path) : new SlotSpec(KeyKind, path);
        return [new LearnedNode(Slots.Getter(source), keys.ToImmutable(), bodies.ToImmutable()) { Source = source }];
    }

    /// <summary>
    /// Why the values of a control cannot be learned from its list's items: it stands in an overlay a list's item opens,
    /// outside the item, or in a stand-in item an empty list is filled with (<see cref="Templating.StandIns"/>), whose
    /// values no item takes; or nothing.
    /// </summary>
    private static string? Unlearnable(Control control) =>
        control.GetVisualAncestors().OfType<Control>().Select(ItemsControl.ItemsControlFromItemContainer).OfType<ItemsControl>()
            .FirstOrDefault(owner => LocalBindings.HasBinding(owner, ItemsControl.ItemsSourceProperty) || LocalBindings.IsBound(owner, ItemsControl.ItemsSourceProperty)) switch
        {
            null => "in an overlay of a list's item",
            var owner when LocalBindings.IsHeld(owner, ItemsControl.ItemsSourceProperty) => "in the item of a list empty as the page is compiled",
            _ => null,
        };

    /// <summary>The slot that names an item's value with no key of its own by what the page writes of it (<see cref="KeyOf"/>).</summary>
    public const string KeyKind = "item-key";

    /// <summary>Whether a value with no key of its own can be named by what the page writes of it: a solid brush, or a geometry.</summary>
    public static bool Keyable(object? value) => KeyOf(value) is not null;

    /// <summary>
    /// The key of a value with no key of its own, by what the page writes of it: a solid brush's color, a geometry's path as
    /// Skia draws it; nothing for any other value, or for one another thread owns (a brush of the app's resources), which
    /// the item's render then misses.
    /// </summary>
    public static string? KeyOf(object? value) => value switch
    {
        AvaloniaObject owned when !owned.CheckAccess() => null,
        global::Avalonia.Media.ISolidColorBrush brush => "brush:" + (CssValues.Brush(brush) ?? "none"),
        global::Avalonia.Media.Geometry geometry => Vectors.SkiaGeometry.Path(geometry) is { } svg ? "geometry:" + svg.Data + (svg.EvenOdd ? "|evenodd" : string.Empty) : null,
        _ => null,
    };

    /// <summary>The getter of an <see cref="KeyKind"/> slot: the key of the value at its path, nothing for none, or a key no item holds when it has no key.</summary>
    public static ValueGetter Getter(SlotSpec spec, Runtime.Slots.MemberPaths paths)
    {
        var get = paths.Getter(spec.Path!);
        return scope => get(scope) is { } value ? KeyOf(value) ?? "\u0000" : null;
    }

    /// <summary>
    /// The values a property takes in the list's items: both of a flag's, else the distinct values the compiled page's
    /// controls of the same type hold where they bind the property the same way, the item's own first.
    /// </summary>
    /// <summary>
    /// Whether the control's code sets its classes from a text its template also shows, for a text the list's items hold
    /// (Crux's grade badge, whose <c>:easy</c> and <c>:hard</c> follow the grade's first digit, ENGINE-966): such a value
    /// is learned per value, where one the template only shows is a slot.
    /// </summary>
    public static bool Classifies(PlanRecorder plan, Control control, AvaloniaProperty property)
    {
        if (control.GetValue(property) is not string || plan.PathOf(control, property) is not { } path || path.StartsWith('^'))
        {
            return false;
        }

        var classes = string.Join(' ', control.Classes);
        var differs = false;
        foreach (var value in Values(control, property, path).Take(MostBodies))
        {
            using (LocalBindings.Probe(control, property, value))
            {
                Settled.Rebuilt(control);
                differs = string.Join(' ', control.Classes) != classes;
            }

            if (differs)
            {
                break;
            }
        }

        Settled.Rebuilt(control);
        return differs;
    }

    private static List<object?> Values(Control control, AvaloniaProperty property, string path)
    {
        var found = Shown(control, property);
        if (LocalBindings.Of(control, property) is { } binding && BindingFormats.Converter(binding) is null)
        {
            var keys = found.Select(value => LearnedNode.KeyOf(KeyOf(value) ?? value)).ToHashSet(StringComparer.Ordinal);
            var getter = Slots.Path(path).Getter;
            foreach (var item in Scopes(control, MostItems))
            {
                if (getter(item) is var value && (value is null ? !property.PropertyType.IsValueType : property.PropertyType.IsInstanceOfType(value)) && keys.Add(LearnedNode.KeyOf(KeyOf(value) ?? value)))
                {
                    found.Add(value);
                }
            }
        }

        return found;
    }

    private const int MostItems = 4096;

    /// <summary>
    /// The data contexts the control's template is written for across the model: the items of its list, and of every list
    /// its list's items repeat in (a tab's stages, for each tab), past those the compiled page shows.
    /// </summary>
    private static List<object?> Scopes(Control control, int most)
    {
        var scope = control.DataContext;
        if (Owner(control, scope) is not { } list || LocalBindings.Of(list, ItemsControl.ItemsSourceProperty) is not { } binding || BindingFormats.Converter(binding) is not null
            || (binding as IDescription)?.Description is not { } path || !ElementBindings.IsSimplePath(path))
        {
            return [scope];
        }

        var getter = Slots.Path(path).Getter;
        return [.. Scopes(list, most).SelectMany(outer => getter(outer) is System.Collections.IEnumerable items ? items.Cast<object?>() : []).Take(most)];
    }

    /// <summary>The nearest list above the control whose bound items hold its data context.</summary>
    private static ItemsControl? Owner(Control control, object? scope) =>
        scope is null ? null : control.GetVisualAncestors().OfType<ItemsControl>().FirstOrDefault(list => LocalBindings.IsBound(list, ItemsControl.ItemsSourceProperty)
            && list.ItemsSource is System.Collections.IEnumerable items && items.Cast<object?>().Any(item => ReferenceEquals(item, scope)));

    private static List<object?> Shown(Control control, AvaloniaProperty property)
    {
        if (property.PropertyType == typeof(bool))
        {
            return [false, true];
        }

        var description = (LocalBindings.Of(control, property) as IDescription)?.Description;
        var root = (Visual?)TopLevel.GetTopLevel(control) ?? control;
        var found = new List<object?>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var instance in root.GetVisualDescendants().OfType<Control>().Prepend(control).Where(candidate => candidate.GetType() == control.GetType()))
        {
            if ((LocalBindings.Of(instance, property) as IDescription)?.Description == description && instance.GetValue(property) is var value && keys.Add(LearnedNode.KeyOf(KeyOf(value) ?? value)))
            {
                found.Add(value);
            }
        }

        return found;
    }
}
