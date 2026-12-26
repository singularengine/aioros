namespace Aioros.Runtime.Rendering;

/// <summary>
/// What a binding through Avalonia's stream operator (<c>{Binding Feed^}</c>) shows of a stream at the time of a render:
/// a task's result once it has completed, nothing before; an observable's latest value among those it gives as it is
/// subscribed, nothing when it gives none. A render a live connection makes reads the values that connection's own
/// subscription holds instead (<see cref="LiveStreams"/>), as Avalonia's binding shows each value for the control's life.
/// An observable is read through its variance as one of objects, or of one of .NET's numbers, flags and dates; any other
/// is read by <c>read</c>, the member the slot's fallback gives for the stream's current value.
/// </summary>
public static class StreamReads
{
    /// <summary>The stream's value now, and whether it gives one.</summary>
    public static (bool Given, object? Value) Read(object? stream, Func<object, object?> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        if (stream is null)
        {
            return (false, null);
        }

        if (LiveStreams.Current is { } live && live.Read(stream, read) is { } held)
        {
            return held;
        }

        return Now(stream, read);
    }

    /// <summary>The stream's value read without a live connection's subscription: a completed task's result, or what an observable gives as it is subscribed.</summary>
    internal static (bool Given, object? Value) Now(object stream, Func<object, object?> read)
    {
        if (stream is Task task)
        {
            return task.IsCompletedSuccessfully ? (true, read(stream)) : (false, null);
        }

        if (Observed(stream) is { } observable)
        {
            var latest = new Latest(static _ => { });
            observable.Subscribe(latest).Dispose();
            return latest.Taken();
        }

        return read(stream) is { } value ? (true, value) : (false, null);
    }

    /// <summary>Subscribes to an observable for as long as the returned subscription lives, each value handed to <paramref name="next"/>; nothing for a value that is no observable this reads.</summary>
    internal static IDisposable? Follow(object stream, Action<object?> next) => Observed(stream)?.Subscribe(new Latest(next));

    private static IObservable<object?>? Observed(object stream) => stream switch
    {
        IObservable<object?> objects => objects,
        IObservable<int> numbers => new Boxed<int>(numbers),
        IObservable<long> numbers => new Boxed<long>(numbers),
        IObservable<double> numbers => new Boxed<double>(numbers),
        IObservable<float> numbers => new Boxed<float>(numbers),
        IObservable<decimal> numbers => new Boxed<decimal>(numbers),
        IObservable<bool> flags => new Boxed<bool>(flags),
        IObservable<DateTime> dates => new Boxed<DateTime>(dates),
        IObservable<DateTimeOffset> dates => new Boxed<DateTimeOffset>(dates),
        IObservable<TimeSpan> spans => new Boxed<TimeSpan>(spans),
        _ => null,
    };

    private sealed class Boxed<T>(IObservable<T> source) : IObservable<object?>
    {
        public IDisposable Subscribe(IObserver<object?> observer) => source.Subscribe(new Box(observer));

        private sealed class Box(IObserver<object?> observer) : IObserver<T>
        {
            public void OnNext(T value) => observer.OnNext(value);

            public void OnError(Exception error) => observer.OnError(error);

            public void OnCompleted() => observer.OnCompleted();
        }
    }

    private sealed class Latest(Action<object?> next) : IObserver<object?>
    {
        private Given? _given;

        public (bool Given, object? Value) Taken() => Volatile.Read(ref _given) is { } given ? (true, given.Value) : (false, null);

        public void OnNext(object? value)
        {
            Volatile.Write(ref _given, new Given(value));
            next(value);
        }

        public void OnError(Exception error) => OnNext(null);

        public void OnCompleted()
        {
        }

        private sealed record Given(object? Value);
    }
}
