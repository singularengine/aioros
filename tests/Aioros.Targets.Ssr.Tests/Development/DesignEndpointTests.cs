using System.Collections.Immutable;
using System.Net;
using System.Text;
using System.Text.Json;
using Aioros.Pages;
using Aioros.Runtime.Design;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Development;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Pages;
using Aioros.Targets.Ssr.Tests.Pages;
using Aioros.Targets.Ssr.Themes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Ssr.Tests.Development;

public sealed class DesignEndpointTests
{
    private const string Token = "0123456789abcdef";

    private static SsrOptions Options(string? token = Token) => new() { Development = true, DevelopmentToken = token };

    [Fact]
    [Trait("AC", "DESIGN-05")]
    public async Task TheDesignEndpointsAnswerOnlyTheToolThatStartedTheAppAsync()
    {
        var feed = new RecordingFeed();
        var pages = (IReadOnlyList<PageDefinition>)[Site.Page(static () => new Model())];
        Func<HttpContext, Task>[] endpoints =
        [
            DesignEndpoints.PushAsync,
            DesignEndpoints.RevertAsync,
            http => DesignEndpoints.RoutesAsync(http, pages),
            http => DesignEndpoints.CheckAsync(http, pages),
            http => DesignEndpoints.EnginePagesAsync(http, pages),
        ];
        (SsrOptions Options, string? Token, IPAddress From)[] refused =
        [
            (Options(), null, IPAddress.Loopback),
            (Options(), "fedcba9876543210", IPAddress.Loopback),
            (Options(), Token, IPAddress.Parse("203.0.113.20")),
            (Options(null), Token, IPAddress.Loopback),
        ];

        var statuses = new List<int>();
        foreach (var endpoint in endpoints)
        {
            foreach (var (options, token, from) in refused)
            {
                var http = Http(options, feed, """{"source":"Pages/inbox/Page.axaml","xaml":"<UserControl />","route":"/inbox"}""", token, from);
                await endpoint(http);
                statuses.Add(http.Response.StatusCode);
            }
        }

        Assert.All(statuses, static status => Assert.Equal(403, status));
        Assert.Equal(20, statuses.Count);
        Assert.Empty(feed.Calls);
    }

    [Fact]
    [Trait("AC", "DESIGN-06")]
    public async Task RoutesAreListedWithWhatServesEachAsync()
    {
        var view = new ViewDefinition("Pages/inbox/Recent.axaml", static _ => null);
        var inbox = new PageDefinition("/inbox/{id}", "Pages/inbox/[id]/Page.axaml", static _ => null, [new LayoutDefinition("Pages/Layout.axaml", static _ => null)], Live: true)
        {
            Loader = new LoaderDefinition(static (_, _, _) => ValueTask.FromResult<LoaderOutcome>(default!), static (_, data) => data),
            Views = [new ViewInstance("recent", 1, view)],
            Access = [new PageAccess("Staff", "staff")],
            Platforms = PagePlatforms.Web | PagePlatforms.Desktop,
        };
        var settings = new PageDefinition("/settings", "Pages/settings/Page.axaml", static _ => null, []) { Platforms = PagePlatforms.Desktop };
        var http = Http(Options(), new RecordingFeed(), string.Empty, Token, IPAddress.Loopback);

        await DesignEndpoints.RoutesAsync(http, [inbox, settings]);

        using var answer = Answer(http);
        Assert.Equal(200, http.Response.StatusCode);
        var routes = answer.RootElement.GetProperty("routes").EnumerateArray().ToList();
        Assert.Equal(2, routes.Count);
        var first = routes[0];
        Assert.Equal("/inbox/{id}", first.GetProperty("route").GetString());
        Assert.Equal("Pages/inbox/[id]/Page.axaml", first.GetProperty("source").GetString());
        Assert.Equal(["Pages/Layout.axaml"], first.GetProperty("layouts").EnumerateArray().Select(static layout => layout.GetString()));
        Assert.Equal(["Pages/inbox/Recent.axaml"], first.GetProperty("views").EnumerateArray().Select(static layout => layout.GetString()));
        Assert.True(first.GetProperty("loader").GetBoolean());
        Assert.True(first.GetProperty("live").GetBoolean());
        Assert.Equal(["web", "desktop"], first.GetProperty("platforms").EnumerateArray().Select(static platform => platform.GetString()));
        var access = Assert.Single(first.GetProperty("access").EnumerateArray());
        Assert.Equal(("Staff", "staff"), (access.GetProperty("policy").GetString(), access.GetProperty("roles").GetString()));
        Assert.Equal(["desktop"], routes[1].GetProperty("platforms").EnumerateArray().Select(static platform => platform.GetString()));
        Assert.False(routes[1].GetProperty("loader").GetBoolean());
        Assert.Empty(routes[1].GetProperty("access").EnumerateArray());
    }

