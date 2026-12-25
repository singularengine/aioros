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

public sealed class PressScriptTests
{
    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-656")]
    public async Task ACheckBoxWithACommandPressesItsButtonAsItChangesAsync()
    {
        var site = new Site();
        site.Engine.Plan = new RenderPlan([], [new LiteralNode("<label id=\"done\">Help centre<input type=\"checkbox\" name=\"f0\" value=\"on\"><button type=\"submit\" name=\"_btn\" value=\"3|s1\" hidden data-aioros-presses></button></label>")], []);
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddHttpContextAccessor();
        await using var app = builder.Build();
        app.MapAiorosPages([new PageDefinition("/press", "Pages/press/Page.axaml", _ => new Pressed(), [])]);
        await app.StartAsync(TestContext.Current.CancellationToken);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync();
        var posts = new List<string>();
        page.Request += (_, request) =>
        {
            if (request.Method == "POST")
            {
                posts.Add(Uri.UnescapeDataString(request.PostData ?? string.Empty));
            }
        };

        await page.GotoAsync(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First() + "/press").WaitAsync(TestContext.Current.CancellationToken);
        var posted = page.WaitForResponseAsync(response => response.Request.Method == "POST");
        await page.ClickAsync("input[name=f0]");
        await posted.WaitAsync(TestContext.Current.CancellationToken);

        var post = Assert.Single(posts);
        Assert.Contains("_btn=3|s1", post, StringComparison.Ordinal);
        Assert.Contains("f0=on", post, StringComparison.Ordinal);
    }

    private sealed class Pressed : IPageModel
    {
        public string Title => "Press";
    }
}
