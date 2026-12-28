using System.Globalization;
using System.Text;
using Aioros.Avalonia.Html;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Diagnostics;
using Avalonia.LogicalTree;
using Avalonia.Styling;

namespace Aioros.Avalonia.Events;

/// <summary>
/// What the page's handlers changed on its controls, which the web keeps across posts as it keeps a library's travelling
/// state: every post builds the page anew, so the classes a handler added or removed, the plain values it set (a number, a
/// flag, a text, an enum; never one a binding of any kind, a multi-binding included, gives the property) and the viewport handlers it released travel sealed in <c>_se</c> and are put
/// back on the next post's page before anything else, as Blazor Server keeps a component's state and Web Forms its view
/// state. Controls are named by their place in the logical tree, inside their keyed list item when they stand in one; what
/// a post changed and put back stays with the control it was put on, named by the place it has when the answer is written,
/// as React keeps a component's state with its fiber and not with an index (HANDLERS-22).
/// </summary>
internal static class ControlEffects
{
    private const char ClassKind = 'c';
    private const char ValueKind = 'p';
    private const char ReleasedKind = 'v';

    private const string BoundClass = "__AvaloniaReserved::Classes::";

    private static readonly AttachedProperty<Recorded?> RecordedProperty = AvaloniaProperty.RegisterAttached<Recorded, Control, Recorded?>("AiorosEffects");

    /// <summary>The controls' state as it stands before a handler runs, on the page laid out as the handler finds it.</summary>
    public static Dictionary<Control, State> Snapshot(Control root) => Named(root).ToDictionary(static named => named.Control, static named => StateOf(named.Control));

