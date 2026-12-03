using System.Net;
using Aioros.Hosting;
using Aioros.Targets.Desktop.Tests.Navigation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Desktop.Tests.Hosting;

public sealed class HostEndpointTests
{
    [Fact]
    [Trait("AC", "SSR-439")]
    public async Task TheErrorPageAnswersOnlyTheAppsOwnRequestsAsync()
    {
        var token = TestContext.Current.CancellationToken;
        await using var app = Web();
        app.Use(async (http, next) =>
        {
            try
            {
                await next(http);
            }
            catch (InvalidOperationException)
            {
                http.Response.StatusCode = StatusCodes.Status418ImATeapot;
                await http.Response.WriteAsync("the app's", token);
            }
        });
        app.MapGet("/api/boom", string () => throw new InvalidOperationException("boom"));
        app.MapAioros();
        app.Use((http, next) => http.Request.Path == "/sitemap.xml" ? throw new InvalidOperationException("sitemap") : next(http));
        await app.StartAsync(token);
        using var client = app.GetTestClient();

        using var api = await client.GetAsync(new Uri("/api/boom", UriKind.Relative), token);
        using var sitemap = await client.GetAsync(new Uri("/sitemap.xml", UriKind.Relative), token);

        Assert.Equal((HttpStatusCode)StatusCodes.Status418ImATeapot, api.StatusCode);
        Assert.Equal("the app's", await api.Content.ReadAsStringAsync(token));
        Assert.Equal(HttpStatusCode.InternalServerError, sitemap.StatusCode);
    }

    [Fact]
    [Trait("AC", "SSR-440")]
    public async Task AHostMayKeepItsOwnFallbackAsync()
    {
        var token = TestContext.Current.CancellationToken;

        async Task<(HttpStatusCode Status, string Body)> GetAsync(bool notFound, bool own)
        {
            await using var app = Web();
            if (own)
            {
                app.MapFallback(() => "the app's");
            }

            app.MapAioros(notFound: notFound);
            await app.StartAsync(token);
            using var client = app.GetTestClient();
            using var response = await client.GetAsync(new Uri("/somewhere/else", UriKind.Relative), token);
            return (response.StatusCode, await response.Content.ReadAsStringAsync(token));
        }

        Assert.Equal((HttpStatusCode.OK, "the app's"), await GetAsync(notFound: false, own: true));
        Assert.Equal((HttpStatusCode.NotFound, string.Empty), await GetAsync(notFound: true, own: false));
    }

    private static WebApplication Web()
    {
        var builder = AiorosHost.CreateBuilder(["--environment=Production"], App());
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(new DeferredPageEngine(static () => Task.FromException<Aioros.Runtime.Rendering.IPageEngine>(new InvalidOperationException("These hosts render no page."))));
        return builder.Build();
    }

    private static AiorosApp App() => new([], static () => typeof(TestApp), typeof(DesktopFixture).Assembly, AppContext.BaseDirectory);
}
