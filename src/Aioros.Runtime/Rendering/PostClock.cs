using System.Collections.Immutable;

namespace Aioros.Runtime.Rendering;

/// <summary>
/// The clock the app's code reads (<see cref="TimeProvider"/>), which lets a post's answer wait for the short timers the
/// post's binding started: a search debounced through the clock after its text changed (the lab's Catalog,
/// <c>await Task.Delay(TimeSpan.FromMilliseconds(250), time, token)</c>) shows its results in the answer to the post that
/// typed it, as on the desktop the results follow a moment later, instead of never reaching a page that is not live.
/// Only a timer due within <see cref="Longest"/> of when the post started it is waited for, once; one disposed or
/// stopped before it fires is no longer waited for, and a clock no post watches is the inner one.
/// </summary>
public sealed class PostClock(TimeProvider inner) : TimeProvider
{
    /// <summary>The longest a timer a post started may wait for its answer to wait for it.</summary>
    public static readonly TimeSpan Longest = TimeSpan.FromSeconds(1);

    private const int Rounds = 8;

    private static readonly AsyncLocal<PostTimers?> Watched = new();

    /// <summary>The timers of the current flow's post, carried to the engine's thread with its job.</summary>
    public static PostTimers? Current
    {
        get => Watched.Value;
        set => Watched.Value = value;
    }

    /// <summary>Starts noting the timers the current flow's post starts, and the asynchronous work it holds, waited for through <paramref name="clock"/>.</summary>
    public static PostTimers Watch(TimeProvider? clock = null) => Watched.Value = new PostTimers(clock is PostClock post ? post.Inner : clock);

    /// <summary>
    /// Waits until the timers the current flow's post started have fired, and the ones those started, for at most
    /// <see cref="Rounds"/> rounds.
    /// </summary>
    public static async Task SettledAsync()
    {
        if (Watched.Value is not { } timers)
        {
            return;
        }

        for (var round = 0; round < Rounds && timers.Take() is { IsEmpty: false } pending; round++)
        {
            timers.Wait();
            await Task.WhenAll(pending).ConfigureAwait(true);
        }
    }

    /// <inheritdoc/>
    /// <summary>The clock this one reads the time from and starts its timers on.</summary>
    public TimeProvider Inner => inner;

    public override DateTimeOffset GetUtcNow() => inner.GetUtcNow();

    /// <inheritdoc/>
    public override long GetTimestamp() => inner.GetTimestamp();

    /// <inheritdoc/>
    public override long TimestampFrequency => inner.TimestampFrequency;

    /// <inheritdoc/>
    public override TimeZoneInfo LocalTimeZone => inner.LocalTimeZone;

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        ArgumentNullException.ThrowIfNull(callback);
        if (Watched.Value is not { } timers || period != Timeout.InfiniteTimeSpan || dueTime < TimeSpan.Zero || dueTime > Longest)
        {
            return inner.CreateTimer(callback, state, dueTime, period);
        }

        var fired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        timers.Add(fired.Task);
        var timer = inner.CreateTimer(
            due =>
            {
                try
                {
                    callback(due);
                }
                finally
                {
                    fired.TrySetResult();
                }
            },
            state,
            dueTime,
            period);
        return new WatchedTimer(timer, fired);
    }

    private sealed class WatchedTimer(ITimer timer, TaskCompletionSource fired) : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            if (dueTime == Timeout.InfiniteTimeSpan)
            {
                fired.TrySetResult();
            }

            return timer.Change(dueTime, period);
        }

        public void Dispose()
        {
            fired.TrySetResult();
            timer.Dispose();
        }

        public ValueTask DisposeAsync()
        {
            fired.TrySetResult();
            return timer.DisposeAsync();
        }
    }
}

/// <summary>The timers a post started that its answer waits for (<see cref="PostClock"/>), and the asynchronous work it holds.</summary>
public sealed class PostTimers(TimeProvider? clock = null) : IDisposable
{
    private readonly TaskCompletionSource _waited = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private ImmutableList<Task> _pending = [];

    /// <summary>The lists the post's code replaced (<see cref="ReplacedLists"/>).</summary>
    public ReplacedLists Lists { get; } = new();

    /// <summary>Ends the post once it is answered: stops following its lists (<see cref="ReplacedLists.Dispose"/>).</summary>
    public void Dispose() => Lists.Dispose();

    /// <summary>Completes once the post's answer waits for one of its timers.</summary>
    public Task Waited => _waited.Task;

    internal void Wait() => _waited.TrySetResult();

    /// <summary>
    /// Holds the post's answer until <paramref name="work"/> is done, as an <c>async void</c> handler its binding started
    /// (a tree item's <c>OnIsExpandedChanged</c> loading its children, the lab's Kinship): for at most
    /// <see cref="PostClock.Longest"/> on the post's clock, and not at all without one.
    /// </summary>
    public void Hold(Task work)
    {
        ArgumentNullException.ThrowIfNull(work);
        if (clock is not null)
        {
            Add(work.WaitAsync(PostClock.Longest, clock).ContinueWith(static _ => { }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default));
        }
    }

    internal void Add(Task fired) => ImmutableInterlocked.Update(ref _pending, static (pending, fired) => pending.Add(fired), fired);

    internal ImmutableList<Task> Take() => Interlocked.Exchange(ref _pending, []);
}
