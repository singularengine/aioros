using System.Collections.Immutable;
using Aioros.Pages;
using Aioros.Runtime.Functions;
using Aioros.Runtime.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Documents;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Themes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Aioros.Targets.Ssr.Pages;

/// <summary>
/// Answers a post once it is read and allowed: binds and runs it through the page's plan or the engine, then answers
/// what it changed, the page, its refreshed views' regions, a redirect or a conflict.
/// </summary>
internal sealed class PostAnswers(PageHandler handler, IPageEngine engine, PlanCache cache, SsrOptions options, IFieldResolver? fields, PageAnswerWriter writer)
{

    /// <summary>
    /// Answers the post on <paramref name="held"/>, a live connection's models, or on models loaded for it, and returns the
    /// models as the answer left them, after the loaders it ran again. The snapshot of the page's view-model graph the
    /// post carries is restored into loaded models first, and a post whose snapshot this server did not seal for the page
    /// is stale (SSR-502). Held models navigate with the navigator of the scope
    /// they come from, <paramref name="scope"/>, opened on the post's page first so an earlier post's navigation is not
    /// followed again (SSR-290).
    /// </summary>
    public async Task<LoadedPage> AnswerAsync(HttpContext http, PageDefinition page, PostedValues posted, ImmutableDictionary<string, string> values, LoadedPage? held = null, IServiceProvider? scope = null)
    {
        using var locals = LocalValues.Use();
        var chosen = Begin(http, ref values, out var post);
        using var ended = post;
        var theme = ThemeSwitch.Of(http);
        var own = held is null ? Own(http, values) : null;
        var modelsScope = (held is null ? own?.Services : scope) ?? http.RequestServices;
        if (held is not null)
        {
            PageLoader.Navigator(modelsScope)?.Open(PageModels.Request(http).Path);
        }

        var loaded = held ?? await LoadAsync(http, page, theme, own);
        chosen.Adopt();
        if (loaded.Outcome is { Stops: true } && await handler.AnsweredAsync(http, PageLoader.Answer(http.RequestServices, loaded), StatusCodes.Status303SeeOther))
        {
            return loaded;
        }

        var models = loaded.Models;
        using var kept = held is null ? Keep(http, page, models) : null;
        if (Restored(kept, values) is not { } restored || !await ReplayedAsync(kept, page, models, ReplayThread(page, values, posted.Files, theme, loaded), http.RequestAborted))
        {
            PageHandler.Stale(http, KeptStates.RefusalOf(kept));
            return loaded;
        }

        values = restored;

        var view = ViewRegions.Commanded(page, values);
        var changes = view is not null ? DataKeys.Begin() : null;
        var (status, entry, shows, ran, thread, answered) = await ApplyAsync(http, page, (models, loaded.Thread), values, posted.Files, theme, () => PageModels.RedirectTo(modelsScope, models) is not null);
        var restyled = answered != theme;
        theme = answered;
        await PostClock.SettledAsync();
        DataKeys.End();
        Adopt(http, chosen);
        (models, loaded) = Ran(models, loaded, ran);

        if (await NotRenderedAsync(http, page, (status, entry), models, loaded, theme, modelsScope) || entry is null)
        {
            return loaded;
        }

        if (shows || restyled)
        {
            await writer.WriteAsync(http, page, theme, entry, loaded, whole: true);
            return loaded;
        }

        return view is { } commanded
            ? await AnswerViewAsync(http, page, entry, loaded, theme, commanded, changes, thread)
            : await AnswerPageAsync(http, page, entry, loaded, theme, values, thread);
    }

    /// <summary>Follows the culture the post's view models choose (SSR-651), takes the window its lists are written in (<see cref="ListWindows"/>) out of its form, and starts the post's clock, ended once the post is answered.</summary>
    private static ChosenCulture Begin(HttpContext http, ref ImmutableDictionary<string, string> values, out IDisposable post)
    {
        values = ListWindows.Use(values);
        post = PostClock.Watch(http.RequestServices.GetService<TimeProvider>() ?? TimeProvider.System);
        return PageCultures.Follow();
    }

    /// <summary>Renders the rest of the post in the culture its view models chose, naming it in the answer's language (SSR-653), and in the window of its lists it asked for (<see cref="ListWindows"/>).</summary>
    private static void Adopt(HttpContext http, ChosenCulture chosen)
    {
        chosen.Adopt();
        LocalizedRequests.Chosen(http, chosen);
        ListWindows.Grow();
    }

