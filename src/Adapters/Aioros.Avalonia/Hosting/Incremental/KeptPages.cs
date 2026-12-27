using System.Collections.Immutable;
using Aioros.Avalonia.Html;
using Aioros.Avalonia.Plans;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml.Diagnostics;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Hosting.Incremental;

/// <summary>
/// The pages the engine keeps realized between development answers, once the app's XAML has been reloaded: each answer
/// of a page with no views reuses the window of the page's last answer, in its theme, with the request's models. When
/// only the page's own XAML changed since, the element the edit changed (<see cref="XamlEdit"/>) is swapped for its new
/// controls and the rest of the page, its layouts and their modals stay realized and laid out; when nothing outside the
/// element changed either, only the element is written and its body takes the old one's place in the last answer
/// (<see cref="WriteLog"/>). Any other change, or an edit that cannot be isolated, renders the whole page in a new window.
/// At most <c>limit</c> pages are kept: the one answered longest ago leaves first, its window closed. Owned by the engine's thread.
/// </summary>
internal sealed class KeptPages(XamlSources sources, int limit)
{
    /// <summary>How many pages are kept when the app sets no number (<c>Aioros:KeptPages</c>).</summary>
    public const int DefaultLimit = 4;

    private ImmutableDictionary<(string Route, string Theme, bool Design), KeptPage> _pages = ImmutableDictionary<(string, string, bool), KeptPage>.Empty;

    private bool _keeps;

    private int _clock;

    public DesignRender? Last { get; private set; }

    /// <summary>The windows kept now.</summary>
    public ImmutableArray<Window> Windows => [.. _pages.Values.Select(page => page.Window)];

    /// <summary>
    /// Learns a reload: pages are kept from the first one on, and every kept page is let go when the reload changes how
    /// other XAML looks (<see cref="XamlSources.Restyles"/>) or is of a source no kept page is made of (a style or a
    /// resource dictionary it may use).
    /// </summary>
    public void Reloaded(string source, string xaml)
    {
        _keeps = true;
        if (XamlSources.Restyles(xaml) || !_pages.Values.Any(page => page.Sources.Contains(source)))
        {
            Forget();
        }
    }

    public CompiledPage Answer(PageDefinition page, ImmutableArray<object?> models, string theme, bool design)
    {
        VisitorPlatforms.Use(theme);
        if (!_keeps || !page.Views.IsEmpty || limit < 1)
        {
            return PageWindows.With(() => PageComposer.Compose(sources, page, models), theme, (window, root) => HtmlCompiler.Compile(window, root, models, planning: false, design: design));
        }

        var key = (page.Route, theme, design);
        var texts = page.Sources.Select(sources.TextOf).ToImmutableArray();
        try
        {
            var (kept, render) = _pages.TryGetValue(key, out var held) && Update(held, page, texts, models, design) is { } updated
                ? updated
                : Whole(key, page, texts, models, theme, design);
            _pages = _pages.SetItem(key, kept with { Used = ++_clock });
            Last = render;
            return kept.Page!;
        }
        catch
        {
            Drop(key);
            throw;
        }
    }

    private (KeptPage, DesignRender) Whole((string, string, bool) key, PageDefinition page, ImmutableArray<string?> texts, ImmutableArray<object?> models, string theme, bool design)
    {
        Drop(key);
        while (_pages.Count >= limit)
        {
            Drop(_pages.MinBy(pair => pair.Value.Used).Key);
        }

        var (window, root) = PageWindows.Mount(() => PageComposer.Compose(sources, page, models), theme);
        var kept = new KeptPage(window, Segments(root, texts.Length), page.Sources, texts) { Models = models };
        _pages = _pages.SetItem(key, kept);
        PageWindows.Settle(window);
        kept = Written(kept with { Entrances = Html.Looks.Entrances.Settle(window) }, design);
        return (kept, new DesignRender(DesignRendering.Whole, null, root, kept.Log!.Controls));
    }

    private static KeptPage Written(KeptPage kept, bool design)
    {
        var log = new WriteLog();
        var page = HtmlCompiler.Compile(kept.Window, kept.Chain[0], kept.Models, planning: false, entrances: kept.Entrances, design: design, log: log);
        return kept with { Page = page, Log = log };
    }

    private (KeptPage, DesignRender)? Update(KeptPage kept, PageDefinition page, ImmutableArray<string?> texts, ImmutableArray<object?> models, bool design)
    {
        if (kept.Chain.Length != texts.Length || !kept.Sources.SequenceEqual(page.Sources) || !kept.Texts[..^1].SequenceEqual(texts[..^1]))
        {
            return null;
        }

        var edit = kept.Texts[^1] == texts[^1] ? Edit.None : Edited(kept, page, texts[^1]);
        if (edit is null)
        {
            return null;
        }

        var swap = edit.Swap;
        var part = swap is { } found ? OldPart(kept, found.Old, design) : null;
        Move(kept.Chain[^1], edit.File, edit.Moved);
        var rewrite = design && !edit.Moved.IsEmpty;
        var changes = new Changes(kept.Window, swap?.Old);
        if (swap is { } placed)
        {
            Slots.Take(placed.New);
            PageComposer.Release(placed.Edited);
            PageComposer.Release(placed.Old);
            Slots.Put(placed.Old, placed.New);
        }

        Bind(kept.Chain, models);
        PageWindows.Settle(kept.Window);
        var entrances = swap is { New: var fresh } ? kept.Entrances.SetItems(Html.Looks.Entrances.Settle(fresh)) : kept.Entrances;
        var changed = changes.Stop();
        Snapshot(kept.Chain);
        var current = kept with { Texts = texts, Models = models, Entrances = entrances };
        return Answered(current, swap, changed || rewrite ? null : part, reuse: !changed && !rewrite && kept.Page is not null, design);
    }

