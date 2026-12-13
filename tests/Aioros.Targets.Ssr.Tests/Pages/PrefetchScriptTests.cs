using System.Collections.Concurrent;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Pages;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Aioros.Targets.Ssr.Tests.Pages;

public sealed class PrefetchScriptTests
{
    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-512")]
    public async Task TheScriptFetchesOnClickAPageWhosePrefetchWasLeftAsync()
    {
        var site = new Site { Engine = { Reusable = false } };
        site.Engine.PlanFor = page => new RenderPlan([], [new LiteralNode(page.Route == "/start" ? "<a id=\"go\" href=\"/unplanned\">Go</a>" : "<p id=\"shown\">Unplanned</p>")], []);
        var seen = new ConcurrentQueue<(string Path, bool Prefetch, int Status)>();
        await using var app = await StartAsync(site, seen);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();

        await page.GotoAsync(address + "/start");
        await page.EvaluateAsync("() => { window.marker = 1; }");
        var prefetched = page.WaitForResponseAsync(response => response.Url.EndsWith("/unplanned", StringComparison.Ordinal) && response.Request.Headers.ContainsKey("x-aioros-prefetch"));
        await page.HoverAsync("#go");
        await prefetched;
        await page.ClickAsync("#go");
        await page.WaitForSelectorAsync("#shown").WaitAsync(TestContext.Current.CancellationToken);
        var kept = (await page.EvaluateAsync<int?>("() => window.marker"), await page.EvaluateAsync<string>("() => location.pathname"));

        Assert.Equal((1, "/unplanned"), kept);
        Assert.Equal([(true, 204), (false, 200)], seen.Where(request => request.Path == "/unplanned").Select(request => (request.Prefetch, request.Status)));
    }

    private static async Task<WebApplication> StartAsync(Site site, ConcurrentQueue<(string Path, bool Prefetch, int Status)> seen)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddHttpContextAccessor();
        var app = builder.Build();
        app.Use(async (http, next) =>
        {
            await next(http);
            seen.Enqueue((http.Request.Path.Value ?? "/", http.Request.Headers.ContainsKey(PageHandler.PrefetchHeader), http.Response.StatusCode));
        });
        app.MapAiorosPages([new PageDefinition("/start", "Pages/start/Page.axaml", _ => new Model("Start"), []), new PageDefinition("/unplanned", "Pages/unplanned/Page.axaml", _ => new Model("Unplanned"), [])]);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }
}
