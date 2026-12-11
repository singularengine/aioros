using Aioros.Runtime.Rendering;
using Aioros.Runtime.Slots;
using Microsoft.Extensions.Logging;

namespace Aioros.Targets.Ssr.Pages;

/// <summary>
/// Begins the start of an engine that starts on demand when the plans a host read run the app's converters: the plan
/// holds them until the engine has started (<see cref="PlanConverters.EnsureReady"/>), so the engine starts with the
/// host and the first visitor of such a page finds it started or starting, instead of paying its cold start.
/// </summary>
public static class ConverterEngineStart
{
    private static readonly Action<ILogger, Exception?> Failed =
        LoggerMessage.Define(LogLevel.Warning, new EventId(1, "ConverterEngineStartFailed"), "The engine the plans' converters wait for could not start with the host; the requests that need it report why");

    /// <summary>
    /// Starts <paramref name="engine"/> when <paramref name="plans"/> resolved a converter slot and it has not started; a
    /// failed start is logged and left to the request that needs the engine, which reports it.
    /// </summary>
    public static async Task BeginAsync(PlanSlotResolver plans, IEngineStart engine, ILogger log)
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
        }
    }
}
