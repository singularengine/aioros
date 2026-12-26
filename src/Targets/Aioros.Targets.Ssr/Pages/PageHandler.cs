using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Aioros.Targets.Ssr.Themes;
using System.Collections.Immutable;
using Aioros.Pages;
using Aioros.Runtime.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Documents;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Live;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Aioros.Targets.Ssr.Pages;

public sealed class PageHandler
{
    private readonly IPageEngine _engine;
    private readonly PlanCache _cache;
    private readonly SsrOptions _options;
    private readonly IFieldResolver? _fields;
    private readonly CrossSite.CrossOriginProtection _protection;
    private readonly PageAnswerWriter _writer;
    private readonly PostAnswers _posts;

    /// <summary>The options the handler answers with.</summary>
    internal SsrOptions Options => _options;

    private static readonly Action<ILogger, string, string, Exception?> Refused =
        LoggerMessage.Define<string, string>(LogLevel.Information, new EventId(1, "StalePost"), "A post to {Path} is stale and sent back to its page: {Reason}");

    public PageHandler(IPageEngine engine, PlanCache cache, SsrOptions options, IFieldResolver? fields = null, CrossSite.CrossOriginProtection? protection = null, Caching.PageCache? pages = null)
    {
        _engine = engine;
        _cache = cache;
        _options = options;
        _fields = fields;
        _protection = protection ?? CrossSite.CrossOriginProtection.Default;
        Pages = pages;
        _writer = new PageAnswerWriter(this, options);
        _posts = new PostAnswers(this, engine, cache, options, fields, _writer);
        Verifications = new Development.PlanVerifications(this, engine, cache, options);
    }

    /// <summary>The plans being verified after the page was answered without one, in development after a XAML reload.</summary>
    public Development.PlanVerifications Verifications { get; }

    /// <summary>The pages' plans, and the fields whose posts the engine answers.</summary>
    public PlanCache Plans => _cache;

    /// <summary>The page cache, when the app keeps pages that do not depend on the user.</summary>
    public Caching.PageCache? Pages { get; }

