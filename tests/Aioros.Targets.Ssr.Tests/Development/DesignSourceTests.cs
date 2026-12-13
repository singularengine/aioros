using System.Net;
using System.Text.Json;
using Aioros.Pages;
using Aioros.Targets.Ssr.Development;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Tests.Pages;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Ssr.Tests.Development;

public sealed class DesignSourceTests : IAsyncLifetime
{
    private const string Token = "0123456789abcdef";

    private const string Scenarios = """
        { "scenarios": { "default": { "page": { "title": "Acme" } }, "empty": { "page": { "title": "Nothing yet" } } } }
        """;

    private readonly string _project = Directory.CreateTempSubdirectory("aioros-design-source-").FullName;

    private int _loads;

    private int _fakes;

    public async ValueTask InitializeAsync()
    {
        Directory.CreateDirectory(Path.Combine(_project, "Pages", "inbox"));
        await File.WriteAllTextAsync(Path.Combine(_project, "Pages", "inbox", "Page.scenarios.json"), Scenarios, TestContext.Current.CancellationToken);
        foreach (var page in (string[])["drafted", "plain"])
        {
            Directory.CreateDirectory(Path.Combine(_project, "Pages", page));
            await File.WriteAllTextAsync(Path.Combine(_project, "Pages", page, "Page.scenarios.json"), """{ "scenarios": { "default": { "page": { "title": "Drafted" } } } }""", TestContext.Current.CancellationToken);
        }
    }

    public ValueTask DisposeAsync()
    {
        Directory.Delete(_project, recursive: true);
        return ValueTask.CompletedTask;
    }

    [Fact]
    [Trait("AC", "CONTRACT-11")]
    public async Task ADesignRequestWithAMockSourceRendersThePageOnTheScenariosDataAsync()
    {
        var (app, site) = await StartAsync(development: true);
        await using var running = app;

        var mocked = await RequestAsync(app, $"token={Token}; source=mock:empty");
        var mockedModel = Single(site);
        var loadsAfterMock = _loads;
        var plain = await RequestAsync(app, $"token={Token}");
        var real = await RequestAsync(app, $"token={Token}; source=real");

        Assert.Equal(StatusCodes.Status200OK, mocked.Response.StatusCode);
        Assert.Equal(new Mock("Nothing yet"), mockedModel);
        Assert.Equal(0, loadsAfterMock);
        Assert.Equal((StatusCodes.Status200OK, StatusCodes.Status200OK), (plain.Response.StatusCode, real.Response.StatusCode));
        Assert.Equal([new Real("loaded"), new Real("loaded")], site.Engine.Renders.Skip(1).Select(static render => render.Models.Last()));
    }

    [Fact]
    [Trait("AC", "CONTRACT-12")]
    public async Task ADesignRequestWithAFakeSourceRendersThePageOnTheFakeAsync()
    {
        var (app, site) = await StartAsync(development: true);
        await using var running = app;

        var answer = await RequestAsync(app, $"token={Token}; source=fake:InboxFake");

        Assert.Equal(StatusCodes.Status200OK, answer.Response.StatusCode);
        Assert.Equal(new Fake("from Clock"), Single(site));
        Assert.Equal((1, 0), (_fakes, _loads));
    }

    [Fact]
    [Trait("AC", "CONTRACT-13")]
    public async Task AnUnknownFakeOrSourceIsRefusedAsync()
    {
        var (app, site) = await StartAsync(development: true);
        await using var running = app;

        var fake = await RequestAsync(app, $"token={Token}; source=fake:Missing");
        var source = await RequestAsync(app, $"token={Token}; source=live");

        Assert.Equal(StatusCodes.Status400BadRequest, fake.Response.StatusCode);
        Assert.Equal("""{"code":"unknown-fake","fakes":["InboxFake"]}""", await BodyAsync(fake));
        Assert.Equal(StatusCodes.Status400BadRequest, source.Response.StatusCode);
        Assert.Equal("""{"code":"unknown-source"}""", await BodyAsync(source));
        Assert.Empty(site.Engine.Renders);
        Assert.Equal((0, 0), (_fakes, _loads));
    }

    [Fact]
    [Trait("AC", "CONTRACT-14")]
    public async Task AScenarioThePageDoesNotHaveIsRefusedAsync()
    {
        var (app, site) = await StartAsync(development: true);
        await using var running = app;

        var crowded = await RequestAsync(app, $"token={Token}; source=mock:crowded");
        var unfiled = await RequestAsync(app, $"token={Token}; source=mock:default", "/bare");

        Assert.Equal((StatusCodes.Status400BadRequest, StatusCodes.Status400BadRequest), (crowded.Response.StatusCode, unfiled.Response.StatusCode));
        Assert.Equal("""{"code":"unknown-scenario","source":"Pages/inbox/Page.axaml","scenario":"crowded"}""", await BodyAsync(crowded));
        Assert.Equal("""{"code":"unknown-scenario","source":"Pages/bare/Page.axaml","scenario":"default"}""", await BodyAsync(unfiled));
        Assert.Empty(site.Engine.Renders);
        Assert.Equal(0, _loads);
    }

