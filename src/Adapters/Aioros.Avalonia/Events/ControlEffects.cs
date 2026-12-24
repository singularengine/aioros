using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Diagnostics;
using Avalonia.Layout;
using Avalonia.LogicalTree;

namespace Aioros.Avalonia.Events;

/// <summary>
/// What the page's handlers changed on its controls, which the web keeps across posts as it keeps a library's travelling
/// state: every post builds the page anew, so the classes a handler added or removed, the plain values it set (a number, a
/// flag, a text, an enum; never a bound one) and the viewport handlers it released travel sealed in <c>_se</c> and are put
/// back on the next post's page before anything else, as Blazor Server keeps a component's state and Web Forms its view
/// state. Controls are named by their place in the logical tree, inside their keyed list item when they stand in one.
/// </summary>
internal static class ControlEffects
{
    private const char ClassKind = 'c';
    private const char ValueKind = 'p';
    private const char ReleasedKind = 'v';

    private const string BoundClass = "__AvaloniaReserved::Classes::";

    private static readonly AttachedProperty<Recorded?> RecordedProperty = AvaloniaProperty.RegisterAttached<Recorded, Control, Recorded?>("AiorosEffects");

    /// <summary>The controls' state as it stands, before a handler runs.</summary>
    public static Dictionary<string, State> Snapshot(Control root) => Named(root).ToDictionary(static named => named.Key, static named => StateOf(named.Control), StringComparer.Ordinal);

    /// <summary>Records what changed since the snapshot with what earlier posts recorded.</summary>
    public static void Record(Control root, Dictionary<string, State> before)
    {
        var recorded = root.GetValue(RecordedProperty) ?? new Recorded();
        foreach (var (key, control) in Named(root))
        {
            if (!before.TryGetValue(key, out var was))
            {
                continue;
            }

            var now = StateOf(control);
            var entry = recorded.Entry(key);
            foreach (var name in now.Classes.Except(was.Classes))
            {
                entry.Classes[name] = true;
            }

            foreach (var name in was.Classes.Except(now.Classes))
            {
                entry.Classes[name] = false;
            }

            foreach (var (name, text) in now.Values.Where(value => !was.Values.TryGetValue(value.Key, out var old) || old != value.Value))
            {
                entry.Values[name] = text;
            }

            entry.Released |= was.Listens && !now.Listens;
        }

        root.SetValue(RecordedProperty, recorded);
    }

    /// <summary>Puts back on a fresh page what the handlers of earlier posts changed, when the post carries it; whether it carried any.</summary>
    public static bool Restore(Window window, Control root, IReadOnlyDictionary<string, string> form)
    {
        if (!form.TryGetValue(HandlerForms.EffectsField, out var text) || Parse(text) is not { Entries.Count: > 0 } recorded)
        {
            return false;
        }

        foreach (var (key, control) in Named(root))
        {
            if (recorded.Entries.TryGetValue(key, out var entry))
            {
                Apply(control, entry);
            }
        }

        root.SetValue(RecordedProperty, recorded);
        Hosting.PageWindows.Settle(window);
        return true;
    }

    /// <summary>Writes what the handlers changed in its sealed hidden input, when they changed anything.</summary>
    public static void Write(HtmlContext context, Control root)
    {
        if (root.GetValue(RecordedProperty) is not { } recorded || Text(recorded) is not { Length: > 0 } text)
        {
            return;
        }

        var plan = context.Plan;
        plan.Literal($"<input type=\"hidden\" name=\"{HandlerForms.EffectsField}\" value=\"");
        plan.Begin(plan.Scope);
        plan.Text(text);
        plan.Add(new StateValueNode(HandlerForms.EffectsField, plan.End()));
        plan.Literal("\">");
    }

    private static void Apply(Control control, Entry entry)
    {
        foreach (var (name, on) in entry.Classes)
        {
            if (on)
            {
                control.Classes.Add(name);
            }
            else
            {
                control.Classes.Remove(name);
            }
        }

        foreach (var (name, text) in entry.Values)
        {
            if (Forms.ControlStates.Find(control, name) is { } property && Forms.ControlStates.Parse(property.PropertyType, text) is { } value && Plans.LocalBindings.Of(control, property) is null)
            {
                control.SetValue(property, value.Value);
            }
        }

        if (entry.Released)
        {
            foreach (var handler in HandledEvents.Viewports(control).OfType<EventHandler<EffectiveViewportChangedEventArgs>>())
            {
                control.EffectiveViewportChanged -= handler;
            }
        }
    }

