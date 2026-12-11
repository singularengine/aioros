using Aioros.Pages;
using Aioros.Runtime.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Runtime.Slots;
using Aioros.Targets.Ssr.Themes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Aioros.Targets.Ssr.Pages;

/// <summary>
/// Begins the start of an engine that starts on demand when the plans a host read run the app's converters: the plan
/// holds them until the engine has started (<see cref="PlanConverters.EnsureReady"/>), so the engine starts with the
/// host and the first visitor of such a page finds it started or starting, instead of paying its cold start. Once it has
/// started, it renders one such page, so the first post that leaves the plan does not pay the first render either.
/// </summary>
public static class ConverterEngineStart
{
    private static readonly Action<ILogger, Exception?> Failed =
        LoggerMessage.Define(LogLevel.Warning, new EventId(1, "ConverterEngineStartFailed"), "The engine the plans' converters wait for could not start with the host; the requests that need it report why");

    private static readonly Action<ILogger, Exception?> RenderFailed =
        LoggerMessage.Define(LogLevel.Warning, new EventId(2, "ConverterPageRenderFailed"), "The engine could not render a page that runs the app's converters after it started; the first request that leaves the plan renders it");

    private static readonly Action<ILogger, string, long, Exception?> Rendered =
        LoggerMessage.Define<string, long>(LogLevel.Information, new EventId(3, "ConverterPageRendered"), "The engine rendered {Route}, which runs the app's converters, in {Elapsed} ms after it started");

    /// <summary>
    /// Starts <paramref name="engine"/> when <paramref name="plans"/> resolved a converter slot and it has not started, then
    /// runs <paramref name="render"/> as background work; a failed start or render is logged and left to the requests that
    /// need the engine.
    /// </summary>
    public static async Task BeginAsync(PlanSlotResolver plans, IEngineStart engine, ILogger log, Func<Task>? render = null)
    {
        ArgumentNullException.ThrowIfNull(plans);
        ArgumentNullException.ThrowIfNull(engine);
        if (!plans.RunsConverters || engine.Started)
        {
            return;
        }

        try
        {
            await engine.StartAsync(CancellationToken.None);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Failed(log, error);
            return;
        }

        if (render is null)
        {
            return;
        }

        try
        {
            await BackgroundWork.RunAsync(async () =>
            {
                await render();
                return true;
            });
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            RenderFailed(log, error);
        }
    }

    /// <summary>The first page whose plan runs one of the app's converters and whose route has no parameters to fill.</summary>
    public static PageDefinition? FirstConverting(IEnumerable<PlannedPage> pages, IEnumerable<PageDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(pages);
        var routes = definitions.ToDictionary(static definition => definition.Route, StringComparer.Ordinal);
        return pages
            .Where(static page => page.RunsConverters && !page.Route.Contains('{', StringComparison.Ordinal))
            .Select(page => routes.GetValueOrDefault(page.Route))
            .FirstOrDefault(static definition => definition is not null);
    }

    /// <summary>
    /// Renders <paramref name="page"/> on the engine for its models, loaded in a scope of their own as a request's are,
    /// and keeps nothing: the path a request takes when the plan misses (<see cref="PageHandler.RenderedAsync"/>).
    /// </summary>
    public static async Task RenderAsync(PageHandler handler, IServiceProvider services, PageDefinition page, ILogger log, TimeProvider clock, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(clock);
        var started = clock.GetTimestamp();
        await using var scope = services.CreateAsyncScope();
        var loaded = await handler.LoadAsync(scope.ServiceProvider, page, PageRequest.For(page.Route), ThemeSwitch.Light, cancellationToken);
        if (loaded.Outcome is not ({ NotFound: true } or { RedirectTo: not null }))
        {
            await handler.RenderedAsync(page, loaded.Models, ThemeSwitch.Light, cancellationToken);
        }

        Rendered(log, page.Route, (long)clock.GetElapsedTime(started).TotalMilliseconds, null);
    }
}
