using System.Collections.Immutable;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Documents;
using Aioros.Targets.Ssr.Hosting;

namespace Aioros.Targets.Ssr.Pages;

public sealed class PlanCache
{
    private ImmutableDictionary<(string Route, string Theme, string Culture), CachedPage> _pages = ImmutableDictionary<(string Route, string Theme, string Culture), CachedPage>.Empty;

    private ImmutableDictionary<(string Route, string Theme, string Culture), UnkeptPlan> _unplanned = ImmutableDictionary<(string Route, string Theme, string Culture), UnkeptPlan>.Empty;

    private ImmutableDictionary<(string Route, string Theme, string Culture), Task> _compiling = ImmutableDictionary<(string Route, string Theme, string Culture), Task>.Empty;

    private ImmutableDictionary<string, UnkeptPlan?> _warmed = ImmutableDictionary.Create<string, UnkeptPlan?>(StringComparer.Ordinal);

    private ImmutableDictionary<string, ImmutableHashSet<string>> _engineFields = ImmutableDictionary<string, ImmutableHashSet<string>>.Empty;

    private ImmutableDictionary<string, ImmutableHashSet<string>> _provenFields = ImmutableDictionary<string, ImmutableHashSet<string>>.Empty;

    private bool _preloaded;

    /// <summary>Whether the cache holds the plans file's plans (<see cref="Preload"/>): a production host, whose plans the precompile verified and whose engine starts only on demand.</summary>
    public bool Preloaded => Volatile.Read(ref _preloaded);

    private ImmutableDictionary<string, WarmupOutcome> _checked = ImmutableDictionary<string, WarmupOutcome>.Empty.WithComparers(StringComparer.Ordinal);

    public int Count => _pages.Count;

    /// <summary>
    /// The design check's last verdict of a page for a user (<paramref name="key"/>), while the page's plans are the ones it
    /// verified, compared by identity: a reload drops them, so the next check verifies again.
    /// </summary>
    public WarmupOutcome? Checked(string key, ImmutableArray<WarmedPage> plans) =>
        _checked.TryGetValue(key, out var known) && known.Entries.Select(static warmed => warmed.Entry).SequenceEqual(plans.Select(static warmed => warmed.Entry), ReferenceEqualityComparer.Instance)
            ? known
            : null;

    /// <summary>Keeps the design check's verdict of a page for a user, for the plans it verified.</summary>
    public void Check(string key, WarmupOutcome outcome) => ImmutableInterlocked.AddOrUpdate(ref _checked, key, outcome, (_, _) => outcome);

    /// <summary>
    /// Leaves to the engine the posts that change these fields of the page, named as the browser posts them
    /// (<c>f3</c>, or <c>_btn</c> with a check menu item's value): fields whose plan answers otherwise than the engine
    /// (<see cref="PlanParity"/>).
    /// </summary>
    public void LeaveToEngine(string route, IEnumerable<string> fields) =>
        ImmutableInterlocked.AddOrUpdate(ref _engineFields, route, _ => [.. fields], (_, known) => known.Union(fields));

    /// <summary>The fields of the page whose posts the engine answers (<see cref="LeaveToEngine"/>).</summary>
    public ImmutableHashSet<string> EngineFields(string route) => _engineFields.GetValueOrDefault(route, []);

    /// <summary>
    /// Records that the page's verification walked the domains of these fields, local inputs the guarantee does not cover
    /// (<see cref="PlanForms.Unguaranteed"/>), and the plan rendered every value as the engine does (<see cref="PlanParity"/>).
    /// </summary>
    public void Prove(string route, IEnumerable<string> fields) =>
        ImmutableInterlocked.AddOrUpdate(ref _provenFields, route, _ => [.. fields], (_, known) => known.Union(fields));

    /// <summary>The fields of the page whose domains its verification proved (<see cref="Prove"/>).</summary>
    public ImmutableHashSet<string> ProvenFields(string route) => _provenFields.GetValueOrDefault(route, []);

    public Stylesheets Styles { get; } = new();

    public CachedPage Document(CompiledPage page, SsrOptions options, bool live, ImmutableArray<string> sources = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new CachedPage(page, DocumentParts.For(page, options, live, page.Reusable && options.ExternalCss ? Styles : null, sources));
    }

