using System.Globalization;
using System.Text;
using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;

namespace Aioros.Avalonia.Html.Variants;

/// <summary>
/// Everything a control writes in each state of the container queries around it, beyond the look its root's style carries
/// (<see cref="BrowserFlags.Classes"/>): its attributes, its text, the elements it writes and the rules it adds to the
/// sheet, recorded while its panel is traced at each query's width and compared with what it writes in its own state, as
/// CSS Containment Level 3 evaluates every container query against the container's current size. The rules a trace adds
/// are held until the panel is written, so the sheet never keeps a trace's rule under a name the final write gives
/// another. A rule whose class or declarations differ between states is given the control under a class of its own,
/// renamed in what the control wrote, its rules written for each state under that state's <c>@container</c>; any other
/// difference (an attribute, a text, an element written in one state only) cannot be varied by CSS and is reported at the
/// control's place in the XAML with the query (<c>AIOROS108</c>), the web keeping what it writes at the compile width.
/// </summary>
internal sealed partial class QueryOutputs(HtmlContext context, BrowserFlags flags)
{
    /// <summary>The code of the warning a difference CSS cannot vary is reported with.</summary>
    public const string Code = "AIOROS108";

    /// <summary>
    /// The classes whose rules change nothing where a state that does not give them stands, so a control is given them in
    /// every state of the queries around it once one state gives them (<see cref="Elsewhere"/>), and the comparison leaves
    /// them out: a text field's sizing to its text, which a width of its own overrides (TEXT-237, LAYOUT-259).
    /// </summary>
    public static readonly System.Collections.Frozen.FrozenSet<string> Additive = System.Collections.Frozen.FrozenSet.Create(StringComparer.Ordinal, Writers.TextInputWriters.SizedClass);

    private const char Child = '\u0002';
    private const char Noded = '\u0003';
    private const string Ruled = "\u0004";
    private const string Classed = " class=\"";

    private readonly Stack<Entry> _open = new();
    private readonly Dictionary<object, Dictionary<string, List<Entry?>>> _written = [];
    private readonly Dictionary<object, int> _calls = [];
    private readonly Dictionary<string, Dictionary<string, string>> _rules = new(StringComparer.Ordinal);
    private readonly List<(string Name, string Css)> _traced = [];
    private readonly List<(string Name, string Css)> _final = [];
    private readonly HashSet<string> _looks = new(StringComparer.Ordinal);

    /// <summary>Starts following the write of the panels a query or a flag traces.</summary>
    public void Begin()
    {
        context.Plan.Echo = this;
        context.Sheet.Held = this;
    }

    /// <summary>Gives the sheet the rules held while the panels were written, the traces' first, and forgets the write.</summary>
    public void End()
    {
        context.Plan.Echo = null;
        context.Sheet.Held = null;
        var final = _final.Select(static rule => rule.Name).ToHashSet(StringComparer.Ordinal);
        foreach (var (name, css) in _traced.Where(rule => !final.Contains(rule.Name)))
        {
            context.Sheet.Add(name, css);
        }

        foreach (var (name, css) in _final)
        {
            context.Sheet.Add(name, css);
        }

        _open.Clear();
        _written.Clear();
        _calls.Clear();
        _rules.Clear();
        _traced.Clear();
        _final.Clear();
        _looks.Clear();
    }

    /// <summary>Records text the write wrote, in the control being written.</summary>
    public void Write(string text)
    {
        if (Recording(out var entry))
        {
            entry.Text.Append(text);
            if (entry.Mark is { } mark && context.Plan.Place().Depth == mark.Depth)
            {
                entry.Owned.AddRange(Enumerable.Repeat(true, Count(text)));
            }
        }
    }

    /// <summary>Records a plan node the write added, by its kind, in the control being written.</summary>
    public void Node(string kind)
    {
        if (Recording(out var entry))
        {
            entry.Text.Append(Noded).Append(kind).Append(Noded);
        }
    }

