using System.Net;
using System.Security.Claims;
using Aioros.Pages;
using Aioros.Runtime.Functions;
using Aioros.Targets.Ssr.Functions;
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

public sealed class SchemeAccessTests
{
    private const string Contract = "c1";

    [Fact]
    [Trait("AC", "ACCESS-15")]
    public async Task ARulesAuthenticationSchemesDecideWhoIsAuthenticatedForItAsync()
    {
        var bearer = new PageAccess(null, null) { AuthenticationSchemes = "Bearer" };
        await using var app = await StartAsync(
            [Page("/api") with { Access = [bearer] }],
            new ServerFunctionRoute("report", (_, _, _) => Task.FromResult<object?>("ran")) { Access = [new ServerFunctionAccess(null, null) { AuthenticationSchemes = "Bearer" }], Write = static (writer, value) => writer.WriteStringValue((string?)value) });

        var cookie = (await SendAsync(app, HttpMethod.Get, "/api?as=member"), await SendAsync(app, HttpMethod.Get, "/_data/api?as=member"), await SendAsync(app, HttpMethod.Post, ServerFunctionGroup.Path("counter", "report") + "?as=member"));
        var token = (await SendAsync(app, HttpMethod.Get, "/api", "Bearer t"), await SendAsync(app, HttpMethod.Get, "/_data/api", "Bearer t"), await SendAsync(app, HttpMethod.Post, ServerFunctionGroup.Path("counter", "report"), "Bearer t"));

        Assert.Equal((HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized), cookie);
        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK), token);
    }

    [Fact]
    [Trait("AC", "ACCESS-16")]
    public async Task ARuleTheBuildCouldNotReadNeverAdmitsAnyoneAsync()
    {
        var unreadable = new PageAccess(null, null) { Unreadable = "the constructor of 'App.ComputedAttribute' does more than assign constants" };
        var view = new ViewDefinition("Views/Recent.axaml", _ => new Model()) { Access = [unreadable] };

        var page = await Assert.ThrowsAsync<InvalidOperationException>(() => StartAsync([Page("/reports") with { Access = [unreadable] }]));
        var embedded = await Assert.ThrowsAsync<InvalidOperationException>(() => StartAsync([Page("/home") with { Views = [new ViewInstance("recent", 0, view)] }]));
        var function = await Assert.ThrowsAsync<InvalidOperationException>(() => StartAsync([], new ServerFunctionRoute("report", (_, _, _) => Task.FromResult<object?>("ran")) { Access = [new ServerFunctionAccess(null, null) { Unreadable = "x" }] }));
        var special = new List<InvalidOperationException>();
        foreach (var options in new[]
        {
            new SsrOptions { NotFound = Page(Aioros.Routing.Files.FileRoutes.NotFoundRoute) with { Access = [unreadable] } },
            new SsrOptions { Error = Page(Aioros.Routing.Files.FileRoutes.ErrorRoute) with { Access = [unreadable] } },
            new SsrOptions { NativeOnly = Page(Aioros.Routing.Files.FileRoutes.NativeOnlyRoute) with { Access = [unreadable] } },
        })
        {
            special.Add(await Assert.ThrowsAsync<InvalidOperationException>(() => StartAsync([], options)));
        }

        var http = new DefaultHttpContext { RequestServices = new ServiceCollection().AddLogging().AddAuthorization().BuildServiceProvider() };
        http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "owner")], "test"));

        Assert.Equal(
            "The website cannot serve '/reports': one of its access rules could not be read when the app was built, because the constructor of 'App.ComputedAttribute' does more than assign constants (AIOROS058). Serving it would admit callers that rule may refuse, so set the rule's policy, roles and authentication schemes with constants, or use [Authorize] itself, and build again.",
            page.Message);
        Assert.StartsWith("The website cannot serve '/home'", embedded.Message, StringComparison.Ordinal);
        Assert.Equal(["'/_not-found'", "'/_error'", "'/_native-only'"], special.Select(static error => error.Message.Split(':')[0]["The website cannot serve ".Length..]));
        Assert.StartsWith("The website cannot serve the server function '/_sf/counter/report'", function.Message, StringComparison.Ordinal);
        Assert.Equal(StatusCodes.Status403Forbidden, await Access.AccessRules.RefusedAsync(http, [unreadable]));
        Assert.Equal(StatusCodes.Status403Forbidden, await Access.AccessRules.RefusedAsync(http, [new ServerFunctionAccess(null, null) { Unreadable = "x" }]));
    }

    private static PageDefinition Page(string route) => new(route, "Pages" + route + "/Page.axaml", _ => new Model(), [])
    {
        Loader = new LoaderDefinition((_, _, _) => ValueTask.FromResult(new LoaderOutcome("secret")), (_, _) => new Model())
        {
            Write = static (writer, data) => writer.WriteStringValue((string?)data),
            Read = static element => element.GetString(),
        },
        DataContract = Contract,
    };

    private static async Task<HttpStatusCode> SendAsync(WebApplication app, HttpMethod method, string path, string? authorization = null)
    {
        using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative)) { Content = method == HttpMethod.Post ? new StringContent("{}") : null };
        request.Headers.Add("X-Aioros-Contract", Contract);
        request.Headers.Add(ServerFunctionGroup.FunctionHeader, "1");
        if (authorization is not null)
        {
            request.Headers.Add("Authorization", authorization);
        }

        using var response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);
        return response.StatusCode;
    }

    private static Task<WebApplication> StartAsync(PageDefinition[] pages, params ServerFunctionRoute[] routes) => StartAsync(pages, new SsrOptions(), routes);

    private static async Task<WebApplication> StartAsync(PageDefinition[] pages, SsrOptions options, params ServerFunctionRoute[] routes)
    {
        var site = new Site(options);
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddSingleton<ICounter>(new Counter());
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options => options.ForwardAuthenticate = "query")
            .AddScheme<AuthenticationSchemeOptions, QueryUser>("query", null)
            .AddScheme<AuthenticationSchemeOptions, BearerUser>("Bearer", null);
        builder.Services.AddAuthorization();
        var app = builder.Build();
        try
        {
            app.MapAiorosPages(pages);
            app.MapServerFunctions([FunctionTests.Group with { Routes = [.. routes] }]);
            await app.StartAsync(TestContext.Current.CancellationToken);
            return app;
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }
    }

    private sealed class QueryUser(Microsoft.Extensions.Options.IOptionsMonitor<AuthenticationSchemeOptions> options, Microsoft.Extensions.Logging.ILoggerFactory logger, System.Text.Encodings.Web.UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
            Task.FromResult(Request.Query["as"].ToString() is { Length: > 0 } role
                ? AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, role), new Claim(ClaimTypes.Role, role)], "query")), "query"))
                : AuthenticateResult.NoResult());
    }

    private sealed class BearerUser(Microsoft.Extensions.Options.IOptionsMonitor<AuthenticationSchemeOptions> options, Microsoft.Extensions.Logging.ILoggerFactory logger, System.Text.Encodings.Web.UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
            Task.FromResult(Request.Headers.Authorization.ToString() == "Bearer t"
                ? AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "api")], "Bearer")), "Bearer"))
                : AuthenticateResult.NoResult());
    }
}
