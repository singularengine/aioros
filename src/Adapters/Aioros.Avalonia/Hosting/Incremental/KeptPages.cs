using System.Collections.Immutable;
using Aioros.Avalonia.Plans;
using Aioros.Pages;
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
/// controls and the rest of the page, its layouts and their modals stay realized and laid out; any other change, or an
/// edit that cannot be isolated, renders the whole page in a new window. Owned by the engine's thread.
/// </summary>
internal sealed class KeptPages(XamlSources sources)
{
    private ImmutableDictionary<(string Route, string Theme, bool Design), KeptPage> _pages = ImmutableDictionary<(string, string, bool), KeptPage>.Empty;

    private bool _keeps;

    public DesignRender? Last { get; private set; }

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

    public T With<T>(PageDefinition page, ImmutableArray<object?> models, string theme, bool design, Func<Window, Control, T> body)
    {
        if (!_keeps || !page.Views.IsEmpty)
        {
            return PageWindows.With(() => PageComposer.Compose(sources, page, models), theme, body);
        }

        var key = (page.Route, theme, design);
        var texts = page.Sources.Select(sources.TextOf).ToImmutableArray();
        var (kept, rendering, swapped) = _pages.TryGetValue(key, out var held) && Update(held, page, texts, models) is { } updated
            ? updated
            : (Mount(key, page, texts, models, theme), DesignRendering.Whole, null);
        try
        {
            var result = body(kept.Window, kept.Chain[0]);
            Last = new DesignRender(rendering, swapped, kept.Chain[0]);
            return result;
        }
        catch
        {
            Drop(key);
            throw;
        }
    }

    private KeptPage Mount((string, string, bool) key, PageDefinition page, ImmutableArray<string?> texts, ImmutableArray<object?> models, string theme)
    {
        Drop(key);
        var (window, root) = PageWindows.Mount(() => PageComposer.Compose(sources, page, models), theme);
        var kept = new KeptPage(window, Segments(root, texts.Length), page.Sources, texts);
        _pages = _pages.SetItem(key, kept);
        PageWindows.Settle(window);
        return kept;
    }

    private (KeptPage, DesignRendering, string?)? Update(KeptPage kept, PageDefinition page, ImmutableArray<string?> texts, ImmutableArray<object?> models)
    {
        if (kept.Chain.Length != texts.Length || !kept.Sources.SequenceEqual(page.Sources) || !kept.Texts[..^1].SequenceEqual(texts[..^1]))
        {
            return null;
        }

        string? swapped = null;
        if (kept.Texts[^1] != texts[^1] && !Edited(kept, page, texts[^1], out swapped))
        {
            return null;
        }

        var current = kept with { Texts = texts };
        Bind(current.Chain, models);
        PageWindows.Settle(current.Window);
        return (current, swapped is null ? DesignRendering.Kept : DesignRendering.Swapped, swapped);
    }

    private bool Edited(KeptPage kept, PageDefinition page, string? text, out string? swapped)
    {
        swapped = null;
        return kept.Texts[^1] is { } before && text is not null && XamlEdit.Find(sources.Positioned(before), sources.Positioned(text)) is { } edit
            && TrySwap(kept.Chain[^1], edit, page.Source, out swapped);
    }

    /// <summary>
    /// Swaps, in the kept page, the smallest element of the edit whose old controls it finds and can put new ones in the place
    /// of, for the controls of the page's new XAML, and moves the place every kept control records to its new one.
    /// </summary>
    private bool TrySwap(Control page, XamlEdit edit, string source, out string? place)
    {
        place = null;
        var file = sources.FileOf(source);
        if (!edit.Swaps.IsEmpty)
        {
            var edited = sources.Load(source);
            var swap = edit.Swaps.FirstOrDefault(swap => Single(page, file, swap.Before) is { } old && Slots.Fits(old) && Single(edited, file, swap.After) is { } fresh && Slots.Fits(fresh));
            if (swap == default)
            {
                PageComposer.Release(edited);
                return false;
            }

            var old = Single(page, file, swap.Before)!;
            var replacement = Single(edited, file, swap.After)!;
            Slots.Take(replacement);
            PageComposer.Release(edited);
            PageComposer.Release(old);
            Slots.Put(old, replacement);
            place = swap.After.ToString();
        }

        Move(page, file, edit.Moved);
        return true;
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

    /// <summary>Gives each segment of the kept chain its model, as <see cref="PageComposer.Chain"/> does, and reads its fresh values again.</summary>
    private static void Bind(ImmutableArray<Control> chain, ImmutableArray<object?> models)
    {
        for (var index = 0; index < chain.Length; index++)
        {
            var model = index < models.Length ? models[index] : null;
            if (!ReferenceEquals(chain[index].DataContext, model))
            {
                chain[index].DataContext = model;
            }

            FreshValues.Forget(chain[index]);
            FreshValues.Snapshot(chain[index], model);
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

    private sealed record KeptPage(Window Window, ImmutableArray<Control> Chain, ImmutableArray<string> Sources, ImmutableArray<string?> Texts);
}
