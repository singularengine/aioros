namespace Aioros.Avalonia.Tests.Models;

public sealed class Headline(string? title, string note, bool silent = false)
{
    public static Headline First => new("Hello", "first note");

    public static Headline Second => new("World", "second note");

    public static Headline Blank => new(null, "blank note");

    public static Headline Quiet => new(null, "quiet note", silent: true);

    public Feed<string?> Title { get; } = new(title, silent);

    public Task<string> Note { get; } = Task.FromResult(note);
}

public sealed class Feed<T>(T value, bool silent) : IObservable<T>
{
    public int Open { get; private set; }

    public IDisposable Subscribe(IObserver<T> observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        Open++;
        if (!silent)
        {
            observer.OnNext(value);
        }

        return new Closing(this);
    }

    private sealed class Closing(Feed<T> stream) : IDisposable
    {
        public void Dispose() => stream.Open--;
    }
}

public sealed class Loud : global::Avalonia.Data.Converters.IValueConverter
{
    public static Loud Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
        value is string { Length: > 0 } text ? text.ToUpper(culture) : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
}

public sealed class ExitPolls(string? poll, string? pending)
{
    public static ExitPolls Running => new(null, null);

    public static ExitPolls Done => new("Harbour Party ahead", "counted");

    public Task<string> ExitPoll { get; } = poll is null ? new TaskCompletionSource<string>().Task : Task.FromResult(poll);

    public Task<string> Pending { get; } = pending is null ? new TaskCompletionSource<string>().Task : Task.FromResult(pending);
}

public sealed class TickingFeed(TimeProvider time)
{
    public IObservable<int> Feed { get; } = new Ticks(time);

    private sealed class Ticks(TimeProvider time) : IObservable<int>
    {
        public IDisposable Subscribe(IObserver<int> observer)
        {
            ArgumentNullException.ThrowIfNull(observer);
            var count = 0;
            observer.OnNext(count);
            return time.CreateTimer(_ => observer.OnNext(++count), null, TimeSpan.FromSeconds(1.6), TimeSpan.FromSeconds(1.6));
        }
    }
}

public sealed class Turnout : IDisposable
{
    private readonly Microsoft.Extensions.Time.Testing.FakeTimeProvider _time;
    private readonly ITimer _ticks;
    private bool _armed;

    public Turnout(Microsoft.Extensions.Time.Testing.FakeTimeProvider time)
    {
        _time = time;
        _ticks = time.CreateTimer(_ => Count.Next(), null, TimeSpan.FromSeconds(1.6), TimeSpan.FromSeconds(1.6));
    }

    public HotCount Count { get; } = new();

    public string Label
    {
        get
        {
            if (_armed)
            {
                _armed = false;
                _time.Advance(TimeSpan.FromSeconds(1.7));
            }

            return "Turnout";
        }
    }

    public void Arm() => _armed = true;

    public void Dispose() => _ticks.Dispose();
}

public sealed class HotCount : IObservable<int>
{
    private readonly List<IObserver<int>> _observers = [];
    private int _count;

    public void Next()
    {
        _count++;
        foreach (var observer in _observers.ToList())
        {
            observer.OnNext(_count);
        }
    }

    public IDisposable Subscribe(IObserver<int> observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        _observers.Add(observer);
        observer.OnNext(_count);
        return new Leaving(this, observer);
    }

    private sealed class Leaving(HotCount counter, IObserver<int> observer) : IDisposable
    {
        public void Dispose() => counter._observers.Remove(observer);
    }
}
