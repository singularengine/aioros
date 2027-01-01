using System.Net;
using System.Net.ServerSentEvents;
using System.Security.Claims;
using Aioros.Functions;
using Aioros.Pages;
using Aioros.Runtime.Caching;
using Aioros.Runtime.Pages;
using Aioros.Targets.Ssr.Live;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Ssr.Tests.Pages;

public sealed class LiveKeyTests
{
    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-115")]
    public async Task InvalidatedKeysRerunTheLoadersThatReadThemAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var site = new Site();
        site.Engine.Plan = ViewKeyTests.Plan;
        var counts = new ViewKeyTests.Counts();
        await using var services = Services();
        var versions = services.GetRequiredService<DataVersions>();
        var stream = new SignalStream();
        using var abort = new CancellationTokenSource();
        var http = Site.Http(body: stream);
        http.RequestServices = services.CreateScope().ServiceProvider;
        http.Request.Path = "/board/live";
        http.RequestAborted = abort.Token;

        var live = LiveUpdates.StreamAsync(http, ViewKeyTests.Board(counts, "sales"), site.Handler);
        await stream.Writes.ReadAsync(token);
        var loaded = string.Join(",", counts.Loads);
        versions.Invalidate("issue:7");
        var one = await stream.Writes.ReadAsync(token);
        var afterOne = string.Join(",", counts.Loads.Skip(7));
        versions.Invalidate("issues");
        var issues = await stream.Writes.ReadAsync(token);
        versions.Invalidate("nobody");
        versions.Invalidate("other");
        var other = await stream.Writes.ReadAsync(token);
        var afterOther = string.Join(",", counts.Loads.Skip(7));
        versions.Invalidate("sales");
        var page = await stream.Writes.ReadAsync(token);
        var afterPage = string.Join(",", counts.Loads.Skip(7));
        await abort.CancelAsync();
        await live;

