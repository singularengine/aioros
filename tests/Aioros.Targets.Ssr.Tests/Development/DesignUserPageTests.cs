using System.Net;
using System.Security.Claims;
using Aioros.Pages;
using Aioros.Targets.Ssr.Development;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Tests.Pages;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Ssr.Tests.Development;

public sealed class DesignUserPageTests
{
    private const string Token = "0123456789abcdef";

    private static readonly IPAddress Elsewhere = IPAddress.Parse("203.0.113.20");

    [Fact]
    [Trait("AC", "DESIGN-22")]
    public async Task ADesignRequestSignsItsPageRequestInAsTheDesignUserAsync()
    {
        var model = new Model();
        await using var app = await StartAsync(development: true, model);

        var answer = await RequestAsync(app, $"token={Token}", "ada; editor", IPAddress.Loopback);

        Assert.Equal(StatusCodes.Status200OK, answer.Response.StatusCode);
        Assert.Equal("ada", model.Request?.User.Identity?.Name);
        Assert.True(model.Request?.User.IsInRole("editor"));
    }

    [Fact]
    [Trait("AC", "DESIGN-23")]
    public async Task ADesignRequestWithoutAUserOrWithTooFewRolesIsRefusedAsForAnyoneAsync()
    {
        var model = new Model();
        await using var app = await StartAsync(development: true, model);

        var anonymous = await RequestAsync(app, $"token={Token}", null, IPAddress.Loopback);
        var reader = await RequestAsync(app, $"token={Token}", "bob; reader", IPAddress.Loopback);

        Assert.Equal("/login", Location(anonymous));
        Assert.Equal("/denied", Location(reader));
        Assert.Null(model.Request);
    }

    [Fact]
    [Trait("AC", "DESIGN-24")]
    public async Task TheDesignUserCountsOnlyWithTheToolsTokenAsync()
    {
        var model = new Model();
        await using var app = await StartAsync(development: true, model);

        var withoutDesign = await RequestAsync(app, null, "ada; editor", IPAddress.Loopback);
        var otherToken = await RequestAsync(app, "token=fedcba9876543210", "ada; editor", IPAddress.Loopback);

        Assert.Equal("/login", Location(withoutDesign));
        Assert.Equal("/login", Location(otherToken));
        Assert.Null(model.Request);
    }

    [Fact]
    [Trait("AC", "DESIGN-25")]
    public async Task TheDesignUserCountsOnlyFromTheLoopbackAddressAsync()
    {
        var model = new Model();
        await using var app = await StartAsync(development: true, model);

        var remote = await RequestAsync(app, $"token={Token}", "ada; editor", Elsewhere);
        var refusedRuns = model.Request;
        var local = await RequestAsync(app, $"token={Token}", "ada; editor", IPAddress.Loopback);

        Assert.Equal(IPAddress.Parse("203.0.113.20"), remote.Connection.RemoteIpAddress);
        Assert.Equal("/login", Location(remote));
        Assert.Null(refusedRuns);
        Assert.Equal(StatusCodes.Status200OK, local.Response.StatusCode);
    }

    [Fact]
    [Trait("AC", "DESIGN-26")]
    public async Task TheDesignUserCountsOnlyInDevelopmentAsync()
    {
        var model = new Model();
        await using var app = await StartAsync(development: false, model);

        var production = await RequestAsync(app, $"token={Token}", "ada; editor", IPAddress.Loopback);

        Assert.Equal("/login", Location(production));
        Assert.Null(model.Request);
    }

    [Fact]
    [Trait("AC", "DESIGN-33")]
    public async Task ToolRequestsAreHonouredOnlyUnderALoopbackHostNameAsync()
    {
        var model = new Model();
        await using var app = await StartAsync(development: true, model);
        var capture = new FakeCapture();
        PageDefinition[] pages = [new("/editor", "Pages/editor/Page.axaml", _ => new Model(), [])];
        var options = new SsrOptions { Development = true, DevelopmentToken = Token };
        string[] hosts = ["rebind.attacker.example:5000", "localhost:5000", "app.localhost:5000", "127.0.0.1:5000", "[::1]:5000"];
        var answers = new List<(string? Location, int Status, int Captured)>();
        foreach (var host in hosts)
        {
            var designed = await RequestAsync(app, $"token={Token}", "ada; editor", IPAddress.Loopback, host);
            var captured = Site.Http();
            captured.Connection.RemoteIpAddress = IPAddress.Loopback;
            captured.Request.Host = new HostString(host);
            captured.Request.QueryString = new QueryString("?path=/editor");
            captured.Request.Headers[DevelopmentBuild.TokenHeader] = Token;

            await CaptureEndpoint.HandleAsync(captured, pages, capture, options);

            answers.Add((Location(designed), designed.Response.StatusCode, captured.Response.StatusCode));
        }

        Assert.Equal([("/login", StatusCodes.Status302Found, StatusCodes.Status403Forbidden), .. Enumerable.Repeat(((string?)null, StatusCodes.Status200OK, StatusCodes.Status200OK), 4)], answers);
    }

    private static string? Location(HttpContext answer) =>
        answer.Response.Headers.Location.ToString() is { Length: > 0 } location ? new Uri(new Uri("http://localhost"), location).AbsolutePath : null;

    private static Task<HttpContext> RequestAsync(WebApplication app, string? design, string? user, IPAddress from, string host = "localhost") =>
        app.GetTestServer().SendAsync(http =>
        {
            http.Request.Method = HttpMethods.Get;
            http.Request.Path = "/editor";
            http.Request.Host = new HostString(host);
            http.Connection.RemoteIpAddress = from;
            if (design is not null)
            {
                http.Request.Headers[DesignRequests.Header] = design;
            }

            if (user is not null)
            {
                http.Request.Headers[DesignUser.Header] = user;
            }
        }, TestContext.Current.CancellationToken);

    private static async Task<WebApplication> StartAsync(bool development, Model model)
    {
        var site = new Site(new SsrOptions { Development = development, DevelopmentToken = Token });
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options);
        DesignUser.AddPageUsers(builder.Services);
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
        {
            options.LoginPath = "/login";
            options.AccessDeniedPath = "/denied";
        });
        builder.Services.AddAuthorization();
        var app = builder.Build();
        app.MapAiorosPages([new PageDefinition("/editor", "Pages/editor/Page.axaml", _ => model, []) { Access = [new PageAccess(null, "editor")] }]);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }
}