    /// <summary>Records what changed on each control since the snapshot with what earlier posts recorded; a control the handler built has no change of its own.</summary>
    public static void Record(Control root, Dictionary<Control, State> before)
    {
        var recorded = root.GetValue(RecordedProperty) ?? new Recorded();
        foreach (var (_, control) in Named(root))
        {
            if (!before.TryGetValue(control, out var was))
            {
                continue;
            }

            var now = StateOf(control);
            var entry = recorded.Entry(control);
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

    /// <summary>
    /// Runs a press, recording what the pressed control's own click handlers changed on the page, as a raised event's changes
    /// are (HANDLERS-24): a button with no command, whose press runs only its handlers, or a control whose click the app's
    /// code handles.
    /// </summary>
    public static async ValueTask<T> PressedAsync<T>(Control root, Control? pressed, Func<ValueTask<T>> press)
    {
        var before = pressed is Button { Command: null } || (pressed is not null && HandledEvents.Calls(pressed, HandledEvents.Clicked)) ? Snapshot(root) : null;
        var pressedResult = await press();
        if (before is not null)
        {
            global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Record(root, before);
        }

        return pressedResult;
    }

    /// <summary>The variant each theme scope of the page holds before a post's handlers run.</summary>
    public static Dictionary<ThemeVariantScope, ThemeVariant?> Scopes(Control root) =>
        root.GetLogicalDescendants().Prepend(root).OfType<ThemeVariantScope>().ToDictionary(static scope => scope, static scope => scope.RequestedThemeVariant);

    /// <summary>
    /// Records the variant the post's handlers set on a theme scope as its own value, which the plan cannot write since it is
    /// no model's and which the page's later posts put back (ENGINE-992); whether they set any.
    /// </summary>
    public static bool RecordScopes(Control root, Dictionary<ThemeVariantScope, ThemeVariant?> before)
    {
        var recorded = root.GetValue(RecordedProperty) ?? new Recorded();
        var set = false;
        foreach (var (scope, was) in before)
        {
            if (Equals(scope.RequestedThemeVariant, was) || scope.GetDiagnostic(ThemeVariantScope.RequestedThemeVariantProperty).Priority != BindingPriority.LocalValue
                || Plans.LocalBindings.HasBinding(scope, ThemeVariantScope.RequestedThemeVariantProperty))
            {
                continue;
            }

            recorded.Entry(scope).Values[ThemeVariantScope.RequestedThemeVariantProperty.Name] = scope.RequestedThemeVariant?.ToString() ?? string.Empty;
            set = true;
        }

        root.SetValue(RecordedProperty, recorded);
        return set;
    }

    /// <summary>Puts back on a fresh page, laid out as the page that recorded it was, what the handlers of earlier posts changed, when the post carries it; whether it carried any.</summary>
    public static bool Restore(Window window, Control root, IReadOnlyDictionary<string, string> form)
    {
        if (!form.TryGetValue(HandlerForms.EffectsField, out var text) || Parse(text) is not { Count: > 0 } parsed)
        {
            return false;
        }

        Hosting.Realization.Measure(window);
        var recorded = new Recorded();
        foreach (var (key, control) in Named(root))
        {
            if (parsed.TryGetValue(key, out var entry))
            {
                Apply(control, entry);
                recorded.Entries[control] = entry;
            }
        }

        root.SetValue(RecordedProperty, recorded);
        Hosting.PageWindows.Settle(window);
        return true;
    }

    /// <summary>Writes what the handlers changed in its sealed hidden input, when they changed anything.</summary>
    public static void Write(HtmlContext context, Control root)
    {
        if (root.GetValue(RecordedProperty) is not { } recorded || Text(root, recorded) is not { Length: > 0 } text)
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
            if (control is ContentControl && name == ContentControl.ContentProperty.Name)
            {
                control.SetValue(ContentControl.ContentProperty, text);
            }
            else if (Forms.ControlStates.Find(control, name) is { } property && Forms.ControlStates.Parse(property.PropertyType, text) is { } value && !Plans.LocalBindings.HasBinding(control, property))
            {
                control.SetValue(property, value.Value);
            }
        }

        if (entry.Released)
        {
            WebViewports.Release(control);
        }
    }

    /// <summary>
    /// The page's controls, each by its number in the logical tree's order among those of its keyed list item, or among
    /// those outside any list; a control in an item of a list without keys has no name, so the items a list holds or
    /// realizes never move the names of the controls around it.
    /// </summary>
    private static IEnumerable<(string Key, Control Control)> Named(Control root)
    {
        var numbers = new Dictionary<UInt128, int>();
        var outside = 0;
        foreach (var control in root.GetLogicalDescendants().Prepend(root).OfType<Control>().Where(static control => control.TemplatedParent is null && !Presented(control)).Distinct())
        {
            var item = Html.Templating.ItemIdentity.Around(control);
            int number;
            if (item is { } key)
            {
                number = numbers.GetValueOrDefault(key);
                numbers[key] = number + 1;
            }
            else if (Listed(control, root))
            {
                continue;
            }
            else
            {
                number = outside++;
            }

            yield return (number.ToString(CultureInfo.InvariantCulture) + ItemKeys.Suffix(item), control);
        }
    }

    /// <summary>Whether the control is what a content control's presenter built for content that is no control, which it builds anew from the content.</summary>
    private static bool Presented(Control control) =>
        control.Parent is ContentControl { Content: not Control, Presenter: { } presenter } && ReferenceEquals(presenter.Child, control);

    /// <summary>Whether the control is an item a bound list generated, or stands in one.</summary>
    private static bool Listed(Control control, Control root)
    {
        for (var current = control; current is not null && !ReferenceEquals(current, root); current = current.Parent as Control)
        {
            if (current.Parent is ItemsControl { ItemsSource: not null })
            {
                return true;
            }
        }

        return false;
    }

    private static State StateOf(Control control)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        if (Content(control) is { } content)
        {
            values[ContentControl.ContentProperty.Name] = content;
        }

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
                && !Plans.LocalBindings.HasBinding(control, property) && Convert.ToString(control.GetValue(property), CultureInfo.InvariantCulture) is { } text)
            {
                values[property.IsAttached ? property.OwnerType.Name + "." + property.Name : property.Name] = text;
            }
        }

        return new State([.. control.Classes.Where(name => !name.StartsWith(':') && !bound.Contains(name))], values, WebViewports.Listens(control));
    }

    private static string? Content(Control control) =>
        control is ContentControl { Content: string content } && control.GetDiagnostic(ContentControl.ContentProperty).Priority == BindingPriority.LocalValue && !Plans.LocalBindings.HasBinding(control, ContentControl.ContentProperty) ? content : null;

    private static string Text(Control root, Recorded recorded)
    {
        var text = new StringBuilder();
        foreach (var (key, control) in Named(root))
        {
            if (!recorded.Entries.TryGetValue(control, out var entry))
            {
                continue;
            }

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

    private static Dictionary<string, Entry>? Parse(string text)
    {
        var entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.Split('\t');
            if (parts.Length != 4 || parts[1].Length != 1)
            {
                return null;
            }

            if (!entries.TryGetValue(parts[0], out var entry))
            {
                entry = new Entry();
                entries[parts[0]] = entry;
            }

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

        return entries;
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

    /// <summary>What the handlers of a page's posts changed, by the control they changed.</summary>
    private sealed class Recorded
    {
        public Dictionary<Control, Entry> Entries { get; } = [];

        public Entry Entry(Control control)
        {
            if (!Entries.TryGetValue(control, out var entry))
            {
                entry = new Entry();
                Entries[control] = entry;
            }

            return entry;
        }
    }
}
