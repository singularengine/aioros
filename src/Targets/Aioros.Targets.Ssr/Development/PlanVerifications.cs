using System.Collections.Immutable;
using System.Globalization;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Pages;

namespace Aioros.Targets.Ssr.Development;

/// <summary>
/// Verifies the plans of pages answered without one, after a XAML reload in development: one verification at a time per
/// page, theme and culture, the latest request verified once more when others came while it ran, and a plan compiled
/// before a later reload never kept.
/// </summary>
public sealed class PlanVerifications(IPageEngine engine, PlanCache cache, SsrOptions options)
{
    private ImmutableDictionary<(string Route, string Theme, string Culture), Pending> _pending = ImmutableDictionary<(string Route, string Theme, string Culture), Pending>.Empty;

    /// <summary>Verifies the page's plan for these models after the current request, unless one is being verified, which then verifies once more.</summary>
    public void Verify(PageDefinition page, ImmutableArray<object?> models, string theme)
    {
        ArgumentNullException.ThrowIfNull(page);
        var key = (page.Route, theme, PageCultures.Key);
        var request = new Pending(cache.Reloads, page, models, CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture, new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
        if (!ReferenceEquals(ImmutableInterlocked.AddOrUpdate(ref _pending, key, request, (_, running) => request with { Settled = running.Settled }), request))
        {
            return;
        }

        using (ExecutionContext.SuppressFlow())
        {
            _ = Task.Run(() => RunAsync(key, request));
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
            var compiled = await engine.RenderAsync(pending.Page, pending.Models, key.Theme, CancellationToken.None);
            entry = cache.Document(compiled, options, pending.Page.Live, pending.Page.Sources);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            cache.Verified(key.Route, key.Theme, key.Culture, pending.Reloads, null, error.Message);
            return;
        }

        cache.Verified(key.Route, key.Theme, key.Culture, pending.Reloads, entry.Page.Reusable ? entry : null, entry.Page.Failure);
    }

    private sealed record Pending(int Reloads, PageDefinition Page, ImmutableArray<object?> Models, CultureInfo Culture, CultureInfo UiCulture, TaskCompletionSource Settled);
}