    [Fact]
    [Trait("AC", "CONTRACT-15")]
    public async Task TheDataSourceCountsOnlyInDevelopmentWithTheToolsTokenAsync()
    {
        var (production, productionSite) = await StartAsync(development: false);
        await using (production)
        {
            var answer = await RequestAsync(production, $"token={Token}; source=fake:InboxFake");
            Assert.Equal(StatusCodes.Status200OK, answer.Response.StatusCode);
            Assert.Equal(new Real("loaded"), Single(productionSite));
        }

        var (development, developmentSite) = await StartAsync(development: true);
        await using (development)
        {
            var answer = await RequestAsync(development, "token=fedcba9876543210; source=fake:InboxFake");
            Assert.Equal(StatusCodes.Status200OK, answer.Response.StatusCode);
            Assert.Equal(new Real("loaded"), Single(developmentSite));
        }

        Assert.Equal(0, _fakes);
    }

    [Fact]
    [Trait("AC", "CONTRACT-21")]
    public async Task AMockSourceFollowsTheContractTheShownTextBindsAsync()
    {
        var feed = new ShownFeed();
        var (app, site) = await StartAsync(development: true, feed);
        await using var running = app;

        feed.Show("Pages/drafted/Page.axaml", Bound("p:IInboxModel"));
        var contract = await RequestAsync(app, $"token={Token}; source=mock:default", "/drafted");
        var mocked = Single(site);
        feed.Show("Pages/drafted/Page.axaml", Bound("p:InboxModel"));
        var direct = await RequestAsync(app, $"token={Token}; source=mock:default", "/drafted");

        Assert.Equal(StatusCodes.Status200OK, contract.Response.StatusCode);
        Assert.Equal(new Mock("Drafted"), mocked);
        Assert.Equal(StatusCodes.Status400BadRequest, direct.Response.StatusCode);
        Assert.Equal("""{"code":"no-mock","source":"Pages/drafted/Page.axaml","scenario":"default","slots":["page"],"dataType":"App.InboxModel"}""", await BodyAsync(direct));
        Assert.Single(site.Engine.Renders);
    }

    [Fact]
    [Trait("AC", "CONTRACT-22")]
    public async Task AMockSourceNoSlotOfThePageCanTakeIsRefusedAsync()
    {
        var feed = new ShownFeed();
        var (app, site) = await StartAsync(development: true, feed);
        await using var running = app;

        var plain = await RequestAsync(app, $"token={Token}; source=mock:default", "/plain");
        feed.Show("Pages/plain/Page.axaml", Bound("p:INewModel"));
        var unbuilt = await RequestAsync(app, $"token={Token}; source=mock:default", "/plain");

        Assert.Equal((StatusCodes.Status400BadRequest, StatusCodes.Status400BadRequest), (plain.Response.StatusCode, unbuilt.Response.StatusCode));
        Assert.Equal("""{"code":"no-mock","source":"Pages/plain/Page.axaml","scenario":"default","slots":["page"]}""", await BodyAsync(plain));
        Assert.Equal("""{"code":"no-mock","source":"Pages/plain/Page.axaml","scenario":"default","slots":["page"],"dataType":"App.INewModel"}""", await BodyAsync(unbuilt));
        Assert.Empty(site.Engine.Renders);
    }

    [Fact]
    [Trait("AC", "CONTRACT-23")]
    public async Task TheEnginesCaptureTakesTheDesignSourceAsync()
    {
        var (app, _) = await StartAsync(development: true);
        await using var running = app;
        var capture = app.Services.GetRequiredService<FakeCapture>();

        var headed = await CaptureAsync(app, "", $"token={Token}; source=mock:empty");
        var headedModel = capture.Last?.Models.Last();
        var queried = await CaptureAsync(app, "&source=mock:empty", null);
        var queriedModel = capture.Last?.Models.Last();
        var loadsAfterMocks = _loads;
        var fake = await CaptureAsync(app, "&source=fake:Missing", null);
        var real = await CaptureAsync(app, "", null);
        var realModel = capture.Last?.Models.Last();
        var untokened = await CaptureAsync(app, "&source=mock:empty", null, token: null);

        Assert.Equal(("image/png", "image/png"), (headed.Response.ContentType, queried.Response.ContentType));
        Assert.Equal((new Mock("Nothing yet"), new Mock("Nothing yet")), (headedModel, queriedModel));
        Assert.Equal(0, loadsAfterMocks);
        Assert.Equal(StatusCodes.Status400BadRequest, fake.Response.StatusCode);
        Assert.Equal("""{"code":"unknown-fake","fakes":["InboxFake"]}""", await BodyAsync(fake));
        Assert.Equal(new Real("loaded"), realModel);
        Assert.Equal(StatusCodes.Status200OK, real.Response.StatusCode);
        Assert.Equal(StatusCodes.Status403Forbidden, untokened.Response.StatusCode);
    }

