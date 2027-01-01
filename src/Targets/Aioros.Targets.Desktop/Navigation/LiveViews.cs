using System.Collections.Immutable;
using Aioros.Pages;
using Aioros.Runtime.Caching;
using Aioros.Runtime.Pages;
using Aioros.Runtime.SignIn;
using Avalonia.Controls;
using Avalonia.Threading;

namespace Aioros.Targets.Desktop.Navigation;

/// <summary>
/// The watch of the live page the navigator shows: one at a time, on the keys its loaders read, started when the page is
/// shown, started again when those keys change, and stopped when the navigator leaves it, as Phoenix LiveView subscribes
/// in <c>mount</c> and unsubscribes with its process. The navigator owns it on the UI thread, where the invalidations
/// arrive. The installed app's stream reconnects as the app's <see cref="LiveReconnection"/> says (one from its services,
/// or one on its clock), woken when the window is reactivated or the network becomes available; a refusal that asks for a
/// sign-in goes to the navigator's failures, as a refused load does. Closing the window stops the watch and announces
/// the page it showed as closed. An invalidation wakes one refresh at a time: those that arrive meanwhile, or while the
/// navigator loads (<see cref="Defer"/>), are gathered into the next one, which runs once the load ends, as TanStack Query
/// refetches an invalidated query after its fetch in flight and SWR dedupes the revalidations asked meanwhile. In process,
/// each slot's data clock is noted before its loaders read (<see cref="Clock"/>), a woken refresh reloads the keys invalidated
/// since, and a watch that starts checks them at once, so a change between the read and the watch is not lost (SSR-602).
/// </summary>
internal sealed class LiveViews
{
    private static readonly Invalidation Everything = new([], true);

    private readonly ILiveKeys? _source;

    private readonly DataVersions? _versions;

    private readonly Func<Exception, Task> _failed;

    private Action? _stop;

    private ImmutableArray<string> _keys = [];

    private string? _shown;

    private readonly Aioros.Events.IEventBus? _bus;

    private LivePageOpened? _opened;

    private ImmutableArray<ImmutableArray<string>> _slots = [];

    private ImmutableArray<long> _read = [];

    private Invalidation? _pending;

    private Func<Invalidation, Task>? _refresh;

    private bool _posted;

    private Task? _flushing;

    private bool _waiting;

    public LiveViews(IServiceProvider services, Window window, Func<Exception, Task> failed)
    {
        _bus = services.GetService(typeof(Aioros.Events.IEventBus)) as Aioros.Events.IEventBus;
        var reconnection = services.GetService(typeof(LiveReconnection)) as LiveReconnection
            ?? new LiveReconnection(services.GetService(typeof(TimeProvider)) as TimeProvider ?? TimeProvider.System);
        _source = ILiveKeys.For(services, reconnection);
        _versions = _source is LocalLiveKeys ? services.GetService(typeof(DataVersions)) as DataVersions : null;
        _failed = failed;
        LiveWakeups.Attach(window, reconnection);
        window.Closed += Closed;

        void Closed(object? sender, EventArgs args)
        {
            window.Closed -= Closed;
            Stop();
            _ = LeaveAsync();
        }
    }

    /// <summary>The app's data clock now, when its loaders run in process: what a load notes before it reads.</summary>
    public long? Clock => _versions?.Clock;

    /// <summary>
    /// Watches the keys a live page's loaders read, naming its views so the server may send their small answers, unless it
    /// already watches them for the same request; any other page watches nothing. A load that ends here notes the clock it
    /// read at (<paramref name="read"/>) for its <paramref name="slots"/> (every slot when default) and runs the refresh an
    /// invalidation asked for while it loaded; a watch that starts checks what changed since the read.
    /// </summary>
    public void Follow(PageDefinition? page, PageRequest? request, ImmutableArray<ImmutableArray<string>> keys, Func<Invalidation, Task> refresh, long? read, ImmutableArray<int> slots = default)
    {
        var wanted = _source is not null && page is { Live: true } && request is not null ? PageKeys.All(keys) : [];
        var shown = request is null ? null : RemoteLoaderResults.Address(request);
        (_slots, _refresh, _waiting) = (keys.IsDefault ? [] : keys, refresh, false);
        Note(read, slots);
        if (_stop is null || !wanted.SequenceEqual(_keys, StringComparer.Ordinal) || shown != _shown)
        {
            Unwatch();
            if (_source is null || wanted.IsEmpty)
            {
                _pending = null;
                return;
            }

            var watching = new CancellationTokenSource();
            (_keys, _shown, _stop) = (wanted, shown, () =>
            {
                watching.Cancel();
                watching.Dispose();
            });
            _ = RunAsync(_source.WatchAsync(page!, request!, keys, watching.Token), watching.Token);
            _pending = _versions is null ? _pending : Merge(_pending, Everything);
        }

        Post();
    }