    /// <summary>The page's plan for the theme in the culture the current flow renders in (<see cref="PageCultures.Key"/>).</summary>
    public bool TryGet(string route, string theme, out CachedPage page) => _pages.TryGetValue((route, theme, PageCultures.Key), out page!);

    public void Store(string route, string theme, CachedPage page) => Store(route, theme, PageCultures.Key, page);

    /// <summary>Keeps the page's plan for the theme and the culture with this key.</summary>
    public void Store(string route, string theme, string culture, CachedPage page) => ImmutableInterlocked.AddOrUpdate(ref _pages, (route, theme, culture), page, (_, _) => page);

    /// <summary>Whether compiling the page's plan failed for the theme in the current culture, and why, so later requests only render it.</summary>
    public bool Unplanned(string route, string theme, out string? failure)
    {
        var found = Unkept(route, theme, out var unkept);
        failure = unkept?.Failure;
        return found;
    }

    /// <summary>Whether compiling the page's plan failed for the theme in the current culture, with what the compile said of it.</summary>
    public bool Unkept(string route, string theme, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out UnkeptPlan? unkept) =>
        _unplanned.TryGetValue((route, theme, PageCultures.Key), out unkept);

    /// <summary>Remembers that the page's plan could not be compiled for the theme, until the plans are cleared; whether it was not remembered yet.</summary>
    public bool Unplan(string route, string theme, UnkeptPlan unkept)
    {
        var key = (route, theme, PageCultures.Key);
        if (ImmutableInterlocked.TryAdd(ref _unplanned, key, unkept))
        {
            return true;
        }

        ImmutableInterlocked.AddOrUpdate(ref _unplanned, key, unkept, (_, _) => unkept);
        return false;
    }

    /// <summary>
    /// Makes <paramref name="compile"/> the one compile of the page's plan for the theme in the current culture, unless one
    /// is in flight: then <see langword="false"/> with that compile, which a second one awaits rather than compiling the page
    /// again, as ASP.NET Core's runtime Razor compiler shares one compile task between a view's concurrent first requests.
    /// </summary>
    public bool Compiles(string route, string theme, Task compile, [System.Diagnostics.CodeAnalysis.NotNullWhen(false)] out Task? other)
    {
        var owner = ImmutableInterlocked.GetOrAdd(ref _compiling, (route, theme, PageCultures.Key), compile);
        other = owner == compile ? null : owner;
        return other is null;
    }

    /// <summary>Ends the compile <see cref="Compiles"/> made the page's one, once its plan or its failure is kept.</summary>
    public void Compiled(string route, string theme, Task compile) =>
        ImmutableInterlocked.Update(
            ref _compiling,
            static (compiling, entry) => compiling.TryGetValue(entry.Key, out var owner) && owner == entry.Compile ? compiling.Remove(entry.Key) : compiling,
            (Key: (route, theme, PageCultures.Key), Compile: compile));

    /// <summary>
    /// Notes the routes, as their templates, a warm-up compiles and reports, so a request that compiles one first leaves the
    /// report to it (<see cref="LeavesReport"/>) rather than logging the same page twice.
    /// </summary>
    public void Warming(IEnumerable<string> routes) =>
        ImmutableInterlocked.Update(ref _warmed, static (warmed, routes) => routes.Aggregate(warmed, static (all, route) => all.ContainsKey(route) ? all : all.Add(route, null)), routes);

    /// <summary>
    /// Whether a warm-up reports the route, which then keeps what <paramref name="unkept"/> says for the warm-up to report
    /// if it does not compile the page itself (<see cref="Release"/>); <see langword="false"/> when the request reports it.
    /// </summary>
    public bool LeavesReport(string route, UnkeptPlan unkept)
    {
        while (true)
        {
            var warmed = Volatile.Read(ref _warmed);
            if (!warmed.TryGetValue(route, out var held))
            {
                return false;
            }

            if (held is not null || Interlocked.CompareExchange(ref _warmed, warmed.SetItem(route, unkept), warmed) == warmed)
            {
                return true;
            }
        }
    }

    /// <summary>
    /// Takes back the route of a page the warm-up did not report as unplanned (it deferred, skipped or failed it, or kept
    /// its plan): what a request that left its report to the warm-up said of the page, for the warm-up to report, or none.
    /// </summary>
    public UnkeptPlan? Release(string route)
    {
        while (true)
        {
            var warmed = Volatile.Read(ref _warmed);
            if (!warmed.TryGetValue(route, out var held))
            {
                return null;
            }

            if (Interlocked.CompareExchange(ref _warmed, warmed.Remove(route), warmed) == warmed)
            {
                return held;
            }
        }
    }

