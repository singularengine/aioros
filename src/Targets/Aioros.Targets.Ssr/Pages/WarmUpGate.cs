using System.Collections.Immutable;

namespace Aioros.Targets.Ssr.Pages;

/// <summary>
/// Bounds the warm-ups a visitor makes run (<see cref="InstantAnswers"/>), since each runs the app's code for a hover: at
/// most one runs at a time, a newer one cancelling the one still running, as instant.page and Turbo drop the prefetch of
/// a link the pointer left, and at most <see cref="PerWindow"/> start in each second, timed by the app's
/// <see cref="TimeProvider"/>. The visitors are one immutable map, published with <see cref="ImmutableInterlocked"/>, of
/// at most <see cref="MostVisitors"/> entries, those whose second has passed and that run nothing being dropped first, then
/// the idle one that started first.
/// </summary>
public sealed class WarmUpGate
{
    /// <summary>The warm-ups a visitor may start in a second.</summary>
    public const int PerWindow = 8;

    /// <summary>The visitors the gate keeps at most.</summary>
    public const int MostVisitors = 4_096;

    private static readonly TimeSpan Window = TimeSpan.FromSeconds(1);

    private ImmutableDictionary<string, Visitor> _visitors = ImmutableDictionary.Create<string, Visitor>(StringComparer.Ordinal);

    /// <summary>Lets a visitor's warm-up run, cancelling the one it still runs, or refuses it when the visitor started too many this second or too many visitors warm up at once.</summary>
    public Lease? Enter(string visitor, TimeProvider time)
    {
        var now = time.GetUtcNow();
        var running = new CancellationTokenSource();
        Visitor? replaced = null;
        var admitted = false;
        ImmutableInterlocked.Update(ref _visitors, visitors =>
        {
            visitors = Room(visitors, visitor, now);
            var known = visitors.GetValueOrDefault(visitor);
            var current = known is null || now - known.Start >= Window ? new Visitor(now, 0, null) : known;
            admitted = current.Started < PerWindow && (known is not null || visitors.Count < MostVisitors);
            replaced = admitted ? known : null;
            return admitted ? visitors.SetItem(visitor, current with { Started = current.Started + 1, Running = running }) : visitors;
        });
        if (!admitted)
        {
            running.Dispose();
            return null;
        }

        replaced?.Running?.Cancel();
        return new Lease(this, visitor, running);
    }

    /// <summary>
    /// The visitors with room for one more: when full, those whose second has passed and that run nothing are dropped, and
    /// when none has, the idle one that started first, so visitor cookies a client makes up by the thousand cannot keep
    /// every other visitor out while none of them runs anything.
    /// </summary>
    private static ImmutableDictionary<string, Visitor> Room(ImmutableDictionary<string, Visitor> visitors, string visitor, DateTimeOffset now)
    {
        if (visitors.Count < MostVisitors || visitors.ContainsKey(visitor))
        {
            return visitors;
        }

        var passed = visitors.RemoveRange(visitors.Where(pair => pair.Value.Running is null && now - pair.Value.Start >= Window).Select(pair => pair.Key));
        var idle = passed.Where(pair => pair.Value.Running is null).Select(pair => (pair.Key, pair.Value.Start)).ToList();
        return passed.Count < MostVisitors || idle.Count == 0 ? passed : passed.Remove(idle.MinBy(pair => pair.Start).Key);
    }

    private void Leave(string visitor, CancellationTokenSource running) =>
        ImmutableInterlocked.Update(ref _visitors, visitors => visitors.GetValueOrDefault(visitor) is { } known && known.Running == running ? visitors.SetItem(visitor, known with { Running = null }) : visitors);

    /// <summary>A warm-up let run, whose token is cancelled when a newer warm-up of the visitor's starts; it holds no timer and no registration, so it is left to the collector.</summary>
    public sealed class Lease(WarmUpGate gate, string visitor, CancellationTokenSource running) : IDisposable
    {
        /// <summary>Cancelled when a newer warm-up of the visitor's starts.</summary>
        public CancellationToken Token => running.Token;

        /// <summary>Lets the visitor's next warm-up start without cancelling this one.</summary>
        public void Dispose() => gate.Leave(visitor, running);
    }

    private sealed record Visitor(DateTimeOffset Start, int Started, CancellationTokenSource? Running);
}
