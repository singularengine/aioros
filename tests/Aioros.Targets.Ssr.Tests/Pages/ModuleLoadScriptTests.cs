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

public sealed class ModuleLoadScriptTests
{
    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-1016")]
    public async Task ThePagesScriptTellsWhenTheModulesItAskedForHaveLoadedAndWhichDidNotAsync()
    {
        var site = new Site();
        site.Engine.Plan = new RenderPlan([], [new LiteralNode("<button type=\"button\" data-aioros-copies=\"order\">Copy</button>")], []);
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddHttpContextAccessor();
        await using var app = builder.Build();
        app.MapAiorosPages([new PageDefinition("/orders", "Pages/orders/Page.axaml", static _ => null, [])]);
        await app.StartAsync(TestContext.Current.CancellationToken);
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First() + "/orders";
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });

        var loaded = await browser.NewPageAsync();
        await loaded.GotoAsync(address);
        var none = await loaded.EvaluateAsync<string[]>("() => aioros.modules()");
        var fetched = await loaded.EvaluateAsync<int>("() => performance.getEntriesByType('resource').filter(e => e.name.includes('/_aioros/copy/')).length");

        var refused = await browser.NewPageAsync();
        await refused.RouteAsync("**/_aioros/copy/**", static route => route.FulfillAsync(new() { Status = 500 }));
        await refused.GotoAsync(address);
        var failed = await refused.EvaluateAsync<string[]>("() => aioros.modules()");

        Assert.Empty(none);
        Assert.Equal(1, fetched);
        Assert.Matches("^\\.\\./copy/[^/]+\\.js$", Assert.Single(failed));
    }
}