    [Fact]
    [Trait("AC", "DESIGN-07")]
    public async Task ARoutesPlanIsCheckedWithItsPostsVerifiedAsync()
    {
        var engine = new FakeEngine();
        var feed = new RecordingFeed { Parsed = new DesignError("Unexpected end of file", 3, 7) };
        var services = Services(engine, feed);
        var pages = (IReadOnlyList<PageDefinition>)[Site.Page(static () => new Model())];

        var planned = Http(Options(), feed, """{"route":"/inbox"}""", Token, IPAddress.Loopback, services);
        await DesignEndpoints.CheckAsync(planned, pages);
        var unplannedEngine = new FakeEngine { Reusable = false, Failure = "Button.Command is the action 'Missing'" };
        var unplanned = Http(Options(), feed, """{"route":"/inbox"}""", Token, IPAddress.Loopback, Services(unplannedEngine, feed));
        await DesignEndpoints.CheckAsync(unplanned, pages);
        var unknown = Http(Options(), feed, """{"route":"/nowhere"}""", Token, IPAddress.Loopback, services);
        await DesignEndpoints.CheckAsync(unknown, pages);
        var text = Http(Options(), feed, """{"xaml":"<UserControl"}""", Token, IPAddress.Loopback, services);
        await DesignEndpoints.CheckAsync(text, pages);
        feed.Parsed = null;
        var parsing = Http(Options(), feed, """{"xaml":"<UserControl />"}""", Token, IPAddress.Loopback, services);
        await DesignEndpoints.CheckAsync(parsing, pages);

        using var kept = Answer(planned);
        using var engineAnswered = Answer(unplanned);
        using var missing = Answer(unknown);
        using var failing = Answer(text);
        using var parses = Answer(parsing);
        Assert.Equal((200, 200, 404, 200, 200), (planned.Response.StatusCode, unplanned.Response.StatusCode, unknown.Response.StatusCode, text.Response.StatusCode, parsing.Response.StatusCode));
        Assert.True(kept.RootElement.GetProperty("parses").GetBoolean());
        var plan = kept.RootElement.GetProperty("plan");
        Assert.True(plan.GetProperty("reusable").GetBoolean());
        Assert.Equal(JsonValueKind.Null, plan.GetProperty("failure").ValueKind);
        Assert.Equal(JsonValueKind.Array, plan.GetProperty("warnings").ValueKind);
        var posts = kept.RootElement.GetProperty("posts");
        Assert.Equal(JsonValueKind.Number, posts.GetProperty("verified").ValueKind);
        Assert.Equal(JsonValueKind.Array, posts.GetProperty("diverging").ValueKind);
        Assert.Equal(JsonValueKind.Number, posts.GetProperty("unverified").ValueKind);
        Assert.Equal(JsonValueKind.Array, posts.GetProperty("localInputs").GetProperty("proven").ValueKind);
        var refused = engineAnswered.RootElement.GetProperty("plan");
        Assert.False(refused.GetProperty("reusable").GetBoolean());
        Assert.Equal("Button.Command is the action 'Missing'", refused.GetProperty("failure").GetString());
        Assert.Equal("unknown-route", missing.RootElement.GetProperty("code").GetString());
        Assert.False(failing.RootElement.GetProperty("parses").GetBoolean());
        var error = failing.RootElement.GetProperty("error");
        Assert.Equal(("Unexpected end of file", 3, 7), (error.GetProperty("message").GetString(), error.GetProperty("line").GetInt32(), error.GetProperty("column").GetInt32()));
        Assert.True(parses.RootElement.GetProperty("parses").GetBoolean());
        Assert.False(parses.RootElement.TryGetProperty("plan", out _));
    }