    /// <summary>The kept state of the page for this post, bound to its path and its visitor (SSR-505), or nothing for a page whose models hold no graph.</summary>
    private KeptStates? Keep(HttpContext http, PageDefinition page, ImmutableArray<object?> models) =>
        page.Snapshot is null
            ? null
            : KeptStates.Begin(page, models, new KeptScope((http.Request.PathBase + http.Request.Path).ToUriComponent(), PostVisitors.Of(http), options.KeptStateLifetime, http.RequestServices.GetService<ILoggerFactory>()?.CreateLogger("Aioros.Pages.KeptState")) { MaxLength = options.KeptStateMaxLength });

    /// <summary>The post's form with its snapshot opened and left out, or nothing when it is refused (SSR-502).</summary>
    private static ImmutableDictionary<string, string>? Restored(KeptStates? kept, ImmutableDictionary<string, string> values) =>
        kept is null ? values : kept.Restore(values) ? values.Remove(KeptStates.Field) : null;

    /// <summary>
    /// Answers a post that did not render the page: one whose command asked for another page is redirected, a stale one
    /// is sent back to the page, and a refused one answers its status with the page. Returns whether it answered.
    /// </summary>
    private async Task<bool> NotRenderedAsync(HttpContext http, PageDefinition page, (PostStatus Status, CachedPage? Entry) answer, ImmutableArray<object?> models, LoadedPage loaded, string theme, IServiceProvider modelsScope)
    {
        var status = answer.Status;
        if (status == PostStatus.Rendered && PageModels.RedirectTo(modelsScope, models) is { } location)
        {
            PageRedirects.Redirect(http, StatusCodes.Status303SeeOther, location, PageLoader.Navigator(modelsScope)?.RequestedBack == true);
            return true;
        }

        if (status == PostStatus.Stale)
        {
            PageHandler.Stale(http, "it names a list item or a control's travelling state the page no longer holds where it wrote them");
            return true;
        }

        if (status == PostStatus.Rendered && answer.Entry is not null)
        {
            return false;
        }

        http.Response.StatusCode = status == PostStatus.Conflict ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest;
        await writer.WriteAsync(http, page, theme, await handler.EntryAsync(http, page, models, theme), loaded);
        return true;
    }

    /// <summary>
    /// The service scope of its own a post loads its models from when live prompts are on and it presses a button or
    /// answers a prompt, disposed once the response is written unless the engine keeps it with a live prompt's page; it
    /// names the post's visitor (<see cref="PostVisitors"/>) and is filled by the app's <see cref="SsrOptions.FillPostScope"/>.
    /// </summary>
    private PostScope? Own(HttpContext http, ImmutableDictionary<string, string> values)
    {
        if (!options.LivePrompts || !(values.ContainsKey(PlanForms.ButtonField) || values.ContainsKey(PlanForms.PromptField)))
        {
            return null;
        }

        var own = PostScope.Open(http.RequestServices.GetRequiredService<IServiceScopeFactory>(), PostVisitors.Of(http));
        http.Response.RegisterForDisposeAsync(own);
        options.FillPostScope?.Invoke(http, own.Services);
        return own;
    }

    /// <summary>
    /// Answers a post that ran no view's command: a page or layout command revalidates the page; a post that changed only
    /// the slot region its field or button sits in gets that region alone for the script; a changed selection in a view,
    /// which runs no command, gets that view's region alone; anything else gets the whole page.
    /// </summary>
    private async Task<LoadedPage> AnswerPageAsync(HttpContext http, PageDefinition page, CachedPage entry, LoadedPage loaded, string theme, ImmutableDictionary<string, string> values, IModelThread? thread)
    {
        if (ViewRegions.IsCommanded(values) && PageLoader.Revalidates(page, loaded.Models))
        {
            return await RevalidateAsync(http, page, entry, loaded, theme, thread);
        }

        var scripted = entry.Page.Reusable && http.Request.Headers[DocumentParts.NavigationHeader] == "1";
        using var rendered = scripted && entry.Page.Plan.HasSlotRegions ? await PageModels.ReadAsync(page, loaded, () => SlotAnswers.Render(http, entry, loaded), http.RequestAborted) : null;
        if (rendered is not null && http.Request.Headers[SlotAnswers.HashesHeader].ToString() is { Length: > 0 } known && await SlotAnswers.WriteAsync(http, rendered, values, known, loaded.Models))
        {
            Live.LiveStates.AnsweredWhole(http);
            return loaded;
        }

        if (scripted && ViewRegions.Changed(page, values) is { } region && await ViewRegions.WriteAsync(http, entry, loaded, page, [region]))
        {
            return loaded;
        }

        await writer.WriteAsync(http, page, theme, entry, loaded, rendered: rendered);
        return loaded;
    }

