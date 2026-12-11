using System.Collections.Immutable;
using System.Diagnostics.Metrics;

namespace Aioros.Targets.Ssr.Pages;

/// <summary>Counts the requests the engine answered instead of their plan, on the meter by reason and, for those whose plan missed, for a design tool, by route and answer with the last reason.</summary>
internal sealed class PlanMissCounter(IMeterFactory meters)
{
    private readonly Counter<long> _counter = meters.Create(PlanMisses.MeterName)
        .CreateCounter<long>(PlanMisses.CounterName, "{request}", "Requests the engine answers instead of their page's plan");

    private ImmutableDictionary<(string Route, string Answer), PlanMissCount> _misses = ImmutableDictionary<(string Route, string Answer), PlanMissCount>.Empty;

    public ImmutableArray<PlanMissCount> Misses => [.. _misses.Values.OrderBy(static miss => miss.Route, StringComparer.Ordinal).ThenBy(static miss => miss.Answer, StringComparer.Ordinal)];

    public void Add(string route, string answer, string cause, string reason)
    {
        _counter.Add(1, new KeyValuePair<string, object?>(PlanMisses.RouteTag, route), new KeyValuePair<string, object?>(PlanMisses.AnswerTag, answer), new KeyValuePair<string, object?>(PlanMisses.ReasonTag, cause));
        if (cause != PlanMisses.PlanMiss)
        {
            return;
        }

        ImmutableInterlocked.AddOrUpdate(ref _misses, (route, answer), _ => new PlanMissCount(route, answer, 1, reason), (_, counted) => counted with { Count = counted.Count + 1, Reason = reason });
    }
}

/// <summary>How many requests of a route the engine answered (<c>page</c>, <c>post</c>, …) because its plan missed, and the last reason.</summary>
internal sealed record PlanMissCount(string Route, string Answer, int Count, string Reason);