    /// <summary>
    /// The answer of a kept page once swapped and bound: the last one as it was when nothing changed, the last one with the
    /// new element's body in the old one's place when only the element changed (<paramref name="part"/>), or a whole write.
    /// </summary>
    private static (KeptPage, DesignRender) Answered(KeptPage current, Swap? swap, OldWrite? part, bool reuse, bool design)
    {
        var rendering = swap is null ? DesignRendering.Kept : DesignRendering.Swapped;
        var root = current.Chain[0];
        if (reuse && swap is null)
        {
            return (current, new DesignRender(rendering, null, root, 0));
        }

        if (swap is { } done && part is { } old && Spliced(current, old, done.New, design) is { } spliced)
        {
            return (spliced.Kept, new DesignRender(rendering, done.Place, root, spliced.Written));
        }

        current = Written(current, design);
        return (current, new DesignRender(rendering, swap?.Place, root, current.Log!.Controls));
    }

    /// <summary>The old element's place in the last write, when it was written once, at the body's top level, in a plain context, as it is written alone.</summary>
    private static OldWrite? OldPart(KeptPage kept, Control old, bool design)
    {
        if (kept.Log is not { } log || kept.Page is not { } page)
        {
            return null;
        }

        var starts = Indexes(log, WriteEvent.Start, old);
        var ends = Indexes(log, WriteEvent.End, old);
        if (starts is not [var start] || ends is not [var end] || log.Entries[start] is not { Plain: true, Node: >= 0 } opened || log.Entries[end].Node < opened.Node)
        {
            return null;
        }

        var alone = HtmlCompiler.WritePart(old, kept.Chain[0], opened.Parent, kept.Models, kept.Entrances, design);
        var body = page.Plan.Body;
        return alone.Untouched && Same(body[opened.Node..log.Entries[end].Node], alone.Body) ? new OldWrite(start, end, opened.Node, log.Entries[end].Node, opened.Parent) : null;
    }

    /// <summary>The last answer with the new element's body in the old one's place, and the sheet a full write builds; null when the new element leaves something for the rest of the page.</summary>
    private static (KeptPage Kept, int Written)? Spliced(KeptPage kept, OldWrite old, Control fresh, bool design)
    {
        var alone = HtmlCompiler.WritePart(fresh, kept.Chain[0], old.Parent, kept.Models, kept.Entrances, design);
        if (!alone.Untouched)
        {
            return null;
        }

        var entries = kept.Log!.Entries;
        var shift = alone.Body.Length - (old.EndNode - old.StartNode);
        var log = new WriteLog();
        log.Entries.AddRange(entries.Take(old.Start));
        log.Entries.AddRange(alone.Log.Entries.Select(entry => entry.Shifted(old.StartNode)));
        log.Entries.AddRange(entries.Skip(old.End + 1).Select(entry => entry.Shifted(shift)));
        var page = kept.Page!;
        ImmutableArray<IPlanNode> body = [.. page.Plan.Body[..old.StartNode], .. alone.Body, .. page.Plan.Body[old.EndNode..]];
        var scheme = kept.Window.ActualThemeVariant == global::Avalonia.Styling.ThemeVariant.Dark ? "dark" : "light";
        var css = Html.Looks.LineSpacing.Rule(kept.Chain[0]) + WriteLog.Replay(log.Entries).Build(scheme);
        return (kept with { Page = page with { Plan = page.Plan with { Body = body }, Css = css }, Log = log }, alone.Log.Controls);
    }

    private static List<int> Indexes(WriteLog log, WriteEvent kind, Control control) =>
        [.. Enumerable.Range(0, log.Entries.Count).Where(index => log.Entries[index].Kind == kind && ReferenceEquals(log.Entries[index].Control, control))];

    /// <summary>Whether two bodies write the same bytes, their literal text compared whole and every other node by its value.</summary>
    private static bool Same(ImmutableArray<IPlanNode> written, ImmutableArray<IPlanNode> alone) => Joined(written).SequenceEqual(Joined(alone));

    private static List<object> Joined(ImmutableArray<IPlanNode> nodes)
    {
        var joined = new List<object>();
        var text = new System.Text.StringBuilder();
        foreach (var node in nodes)
        {
            if (node is LiteralNode literal)
            {
                text.Append(literal.Text);
                continue;
            }

            if (text.Length > 0)
            {
                joined.Add(text.ToString());
                text.Clear();
            }

            joined.Add(node);
        }

        if (text.Length > 0)
        {
            joined.Add(text.ToString());
        }

        return joined;
    }