    private async Task<LoadedPage> RevalidateAsync(HttpContext http, PageDefinition page, CachedPage entry, LoadedPage loaded, string theme, IModelThread? thread)
    {
        var fresh = await OnModelThreadAsync(page, thread, () => PageLoader.RevalidateAsync(http.RequestServices, page, PageModels.Request(http), loaded, http.RequestAborted), http.RequestAborted);
        KeptStates.Current?.Carry(loaded.Models, fresh.Models);
        await ReplayedAsync(KeptStates.Current, page, fresh.Models, thread, http.RequestAborted);
        if (await handler.AnsweredAsync(http, PageLoader.Answer(http.RequestServices, fresh), StatusCodes.Status303SeeOther))
        {
            return fresh;
        }

        await writer.WriteAsync(http, page, theme, entry.Page.Reusable ? entry : await handler.EntryAsync(http, page, fresh.Models, theme), fresh);
        return fresh;
    }

    /// <summary>
    /// Answers a command in a view: its own view's loader and those whose read keys it invalidated run again (all of them
    /// after a function without key information), and the navigation script gets those views' regions alone (Turbo
    /// Frames and Turbo Streams, LiveView's diff per component), while a plain form post, or a command that reached the
    /// page's or a layout's keys, gets the whole page. A command in one item of a repeated view refreshes that item alone,
    /// its loader running with that item's key, unless what it changed reaches the view's own keys.
    /// </summary>
    private async Task<LoadedPage> AnswerViewAsync(HttpContext http, PageDefinition page, CachedPage entry, LoadedPage loaded, string theme, ViewTarget view, DataKeys? changes, IModelThread? thread)
    {
        var slots = PageKeys.Invalidated(page, view.Slot, loaded, changes);
        var item = view.Item is not null && !PageKeys.Reaches(loaded, view.Slot, changes) ? view.Item : null;
        var others = item is null ? slots : slots.Remove(view.Slot);
        var fresh = await OnModelThreadAsync(page, thread, () => RefreshAsync(http, page, loaded, view, item, others), http.RequestAborted);
        if (fresh.Outcome is { Stops: true } && await handler.AnsweredAsync(http, PageLoader.Answer(http.RequestServices, fresh), StatusCodes.Status303SeeOther))
        {
            return fresh;
        }

        var current = entry.Page.Reusable || fresh == loaded ? entry : await handler.EntryAsync(http, page, fresh.Models, theme);
        var regions = fresh == loaded || slots.IsDefaultOrEmpty ? [view] : ViewRegions.Of(page, fresh, others, item is null ? null : view);
        if (current.Page.Reusable && http.Request.Headers[DocumentParts.NavigationHeader] == "1" && !PageKeys.ReachesPage(page, others) && await ViewRegions.WriteAsync(http, current, fresh, page, regions))
        {
            return fresh;
        }

        await writer.WriteAsync(http, page, theme, current, fresh);
        return fresh;
    }

    private static async ValueTask<LoadedPage> RefreshAsync(HttpContext http, PageDefinition page, LoadedPage loaded, ViewTarget view, string? item, ImmutableArray<int> others)
    {
        if (!PageLoader.RevalidatesSlots(item is null ? others : [view.Slot], loaded.Models))
        {
            return loaded;
        }

        var request = PageModels.Request(http);
        var fresh = others.IsDefaultOrEmpty ? loaded : await PageLoader.RevalidateSlotsAsync(http.RequestServices, page, request, loaded, others, http.RequestAborted);
        KeptStates.Current?.Carry(loaded.Models, fresh.Models);
        KeptStates.Current?.Apply(fresh.Models);
        return item is null || fresh.Outcome is { Stops: true } ? fresh : await PageLoader.RevalidateItemAsync(http.RequestServices, page, request, fresh, view.Slot, item, http.RequestAborted);
    }

