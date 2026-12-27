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

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-969")]
    public async Task APostForgetsThePagesFetchedAheadAsync()
    {
        var model = new Model("start");
        var site = new Site(fields: new FakeFields());
        site.Engine.Fields = true;
        site.Engine.PlanFor = page => page.Route == "/start"
            ? new RenderPlan([], [new LiteralNode("<a id=\"go\" href=\"/other\">Go</a><input id=\"field\" data-change name=\"f"), new IdNode { Field = new SlotSpec("text", "Title") }, new LiteralNode("\" value=\"\">")], [])
            : new RenderPlan([], [new LiteralNode("<p id=\"shown\">"), new ValueNode(static model => ((Model)model!).Title), new LiteralNode("</p>")], []);
        var seen = new ConcurrentQueue<(string Path, bool Prefetch, int Status)>();
        await using var app = await StartAsync(site, seen, () => model);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();

        await page.GotoAsync(address + "/other");
        await page.GotoAsync(address + "/start");
        var prefetched = page.WaitForResponseAsync(response => response.Url.EndsWith("/other", StringComparison.Ordinal) && response.Request.Headers.ContainsKey("x-aioros-prefetch"));
        await page.HoverAsync("#go");
        await prefetched;
        var posted = page.WaitForResponseAsync(response => response.Request.Method == "POST");
        await page.FillAsync("#field", "moved");
        await page.DispatchEventAsync("#field", "change");
        await posted;
        await page.WaitForFunctionAsync("() => !document.querySelector('form').hasAttribute('aria-busy')").WaitAsync(TestContext.Current.CancellationToken);
        await page.ClickAsync("#go");
        await page.WaitForSelectorAsync("#shown").WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal("moved", await page.TextContentAsync("#shown"));
        Assert.Equal([(false, 200), (true, 200), (false, 200)], seen.Where(request => request.Path == "/other").Select(request => (request.Prefetch, request.Status)));
    }

    private static async Task<WebApplication> StartAsync(Site site, ConcurrentQueue<(string Path, bool Prefetch, int Status)> seen, Func<object?>? model = null)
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
        app.MapAiorosPages([new PageDefinition("/start", "Pages/start/Page.axaml", _ => model?.Invoke() ?? new Model("Start"), []), new PageDefinition(model is null ? "/unplanned" : "/other", model is null ? "Pages/unplanned/Page.axaml" : "Pages/other/Page.axaml", _ => model?.Invoke() ?? new Model("Unplanned"), [])]);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }
}
