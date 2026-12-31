using System.Collections.Immutable;
using Aioros.Pages;
using Aioros.Runtime.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Live;
using Aioros.Targets.Ssr.Themes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Ssr.Pages;

/// <summary>
/// Answers the warm-up the script asks for as a button is pressed (pointer down) or hovered, before it is clicked: the
/// pressed command, when the generator proved it only changes the view (<see cref="PageDefinition.ViewCommands"/>), runs
/// on a copy of the visitor's models (loaded again and given what the post's snapshot or the live connection's models
/// hold), and the answer is what it changes in the page's dynamics (<see cref="DynamicsPatch"/>). The script shows it on
/// the frame after the click and posts the click as before, whose answer confirms it or replaces it; nothing the visitor
/// sees or keeps is changed by the warm-up, as Next.js and Turbo prefetch only what a GET would answer. Anything else is
/// answered <c>204</c>, and the post alone shows it. Each visitor (the signed-in user, the browser's visitor cookie, or
/// else its address) runs one warm-up at a time and starts a bounded number each second (<see cref="WarmUpGate"/>); one
/// over the bound is answered <c>429</c>, and one a newer warm-up cancels, <c>204</c>.
/// </summary>
internal sealed class InstantAnswers(PageHandler handler, PlanCache cache, SsrOptions options, IFieldResolver? fields)
{
    /// <summary>The header naming a post as a warm-up.</summary>
    public const string Header = "X-Aioros-Instant";

    private readonly WarmUpGate _gate = new();

    /// <summary>Which buttons of a template the script warms up: those whose commands the template's pages list as view-only; none when they list none.</summary>
    public static Func<SlotSpec, bool>? Buttons(IEnumerable<string> routes, IReadOnlyDictionary<string, ImmutableArray<string>>? instant)
    {
        var commands = instant is null ? [] : routes.Where(instant.ContainsKey).SelectMany(route => instant[route]).ToHashSet(StringComparer.Ordinal);
        return commands.Count == 0 ? null : field => field.Path is { } path && commands.Contains(path);
    }

    public async Task AnswerAsync(HttpContext http, PageDefinition page, ImmutableDictionary<string, string> values)
    {
        http.Response.Headers.CacheControl = "no-store";
        var theme = ThemeSwitch.Of(http);
        if (page.ViewCommands.IsEmpty || page.ModelsUseAvalonia || fields is null
            || !values.TryGetValue(PlanForms.ButtonField, out var pressed) || pressed.Length == 0
            || !cache.TryGet(page.Route, theme, out var entry) || !entry.Page.Reusable || http.Request.Headers[PageHandler.PlanHeader] != entry.Parts.Fingerprint)
        {
            http.Response.StatusCode = StatusCodes.Status204NoContent;
            return;
        }

        using var lease = _gate.Enter(Visitor(http), http.RequestServices.GetService<TimeProvider>() ?? TimeProvider.System);
        if (lease is null)
        {
            http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            return;
        }

        using var running = CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted, lease.Token);
        try
        {
            await WriteAsync(http, page, values, theme, entry, pressed, running.Token);
        }
        catch (OperationCanceledException) when (lease.Token.IsCancellationRequested && !http.RequestAborted.IsCancellationRequested)
        {
            http.Response.StatusCode = StatusCodes.Status204NoContent;
        }
    }

    private async Task WriteAsync(HttpContext http, PageDefinition page, ImmutableDictionary<string, string> values, string theme, CachedPage entry, string pressed, CancellationToken cancellationToken)
    {
        using var locals = LocalValues.Use();
        values = ListWindows.Use(values);
        var copy = await CopyAsync(http, page, values, theme, cancellationToken);
        using var kept = copy.Kept;
        using var patch = copy.Models.IsDefault || cancellationToken.IsCancellationRequested ? null : await PatchAsync(http, page, entry, copy.Models, pressed);
        if (patch is null || cancellationToken.IsCancellationRequested)
        {
            http.Response.StatusCode = StatusCodes.Status204NoContent;
            return;
        }

        http.Response.ContentType = "application/json";
        http.Response.ContentLength = patch.WrittenSpan.Length;
        await http.Response.BodyWriter.WriteAsync(patch.WrittenMemory, CancellationToken.None);
    }

    /// <summary>
    /// The visitor's models copied for the warm-up: loaded again, then given what the live connection's models hold (read
    /// on the connection, which they are not taken from) or what the post's sealed snapshot holds; none when the page
    /// stopped or the state could not be taken.
    /// </summary>
    private async Task<(ImmutableArray<object?> Models, KeptStates? Kept)> CopyAsync(HttpContext http, PageDefinition page, ImmutableDictionary<string, string> values, string theme, CancellationToken cancellationToken)
    {
        var request = PageModels.Request(http);
        var loaded = await handler.LoadPostAsync(http.RequestServices, page, request, theme, cancellationToken);
        if (loaded.Outcome is { Stops: true })
        {
            return (default, null);
        }

        var models = loaded.Models;
        if (handler.Live.Of(http, page) is { } connection)
        {
            var path = (http.Request.PathBase + http.Request.Path).ToUriComponent();
            var carried = KeptStates.Follow(page, models, path);
            if (carried is null || !await connection.ReadAsync(held =>
                {
                    carried.Carry(held.Models, models);
                    return Task.CompletedTask;
                }) || !carried.Apply(models))
            {
                carried?.Dispose();
                return (default, null);
            }

            return (models, carried);
        }

        var kept = KeptStates.Begin(page, models, new KeptScope((http.Request.PathBase + http.Request.Path).ToUriComponent(), PostVisitors.Of(http), options.KeptStateLifetime) { MaxLength = options.KeptStateMaxLength });
        if (kept is not null && (!kept.Restore(values) || !kept.Apply(models)))
        {
            kept.Dispose();
            return (default, null);
        }

        return (models, kept);
    }

    private static string Visitor(HttpContext http) => PostVisitors.Known(http) ?? "address:" + http.Connection.RemoteIpAddress;

    /// <summary>What running the pressed command changes in the copy's dynamics, with the rule sets the browser does not hold; nothing when it did not run.</summary>
    private async Task<PooledBuffer?> PatchAsync(HttpContext http, PageDefinition page, CachedPage entry, ImmutableArray<object?> models, string pressed)
    {
        var path = http.Request.Path.Value + http.Request.QueryString.Value;
        var plan = entry.Page.Plan;
        try
        {
            using var before = new PooledBuffer();
            plan.WriteDynamics(before, models, path, new PageStyles());
            if (!await AheadPresses.RunAsync(plan, models, pressed, fields!, command => command.Path is { } named && page.ViewCommands.Contains(named)))
            {
                return null;
            }

            ListWindows.Grow();
            using var after = new PooledBuffer();
            var styles = new PageStyles();
            plan.WriteDynamics(after, models, path, styles);
            using var keyed = new PooledBuffer();
            var held = KeyedStyles.Held(http);
            var fresh = KeyedStyles.Write(keyed, styles, held.Contains);
            return DynamicsPatch.Write(before.WrittenSpan, after.WrittenSpan, fresh ? keyed.WrittenSpan : default);
        }
        catch (PlanMissException miss)
        {
            PlanMisses.Record(http, page, "instant", miss);
            return null;
        }
    }
}
