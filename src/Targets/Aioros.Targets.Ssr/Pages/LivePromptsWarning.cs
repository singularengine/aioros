using Aioros.Targets.Ssr.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Aioros.Targets.Ssr.Pages;

/// <summary>
/// Warns once when the host starts with live prompts on and nothing filling a post's own scope: a scoped service a
/// middleware filled for the request (a tenant, the current user) is empty in the loaders and commands of every button
/// post (SSR-495).
/// </summary>
internal sealed class LivePromptsWarning(SsrOptions options, IServiceProvider services) : IHostedService
{
    private static readonly Action<ILogger, Exception?> Warned =
        LoggerMessage.Define(LogLevel.Warning, new EventId(1, "LivePromptsScope"),
            "Aioros:LivePrompts is on: a post that presses a button loads its models from a service scope of its own, where a scoped service a middleware filled for the request (a tenant or current-user holder) is empty. Read the user from PageRequest.User or IHttpContextAccessor, or copy those services with SsrOptions.FillPostScope");

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (options.LivePrompts && options.FillPostScope is null && services.GetService<ILoggerFactory>() is { } logs)
        {
            Warned(logs.CreateLogger("Aioros.Pages.LivePrompts"), null);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
