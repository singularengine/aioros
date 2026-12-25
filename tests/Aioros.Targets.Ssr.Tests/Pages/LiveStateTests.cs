using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Live;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Ssr.Tests.Pages;

public sealed partial class LiveStateTests
{
    private sealed class Stream(SignalStream body, CancellationTokenSource abort, Task live) : IAsyncDisposable
    {
        public SignalStream Body => body;

        public async ValueTask DisposeAsync()
        {
            await abort.CancelAsync();
            await live;
            abort.Dispose();
        }
    }

    private static (Site Site, PageDefinition Page, List<Model> Models) Live()
    {
        var site = new Site();
        site.Engine.Plan = new RenderPlan([], [new LiteralNode("<p>"), new ValueNode(static model => ((Model)model!).Title), new LiteralNode("</p>")], []);
        site.Engine.Command = static models =>
        {
            ((Model)models[0]!).Title = "Pressed";
            return ValueTask.CompletedTask;
        };
        var models = new List<Model>();
        var page = new PageDefinition("/inbox", "Pages/inbox/Page.axaml", _ =>
        {
            var model = new Model("Start");
            models.Add(model);
            return model;
        }, [], Live: true);
        return (site, page, models);
    }

    private const string Browser = "0123456789abcdef0123456789abcdef";

    private static Task<(Stream Stream, string Name)> OpenAsync(Site site, PageDefinition page, string? user = null) => OpenAsync(site, page, user, Browser);

    private static async Task<(Stream Stream, string Name)> OpenAsync(Site site, PageDefinition page, string? user, string? visitor, string scheme = "test")
    {
        var body = new SignalStream();
        var abort = new CancellationTokenSource();
        var http = Site.Http(body: body);
        http.RequestAborted = abort.Token;
        http.Request.Path = "/inbox/live";
        Sign(http, user, visitor, scheme);

        var live = LiveUpdates.StreamAsync(http, page, site.Handler);
        var opening = await body.Writes.ReadAsync(TestContext.Current.CancellationToken);
        return (new Stream(body, abort, live), Named().Match(opening).Groups[1].Value);
    }

    private static Task<HttpContext> PostAsync(Site site, PageDefinition page, string? name, string? user = null) => PostAsync(site, page, name, user, Browser);

    private static async Task<HttpContext> PostAsync(Site site, PageDefinition page, string? name, string? user, string? visitor, string scheme = "test")
    {
        var http = Site.Http();
        http.Request.Method = "POST";
        http.Request.ContentType = "application/x-www-form-urlencoded";
        http.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("_btn=0%7C"));
        if (name is not null)
        {
            http.Request.Headers[LiveStates.Header] = name;
        }