    [Fact]
    [Trait("AC", "DESIGN-08")]
    public async Task TheEnginesPagesAndMissesAreListedAsync()
    {
        var engine = new FakeEngine { Reusable = false, Failure = "Button.Command is the action 'Missing'" };
        var services = Services(engine, new RecordingFeed());
        var page = Site.Page(static () => new Model());
        var site = new Site(fields: new FakeFields());
        site.Engine.PlanFor = _ => site.Engine.Renders.Count == 1 ? Learned : site.Engine.Plan!;
        site.Engine.Plan = new RenderPlan([], [new LiteralNode("<p>engine</p>")], []);
        foreach (var title in (string[])["Known", "Other", "Other"])
        {
            var miss = Site.Http();
            miss.RequestServices = services;
            await site.Handler.GetAsync(miss, Site.Page(() => new Model(title)));
        }

        var http = Http(Options(), new RecordingFeed(), string.Empty, Token, IPAddress.Loopback, services);
        await DesignEndpoints.EnginePagesAsync(http, [page]);

        using var answer = Answer(http);
        Assert.Equal(200, http.Response.StatusCode);
        var listed = Assert.Single(answer.RootElement.GetProperty("pages").EnumerateArray());
        Assert.Equal("/inbox", listed.GetProperty("route").GetString());
        Assert.Equal("Button.Command is the action 'Missing'", listed.GetProperty("reason").GetString());
        Assert.Equal(JsonValueKind.Array, answer.RootElement.GetProperty("posts").ValueKind);
        var missed = Assert.Single(answer.RootElement.GetProperty("misses").EnumerateArray());
        Assert.Equal(("/inbox", "page", 2, "an unknown title"), (missed.GetProperty("route").GetString(), missed.GetProperty("answer").GetString(), missed.GetProperty("count").GetInt32(), missed.GetProperty("reason").GetString()));
    }

    [Fact]
    [Trait("AC", "DESIGN-09")]
    public void ADesignRequestFixesTheTheme()
    {
        static string Theme(SsrOptions options, string? header, IPAddress from)
        {
            var http = new DefaultHttpContext { RequestServices = new ServiceCollection().AddSingleton(options).BuildServiceProvider() };
            http.Connection.RemoteIpAddress = from;
            http.Request.Host = new HostString("localhost");
            http.Request.Headers.Cookie = ThemeSwitch.Cookie + "=light";
            if (header is not null)
            {
                http.Request.Headers[DesignRequests.Header] = header;
            }

            return ThemeSwitch.Of(http);
        }

        Assert.Equal("dark", Theme(Options(), $"token={Token}; theme=dark", IPAddress.Loopback));
        Assert.Equal("dark", Theme(Options(), $"theme=dark;token={Token}", IPAddress.IPv6Loopback));
        Assert.Equal("light", Theme(Options(), "token=fedcba9876543210; theme=dark", IPAddress.Loopback));
        Assert.Equal("light", Theme(Options(), $"token={Token}; theme=dark", IPAddress.Parse("203.0.113.20")));
        Assert.Equal("light", Theme(Options(null), $"token={Token}; theme=dark", IPAddress.Loopback));
        Assert.Equal("light", Theme(Options(), null, IPAddress.Loopback));
    }

