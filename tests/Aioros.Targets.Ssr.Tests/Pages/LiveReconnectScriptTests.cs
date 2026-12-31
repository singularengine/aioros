using Aioros.Functions;
using Aioros.Pages;
using Aioros.Runtime.Caching;
using Aioros.Targets.Ssr.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Aioros.Targets.Ssr.Tests.Pages;

public sealed class LiveReconnectScriptTests
{
    private const string Watch = """
        (() => {
          Math.random = () => 0.5;
          window.opened = 0;
          window.refused = 0;
          const Source = EventSource;
          window.EventSource = class extends Source {
            constructor(...args) {
              super(...args);
              window.opened++;
              this.addEventListener("error", () => this.readyState === Source.CLOSED && window.refused++);
            }
          };
        })();
        """;

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-992")]
    public async Task APageReopensALiveStreamTheServerRefusedAfterAGrowingRandomWaitAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var inbox = new Inbox();
        await using var app = await inbox.HostAsync(cancellationToken);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var tab = await OpenAsync(browser, app, refusals: 2);
        await tab.WaitForFunctionAsync("() => window.refused === 1").WaitAsync(cancellationToken);
        app.Services.GetRequiredService<DataVersions>().Invalidate("sales");

        await tab.Clock.RunForAsync(499);
        var beforeFirst = await OpenedAsync(tab);
        await tab.Clock.RunForAsync(1);
        var atFirst = await OpenedAsync(tab);
        await tab.WaitForFunctionAsync("() => window.refused === 2").WaitAsync(cancellationToken);
        await tab.Clock.RunForAsync(999);
        var beforeSecond = await OpenedAsync(tab);
        await tab.Clock.RunForAsync(1);
        var atSecond = await OpenedAsync(tab);
        await tab.WaitForFunctionAsync("() => document.querySelector('.aioros-body p')?.textContent !== 'run 1'").WaitAsync(cancellationToken);

        Assert.Equal([1, 2, 2, 3], [beforeFirst, atFirst, beforeSecond, atSecond]);
        Assert.Equal(2, await tab.EvaluateAsync<int>("() => window.refused"));
        Assert.Equal("run " + inbox.Runs, await tab.TextContentAsync(".aioros-body p"));
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-993")]
    public async Task APageReopensARefusedLiveStreamWhenItIsShownAgainOrTheNetworkComesBackAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var inbox = new Inbox();
        await using var app = await inbox.HostAsync(cancellationToken);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var hidden = await OpenAsync(browser, app, refusals: 1);
        await hidden.WaitForFunctionAsync("() => window.refused === 1").WaitAsync(cancellationToken);
        await hidden.EvaluateAsync("() => { Object.defineProperty(document, 'hidden', { configurable: true, get: () => true }); document.dispatchEvent(new Event('visibilitychange')); }");
        await hidden.Clock.RunForAsync(30_000);
        var whileHidden = await OpenedAsync(hidden);
        await hidden.EvaluateAsync("() => { Object.defineProperty(document, 'hidden', { configurable: true, get: () => false }); document.dispatchEvent(new Event('visibilitychange')); }");
        var shown = await OpenedAsync(hidden);
        await hidden.WaitForFunctionAsync("() => document.documentElement.hasAttribute('data-aioros-live')").WaitAsync(cancellationToken);
        var online = await OpenAsync(browser, app, refusals: 1);
        await online.WaitForFunctionAsync("() => window.refused === 1").WaitAsync(cancellationToken);
        await online.EvaluateAsync("() => dispatchEvent(new Event('online'))");
        var back = await OpenedAsync(online);
        await online.WaitForFunctionAsync("() => document.documentElement.hasAttribute('data-aioros-live')").WaitAsync(cancellationToken);

        Assert.Equal([1, 2, 2], [whileHidden, shown, back]);
    }

    private static Task<int> OpenedAsync(IPage tab) => tab.EvaluateAsync<int>("() => window.opened");

    /// <summary>Opens the inbox in a tab of its own on a held clock, its stream refused <paramref name="refusals"/> times with <c>503</c>.</summary>
    private static async Task<IPage> OpenAsync(IBrowser browser, WebApplication app, int refusals)
    {
        var tab = await (await browser.NewContextAsync()).NewPageAsync();
        await tab.Clock.InstallAsync(new() { TimeDate = DateTime.UnixEpoch });
        await tab.Clock.PauseAtAsync(DateTime.UnixEpoch.AddMilliseconds(1024));
        await tab.AddInitScriptAsync(Watch);
        await tab.RouteAsync("**/plan/**", static route => route.FulfillAsync(new() { Status = 404 }));
        await tab.RouteAsync("**/inbox/live**", route => Interlocked.Decrement(ref refusals) >= 0
            ? route.FulfillAsync(new() { Status = 503, Headers = new Dictionary<string, string> { ["Retry-After"] = "1" }, Body = "Service Unavailable" })
            : route.ContinueAsync());
        await tab.GotoAsync(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First() + "/inbox");
        return tab;
    }

    /// <summary>A live page whose loader reads <c>sales</c> and counts its runs, served by a host of its own.</summary>
    private sealed class Inbox
    {
        private readonly Site _site = new();

        private int _runs;

        public int Runs => Volatile.Read(ref _runs);

        public async Task<WebApplication> HostAsync(CancellationToken cancellationToken)
        {
            var page = new PageDefinition("/inbox", "Pages/inbox/Page.axaml", static _ => throw new InvalidOperationException("A model with a loader is created from its data."), [], Live: true)
            {
                Loader = new LoaderDefinition(
                    (services, _, _) =>
                    {
                        services.GetRequiredService<IDataKeys>().Read("sales");
                        return ValueTask.FromResult(new LoaderOutcome("run " + Interlocked.Increment(ref _runs)));
                    },
                    static (_, data) => new Model((string)data!))
                {
                    Receive = static (model, data) => ((Model)model).Title = (string)data!,
                },
            };
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Services.AddSingleton(_site.Handler).AddSingleton(_site.Cache).AddSingleton(_site.Options).AddSingleton<DataVersions>().AddHttpContextAccessor();
            var app = builder.Build();
            app.MapAiorosPages([page]);
            await app.StartAsync(cancellationToken);
            return app;
        }
    }
}
