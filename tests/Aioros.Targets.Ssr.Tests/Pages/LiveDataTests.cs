using System.Collections.Concurrent;
using System.Net.ServerSentEvents;
using System.Security.Claims;
using Aioros.Functions;
using Aioros.Pages;
using Aioros.Runtime.Caching;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Live;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Ssr.Tests.Pages;

public sealed class LiveDataTests
{
    private const string Contract = "c1";

    private const string Sales = "Pages/live/Page.axaml:0";

    private static readonly string SalesView = "&view=" + Uri.EscapeDataString(Sales) + ":sales";

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-466")]
    public async Task TheInstalledAppsStreamMergesTheInvalidationsOfTheServersWindowAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var clock = new TimerClock();
        await using var app = await StartAsync(new SsrOptions { LiveHeartbeat = TimeSpan.Zero, LiveWindow = TimeSpan.FromMilliseconds(100) }, clock: clock);
        var versions = app.Services.GetRequiredService<DataVersions>();
        await using var events = await OpenAsync(app, "/_live?keys=a,b,c", token);

        versions.Invalidate("a");
        var window = await clock.Timers.Reader.ReadAsync(token);
        clock.Advance(TimeSpan.FromMilliseconds(40));
        versions.Invalidate("b");
        clock.Advance(TimeSpan.FromMilliseconds(60));
        var first = await events.NextAsync();
        versions.Invalidate("c");
        await clock.Timers.Reader.ReadAsync(token);
        clock.Advance(TimeSpan.FromMilliseconds(100));
        var second = await events.NextAsync();

        Assert.Equal(TimeSpan.FromMilliseconds(100), window);
        Assert.Equal([("keys", "a,b"), ("keys", "c")], [first, second]);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-468")]
    public async Task ADataEventCarriesASmallViewsResultsAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var runs = new ConcurrentQueue<string>();
        await using var app = await StartAsync(new SsrOptions { LiveHeartbeat = TimeSpan.Zero }, Live(runs));
        var versions = app.Services.GetRequiredService<DataVersions>();
        await using var events = await OpenAsync(app, "/_live?as=Ada&keys=sales&page=%2Flive" + SalesView, token, Contract);

        versions.Invalidate("sales");
        var data = await events.NextAsync();
        var keys = await events.NextAsync();

        Assert.Equal(("data", "{\"views\":{\"" + Sales + "\":{\"data\":\"sales 1 for Ada\",\"keys\":[\"sales\"]}}}"), data);
        Assert.Equal(("keys", "sales"), keys);
        Assert.Equal(["sales for Ada, in its own scope"], runs);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-469")]
    public async Task AResultOverTheLimitOrRefusedGoesAsKeysOnlyAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var runs = new ConcurrentQueue<string>();
        var guarded = Live(runs) with { Access = [new PageAccess(null, "owner")] };
        await using var small = await StartAsync(new SsrOptions { LiveHeartbeat = TimeSpan.Zero, LiveDataBytes = 40 }, Live(runs));
        await using var off = await StartAsync(new SsrOptions { LiveHeartbeat = TimeSpan.Zero, LiveDataBytes = 0 }, Live(runs));
        await using var refusing = await StartAsync(new SsrOptions { LiveHeartbeat = TimeSpan.Zero }, guarded);

        async Task<(string Type, string Data)> FirstAsync(WebApplication app)
        {
            await using var events = await OpenAsync(app, "/_live?as=Ada&keys=sales&page=%2Flive" + SalesView, token, Contract);
            app.Services.GetRequiredService<DataVersions>().Invalidate("sales");
            return await events.NextAsync();
        }

        var oversized = await FirstAsync(small);
        var disabled = await FirstAsync(off);
        var refused = await FirstAsync(refusing);

        Assert.Equal([("keys", "sales"), ("keys", "sales"), ("keys", "sales")], [oversized, disabled, refused]);
        Assert.Equal(["sales for Ada, in its own scope"], runs);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-470")]
    public async Task AStreamNamingWhatTheServerDoesNotKnowGetsKeysOnlyAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var runs = new ConcurrentQueue<string>();
        await using var app = await StartAsync(new SsrOptions { LiveHeartbeat = TimeSpan.Zero }, Live(runs));
        var versions = app.Services.GetRequiredService<DataVersions>();
        var streams = new[]
        {
            await OpenAsync(app, "/_live?keys=sales&page=%2Fnowhere" + SalesView, token, Contract),
            await OpenAsync(app, "/_live?keys=sales&page=%2Flive&view=" + Uri.EscapeDataString("Pages/live/Page.axaml:9") + ":sales", token, Contract),
            await OpenAsync(app, "/_live?keys=sales&page=%2Flive" + SalesView, token, "c0"),
            await OpenAsync(app, "/_live?keys=sales&page=%2Flive" + SalesView, token),
        };

        versions.Invalidate("sales");
        var first = new List<(string, string)>();
        foreach (var events in streams)
        {
            first.Add(await events.NextAsync());
            await events.DisposeAsync();
        }

