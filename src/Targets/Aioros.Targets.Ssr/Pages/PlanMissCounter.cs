using System.Diagnostics.Metrics;

namespace Aioros.Targets.Ssr.Pages;

/// <summary>The counter of <see cref="PlanMisses"/>, on the host's meter factory so each host counts its own.</summary>
internal sealed class PlanMissCounter(IMeterFactory meters)
{
    private readonly Counter<long> _counter = meters.Create(PlanMisses.MeterName)
        .CreateCounter<long>(PlanMisses.CounterName, "{request}", "Requests the engine answers because their page's plan cannot write their models");

    public void Add(string route, string answer) =>
        _counter.Add(1, new KeyValuePair<string, object?>(PlanMisses.RouteTag, route), new KeyValuePair<string, object?>(PlanMisses.AnswerTag, answer));
}