    /// <summary>
    /// Restores the post's snapshot (<see cref="KeptStates.Apply"/>) on <paramref name="thread"/>, the thread of whatever
    /// runs the post, where the hooks it runs may build Avalonia objects that answer only that thread: the engine's,
    /// Avalonia's, unless the cached plan may apply the post to models created on the request's thread (SSR-943); whether
    /// the models took it.
    /// </summary>
    private static async ValueTask<bool> ReplayedAsync(KeptStates? kept, PageDefinition page, ImmutableArray<object?> models, IModelThread? thread, CancellationToken cancellationToken) =>
        kept is not { Pending: true }
        || (thread is null ? kept.Apply(models) : await thread.LoadAsync(page, () => ValueTask.FromResult(kept.Apply(models)), cancellationToken));

    /// <summary>
    /// Runs a refresh of the post's models on the thread they belong to: the engine's once the engine loaded or ran them,
    /// since what the controls bound to them subscribed through belongs to Avalonia's one UI thread (SSR-600).
    /// </summary>
    private static ValueTask<LoadedPage> OnModelThreadAsync(PageDefinition page, IModelThread? thread, Func<ValueTask<LoadedPage>> refresh, CancellationToken cancellationToken) =>
        thread is null ? refresh() : PageModels.OnThreadAsync(thread, page, refresh, cancellationToken);

    /// <summary>Runs what reads or writes the post's models on the thread they were created on, the engine's for a page whose models use Avalonia (SSR-944), or on the caller's.</summary>
    private static ValueTask<T> OnThreadAsync<T>(PageDefinition page, IModelThread? thread, Func<ValueTask<T>> run, CancellationToken cancellationToken) =>
        thread is null ? run() : thread.LoadAsync(page, run, cancellationToken);

    /// <summary>
    /// Applies a post through the page's plan when it can, otherwise through the engine, which also answers every post
    /// from an open prompt (only the engine replays the steps that opened it) and, while Avalonia runs in the process
    /// (<see cref="IPageEngine.RunsCommands"/>), every post pressing a button whose command the generator did not find
    /// runs on any thread (<see cref="PageDefinition.AnywhereCommands"/>), so the command runs on Avalonia's thread. The
    /// engine writes nothing for a post whose command asked for another page (<paramref name="leaves"/>): it is redirected.
    /// </summary>
    private async ValueTask<(PostStatus Status, CachedPage? Entry, bool Shows, ImmutableArray<object?> Models, IModelThread? Thread, string Theme)> ApplyAsync(HttpContext http, PageDefinition page, (ImmutableArray<object?> Models, IModelThread? Thread) loaded, ImmutableDictionary<string, string> form, ImmutableArray<PostedFile> files, string theme, Func<bool> leaves)
    {
        var cancellationToken = http.RequestAborted;
        var models = loaded.Models;
        var (status, cached) = await OnThreadAsync(page, loaded.Thread, () => PlanAsync(http, page, models, form, files, theme), cancellationToken);
        if (status is { } done)
        {
            return (done, cached, false, default, loaded.Thread ?? handler.ModelThread(page, theme), theme);
        }

        var planned = await OnThreadAsync(page, loaded.Thread, () => ValueTask.FromResult(!HandlerForms.RunsCodeBehind(form) && cache.TryGet(page.Route, theme, out var entry) && entry.Page.Reusable && files.IsDefaultOrEmpty && Proven(page, entry, models) && Describes(http, page, entry.Page.Plan, models, form) ? entry : null), cancellationToken);
        var outcome = await engine.PostAsync(page, models, form, files, theme, planAnswers: planned is not null, leaves, cancellationToken);
        CopiedTexts.Hand(http, outcome.Copied);
        var ran = outcome.Models.IsDefault ? models : outcome.Models;
        theme = outcome.Theme is { } chosen ? ThemeSwitch.Choose(http, chosen) : theme;
        if (planned is not null && outcome.Page is null && fields is not null && !leaves() && !await OnThreadAsync(page, loaded.Thread, () => ValueTask.FromResult(PlanForms.BindLocals(planned.Page.Plan, ran, form, fields)), cancellationToken))
        {
            var answered = await engine.AnswerAsync(page, ran, theme, cancellationToken);
            return (outcome.Status, new CachedPage(answered, DocumentParts.For(WithPlanCss(answered, page, theme), options, page.Live)), outcome.Shows, outcome.Models, handler.Engine, theme);
        }

        return (outcome.Status, Answered(page, theme, outcome, planned), outcome.Shows, outcome.Models, handler.Engine, theme);
    }

