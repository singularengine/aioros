using System.Collections.Concurrent;
using Aioros.Functions;
using Aioros.Navigation;
using Aioros.Pages;
using Aioros.Runtime.Caching;
using Aioros.Runtime.Pages;
using Aioros.Targets.Desktop.Tests.Views;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Desktop.Tests.Navigation;

public sealed class LiveLoadTests(DesktopFixture fixture)
{
    private const string Keyed = "Pages/keyed/Page.axaml";

    [Fact(Timeout = 60_000)]
    [Trait("AC", "DESKTOP-167")]
    public async Task AnInvalidationDuringALoadRefreshesTheLivePageOnceAfterItAsync()
    {
        var (loads, refreshes) = await DuringRevalidationAsync(TestContext.Current.CancellationToken, "sales");

        Assert.Equal(("page 2", "a 3", "b 2", "c 3"), loads);
        Assert.Equal(2, refreshes);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "DESKTOP-168")]
    public async Task AChangeBetweenThePagesReadAndItsWatchsStartRefreshesTheLivePageAsync()
    {
        var bound = TestContext.Current.CancellationToken;
        var probe = new Probe();
        await using var services = Services();
        var versions = services.GetRequiredService<DataVersions>();

        var (loads, refreshes) = await fixture.OnUiAsync(async () =>
        {
            var (window, navigator) = DesktopFixture.Open(services: services, pages: [probe.Page()]);
            var refreshes = 0;
            navigator.LiveRefreshed += (_, _) => refreshes++;
            probe.Hold("a");
            var navigating = navigator.NavigateAsync("/live", bound);
            await probe.Entered.Task.WaitAsync(bound);
            versions.Invalidate("sales");
            var refreshed = DesktopLiveTests.NextRefreshAsync(navigator, bound);
            probe.Release();
            await navigating;
            await refreshed;
            await SentinelAsync(navigator, versions, bound);
            window.Close();
            return (probe.Counts(), refreshes);
        });

        Assert.Equal(("page 1", "a 2", "b 1", "c 2"), loads);
        Assert.Equal(2, refreshes);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "DESKTOP-169")]
    public async Task ManyInvalidationsDuringALoadMakeOneRefreshAsync()
    {
        var (loads, refreshes) = await DuringRevalidationAsync(TestContext.Current.CancellationToken, "sales", "other", "sales");

        Assert.Equal(("page 2", "a 3", "b 3", "c 3"), loads);
        Assert.Equal(2, refreshes);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "DESKTOP-170")]
    public async Task AnInvalidationOfAKeyThePageDoesNotReadDuringALoadRefreshesNothingAsync()
    {
        var (loads, refreshes) = await DuringRevalidationAsync(TestContext.Current.CancellationToken, "unrelated");

        Assert.Equal(("page 2", "a 2", "b 2", "c 3"), loads);
        Assert.Equal(1, refreshes);
    }

    /// <summary>
    /// Shows the live page, invalidates <paramref name="keys"/> while the page command's revalidation holds its loaders,
    /// then lets it end once the test's own watch, started after the window's, has received them and the window's UI thread
    /// has run what it queued; once the refresh they asked for is done, invalidates the key only view C reads and waits for
    /// that refresh, so anything else still on its way has shown by then.
    /// </summary>
    private async Task<((string, string, string, string) Loads, int Refreshes)> DuringRevalidationAsync(CancellationToken bound, params string[] keys)
    {
        var probe = new Probe();
        await using var services = Services();
        var versions = services.GetRequiredService<DataVersions>();
        var reads = keys.Any(key => key is "sales" or "other");

        return await fixture.OnUiAsync(async () =>
        {
            var (window, navigator) = DesktopFixture.Open(services: services, pages: [probe.Page()]);
            await navigator.NavigateAsync("/live", bound);
            var refreshes = 0;
            navigator.LiveRefreshed += (_, _) => refreshes++;
            await using var seen = versions.WatchAsync(bound).GetAsyncEnumerator(bound);
            probe.Hold("page");
            var settled = DesktopViewCommandTests.NextSettledAsync(navigator, bound);
            DesktopViewCommandTests.Press(window, "Page save", 0);
            await probe.Entered.Task.WaitAsync(bound);
            foreach (var key in keys)
            {
                versions.Invalidate(key);
            }

            var received = new HashSet<string>(StringComparer.Ordinal);
            while (!received.IsSupersetOf(keys) && await seen.MoveNextAsync())
            {
                received.UnionWith(seen.Current.Keys);
            }

            await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background, bound);
            var refreshed = reads ? DesktopLiveTests.NextRefreshAsync(navigator, bound) : Task.CompletedTask;
            probe.Release();
            await settled;
            await refreshed;
            await SentinelAsync(navigator, versions, bound);
            window.Close();
            return (probe.Counts(), refreshes);
        });
    }

    private static async Task SentinelAsync(Targets.Desktop.Navigation.DesktopNavigator navigator, DataVersions versions, CancellationToken bound)
    {
        var refreshed = DesktopLiveTests.NextRefreshAsync(navigator, bound);
        versions.Invalidate("tail");
        await refreshed;
    }

    private static ServiceProvider Services() =>
        new ServiceCollection()
            .AddSingleton<DataVersions>()
            .AddScoped<PageNavigator>()
            .AddScoped<INavigator>(static services => services.GetRequiredService<PageNavigator>())
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

    /// <summary>The loaders of a live page and its views A, B and C, which read <c>sales</c>, <c>other</c> and <c>tail</c>, one of them held once after its read.</summary>
    private sealed class Probe
    {
        private readonly ConcurrentDictionary<string, int> _counts = new(StringComparer.Ordinal);

        private string? _held;

        private TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Entered { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Hold(string name) => (_held, _gate, Entered) = (name, new(TaskCreationOptions.RunContinuationsAsynchronously), new(TaskCreationOptions.RunContinuationsAsynchronously));

        public void Release() => _gate.TrySetResult();

        public (string, string, string, string) Counts() => (Count("page"), Count("a"), Count("b"), Count("c"));

        private string Count(string name) => name + " " + _counts.GetValueOrDefault(name);

        public PageDefinition Page() =>
            new("/live", Keyed, Unreachable, [new LayoutDefinition("Pages/Layout.axaml", static _ => null)], Live: true)
            {
                Loader = Loader("page", null),
                Views = [View(2, "a", "sales"), View(3, "b", "other"), View(4, "c", "tail")],
            };

        private ViewInstance View(int position, string name, string reads) =>
            new(Keyed + ":0." + position, 1, new ViewDefinition("Views/Saver.axaml", Unreachable) { Type = static () => typeof(Saver), Loader = Loader(name, reads) });

        private LoaderDefinition Loader(string name, string? reads) => new(
            async (services, _, _) =>
            {
                var count = _counts.AddOrUpdate(name, 1, static (_, count) => count + 1);
                if (reads is not null)
                {
                    services.GetRequiredService<IDataKeys>().Read(reads);
                }

                if (Interlocked.CompareExchange(ref _held, null, name) == name)
                {
                    Entered.TrySetResult();
                    await _gate.Task;
                }

                return new LoaderOutcome(new ItemData(name + " " + count));
            },
            static (_, data) => new Saving((ItemData)data!, null))
        {
            Receive = static (model, data) => ((Saving)model).Receive((ItemData)data!),
        };

        private static object? Unreachable(IServiceProvider services) => throw new InvalidOperationException("A view model with a loader is created from its data.");
    }
}