        Assert.Equal("layout 1,page 1,a 1,b 1,c 1,d 1,e 1", loaded);
        Assert.Equal("d 2", afterOne);
        Assert.StartsWith($"event: views\ndata: <div data-aioros-view=\"{ViewKeyTests.Key("d")}\"", one, StringComparison.Ordinal);
        Assert.Contains("<b>d 2</b>", one, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>a 1</b>", one, StringComparison.Ordinal);
        Assert.Contains("<b>a 2</b>", issues, StringComparison.Ordinal);
        Assert.StartsWith($"event: views\ndata: <div data-aioros-view=\"{ViewKeyTests.Key("b")}\"", other, StringComparison.Ordinal);
        Assert.Equal("d 2,a 2,b 2", afterOther);
        Assert.Equal("d 2,a 2,b 2,layout 2,page 2", afterPage);
        Assert.StartsWith("data: <h1>layout 2</h1>", page, StringComparison.Ordinal);
        Assert.Contains("<b>d 2</b>", page, StringComparison.Ordinal);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-116")]
    public async Task EachConnectionRerunsItsLoadersWithItsOwnUserAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var site = new Site();
        var runs = new System.Collections.Concurrent.ConcurrentDictionary<string, int>(StringComparer.Ordinal);
        var page = new PageDefinition("/inbox", "Pages/inbox/Page.axaml", static _ => throw new InvalidOperationException("A model with a loader is created from its data."), [], Live: true)
        {
            Loader = new LoaderDefinition(
                (services, request, _) =>
                {
                    services.GetRequiredService<IDataKeys>().Read("sales");
                    var name = request.User?.Identity?.Name ?? "nobody";
                    return ValueTask.FromResult(new LoaderOutcome($"{name}, run {runs.AddOrUpdate(name, 1, static (_, count) => count + 1)}"));
                },
                static (_, data) => new Model((string)data!))
            {
                Receive = static (model, data) => ((Model)model).Title = (string)data!,
            },
        };
        await using var services = Services();
        var versions = services.GetRequiredService<DataVersions>();
        using var abort = new CancellationTokenSource();
        (Task Live, SignalStream Stream) Open(string user)
        {
            var stream = new SignalStream();
            var http = Site.Http(body: stream);
            http.RequestServices = services.CreateScope().ServiceProvider;
            http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, user)], "test"));
            http.Request.Path = "/inbox/live";
            http.RequestAborted = abort.Token;
            return (LiveUpdates.StreamAsync(http, page, site.Handler), stream);
        }

        var ada = Open("Ada");
        var grace = Open("Grace");
        await ada.Stream.Writes.ReadAsync(token);
        await grace.Stream.Writes.ReadAsync(token);
        versions.Invalidate("sales");
        var forAda = await ada.Stream.Writes.ReadAsync(token);
        var forGrace = await grace.Stream.Writes.ReadAsync(token);
        await abort.CancelAsync();
        await Task.WhenAll(ada.Live, grace.Live);

        Assert.Equal("data: <p>Ada, run 2</p>\n\n", forAda);
        Assert.Equal("data: <p>Grace, run 2</p>\n\n", forGrace);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-117")]
    public async Task TheInstalledAppsStreamCarriesOnlyItsInvalidatedKeysAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<DataVersions>();
        await using var app = builder.Build();
        app.MapLiveKeys();
        await app.StartAsync(token);
        var versions = app.Services.GetRequiredService<DataVersions>();
        using var client = app.GetTestClient();

        using var response = await client.GetAsync(new Uri(LiveSealing.Sealed(versions, "/_live?keys=sales,issue%3A7"), UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, token);
        var events = SseParser.Create(await response.Content.ReadAsStreamAsync(token)).EnumerateAsync(token).GetAsyncEnumerator(token);
        async Task<(string Type, string Data)> NextAsync() => await events.MoveNextAsync() ? (events.Current.EventType, events.Current.Data) : default;
        var open = await NextAsync();
        versions.Invalidate("other");
        versions.Invalidate("sales");
        var sales = await NextAsync();
        versions.Invalidate("issue:7");
        var issue = await NextAsync();
        versions.InvalidateAll();
        var all = await NextAsync();
        await events.DisposeAsync();
        using var none = await client.GetAsync(new Uri("/_live", UriKind.Relative), token);
        using var many = await client.GetAsync(new Uri("/_live?keys=" + string.Join(',', Enumerable.Range(0, 257)), UriKind.Relative), token);

        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("open", open.Type);
        Assert.Equal(("keys", "sales"), sales);
        Assert.Equal(("keys", "issue%3A7"), issue);
        Assert.Equal(("keys", "issue%3A7,sales"), all);
        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest), (none.StatusCode, many.StatusCode));
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-1005")]
    public async Task TheInstalledAppsStreamOpenedAfterItsKeysChangedSendsThemAtOnceAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<DataVersions>();
        await using var app = builder.Build();
        app.MapLiveKeys();
        await app.StartAsync(token);
        var versions = app.Services.GetRequiredService<DataVersions>();
        using var client = app.GetTestClient();
        var read = versions.Stamp;
        versions.Invalidate("sales");

        async Task<(string Type, string Data)[]> FirstAsync(string? at)
        {
            using var response = await client.GetAsync(new Uri(LiveSealing.Sealed(versions, "/_live?keys=sales,other") + (at is null ? string.Empty : "&_at=" + Uri.EscapeDataString(at)), UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, token);
            await using var events = SseParser.Create(await response.Content.ReadAsStreamAsync(token)).EnumerateAsync(token).GetAsyncEnumerator(token);
            await events.MoveNextAsync();
            var open = (events.Current.EventType, events.Current.Data);
            var first = events.MoveNextAsync().AsTask();
            versions.Invalidate("other");
            await first;
            return [(open.EventType, open.Data.Length == 0 ? string.Empty : "epoch"), (events.Current.EventType, events.Current.Data)];
        }

        var sent = await FirstAsync(read);
        var elsewhere = await FirstAsync("0123456789abcdef.0");
        var unreadable = await FirstAsync(versions.Epoch + ".x");
        var current = await FirstAsync(versions.Stamp);
        var none = await FirstAsync(null);

        Assert.Equal([("open", "epoch"), ("keys", "sales")], sent);
        Assert.Equal([("open", "epoch"), ("keys", "other,sales")], elsewhere);
        Assert.Equal([("open", "epoch"), ("keys", "other,sales")], unreadable);
        Assert.Equal([("open", "epoch"), ("keys", "other")], current);
        Assert.Equal([("open", "epoch"), ("keys", "other")], none);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-1012")]
    public async Task AStampTheServerDidNotWriteCatchesUpWithEveryKeyAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<DataVersions>();
        await using var app = builder.Build();
        app.MapLiveKeys();
        await app.StartAsync(token);
        var versions = app.Services.GetRequiredService<DataVersions>();
        using var client = app.GetTestClient();
        versions.Invalidate("warm");
        var read = versions.Stamp;
        versions.Invalidate("sales");
        var seal = read[(read.LastIndexOf('.') + 1)..];

        async Task<string> CaughtAsync(string at)
        {
            using var response = await client.GetAsync(new Uri(LiveSealing.Sealed(versions, "/_live?keys=sales,other") + "&_at=" + Uri.EscapeDataString(at), UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, token);
            await using var events = SseParser.Create(await response.Content.ReadAsStreamAsync(token)).EnumerateAsync(token).GetAsyncEnumerator(token);
            await events.MoveNextAsync();
            await events.MoveNextAsync();
            return events.Current.Data;
        }

        var sent = await CaughtAsync(read);
        var unsealed = await CaughtAsync(read[..read.LastIndexOf('.')]);
        var changed = await CaughtAsync(read[..^1] + (read[^1] == '0' ? '1' : '0'));
        var earlier = await CaughtAsync(versions.Epoch + ".0." + seal);

        Assert.Equal("sales", sent);
        Assert.Equal(["other,sales", "other,sales", "other,sales"], [unsealed, changed, earlier]);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-192")]
    public async Task AnInvalidationDuringTheSettleOfARefreshIsStillPushedAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var site = new Site();
        var runs = 0;
        var page = new PageDefinition("/inbox", "Pages/inbox/Page.axaml", static _ => throw new InvalidOperationException("A model with a loader is created from its data."), [], Live: true)
        {
            Loader = new LoaderDefinition(
                (services, _, _) =>
                {
                    services.GetRequiredService<IDataKeys>().Read("sales");
                    return ValueTask.FromResult(new LoaderOutcome($"run {++runs}"));
                },
                static (_, data) => new Model((string)data!))
            {
                Receive = static (model, data) => ((Model)model).Title = (string)data!,
            },
        };
        var ui = new GatedUiThread();
        await using var services = Services(ui);
        var versions = services.GetRequiredService<DataVersions>();
        var stream = new SignalStream();
        using var abort = new CancellationTokenSource();
        var http = Site.Http(body: stream);
        http.RequestServices = services.CreateScope().ServiceProvider;
        http.Request.Path = "/inbox/live";
        http.RequestAborted = abort.Token;

        var live = LiveUpdates.StreamAsync(http, page, site.Handler);
        await stream.Writes.ReadAsync(token);
        versions.Invalidate("other");
        await ui.Waiting.WaitAsync(token);
        versions.Invalidate("sales");
        ui.Open();
        var pushed = await stream.Writes.ReadAsync(token);
        await abort.CancelAsync();
        await live;

        Assert.Equal("data: <p>run 2</p>\n\n", pushed);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-437")]
    public async Task AQuietLivePagesStreamSendsAHeartbeatAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var site = new Site();
        var runs = 0;
        var page = new PageDefinition("/inbox", "Pages/inbox/Page.axaml", static _ => throw new InvalidOperationException("A model with a loader is created from its data."), [], Live: true)
        {
            Loader = new LoaderDefinition(
                (services, _, _) =>
                {
                    services.GetRequiredService<IDataKeys>().Read("sales");
                    return ValueTask.FromResult(new LoaderOutcome($"run {++runs}"));
                },
                static (_, data) => new Model((string)data!))
            {
                Receive = static (model, data) => ((Model)model).Title = (string)data!,
            },
        };

        async Task<(List<string> Writes, int Timers)> StreamAsync(TimeSpan heartbeat, Func<TimerClock, DataVersions, SignalStream, Task> act)
        {
            var clock = new TimerClock();
            await using var services = Services(clock: clock, heartbeat: heartbeat);
            var stream = new SignalStream();
            using var abort = new CancellationTokenSource();
            var http = Site.Http(body: stream);
            http.RequestServices = services.CreateScope().ServiceProvider;
            http.Request.Path = "/inbox/live";
            http.RequestAborted = abort.Token;
            var live = LiveUpdates.StreamAsync(http, page, site.Handler);
            await stream.Writes.ReadAsync(token);
            await act(clock, services.GetRequiredService<DataVersions>(), stream);
            await abort.CancelAsync();
            await live;
            var writes = new List<string>();
            while (stream.Writes.TryRead(out var write))
            {
                writes.Add(write);
            }

            var timers = 0;
            while (clock.Timers.Reader.TryRead(out _))
            {
                timers++;
            }

            return (writes, timers);
        }

        var beating = await StreamAsync(TimeSpan.FromSeconds(15), async (clock, versions, stream) =>
        {
            Assert.Equal(TimeSpan.FromSeconds(15), await clock.Timers.Reader.ReadAsync(token));
            clock.Advance(TimeSpan.FromSeconds(15));
            Assert.Equal(": keep-alive\n\n", await stream.Writes.ReadAsync(token));
            await clock.Timers.Reader.ReadAsync(token);
            clock.Advance(TimeSpan.FromSeconds(15));
            Assert.Equal(": keep-alive\n\n", await stream.Writes.ReadAsync(token));
            await clock.Timers.Reader.ReadAsync(token);
            clock.Advance(TimeSpan.FromSeconds(14));
            versions.Invalidate("sales");
            Assert.Equal("data: <p>run 2</p>\n\n", await stream.Writes.ReadAsync(token));
            await clock.Timers.Reader.ReadAsync(token);
            clock.Advance(TimeSpan.FromSeconds(14));
            versions.Invalidate("other");
            versions.Invalidate("sales");
            Assert.Equal("data: <p>run 3</p>\n\n", await stream.Writes.ReadAsync(token));
        });
        var silent = await StreamAsync(TimeSpan.Zero, async (_, versions, stream) =>
        {
            versions.Invalidate("sales");
            Assert.Equal("data: <p>run 5</p>\n\n", await stream.Writes.ReadAsync(token));
        });

        Assert.Empty(beating.Writes);
        Assert.Empty(silent.Writes);
        Assert.Equal(0, silent.Timers);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-438")]
    public async Task AQuietInstalledAppsStreamSendsAHeartbeatAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var clock = new TimerClock();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<DataVersions>();
        builder.Services.AddSingleton<TimeProvider>(clock);
        await using var app = builder.Build();
        app.MapLiveKeys();
        await app.StartAsync(token);
        var versions = app.Services.GetRequiredService<DataVersions>();
        using var client = app.GetTestClient();

        using var response = await client.GetAsync(new Uri(LiveSealing.Sealed(versions, "/_live?keys=sales"), UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, token);
        var events = SseParser.Create(await response.Content.ReadAsStreamAsync(token)).EnumerateAsync(token).GetAsyncEnumerator(token);
        async Task<(string Type, string Data)> NextAsync() => await events.MoveNextAsync() ? (events.Current.EventType, events.Current.Data) : default;
        var open = await NextAsync();
        var due = await clock.Timers.Reader.ReadAsync(token);
        versions.Invalidate("other");
        clock.Advance(TimeSpan.FromSeconds(15));
        var first = await NextAsync();
        await clock.Timers.Reader.ReadAsync(token);
        clock.Advance(TimeSpan.FromSeconds(15));
        var second = await NextAsync();
        versions.Invalidate("sales");
        var sales = await NextAsync();
        await events.DisposeAsync();

        Assert.Equal(("open", TimeSpan.FromSeconds(15)), (open.Type, due));
        Assert.Equal([("ping", string.Empty), ("ping", string.Empty), ("keys", "sales")], [first, second, sales]);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-602")]
    public async Task ALiveStreamOpenedAfterItsPagesDataChangedBringsThePageUpToDateAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var site = new Site();
        var runs = 0;
        var page = new PageDefinition("/inbox", "Pages/inbox/Page.axaml", static _ => throw new InvalidOperationException("A model with a loader is created from its data."), [], Live: true)
        {
            Loader = new LoaderDefinition(
                (services, _, _) =>
                {
                    services.GetRequiredService<IDataKeys>().Read("sales");
                    return ValueTask.FromResult(new LoaderOutcome("run " + Interlocked.Increment(ref runs)));
                },
                static (_, data) => new Model((string)data!))
            {
                Receive = static (model, data) => ((Model)model).Title = (string)data!,
            },
        };
        await using var services = Services();
        var versions = services.GetRequiredService<DataVersions>();
        var answer = Site.Http();
        answer.RequestServices = services.CreateScope().ServiceProvider;
        answer.Request.Path = "/inbox";
        await site.Handler.GetAsync(answer, page);
        answer.Response.Body.Position = 0;
        var html = await new StreamReader(answer.Response.Body).ReadToEndAsync(token);
        var at = System.Text.RegularExpressions.Regex.Match(html, "<meta name=\"aioros-live-at\" content=\"([0-9a-f]{16}\\.\\d+\\.[0-9a-f]{16})\">").Groups[1].Value;
        versions.Invalidate("sales");
        var now = versions.Stamp;
        (Task Live, SignalStream Stream) Open(string clock, CancellationTokenSource abort)
        {
            var stream = new SignalStream();
            var http = Site.Http(body: stream);
            http.RequestServices = services.CreateScope().ServiceProvider;
            http.Request.Path = "/inbox/live";
            http.Request.QueryString = new QueryString("?_at=" + Uri.EscapeDataString(clock));
            http.RequestAborted = abort.Token;
            return (LiveUpdates.StreamAsync(http, page, site.Handler), stream);
        }

        using var first = new CancellationTokenSource();
        using var second = new CancellationTokenSource();
        var behind = Open(at, first);
        await behind.Stream.Writes.ReadAsync(token);
        var caught = await behind.Stream.Writes.ReadAsync(token);
        await first.CancelAsync();
        await behind.Live;
        var current = Open(now, second);
        await current.Stream.Writes.ReadAsync(token);
        versions.Invalidate("sales");
        var later = await current.Stream.Writes.ReadAsync(token);
        await second.CancelAsync();
        await current.Live;

        Assert.Equal(versions.Epoch + ".0.", at[..^16]);
        Assert.Equal("data: <p>run 2</p>\n\n", caught);
        Assert.Equal("data: <p>run 4</p>\n\n", later);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-606")]
    public async Task ALivePushIdenticalToTheLastOneIsNotSentAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var site = new Site();
        var text = "start";
        var page = new PageDefinition("/inbox", "Pages/inbox/Page.axaml", static _ => throw new InvalidOperationException("A model with a loader is created from its data."), [], Live: true)
        {
            Loader = new LoaderDefinition(
                (services, _, _) =>
                {
                    services.GetRequiredService<IDataKeys>().Read("sales");
                    return ValueTask.FromResult(new LoaderOutcome(text));
                },
                static (_, data) => new Model((string)data!))
            {
                Receive = static (model, data) => ((Model)model).Title = (string)data!,
            },
        };
        var clock = new TimerClock();
        await using var services = Services(clock: clock, heartbeat: TimeSpan.FromSeconds(15));
        var versions = services.GetRequiredService<DataVersions>();
        var stream = new SignalStream();
        using var abort = new CancellationTokenSource();
        var http = Site.Http(body: stream);
        http.RequestServices = services.CreateScope().ServiceProvider;
        http.Request.Path = "/inbox/live";
        http.RequestAborted = abort.Token;
        var live = LiveUpdates.StreamAsync(http, page, site.Handler);
        await stream.Writes.ReadAsync(token);
        await clock.Timers.Reader.ReadAsync(token);
        var writes = new List<string>();

        text = "sold";
        versions.Invalidate("sales");
        writes.Add(await stream.Writes.ReadAsync(token));
        await clock.Timers.Reader.ReadAsync(token);
        versions.Invalidate("sales");
        clock.Advance(TimeSpan.FromSeconds(15));
        writes.Add(await stream.Writes.ReadAsync(token));
        text = "restocked";
        versions.Invalidate("sales");
        writes.Add(await stream.Writes.ReadAsync(token));
        await abort.CancelAsync();
        await live;

        Assert.Equal(["data: <p>sold</p>\n\n", ": keep-alive\n\n", "data: <p>restocked</p>\n\n"], writes);
    }

    [Fact]
    [Trait("AC", "SSR-947")]
    public async Task AStreamWhoseVisitorLeavesDuringARefreshEndsQuietlyAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var site = new Site();
        var lifetime = new LeavingLifetime();
        var runs = 0;
        var page = new PageDefinition("/inbox", "Pages/inbox/Page.axaml", static _ => throw new InvalidOperationException("A model with a loader is created from its data."), [], Live: true)
        {
            Loader = new LoaderDefinition(
                (services, _, _) =>
                {
                    services.GetRequiredService<IDataKeys>().Read("sales");
                    runs++;
                    return ValueTask.FromResult(new LoaderOutcome("sold"));
                },
                static (_, data) => new Model((string)data!))
            {
                Receive = static (model, data) => ((Model)model).Title = (string)data!,
            },
        };
        await using var services = Services();
        var stream = new SignalStream();
        var http = Site.Http(body: stream);
        http.Features.Set<Microsoft.AspNetCore.Http.Features.IHttpRequestLifetimeFeature>(lifetime);
        http.RequestServices = services.CreateScope().ServiceProvider;
        http.Request.Path = "/inbox/live";
        var live = LiveUpdates.StreamAsync(http, page, site.Handler);
        await stream.Writes.ReadAsync(token);

        lifetime.Leave();
        services.GetRequiredService<DataVersions>().Invalidate("sales");
        var ended = await Record.ExceptionAsync(() => live);

        Assert.Equal(2, runs);
        Assert.Null(ended);
    }

    private sealed class LeavingLifetime : Microsoft.AspNetCore.Http.Features.IHttpRequestLifetimeFeature
    {
        private bool _leaving;

        public CancellationToken RequestAborted
        {
            get => new(_leaving);
            set => throw new NotSupportedException();
        }

        public void Leave()
        {
            _leaving = true;
        }

        public void Abort() => Leave();
    }

    private static ServiceProvider Services(IUiThread? ui = null, TimeProvider? clock = null, TimeSpan? heartbeat = null) => (ui is null ? new ServiceCollection() : new ServiceCollection().AddSingleton(ui))
        .AddSingleton(clock ?? TimeProvider.System)
        .AddSingleton(new Aioros.Targets.Ssr.Hosting.SsrOptions { LiveHeartbeat = heartbeat ?? Aioros.Targets.Ssr.Hosting.SsrOptions.DefaultLiveHeartbeat })
        .AddSingleton<DataVersions>()
        .AddScoped<ViewKeyTests.IssueCalls>()
        .AddScoped<PageNavigator>()
        .AddScoped<Aioros.Navigation.INavigator>(static services => services.GetRequiredService<PageNavigator>())
        .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
}
