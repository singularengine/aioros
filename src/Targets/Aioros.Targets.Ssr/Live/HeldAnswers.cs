namespace Aioros.Targets.Ssr.Live;

/// <summary>
/// The bytes of view answers the installed app's streams keep as the bases of their text deltas (<see cref="LiveData"/>),
/// counted across every stream against <see cref="Hosting.SsrOptions.LiveHeldBytes"/>, as ASP.NET Core's output cache bounds what
/// it keeps by <c>SizeLimit</c> and SignalR bounds each connection's buffers: a stream the budget leaves out keeps no base
/// and sends its views' answers whole, as before deltas existed, so the number of streams a client opens cannot grow the
/// server's memory by a base per view and stream. One count swapped with <see cref="Interlocked"/>, so nothing locks.
/// </summary>
internal sealed class HeldAnswers(long budget)
{
    private long _held;

    /// <summary>
    /// Gives back <paramref name="released"/> bytes a stream kept and keeps <paramref name="taken"/> in their place when they
    /// fit the budget, in one step, so a base replaced by the next answer never counts twice; whether they were kept.
    /// </summary>
    public bool Swap(long released, long taken)
    {
        while (true)
        {
            var held = Volatile.Read(ref _held);
            var kept = taken > 0 && held - released + taken <= budget;
            if (Interlocked.CompareExchange(ref _held, held - released + (kept ? taken : 0), held) == held)
            {
                return kept;
            }
        }
    }
}
