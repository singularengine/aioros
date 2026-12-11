using Aioros.Avalonia.Hosting;
using Aioros.Hosting;
using Aioros.Targets.Desktop.HotReload;
using Aioros.Targets.Desktop.Tests.Navigation;

namespace Aioros.Targets.Desktop.Tests.Hosting;

public sealed class FedSourcesTests(DesktopFixture fixture)
{
    private const string Source = "Pages/fed/Page.axaml";

    private static string Xaml(string marker) =>
        $"<UserControl xmlns=\"https://github.com/avaloniaui\"><TextBlock Text=\"{marker}\" /></UserControl>";

    [Fact]
    [Trait("AC", "DESIGN-11")]
    public void TheWebAppsSourceWatcherIsOffWhenAToolFeedsIt()
    {
        static bool Watches(params string[] args) =>
            AiorosHost.CreateBuilder(["--environment=Development", .. args], App()).Services.Any(static service => service.ImplementationType?.Name == "XamlWatcher");

        Assert.True(Watches());
        Assert.True(Watches("--" + AiorosHost.WatchSourcesSetting + "=true"));
        Assert.False(Watches("--" + AiorosHost.WatchSourcesSetting + "=false"));
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "DESIGN-12")]
    public async Task TheDesktopAppWatchesNoFilesWhenAToolFeedsItAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var project = Directory.CreateTempSubdirectory("aioros-fed-");
        try
        {
            var file = Path.Combine(project.FullName, "Pages", "fed", "Page.axaml");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            var page = DesktopFixture.Page("/fed", Source, static _ => new Reloaded());
            var sources = new XamlSources(typeof(DesktopFixture).Assembly, project.FullName);
            sources.Override(Source, Xaml("Fed"));

            var (fed, watched) = await fixture.OnUiAsync(async () =>
            {
                var (window, navigator) = DesktopFixture.Open(pages: [page], sources: sources);
                await navigator.NavigateAsync("/fed");
                var watched = await FirstAsync(new DesktopHotReload(window, navigator, sources, project.FullName), file, "Watched", code: false, cancellationToken);
                var fed = await FirstAsync(new DesktopHotReload(window, navigator, sources, project.FullName, watchFiles: false), file, "Fed", code: true, cancellationToken);
                window.Close();
                return (fed, watched);
            });

            Assert.Null(fed);
            Assert.Equal(Source, watched);
        }
        finally
        {
            project.Delete(recursive: true);
        }
    }

    private static async Task<string?> FirstAsync(DesktopHotReload reload, string file, string marker, bool code, CancellationToken cancellationToken)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var running = reload.RunAsync(stop.Token);
        await reload.Watching.WaitAsync(cancellationToken);
        var first = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        reload.Reloaded += (_, reloaded) => first.TrySetResult(reloaded.Source);
        var seen = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using (var observer = new FileSystemWatcher(Path.GetDirectoryName(file)!, "*.axaml") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size })
        {
            observer.Changed += (_, _) => seen.TrySetResult();
            observer.EnableRaisingEvents = true;
            await File.WriteAllTextAsync(file, Xaml(marker), cancellationToken);
            await seen.Task.WaitAsync(cancellationToken);
        }

        if (code)
        {
            DesktopCodeUpdates.UpdateApplication([typeof(Reloaded)]);
        }

        var source = await first.Task.WaitAsync(cancellationToken);
        await stop.CancelAsync();
        await running;
        return source;
    }

    private static AiorosApp App() => new([], static () => typeof(TestApp), typeof(DesktopFixture).Assembly, AppContext.BaseDirectory);
}
