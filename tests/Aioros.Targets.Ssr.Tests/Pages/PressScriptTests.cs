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

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-961")]
    public async Task ACheckBoxWithACommandInsideAChangingListPostsItsPressAloneAsync()
    {
        var site = new Site();
        site.Engine.Plan = new RenderPlan([], [new LiteralNode("<div data-change><label id=\"done\">Plates<input type=\"checkbox\" name=\"f3\" value=\"on\"><button type=\"submit\" name=\"_btn\" value=\"4|b1\" hidden data-aioros-presses></button></label></div><button type=\"submit\" name=\"_btn\" value=\"5|\" id=\"other\">Other</button>")], []);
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
        var pressed = page.WaitForResponseAsync(response => response.Request.Method == "POST" && (response.Request.PostData ?? string.Empty).Contains("4%7Cb1", StringComparison.Ordinal));
        await page.ClickAsync("input[name=f3]");
        await pressed.WaitAsync(TestContext.Current.CancellationToken);
        var other = page.WaitForResponseAsync(response => response.Request.Method == "POST" && (response.Request.PostData ?? string.Empty).Contains("5%7C", StringComparison.Ordinal));
        await page.ClickAsync("#other");
        await other.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, posts.Count);
        Assert.Contains("_btn=4|b1", posts[0], StringComparison.Ordinal);
        Assert.DoesNotContain(posts, post => post.Contains("_chg=", StringComparison.Ordinal));
    }

    private sealed class Pressed : IPageModel
    {
        public string Title => "Press";
    }
}