    /// <summary>
    /// The post bound and run through the page's cached plan, or nothing, the reason the engine answers it recorded
    /// (<see cref="PlanMisses"/>).
    /// </summary>
    private async ValueTask<(PostStatus? Status, CachedPage? Cached)> PlanAsync(HttpContext http, PageDefinition page, ImmutableArray<object?> models, ImmutableDictionary<string, string> form, ImmutableArray<PostedFile> files, string theme)
    {
        var engineThread = engine.RunsCommands && form.ContainsKey(PlanForms.ButtonField);
        OffPlanLog.Posted(http, form);
        if (Declined(page, form, files) is { } declined)
        {
            PlanMisses.Record(http, page, "post", declined);
            return (null, null);
        }

        if (!cache.TryGet(page.Route, theme, out var cached))
        {
            PlanMisses.Record(http, page, "post", PlanMisses.NoPlan);
            return (null, null);
        }

        if (!Proven(page, cached, models))
        {
            PlanMisses.Record(http, page, "post", PlanMisses.UnprovenLocals);
            return (null, null);
        }

        string? unproven = null;
        var (status, missed) = await PlannedPostAsync(http, page, cached, models, form, engineThread
            ? command =>
            {
                unproven = EngineCommand(page, cached.Page, command.Path);
                return unproven is null;
            }
            : static _ => true);
        if (status is null && !missed)
        {
            var (reason, detail) = unproven is not null ? (unproven, null) : Refused(cached.Page.Plan, models, form);
            PlanMisses.Record(http, page, "post", reason, detail);
        }

        return (status, cached);
    }

    /// <summary>
    /// Why a pressed command runs on the engine, or nothing when the plan runs it: one the generator did not prove runs
    /// on any thread, and any command on a page that can show notices, whose cards a control may show from what the
    /// command changed and only the engine writes (SSR-516).
    /// </summary>
    private static string? EngineCommand(PageDefinition page, CompiledPage compiled, string? path) =>
        path is null || !page.AnywhereCommands.Contains(path) ? PlanMisses.CommandNotProven
        : compiled.Notices ? PlanMisses.Notices
        : null;

    /// <summary>
    /// The thread that runs the post, where its snapshot is restored: the one its models were created on when the
    /// page's cached plan may bind and run it (<see cref="PlanAsync"/>), otherwise the engine's.
    /// </summary>
    private IModelThread? ReplayThread(PageDefinition page, ImmutableDictionary<string, string> form, ImmutableArray<PostedFile> files, string theme, LoadedPage loaded) =>
        Declined(page, form, files) is null && cache.TryGet(page.Route, theme, out var cached) && Proven(page, cached, loaded.Models) ? loaded.Thread : handler.Engine;

    /// <summary>
    /// Why the plan may not answer the post at all, or nothing when it may: not carrying a file (SSR-474), not from an open
    /// prompt, or on a field left to the engine. A pressed command is the plan's when the generator proved it runs on any
    /// thread, whether or not the page's models use Avalonia (SSR-265).
    /// </summary>
    private string? Declined(PageDefinition page, ImmutableDictionary<string, string> form, ImmutableArray<PostedFile> files) =>
        fields is null ? PlanMisses.NoFields
        : !files.IsDefaultOrEmpty ? PlanMisses.FilePost
        : form.ContainsKey(PlanForms.PromptField) ? PlanMisses.Prompt
        : HandlerForms.RunsCodeBehind(form) ? PlanMisses.CodeBehind
        : LeftToEngine(page, form) ? PlanMisses.LeftToEngine
        : null;

    /// <summary>Why the plan left a post it holds to the engine, from its refusal (<see cref="PlanForms.Refusal"/>), which names the fields.</summary>
    private (string Reason, string? Detail) Refused(RenderPlan plan, ImmutableArray<object?> models, ImmutableDictionary<string, string> form)
    {
        try
        {
            return PlanForms.Refusal(plan, models, form, fields!) switch
            {
                null => (PlanMisses.Declined, null),
                var refusal when refusal.StartsWith("travelling", StringComparison.Ordinal) => (PlanMisses.UnrestoredState, refusal),
                var refusal when refusal.StartsWith("fields it holds", StringComparison.Ordinal) => (PlanMisses.UndescribedField, refusal),
                var refusal when refusal.StartsWith("fields it cannot", StringComparison.Ordinal) => (PlanMisses.UnboundField, refusal),
                var refusal when refusal.StartsWith("a button it holds", StringComparison.Ordinal) => (PlanMisses.UndescribedButton, refusal),
                var refusal => (PlanMisses.EngineShownField, refusal),
            };
        }
        catch (PlanMissException miss)
        {
            return (PlanMisses.PlanMiss, miss.Message);
        }
    }

