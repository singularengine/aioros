using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Net;
using System.Text;
using System.Text.Json;
using Aioros.Pages;
using Aioros.Runtime.Pages;

namespace Aioros.Runtime.Tests.Pages;

public sealed class LiveDataTests
{
    private const string Sales = "Pages/board/Page.axaml:0";

    [Fact(Timeout = 60_000)]
    [Trait("AC", "DESKTOP-108")]
    public async Task APushedResultServesOnlyTheInvalidationItCameWithAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var pushed = "event: data\ndata: {\"views\":{\"" + Sales + "\":{\"data\":\"pushed\",\"keys\":[\"sales\"]}}}\n\n";
        var server = new Server(pushed + "event: keys\ndata: sales\n\n" + pushed.Replace("pushed", "unused", StringComparison.Ordinal) + "event: keys\ndata: sales\n\nevent: keys\ndata: sales\n\n");
        using var http = new HttpClient(server) { BaseAddress = new Uri("https://app.example.test/") };
        var results = new RemoteLoaderResults(http);
        var live = (ILiveKeys)new RemoteLiveKeys(http, results: results);
        var page = Board();
        var request = PageRequest.For("/board");
        await using var invalidations = live.WatchAsync(page, request, [[], ["sales"]], token).GetAsyncEnumerator(token);

        await invalidations.MoveNextAsync();
        var first = await results.LoadViewAsync(page, request, 0, token);
        var beforeSecond = server.Requests.Count;
        await invalidations.MoveNextAsync();
        await invalidations.MoveNextAsync();
        var third = await results.LoadViewAsync(page, request, 0, token);