    /// <summary>
    /// Answers a page: from the page cache when its loaders declared it the same for every visitor and a current answer is
    /// kept (<c>304</c> when the request already holds it), otherwise from its loaders and plan, keeping the answer when it
    /// may be kept. Every answer carries its tag and the <c>Cache-Control</c> of its kind.
    /// </summary>
    public async Task GetAsync(HttpContext http, PageDefinition page)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(page);
        await LoggedAsync(http, page, AnswerGetAsync);
    }

    private static async Task LoggedAsync(HttpContext http, PageDefinition page, Func<HttpContext, PageDefinition, Task> answer)
    {
        if (http.RequestServices.GetService<OffPlanLog>() is not { } log)
        {
            await answer(http, page);
            return;
        }

        var started = log.Start();
        var failed = true;
        try
        {
            await answer(http, page);
            failed = false;
        }
        finally
        {
            log.Answered(http, page, started, failed);
        }
    }

    private async Task AnswerGetAsync(HttpContext http, PageDefinition page)
    {
        http.RequestServices.GetService<DraftScopes>()?.Apply(http);
        var theme = ThemeSwitch.Of(http);
        var lifetime = Caching.PageCache.Lifetime(page);
        var freshness = new AnswerFreshness(lifetime is null ? Caching.PageKind.Private : Caching.PageKind.Public);
        if (lifetime is { } kept && Pages is { Keeps: true } cachedPages && !_options.Antiforgery && !Designs(http))
        {
            var key = Caching.PageCache.KeyOf(http.Request, theme);
            if (await cachedPages.TryAnswerAsync(http, key, _cache.TryGet(page.Route, theme, out var plan) ? plan : null))
            {
                return;
            }

            freshness = freshness with { Store = new Caching.PageStore(key, cachedPages.Versions.Clock, kept) };
        }

        if (Prefetches(http, page, theme))
        {
            http.Response.StatusCode = StatusCodes.Status204NoContent;
            http.Response.Headers.CacheControl = "no-store";
            return;
        }

        if (await Development.DesignRequests.PageAsync(http, page, _options) is not { } designed)
        {
            return;
        }

        page = designed;
        if (page.Live)
        {
            LiveStamps.Note(http);
        }

        var chosen = PageCultures.Follow();
        var loaded = await LoadAsync(http, page, theme);
        chosen.Adopt();
        if (await AnsweredAsync(http, PageLoader.Answer(http.RequestServices, loaded), StatusCodes.Status302Found))
        {
            return;
        }

        var entry = await EntryAsync(http, page, loaded.Models, theme);
        await _writer.WriteAsync(http, page, theme, entry, loaded, freshness);
    }

    /// <summary>
    /// Whether the request is the script's prefetch of a page without a plan, which only the engine could answer: it is
    /// left to the click, so pointing at links never queues engine renders ahead of it, as Next.js prefetches a dynamic
    /// route only down to its loading boundary.
    /// </summary>
    private bool Prefetches(HttpContext http, PageDefinition page, string theme) =>
        http.Request.Headers[PrefetchHeader] == "1" && !_cache.TryGet(page.Route, theme, out _);

    internal async ValueTask<bool> AnsweredAsync(HttpContext http, PageAnswer answer, int redirect)
    {
        if (answer.NotFound)
        {
            await NotFoundAsync(http);
            return true;
        }

        if (answer.RedirectTo is { } location)
        {
            PageRedirects.Redirect(http, redirect, location);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Answers the route of a page that leaves out the web with a stand-in, never a 404 (Expo Router's universal fallback):
    /// the app's <c>Pages/NativeOnly.axaml</c> with its own models under the page's title when its rules admit the user, or
    /// the built-in one. The page's loaders do not run, and the answer is never kept as the route's content.
    /// </summary>
    public async Task NativeOnlyAsync(HttpContext http, PageDefinition page)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (_options.NativeOnly is not { } standIn || !await Access.AccessRules.AdmitsAsync(http, standIn))
        {
            var heads = await PageModels.LoadAsync(http, NativeOnlyStandIn.Heads(page));
            await NativeOnlyStandIn.WriteAsync(http, PageLoader.Title(heads), PageLoader.Metadata(heads), _options);
            return;
        }

        var shown = standIn with { Head = page.Head ?? standIn.Head };
        var theme = ThemeSwitch.Of(http);
        var loaded = await LoadAsync(http, shown, theme);
        if (await AnsweredAsync(http, PageLoader.Answer(http.RequestServices, loaded), StatusCodes.Status302Found))
        {
            return;
        }

        var entry = await EntryAsync(shown, loaded.Models, theme, http.RequestAborted);
        await _writer.WriteAsync(http, shown, theme, entry, loaded);
    }

    public Task NotFoundAsync(HttpContext http) => SpecialAsync(http, StatusCodes.Status404NotFound, _options.NotFound);

    public Task ErrorAsync(HttpContext http) => SpecialAsync(http, StatusCodes.Status500InternalServerError, _options.Error);

    private async Task SpecialAsync(HttpContext http, int status, PageDefinition? special)
    {
        http.Response.StatusCode = status;
        if (special is not { } page || !await Access.AccessRules.AdmitsAsync(http, page))
        {
            return;
        }

        var theme = ThemeSwitch.Of(http);
        var loaded = await LoadAsync(http, page, theme);
        var entry = await EntryAsync(page, loaded.Models, theme, http.RequestAborted);
        await _writer.WriteAsync(http, page, theme, entry, loaded);
    }

    public async Task PostAsync(HttpContext http, PageDefinition page)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(page);
        await LoggedAsync(http, page, AnswerPostAsync);
    }

    private async Task AnswerPostAsync(HttpContext http, PageDefinition page)
    {
        http.RequestServices.GetService<DraftScopes>()?.Apply(http);
        if (!_protection.Allows(http.Request, page.Route))
        {
            http.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        if (!http.Request.HasFormContentType)
        {
            http.Response.StatusCode = StatusCodes.Status415UnsupportedMediaType;
            return;
        }

        using var posted = await PostedValues.ReadAsync(http, _options.UploadLimit, http.RequestAborted);
        if (posted is null)
        {
            http.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            return;
        }

        if (_options.Antiforgery && http.RequestServices.GetService(typeof(IAntiforgery)) is IAntiforgery antiforgery && !await antiforgery.IsRequestValidAsync(http))
        {
            http.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        if (StateSeals.Open(posted.Values) is not { } opened)
        {
            Stale(http, "a travelling state it carries was not sealed by this server, or has expired");
            return;
        }

        if (Live.Of(http, page) is { } connection && await connection.PostAsync(async held =>
            {
                http.Response.Headers[LiveStates.KeptHeader] = connection.Pushes.ToString(CultureInfo.InvariantCulture);
                return (await _posts.AnswerAsync(http, page, posted, opened, held, connection.Services), LiveStates.Whole(http));
            }))
        {
            return;
        }

        await _posts.AnswerAsync(http, page, posted, opened);
    }

    /// <summary>
    /// Sends a stale post back to its page, a 409 naming the page for the script and a 303 to it for a plain form, and
    /// logs why at Information (category <c>Aioros.Pages.StalePosts</c>), as the visitor's page loads anew.
    /// </summary>
    internal static void Stale(HttpContext http, string reason)
    {
        if (http.RequestServices.GetService<ILoggerFactory>() is { } logs)
        {
            Refused(logs.CreateLogger("Aioros.Pages.StalePosts"), http.Request.Path.Value ?? "/", reason, null);
        }

        var written = http.Request.PathBase + http.Request.Path + http.Request.QueryString;
        var self = PageRedirects.IsLocal(written) ? written : "/";
        if (http.Request.Headers[DocumentParts.NavigationHeader] == "1")
        {
            http.Response.StatusCode = StatusCodes.Status409Conflict;
            http.Response.Headers[RedirectHeader] = self;
            return;
        }

        http.Response.StatusCode = StatusCodes.Status303SeeOther;
        http.Response.Headers.Location = self;
    }

    /// <summary>
    /// The page as the engine renders it for these models, kept out of the cache: what answers a request whose models the
    /// cached plan cannot write (<see cref="PlanMissException"/>), while the plan stays for the requests it can write.
    /// </summary>
    public async ValueTask<CachedPage> RenderedAsync(PageDefinition page, ImmutableArray<object?> models, string theme, CancellationToken cancellationToken)
    {
        var compiled = await _engine.AnswerAsync(page, models, theme, cancellationToken);
        return _cache.Document(compiled, _options, page.Live, page.Sources);
    }

    /// <summary>
    /// Loads the page's models where they are rendered: on the engine's thread when the engine renders the page (no plan
    /// is cached for the theme), so that the Avalonia objects a model builds belong to the thread that draws them, and on
    /// the request's thread when its plan renders it. A page whose models create Avalonia objects
    /// (<see cref="PageDefinition.ModelsUseAvalonia"/>) starts an engine that starts on demand first (<see cref="IEngineStart"/>):
    /// its objects need Avalonia's platform, and Avalonia's UI dispatcher must be the engine's before any other thread
    /// creates one.
    /// </summary>
    public ValueTask<LoadedPage> LoadAsync(IServiceProvider services, PageDefinition page, PageRequest request, string theme, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        return page.ModelsUseAvalonia && _engine is IEngineStart start
            ? StartedLoadAsync(start, services, page, request, theme, cancellationToken)
            : PageModels.LoadAsync(services, page, request, _cache.TryGet(page.Route, theme, out _) ? null : _engine, cancellationToken);
    }

    private async ValueTask<LoadedPage> StartedLoadAsync(IEngineStart start, IServiceProvider services, PageDefinition page, PageRequest request, string theme, CancellationToken cancellationToken)
    {
        await start.StartAsync(cancellationToken);
        return await PageModels.LoadAsync(services, page, request, _cache.TryGet(page.Route, theme, out _) ? null : _engine, cancellationToken);
    }

    /// <summary>
    /// Loads a post's models: on the engine's thread for a page whose models use Avalonia
    /// (<see cref="PageDefinition.ModelsUseAvalonia"/>), where the engine binds them for a post it runs and the plan binds
    /// and runs its own, since what their code creates as the post sets their members answers only the thread that made it
    /// (SSR-944); as any load otherwise.
    /// </summary>
    internal async ValueTask<LoadedPage> LoadPostAsync(IServiceProvider services, PageDefinition page, PageRequest request, string theme, CancellationToken cancellationToken)
    {
        if (!page.ModelsUseAvalonia || Engine is null)
        {
            return await LoadAsync(services, page, request, theme, cancellationToken);
        }

        if (_engine is IEngineStart start)
        {
            await start.StartAsync(cancellationToken);
        }

        return await PageModels.LoadAsync(services, page, request, _engine, cancellationToken);
    }

    internal ValueTask<LoadedPage> LoadAsync(HttpContext http, PageDefinition page, string theme) =>
        LoadAsync(http.RequestServices, page, PageModels.Request(http), theme, http.RequestAborted);

    /// <summary>
    /// The thread the engine renders the page's models on, where whatever changes them must run once the engine has bound
    /// them (Avalonia's weak events and bindings belong to its one UI thread); nothing when the page's plan renders it.
    /// </summary>
    internal IModelThread? ModelThread(PageDefinition page, string theme) =>
        _cache.TryGet(page.Route, theme, out _) ? null : Engine;

    /// <summary>The engine's model thread, whatever renders the page.</summary>
    internal IModelThread? Engine => _engine as IModelThread;

    /// <summary>The open live connections of the pages this handler answers.</summary>
    public LiveStates Live { get; } = new();

    /// <summary>Whether a post on the page in this theme is bound and run through its cached plan, never the engine.</summary>
    /// <summary>Whether a post pressing a button on the page runs through its plan: never while the engine owns commands (<see cref="IPageEngine.OwnsCommands"/>).</summary>
    public bool PostsThroughPlan(PageDefinition page, string theme, ImmutableArray<object?> models) =>
        _fields is not null && !_engine.OwnsCommands && _cache.TryGet(page.Route, theme, out var cached) && PlanForms.Binds(cached.Page.Plan, models, _fields);

    /// <summary>The page's cached plan in this theme, rendering nothing: none for a page the plan cannot write or not yet compiled.</summary>
    internal RenderPlan? CachedPlan(PageDefinition page, string theme) => _cache.TryGet(page.Route, theme, out var cached) && cached.Page.Reusable ? cached.Page.Plan : null;

    public string? CachedCss(PageDefinition page, string theme) => _cache.TryGet(page.Route, theme, out var cached) ? cached.Page.Css : null;

    /// <summary>
    /// Whether the request is a design request in development (<see cref="Development.DesignRequests"/>): the engine's design
    /// render answers it (<see cref="IPageEngine.DesignAsync"/>), never a kept plan or the page cache, and nothing is kept.
    /// </summary>
    private bool Designs(HttpContext http) => _options.Development && Development.DesignRequests.Of(http) is not null;

    /// <summary>
    /// The page as a request is answered: for a design request, by the engine's design render; in development after a XAML reload, answered by the engine without a plan, its
    /// plan verified afterwards from the request's snapshot (<see cref="Development.PlanVerifications"/>); otherwise
    /// <see cref="EntryAsync(PageDefinition, ImmutableArray{object}, string, CancellationToken)"/>.
    /// </summary>
    public async ValueTask<CachedPage> EntryAsync(HttpContext http, PageDefinition page, ImmutableArray<object?> models, string theme)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(page);
        if (Designs(http))
        {
            PlanMisses.Record(http, page, "page", PlanMisses.Design);
            return _cache.Document(await _engine.DesignAsync(page, models, theme, http.RequestAborted), _options, page.Live, page.Sources);
        }

        if (!_options.Development || _cache.Reloads == 0 || _cache.TryGet(page.Route, theme, out _) || _cache.Unplanned(page.Route, theme, out _))
        {
            if (!_cache.TryGet(page.Route, theme, out _))
            {
                PlanMisses.Record(http, page, "page", _cache.Unplanned(page.Route, theme, out var failure) ? PlanMisses.NoPlan : PlanMisses.NotPrecompiled, failure);
            }

            var (entry, unkept) = await CompiledEntryAsync(page, models, theme, http.RequestAborted);
            if (unkept)
            {
                PlanMisses.Unkept(http, page, entry.Page);
            }

            return entry;
        }

        PlanMisses.Record(http, page, "page", PlanMisses.Reloaded);

        var answered = _cache.Document(await _engine.AnswerAsync(page, models, theme, http.RequestAborted), _options, page.Live, page.Sources);
        Verifications.Verify(page, PageModels.Request(http), http.RequestServices.GetRequiredService<IServiceScopeFactory>(), theme);
        return answered;
    }

    public async ValueTask<CachedPage> EntryAsync(PageDefinition page, ImmutableArray<object?> models, string theme, CancellationToken cancellationToken) =>
        (await CompiledEntryAsync(page, models, theme, cancellationToken)).Entry;

    /// <summary>The page's entry, and whether this compile is the one that found it cannot keep a plan.</summary>
    private async ValueTask<(CachedPage Entry, bool Unkept)> CompiledEntryAsync(PageDefinition page, ImmutableArray<object?> models, string theme, CancellationToken cancellationToken)
    {
        if (_cache.TryGet(page.Route, theme, out var cached))
        {
            return (cached, false);
        }

        if (_cache.Unplanned(page.Route, theme, out var failure))
        {
            return (_cache.Document(await _engine.AnswerAsync(page, models, theme, cancellationToken) with { Failure = failure }, _options, page.Live, page.Sources), false);
        }

        var compiled = await _engine.RenderAsync(page, models, theme, cancellationToken);
        var entry = _cache.Document(compiled, _options, page.Live, page.Sources);
        if (compiled.Reusable)
        {
            _cache.Store(page.Route, theme, entry);
            return (entry, false);
        }

        return (entry, _cache.Unplan(page.Route, theme, compiled.Failure));
    }

    public const string PlanHeader = "X-Aioros-Plan";

    /// <summary>Marks the script's fetch of a page ahead of a click on its link, answered <c>204</c> when the page has no plan.</summary>
    public const string PrefetchHeader = "X-Aioros-Prefetch";

    public const string LayoutHeader = "X-Aioros-Layout";

    public const string PartialHeader = "X-Aioros-Partial";

    public const string RedirectHeader = "X-Aioros-Redirect";

    /// <summary>Marks an answer that holds one view's region alone, by its instance key.</summary>
    public const string ViewHeader = RemoteLoaderResults.ViewHeader;

    public const string TemplatePath = "/_aioros/plan/";

    /// <summary>
    /// Answers a plan's template, which never changes for its fingerprint, under the access rules of the pages it belongs to:
    /// to anyone when one of them is public, otherwise to a visitor one of them allows, kept in that browser alone.
    /// </summary>
    public static async Task TemplateAsync(HttpContext http, PlanCache cache, string fingerprint, IReadOnlyDictionary<string, ImmutableArray<PageAccess>> access)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentNullException.ThrowIfNull(access);
        var rules = cache.Routes(fingerprint).Where(access.ContainsKey).Select(route => access[route]).ToList();
        if (rules.Count == 0 || cache.Template(fingerprint) is not { } plan)
        {
            http.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        var shared = rules.Exists(rule => rule.IsEmpty);
        if (!shared && await RefusedAsync(http, rules) is { } refused)
        {
            http.Response.StatusCode = refused;
            return;
        }

        http.Response.ContentType = "application/json";
        http.Response.Headers.CacheControl = shared ? "public, max-age=31536000, immutable" : "private, max-age=31536000, immutable";
        PlanTemplate.Write(http.Response.BodyWriter, plan.Body);
        await http.Response.BodyWriter.FlushAsync(http.RequestAborted);
    }

    private static async Task<int?> RefusedAsync(HttpContext http, List<ImmutableArray<PageAccess>> rules)
    {
        int? refused = null;
        foreach (var rule in rules)
        {
            refused = await Access.AccessRules.RefusedAsync(http, rule);
            if (refused is null)
            {
                return null;
            }
        }

        return refused;
    }
}