    [Fact]
    [Trait("AC", "DESIGN-10")]
    public async Task ADesignRequestFixesTheCultureAsync()
    {
        var site = new Site(Options());
        site.Engine.Reusable = false;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddHttpContextAccessor().AddLocalizedRequests()
            .AddRequestLocalization(static options => options.SetDefaultCulture("en-US").AddSupportedCultures("en-US", "fr-FR").AddSupportedUICultures("en-US", "fr-FR"));
        await using var app = builder.Build();
        app.MapAiorosPages([Site.Page(static () => new Model())]);
        await app.StartAsync(TestContext.Current.CancellationToken);
        var server = app.GetTestServer();

        async Task<string> CultureAsync(string? header, IPAddress from)
        {
            var before = site.Engine.Cultures.Count;
            await server.SendAsync(http =>
            {
                http.Request.Method = "GET";
                http.Request.Path = "/inbox";
                http.Request.Headers.AcceptLanguage = "en-US";
                http.Connection.RemoteIpAddress = from;
                http.Request.Host = new HostString("localhost");
                if (header is not null)
                {
                    http.Request.Headers[DesignRequests.Header] = header;
                }
            }, TestContext.Current.CancellationToken);
            return site.Engine.Cultures.Count > before ? site.Engine.Cultures[^1] : "cached";
        }

        Assert.Equal("fr-FR/fr-FR", await CultureAsync($"token={Token}; culture=fr-FR", IPAddress.Loopback));
        Assert.Equal("en-US/en-US", await CultureAsync($"token={Token}; culture=de-DE", IPAddress.Loopback));
        Assert.Equal("en-US/en-US", await CultureAsync($"token=fedcba9876543210; culture=fr-FR", IPAddress.Loopback));
        Assert.Equal("en-US/en-US", await CultureAsync($"token={Token}; culture=fr-FR", IPAddress.Parse("203.0.113.20")));
    }

    [Fact]
    [Trait("AC", "DESIGN-13")]
    public async Task GuardedPagesAreCheckedAndCapturedAsADesignUserAsync()
    {
        var engine = new FakeEngine();
        var feed = new RecordingFeed();
        var services = Services(engine, feed);
        var guarded = new Guarded();
        var pages = (IReadOnlyList<PageDefinition>)[new PageDefinition("/admin", "Pages/admin/Page.axaml", _ => guarded, [])];
        DefaultHttpContext Request(string body, string? user, string? query = null, string? token = Token, IPAddress? from = null)
        {
            var http = Http(Options(), feed, body, token, from ?? IPAddress.Loopback, services);
            if (query is not null)
            {
                http.Request.QueryString = new QueryString(query);
            }

            if (user is not null)
            {
                http.Request.Headers[DesignUser.Header] = user;
            }

            return http;
        }

        var anonymousCheck = Request("""{"route":"/admin"}""", null);
        await DesignEndpoints.CheckAsync(anonymousCheck, pages);
        var refusedCheck = Request("""{"route":"/admin"}""", "bob; reader");
        await DesignEndpoints.CheckAsync(refusedCheck, pages);
        var designedCheck = Request("""{"route":"/admin"}""", "ada; admin, editor");
        await DesignEndpoints.CheckAsync(designedCheck, pages);
        var checkedAs = guarded.User;
        var capture = new FakeCapture();
        var anonymousCapture = Request(string.Empty, null, "?path=/admin");
        await CaptureEndpoint.HandleAsync(anonymousCapture, pages, capture, Options());
        var refusedCapture = Request(string.Empty, "bob; reader", "?path=/admin");
        await CaptureEndpoint.HandleAsync(refusedCapture, pages, capture, Options());
        var designedCapture = Request(string.Empty, "ada; admin, editor", "?path=/admin");
        await CaptureEndpoint.HandleAsync(designedCapture, pages, capture, Options());
        var elsewhere = Request("""{"route":"/admin"}""", "ada; admin", from: IPAddress.Parse("10.0.0.2"));
        await DesignEndpoints.CheckAsync(elsewhere, pages);

        using var anonymous = Answer(anonymousCheck);
        using var refused = Answer(refusedCheck);
        using var designed = Answer(designedCheck);
        Assert.Equal("sign-in-required", anonymous.RootElement.GetProperty("refused").GetProperty("code").GetString());
        Assert.False(anonymous.RootElement.TryGetProperty("parses", out _));
        Assert.Equal("forbidden", refused.RootElement.GetProperty("refused").GetProperty("code").GetString());
        Assert.True(designed.RootElement.GetProperty("parses").GetBoolean());
        Assert.False(designed.RootElement.TryGetProperty("refused", out _));
        Assert.Equal("ada", checkedAs?.Identity?.Name);
        Assert.True(checkedAs!.IsInRole("admin") && checkedAs.IsInRole("editor"));
        Assert.Equal("ada", designedCheck.User.Identity?.Name);
        Assert.Equal(401, anonymousCapture.Response.StatusCode);
        using var anonymousCaptured = Answer(anonymousCapture);
        Assert.Equal("sign-in-required", anonymousCaptured.RootElement.GetProperty("code").GetString());
        Assert.Equal(403, refusedCapture.Response.StatusCode);
        Assert.Equal("image/png", designedCapture.Response.ContentType);
        Assert.Equal(403, elsewhere.Response.StatusCode);
    }