        Assert.Equal(("pushed", 1), (first.Outcome.Data, beforeSecond));
        Assert.Equal("fetched", third.Outcome.Data);
        Assert.Equal(["/_live?keys=sales&page=%2Fboard&view=" + Uri.EscapeDataString(Sales) + ":sales c1", "/_data/board c1 " + Sales], server.Requests);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "DESKTOP-154")]
    public async Task TheInstalledAppsStreamNamesTheLivePageItShowsAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var server = new Server("event: keys\ndata: sales\n\n");
        using var http = new HttpClient(server) { BaseAddress = new Uri("https://app.example.test/") };
        var live = (ILiveKeys)new RemoteLiveKeys(http, results: new RemoteLoaderResults(http));
        var page = Board() with { Views = [] };
        await using var invalidations = live.WatchAsync(page, new PageRequest("/board", ImmutableDictionary<string, string>.Empty, ImmutableDictionary<string, string>.Empty.Add("tab", "2")), [["sales"]], token).GetAsyncEnumerator(token);

        await invalidations.MoveNextAsync();

        Assert.Equal(["/_live?keys=sales&page=%2Fboard%3Ftab%3D2"], server.Requests);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "DESKTOP-171")]
    public async Task TheInstalledAppsStreamCarriesTheClockItsPageWasReadAtAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var server = new Script([Open("e1"), Open("e1")], "fetched", ["e1.5"]);
        using var http = new HttpClient(server) { BaseAddress = new Uri("https://app.example.test/") };
        var results = new RemoteLoaderResults(http);
        var live = (ILiveKeys)new RemoteLiveKeys(http, new LiveReconnection(new Microsoft.Extensions.Time.Testing.FakeTimeProvider(), static () => 0), results);
        await results.LoadViewAsync(Board(), PageRequest.For("/board"), 0, token);

        await using var invalidations = live.WatchAsync(Board(), PageRequest.For("/board"), [[], ["sales"]], token).GetAsyncEnumerator(token);
        await invalidations.MoveNextAsync();
        var reopened = invalidations.Current.All;

        var watched = "/_live?keys=sales&page=%2Fboard&view=" + Uri.EscapeDataString(Sales) + ":sales";
        Assert.Equal([watched + "&_at=e1.5", watched], server.Opened);
        Assert.True(reopened);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "DESKTOP-175")]
    public async Task AStreamRefusedForItsSealsReadsTheDataAgainAndOpensWithTheNewOnesAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var server = new Resealing();
        using var http = new HttpClient(server) { BaseAddress = new Uri("https://app.example.test/") };
        var results = new RemoteLoaderResults(http);
        var live = (ILiveKeys)new RemoteLiveKeys(http, new LiveReconnection(new Microsoft.Extensions.Time.Testing.FakeTimeProvider(), static () => 0), results);
        await results.LoadViewAsync(Board(), PageRequest.For("/board"), 0, token);

        await using var invalidations = live.WatchAsync(Board(), PageRequest.For("/board"), [[], ["sales"]], token).GetAsyncEnumerator(token);
        await invalidations.MoveNextAsync();
        var refused = invalidations.Current;
        var reopening = invalidations.MoveNextAsync();
        var asked = server.Opened.Count;
        await results.LoadViewAsync(Board(), PageRequest.For("/board"), 0, token);
        await reopening;
        var reopened = invalidations.Current;
        await invalidations.MoveNextAsync();

        var watched = "&page=%2Fboard&view=" + Uri.EscapeDataString(Sales) + ":sales";
        Assert.Equal((true, 1, true), (refused.All, asked, reopened.All));
        Assert.Equal(["sales"], invalidations.Current.Keys);
        Assert.Equal(["/_live?keys=sales&seals=s0" + watched, "/_live?keys=sales&seals=s1" + watched], server.Opened);
    }

    private sealed class Resealing : HttpMessageHandler
    {
        private int _streams;

        private int _fetches;

        public ConcurrentQueue<string> Opened { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath == RemoteLiveKeys.Path)
            {
                Opened.Enqueue(request.RequestUri.PathAndQuery);
                return Task.FromResult(Interlocked.Increment(ref _streams) == 1
                    ? new HttpResponseMessage(HttpStatusCode.Conflict)
                    : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Open("e2") + Keys, Encoding.UTF8, "text/event-stream") });
            }

            var seal = "s" + (Interlocked.Increment(ref _fetches) - 1);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"type\":\"data\",\"segments\":[],\"views\":{\"" + Sales + "\":{\"data\":\"fetched\",\"keys\":[\"sales\"],\"seals\":[\"" + seal + "\"]}}}", Encoding.UTF8, "application/json"),
            });
        }
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "DESKTOP-160")]
    public async Task ADeltaAppliesToTheViewsAnswerTheAppHoldsAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var (held, there, friend) = ("Hi 👍", "Hi 👍🏽 there", "Hi 👍🏽 there, friend");
        var server = new Script(
            [Open("e1") + Keys + Delta("e1", Tag(held), Tag(there), 3, "👍🏽 there") + Keys + Delta("e1", Tag(there), Tag(friend), there.Length, ", friend") + Keys],
            held);
        var (results, invalidations) = Watch(server, token);
        var page = Board();
        var request = PageRequest.For("/board");

        var reads = new List<object?>();
        for (var time = 0; time < 3; time++)
        {
            await invalidations.MoveNextAsync();
            reads.Add((await results.LoadViewAsync(page, request, 0, token)).Outcome.Data);
        }

        await invalidations.DisposeAsync();
        Assert.Equal([held, there, friend], reads);
        Assert.Equal(1, server.Fetches);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "DESKTOP-161")]
    public async Task ADeltaWhoseBaseOrResultDoesNotMatchFallsBackToTheDataEndpointAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var (held, grown) = ("Hi 👍", "Hi 👍 there");
        var server = new Script(
            [Open("e1") + Keys
                + Delta("e1", Tag("Hi"), Tag(grown), held.Length, " there") + Keys
                + Delta("e1", Tag(held), Tag("Hi 👍 elsewhere"), held.Length, " there") + Keys
                + Delta("e1", Tag(held), Tag(grown), held.Length + 9, " there") + Keys],
            held);
        var (results, invalidations) = Watch(server, token);
        var page = Board();
        var request = PageRequest.For("/board");

        var reads = new List<object?>();
        for (var time = 0; time < 4; time++)
        {
            await invalidations.MoveNextAsync();
            reads.Add((await results.LoadViewAsync(page, request, 0, token)).Outcome.Data);
        }

        await invalidations.DisposeAsync();
        Assert.Equal([held, held, held, held], reads);
        Assert.Equal(4, server.Fetches);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "DESKTOP-162")]
    public async Task ADeltaFromAnotherEpochOrAfterAReconnectFallsBackToTheDataEndpointAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var (held, grown) = ("Hi 👍", "Hi 👍 there");
        var server = new Script(
            [
                Open("e1") + Keys + Delta("e2", Tag(held), Tag(grown), held.Length, " there") + Keys,
                Open("e1") + Delta("e1", Tag(held), Tag(grown), held.Length, " there") + Keys,
            ],
            held);
        var (results, invalidations) = Watch(server, token);
        var page = Board();
        var request = PageRequest.For("/board");

        await invalidations.MoveNextAsync();
        await results.LoadViewAsync(page, request, 0, token);
        await invalidations.MoveNextAsync();
        var otherEpoch = (await results.LoadViewAsync(page, request, 0, token)).Outcome.Data;
        await invalidations.MoveNextAsync();
        var reopened = invalidations.Current.All;
        await invalidations.MoveNextAsync();
        var afterGap = (await results.LoadViewAsync(page, request, 0, token)).Outcome.Data;

        await invalidations.DisposeAsync();
        Assert.Equal((held, true, held), (otherEpoch, reopened, afterGap));
        Assert.Equal(3, server.Fetches);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "DESKTOP-164")]
    public async Task ADeltaOlderThanTheAnswerTheAppFetchedLeavesThatAnswerShownAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var held = "Hi 👍 there";
        var server = new Script(
            [Open("e1") + Keys
                + Delta("e1", Tag("Hi 👍"), Tag("Hi 👍 the"), 5, " the", clock: 4) + Keys
                + Delta("e1", Tag("Hi 👍 th"), Tag("Hi 👍 there!"), 5, " there!", clock: 6) + Keys
                + Delta("e1", Tag("Hi 👍"), Tag("Hi 👍 the"), 5, " the", clock: 4) + Keys],
            held,
            ["e1.5", "e0.9"]);
        var (results, invalidations) = Watch(server, token);
        var page = Board();
        var request = PageRequest.For("/board");

        var reads = new List<(object? Data, int Fetches)>();
        for (var time = 0; time < 4; time++)
        {
            await invalidations.MoveNextAsync();
            var data = (await results.LoadViewAsync(page, request, 0, token)).Outcome.Data;
            reads.Add((data, server.Fetches));
        }

        await invalidations.DisposeAsync();
        Assert.Equal([(held, 1), (held, 1), (held, 2), (held, 3)], reads);
    }

    private const string Keys = "event: keys\ndata: sales\n\n";

    private static string Open(string epoch) => "event: open\ndata: " + epoch + "\n\n";

    private static string Answer(string text) => "{\"data\":" + JsonSerializer.Serialize(text) + ",\"keys\":[\"sales\"]}";

    private static string Tag(string text) => LiveDeltas.Tag(JsonElement.Parse(Answer(text)));

    private static string Delta(string epoch, string from, string to, int offset, string text, long? clock = null)
    {
        var buffer = new System.Buffers.ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("epoch", epoch);
            if (clock is { } read)
            {
                writer.WriteNumber("clock", read);
            }

            writer.WriteString("view", Sales);
            writer.WriteString("base", from);
            writer.WriteString("at", to);
            writer.WriteStartArray("edits");
            writer.WriteStartObject();
            writer.WriteString("p", "/data");
            writer.WriteNumber("o", offset);
            writer.WriteString("t", text);
            writer.WriteEndObject();
            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return "event: delta\ndata: " + Encoding.UTF8.GetString(buffer.WrittenSpan) + "\n\n";
    }

    private static (RemoteLoaderResults Results, IAsyncEnumerator<Aioros.Runtime.Caching.Invalidation> Invalidations) Watch(Script server, CancellationToken token)
    {
        var http = new HttpClient(server) { BaseAddress = new Uri("https://app.example.test/") };
        var results = new RemoteLoaderResults(http);
        var reconnection = new LiveReconnection(new Microsoft.Extensions.Time.Testing.FakeTimeProvider(), static () => 0);
        var live = (ILiveKeys)new RemoteLiveKeys(http, reconnection, results);
        return (results, live.WatchAsync(Board(), PageRequest.For("/board"), [[], ["sales"]], token).GetAsyncEnumerator(token));
    }

    private sealed class Script(string[] streams, string fetched, string[]? stamps = null) : HttpMessageHandler
    {
        private int _streams;

        private int _fetches;

        public int Fetches => Volatile.Read(ref _fetches);

        public ConcurrentQueue<string> Opened { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath == RemoteLiveKeys.Path)
            {
                Opened.Enqueue(request.RequestUri.PathAndQuery);
                var index = Interlocked.Increment(ref _streams) - 1;
                return Task.FromResult(index < streams.Length
                    ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(streams[index], Encoding.UTF8, "text/event-stream") }
                    : new HttpResponseMessage(HttpStatusCode.NoContent));
            }

            var fetch = Interlocked.Increment(ref _fetches) - 1;
            var answer = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"type\":\"data\",\"segments\":[],\"views\":{\"" + Sales + "\":" + Answer(fetched) + "}}", Encoding.UTF8, "application/json") };
            if (stamps is { Length: > 0 })
            {
                answer.Headers.Add(RemoteLoaderResults.StampHeader, stamps[Math.Min(fetch, stamps.Length - 1)]);
            }

            return Task.FromResult(answer);
        }
    }

    private static PageDefinition Board() =>
        new("/board", "Pages/board/Page.axaml", static _ => null, [])
        {
            DataContract = "c1",
            Views =
            [
                new ViewInstance(Sales, 0, new ViewDefinition("Views/Sales.axaml", static _ => null)
                {
                    Loader = new LoaderDefinition(static (_, _, _) => ValueTask.FromResult(new LoaderOutcome(null)), static (_, _) => null)
                    {
                        Write = static (writer, data) => writer.WriteStringValue((string?)data),
                        Read = static element => element.GetString(),
                    },
                }),
            ],
        };

    private sealed class Server(string events) : HttpMessageHandler
    {
        public ConcurrentQueue<string> Requests { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Enqueue(request.RequestUri!.PathAndQuery
                + (request.Headers.TryGetValues("X-Aioros-Contract", out var contract) ? " " + string.Join(",", contract) : string.Empty)
                + (request.Headers.TryGetValues(RemoteLoaderResults.ViewHeader, out var view) ? " " + string.Join(",", view) : string.Empty));
            return Task.FromResult(request.RequestUri.AbsolutePath == RemoteLiveKeys.Path
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("event: open\ndata:\n\n" + events, Encoding.UTF8, "text/event-stream") }
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"type\":\"data\",\"segments\":[],\"views\":{\"" + Sales + "\":{\"data\":\"fetched\",\"keys\":[\"sales\"]}}}", Encoding.UTF8, "application/json") });
        }
    }
}