    /// <summary>The page's controls, each by its number in the logical tree's order among those of its keyed list item (or outside any).</summary>
    private static IEnumerable<(string Key, Control Control)> Named(Control root)
    {
        var numbers = new Dictionary<UInt128, int>();
        var outside = 0;
        foreach (var control in root.GetLogicalDescendants().Prepend(root).OfType<Control>().Where(static control => control.TemplatedParent is null))
        {
            var item = Html.Templating.ItemIdentity.Around(control);
            int number;
            if (item is { } key)
            {
                number = numbers.GetValueOrDefault(key);
                numbers[key] = number + 1;
            }
            else
            {
                number = outside++;
            }

            yield return (number.ToString(CultureInfo.InvariantCulture) + ItemKeys.Suffix(item), control);
        }
    }

    private static State StateOf(Control control)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var bound = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in AvaloniaPropertyRegistry.Instance.GetRegistered(control).Concat(AvaloniaPropertyRegistry.Instance.GetRegisteredAttached(control.GetType())))
        {
            if (property.Name.StartsWith(BoundClass, StringComparison.Ordinal))
            {
                if (control.IsSet(property))
                {
                    bound.Add(property.Name[BoundClass.Length..]);
                }
            }
            else if (!property.IsReadOnly && !property.IsDirect && Forms.ControlStates.Parses(property.PropertyType) && control.GetDiagnostic(property).Priority == BindingPriority.LocalValue
                && Plans.LocalBindings.Of(control, property) is null && Convert.ToString(control.GetValue(property), CultureInfo.InvariantCulture) is { } text)
            {
                values[property.IsAttached ? property.OwnerType.Name + "." + property.Name : property.Name] = text;
            }
        }

        return new State([.. control.Classes.Where(name => !name.StartsWith(':') && !bound.Contains(name))], values, HandledEvents.Viewports(control).Length > 0);
    }

    private static string Text(Recorded recorded)
    {
        var text = new StringBuilder();
        foreach (var (key, entry) in recorded.Entries)
        {
            foreach (var (name, on) in entry.Classes)
            {
                Line(text, key, ClassKind, name, on ? "1" : "0");
            }

            foreach (var (name, value) in entry.Values)
            {
                Line(text, key, ValueKind, name, value);
            }

            if (entry.Released)
            {
                Line(text, key, ReleasedKind, string.Empty, string.Empty);
            }
        }

        return text.ToString();
    }

    private static void Line(StringBuilder text, string key, char kind, string name, string value) =>
        text.Append(key).Append('\t').Append(kind).Append('\t').Append(Escape(name)).Append('\t').Append(Escape(value)).Append('\n');

    private static Recorded? Parse(string text)
    {
        var recorded = new Recorded();
        foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.Split('\t');
            if (parts.Length != 4 || parts[1].Length != 1)
            {
                return null;
            }

            var entry = recorded.Entry(parts[0]);
            switch (parts[1][0])
            {
                case ClassKind when parts[3] is "1" or "0":
                    entry.Classes[Unescape(parts[2])] = parts[3] == "1";
                    break;
                case ValueKind:
                    entry.Values[Unescape(parts[2])] = Unescape(parts[3]);
                    break;
                case ReleasedKind:
                    entry.Released = true;
                    break;
                default:
                    return null;
            }
        }

        return recorded;
    }

    private static string Escape(string text) => text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\t", "\\t", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal);

    private static string Unescape(string text)
    {
        var plain = new StringBuilder(text.Length);
        var escaped = false;
        foreach (var character in text)
        {
            if (escaped)
            {
                plain.Append(character switch { 't' => '\t', 'n' => '\n', var other => other });
                escaped = false;
            }
            else if (character == '\\')
            {
                escaped = true;
            }
            else
            {
                plain.Append(character);
            }
        }

        return plain.ToString();
    }

    /// <summary>A control's classes, its plain local values and whether the app's code listens to its viewport.</summary>
    internal sealed record State(HashSet<string> Classes, Dictionary<string, string> Values, bool Listens);

    private sealed class Entry
    {
        public Dictionary<string, bool> Classes { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, string> Values { get; } = new(StringComparer.Ordinal);

        public bool Released { get; set; }
    }

    /// <summary>What the handlers of a page's posts changed, by control.</summary>
    private sealed class Recorded
    {
        public Dictionary<string, Entry> Entries { get; } = new(StringComparer.Ordinal);

        public Entry Entry(string key)
        {
            if (!Entries.TryGetValue(key, out var entry))
            {
                entry = new Entry();
                Entries[key] = entry;
            }

            return entry;
        }
    }
}
