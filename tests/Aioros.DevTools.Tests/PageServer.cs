using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Aioros.DevTools.Tests;

/// <summary>A page server on the loopback address: each path answers its HTML, its SVG image for a path ending in <c>.svg</c> or its script for one ending in <c>.js</c>, and every request's path and headers are kept.</summary>
internal sealed class PageServer : IAsyncDisposable
{
    private readonly WebApplication _app;

    private PageServer(WebApplication app, Uri address)
    {
        _app = app;
        Address = address;
    }

    public Uri Address { get; }

    public ConcurrentQueue<(string Path, IHeaderDictionary Headers)> Requests { get; } = new();

    public Uri this[string path] => new(Address, path);

    public static async Task<PageServer> StartAsync(IReadOnlyDictionary<string, string> pages)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        PageServer? server = null;
        app.Run(async http =>
        {
            server!.Requests.Enqueue((http.Request.Path, new HeaderDictionary(http.Request.Headers.ToDictionary(static header => header.Key, static header => header.Value))));
            if (!pages.TryGetValue(http.Request.Path, out var html))
            {
                http.Response.StatusCode = 404;
                return;
            }

            var path = http.Request.Path.Value!;
            http.Response.ContentType = path.EndsWith(".svg", StringComparison.Ordinal) ? "image/svg+xml" : path.EndsWith(".js", StringComparison.Ordinal) ? "text/javascript" : "text/html; charset=utf-8";
            await http.Response.WriteAsync(html, http.RequestAborted);
        });
        await app.StartAsync(TestContext.Current.CancellationToken);
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        server = new PageServer(app, new Uri(address));
        return server;
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();
}
