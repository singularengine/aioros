using System.Globalization;
using System.Text;

namespace Aioros.Avalonia.Html.Looks;

internal sealed class StyleSheet
{
    private readonly StringBuilder _css = new();
    private readonly HashSet<string> _rules = [];
    private readonly SortedSet<double> _stackBelow = [];

    private readonly SortedSet<double> _stackEdges = [];
    private readonly SortedDictionary<string, (double Width, double Gap)> _stackGaps = new(StringComparer.Ordinal);
    private readonly SortedSet<double> _hideAbove = [];
    private readonly SortedSet<double> _hideBelow = [];
    private readonly SortedSet<string> _passed = new(StringComparer.Ordinal);
    private bool _dismisses;

    private readonly AlignedContents _aligned = new();

    /// <summary>Marks a content its presenter aligns across its box without stretching it (<see cref="AlignedContents"/>).</summary>
    public void Align(global::Avalonia.Controls.Control? content) => _aligned.Add(content);

    /// <inheritdoc cref="AlignedContents.Grow"/>
    public void Grow(global::Avalonia.Controls.Control? content, global::Avalonia.Thickness margin, global::Avalonia.Layout.HorizontalAlignment across, global::Avalonia.Layout.VerticalAlignment down) => _aligned.Grow(content, margin, across, down);

    /// <summary>The bounds of a content its presenter aligns without stretching it (<see cref="AlignedContents.Of"/>).</summary>
    public string Aligned(global::Avalonia.Controls.Control control) => _aligned.Of(control);

    /// <summary>Which panels of the write lift their children, each answered once (LAYOUT-312).</summary>
    public LiftedChildren Lifted { get; } = new();

    /// <summary>The translucent control whose state rules are being written, which carry the custom properties its spread opacity reads (<see cref="Opacities"/>).</summary>
    public Opacities? Spreading { get; set; }

    /// <summary>Starts marking the looks of a control whose opacity can be spread over what it draws, unless another one's are being marked; the properties its motion animates, as given.</summary>
    public IReadOnlySet<string> Begin(global::Avalonia.Controls.Control control, IReadOnlySet<string> animated)
    {
        if (Spreading is null && Opacities.Spreads(control, animated))
        {
            Spreading = new Opacities(control);
        }

        return animated;
    }

    /// <summary>A control's classes once its looks are marked, its spread opacity's with them and its look given the custom properties they read when one dims it.</summary>
    public string? Spread(global::Avalonia.Controls.Control control, string? classes, StringBuilder style)
    {
        if (Spreading is not { } spreading || !ReferenceEquals(spreading.Owner, control))
        {
            return classes;
        }

        Spreading = null;
        var marked = spreading.Mark(style.ToString());
        if (spreading.Classes(this) is not { } spread)
        {
            return classes;
        }

        style.Clear().Append(marked);
        return CssValues.Join(classes, spread);
    }

    /// <summary>Where the rules the sheet is given are logged, in order, for a page the engine keeps (<see cref="WriteLog"/>).</summary>
    public WriteLog? Log { get; init; }

    /// <summary>Where the rules go while a container query's states are compared, kept there until they are known (<see cref="Variants.QueryOutputs"/>).</summary>
    public Variants.QueryOutputs? Held { get; set; }

    public bool AddRule(string name, string css)
    {
        if (Held is { } held)
        {
            held.Rule(name, css);
            return true;
        }

        return Add(name, css);
    }

    /// <summary>Adds a rule to the sheet under its name, unless one of that name is there already.</summary>
    public bool Add(string name, string css)
    {
        Log?.Add(new WriteEntry(WriteEvent.Rule, Name: name, Css: css));
        if (!_rules.Add(name))
        {
            return false;
        }

        _css.Append(css);
        return true;
    }

    /// <summary>The classes <see cref="Class"/> would give a look, without adding its rule: a look traced in a flag's other value is only kept, never written.</summary>
    public static string Named(string? baseClasses, StringBuilder style) =>
        style.Length == 0 ? baseClasses ?? string.Empty : CssValues.Join(baseClasses, "k" + CssValues.Hash(style.ToString()));

    public string Class(string? baseClasses, StringBuilder style)
    {
        baseClasses = CssValues.Join(baseClasses, BoxOverhangs.Aligned(style, this));
        var css = style.ToString();
        if (css.Length == 0)
        {
            return baseClasses ?? string.Empty;
        }

        var name = "k" + CssValues.Hash(css);
        AddRule(name, css.Contains("animation:", StringComparison.Ordinal) ? $".{name}{{{css}}}\n{StillUnderReducedMotion(name)}" : $".{name}{{{css}}}\n");
        return CssValues.Join(baseClasses, name);
    }

