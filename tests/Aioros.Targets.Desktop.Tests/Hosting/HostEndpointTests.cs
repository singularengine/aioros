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

    [Fact]
    [Trait("AC", "SSR-536")]
    public async Task AnImagesAddressAnswersHeadAsync()
    {
        var token = TestContext.Current.CancellationToken;
        await using var app = Web();
        app.MapAioros();
        await app.StartAsync(token);
        using var client = app.GetTestClient();
        var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Assets", "halves.png"), token);
        var fingerprint = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes).AsSpan(0, 8));

        using var head = await client.SendAsync(new HttpRequestMessage(HttpMethod.Head, new Uri($"{AiorosHost.ImagesPath}/{fingerprint}/Aioros.Targets.Desktop.Tests/Assets/halves.png", UriKind.Relative)), token);
        using var missing = await client.SendAsync(new HttpRequestMessage(HttpMethod.Head, new Uri($"{AiorosHost.ImagesPath}/0011223344556677/Aioros.Targets.Desktop.Tests/Assets/halves.png", UriKind.Relative)), token);

        Assert.Equal(HttpStatusCode.OK, head.StatusCode);
        Assert.Equal("image/png", head.Content.Headers.ContentType?.MediaType);
        Assert.Equal(bytes.Length, head.Content.Headers.ContentLength);
        Assert.Equal("public, max-age=31536000, immutable", head.Headers.CacheControl?.ToString());
        Assert.Equal("\"" + fingerprint + "\"", head.Headers.ETag?.Tag);
        Assert.Empty(await head.Content.ReadAsByteArrayAsync(token));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    [Trait("AC", "SSR-537")]
    public async Task AnImagesAddressServesTheVariantItsQueryNamesAsync()
    {
        var token = TestContext.Current.CancellationToken;
        await using var app = Web();
        app.MapAioros();
        await app.StartAsync(token);
        using var client = app.GetTestClient();
        var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Assets", "halves.png"), token);
        var fingerprint = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes).AsSpan(0, 8));
        var address = $"{AiorosHost.ImagesPath}/{fingerprint}/Aioros.Targets.Desktop.Tests/Assets/halves.png";
        using var original = SkiaSharp.SKBitmap.Decode(bytes);
        async Task<(HttpStatusCode Status, string? Tag, string? Cache, SkiaSharp.SKBitmap? Image)> GetAsync(string query)
        {
            using var response = await client.GetAsync(new Uri(address + query, UriKind.Relative), token);
            var image = response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType == "image/png" ? SkiaSharp.SKBitmap.Decode(await response.Content.ReadAsByteArrayAsync(token)) : null;
            return (response.StatusCode, response.Headers.ETag?.Tag, response.Headers.CacheControl?.ToString(), image);
        }

        var faded = await GetAsync("?o=0.5");
        var flipped = await GetAsync("?f=x");
        var both = await GetAsync("?o=0.25&f=xy");
        var rejected = new List<HttpStatusCode>();
        foreach (var query in new[] { "?o=0.50", "?o=1", "?f=z", "?f=x&o=0.5", "?o=0.5&w=10" })
        {
            rejected.Add((await GetAsync(query)).Status);
        }

        Assert.Equal((HttpStatusCode.OK, $"\"{fingerprint}-o0.5\"", "public, max-age=31536000, immutable"), (faded.Status, faded.Tag, faded.Cache));
        Assert.Equal((40, 20, (byte)128, (byte)255), (faded.Image!.Width, faded.Image.Height, faded.Image.GetPixel(5, 5).Alpha, original.GetPixel(5, 5).Alpha));
        Assert.Equal((HttpStatusCode.OK, $"\"{fingerprint}-fx\"", 80, 20), (flipped.Status, flipped.Tag, flipped.Image!.Width, flipped.Image.Height));
        Assert.Equal((original.GetPixel(5, 5), original.GetPixel(34, 5), original.GetPixel(4, 5)), (flipped.Image.GetPixel(5, 5), flipped.Image.GetPixel(45, 5), flipped.Image.GetPixel(75, 5)));
        Assert.Equal((HttpStatusCode.OK, $"\"{fingerprint}-o0.25-fxy\"", 80, 40, (byte)64), (both.Status, both.Tag, both.Image!.Width, both.Image.Height, both.Image.GetPixel(79, 39).Alpha));
        Assert.All(rejected, status => Assert.Equal(HttpStatusCode.NotFound, status));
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
