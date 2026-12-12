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

    private async Task<(WebApplication App, Site Site)> StartAsync(bool development)
    {
        var site = new Site(new SsrOptions { Development = development, DevelopmentToken = Token, ProjectDirectory = _project });
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddSingleton(new Clock("Clock"));
        var app = builder.Build();
        app.MapAiorosPages(
        [
            new PageDefinition("/inbox", "Pages/inbox/Page.axaml", static _ => null, []) { Loader = Loader(), Design = Design() },
            new PageDefinition("/bare", "Pages/bare/Page.axaml", static _ => null, []) { Loader = Loader(), Design = Design() },
        ]);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return (app, site);
    }

    private sealed record Clock(string Name);

    private sealed record Mock(string Title);

    private sealed record Real(string Title);

    private sealed record Fake(string Title);
}