    /// <summary>Holds a rule the write added, under the combination of states being written.</summary>
    public void Rule(string name, string css)
    {
        var key = flags.CurrentKey;
        for (var depth = key.Length; depth >= 0 && !flags.TracingFrom(depth); depth--)
        {
            if (!_rules.TryGetValue(key[..depth], out var rules))
            {
                _rules[key[..depth]] = rules = new(StringComparer.Ordinal);
            }

            rules.TryAdd(name, css);
        }

        (flags.Tracing ? _traced : _final).Add((name, css));
    }

    /// <summary>Notes the classes of a control's look, which its look's own rules vary, beyond the classes it was given.</summary>
    public void Looks(string written, string? given)
    {
        var kept = (given ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
        _looks.UnionWith(written.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(token => !kept.Contains(token)));
    }

    /// <summary>
    /// Whether the control being written was written as an element of its own in another state of the queries around it,
    /// so a wrapper that adds nothing to its child in this state keeps its element in this one too, as an empty box adds
    /// nothing to its child (<see cref="ContainerWriter.PassThrough"/>).
    /// </summary>
    public bool BoxedElsewhere(Control control) => Elsewhere(control, static text => text.Length > 0 && text[0] == '<');

    /// <summary>Whether what the control being written wrote in another state of the queries around it is as asked.</summary>
    public bool Elsewhere(Control control, Func<string, bool> written) =>
        _open.TryPeek(out var entry) && ReferenceEquals(entry.Control, control) && entry.Mark is not null
        && _written.TryGetValue(entry.Identity, out var keyed)
        && keyed.Values.Any(calls => entry.Call < calls.Count && calls[entry.Call] is { } other && written(other.Text.ToString()));

    /// <summary>
    /// Starts recording what a control writes, until <see cref="Leave"/>, in the case of the plan's expansions around it
    /// (<paramref name="written"/>): the values a plan writes the control for, each state's writes for one value compared
    /// with the final write's for that value (LAYOUT-263).
    /// </summary>
    public void Enter(Control control, WriteCase written)
    {
        if (Recording(out var parent))
        {
            parent.Text.Append(Child).Append(control.GetType().Name).Append(Child);
        }

        var entry = new Entry(control, flags.Tracing ? null : context.Plan.Place(), flags.CurrentKey.Length, (flags.IdOf(control), written));
        if (flags.Tracing)
        {
            Calls(entry.Identity).Add(entry);
        }
        else
        {
            entry.Call = _calls.GetValueOrDefault(entry.Identity);
            _calls[entry.Identity] = entry.Call + 1;
        }

        _open.Push(entry);
    }

    /// <summary>Records a control the write leaves out where it is hidden, holding its place among its parent's elements and its own writes.</summary>
    public void Skipped(Control control, WriteCase written)
    {
        if (Recording(out var parent))
        {
            parent.Text.Append(Child).Append(control.GetType().Name).Append(Child);
        }

        var identity = (flags.IdOf(control), written);
        if (flags.Tracing)
        {
            Calls(identity).Add(null);
        }
        else
        {
            _calls[identity] = _calls.GetValueOrDefault(identity) + 1;
        }
    }

    /// <summary>Ends what a control writes, compared, in the final write, with what it wrote in each other state of the queries around it.</summary>
    public void Leave()
    {
        var entry = _open.Pop();
        if (entry.Mark is { } mark)
        {
            Compare(entry, mark);
        }

        if (Recording(out var parent) && parent.Mark is { } at && entry.Mark is { } own && own.Depth == at.Depth)
        {
            parent.Owned.AddRange(Enumerable.Repeat(false, entry.Owned.Count));
        }
    }

    /// <summary>
    /// The control being written, while what is written is its own write: not while a panel inside it traces another
    /// state, whose output is dropped, and whose rules count only under that state.
    /// </summary>
    private bool Recording(out Entry entry) => _open.TryPeek(out entry!) && !flags.TracingFrom(entry.Depth);

    /// <summary>The class names of every class attribute in a written text.</summary>
    public static IEnumerable<string> Classes(string text)
    {
        for (var start = text.IndexOf(Classed, StringComparison.Ordinal); start >= 0; start = text.IndexOf(Classed, start + Classed.Length, StringComparison.Ordinal))
        {
            var open = start + Classed.Length;
            var close = text.IndexOf('"', open);
            if (close < 0)
            {
                yield break;
            }

            foreach (var token in text[open..close].Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                yield return token;
            }
        }
    }

    private List<Entry?> Calls(object id)
    {
        if (!_written.TryGetValue(id, out var keyed))
        {
            _written[id] = keyed = new(StringComparer.Ordinal);
        }

        var key = flags.CurrentKey;
        if (!keyed.TryGetValue(key, out var calls))
        {
            keyed[key] = calls = [];
        }

        return calls;
    }

    private void Compare(Entry entry, (int Depth, int Count, int Offset) mark)
    {
        var frames = flags.FrameViews;
        var current = flags.CurrentKey;
        if (!_written.TryGetValue(entry.Identity, out var keyed))
        {
            return;
        }

        var mine = Normal(entry.Text.ToString(), current);
        var others = new Dictionary<string, Normalized>(StringComparer.Ordinal);
        foreach (var key in flags.AllKeys().Where(key => Comparable(entry.Control, frames, key, current)))
        {
            if (!keyed.TryGetValue(key, out var calls) || entry.Call >= calls.Count || calls[entry.Call] is not { } other)
            {
                continue;
            }

            var theirs = Normal(other.Text.ToString(), key);
            if (!string.Equals(mine.Text, theirs.Text, StringComparison.Ordinal) && !Unboxed(mine.Text, theirs.Text) && !Unboxed(theirs.Text, mine.Text))
            {
                Report(entry.Control, frames, key, current, Difference(mine.Text, theirs.Text));
                return;
            }

            others[key] = theirs;
        }

        var varying = Enumerable.Range(0, mine.Rules.Count)
            .Where(index => others.Any(other => !string.Equals(Aligned(Css(other.Key, other.Value.Rules[index]), other.Value.Rules, mine.Rules), Css(current, mine.Rules[index]), StringComparison.Ordinal)))
            .Select(index => mine.Rules[index])
            .ToHashSet(StringComparer.Ordinal);
        var sized = others.Values.Any(other => !string.Equals(other.Size, mine.Size, StringComparison.Ordinal));
        if (varying.Count > 0 || sized)
        {
            Vary(entry, mark, frames, current, mine, others, varying, sized);
        }
    }

    /// <summary>
    /// Gives the control each rule that differs between the states under a class of its own, renamed in what it wrote, each
    /// state's rule under that state's <c>@container</c>, the classes of its other rules named in them as the control's own
    /// state names them; and a drawing whose size alone differs a class giving each state's size.
    /// </summary>
    private void Vary(Entry entry, (int Depth, int Count, int Offset) mark, IReadOnlyList<BrowserFlags.FrameView> frames, string current, Normalized mine, Dictionary<string, Normalized> others, HashSet<string> varying, bool sized)
    {
        var renamed = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var index = 0; index < mine.Rules.Count; index++)
        {
            var name = mine.Rules[index];
            if (varying.Contains(name) && !renamed.ContainsKey(name))
            {
                var variants = string.Concat(others.OrderBy(static other => other.Key, StringComparer.Ordinal).Select(other => $"|{other.Value.Rules[index]}|{Css(other.Key, other.Value.Rules[index])}"));
                renamed[name] = "q" + Html.Looks.CssValues.Hash(name + "|" + Css(current, name) + variants);
            }
        }

        var targets = mine.Rules.ConvertAll(name => renamed.GetValueOrDefault(name, name));
        foreach (var (name, target) in renamed)
        {
            var index = mine.Rules.IndexOf(name);
            var own = Aligned(Css(current, name), mine.Rules, targets);
            var table = others.ToDictionary(static other => other.Key, other => Aligned(Css(other.Key, other.Value.Rules[index]), other.Value.Rules, targets), StringComparer.Ordinal);
            context.Sheet.AddRule(target, Wrap(entry.Control, frames, current, 0, string.Empty, key => table.GetValueOrDefault(key, own)));
        }

        string? size = null;
        if (sized)
        {
            var sizes = others.ToDictionary(static other => other.Key, static other => other.Value.Size, StringComparer.Ordinal);
            size = "q" + Html.Looks.CssValues.Hash("size|" + mine.Size + string.Concat(sizes.OrderBy(static other => other.Key, StringComparer.Ordinal).Select(static other => "|" + other.Value)));
            var name = size;
            context.Sheet.AddRule(name, Wrap(entry.Control, frames, current, 0, string.Empty, key => $".{name}{{{sizes.GetValueOrDefault(key, mine.Size)}}}\n"));
        }

        var renaming = new QueryRenames(renamed, size, entry.Owned);
        if (context.Plan.Rewrite(mark, renaming.Rename) < 0 || !renaming.Complete(mine.Rules.Count(renamed.ContainsKey)))
        {
            Report(entry.Control, frames, others.Keys.First(), current, "the classes of rules it writes where the plan cannot rename them");
        }
    }