    /// <summary>
    /// Runs an element's animations at once, once, for a visitor who prefers reduced motion (MOTION-21): collapsing them rather
    /// than removing them keeps the end their fill holds, the visible state of an entrance.
    /// </summary>
    private static string StillUnderReducedMotion(string name) =>
        $"@media (prefers-reduced-motion:reduce){{.{name}{{animation-duration:0s!important;animation-delay:0s!important;animation-iteration-count:1!important}}}}\n";

    /// <summary>The class of a look's state rules, written together in their order so that each later rule wins over the earlier ones it ties with.</summary>
    public string States(Look look)
    {
        if (look.States.Count == 0)
        {
            return string.Empty;
        }

        var rules = string.Concat(look.States.Select(state => $":{state.Selector}{{{Spread(state.Rule).Replace(";", "!important;", StringComparison.Ordinal)}}}\n"));
        var name = "s" + CssValues.Hash(rules);
        AddRule(name, string.Concat(rules.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(rule => $".{name}{rule}\n")));
        return name;
    }

    /// <summary>
    /// The class of state rules given with their full selector fragments (<c>:hover</c>, <c>[aria-invalid="true"]</c>,
    /// <c>:has(>input:checked)</c>), written together in their order with <c>!important</c> over the element's own look.
    /// </summary>
    public string Rules(IEnumerable<(string Selector, string Rule)> rules)
    {
        var css = string.Concat(rules.Where(rule => rule.Rule.Length > 0).Select(rule => $"{rule.Selector}{{{Spread(rule.Rule).Replace(";", "!important;", StringComparison.Ordinal)}}}\n"));
        if (css.Length == 0)
        {
            return string.Empty;
        }

        var name = "s" + CssValues.Hash(css);
        AddRule(name, string.Concat(css.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(rule => $".{name}{rule}\n")));
        return name;
    }

    private string Spread(string rule) => Spreading is { } spreading ? spreading.Mark(rule) : rule;

    private const string Contents = "[style*=\"display:contents\"]";

    public string StackBelow(double width) => StackBelow(width, edge: false);

    /// <summary>
    /// The class of a grid stacked below <paramref name="width"/>: one that holds the page (<see cref="Document"/>), or an
    /// <paramref name="edge"/> docked to a side of its dock panel (a header), which only grows taller, as Avalonia's dock
    /// gives the rest of the room to its filling child whatever the edge's height.
    /// </summary>
    public string StackBelow(double width, bool edge)
    {
        Log?.Add(new WriteEntry(WriteEvent.StackBelow, Width: width, Plain: edge));
        (edge ? _stackEdges : _stackBelow).Add(width);
        return edge ? $"sbe{(int)width}" : $"sb{(int)width}";
    }

    /// <summary>The class that separates a grid's cells stacked below <paramref name="width"/> by its column spacing.</summary>
    public string StackGap(double width, double gap)
    {
        Log?.Add(new WriteEntry(WriteEvent.StackGap, Width: width, Gap: gap));
        var name = string.Create(CultureInfo.InvariantCulture, $"sg{(int)width}-{(int)Math.Round(gap * 100)}");
        _stackGaps[name] = (width, gap);
        return name;
    }

    /// <summary>
    /// The class of an element whose control Avalonia's hit testing skips (<c>IsHitTestVisible="False"</c>), or nothing for
    /// one it hits: the pointer passes through it and every descendant to what is under it, as Avalonia's hit test leaves
    /// out the whole subtree of an element its filter refuses, so the descendants take <c>pointer-events:none</c> with
    /// <c>!important</c>, which their own <c>pointer-events:auto</c> does not turn back on. Keyboard focus is untouched on
    /// both sides.
    /// </summary>
    public string? PassThrough(bool hit)
    {
        if (hit)
        {
            return null;
        }

        AddRule("nht", ".nht,.nht *{pointer-events:none!important}\n");
        return "nht";
    }

