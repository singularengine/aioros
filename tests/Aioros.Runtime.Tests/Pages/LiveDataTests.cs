using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Net;
using System.Text;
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