        Assert.All(first, static answer => Assert.Equal(("keys", "sales"), answer));
        Assert.Empty(runs);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-471")]
    public async Task AStreamNamingAViewSeveralTimesReadsItOnceAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var runs = new ConcurrentQueue<string>();
        await using var app = await StartAsync(new SsrOptions { LiveHeartbeat = TimeSpan.Zero }, Live(runs));
        var versions = app.Services.GetRequiredService<DataVersions>();
        await using var events = await OpenAsync(app, "/_live?as=Ada&keys=sales&page=%2Flive" + string.Concat(Enumerable.Repeat(SalesView, 5)), token, Contract);

        versions.Invalidate("sales");
        var data = await events.NextAsync();
        var keys = await events.NextAsync();

        Assert.Equal("data", data.Type);
        Assert.Equal(("keys", "sales"), keys);
        Assert.Equal(["sales for Ada, in its own scope"], runs);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-610")]
    public async Task TheInstalledAppsStreamAnnouncesTheLivePageItWatchesWithItsUserAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var bus = new Aioros.Runtime.Events.EventBus();
        await using var app = await StartAsync(new SsrOptions { LiveHeartbeat = TimeSpan.Zero }, Live(new ConcurrentQueue<string>()), bus: bus);
        await using var seen = bus.SubscribeAsync<object>(token).GetAsyncEnumerator(token);
        foreach (var address in new[] { "/_live?as=Ada&keys=sales&page=%2Fnowhere", "/_live?as=Ada&keys=sales" })
        {
            await (await OpenAsync(app, address, token)).DisposeAsync();
        }

        var events = await OpenAsync(app, "/_live?as=Ada&keys=sales&page=%2Flive%3Ftab%3D2", token);
        Assert.True(await seen.MoveNextAsync());
        var opened = seen.Current;
        await events.DisposeAsync();
        Assert.True(await seen.MoveNextAsync());
        var closed = seen.Current;

        var open = Assert.IsType<LivePageOpened>(opened);
        var close = Assert.IsType<LivePageClosed>(closed);
        Assert.Equal(("/live", null, "Ada"), (open.Path, open.Model, open.User?.Identity?.Name));
        Assert.Equal(("/live", null), (close.Path, close.Model));
        Assert.Same(open.User, close.User);
    }

    private static PageDefinition Live(ConcurrentQueue<string> runs)
    {
        var count = 0;
        return new PageDefinition("/live", "Pages/live/Page.axaml", static _ => null, [], Live: true)
        {
            DataContract = Contract,
            Views =
            [
                new ViewInstance(Sales, 0, new ViewDefinition("Views/Sales.axaml", static _ => null)
                {
                    Loader = new LoaderDefinition(
                        (services, request, _) =>
                        {
                            services.GetRequiredService<IDataKeys>().Read("sales");
                            var name = request.User.Identity?.Name ?? "nobody";
                            var scope = services.GetRequiredService<ScopeMarker>().Stream ? "in the stream's scope" : "in its own scope";
                            runs.Enqueue($"sales for {name}, {scope}");
                            return ValueTask.FromResult(new LoaderOutcome($"sales {Interlocked.Increment(ref count)} for {name}"));
                        },
                        static (_, _) => null)
                    {
                        Write = static (writer, data) => writer.WriteStringValue((string?)data),
                        Read = static element => element.GetString(),
                    },
                }),
            ],
        };
    }

    private static async Task<WebApplication> StartAsync(SsrOptions options, PageDefinition? page = null, TimeProvider? clock = null, Aioros.Events.IEventBus? bus = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<DataVersions>().AddSingleton(options).AddScoped<ScopeMarker>().AddAuthorization();
        if (clock is not null)
        {
            builder.Services.AddSingleton(clock);
        }

        if (bus is not null)
        {
            builder.Services.AddSingleton(bus);
        }

        var app = builder.Build();
        app.Use((http, next) =>
        {
            http.RequestServices.GetRequiredService<ScopeMarker>().Stream = true;
            if (http.Request.Query["as"].ToString() is { Length: > 0 } user)
            {
                http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, user), new Claim(ClaimTypes.Role, user)], "test"));
            }

            return next(http);
        });
        app.MapLiveKeys(page is null ? [] : [page]);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private static async Task<Events> OpenAsync(WebApplication app, string address, CancellationToken token, string? contract = null)
    {
        var client = app.GetTestClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(address, UriKind.Relative));
        if (contract is not null)
        {
            request.Headers.Add("X-Aioros-Contract", contract);
        }

        var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        var events = new Events(client, response, SseParser.Create(await response.Content.ReadAsStreamAsync(token)).EnumerateAsync(token).GetAsyncEnumerator(token));
        Assert.Equal("open", (await events.NextAsync()).Type);
        return events;
    }

    private sealed class ScopeMarker
    {
        public bool Stream { get; set; }
    }

    private sealed class Events(HttpClient client, HttpResponseMessage response, IAsyncEnumerator<SseItem<string>> events) : IAsyncDisposable
    {
        public async Task<(string Type, string Data)> NextAsync() => await events.MoveNextAsync() ? (events.Current.EventType, events.Current.Data) : default;

        public async ValueTask DisposeAsync()
        {
            await events.DisposeAsync();
            response.Dispose();
            client.Dispose();
        }
    }
}
