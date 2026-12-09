using System.Buffers.Binary;
using System.Collections.Concurrent;
using Aioros.DevTools.Browser;
using Aioros.Mcp.Preview;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;

namespace Aioros.Cli.Tests.Mcp;

public sealed class BrowserFrameTests
{
    private const string About = """
        <!doctype html><html><head><script>document.write('<img src="/seen?design=' + (window.aiorosDesign ? 'yes' : 'no') + '">');</script></head>
        <body><p>about</p></body></html>
        """;

    [Fact]
    [Trait("AC", "MCP-22")]
    public async Task APushsWebFrameIsTheBrowsersAsync()
    {
        var requests = new ConcurrentQueue<(string Path, string Design)>();
        await using var site = await StartSiteAsync(requests);
        var address = new Uri(site.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First());
        await using var app = await DesignedApp.StartAsync();
        await using var browser = new BrowserFrames(DesignedApp.Token, new ChromiumOptions(Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium"));
        await using var mcp = await McpHarness.ServeAsync(app.Tools(new FakePreview(address), browser));

        await mcp.CallAsync("preview_navigate", new() { ["path"] = "/about" });
        var (first, answer) = await mcp.CallAsync("xaml_push", new() { ["source"] = "Pages/about/Page.axaml", ["xaml"] = DesignedApp.Page("about pushed") });
        var started = browser.BrowserProcess;
        var (second, again) = await mcp.CallAsync("xaml_push", new() { ["source"] = "Pages/about/Page.axaml", ["xaml"] = DesignedApp.Page("about pushed again") });

        foreach (var (result, json) in new[] { (first, answer), (second, again) })
        {
            var web = json.GetProperty("targets").GetProperty("web");
            Assert.Equal("browser", web.GetProperty("by").GetString());
            var png = Assert.IsType<ImageContentBlock>(result.Content[web.GetProperty("imageIndex").GetInt32()]).DecodedData.ToArray();
            Assert.Equal((1280, 900), (BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)), BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20))));
        }

        Assert.NotNull(started);
        Assert.Equal(started, browser.BrowserProcess);
        Assert.Equal(2, requests.Count(static request => request.Path == "/about" && request.Design == $"token={DesignedApp.Token}; theme=light"));
        Assert.Equal(2, requests.Count(static request => request.Path == "/seen?design=yes"));
        Assert.DoesNotContain(app.Requests, static request => request.Path.StartsWith("/_aioros/capture", StringComparison.Ordinal));
    }

    private static async Task<WebApplication> StartSiteAsync(ConcurrentQueue<(string Path, string Design)> requests)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var site = builder.Build();
        site.Run(async http =>
        {
            requests.Enqueue((http.Request.Path + http.Request.QueryString, http.Request.Headers["X-Aioros-Design"].ToString()));
            if (http.Request.Path == "/about")
            {
                http.Response.ContentType = "text/html; charset=utf-8";
                await http.Response.WriteAsync(About, http.RequestAborted);
                return;
            }

            http.Response.StatusCode = 204;
        });
        await site.StartAsync(TestContext.Current.CancellationToken);
        return site;
    }
}
