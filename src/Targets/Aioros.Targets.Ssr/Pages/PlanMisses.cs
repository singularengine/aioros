using System.Globalization;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Aioros.Targets.Ssr.Pages;

/// <summary>
/// The requests the engine answers instead of a page's plan, each counted on the <see cref="CounterName"/> counter of the
/// <see cref="MeterName"/> meter, tagged with the page's route, the answer and the reason it left the plan
/// (<see cref="ReasonTag"/>), so a dashboard sees which cause sends a route to the engine. A plan that cannot write a
/// request's models (<see cref="PlanMissException"/>) is also logged as a warning (<c>PlanMissed</c>, category
/// <c>Aioros.Pages.PlanMisses</c>), led by the place in the XAML of the slot that missed when the plan knows it, as Next.js
/// names a page that bails out of static rendering; a post whose travelling state the plan cannot restore is a warning
/// too (<c>PlanUnrestored</c>), naming the control's place, and the other reasons are logged at debug level.
/// </summary>
public static class PlanMisses
{
    /// <summary>The name of the meter the counter is on.</summary>
    public const string MeterName = "Aioros.Pages";

    /// <summary>The name of the counter of requests the engine answers instead of the page's plan.</summary>
    public const string CounterName = "aioros.page.plan_miss";

    /// <summary>The tag naming the page's route.</summary>
    public const string RouteTag = "aioros.route";

    /// <summary>The tag naming the answer the engine gave: <c>page</c>, <c>post</c> or <c>live</c>.</summary>
    public const string AnswerTag = "aioros.answer";

    /// <summary>The tag naming why the request left the plan, one of the reasons below.</summary>
    public const string ReasonTag = "aioros.reason";

    /// <summary>The plan met models it cannot write.</summary>
    public const string PlanMiss = "plan-miss";

    /// <summary>The page has no plan: its compile failed.</summary>
    public const string NoPlan = "no-plan";

    /// <summary>The page had no plan yet: the engine compiled one while answering.</summary>
    public const string NotPrecompiled = "not-precompiled";

    /// <summary>A design request, which the engine's design render answers.</summary>
    public const string Design = "design";

    /// <summary>In development after a XAML reload, until the plan is verified again.</summary>
    public const string Reloaded = "reloaded";

    /// <summary>A post whose pressed command the generator did not prove runs off Avalonia's thread.</summary>
    public const string CommandNotProven = "command-not-proven";

    /// <summary>A post pressing a command on a page that can show notices, whose cards only the engine writes (<see cref="CompiledPage.Notices"/>).</summary>
    public const string Notices = "notices";

    /// <summary>A post carrying a file.</summary>
    public const string FilePost = "file-post";

    /// <summary>A post raising an event a page's code-behind handles, or carrying what such a handler changed, which only the engine runs and writes.</summary>
    public const string CodeBehind = "code-behind";

    /// <summary>A post from an open prompt, whose steps only the engine replays.</summary>
    public const string Prompt = "prompt";

    /// <summary>A post changing a field whose plan answers otherwise than the engine.</summary>
    public const string LeftToEngine = "left-to-engine";

    /// <summary>A post pressing a button the plan wrote without a command it can run (a menu item's, a flyout's).</summary>
    public const string UndescribedButton = "undescribed-button";

    /// <summary>A post on a page whose local inputs the verification has not proved.</summary>
    public const string UnprovenLocals = "unproven-locals";

    /// <summary>A post carrying fields the plan holds no description of.</summary>
    public const string UndescribedField = "undescribed-field";

    /// <summary>A post carrying fields the plan cannot bind.</summary>
    public const string UnboundField = "unbound-field";

    /// <summary>A post carrying travelling states the plan cannot restore.</summary>
    public const string UnrestoredState = "unrestored-state";

    /// <summary>A post carrying kept fields, whose posted values only the engine shows.</summary>
    public const string EngineShownField = "engine-shown-field";

    /// <summary>A post the app binds with no field resolver.</summary>
    public const string NoFields = "no-fields";

    /// <summary>A post the plan declined for another reason, such as a button it did not write.</summary>
    public const string Declined = "declined";

    private static readonly Action<ILogger, string, string, string, string, Exception?> Missed =
        LoggerMessage.Define<string, string, string, string>(LogLevel.Warning, new EventId(1, "PlanMissed"), "{At}{Route} is answered by the engine ({Answer}): {Reason}");

    private static readonly Action<ILogger, string, string, string, string, Exception?> Left =
        LoggerMessage.Define<string, string, string, string>(LogLevel.Debug, new EventId(2, "LeftThePlan"), "{Route} is answered by the engine ({Answer}, {Reason}): {Detail}");

    private static readonly Action<ILogger, string, string, string, string, Exception?> Unrestored =
        LoggerMessage.Define<string, string, string, string>(LogLevel.Warning, new EventId(4, "PlanUnrestored"), "{Route} is answered by the engine ({Answer}, {Reason}): {Detail}");

    private static readonly Action<ILogger, string, string, string?, Exception?> Unkeeping =
        LoggerMessage.Define<string, string, string?>(LogLevel.Warning, new EventId(3, "PlanUnkept"), "{At}{Route} cannot keep a plan, so the engine renders every request of it: {Reason}");

    /// <summary>Logs, once per page, that its compile could not keep a plan, led by the place in the XAML that kept it when it is known.</summary>
    internal static void Unkept(HttpContext http, PageDefinition page, CompiledPage compiled)
    {
        if (http.RequestServices.GetService<ILoggerFactory>() is { } logs)
        {
            Unkeeping(logs.CreateLogger("Aioros.Pages.PlanMisses"), compiled.FailureAt is { } at ? at + ": " : string.Empty, page.Route, compiled.Failure, null);
        }
    }

    internal static IServiceCollection Add(IServiceCollection services, SsrOptions options)
    {
        services.AddMetrics();
        services.AddSingleton<PlanMissCounter>();
        if (options.OffPlanLog is { Length: > 0 } path)
        {
            services.AddSingleton(services => new OffPlanLog(path, services.GetService<TimeProvider>() ?? TimeProvider.System, services.GetService<ILoggerFactory>()?.CreateLogger("Aioros.Pages.PlanMisses")));
        }

        return services;
    }

    internal static void Record(HttpContext http, PageDefinition page, string answer, PlanMissException miss)
    {
        if (http.RequestServices.GetService<ILoggerFactory>() is { } logs)
        {
            Missed(logs.CreateLogger("Aioros.Pages.PlanMisses"), miss.Located, page.Route, answer, miss.Message, null);
        }

        OffPlanLog.Note(http, PlanMiss, miss.At is { } at ? string.Create(CultureInfo.InvariantCulture, $"{Path.GetFileName(at.Source)}({at.Line},{at.Column})") : null);
        Record(http, page, answer, PlanMiss, miss.Message);
    }

    internal static void Record(HttpContext http, PageDefinition page, string answer, string reason, string? detail = null)
    {
        OffPlanLog.Note(http, reason, detail);
        if (detail is not null && reason != PlanMiss && http.RequestServices.GetService<ILoggerFactory>() is { } logs)
        {
            (reason == UnrestoredState ? Unrestored : Left)(logs.CreateLogger("Aioros.Pages.PlanMisses"), page.Route, answer, reason, detail, null);
        }

        http.RequestServices.GetService<PlanMissCounter>()?.Add(page.Route, answer, reason, detail ?? reason);
    }
}
