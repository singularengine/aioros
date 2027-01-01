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

public sealed class LinkKeyScriptTests
{
    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-1006")]
    public async Task EnterOnAFocusedLinkFollowsItInPlaceAndSpaceDoesNotAsync()
    {
        var site = new Site();
        site.Engine.Plan = new RenderPlan([], [new LiteralNode("<a id=\"files\" href=\"/files\">Files</a>")], []);
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddHttpContextAccessor();
        await using var app = builder.Build();
        app.MapAiorosPages([
            new PageDefinition("/orders", "Pages/orders/Page.axaml", static _ => null, []),
            new PageDefinition("/files", "Pages/files/Page.axaml", static _ => null, []),
        ]);
        await app.StartAsync(TestContext.Current.CancellationToken);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync();
        await page.GotoAsync(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First() + "/orders");
        await page.EvaluateAsync("() => { window.marker = 1; }");
        var requests = new List<string>();
        page.Request += (_, request) =>
        {
            if (request.ResourceType is "fetch" or "document" && !new Uri(request.Url).AbsolutePath.StartsWith("/_aioros/", StringComparison.Ordinal))
            {
                requests.Add(new Uri(request.Url).AbsolutePath);
            }
        };

        await page.FocusAsync("#files");
        await page.Keyboard.PressAsync("Space");
        var afterSpace = new Uri(page.Url).AbsolutePath;
        await page.Keyboard.PressAsync("Enter");
        await page.WaitForURLAsync("**/files");

        Assert.Equal("/orders", afterSpace);
        Assert.Equal(1, await page.EvaluateAsync<int?>("() => window.marker"));
        Assert.Equal(["/files"], requests);
    }
}
