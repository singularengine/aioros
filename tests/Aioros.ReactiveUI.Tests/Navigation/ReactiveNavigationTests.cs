using Aioros.Avalonia.Commands;
using Aioros.ReactiveUI.Tests.Models;
using Aioros.Runtime.Pages;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.ReactiveUI.Tests.Navigation;

public sealed class ReactiveNavigationTests
{
    [Fact]
    [Trait("AC", "REACTIVE-02")]
    public async Task RouterNavigationsGoToTheMappedRouteAsync()
    {
        await using var site = new ReactiveSite();
        var (scope, models) = await site.OpenAsync(ReactiveSite.Page<StoreViewModel>("/store"));
        await using var _ = scope;
        var store = (StoreViewModel)models[^1]!;

        await AwaitedCommands.RunAsync(store.OpenAlbum, 7);
        var album = Navigator(scope).Requested;
        await AwaitedCommands.RunAsync(store.Search, null);

        Assert.Same(scope.ServiceProvider.GetRequiredService<global::ReactiveUI.IScreen>(), store.HostScreen);
        Assert.Equal(("/albums/7", "/search"), (album, Navigator(scope).Requested));
    }

    [Fact]
    [Trait("AC", "REACTIVE-03")]
    public async Task UnmappedViewModelsStayOnTheirRouterAsync()
    {
        await using var site = new ReactiveSite();
        var (scope, models) = await site.OpenAsync(ReactiveSite.Page<StoreViewModel>("/store"));
        await using var _ = scope;
        var store = (StoreViewModel)models[^1]!;

        await AwaitedCommands.RunAsync(store.Lose, null);

        Assert.IsType<LostViewModel>(store.HostScreen.Router.NavigationStack[^1]);
        Assert.Null(Navigator(scope).Requested);
    }

    [Fact]
    [Trait("AC", "REACTIVE-09")]
    public async Task NavigateBackGoesBackToThePageTheVisitorCameFromAsync()
    {
        await using var site = new ReactiveSite();
        var (scope, models) = await site.OpenAsync(ReactiveSite.Page<StoreViewModel>("/albums/3"), "/store");
        await using var _ = scope;
        var (fresh, freshModels) = await site.OpenAsync(ReactiveSite.Page<StoreViewModel>("/albums/3"));
        await using var __ = fresh;
        var store = (StoreViewModel)models[^1]!;
        var router = store.HostScreen.Router;

        var (canGoBack, current, loaded) = (Latest(router.NavigateBack.CanExecute), router.NavigationStack[^1], Navigator(scope).Requested);
        await AwaitedCommands.RunAsync(router.NavigateBack, null);
        var alone = (StoreViewModel)freshModels[^1]!;

        Assert.True(canGoBack);
        Assert.Same(store, current);
        Assert.Null(loaded);
        Assert.Equal(("/store", true), (Navigator(scope).Requested, Navigator(scope).RequestedBack));
        Assert.False(Latest(alone.HostScreen.Router.NavigateBack.CanExecute));
        Assert.Equal([alone], alone.HostScreen.Router.NavigationStack);
    }

    [Fact]
    [Trait("AC", "REACTIVE-05")]
    public async Task ScreensHoldThePageViewModelAsync()
    {
        await using var site = new ReactiveSite();
        var (scope, models) = await site.OpenAsync(ReactiveSite.Page<StoreViewModel, ShellViewModel>("/store"));
        await using var _ = scope;
        var shell = (ShellViewModel)models[0]!;
        var store = (StoreViewModel)models[1]!;

        var stack = shell.Router.NavigationStack.ToList();
        var loaded = Navigator(scope).Requested;
        await AwaitedCommands.RunAsync(shell.OpenAlbum, 5);

        Assert.Equal([store], stack);
        Assert.Equal([store], store.HostScreen.Router.NavigationStack.Take(1));
        Assert.Null(loaded);
        Assert.Equal("/albums/5", Navigator(scope).Requested);
    }

    private static bool Latest(IObservable<bool> values)
    {
        var latest = new Latest();
        using (values.Subscribe(latest))
        {
            return latest.Value ?? throw new InvalidOperationException("The observable gave no current value.");
        }
    }

    private static PageNavigator Navigator(AsyncServiceScope scope) => scope.ServiceProvider.GetRequiredService<PageNavigator>();
}

internal sealed class Latest : IObserver<bool>
{
    public bool? Value { get; private set; }

    public void OnCompleted()
    {
    }

    public void OnError(Exception error) => throw error;

    public void OnNext(bool value) => Value = value;
}
