using System.Net;
using System.Net.ServerSentEvents;
using System.Security.Claims;
using System.Text.Json;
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

public sealed class LiveSealTests
{
    private const string Contract = "c1";

    private const string Issue = "Pages/board/Page.axaml:0";

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-1013")]
    public async Task ALivePagesDataAnswerSealsEachKeyForItsUserAsync()
    {
        var token = TestContext.Current.CancellationToken;
        await using var app = await StartAsync(new SsrOptions { LiveHeartbeat = TimeSpan.Zero });
        var versions = app.Services.GetRequiredService<DataVersions>();
        using var client = app.GetTestClient();

        var visitor = await AnswerAsync(client, "/_data/board", token);
        var alone = await AnswerAsync(client, "/_data/board", token, Issue);
        var ada = await AnswerAsync(client, "/_data/board?as=Ada", token);
        var still = await AnswerAsync(client, "/_data/still", token);

        Assert.Equal("sales | " + versions.Seal("visitor", "sales"), Sealed(visitor.GetProperty("segments")[0]));
        Assert.Equal("other,issue:7 | " + versions.Seal("visitor", "other") + "," + versions.Seal("visitor", "issue:7"), Sealed(visitor.GetProperty("views").GetProperty(Issue)));
        Assert.Equal(Sealed(visitor.GetProperty("views").GetProperty(Issue)), Sealed(alone.GetProperty("views").GetProperty(Issue)));
        Assert.Equal("sales | " + versions.Seal("user:Ada", "sales"), Sealed(ada.GetProperty("segments")[0]));
        Assert.NotEqual(versions.Seal("visitor", "sales"), versions.Seal("user:Ada", "sales"));
        Assert.Matches("^[0-9a-f]{16}$", versions.Seal("visitor", "sales"));
        Assert.Equal("sales", Sealed(still.GetProperty("segments")[0]));
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-1014")]
    public async Task TheInstalledAppsStreamWatchesOnlyTheKeysNamedWithTheirSealsAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var clock = new TimerClock();
        await using var app = await StartAsync(new SsrOptions { LiveHeartbeat = TimeSpan.Zero, LiveWindow = TimeSpan.FromMilliseconds(100) }, clock);
        var versions = app.Services.GetRequiredService<DataVersions>();
        using var client = app.GetTestClient();
        var sales = (await AnswerAsync(client, "/_data/board", token)).GetProperty("segments")[0].GetProperty("seals")[0].GetString();
        var address = "/_live?keys=sales,other,issue%3A7&seals=" + sales + ",,0123456789abcdef&page=%2Fboard&view=" + Uri.EscapeDataString(Issue) + ":other,issue%3A7&_at=x";
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(address, UriKind.Relative));
        request.Headers.Add("X-Aioros-Contract", Contract);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        await using var events = SseParser.Create(await response.Content.ReadAsStreamAsync(token)).EnumerateAsync(token).GetAsyncEnumerator(token);
        async Task<(string Type, string Data)> NextAsync() => await events.MoveNextAsync() ? (events.Current.EventType, events.Current.Data) : default;

        var open = await NextAsync();
        var caught = await NextAsync();
        versions.Invalidate("other");
        await clock.Timers.Reader.ReadAsync(token);
        versions.Invalidate("issue:7");
        versions.Invalidate("sales");
        clock.Advance(TimeSpan.FromMilliseconds(100));
        var next = await NextAsync();

        Assert.Equal("open", open.Type);
        Assert.Equal([("keys", "sales"), ("keys", "sales")], [caught, next]);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-1015")]
    public async Task AStreamThatNamesNoKeyWithItsSealIsRefusedAsync()
    {
        var token = TestContext.Current.CancellationToken;
        await using var app = await StartAsync(new SsrOptions { LiveHeartbeat = TimeSpan.Zero });
        var versions = app.Services.GetRequiredService<DataVersions>();
        using var client = app.GetTestClient();

        async Task<HttpStatusCode> StatusAsync(string address)
        {
            using var response = await client.GetAsync(new Uri(address, UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, token);
            return response.StatusCode;
        }

        var statuses = new[]
        {
            await StatusAsync("/_live?keys=sales"),
            await StatusAsync("/_live?keys=sales&seals=" + new DataVersions().Seal("visitor", "sales")),
            await StatusAsync("/_live?keys=sales&seals=" + versions.Seal("user:Ada", "sales")),
            await StatusAsync("/_live?keys=sales&seals=0123456789abcdef"),
        };

        Assert.All(statuses, static status => Assert.Equal(HttpStatusCode.Conflict, status));
        Assert.Equal(0, versions.Watchers);
    }

    private static string Sealed(JsonElement answer) =>
        string.Join(',', answer.GetProperty("keys").EnumerateArray().Select(static key => key.GetString()))
        + (answer.TryGetProperty("seals", out var seals) ? " | " + string.Join(',', seals.EnumerateArray().Select(static seal => seal.GetString())) : string.Empty);

    private static async Task<JsonElement> AnswerAsync(HttpClient client, string address, CancellationToken token, string? view = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(address, UriKind.Relative));
        request.Headers.Add("X-Aioros-Contract", Contract);
        if (view is not null)
        {
            request.Headers.Add(Aioros.Runtime.Pages.RemoteLoaderResults.ViewHeader, view);
        }

        using var response = await client.SendAsync(request, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
        return document.RootElement.Clone();
    }

    private static PageDefinition[] Pages() =>
    [
        new PageDefinition("/board", "Pages/board/Page.axaml", static _ => null, [], Live: true)
        {
            DataContract = Contract,
            Loader = Reading("board", "sales"),
            Views = [new ViewInstance(Issue, 0, new ViewDefinition("Views/Issue.axaml", static _ => null) { Loader = Reading("issue", "other", "issue:7") })],
        },
        new PageDefinition("/still", "Pages/still/Page.axaml", static _ => null, []) { DataContract = Contract, Loader = Reading("still", "sales") },
    ];

    private static LoaderDefinition Reading(string data, params string[] keys) =>
        new(
            (services, _, _) =>
            {
                foreach (var key in keys)
                {
                    services.GetRequiredService<IDataKeys>().Read(key);
                }

                return ValueTask.FromResult(new LoaderOutcome(data));
            },
            static (_, _) => null)
        {
            Write = static (writer, data) => writer.WriteStringValue((string?)data),
            Read = static element => element.GetString(),
        };

    private static async Task<WebApplication> StartAsync(SsrOptions options, TimeProvider? clock = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<DataVersions>().AddSingleton(options).AddAuthorization();
        if (clock is not null)
        {
            builder.Services.AddSingleton(clock);
        }

        var app = builder.Build();
        app.Use((http, next) =>
        {
            if (http.Request.Query["as"].ToString() is { Length: > 0 } user)
            {
                http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, user)], "test"));
            }

            return next(http);
        });
        app.MapPageData(Pages());
        app.MapLiveKeys(Pages());
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }
}
