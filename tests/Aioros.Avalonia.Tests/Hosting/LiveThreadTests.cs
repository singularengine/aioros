using System.Collections.Immutable;
using System.Net.ServerSentEvents;
using Aioros.Avalonia.Tests.Models;
using Aioros.Functions;
using Aioros.Pages;
using Aioros.Runtime.Caching;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed class LiveThreadTests(EngineFixture fixture)
{
    private ImmutableList<bool> _received = [];

    private int _runs;

    [Fact(Timeout = 120_000)]
    [Trait("AC", "SSR-600")]
    public async Task ALivePageTheEngineRendersChangesItsModelsOnTheEnginesThreadAsync()
    {
        var token = TestContext.Current.CancellationToken;
        await using var app = await StartAsync();
        var streams = await OpenAsync(app, 2, token);

        var pushes = await RefreshAsync(app, streams, 5, token);

        Assert.Equal(10, _received.Count);
        Assert.All(_received, Assert.True);
        Assert.Equal([5, 5], pushes);
        await CloseAsync(streams);
    }

    [Fact(Timeout = 180_000)]
    [Trait("AC", "SSR-601")]
    public async Task ManyVisitorsRefreshingAtOnceAllKeepTheirStreamsAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var errors = fixture.Logs.Entries.Count(static entry => entry.Level >= LogLevel.Error);
        await using var app = await StartAsync();
        var streams = await OpenAsync(app, 8, token);

        var pushes = await RefreshAsync(app, streams, 20, token);

        Assert.Equal(Enumerable.Repeat(20, 8), pushes);
        Assert.Equal(errors, fixture.Logs.Entries.Count(static entry => entry.Level >= LogLevel.Error));
        await CloseAsync(streams);
    }

    private static async Task<int[]> RefreshAsync(WebApplication app, List<Stream> streams, int times, CancellationToken token)
    {
        var versions = app.Services.GetRequiredService<DataVersions>();
        var pushes = new int[streams.Count];
        for (var time = 0; time < times; time++)
        {
            versions.Invalidate("rooms");
            var pushed = await Task.WhenAll(streams.Select(stream => stream.NextAsync(token)));
            for (var index = 0; index < pushed.Length; index++)
            {
                pushes[index] += pushed[index] ? 1 : 0;
            }
        }

        return pushes;
    }

    private static async Task<List<Stream>> OpenAsync(WebApplication app, int count, CancellationToken token)
    {
        var streams = new List<Stream>();
        for (var index = 0; index < count; index++)
        {
            var client = app.GetTestClient();
            var response = await client.GetAsync(new Uri("/rooms/live", UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, token);
            var events = SseParser.Create(await response.Content.ReadAsStreamAsync(token)).EnumerateAsync(token).GetAsyncEnumerator(token);
            var stream = new Stream(client, response, events);
            Assert.True(await stream.NextAsync(token));
            streams.Add(stream);
        }

        return streams;
    }

    private static async Task CloseAsync(List<Stream> streams)
    {
        foreach (var stream in streams)
        {
            await stream.DisposeAsync();
        }
    }

    private Task<WebApplication> StartAsync()
    {
        var loader = new LoaderDefinition(
            (services, _, _) =>
            {
                services.GetRequiredService<IDataKeys>().Read("rooms");
                return ValueTask.FromResult(new LoaderOutcome(Interlocked.Increment(ref _runs)));
            },
            (_, data) => new RoomBoard((int)data!, Received))
        {
            Receive = static (model, data) => ((RoomBoard)model).Receive((int)data!),
        };
        return PageServer.StartAsync(fixture, new PageDefinition("/rooms", "Pages/Rooms/Page.axaml", static _ => null, [], Live: true) { Loader = loader });
    }

    private void Received(bool onEngine) => ImmutableInterlocked.Update(ref _received, static (received, onEngine) => received.Add(onEngine), onEngine);

    private sealed class Stream(HttpClient client, HttpResponseMessage response, IAsyncEnumerator<SseItem<string>> events) : IAsyncDisposable
    {
        public async Task<bool> NextAsync(CancellationToken token) => await events.MoveNextAsync().AsTask().WaitAsync(token);

        public async ValueTask DisposeAsync()
        {
            await events.DisposeAsync();
            response.Dispose();
            client.Dispose();
        }
    }
}
