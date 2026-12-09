using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Aioros.Targets.Ssr.Pages;

/// <summary>
/// The requests a page's plan cannot write, which the engine answers instead (<see cref="PlanMissException"/>): each is
/// logged as a warning (<c>PlanMissed</c>, category <c>Aioros.Pages.PlanMisses</c>) and counted on the
/// <see cref="CounterName"/> counter of the <see cref="MeterName"/> meter, tagged with the page's route and the answer, so a
/// test or a dashboard sees a variant of a route the precompile did not prove, as Next.js names a page that bails out of
/// static rendering.
/// </summary>
public static class PlanMisses
{
    /// <summary>The name of the meter the counter is on.</summary>
    public const string MeterName = "Aioros.Pages";

    /// <summary>The name of the counter of requests the engine answers because their page's plan missed.</summary>
    public const string CounterName = "aioros.page.plan_miss";

    /// <summary>The tag naming the page's route.</summary>
    public const string RouteTag = "aioros.route";

    /// <summary>The tag naming the answer the engine gave: <c>page</c>, <c>post</c> or <c>live</c>.</summary>
    public const string AnswerTag = "aioros.answer";

    private static readonly Action<ILogger, string, string, string, Exception?> Missed =
        LoggerMessage.Define<string, string, string>(LogLevel.Warning, new EventId(1, "PlanMissed"), "{Route} is answered by the engine ({Answer}): {Reason}");

    internal static IServiceCollection Add(IServiceCollection services)
    {
        services.AddMetrics();
        services.AddSingleton<PlanMissCounter>();
        return services;
    }

    internal static void Record(HttpContext http, PageDefinition page, string answer, PlanMissException miss)
    {
        if (http.RequestServices.GetService<ILoggerFactory>() is { } logs)
        {
            Missed(logs.CreateLogger("Aioros.Pages.PlanMisses"), page.Route, answer, miss.Message, null);
        }

        http.RequestServices.GetService<PlanMissCounter>()?.Add(page.Route, answer, miss.Message);
    }
}
