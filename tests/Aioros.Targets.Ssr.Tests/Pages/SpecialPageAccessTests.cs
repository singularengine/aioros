using System.Net;
using System.Security.Claims;
using Aioros.Pages;
using Aioros.Routing.Files;
using Aioros.Runtime.Pages;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Pages;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Ssr.Tests.Pages;

public sealed class SpecialPageAccessTests
{
    private const string Contract = "c1";

    [Fact]
    [Trait("AC", "ACCESS-17")]
    public async Task TheNotFoundPagesDataIsAnsweredOnlyUnderItsRulesAsync()
    {
        var runs = 0;
        LoaderDefinition Counted(string data) => new((_, _, _) =>
        {
            Interlocked.Increment(ref runs);
            return ValueTask.FromResult(new LoaderOutcome(data));
        }, (_, _) => new Model())
        {
            Write = static (writer, value) => writer.WriteStringValue((string?)value),
            Read = static element => element.GetString(),
        };
        var notFound = new PageDefinition(FileRoutes.NotFoundRoute, "Pages/NotFound.axaml", _ => new Model(), [new LayoutDefinition("Pages/Layout.axaml", _ => new Model()) { Loader = Counted("DATA_rootlayout") }])
        {
            Loader = Counted("DATA_notfound"),
            Access = [new PageAccess(null, "admin")],
            DataContract = Contract,
        };
        var gone = new PageDefinition("/gone", "Pages/gone/Page.axaml", _ => new Model(), [])
        {
            Loader = new LoaderDefinition((_, _, _) => ValueTask.FromResult(LoaderResult.NotFound()), (_, _) => new Model()) { Write = static (writer, _) => writer.WriteNullValue(), Read = static _ => null },
            DataContract = Contract,
        };
        await using var app = await StartAsync(new SsrOptions { NotFound = notFound }, gone);

        var anonymous = await GetAsync(app, "/_data/nothing-here");
        var member = await GetAsync(app, "/_data/nothing-here?as=member");
        var reached = await GetAsync(app, "/_data/gone");
        var refusedRuns = runs;
        var admin = await GetAsync(app, "/_data/nothing-here?as=admin");
        var adminReached = await GetAsync(app, "/_data/gone?as=admin");

        Assert.Equal((HttpStatusCode.Unauthorized, string.Empty), anonymous);
        Assert.Equal((HttpStatusCode.Forbidden, string.Empty), member);
        Assert.Equal((HttpStatusCode.NotFound, """{"type":"notFound"}"""), reached);
        Assert.Equal(0, refusedRuns);
        Assert.Equal(HttpStatusCode.NotFound, admin.Status);
        Assert.Contains("DATA_rootlayout", admin.Body, StringComparison.Ordinal);
        Assert.Contains("DATA_notfound", adminReached.Body, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ACCESS-18")]
    public async Task TheSpecialPagesAnAnswerFallsBackOnAreShownOnlyUnderTheirRulesAsync()
    {
        var created = new System.Collections.Concurrent.ConcurrentQueue<string>();
        PageDefinition Special(string route, string source) => new(route, source, _ =>
        {
            created.Enqueue(source);
            return new Model();
        }, [])
        { Access = [new PageAccess(null, "admin")] };
        var options = new SsrOptions
        {
            NotFound = Special(FileRoutes.NotFoundRoute, "Pages/NotFound.axaml"),
            Error = Special(FileRoutes.ErrorRoute, "Pages/Error.axaml"),
            NativeOnly = Special(FileRoutes.NativeOnlyRoute, "Pages/NativeOnly.axaml"),
        };
        await using var app = await StartAsync(
            options,
            new PageDefinition("/gone", "Pages/gone/Page.axaml", _ => new Model(), [])
            {
                Loader = new LoaderDefinition((_, _, _) => ValueTask.FromResult(LoaderResult.NotFound()), (_, _) => new Model()),
            },
            new PageDefinition("/boom", "Pages/boom/Page.axaml", _ => throw new InvalidOperationException("boom"), []),
            new PageDefinition("/files", "Pages/files/Page.axaml", _ => new Model(), []) { Platforms = PagePlatforms.Desktop });
        var client = app.GetTestClient();
        async Task<(HttpStatusCode, bool)> AskAsync(string url)
        {
            using var response = await client.GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);
            return (response.StatusCode, response.Headers.Location is null);
        }

        var refused = (await AskAsync("/gone"), await AskAsync("/boom?as=member"), await AskAsync("/files"));
        var refusedCreated = created.ToArray();
        var admitted = (await AskAsync("/gone?as=admin"), await AskAsync("/boom?as=admin"), await AskAsync("/files?as=admin"));

        Assert.Equal(((HttpStatusCode.NotFound, true), (HttpStatusCode.InternalServerError, true), (HttpStatusCode.OK, true)), refused);
        Assert.Empty(refusedCreated);
        Assert.Equal(((HttpStatusCode.NotFound, true), (HttpStatusCode.InternalServerError, true), (HttpStatusCode.OK, true)), admitted);
        Assert.Equal(["Pages/Error.axaml", "Pages/NativeOnly.axaml", "Pages/NotFound.axaml"], created.Distinct().Order(StringComparer.Ordinal));
    }

    private static async Task<(HttpStatusCode Status, string Body)> GetAsync(WebApplication app, string path)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        request.Headers.Add("X-Aioros-Contract", Contract);
        using var response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    private static async Task<WebApplication> StartAsync(SsrOptions options, params PageDefinition[] pages)
    {
        var site = new Site(options);
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options);
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(cookie =>
        {
            cookie.LoginPath = "/login";
            cookie.AccessDeniedPath = "/denied";
            cookie.ForwardAuthenticate = "query";
        }).AddScheme<AuthenticationSchemeOptions, QueryUser>("query", null);
        builder.Services.AddAuthorization();
        var app = builder.Build();
        app.UseExceptionHandler(static errors => errors.Run(static http => http.RequestServices.GetRequiredService<PageHandler>().ErrorAsync(http)));
        app.MapAiorosPages(pages);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private sealed class QueryUser(Microsoft.Extensions.Options.IOptionsMonitor<AuthenticationSchemeOptions> options, Microsoft.Extensions.Logging.ILoggerFactory logger, System.Text.Encodings.Web.UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
            Task.FromResult(Request.Query["as"].ToString() is { Length: > 0 } role
                ? AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, role), new Claim(ClaimTypes.Role, role)], "query")), "query"))
                : AuthenticateResult.NoResult());
    }
}