    private static RenderPlan Learned { get; } = new(
        [],
        [new LiteralNode("<p>"), new ValueNode(static model => (model as Model)?.Title is "Known" ? "learned" : throw new PlanMissException("an unknown title")), new LiteralNode("</p>"), new IdNode { Field = new SlotSpec("text") }],
        []);

    private static ServiceProvider Services(IPageEngine engine, IDesignFeed feed) =>
        new ServiceCollection().AddLogging().AddAiorosPages(Options()).AddSingleton(engine).AddSingleton(feed).BuildServiceProvider();

    private static DefaultHttpContext Http(SsrOptions options, IDesignFeed feed, string body, string? token, IPAddress from, IServiceProvider? services = null)
    {
        var http = new DefaultHttpContext
        {
            RequestServices = services ?? new ServiceCollection().AddSingleton(options).AddSingleton(feed).BuildServiceProvider(),
        };
        http.Connection.RemoteIpAddress = from;
        http.Request.Host = new HostString("localhost");
        http.Request.Method = body.Length == 0 ? "GET" : "POST";
        http.Request.ContentType = "application/json";
        http.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        http.Response.Body = new MemoryStream();
        if (token is not null)
        {
            http.Request.Headers[DevelopmentBuild.TokenHeader] = token;
        }

        return http;
    }

    private static JsonDocument Answer(HttpContext http)
    {
        http.Response.Body.Position = 0;
        return JsonDocument.Parse(http.Response.Body);
    }

    private sealed class RecordingFeed : IDesignFeed
    {
        public List<string> Calls { get; } = [];

        public DesignError? Parsed { get; set; }

        public ValueTask<DesignShown> ShowAsync(string source, string xaml, CancellationToken cancellationToken)
        {
            Calls.Add("show " + source);
            return ValueTask.FromResult(new DesignShown(DesignRefusal.None));
        }

        public ValueTask<DesignShown> RevertAsync(string source, CancellationToken cancellationToken)
        {
            Calls.Add("revert " + source);
            return ValueTask.FromResult(new DesignShown(DesignRefusal.None));
        }

        public ValueTask<DesignError?> ParseAsync(string xaml, CancellationToken cancellationToken)
        {
            Calls.Add("parse");
            return ValueTask.FromResult(Parsed);
        }
    }

    private sealed class Guarded : IPageModel
    {
        public string Title => "Admin";

        public string? RedirectTo => null;

        public System.Security.Claims.ClaimsPrincipal? User { get; private set; }

        public ValueTask LoadAsync(PageRequest request, CancellationToken cancellationToken)
        {
            if (request.User.Identity?.IsAuthenticated != true)
            {
                throw Aioros.Runtime.Functions.ServerFunctionFailures.Refused(401);
            }

            if (!request.User.IsInRole("admin"))
            {
                throw Aioros.Runtime.Functions.ServerFunctionFailures.Refused(403);
            }

            User = request.User;
            return ValueTask.CompletedTask;
        }
    }
}
