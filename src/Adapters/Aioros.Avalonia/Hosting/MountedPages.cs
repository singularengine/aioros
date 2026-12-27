using System.Collections.Immutable;
using Avalonia.Controls;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// How many pages the engine keeps mounted and settled ahead of the posts that leave the plan: <see cref="PerPage"/> for
/// each page and theme posted to off the plan, or the number <see cref="Pages"/> names for a page's route (0 keeps none),
/// at most <see cref="Most"/> in all, and none added while the managed heap holds more than <see cref="HeapBytes"/>.
/// </summary>
public sealed record PremountOptions(int PerPage = 0, int Most = 16, long HeapBytes = 512L << 20)
{
    /// <summary>Kept for no page: every post mounts its page, as before.</summary>
    public static PremountOptions None { get; } = new();

    /// <summary>The number to keep for a route, instead of <see cref="PerPage"/>.</summary>
    public ImmutableDictionary<string, int> Pages { get; init; } = ImmutableDictionary<string, int>.Empty;

    /// <summary>How many to keep for a page posted to by this key (a route, or a page's XAML).</summary>
    public int For(string key) => Pages.TryGetValue(key, out var count) ? count : PerPage;
}

/// <summary>
/// A page mounted ahead of its post with no models, its chain of page and layouts outermost first, styled, templated and
/// laid out in its window. A post gives it its models by their data context alone: Avalonia keeps the templates it
/// expanded and only updates the bindings. What the page does once when attached or loaded (a handler that reads its data
/// context there, a host that registers itself) ran before the post, without its models, and does not run again.
/// </summary>
internal sealed record MountedPage(Window Window, ImmutableArray<Control> Chain)
{
    public Control Root => Chain[0];

    /// <summary>Gives the page the post's models; the post settles what they changed.</summary>
    public void Bind(ImmutableArray<object?> models)
    {
        for (var index = 0; index < Chain.Length; index++)
        {
            BoundSelections.Show(Chain[index], index < models.Length ? models[index] : null);
            Plans.FreshValues.Snapshot(Chain[index], Chain[index].DataContext);
        }
    }

    public void Release() => PageWindows.Unmount(Window, Root);
}

/// <summary>
/// The pages the engine keeps mounted and settled for posts off the plan, owned by Avalonia's thread, where every call
/// runs: a post takes one when one is ready (<see cref="Take"/>), binds its own models to it and releases it after; the
/// engine mounts the next one after the post is answered (<see cref="Fill"/>), as a connection pool opens connections
/// ahead of the requests that use them. A page is used by one post only, so nothing a visitor did reaches another; the
/// page that waited longest leaves first when the count or the heap is over its bound.
/// </summary>
internal sealed class MountedPages(PremountOptions options)
{
    private readonly Dictionary<(string Key, string Theme), Queue<MountedPage>> _pages = [];
    private readonly LinkedList<(string Key, string Theme)> _order = [];
    private int _count;

    public PremountOptions Options => options;

    public int Count => _count;

    /// <summary>How many posts took a page mounted ahead.</summary>
    public int Taken { get; private set; }

    public int CountFor(string key, string theme) => _pages.TryGetValue((key, theme), out var ready) ? ready.Count : 0;

    /// <summary>A mounted page for this key and theme, now no longer kept, or nothing when none is ready.</summary>
    public MountedPage? Take(string key, string theme)
    {
        VisitorPlatforms.Use(theme);
        if (!_pages.TryGetValue((key, theme), out var ready) || !ready.TryDequeue(out var page))
        {
            return null;
        }

        _count--;
        Taken++;
        _order.Remove(_order.Find((key, theme))!);
        return page;
    }

    /// <summary>Mounts and settles pages for this key and theme until it has the number its options keep, within the bounds.</summary>
    public void Fill(string key, string theme, Func<ImmutableArray<Control>> compose)
    {
        var wanted = options.For(key);
        if (!_pages.TryGetValue((key, theme), out var ready))
        {
            ready = new Queue<MountedPage>();
            _pages[(key, theme)] = ready;
        }

        while (ready.Count < wanted && Room())
        {
            VisitorPlatforms.Use(theme);
            var chain = compose();
            var (window, _) = PageWindows.Mount(() => chain[0], theme);
            PageWindows.Settle(window);
            Realization.Realize(window);
            ready.Enqueue(new MountedPage(window, chain));
            _order.AddLast((key, theme));
            _count++;
        }
    }

    /// <summary>Releases every kept page.</summary>
    public void Clear()
    {
        foreach (var page in _pages.Values.SelectMany(static ready => ready))
        {
            page.Release();
        }

        _pages.Clear();
        _order.Clear();
        _count = 0;
    }

    /// <summary>Whether one more page fits, releasing the one that waited longest while the count or the heap is over its bound.</summary>
    private bool Room()
    {
        while (_count > 0 && (_count >= options.Most || GC.GetGCMemoryInfo().HeapSizeBytes > options.HeapBytes))
        {
            var oldest = _order.First!.Value;
            _order.RemoveFirst();
            _pages[oldest].Dequeue().Release();
            _count--;
        }

        return options.Most > 0 && GC.GetGCMemoryInfo().HeapSizeBytes <= options.HeapBytes;
    }
}
