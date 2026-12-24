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

    [Fact]
    [Trait("AC", "SSR-533")]
    public async Task TheAppsImagesAreServedUnderTheirFingerprintAsync()
    {
        var token = TestContext.Current.CancellationToken;
        await using var app = Web();
        app.MapAioros();
        await app.StartAsync(token);
        using var client = app.GetTestClient();
        var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Assets", "halves.png"), token);
        var fingerprint = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes).AsSpan(0, 8));
        var address = $"{AiorosHost.ImagesPath}/{fingerprint}/Aioros.Targets.Desktop.Tests/Assets/halves.png";

        using var image = await client.GetAsync(new Uri(address, UriKind.Relative), token);
        using var again = new HttpRequestMessage(HttpMethod.Get, new Uri(address, UriKind.Relative));
        again.Headers.IfNoneMatch.Add(new System.Net.Http.Headers.EntityTagHeaderValue("\"" + fingerprint + "\""));
        using var unchanged = await client.SendAsync(again, token);
        async Task<HttpStatusCode> StatusAsync(string path)
        {
            using var response = await client.GetAsync(new Uri(path, UriKind.Relative), token);
            return response.StatusCode;
        }

        Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        Assert.Equal(bytes, await image.Content.ReadAsByteArrayAsync(token));
        Assert.Equal("image/png", image.Content.Headers.ContentType?.MediaType);
        Assert.Equal("public, max-age=31536000, immutable", image.Headers.CacheControl?.ToString());
        Assert.Equal("\"" + fingerprint + "\"", image.Headers.ETag?.Tag);
        Assert.Equal(HttpStatusCode.NotModified, unchanged.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync($"{AiorosHost.ImagesPath}/0011223344556677/Aioros.Targets.Desktop.Tests/Assets/halves.png"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync($"{AiorosHost.ImagesPath}/{fingerprint}/Aioros.Targets.Desktop.Tests/Assets/notes.txt"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync($"{AiorosHost.ImagesPath}/{fingerprint}/No.Such.Assembly/Assets/halves.png"));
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