    private static string Bound(string type) =>
        $"""<UserControl xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" xmlns:p="using:App" x:DataType="{type}" />""";

    private static Task<HttpContext> CaptureAsync(WebApplication app, string query, string? design, string? token = Token) =>
        app.GetTestServer().SendAsync(http =>
        {
            http.Request.Method = HttpMethods.Get;
            http.Request.Path = CaptureEndpoint.Path;
            http.Request.QueryString = new QueryString("?path=%2Finbox" + query);
            http.Connection.RemoteIpAddress = IPAddress.Loopback;
            http.Request.Host = new HostString("localhost");
            if (token is not null)
            {
                http.Request.Headers[DevelopmentBuild.TokenHeader] = token;
            }

            if (design is not null)
            {
                http.Request.Headers[DesignRequests.Header] = design;
            }
        }, TestContext.Current.CancellationToken);

    private static object? Single(Site site) => Assert.Single(site.Engine.Renders).Models.Last();

    private static async Task<string> BodyAsync(HttpContext answer)
    {
        if (answer.Response.Body.CanSeek)
        {
            answer.Response.Body.Position = 0;
        }

        return await new StreamReader(answer.Response.Body).ReadToEndAsync(TestContext.Current.CancellationToken);
    }

    private static Task<HttpContext> RequestAsync(WebApplication app, string design, string path = "/inbox") =>
        app.GetTestServer().SendAsync(http =>
        {
            http.Request.Method = HttpMethods.Get;
            http.Request.Path = path;
            http.Connection.RemoteIpAddress = IPAddress.Loopback;
            http.Request.Host = new HostString("localhost");
            http.Request.Headers[DesignRequests.Header] = design;
        }, TestContext.Current.CancellationToken);

    private PageDesign Design() => new("App.IInboxModel", static json => new Mock(json.GetProperty("title").GetString()!))
    {
        Fakes = System.Collections.Immutable.ImmutableDictionary<string, Func<IServiceProvider, object?>>.Empty.Add("InboxFake", services =>
        {
            _fakes++;
            return new Fake("from " + services.GetRequiredService<Clock>().Name);
        }),
    };

    private LoaderDefinition Loader() => new(
        (_, _, _) =>
        {
            _loads++;
            return ValueTask.FromResult(new LoaderOutcome("loaded"));
        },
        static (_, data) => new Real((string)data!));

    private async Task<(WebApplication App, Site Site)> StartAsync(bool development, ShownFeed? feed = null)
    {
        var site = new Site(new SsrOptions { Development = development, DevelopmentToken = Token, ProjectDirectory = _project, Contracts = System.Collections.Immutable.ImmutableDictionary<string, PageDesign>.Empty.Add("App.IInboxModel", Design()) });
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddSingleton(new Clock("Clock"));
        builder.Services.AddSingleton<FakeCapture>().AddSingleton<Aioros.Runtime.Rendering.IPageCapture>(static services => services.GetRequiredService<FakeCapture>());
        if (feed is not null)
        {
            builder.Services.AddSingleton<Aioros.Runtime.Design.IDesignFeed>(feed);
        }

        var app = builder.Build();
        app.MapAiorosPages(
        [
            new PageDefinition("/inbox", "Pages/inbox/Page.axaml", static _ => null, []) { Loader = Loader(), Design = Design() },
            new PageDefinition("/bare", "Pages/bare/Page.axaml", static _ => null, []) { Loader = Loader(), Design = Design() },
            new PageDefinition("/drafted", "Pages/drafted/Page.axaml", static _ => new Real("model"), []),
            new PageDefinition("/plain", "Pages/plain/Page.axaml", static _ => new Real("model"), []),
        ]);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return (app, site);
    }

    private sealed record Clock(string Name);

    private sealed class ShownFeed : Aioros.Runtime.Design.IDesignFeed
    {
        private readonly Dictionary<string, string> _texts = new(StringComparer.Ordinal);

        public void Show(string source, string xaml) => _texts[source] = xaml;

        public ValueTask<Aioros.Runtime.Design.DesignShown> ShowAsync(string source, string xaml, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<Aioros.Runtime.Design.DesignShown> RevertAsync(string source, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<Aioros.Runtime.Design.DesignError?> ParseAsync(string xaml, CancellationToken cancellationToken) => throw new NotSupportedException();

        public string? ShownText(string source) => _texts.GetValueOrDefault(source);
    }

    private sealed record Mock(string Title);

    private sealed record Real(string Title);

    private sealed record Fake(string Title);
}
