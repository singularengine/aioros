using System.Collections.Immutable;
using System.Net;
using System.Text;
using Aioros.Avalonia.Tests.Models;
using Aioros.Pages;
using Aioros.Targets.Ssr.Development;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Pages;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed class DesignCheckTests(EngineFixture fixture)
{
    private static readonly PageRequest Request = new("/parity", ImmutableDictionary<string, string>.Empty, ImmutableDictionary<string, string>.Empty);

    [Fact]
    [Trait("AC", "DESIGN-31")]
    public async Task ARouteCheckedAgainWithItsPlanUnchangedIsAnsweredWithoutTheEngineAsync()
    {
        var engine = new CountingEngine(fixture.Engine);
        var page = PageServer.Page("/parity", "Parity", static _ => new ParityModel());
        await using var app = await PageServer.StartPlannedAsync(fixture, engine, page);
        using var scope = app.Services.CreateScope();
        var handler = app.Services.GetRequiredService<PageHandler>();
        var cancellationToken = TestContext.Current.CancellationToken;

        var first = await Warmup.CheckAsync(page, Request, scope.ServiceProvider, handler, cancellationToken);
        var checkedPosts = engine.Posts;
        var again = await Warmup.CheckAsync(page, Request, scope.ServiceProvider, handler, cancellationToken);
        var againPosts = engine.Posts - checkedPosts;
        handler.Plans.Reload();
        var reloaded = await Warmup.CheckAsync(page, Request, scope.ServiceProvider, handler, cancellationToken);

        Assert.True(first.Verified > 0);
        Assert.True(checkedPosts > 0);
        Assert.Equal(0, againPosts);
        Assert.Equal((first.Verified, first.Diverging.Length, first.Proof.Proven), (again.Verified, again.Diverging.Length, again.Proof.Proven));
        Assert.Equal(first.Verified, reloaded.Verified);
        Assert.True(engine.Posts > checkedPosts);
    }

    [Fact]
    [Trait("AC", "DESIGN-32")]
    public async Task ADesignCheckYieldsTheEngineToRequestsAsync()
    {
        const string Token = "0123456789abcdef";
        var engine = new CountingEngine(fixture.Engine);
        var page = PageServer.Page("/parity", "Parity", static _ => new ParityModel());
        await using var app = await PageServer.StartPlannedAsync(fixture, engine, page);
        app.Services.GetRequiredService<SsrOptions>().DevelopmentToken = Token;
        using var scope = app.Services.CreateScope();
        var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        http.Connection.RemoteIpAddress = IPAddress.Loopback;
        http.Request.Host = new HostString("localhost");
        http.Request.Method = "POST";
        http.Request.ContentType = "application/json";
        http.Request.Headers[DevelopmentBuild.TokenHeader] = Token;
        http.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("""{"route":"/parity"}"""));
        http.Response.Body = new MemoryStream();

        await DesignEndpoints.CheckAsync(http, [page]);

        Assert.Equal(200, http.Response.StatusCode);
        Assert.True(engine.Posts > 0);
        Assert.Equal(0, engine.ForegroundPosts);
    }
}