        Sign(http, user, visitor, scheme);
        await site.Handler.PostAsync(http, page);
        return http;
    }

    private static async Task<string> AnswerAsync(HttpContext http, CancellationToken cancellationToken)
    {
        http.Response.Body.Position = 0;
        return await new StreamReader(http.Response.Body).ReadToEndAsync(cancellationToken);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-607")]
    public async Task APostAnsweredWithTheWholePageIsNotPushedBackToItsConnectionAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var (site, page, models) = Live();
        var clock = new TimerClock();
        await using var services = new ServiceCollection()
            .AddSingleton<TimeProvider>(clock)
            .AddSingleton(new Aioros.Targets.Ssr.Hosting.SsrOptions { LiveHeartbeat = TimeSpan.FromSeconds(15) })
            .BuildServiceProvider();
        var body = new SignalStream();
        using var abort = new CancellationTokenSource();
        var http = Site.Http(body: body);
        http.RequestServices = services;
        http.RequestAborted = abort.Token;
        http.Request.Path = "/inbox/live";
        Sign(http, null, Browser, "test");
        var live = LiveUpdates.StreamAsync(http, page, site.Handler);
        var name = Named().Match(await body.Writes.ReadAsync(token)).Groups[1].Value;
        await clock.Timers.Reader.ReadAsync(token);
        var writes = new List<string>();

        var answer = await PostAsync(site, page, name);
        clock.Advance(TimeSpan.FromSeconds(15));
        writes.Add(await body.Writes.ReadAsync(token));
        await clock.Timers.Reader.ReadAsync(token);
        models[0].Title = "Played";
        writes.Add(await body.Writes.ReadAsync(token));
        await abort.CancelAsync();
        await live;

        Assert.Contains("<p>Pressed</p>", await AnswerAsync(answer, token), StringComparison.Ordinal);
        Assert.Equal([": keep-alive\n\n", "data: <p>Played</p>\n\n"], writes);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-608")]
    public async Task ALivePagesStreamAnnouncesWhenItOpensAndWhenItClosesAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var (site, page, models) = Live();
        var bus = new Aioros.Runtime.Events.EventBus();
        await using var services = new ServiceCollection().AddSingleton<Aioros.Events.IEventBus>(bus).BuildServiceProvider();
        await using var opened = bus.SubscribeAsync<LivePageOpened>(token).GetAsyncEnumerator(token);
        await using var closed = bus.SubscribeAsync<LivePageClosed>(token).GetAsyncEnumerator(token);
        var body = new SignalStream();
        using var abort = new CancellationTokenSource();
        var http = Site.Http(body: body);
        http.RequestServices = services;
        http.RequestAborted = abort.Token;
        http.Request.Path = "/inbox/live";
        Sign(http, null, Browser, "test");

        var live = LiveUpdates.StreamAsync(http, page, site.Handler);
        Assert.True(await opened.MoveNextAsync());
        await body.Writes.ReadAsync(token);
        await abort.CancelAsync();
        await live;
        Assert.True(await closed.MoveNextAsync());

        Assert.Equal("/inbox", opened.Current.Path);
        Assert.Same(models[0], opened.Current.Model);
        Assert.Equal("/inbox", closed.Current.Path);
        Assert.Same(models[0], closed.Current.Model);
        Assert.Same(http.User, opened.Current.User);
        Assert.Same(http.User, closed.Current.User);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-609")]
    public async Task ALiveStreamRendersOnceForTheChangesMadeBeforeTheEnginesRequestsDrainAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var (site, page, models) = Live();
        var queue = new HeldQueue();
        await using var services = new ServiceCollection().AddSingleton<IEngineDrain>(queue).BuildServiceProvider();
        var body = new SignalStream();
        using var abort = new CancellationTokenSource();
        var http = Site.Http(body: body);
        http.RequestServices = services;
        http.RequestAborted = abort.Token;
        http.Request.Path = "/inbox/live";
        Sign(http, null, Browser, "test");
        var live = LiveUpdates.StreamAsync(http, page, site.Handler);
        await body.Writes.ReadAsync(token);
        var writes = new List<string>();

        models[0].Title = "One";
        var first = await queue.Waits.ReadAsync(token);
        models[0].Title = "Two";
        first.SetResult();
        writes.Add(await body.Writes.ReadAsync(token));
        (await queue.Waits.ReadAsync(token)).SetResult();
        models[0].Title = "Three";
        (await queue.Waits.ReadAsync(token)).SetResult();
        writes.Add(await body.Writes.ReadAsync(token));
        await abort.CancelAsync();
        await live;

        Assert.Equal(["data: <p>Two</p>\n\n", "data: <p>Three</p>\n\n"], writes);
    }

    private sealed class HeldQueue : IEngineDrain
    {
        private readonly System.Threading.Channels.Channel<TaskCompletionSource> _waits = System.Threading.Channels.Channel.CreateUnbounded<TaskCompletionSource>();

        public System.Threading.Channels.ChannelReader<TaskCompletionSource> Waits => _waits.Reader;

        public async ValueTask DrainedAsync(CancellationToken cancellationToken)
        {
            var wait = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _waits.Writer.TryWrite(wait);
            await wait.Task.WaitAsync(cancellationToken);
        }
    }

    private static void Sign(HttpContext http, string? user, string? visitor, string scheme)
    {
        if (user is not null)
        {
            http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, user)], scheme));
        }
        else if (visitor is not null)
        {
            http.Request.Headers.Cookie = "aioros-visitor=" + visitor;
        }
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-500")]
    public async Task APostReachesALiveConnectionOnlyFromTheVisitorWhoOpenedItAsync()
    {
        var (site, page, models) = Live();
        var (anonymous, name) = await OpenAsync(site, page, null, Browser);
        await using var anonymousStream = anonymous;
        var (signed, signedName) = await OpenAsync(site, page, "ada", null);
        await using var signedStream = signed;

        var answers = new List<HttpContext>
        {
            await PostAsync(site, page, name, null, null),
            await PostAsync(site, page, name, null, "fedcba9876543210fedcba9876543210"),
            await PostAsync(site, page, signedName, "ada", null, "other"),
        };
        var refused = models.Take(2).Select(static model => model.Title).ToList();
        var own = await PostAsync(site, page, name, null, Browser);

        Assert.Equal(["Start", "Start"], refused);
        Assert.All(answers, static answer => Assert.False(answer.Response.Headers.ContainsKey(LiveStates.KeptHeader)));
        Assert.Equal("0", own.Response.Headers[LiveStates.KeptHeader].ToString());
        Assert.Equal("Pressed", models[0].Title);
        Assert.Contains("<p>Pressed</p>", await AnswerAsync(own, TestContext.Current.CancellationToken), StringComparison.Ordinal);
        Assert.False(signed.Body.Writes.TryRead(out _));
    }

    [Fact]
    [Trait("AC", "SSR-499")]
    public async Task ACarriageReturnInALiveEventsDataStaysDataAsync()
    {
        var buffer = new System.Buffers.ArrayBufferWriter<byte>();

        LiveUpdates.Event(buffer, "<p>a\revent: connection\r\nb\rleft</p>"u8, LiveUpdates.ViewsEvent);

        var events = new List<(string Type, string Data)>();
        await foreach (var item in System.Net.ServerSentEvents.SseParser.Create(new MemoryStream(buffer.WrittenSpan.ToArray())).EnumerateAsync(TestContext.Current.CancellationToken))
        {
            events.Add((item.EventType, item.Data));
        }

        Assert.Equal([(LiveUpdates.ViewsEvent, "<p>a\nevent: connection\nb\nleft</p>")], events);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-259")]
    public async Task APostNamingItsConnectionRunsOnThatConnectionsModelsAsync()
    {
        var (site, page, models) = Live();
        var (first, name) = await OpenAsync(site, page);
        await using var firstStream = first;
        var (second, _) = await OpenAsync(site, page);
        await using var secondStream = second;

        var answer = await PostAsync(site, page, name);

        Assert.Matches("^[0-9a-f]{32}$", name);
        Assert.Equal(["Pressed", "Start"], models.Select(static model => model.Title));
        Assert.Contains("<p>Pressed</p>", await AnswerAsync(answer, TestContext.Current.CancellationToken), StringComparison.Ordinal);
        Assert.Equal("0", answer.Response.Headers[LiveStates.KeptHeader].ToString());
        Assert.False(second.Body.Writes.TryRead(out _));
    }

    [Fact]
    [Trait("AC", "SSR-260")]
    public async Task APostNamingNoConnectionOfItsOwnLoadsItsModelsAnewAsync()
    {
        var (site, page, models) = Live();
        var other = page with { Route = "/other", Source = "Pages/other/Page.axaml" };
        var (stream, name) = await OpenAsync(site, page, user: "ada");
        var answers = new List<HttpContext>
        {
            await PostAsync(site, page, null, "ada"),
            await PostAsync(site, page, "0123456789abcdef0123456789abcdef", "ada"),
            await PostAsync(site, other, name, "ada"),
            await PostAsync(site, page, name, "grace"),
        };
        await stream.DisposeAsync();
        answers.Add(await PostAsync(site, page, name, "ada"));

        Assert.Equal("Start", models[0].Title);
        Assert.Equal(6, models.Count);
        Assert.All(answers, static answer => Assert.False(answer.Response.Headers.ContainsKey(LiveStates.KeptHeader)));
        Assert.False(stream.Body.Writes.TryRead(out _));
        Assert.Equal(0, site.Handler.Live.Count);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-282")]
    public async Task PostsNamingOneConnectionRunOneAtATimeAsync()
    {
        var (site, page, _) = Live();
        var gate = new TaskCompletionSource();
        var entered = new TaskCompletionSource();
        var order = new List<string>();
        var presses = 0;
        site.Engine.Command = async models =>
        {
            if (Interlocked.Increment(ref presses) == 1)
            {
                order.Add("first");
                entered.SetResult();
                await gate.Task;
                ((Model)models[0]!).Title = "First";
                order.Add("first answered");
                return;
            }

            order.Add("second");
            ((Model)models[0]!).Title = "Second";
        };
        var (stream, name) = await OpenAsync(site, page);
        await using var live = stream;

        var first = PostAsync(site, page, name);
        await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        var second = PostAsync(site, page, name);
        gate.SetResult();
        var answers = await Task.WhenAll(first, second).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["first", "first answered", "second"], order);
        Assert.All(answers, static answer => Assert.Matches("^[0-9]+$", answer.Response.Headers[LiveStates.KeptHeader].ToString()));
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-283")]
    public async Task APostsReloadedPageBecomesItsConnectionsAsync()
    {
        var (site, _, _) = Live();
        var runs = 0;
        var models = new List<Model>();
        var page = new PageDefinition("/inbox", "Pages/inbox/Page.axaml", static _ => throw new InvalidOperationException("A model with a loader is created from its data."), [], Live: true)
        {
            Loader = new LoaderDefinition(
                (_, _, _) => ValueTask.FromResult(new LoaderOutcome($"run {++runs}")),
                (_, data) =>
                {
                    var model = new Model((string)data!);
                    models.Add(model);
                    return model;
                }),
        };
        var (stream, name) = await OpenAsync(site, page);
        await using var live = stream;

        var answer = await PostAsync(site, page, name);

        models[^1].Title = "Changed";
        var pushed = await live.Body.Writes.ReadAsync(TestContext.Current.CancellationToken);

        Assert.Equal("0", answer.Response.Headers[LiveStates.KeptHeader].ToString());
        Assert.Equal(["Pressed", "Changed"], models.Select(static model => model.Title));
        Assert.Contains("<p>run 2</p>", await AnswerAsync(answer, TestContext.Current.CancellationToken), StringComparison.Ordinal);
        Assert.Contains("<p>Changed</p>", pushed, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "SSR-290")]
    public async Task APostOnAConnectionFollowsTheNavigationItsCommandAsksAsync()
    {
        var site = new Site();
        site.Engine.Plan = new RenderPlan([], [new LiteralNode("<p>"), new ValueNode(static model => ((Navigating)model!).Title), new LiteralNode("</p>")], []);
        site.Engine.Command = static async models =>
        {
            var model = (Navigating)models[0]!;
            if (model.Moves)
            {
                model.Moves = false;
                await model.Navigator.NavigateAsync(new Aioros.Navigation.NavigationRequest("?range=7d"), CancellationToken.None);
            }
        };
        var page = new PageDefinition("/inbox", "Pages/inbox/Page.axaml", static services => new Navigating((Aioros.Navigation.INavigator)services.GetService(typeof(Aioros.Navigation.INavigator))!), [], Live: true);
        var body = new SignalStream();
        using var abort = new CancellationTokenSource();
        var stream = Site.Http(body: body, navigator: true);
        stream.RequestAborted = abort.Token;
        stream.Request.Path = "/inbox/live";
        stream.Request.Headers.Cookie = "aioros-visitor=" + Browser;
        var live = LiveUpdates.StreamAsync(stream, page, site.Handler);
        var name = Named().Match(await body.Writes.ReadAsync(TestContext.Current.CancellationToken)).Groups[1].Value;
        async Task<HttpContext> PostOnAsync()
        {
            var http = Site.Http(navigator: true);
            http.Request.Method = "POST";
            http.Request.ContentType = "application/x-www-form-urlencoded";
            http.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("_btn=0%7C"));
            http.Request.Headers[LiveStates.Header] = name;
            http.Request.Headers.Cookie = "aioros-visitor=" + Browser;
            await site.Handler.PostAsync(http, page);
            return http;
        }

        var moved = await PostOnAsync();
        var stayed = await PostOnAsync();
        await abort.CancelAsync();
        await live;

        Assert.Equal((StatusCodes.Status303SeeOther, "/inbox?range=7d"), (moved.Response.StatusCode, moved.Response.Headers.Location.ToString()));
        Assert.Equal(StatusCodes.Status200OK, stayed.Response.StatusCode);
        Assert.Empty(stayed.Response.Headers.Location.ToString());
    }

    private sealed class Navigating(Aioros.Navigation.INavigator navigator)
    {
        public Aioros.Navigation.INavigator Navigator { get; } = navigator;

        public bool Moves { get; set; } = true;

        public string Title { get; } = "Inbox";
    }

    [GeneratedRegex("event: connection\ndata: ([0-9a-f]+)\n")]
    private static partial Regex Named();
}