    /// <summary>What an edit of the page's own XAML does to the kept page: the element it swaps, if any, and where the kept elements moved; null when it cannot be isolated.</summary>
    private Edit? Edited(KeptPage kept, PageDefinition page, string? text)
    {
        if (kept.Texts[^1] is not { } before || text is null || XamlEdit.Find(sources.Positioned(before), sources.Positioned(text)) is not { } edit)
        {
            return null;
        }

        var file = sources.FileOf(page.Source);
        if (edit.Swaps.IsEmpty)
        {
            return new Edit(null, edit.Moved, file);
        }

        var edited = sources.Load(page.Source);
        foreach (var (from, to) in edit.Swaps)
        {
            if (Single(kept.Chain[^1], file, from) is { } old && Slots.Fits(old) && Single(edited, file, to) is { } fresh && Slots.Fits(fresh))
            {
                return new Edit(new Swap(old, fresh, edited, to.ToString()), edit.Moved, file);
            }
        }

        PageComposer.Release(edited);
        return null;
    }

    private static Control? Single(Control root, string? file, XamlPlace place)
    {
        var found = root.GetSelfAndLogicalDescendants().OfType<Control>().Where(control => At(control, file, place)).Take(2).ToList();
        return found is [var single] ? single : null;
    }

    private static bool At(Control control, string? file, XamlPlace place) =>
        SourcePositions.Own(control) is { } position && position.Source == file && position.Line == place.Line && position.Column == place.Column;

    private static void Move(Control page, string? file, ImmutableDictionary<XamlPlace, XamlPlace> moved)
    {
        if (moved.IsEmpty)
        {
            return;
        }

        var seen = new HashSet<Visual>(ReferenceEqualityComparer.Instance);
        foreach (var element in page.GetSelfAndLogicalDescendants().OfType<Visual>().Concat(page.GetSelfAndVisualDescendants()))
        {
            if (seen.Add(element) && XamlSourceInfo.GetXamlSourceInfo(element) is { SourceUri: { IsFile: true } uri } info && uri.LocalPath == file
                && moved.TryGetValue(new XamlPlace(info.LineNumber, info.LinePosition), out var to))
            {
                XamlSourceInfo.SetXamlSourceInfo(element, new XamlSourceInfo(to.Line, to.Column, uri.LocalPath));
            }
        }
    }

    /// <summary>Gives each segment of the kept chain its model, as <see cref="PageComposer.Chain"/> does.</summary>
    private static void Bind(ImmutableArray<Control> chain, ImmutableArray<object?> models)
    {
        for (var index = 0; index < chain.Length; index++)
        {
            var model = index < models.Length ? models[index] : null;
            if (!ReferenceEquals(chain[index].DataContext, model))
            {
                BoundSelections.Show(chain[index], model);
            }
        }
    }

    /// <summary>Reads each segment's fresh values again from its model (<see cref="FreshValues"/>), its bindings swapped or bound anew.</summary>
    private static void Snapshot(ImmutableArray<Control> chain)
    {
        foreach (var segment in chain)
        {
            FreshValues.Forget(segment);
            FreshValues.Snapshot(segment, segment.DataContext);
        }
    }

    private static ImmutableArray<Control> Segments(Control root, int count)
    {
        var chain = ImmutableArray.CreateBuilder<Control>(count);
        for (var segment = root; segment is not null && chain.Count < count; segment = (PageComposer.OutletOf(segment)?.Content as Control)!)
        {
            chain.Add(segment);
        }

        return chain.ToImmutable();
    }

    private void Drop((string, string, bool) key)
    {
        if (_pages.TryGetValue(key, out var kept))
        {
            _pages = _pages.Remove(key);
            PageWindows.Unmount(kept.Window, kept.Chain[0]);
        }
    }

    private void Forget()
    {
        foreach (var key in _pages.Keys.ToList())
        {
            Drop(key);
        }
    }

    private sealed record Swap(Control Old, Control New, Control Edited, string Place);

    /// <summary>An edit the kept page takes: the element it swaps, if any, and where the kept elements moved in <see cref="File"/>.</summary>
    private sealed record Edit(Swap? Swap, ImmutableDictionary<XamlPlace, XamlPlace> Moved, string? File)
    {
        public static Edit None { get; } = new(null, ImmutableDictionary<XamlPlace, XamlPlace>.Empty, null);
    }

    private sealed record OldWrite(int Start, int End, int StartNode, int EndNode, ParentKind Parent);

    private sealed record KeptPage(Window Window, ImmutableArray<Control> Chain, ImmutableArray<string> Sources, ImmutableArray<string?> Texts)
    {
        public ImmutableArray<object?> Models { get; init; } = [];

        public ImmutableDictionary<Control, string> Entrances { get; init; } = ImmutableDictionary<Control, string>.Empty;

        public CompiledPage? Page { get; init; }

        public WriteLog? Log { get; init; }

        public int Used { get; init; }
    }
}
