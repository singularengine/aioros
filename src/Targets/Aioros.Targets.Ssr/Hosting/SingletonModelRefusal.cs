using Aioros.Pages;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Ssr.Hosting;

/// <summary>
/// Refuses to start a website whose container holds a page's or layout's model for every request (<c>AddSingleton</c>)
/// when the page keeps its visitors' state: each post restores its visitor's state into the model, so every visitor would
/// be shown the last one's. The desktop has one window, where a singleton model is one model; a website has one per
/// visitor, as ASP.NET Core scopes what a request owns and Blazor what a circuit owns. The registrations are read from
/// the collection the app filled, so a model is never built to find out.
/// </summary>
internal static class SingletonModelRefusal
{
    public static void Add(IServiceCollection services) => services.AddSingleton(new Registrations(services));

    public static void Check(IServiceProvider services, IEnumerable<PageDefinition> pages)
    {
        if (services.GetService<Registrations>() is not { } registrations)
        {
            return;
        }

        var singletons = registrations.Services.Where(static service => service.Lifetime == ServiceLifetime.Singleton).Select(static service => service.ServiceType).ToHashSet();
        foreach (var page in pages.Where(static page => page.Snapshot is not null))
        {
            if (page.Models.FirstOrDefault(singletons.Contains) is { } model)
            {
                throw new InvalidOperationException(
                    $"The website cannot serve '{page.Route}': its model {model.FullName} is registered as a singleton, so every visitor would be shown the state the last one posted. "
                    + "Register it with AddScoped or AddTransient, or leave it out of the container for the page to create it; keep what visitors share in a service the model is given.");
            }
        }
    }

    private sealed record Registrations(IServiceCollection Services);
}