    /// <summary>Whether one state wrote a wrapper as an element whose only classes are its look's around the one child the other wrote alone.</summary>
    private static bool Unboxed(string boxed, string passed) =>
        Wrapper().Match(boxed) is { Success: true } match && string.Equals(match.Groups[1].Value, passed, StringComparison.Ordinal);

    /// <summary>
    /// A popover's name as a control refers to it, or its mark while the plan records (<see cref="HtmlContext.NextPopover"/>):
    /// its place in the page, which
    /// a popover hidden in one state before it changes, so the comparison leaves it out (LAYOUT-262).
    /// </summary>
    [System.Text.RegularExpressions.GeneratedRegex("(?<=(?:=\"|--|#))[ma][0-9]+(?=[\";\\s)])|\u0002a?[0-9]+\u0003")]
    private static partial System.Text.RegularExpressions.Regex Popover();

    [System.Text.RegularExpressions.GeneratedRegex("^<div class=\"[^\"\u0004]*\">(\u0002[^\u0002]*\u0002)</div>$")]
    private static partial System.Text.RegularExpressions.Regex Wrapper();

    /// <summary>
    /// Whether a control compares what it wrote in another combination of states: one that differs from the write's own in
    /// the width queries only, and not in the queries of the control's own container, which never select it.
    /// </summary>
    private static bool Comparable(Control control, IReadOnlyList<BrowserFlags.FrameView> frames, string key, string current)
    {
        if (string.Equals(key, current, StringComparison.Ordinal) || key.Length != current.Length)
        {
            return false;
        }

        for (var depth = 0; depth < frames.Count; depth++)
        {
            if ((frames[depth].Query is null || ReferenceEquals(frames[depth].Panel, control)) && key[depth] != current[depth])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The rules of one state with the classes of its rules, by their place, named as <paramref name="targets"/> names them.</summary>
    private static string Aligned(string css, List<string> names, List<string> targets)
    {
        for (var index = 0; index < names.Count; index++)
        {
            css = Retarget(css, names[index], Placeholder(index));
        }

        for (var index = 0; index < names.Count; index++)
        {
            css = css.Replace("." + Placeholder(index), "." + targets[index], StringComparison.Ordinal);
        }

        return css;
    }

    private static string Placeholder(int index) => "\u0005" + index.ToString(CultureInfo.InvariantCulture) + "\u0005";

    /// <summary>The rules of a class with another class name: every class selector naming it, and nothing else.</summary>
    private static string Retarget(string css, string from, string to)
    {
        if (string.Equals(from, to, StringComparison.Ordinal))
        {
            return css;
        }

        var text = new StringBuilder(css.Length);
        var selector = "." + from;
        var at = 0;
        for (var found = css.IndexOf(selector, StringComparison.Ordinal); found >= 0; found = css.IndexOf(selector, at, StringComparison.Ordinal))
        {
            var end = found + selector.Length;
            if (end < css.Length && (char.IsAsciiLetterOrDigit(css[end]) || css[end] is '-' or '_'))
            {
                text.Append(css, at, end - at);
                at = end;
                continue;
            }

            text.Append(css, at, found - at).Append('.').Append(to);
            at = end;
        }

        return text.Append(css, at, css.Length - at).ToString();
    }

    /// <summary>The rules for every state of the width queries around the control, each under its <c>@container</c> where the states' rules differ.</summary>
    private static string Wrap(Control control, IReadOnlyList<BrowserFlags.FrameView> frames, string current, int depth, string key, Func<string, string> leaf)
    {
        if (depth == frames.Count)
        {
            return leaf(key);
        }

        var frame = frames[depth];
        if (frame.Query is not { } query || ReferenceEquals(frame.Panel, control))
        {
            return Wrap(control, frames, current, depth + 1, key + current[depth], leaf);
        }

        var held = Wrap(control, frames, current, depth + 1, key + 'c', leaf);
        var other = Wrap(control, frames, current, depth + 1, key + 'o', leaf);
        return string.Equals(held, other, StringComparison.Ordinal)
            ? held
            : $"{ContainerQueries.Prelude(frame.Panel, query, true)}{{{held}}}\n{ContainerQueries.Prelude(frame.Panel, query, false)}{{{other}}}\n";
    }

    private string Css(string key, string name) => _rules.TryGetValue(key, out var rules) && rules.TryGetValue(name, out var css) ? css : string.Empty;

    /// <summary>
    /// What a control wrote with the classes of its looks left out and the classes of rules marked, in the order they
    /// appear: two states are compared on the rest, and on each rule by its place.
    /// </summary>
    private Normalized Normal(string text, string key)
    {
        var (sized, size) = Sized(Popover().Replace(Panels.WrappedTexts.Unmarked(text), "m"));
        text = sized;
        var rules = _rules.GetValueOrDefault(key);
        var names = new List<string>();
        var normal = new StringBuilder(text.Length);
        var at = 0;
        for (var start = text.IndexOf(Classed, StringComparison.Ordinal); start >= 0; start = text.IndexOf(Classed, at, StringComparison.Ordinal))
        {
            var open = start + Classed.Length;
            var close = text.IndexOf('"', open);
            if (close < 0)
            {
                break;
            }

            normal.Append(text, at, open - at);
            var kept = new List<string>();
            foreach (var token in text[open..close].Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (_looks.Contains(token) || Additive.Contains(token))
                {
                    continue;
                }

                if (rules?.ContainsKey(token) == true)
                {
                    names.Add(token);
                    kept.Add(Ruled);
                }
                else
                {
                    kept.Add(token);
                }
            }

            normal.Append(string.Join(' ', kept)).Append('"');
            at = close + 1;
        }

        return new Normalized(normal.Append(text, at, text.Length - at).ToString(), names, size);
    }

    /// <summary>
    /// An SVG drawing's size, when the control's element is one: its <c>width</c> and <c>height</c> attributes, which CSS's
    /// <c>width</c> and <c>height</c> override, left out of what it wrote so that a size alone is varied by a rule.
    /// </summary>
    private static (string Text, string Size) Sized(string text)
    {
        var end = text.IndexOf('>', StringComparison.Ordinal);
        if (!text.StartsWith("<svg ", StringComparison.Ordinal) || end < 0)
        {
            return (text, string.Empty);
        }

        var tag = text[..end];
        var size = new StringBuilder();
        foreach (var attribute in (string[])["width", "height"])
        {
            var name = $" {attribute}=\"";
            var start = tag.IndexOf(name, StringComparison.Ordinal);
            var close = start < 0 ? -1 : tag.IndexOf('"', start + name.Length);
            if (close < 0)
            {
                continue;
            }

            var value = tag[(start + name.Length)..close];
            size.Append(attribute).Append(':').Append(double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _) ? value + "px" : value).Append(';');
            tag = tag[..(start + name.Length)] + tag[close..];
        }

        return (tag + text[end..], size.ToString());
    }

    /// <summary>What first differs between two states' writes: an attribute (by its name), the elements written, or a text.</summary>
    private static string Difference(string mine, string theirs)
    {
        var at = 0;
        while (at < mine.Length && at < theirs.Length && mine[at] == theirs[at])
        {
            at++;
        }

        if (at >= mine.Length || at >= theirs.Length || mine[at] == Child || theirs[at] == Child || mine.AsSpan(0, at).Count(Child) % 2 == 1)
        {
            return "the elements it writes";
        }

        var open = mine.LastIndexOf('<', Math.Max(0, at - 1));
        var close = mine.LastIndexOf('>', Math.Max(0, at - 1));
        if (open > close)
        {
            var assign = mine.LastIndexOf('=', Math.Max(open, at - 1), at - open);
            var space = assign > open ? mine.LastIndexOf(' ', assign, assign - open) : -1;
            return space > open ? $"the {mine[(space + 1)..assign]} attribute it writes" : "the attributes it writes";
        }

        return "the text it writes";
    }

    private void Report(Control control, IReadOnlyList<BrowserFlags.FrameView> frames, string key, string current, string what)
    {
        var frame = frames[Enumerable.Range(0, frames.Count).First(depth => key[depth] != current[depth])];
        var query = frame.Query!.Style.Query?.ToString(frame.Query.Style) ?? string.Empty;
        var container = Container.GetName(frame.Panel) is { Length: > 0 } name ? $" of the container '{name}'" : string.Empty;
        var placed = Placed(control);
        var at = SourcePositions.Of(placed, []) is { } position ? position + ": " : string.Empty;
        context.Plan.Warn($"{Code}: {at}the container query '{query}'{container} changes {what} for this {placed.GetType().Name}, which CSS cannot vary under @container, so the web keeps what it writes at the compile width: give it the same elements, attributes and text at every width, and let the query's setters change its look");
    }

    /// <summary>The element of the app's XAML a control is written for: itself, or the nearest one around it, as a template's part.</summary>
    private static StyledElement Placed(Control control)
    {
        for (StyledElement? element = control; element is not null; element = element.Parent ?? element.TemplatedParent as StyledElement)
        {
            if (SourcePositions.Own(element) is not null)
            {
                return element;
            }
        }

        return control;
    }

    private static int Count(string text)
    {
        var count = 0;
        for (var at = text.IndexOf(Classed, StringComparison.Ordinal); at >= 0; at = text.IndexOf(Classed, at + Classed.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    private sealed class Entry(Control control, (int Depth, int Count, int Offset)? mark, int depth, (object Id, WriteCase Case) identity)
    {
        public Control Control => control;

        /// <summary>What the control's writes are matched by between the states: the control and the case it is written for.</summary>
        public object Identity { get; } = identity;

        /// <summary>How many panels were being written around the control.</summary>
        public int Depth => depth;

        public (int Depth, int Count, int Offset)? Mark => mark;

        public StringBuilder Text { get; } = new();

        public int Call { get; set; }

        /// <summary>
        /// The class attributes of the plan's literal text the control and its children wrote in the plan's scope it was
        /// written in, in their order, each marked when it is the control's own.
        /// </summary>
        public List<bool> Owned { get; } = [];
    }

    private sealed record Normalized(string Text, List<string> Rules, string Size);
}
