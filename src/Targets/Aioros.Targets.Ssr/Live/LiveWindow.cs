using Aioros.Runtime.Caching;

namespace Aioros.Targets.Ssr.Live;

/// <summary>
/// The window in which the installed app's stream gathers invalidations into one event (<see cref="Hosting.SsrOptions.LiveWindow"/>),
/// timed by the app's <see cref="TimeProvider"/>, as Ably conflates a channel's messages over a server-set interval.
/// </summary>
internal sealed class LiveWindow(TimeSpan length, TimeProvider time)
{
    /// <summary>Whether the stream gathers invalidations at all; without a window it sends each at once.</summary>
    public bool Gathers => length > TimeSpan.Zero;

    /// <summary>Completes when a window opened now closes.</summary>
    public Task ClosesAsync(CancellationToken cancellationToken) => Task.Delay(length, time, cancellationToken);

    public static Invalidation Merge(Invalidation? before, Invalidation after) =>
        before is null ? after : new Invalidation(before.Keys.Union(after.Keys), before.All || after.All);
}
