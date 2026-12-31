using Aioros.Functions;
using Aioros.Pages;
using Aioros.Runtime.Caching;
using Aioros.Runtime.Pages;
using Aioros.Targets.Ssr.Live;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Ssr.Tests.Pages;

public sealed class LiveStampTests
{
    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-990")]
    public async Task ALiveStreamOpenedOnAnotherServerBringsThePageUpToDateAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var inbox = new Inbox();
        await using var first = Services();
        await using var second = Services();
        var stamp = await inbox.AnswerAsync(first, token);

        var elsewhere = inbox.Open(second, stamp);
        await elsewhere.Stream.Writes.ReadAsync(token);
        var caught = await elsewhere.Stream.Writes.ReadAsync(token);
        await elsewhere.EndAsync();
        var here = inbox.Open(first, stamp);
        await here.Stream.Writes.ReadAsync(token);
        var opened = inbox.Runs;
        first.GetRequiredService<DataVersions>().Invalidate("sales");
        var later = await here.Stream.Writes.ReadAsync(token);
        await here.EndAsync();

        Assert.NotEqual(first.GetRequiredService<DataVersions>().Epoch, second.GetRequiredService<DataVersions>().Epoch);
        Assert.Equal("data: <p>run 2</p>\n\n", caught);
        Assert.Equal($"data: <p>run {opened + 1}</p>\n\n", later);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-991")]
    public async Task ALiveStreamWhoseStampHasNoEpochOrCannotBeReadBringsThePageUpToDateAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var inbox = new Inbox();
        await using var services = Services();
        var versions = services.GetRequiredService<DataVersions>();
        await inbox.AnswerAsync(services, token);
        var caught = new List<(string Stamp, string Push, int Runs)>();

        foreach (var stamp in new[] { "0", ".0", versions.Epoch + ".", versions.Epoch + ".x" })
        {
            var live = inbox.Open(services, stamp);
            await live.Stream.Writes.ReadAsync(token);
            caught.Add((stamp, await live.Stream.Writes.ReadAsync(token), inbox.Runs));
            await live.EndAsync();
        }

        var unstamped = inbox.Open(services, null);
        await unstamped.Stream.Writes.ReadAsync(token);
        var opened = inbox.Runs;
        versions.Invalidate("sales");
        var later = await unstamped.Stream.Writes.ReadAsync(token);
        await unstamped.EndAsync();

        Assert.All(caught, static push => Assert.Equal($"data: <p>run {push.Runs}</p>\n\n", push.Push));
        Assert.Equal($"data: <p>run {opened + 1}</p>\n\n", later);
    }

    /// <summary>A live page whose loader reads <c>sales</c> and counts its runs, answered and streamed by the services given.</summary>
    private sealed class Inbox
    {
        private readonly Site _site = new();

        private int _runs;

        public Inbox()
        {
            Page = new PageDefinition("/inbox", "Pages/inbox/Page.axaml", static _ => throw new InvalidOperationException("A model with a loader is created from its data."), [], Live: true)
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
        }

        public PageDefinition Page { get; }

        public int Runs => Volatile.Read(ref _runs);

        /// <summary>Answers the page and returns the stamp its answer wrote.</summary>
        public async Task<string> AnswerAsync(IServiceProvider services, CancellationToken cancellationToken)
        {
            var answer = Site.Http();
            answer.RequestServices = services.CreateScope().ServiceProvider;
            answer.Request.Path = "/inbox";
            await _site.Handler.GetAsync(answer, Page);
            answer.Response.Body.Position = 0;
            var html = await new StreamReader(answer.Response.Body).ReadToEndAsync(cancellationToken);
            return System.Text.RegularExpressions.Regex.Match(html, "<meta name=\"aioros-live-at\" content=\"([^\"]+)\">").Groups[1].Value;
        }

        /// <summary>Opens the page's stream with <paramref name="stamp"/>, or with no stamp.</summary>
        public Live Open(IServiceProvider services, string? stamp)
        {
            var abort = new CancellationTokenSource();
            var stream = new SignalStream();
            var http = Site.Http(body: stream);
            http.RequestServices = services.CreateScope().ServiceProvider;
            http.Request.Path = "/inbox/live";
            if (stamp is not null)
            {
                http.Request.QueryString = new QueryString("?_at=" + Uri.EscapeDataString(stamp));
            }

            http.RequestAborted = abort.Token;
            return new Live(LiveUpdates.StreamAsync(http, Page, _site.Handler), stream, abort);
        }
    }

    private sealed record Live(Task Streaming, SignalStream Stream, CancellationTokenSource Abort)
    {
        public async Task EndAsync()
        {
            await Abort.CancelAsync();
            await Streaming;
            Abort.Dispose();
        }
    }

    private static ServiceProvider Services() => new ServiceCollection()
        .AddSingleton(TimeProvider.System)
        .AddSingleton(new Aioros.Targets.Ssr.Hosting.SsrOptions())
        .AddSingleton<DataVersions>()
        .AddScoped<PageNavigator>()
        .AddScoped<Aioros.Navigation.INavigator>(static services => services.GetRequiredService<PageNavigator>())
        .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
}
