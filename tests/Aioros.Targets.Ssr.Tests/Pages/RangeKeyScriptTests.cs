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

public sealed class RangeKeyScriptTests
{
    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-946")]
    public async Task ARangeInputsArrowAndPageKeysTakeTheStepsItCarriesAsync()
    {
        var site = new Site();
        site.Engine.Plan = new RenderPlan([], [new LiteralNode("<input type=\"range\" id=\"walk\" min=\"0\" max=\"100\" step=\"any\" value=\"35\" data-aioros-small=\"5\" data-aioros-large=\"20\"><input type=\"range\" id=\"plain\" min=\"0\" max=\"100\" value=\"35\">")], []);
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddHttpContextAccessor();
        await using var app = builder.Build();
        app.MapAiorosPages([new PageDefinition("/walk", "Pages/walk/Page.axaml", _ => new Walk(), [])]);
        await app.StartAsync(TestContext.Current.CancellationToken);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync();
        await page.GotoAsync(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First() + "/walk").WaitAsync(TestContext.Current.CancellationToken);
        await page.EvaluateAsync("() => { window.seen = []; const w = document.getElementById('walk'); ['input', 'change'].forEach(n => w.addEventListener(n, () => window.seen.push(n + ' ' + w.value))); }");
        var walked = new List<string>();
        await page.FocusAsync("#walk");
        for (var press = 0; press < 3; press++)
        {
            await page.Keyboard.PressAsync("ArrowRight");
            walked.Add(await page.InputValueAsync("#walk"));
        }

        await page.Keyboard.PressAsync("PageDown");
        walked.Add(await page.InputValueAsync("#walk"));
        await page.FocusAsync("#plain");
        await page.Keyboard.PressAsync("ArrowRight");

        Assert.Equal(["40", "45", "50", "30"], walked);
        Assert.Equal(["input 40", "change 40", "input 45", "change 45", "input 50", "change 50", "input 30", "change 30"], await page.EvaluateAsync<string[]>("() => window.seen"));
        Assert.Equal("36", await page.InputValueAsync("#plain"));
    }

    private sealed class Walk : IPageModel
    {
        public string Title => "Walk";
    }
}