    /// <summary>Keeps an invalidation that arrived while the navigator loads, for the refresh once the load ends.</summary>
    public void Defer(Invalidation invalidation)
    {
        if (_stop is not null)
        {
            (_pending, _waiting) = (Merge(_pending, invalidation), true);
        }
    }

    /// <summary>
    /// Announces the live page the window shows (<see cref="LivePageOpened"/>), with its view model, once per path, and
    /// the one it showed before as closed; a page that is not live announces nothing and closes the one before.
    /// </summary>
    public async Task PresentAsync(PageDefinition? page, PageRequest? request, object? model)
    {
        if (page is not { Live: true } || request is null)
        {
            await LeaveAsync();
            return;
        }

        if (_opened?.Path == request.Path)
        {
            return;
        }

        await LeaveAsync();
        _opened = new LivePageOpened(request.Path, model, null);
        if (_bus is not null)
        {
            await _bus.PublishAsync(_opened, CancellationToken.None);
        }
    }

    /// <summary>Announces the live page the window showed as closed (<see cref="LivePageClosed"/>), when it showed one.</summary>
    public async Task LeaveAsync()
    {
        if (_opened is not { } opened)
        {
            return;
        }

        _opened = null;
        if (_bus is not null)
        {
            await _bus.PublishAsync(new LivePageClosed(opened.Path, opened.Model, null), CancellationToken.None);
        }
    }

    public void Stop()
    {
        Unwatch();
        (_slots, _read, _pending, _waiting) = ([], [], null, false);
    }

    private void Unwatch()
    {
        _stop?.Invoke();
        (_stop, _keys, _shown) = (null, [], null);
    }

    private void Note(long? read, ImmutableArray<int> slots)
    {
        if (read is not { } clock)
        {
            _read = [];
            return;
        }

        var noted = _read.ToBuilder();
        while (noted.Count < _slots.Length)
        {
            noted.Add(clock);
        }

        foreach (var slot in slots.IsDefault ? Enumerable.Range(0, noted.Count) : slots)
        {
            if (slot < noted.Count)
            {
                noted[slot] = clock;
            }
        }

        _read = noted.ToImmutable();
    }

    private void Post()
    {
        if (_pending is null || _posted)
        {
            return;
        }

        _posted = true;
        Dispatcher.UIThread.Post(() =>
        {
            _posted = false;
            _ = FlushAsync();
        });
    }

    /// <summary>The refreshes woken, one after another until none is pending; the one running when one already is.</summary>
    private Task FlushAsync()
    {
        if (_flushing is { } running)
        {
            return running;
        }

        var flushing = RefreshesAsync();
        _flushing = flushing.IsCompleted ? null : flushing;
        return flushing;
    }

    private async Task RefreshesAsync()
    {
        try
        {
            while (_refresh is { } refresh && Take() is { } due)
            {
                await refresh(due);
            }
        }
        finally
        {
            _flushing = null;
        }
    }

    /// <summary>
    /// What the refresh woken now reloads: otherwise than in process, the invalidations gathered; in process, the keys each
    /// slot read that were invalidated after its read, and those the invalidations gathered name, unless the slot was read
    /// after them (<see cref="Invalidation.At"/>), so an invalidation the last load already read refreshes nothing. A watch
    /// that starts checks every key against the app's versions once, invalidations of every key included. Nothing while a
    /// load is on its way, nor when nothing woke it.
    /// </summary>
    private Invalidation? Take()
    {
        if (_waiting || _stop is null || _pending is not { } woken)
        {
            return null;
        }

        _pending = null;
        if (_versions is not { } versions)
        {
            return woken;
        }

        var stale = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
        for (var slot = 0; slot < _slots.Length && slot < _read.Length; slot++)
        {
            var read = _read[slot];
            stale.UnionWith(_slots[slot].IsDefault ? [] : _slots[slot].Where(key => woken.At is { } at
                ? versions.Invalidated(read, key) || (read < at && (woken.All || woken.Keys.Contains(key)))
                : !versions.Current(read, [key])));
        }

        return stale.Count == 0 ? null : new Invalidation(stale.ToImmutable(), false) { At = versions.Clock };
    }

    private static Invalidation Merge(Invalidation? pending, Invalidation invalidation) =>
        pending is null
            ? invalidation
            : new Invalidation(pending.Keys.Union(invalidation.Keys), pending.All || invalidation.All) { At = pending.At is { } before && invalidation.At is { } after ? Math.Max(before, after) : null };

    private async Task RunAsync(IAsyncEnumerable<Invalidation> invalidations, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var invalidation in invalidations.WithCancellation(cancellationToken))
            {
                if (!cancellationToken.IsCancellationRequested)
                {
                    _pending = Merge(_pending, invalidation);
                    await FlushAsync();
                }
            }
        }
        catch (Exception ended) when (ended is SignInRequiredException || (ended is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            if (ended is SignInRequiredException)
            {
                await _failed(ended);
            }
        }
    }
}
