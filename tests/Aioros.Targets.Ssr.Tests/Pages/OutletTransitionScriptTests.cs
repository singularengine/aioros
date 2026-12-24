using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Aioros.Targets.Ssr.Tests.Pages;

public sealed class OutletTransitionScriptTests
{
    private const string Recorder = """
        window.started = 0;
        window.played = [];
        const start = document.startViewTransition && document.startViewTransition.bind(document);
        if (start) document.startViewTransition = update => {
          window.started++;
          const t = start(update);
          t.ready.then(() => setTimeout(() => window.played.push(document.getAnimations().filter(a => a.effect.pseudoElement && a.effect.getKeyframes()[0].transform).map(a => {
            const k = a.effect.getKeyframes();
            return a.effect.pseudoElement + " " + k[0].transform + " " + k[k.length - 1].transform + " " + a.effect.getTiming().duration;
          }).sort())), () => {});
          return t;
        };
        """;

    [Fact]
    [Trait("AC", "SSR-611")]
    public async Task NavigatingPlaysTheOutletsPageTransitionThroughTheViewTransitionsApiAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var site = new Site();
        site.Engine.Command = static _ => ValueTask.CompletedTask;
        site.Engine.PlanFor = static definition => new RenderPlan([], [
            new LiteralNode("<nav>Atlas</nav><div data-aioros-outlet=\"slide-x 400 linear linear 1\" style=\"view-transition-name:aioros-outlet-0\"><div data-aioros-page style=\"display:contents\"><!--p-->"),
            new LiteralNode(definition.Route == "/place"
                ? "<p id=\"place\">Saltglass Lagoon</p><button id=\"save\" name=\"_btn\" value=\"0|\">Save</button>"
                : "<p id=\"map\">Map</p><a id=\"go\" href=\"/place\">Saltglass Lagoon</a>"),
            new LiteralNode("<!--/p--></div></div>"),
        ], []);
        await using var app = await StartAsync(site, token);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var context = await browser.NewContextAsync();
        await context.AddInitScriptAsync(Recorder);
        var page = await context.NewPageAsync();
        await page.GotoAsync(Address(app) + "/home");

        await page.ClickAsync("#go");
        await page.WaitForFunctionAsync("() => document.getElementById('place') && window.played.length === 1").WaitAsync(token);
        await page.GoBackAsync();
        await page.WaitForFunctionAsync("() => document.getElementById('map') && window.played.length === 2").WaitAsync(token);
        await page.GoForwardAsync();
        await page.WaitForFunctionAsync("() => document.getElementById('place') && window.played.length === 3").WaitAsync(token);
        var answered = page.WaitForResponseAsync(static response => response.Request.Method == "POST");
        await page.ClickAsync("#save");
        await answered.WaitAsync(token);
        await page.WaitForFunctionAsync("() => !document.querySelector('form[aria-busy]')").WaitAsync(token);
        var played = await page.EvaluateAsync<string[][]>("() => window.played");
        var started = await page.EvaluateAsync<int>("() => window.started");

        var calm = await browser.NewContextAsync(new() { ReducedMotion = ReducedMotion.Reduce });
        await calm.AddInitScriptAsync(Recorder);
        var still = await calm.NewPageAsync();
        await still.GotoAsync(Address(app) + "/home");
        await still.ClickAsync("#go");
        await still.WaitForFunctionAsync("() => document.getElementById('place')").WaitAsync(token);

        Assert.Equal(["::view-transition-new(aioros-outlet-0) translateX(100%) translateX(0px) 400", "::view-transition-old(aioros-outlet-0) translateX(0px) translateX(-100%) 400"], played[0].Where(static animation => animation.Contains("-old(aioros-outlet", StringComparison.Ordinal) || animation.Contains("-new(aioros-outlet", StringComparison.Ordinal)));
        Assert.Equal(["::view-transition-new(aioros-outlet-0) translateX(-100%) translateX(0px) 400", "::view-transition-old(aioros-outlet-0) translateX(0px) translateX(100%) 400"], played[1].Where(static animation => animation.Contains("-old(aioros-outlet", StringComparison.Ordinal) || animation.Contains("-new(aioros-outlet", StringComparison.Ordinal)));
        Assert.Equal(played[0], played[2]);
        Assert.Equal(3, started);
        Assert.Equal(0, await still.EvaluateAsync<int>("() => window.started"));
    }

    private static string Address(WebApplication app) => app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();

    private static async Task<WebApplication> StartAsync(Site site, CancellationToken token)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddHttpContextAccessor();
        var app = builder.Build();
        app.MapAiorosPages([Page("/home", "Map"), Page("/place", "Saltglass Lagoon")]);
        await app.StartAsync(token);
        return app;
    }

    private static PageDefinition Page(string route, string title) => new(route, "Pages" + route + "/Page.axaml", _ => new Titled(title), []);

    private sealed class Titled(string title) : IPageModel
    {
        public string Title => title;
    }
}
