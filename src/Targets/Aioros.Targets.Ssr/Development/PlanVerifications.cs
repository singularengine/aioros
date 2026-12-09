using System.Collections.Immutable;
using System.Globalization;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Pages;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Ssr.Development;

/// <summary>
/// Verifies the plans of pages answered without one, after a XAML reload in development: one verification at a time per
/// page, theme and culture, the latest request verified once more when others came while it ran, and a plan compiled
/// before a later reload never kept. A verification loads the page's models in a scope of its own from the request's
/// snapshot (<see cref="PageRequest"/>), as the handler loads a request's (<see cref="PageHandler.LoadAsync(IServiceProvider, PageDefinition, PageRequest, string, CancellationToken)"/>),
/// since the request's models may read services its scope disposed when it ended.
/// </summary>
public sealed class PlanVerifications(PageHandler handler, IPageEngine engine, PlanCache cache, SsrOptions options)
{
    private ImmutableDictionary<(string Route, string Theme, string Culture), Pending> _pending = ImmutableDictionary<(string Route, string Theme, string Culture), Pending>.Empty;

    /// <summary>Verifies the page's plan for this request after it, unless one is being verified, which then verifies once more for the latest request.</summary>
    public void Verify(PageDefinition page, PageRequest request, IServiceScopeFactory scopes, string theme)
    {
        ArgumentNullException.ThrowIfNull(page);
        var key = (page.Route, theme, PageCultures.Key);
        var pending = new Pending(cache.Reloads, page, request, scopes, CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture, new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
        if (!ReferenceEquals(ImmutableInterlocked.AddOrUpdate(ref _pending, key, pending, (_, running) => pending with { Settled = running.Settled }), pending))
        {
            return;
        }

        using (ExecutionContext.SuppressFlow())
        {
            _ = Task.Run(() => RunAsync(key, pending));
        }
    }

    /// <summary>Completes once no verification of the page in the theme and the current culture is pending.</summary>
    public Task SettledAsync(string route, string theme) =>
        _pending.TryGetValue((route, theme, PageCultures.Key), out var pending) ? pending.Settled.Task : Task.CompletedTask;

    private async Task RunAsync((string Route, string Theme, string Culture) key, Pending first)
    {
        for (var pending = first; pending is not null; pending = Next(key, pending))
        {
            await VerifyAsync(key, pending);
        }

        first.Settled.TrySetResult();
    }

    private Pending? Next((string Route, string Theme, string Culture) key, Pending done)
    {
        Pending? next = null;
        ImmutableInterlocked.Update(ref _pending, pending =>
        {
            next = ReferenceEquals(pending[key], done) ? null : pending[key];
            return next is null ? pending.Remove(key) : pending;
        });
        return next;
    }

    private async Task VerifyAsync((string Route, string Theme, string Culture) key, Pending pending)
    {
        if (cache.Reloads != pending.Reloads)
        {
            return;
        }

        if (key.Culture.Length > 0)
        {
            PageCultures.Use(pending.Culture, pending.UiCulture);
        }

        CachedPage entry;
        try
        {
            await using var scope = pending.Scopes.CreateAsyncScope();
            var loaded = await handler.LoadAsync(scope.ServiceProvider, pending.Page, pending.Request, key.Theme, CancellationToken.None);
            var answer = Aioros.Runtime.Pages.PageLoader.Answer(scope.ServiceProvider, loaded);
            if (answer.NotFound || answer.RedirectTo is not null)
            {
                return;
            }

            var compiled = await engine.RenderAsync(pending.Page, loaded.Models, key.Theme, CancellationToken.None);
            entry = cache.Document(compiled, options, pending.Page.Live, pending.Page.Sources);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            cache.Verified(key.Route, key.Theme, key.Culture, pending.Reloads, null, error.Message);
            return;
        }

        cache.Verified(key.Route, key.Theme, key.Culture, pending.Reloads, entry.Page.Reusable ? entry : null, entry.Page.Failure);
    }

    private sealed record Pending(int Reloads, PageDefinition Page, PageRequest Request, IServiceScopeFactory Scopes, CultureInfo Culture, CultureInfo UiCulture, TaskCompletionSource Settled);
}
