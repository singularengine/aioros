using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Aioros.Hosting;

/// <summary>
/// The server's readiness to answer pages, a health check tagged <c>ready</c> that every <c>MapHealthChecks</c> without a
/// predicate includes: unhealthy while the page engine is starting or after its start failed (a host with no font, a native
/// library that does not load), healthy once it runs, or while the plans answer the pages without it. It reads the engine's
/// start as it stands, so a probe never starts the engine nor renders a page, and a liveness endpoint that selects the
/// checks tagged <c>live</c> leaves it out, as ASP.NET Core separates readiness from liveness and Kubernetes stops sending
/// traffic to a pod that is not ready without restarting it.
/// </summary>
internal sealed class PageReadiness(DeferredPageEngine engine) : IHealthCheck
{
    public const string Name = "aioros-pages";

    public static void Add(IServiceCollection services) =>
        services.AddHealthChecks().Add(new HealthCheckRegistration(Name, static provider => new PageReadiness(provider.GetRequiredService<DeferredPageEngine>()), failureStatus: null, tags: ["ready"]));

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(engine.Begun switch
        {
            null => HealthCheckResult.Healthy("The plans answer the pages; the page engine starts when a page needs it."),
            { IsCompletedSuccessfully: true } => HealthCheckResult.Healthy("The page engine renders pages."),
            { IsFaulted: true, Exception: { } error } => Failed(error.InnerException ?? error),
            { IsCanceled: true } => HealthCheckResult.Unhealthy("The page engine's start was cancelled."),
            _ => HealthCheckResult.Unhealthy("The page engine is starting."),
        });

    private static HealthCheckResult Failed(Exception error) => HealthCheckResult.Unhealthy("The page engine failed to start: " + error.Message, error);
}
