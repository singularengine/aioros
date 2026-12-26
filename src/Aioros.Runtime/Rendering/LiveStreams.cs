using System.Collections.Immutable;

namespace Aioros.Runtime.Rendering;

/// <summary>
/// The streams one live connection's renders read (<c>{Binding Feed^}</c>), each followed for as long as the connection is
/// open: an observable subscribed once, the first time a render of the connection reads it, its latest value kept; a task
/// whose completion wakes the connection. Every value an observable gives and a task's completion wake the connection
/// (<c>changed</c>), whose next render reads what the subscription holds, as Avalonia's binding shows each value for the
/// control's life, a Phoenix LiveView process holds its subscriptions for its socket's life and a Blazor circuit's
/// component disposes its own when the circuit ends. The connection owns it; the streams write their values from any
/// thread as immutable snapshots, and its renders read them.
/// </summary>
public sealed class LiveStreams(Action changed) : IDisposable
{
    private static readonly AsyncLocal<LiveStreams?> Ambient = new();

    private ImmutableDictionary<object, Held> _held = ImmutableDictionary.Create<object, Held>(ReferenceEqualityComparer.Instance);

    private int _closed;

    /// <summary>The streams of the live connection whose render runs on this flow, if any.</summary>
    public static LiveStreams? Current => Ambient.Value;

    /// <summary>How many streams the connection follows.</summary>
    public int Count => Volatile.Read(ref _held).Count;

    /// <summary>Makes the renders on this flow read the connection's streams, until the returned scope is disposed.</summary>
    public IDisposable Use()
    {
        var outer = Ambient.Value;
        Ambient.Value = this;
        return new Restore(outer);
    }

    /// <summary>What a render of the connection reads of the stream, following it from its first read; nothing once the connection closed.</summary>
    internal (bool Given, object? Value)? Read(object stream, Func<object, object?> read)
    {
        if (Volatile.Read(ref _closed) == 1)
        {
            return null;
        }

        if (Volatile.Read(ref _held).TryGetValue(stream, out var held))
        {
            return held.Value(stream, read);
        }

        return Follow(stream).Value(stream, read);
    }

    private Held Follow(object stream)
    {
        if (stream is Task task)
        {
            var followed = ImmutableInterlocked.GetOrAdd(ref _held, stream, static _ => new Held(null));
            if (!task.IsCompleted)
            {
                _ = task.ContinueWith(static (_, state) => ((LiveStreams)state!).Wake(), this, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            }

            return followed;
        }

        var observed = new Held(new Box());
        if (!ImmutableInterlocked.TryAdd(ref _held, stream, observed))
        {
            return Volatile.Read(ref _held)[stream];
        }

        observed.Subscribing = Environment.CurrentManagedThreadId;
        observed.Subscription = StreamReads.Follow(stream, value =>
        {
            observed.Box!.Set(value);
            if (observed.Subscribing != Environment.CurrentManagedThreadId)
            {
                Wake();
            }
        });
        observed.Subscribing = 0;
        if (observed.Subscription is null)
        {
            ImmutableInterlocked.TryUpdate(ref _held, stream, new Held(null), observed);
        }

        return observed.Subscription is null ? new Held(null) : observed;
    }

    private void Wake()
    {
        if (Volatile.Read(ref _closed) == 0)
        {
            changed();
        }
    }

    /// <summary>Ends every subscription the connection holds.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _closed, 1) == 1)
        {
            return;
        }

        foreach (var held in Interlocked.Exchange(ref _held, _held.Clear()).Values)
        {
            held.Subscription?.Dispose();
        }
    }

    private sealed class Held(Box? box)
    {
        public Box? Box => box;

        private int _subscribing;

        public IDisposable? Subscription { get; set; }

        /// <summary>The thread subscribing while it does, whose values given as it subscribes the render that subscribed reads, so they wake nothing; 0 once subscribed.</summary>
        public int Subscribing
        {
            get => Volatile.Read(ref _subscribing);
            set => Volatile.Write(ref _subscribing, value);
        }

        public (bool Given, object? Value) Value(object stream, Func<object, object?> read) => box is null ? StreamReads.Now(stream, read) : box.Read() is { } given ? (true, given.Value) : (false, null);
    }

    private sealed class Box
    {
        private Given? _given;

        public void Set(object? value) => Volatile.Write(ref _given, new Given(value));

        public Given? Read() => Volatile.Read(ref _given);
    }

    private sealed record Given(object? Value);

    private sealed class Restore(LiveStreams? outer) : IDisposable
    {
        public void Dispose() => Ambient.Value = outer;
    }
}
