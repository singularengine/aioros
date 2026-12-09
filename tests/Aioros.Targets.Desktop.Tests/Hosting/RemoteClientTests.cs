using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Aioros.Pages;
using Aioros.Runtime.Pages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;

namespace Aioros.Targets.Desktop.Tests.Hosting;

public sealed class RemoteClientTests
{
    [Fact(Timeout = 60_000)]
    [Trait("AC", "DESKTOP-109")]
    public async Task OneMessageHandlerCoversTheInstalledAppsDataAndLiveStreamAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var requests = new ConcurrentQueue<string>();
        await using var services = new ServiceCollection()
            .AddRemoteLoaderResults(new Uri("https://server.example.test"))
            .ConfigureHttpClientDefaults(http => http.AddHttpMessageHandler(() => new Answering(requests)))
            .BuildServiceProvider();
        var page = new PageDefinition("/board", "Pages/board/Page.axaml", static _ => null, []) { DataContract = "c1" };

        await services.GetRequiredService<ILoaderResults>().LoadAsync(page, PageRequest.For("/board"), token);
        await using var invalidations = ILiveKeys.For(services)!.WatchAsync(["sales"], token).GetAsyncEnumerator(token);
        await invalidations.MoveNextAsync();
        var named = services.GetRequiredService<IOptionsMonitor<HttpClientFactoryOptions>>().Get(RemoteLoaderResults.ClientName).HttpClientActions.Count;

        Assert.Equal(["https://server.example.test/_data/board", "https://server.example.test/_live?keys=sales"], requests);
        Assert.NotEqual(0, named);
    }

    private sealed class Answering(ConcurrentQueue<string> requests) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            requests.Enqueue(request.RequestUri!.ToString());
            return Task.FromResult(request.RequestUri.AbsolutePath == RemoteLiveKeys.Path
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("event: keys\ndata: sales\n\n", Encoding.UTF8, "text/event-stream") }
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"type\":\"data\",\"segments\":[{}]}", Encoding.UTF8, "application/json") });
        }
    }
}
