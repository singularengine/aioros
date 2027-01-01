using System.Collections.Concurrent;
using System.Net.ServerSentEvents;
using System.Security.Claims;
using Aioros.Functions;
using Aioros.Pages;
using Aioros.Runtime.Caching;
using Aioros.Targets.Ssr.Data;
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

        Assert.Equal(("data", "{\"views\":{\"" + Sales + "\":{\"data\":\"sales 1 for Ada\",\"keys\":[\"sales\"],\"seals\":[\"" + versions.Seal("user:Ada", "sales") + "\"]}}}"), data);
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

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-997")]
    public async Task AViewWhoseTextGrewGetsOnlyTheAppendedPartAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var texts = new Texts(("Hello", 1), ("Hello, world", 1), ("Hello, world", 1));
        await using var app = await StartAsync(new SsrOptions { LiveHeartbeat = TimeSpan.Zero }, Growing(texts));
        var versions = app.Services.GetRequiredService<DataVersions>();
        await using var events = await OpenAsync(app, "/_live?keys=sales&page=%2Flive" + SalesView, token, Contract);

        var sent = await ReadAsync(versions, events, 3);

        Assert.Equal(versions.Epoch, events.Opened);
        Assert.Equal(["data", "keys", "delta", "keys", "delta", "keys"], sent.Select(static item => item.Type));
        Assert.Equal(
            "{\"epoch\":\"" + versions.Epoch + "\",\"clock\":2,\"view\":\"" + Sales + "\",\"base\":\"" + Tag("Hello", 1, versions) + "\",\"at\":\"" + Tag("Hello, world", 1, versions) + "\",\"edits\":[{\"p\":\"/data/text\",\"o\":5,\"t\":\", world\"}]}",
            sent[2].Data);
        Assert.Equal("{\"epoch\":\"" + versions.Epoch + "\",\"clock\":3,\"view\":\"" + Sales + "\",\"base\":\"" + Tag("Hello, world", 1, versions) + "\",\"at\":\"" + Tag("Hello, world", 1, versions) + "\",\"edits\":[]}", sent[4].Data);
        Assert.Equal(Answer("Hello", 1, versions), Assert.Single(View(sent[0].Data)));
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-998")]
    public async Task AChangeThatIsNotAnAppendSendsTheFullValueAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var texts = new Texts(("Hello", 1), ("Hello!", 1), ("Hello!", 2), ("Help", 2));
        await using var app = await StartAsync(new SsrOptions { LiveHeartbeat = TimeSpan.Zero }, Growing(texts));
        var versions = app.Services.GetRequiredService<DataVersions>();
        await using var events = await OpenAsync(app, "/_live?keys=sales&page=%2Flive" + SalesView, token, Contract);

        var sent = (await ReadAsync(versions, events, 4)).Where(static item => item.Type != "keys").ToList();

        Assert.Equal(["data", "delta", "data", "data"], sent.Select(static item => item.Type));
        Assert.Equal("[{\"p\":\"/data/text\",\"o\":5,\"t\":\"!\"}]", Edits(sent[1].Data));
        Assert.Equal([Answer("Hello!", 2, versions), Answer("Help", 2, versions)], [.. View(sent[2].Data), .. View(sent[3].Data)]);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-999")]
    public async Task ADeltaStartsAtAWholeCharacterAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var texts = new Texts(("cafe", 1), ("cafe\u0301", 1), ("cafe\u0301 👍", 1), ("cafe\u0301 👍🏽", 1), ("cafe\u0301 👍🏽 \uD83D", 1), ("cafe\u0301 👍🏽 👋", 1));
        await using var app = await StartAsync(new SsrOptions { LiveHeartbeat = TimeSpan.Zero }, Growing(texts));
        var versions = app.Services.GetRequiredService<DataVersions>();
        await using var events = await OpenAsync(app, "/_live?keys=sales&page=%2Flive" + SalesView, token, Contract);

        var sent = (await ReadAsync(versions, events, 6)).Where(static item => item.Type != "keys").ToList();

        Assert.Equal(["data", "delta", "delta", "delta", "delta", "data"], sent.Select(static item => item.Type));
        Assert.Equal(
            [(3, "e\u0301"), (5, " 👍"), (6, "👍🏽"), (10, " \uFFFD")],
            sent.Skip(1).Take(4).Select(static item => Assert.Single(Parsed(item.Data).GetProperty("edits").EnumerateArray().Select(static edit => (edit.GetProperty("o").GetInt32(), edit.GetProperty("t").GetString()!)))));
        Assert.Equal(Answer("cafe\u0301 👍🏽 👋", 1, versions), Assert.Single(View(sent[5].Data)));
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-1000")]
    public async Task ANewStreamStartsFromAFullValueAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var texts = new Texts(("Hello", 1), ("Hello, world", 1));
        var others = new Texts(("Hello, world", 1));
        await using var app = await StartAsync(new SsrOptions { LiveHeartbeat = TimeSpan.Zero }, Growing(texts));
        await using var restarted = await StartAsync(new SsrOptions { LiveHeartbeat = TimeSpan.Zero }, Growing(others));
        var versions = app.Services.GetRequiredService<DataVersions>();
        var fresh = restarted.Services.GetRequiredService<DataVersions>();

        var first = await OpenAsync(app, "/_live?keys=sales&page=%2Flive" + SalesView, token, Contract);
        var before = await ReadAsync(versions, first, 1);
        await first.DisposeAsync();
        await using var again = await OpenAsync(app, "/_live?keys=sales&page=%2Flive" + SalesView, token, Contract);
        var after = await ReadAsync(versions, again, 1);
        await using var elsewhere = await OpenAsync(restarted, "/_live?keys=sales&page=%2Flive" + SalesView, token, Contract);
        var other = await ReadAsync(fresh, elsewhere, 1);

        Assert.Equal(["data", "keys"], before.Select(static item => item.Type));
        Assert.Equal(["data", "keys"], after.Select(static item => item.Type));
        Assert.Equal(["data", "keys"], other.Select(static item => item.Type));
        Assert.Equal(Answer("Hello, world", 1, versions), Assert.Single(View(after[0].Data)));
        Assert.Equal((versions.Epoch, fresh.Epoch), (again.Opened, elsewhere.Opened));
        Assert.NotEqual(versions.Epoch, fresh.Epoch);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-1001")]
    public async Task AViewOverTheLimitStillStreamsItsAppendsAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var start = new string('a', 200);
        var chunk = new string('b', 20);
        var texts = new Texts((start, 1), (start + chunk, 1), (start + chunk + chunk, 1), (start + chunk + chunk + new string('c', 300), 1));
        await using var app = await StartAsync(new SsrOptions { LiveHeartbeat = TimeSpan.Zero, LiveDataBytes = 200 }, Growing(texts));
        var versions = app.Services.GetRequiredService<DataVersions>();
        await using var events = await OpenAsync(app, "/_live?keys=sales&page=%2Flive" + SalesView, token, Contract);

        var sent = await ReadAsync(versions, events, 4);

        Assert.Equal(["keys", "delta", "keys", "delta", "keys", "keys"], sent.Select(static item => item.Type));
        Assert.Equal([Tag(start, 1, versions), Tag(start + chunk, 1, versions)], [Parsed(sent[1].Data).GetProperty("base").GetString(), Parsed(sent[3].Data).GetProperty("base").GetString()]);
        Assert.Equal("[{\"p\":\"/data/text\",\"o\":220,\"t\":\"" + chunk + "\"}]", Edits(sent[3].Data));
        Assert.All(sent, static item => Assert.True(System.Text.Encoding.UTF8.GetByteCount(item.Data) <= 200));
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-1002")]
    public async Task ALivePagesDataAnswerNamesTheDataClockItWasReadAtAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var live = Live(new ConcurrentQueue<string>());
        var still = new PageDefinition("/still", "Pages/still/Page.axaml", static _ => null, []) { DataContract = Contract };
        await using var app = await StartAsync(new SsrOptions { LiveHeartbeat = TimeSpan.Zero }, live, data: [live, still]);
        var versions = app.Services.GetRequiredService<DataVersions>();
        versions.Invalidate("sales");
        versions.Invalidate("sales");
        using var client = app.GetTestClient();

        async Task<string?> StampAsync(string address, string? view = null)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(address, UriKind.Relative));
            request.Headers.Add("X-Aioros-Contract", Contract);
            if (view is not null)
            {
                request.Headers.Add(Aioros.Runtime.Pages.RemoteLoaderResults.ViewHeader, view);
            }

            using var response = await client.SendAsync(request, token);
            Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
            return response.Headers.TryGetValues(Aioros.Runtime.Pages.RemoteLoaderResults.StampHeader, out var values) ? string.Join(",", values) : null;
        }

        var page = await StampAsync("/_data/live");
        var view = await StampAsync("/_data/live", Sales);
        var other = await StampAsync("/_data/still");

        Assert.Equal((versions.Epoch + ".2.", versions.Epoch + ".2."), (page?[..^16], view?[..^16]));
        Assert.Equal(page, view);
        Assert.Null(other);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-1011")]
    public async Task TheBasesEveryStreamKeepsAreBoundedTogetherAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var round = new Rounds();
        var bus = new Aioros.Runtime.Events.EventBus();
        var budget = System.Text.Encoding.UTF8.GetByteCount("{\"views\":{\"" + Sales + "\":" + Answer(Rounds.Text(3), 1, new DataVersions()) + "}}");
        await using var app = await StartAsync(new SsrOptions { LiveHeartbeat = TimeSpan.Zero, LiveHeldBytes = budget }, Growing(round), bus: bus);
        var versions = app.Services.GetRequiredService<DataVersions>();
        await using var seen = bus.SubscribeAsync<LivePageClosed>(token).GetAsyncEnumerator(token);
        var first = await OpenAsync(app, "/_live?keys=sales&page=%2Flive" + SalesView, token, Contract);
        var kept = await ReadAsync(versions, first, 1);
        await using var second = await OpenAsync(app, "/_live?keys=sales&page=%2Flive" + SalesView, token, Contract);
        round.Next();
        versions.Invalidate("sales");
        kept.AddRange(await UntilKeysAsync(first));
        var left = await UntilKeysAsync(second);
        await first.DisposeAsync();
        Assert.True(await seen.MoveNextAsync());
        round.Next();
        left.AddRange(await ReadAsync(versions, second, 1));
        round.Next();
        left.AddRange(await ReadAsync(versions, second, 1));

        Assert.Equal(["data", "keys", "delta", "keys"], kept.Select(static item => item.Type));
        Assert.Equal(["data", "keys", "data", "keys", "delta", "keys"], left.Select(static item => item.Type));
    }

    private static async Task<List<(string Type, string Data)>> UntilKeysAsync(Events events)
    {
        var sent = new List<(string Type, string Data)>();
        do
        {
            sent.Add(await events.NextAsync());
        }
        while (sent[^1].Type is not ("keys" or null));

        return sent;
    }

    private static async Task<List<(string Type, string Data)>> ReadAsync(DataVersions versions, Events events, int invalidations)
    {
        var sent = new List<(string Type, string Data)>();
        for (var time = 0; time < invalidations; time++)
        {
            versions.Invalidate("sales");
            do
            {
                sent.Add(await events.NextAsync());
            }
            while (sent[^1].Type is not ("keys" or null));
        }

        return sent;
    }

    private static System.Text.Json.JsonElement Parsed(string data) => System.Text.Json.JsonElement.Parse(data);

    private static string Edits(string data) => Parsed(data).GetProperty("edits").GetRawText();

    private static IEnumerable<string> View(string data) => Parsed(data).GetProperty("views").EnumerateObject().Select(static view => view.Value.GetRawText());

    private static string Answer(string text, int count, DataVersions versions)
    {
        var buffer = new System.Buffers.ArrayBufferWriter<byte>();
        using (var writer = new System.Text.Json.Utf8JsonWriter(buffer, new System.Text.Json.JsonWriterOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            writer.WriteStartObject();
            writer.WritePropertyName("data");
            WriteText(writer, (text, count));
            writer.WriteStartArray("keys");
            writer.WriteStringValue("sales");
            writer.WriteEndArray();
            writer.WriteStartArray("seals");
            writer.WriteStringValue(versions.Seal("visitor", "sales"));
            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static string Tag(string text, int count, DataVersions versions) => Aioros.Runtime.Pages.LiveDeltas.Tag(Parsed(Answer(text, count, versions)));

    private static void WriteText(System.Text.Json.Utf8JsonWriter writer, (string Text, int Count) data)
    {
        writer.WriteStartObject();
        writer.WriteString("text", data.Text);
        writer.WriteNumber("count", data.Count);
        writer.WriteEndObject();
    }

    private static PageDefinition Growing(Texts texts) => Growing(texts.Next);

    private static PageDefinition Growing(Rounds rounds) => Growing(rounds.Current);

    private static PageDefinition Growing(Func<(string Text, int Count)> next) =>
        new PageDefinition("/live", "Pages/live/Page.axaml", static _ => null, [], Live: true)
        {
            DataContract = Contract,
            Views =
            [
                new ViewInstance(Sales, 0, new ViewDefinition("Views/Sales.axaml", static _ => null)
                {
                    Loader = new LoaderDefinition(
                        (services, _, _) =>
                        {
                            services.GetRequiredService<IDataKeys>().Read("sales");
                            return ValueTask.FromResult(new LoaderOutcome(next()));
                        },
                        static (_, _) => null)
                    {
                        Write = static (writer, data) => WriteText(writer, ((string, int))data!),
                        Read = static _ => null,
                    },
                }),
            ],
        };

    private sealed class Texts(params (string Text, int Count)[] texts)
    {
        private int _next;

        public (string Text, int Count) Next() => texts[Math.Min(Interlocked.Increment(ref _next) - 1, texts.Length - 1)];
    }

    private sealed class Rounds
    {
        private int _round;

        public static string Text(int round) => "Hello" + new string('!', round);

        public (string Text, int Count) Current() => (Text(Volatile.Read(ref _round)), 1);

        public void Next() => Interlocked.Increment(ref _round);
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

    private static async Task<WebApplication> StartAsync(SsrOptions options, PageDefinition? page = null, TimeProvider? clock = null, Aioros.Events.IEventBus? bus = null, IEnumerable<PageDefinition>? data = null)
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
        if (data is not null)
        {
            app.MapPageData(data);
        }

        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private static async Task<Events> OpenAsync(WebApplication app, string address, CancellationToken token, string? contract = null, bool seals = true)
    {
        var client = app.GetTestClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(seals ? LiveSealing.Sealed(app.Services.GetRequiredService<DataVersions>(), address) : address, UriKind.Relative));
        if (contract is not null)
        {
            request.Headers.Add("X-Aioros-Contract", contract);
        }

        var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        var events = new Events(client, response, SseParser.Create(await response.Content.ReadAsStreamAsync(token)).EnumerateAsync(token).GetAsyncEnumerator(token));
        var opened = await events.NextAsync();
        Assert.Equal("open", opened.Type);
        events.Opened = opened.Data;
        return events;
    }

    private sealed class ScopeMarker
    {
        public bool Stream { get; set; }
    }

    private sealed class Events(HttpClient client, HttpResponseMessage response, IAsyncEnumerator<SseItem<string>> events) : IAsyncDisposable
    {
        public string? Opened { get; set; }

        public async Task<(string Type, string Data)> NextAsync() => await events.MoveNextAsync() ? (events.Current.EventType, events.Current.Data) : default;

        public async ValueTask DisposeAsync()
        {
            await events.DisposeAsync();
            response.Dispose();
            client.Dispose();
        }
    }
}
