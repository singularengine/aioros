using System.Collections.Immutable;
using System.Collections.Specialized;
using Aioros.Navigation;
using Aioros.Pages;
using Aioros.ReactiveUI.Navigation;
using ReactiveUI;

namespace Aioros.ReactiveUI.Activation;

/// <summary>
/// The ReactiveUI view models of one page, scoped like its models: one per request on the web, one per page shown on the
/// desktop. It activates each view model once when the page creates it and deactivates it when the scope ends, watches
/// every <see cref="RoutingState"/> of the page so a navigation goes to the route of the view model navigated to through
/// the page's navigator, and puts the page's routable view model on those routing states as their current one, above the
/// page the visitor came from, so <c>NavigateBack</c> goes back to it as a ReactiveUI window's back stack does. A view model
/// no route maps stays on its router, which ReactiveUI's <c>RoutedViewHost</c> shows in the page (AIOROSRX002 reports
/// it at build time: the web shows it only in the answer to the post that navigated, since no address holds it).
/// </summary>
public sealed class ReactivePage(INavigator navigator, ReactiveRoutes routes, ReactiveViewModels viewModels) : IModelLifecycle, IDisposable
{
    private ImmutableHashSet<object> _seen = ImmutableHashSet.Create<object>(ReferenceEqualityComparer.Instance);
    private ImmutableList<IDisposable> _ends = [];
    private ImmutableList<RoutingState> _routers = [];
    private string? _referrer;
    private int _showing;

    public ValueTask CreatedAsync(object model, PageRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(request);
        Volatile.Write(ref _referrer, request.Referrer);
        if (ImmutableInterlocked.Update(ref _seen, static (seen, model) => seen.Add(model), model) && viewModels.Attach(model, this) is { } end)
        {
            Keep(end);
        }

        return ValueTask.CompletedTask;
    }

    /// <summary>Follows the navigations of a routing state until the page ends.</summary>
    public void Watch(RoutingState? router)
    {
        if (router is null || !ImmutableInterlocked.Update(ref _routers, static (routers, router) => routers.Contains(router) ? routers : routers.Add(router), router))
        {
            return;
        }

        var stack = router.NavigationStack;
        NotifyCollectionChangedEventHandler handler = (_, change) => Navigated(stack, change);
        stack.CollectionChanged += handler;
        Keep(new Unwatch(stack, handler));
    }

    /// <summary>
    /// Makes a routable view model the current one of every routing state the page watches, without navigating, above the
    /// page the visitor came from when the target knows it.
    /// </summary>
    public void Show(IRoutableViewModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var referrer = Volatile.Read(ref _referrer);
        Interlocked.Increment(ref _showing);
        try
        {
            foreach (var stack in Volatile.Read(ref _routers).Select(router => router.NavigationStack))
            {
                stack.Clear();
                if (referrer is not null)
                {
                    stack.Add(new PreviousPage(referrer));
                }

                stack.Add(model);
            }
        }
        finally
        {
            Interlocked.Decrement(ref _showing);
        }
    }

    public void Dispose()
    {
        foreach (var end in Interlocked.Exchange(ref _ends, []).Reverse())
        {
            end.Dispose();
        }
    }

    private void Keep(IDisposable end) => ImmutableInterlocked.Update(ref _ends, static (ends, end) => ends.Add(end), end);

    private void Navigated(IList<IRoutableViewModel> stack, NotifyCollectionChangedEventArgs change)
    {
        if (Volatile.Read(ref _showing) > 0)
        {
            return;
        }

        if (change.Action == NotifyCollectionChangedAction.Remove && stack is [.., PreviousPage previous])
        {
            _ = navigator.NavigateAsync(new NavigationRequest(previous.Path) { Back = true }, CancellationToken.None).AsTask();
        }
        else if (change.Action == NotifyCollectionChangedAction.Add && change.NewItems is { Count: 1 } added && added[0] is IRoutableViewModel target && routes.PathOf(target) is { } path)
        {
            _ = navigator.NavigateAsync(new NavigationRequest(path), CancellationToken.None).AsTask();
        }
    }

    private sealed class Unwatch(INotifyCollectionChanged stack, NotifyCollectionChangedEventHandler handler) : IDisposable
    {
        public void Dispose() => stack.CollectionChanged -= handler;
    }
}