    private CachedPage? Answered(PageDefinition page, string theme, PostOutcome outcome, CachedPage? planned) =>
        outcome.Page is { } compiled ? new CachedPage(compiled, DocumentParts.For(WithPlanCss(compiled, page, theme), options, page.Live)) : outcome.Status == PostStatus.Rendered ? planned : null;

    /// <summary>The models the engine ran the post on, with the page loaded for them: a live prompt's own, otherwise the post's.</summary>
    private static (ImmutableArray<object?> Models, LoadedPage Loaded) Ran(ImmutableArray<object?> models, LoadedPage loaded, ImmutableArray<object?> ran) =>
        ran.IsDefault ? (models, loaded) : (ran, loaded with { Models = ran });

    private ValueTask<LoadedPage> LoadAsync(HttpContext http, PageDefinition page, string theme, PostScope? own) =>
        handler.LoadPostAsync(own?.Services ?? http.RequestServices, page, PageModels.Request(http), theme, http.RequestAborted);

    /// <summary>
    /// Whether the page's verification proved every local input of the plan the guarantee does not cover
    /// (<see cref="PlanCache.Prove"/>): until it did, the engine answers the page's posts with its own render.
    /// </summary>
    private bool Proven(PageDefinition page, CachedPage cached, ImmutableArray<object?> models) =>
        !cached.Page.Plan.HasUnguaranteedLocals || PlanForms.Unguaranteed(cached.Page.Plan, models).All(cache.ProvenFields(page.Route).Contains);

    /// <summary>Whether the plan holds every travelling state the post carries for these models; not when it cannot write them.</summary>
    private static bool Describes(HttpContext http, PageDefinition page, RenderPlan plan, ImmutableArray<object?> models, ImmutableDictionary<string, string> form)
    {
        try
        {
            return PlanForms.DescribesStates(plan, models, form);
        }
        catch (PlanMissException miss)
        {
            PlanMisses.Record(http, page, "post", miss);
            return false;
        }
    }

    /// <summary>Whether the post changes a field whose plan answers otherwise than the engine (<see cref="PlanCache.LeaveToEngine"/>): named as the changed field, or pressed.</summary>
    private bool LeftToEngine(PageDefinition page, ImmutableDictionary<string, string> form) =>
        cache.EngineFields(page.Route) is { IsEmpty: false } left
        && ((form.TryGetValue(PlanForms.ChangeField, out var changed) && left.Contains("f" + changed)) || (form.TryGetValue(PlanForms.ButtonField, out var pressed) && left.Contains("_btn:" + pressed)));

    /// <summary>
    /// The engine's render with the CSS of the page's cached plan before its own rules the plan's does not hold: the engine writes the rules of what it
    /// rendered only, the browser takes an answer's stylesheet in place of the page's, and the plan keeps updating the
    /// page afterwards (slot answers, live updates) with classes whose rules only its CSS holds.
    /// </summary>
    private CompiledPage WithPlanCss(CompiledPage compiled, PageDefinition page, string theme) =>
        cache.TryGet(page.Route, theme, out var planned) && planned.Page.Reusable && !string.Equals(planned.Page.Css, compiled.Css, StringComparison.Ordinal)
            ? compiled with { Css = Documents.StyleRules.Join(planned.Page.Css, compiled.Css) }
            : compiled;

    /// <summary>A post bound and run through the cached plan's fields, or nothing when the plan does not describe them or cannot write these models (missed, recorded).</summary>
    private async ValueTask<(PostStatus? Status, bool Missed)> PlannedPostAsync(HttpContext http, PageDefinition page, CachedPage cached, ImmutableArray<object?> models, ImmutableDictionary<string, string> form, Func<SlotSpec, bool> runs)
    {
        try
        {
            return (await PlanForms.ApplyAsync(cached.Page.Plan, models, form, fields!, runs), false);
        }
        catch (PlanMissException miss)
        {
            PlanMisses.Record(http, page, "post", miss);
            return (null, true);
        }
    }
}
