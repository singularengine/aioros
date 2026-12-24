using System.Collections.Immutable;
using Aioros.Pages;
using Aioros.Runtime.Caching;
using Aioros.Runtime.Pages;
using Aioros.Runtime.SignIn;
using Avalonia.Controls;

namespace Aioros.Targets.Desktop.Navigation;

/// <summary>
/// The watch of the live page the navigator shows: one at a time, on the keys its loaders read, started when the page is
/// shown, started again when those keys change, and stopped when the navigator leaves it, as Phoenix LiveView subscribes
/// in <c>mount</c> and unsubscribes with its process. The navigator owns it on the UI thread, where the invalidations
/// arrive. The installed app's stream reconnects as the app's <see cref="LiveReconnection"/> says (one from its services,
/// or one on its clock), woken when the window is reactivated or the network becomes available; a refusal that asks for a
/// sign-in goes to the navigator's failures, as a refused load does. Closing the window stops the watch and announces
/// the page it showed as closed.
/// </summary>
internal sealed class LiveViews
{
    private readonly ILiveKeys? _source;

    private readonly Func<Exception, Task> _failed;

    private Action? _stop;

    private ImmutableArray<string> _keys = [];

    private string? _shown;

    private readonly Aioros.Events.IEventBus? _bus;

    private LivePageOpened? _opened;

    public LiveViews(IServiceProvider services, Window window, Func<Exception, Task> failed)
    {
        _bus = services.GetService(typeof(Aioros.Events.IEventBus)) as Aioros.Events.IEventBus;
        var reconnection = services.GetService(typeof(LiveReconnection)) as LiveReconnection
            ?? new LiveReconnection(services.GetService(typeof(TimeProvider)) as TimeProvider ?? TimeProvider.System);
        _source = ILiveKeys.For(services, reconnection);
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

    /// <summary>
    /// Watches the keys a live page's loaders read, naming its views so the server may send their small answers, unless it
    /// already watches them for the same request; any other page watches nothing.
    /// </summary>
    public void Follow(PageDefinition? page, PageRequest? request, ImmutableArray<ImmutableArray<string>> keys, Func<Invalidation, Task> refresh)
    {
        var wanted = _source is not null && page is { Live: true } && request is not null ? PageKeys.All(keys) : [];
        var shown = request is null ? null : RemoteLoaderResults.Address(request);
        if (_stop is not null && wanted.SequenceEqual(_keys, StringComparer.Ordinal) && shown == _shown)
        {
            return;
        }

        Stop();
        if (_source is null || wanted.IsEmpty)
        {
            return;
        }

        var watching = new CancellationTokenSource();
        (_keys, _shown, _stop) = (wanted, shown, () =>
        {
            watching.Cancel();
            watching.Dispose();
        });
        _ = RunAsync(_source.WatchAsync(page!, request!, keys, watching.Token), refresh, _failed, watching.Token);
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
        _stop?.Invoke();
        (_stop, _keys, _shown) = (null, [], null);
    }

    private static async Task RunAsync(IAsyncEnumerable<Invalidation> invalidations, Func<Invalidation, Task> refresh, Func<Exception, Task> failed, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var invalidation in invalidations.WithCancellation(cancellationToken))
            {
                await refresh(invalidation);
            }
        }
        catch (Exception ended) when (ended is SignInRequiredException || (ended is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            if (ended is SignInRequiredException)
            {
                await failed(ended);
            }
        }
    }
}