    /// <summary>
    /// Records a light-dismissed overlay of the page, with the id of the element a press passes through to, if any: while
    /// one is open, Avalonia's <c>LightDismissOverlayLayer</c> covers the window under the popups and takes the pointer, so
    /// nothing under it shows a pointer-over state (<c>LightDismissOverlayLayer.cs</c>, <c>VisualLayerManager.cs</c>), except
    /// the pass-through element, which its hit test leaves out. The sheet gives every element of the page but the open
    /// popovers and that element, with their descendants; an open select's list keeps the pointer to itself already, <c>pointer-events:none</c> while one is open.
    /// </summary>
    public void Dismisses(string? through)
    {
        Log?.Add(new WriteEntry(WriteEvent.Dismiss, Name: through));
        _dismisses = true;
        if (through is not null)
        {
            _passed.Add(through);
        }
    }

    public string HideAbove(double width)
    {
        Log?.Add(new WriteEntry(WriteEvent.HideAbove, Width: width));
        _hideAbove.Add(width);
        return $"ha{(int)width}";
    }

    public string HideBelow(double width)
    {
        Log?.Add(new WriteEntry(WriteEvent.HideBelow, Width: width));
        _hideBelow.Add(width);
        return $"hb{(int)width}";
    }

    /// <summary>
    /// The page a stacked grid is in, below its width, as a document that scrolls (LAYOUT-112): the form and every grid,
    /// filling element and scroll container holding the grid take their content's height, a star row the height of what it
    /// holds, so the rows after it follow it instead of overlapping it; a stacked cell holding a scroll container of the
    /// window's shell takes the viewport's height, where its container scrolls what it holds.
    /// </summary>
    private string Dismissing()
    {
        const string Open = ":root:has([data-aioros-outside=close]:popover-open)";
        var passed = _passed.Select(static id => (Open: $":root:has([data-aioros-outside=close][data-aioros-through=\"{Quoted(id)}\"]:popover-open)", Id: $"[id=\"{Quoted(id)}\"]")).ToList();
        return $"{Open} body *:not(:popover-open,:popover-open *{string.Concat(passed.Select(static p => $",{p.Open} :is({p.Id},{p.Id} *)"))}){{pointer-events:none!important}}"
            + $":where({Open} :popover-open{string.Concat(passed.Select(static p => $",{p.Open} {p.Id}"))}){{pointer-events:auto}}\n";
    }

    private static string Quoted(string text) => text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal).Replace("<", "\\3c ", StringComparison.Ordinal);

    private static string Document(string name) =>
        $"form:has(.{name}),form:has(.{name})>*{{height:auto!important;overflow:visible!important}}:has(.{name}){{grid-template-rows:none!important}}"
        + $":is(.vf,.vs,.vsx):has(.{name}),.{name}.vf{{flex:none!important;height:auto!important;min-height:auto!important;overflow:visible!important;animation:none!important}}"
        + $".{name}>:has(.vs,.vsx){{height:100dvh!important}}";

    public string Build(string colorScheme)
    {
        var css = new StringBuilder(_css.ToString());
        foreach (var (width, edge) in _stackBelow.Select(static width => (width, false)).Concat(_stackEdges.Select(static width => (width, true))))
        {
            var name = (edge ? "sbe" : "sb") + ((int)width).ToString(CultureInfo.InvariantCulture);
            css.Append(CultureInfo.InvariantCulture, $"@media (max-width:{CssValues.Num(width - 0.02)}px){{.{name}{{grid-template-columns:minmax(0,1fr)!important;grid-template-rows:none!important;grid-auto-flow:row!important;align-content:start!important}}.{name}>*,.{name}>{Contents}>*,.{name}>{Contents}>{Contents}>*{{grid-column:1/-1!important;grid-row:auto!important}}{(edge ? string.Empty : Document(name))}}}\n");
        }

        foreach (var (name, (width, gap)) in _stackGaps)
        {
            css.Append(CultureInfo.InvariantCulture, $"@media (max-width:{CssValues.Num(width - 0.02)}px){{.{name}{{row-gap:{CssValues.Px(gap)}!important}}}}\n");
        }

        foreach (var width in _hideAbove)
        {
            css.Append(CultureInfo.InvariantCulture, $"@media (min-width:{CssValues.Px(width)}){{.ha{(int)width}{{display:none!important}}}}\n");
        }

        foreach (var width in _hideBelow)
        {
            css.Append(CultureInfo.InvariantCulture, $"@media (max-width:{CssValues.Num(width - 0.02)}px){{.hb{(int)width}{{display:none!important}}}}\n");
        }

        if (_dismisses)
        {
            css.Append(Dismissing());
        }

        css.Append(CultureInfo.InvariantCulture, $":root{{color-scheme:{colorScheme}}}\n");
        return css.ToString();
    }
}