    public int Preload(IEnumerable<PlannedPage> pages, IEnumerable<PageDefinition> definitions, SsrOptions options)
    {
        ArgumentNullException.ThrowIfNull(pages);
        var routes = definitions.ToDictionary(definition => definition.Route, StringComparer.Ordinal);
        Volatile.Write(ref _preloaded, true);
        var loaded = 0;
        foreach (var page in pages)
        {
            if (routes.TryGetValue(page.Route, out var definition))
            {
                Store(page.Route, page.Theme, page.Culture, Document(page.Page, options, definition.Live));
                if (!page.EngineFields.IsDefaultOrEmpty)
                {
                    LeaveToEngine(page.Route, page.EngineFields);
                }

                if (!page.ProvenFields.IsDefaultOrEmpty)
                {
                    Prove(page.Route, page.ProvenFields);
                }

                loaded++;
            }
        }

        return loaded;
    }

    /// <summary>The cached reusable plan whose template has this fingerprint.</summary>
    public RenderPlan? Template(string fingerprint) =>
        _pages.Values.Where(entry => entry.Page.Reusable && entry.Parts.Fingerprint == fingerprint).Select(entry => entry.Page.Plan).FirstOrDefault();

    /// <summary>The routes whose cached reusable plan has a template with this fingerprint.</summary>
    public ImmutableArray<string> Routes(string fingerprint) =>
        [.. _pages.Where(entry => entry.Value.Page.Reusable && entry.Value.Parts.Fingerprint == fingerprint).Select(entry => entry.Key.Route).Distinct(StringComparer.Ordinal)];

    private int _reloads;

    /// <summary>How many times the app's XAML was reloaded; after one, a page is answered first and its plan verified afterwards (<see cref="Development.PlanVerifications"/>).</summary>
    public int Reloads => Volatile.Read(ref _reloads);

    /// <summary>Drops every plan after a XAML reload, which the plans compiled before it no longer match.</summary>
    public void Reload()
    {
        Interlocked.Increment(ref _reloads);
        Clear();
    }

    /// <summary>
    /// Keeps a page's verified plan, or its failure when it has none, unless the XAML was reloaded since the verification
    /// started (<paramref name="reloads"/>): then whichever it kept is taken back, as the reload drops what it finds.
    /// </summary>
    public void Verified(string route, string theme, string culture, int reloads, CachedPage? page, string? failure)
    {
        var key = (route, theme, culture);
        if (page is not null)
        {
            ImmutableInterlocked.AddOrUpdate(ref _pages, key, page, (_, _) => page);
        }
        else
        {
            ImmutableInterlocked.AddOrUpdate(ref _unplanned, key, new UnkeptPlan(failure), (_, _) => new UnkeptPlan(failure));
        }

        if (Reloads == reloads)
        {
            return;
        }

        ImmutableInterlocked.Update(ref _pages, pages => page is not null && pages.TryGetValue(key, out var kept) && ReferenceEquals(kept, page) ? pages.Remove(key) : pages);
        ImmutableInterlocked.Update(ref _unplanned, unplanned => page is null && unplanned.TryGetValue(key, out var kept) && kept.Failure == failure ? unplanned.Remove(key) : unplanned);
    }

    public void Clear()
    {
        ImmutableInterlocked.Update(ref _pages, pages => pages.Clear());
        ImmutableInterlocked.Update(ref _unplanned, unplanned => unplanned.Clear());
        ImmutableInterlocked.Update(ref _checked, known => known.Clear());
    }
}

public sealed record CachedPage(CompiledPage Page, DocumentParts Parts);

/// <summary>Why a page's compile kept no plan, where in the XAML when it knew, and the other failures it met.</summary>
public sealed record UnkeptPlan(string? Failure, SourcePosition? At = null)
{
    /// <summary>Every failure the compile met, the first one included.</summary>
    public ImmutableArray<PlanFailure> Failures { get; init; } = [];

    /// <summary>What the compiled page says of its failure.</summary>
    public static UnkeptPlan Of(CompiledPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        return new UnkeptPlan(page.Failure, page.FailureAt) { Failures = page.Failures };
    }
}
