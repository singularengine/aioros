using System.Globalization;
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

public sealed class DraggedRangeScriptTests
{
    private static readonly RenderPlan Plan = new([], [
        new LiteralNode("<input id=\"yaw\" type=\"range\" min=\"0\" max=\"100\" style=\"width:400px\" data-change data-throttle=\"100\" name=\"f"), IdNode.Instance, new LiteralNode("\" value=\""), new ValueNode(static model => ((Turntable)model!).Yaw),
        new LiteralNode("\"><p id=\"shown\">"), new ValueNode(static model => ((Turntable)model!).Yaw),
        new LiteralNode("</p><div data-change><input id=\"note\" type=\"text\" name=\"f"), IdNode.Instance, new LiteralNode("\" value=\"\"></div>"),
    ], []);

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-603")]
    public async Task ADraggedRangePostsAtMostEveryThrottleAndItsFinalValueOnReleaseAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var (site, model, posts) = Site();
        await using var app = await StartAsync(site, model, token);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await LaunchAsync(playwright);
        var page = await browser.NewPageAsync();
        await page.Clock.InstallAsync(new() { TimeDate = DateTime.UnixEpoch });
        await page.GotoAsync(Address(app) + "/turn");

        await page.EvalOnSelectorAsync("#yaw", "r => [10, 20, 30].forEach(v => { r.value = v; r.dispatchEvent(new Event('input', { bubbles: true })); })");
        var early = posts.Count;
        var first = page.WaitForResponseAsync(response => response.Request.Method == "POST");
        await page.Clock.RunForAsync(100);
        await first.WaitAsync(token);
        await page.WaitForFunctionAsync("() => document.querySelector('#shown').textContent === '30'").WaitAsync(token);
        var second = page.WaitForResponseAsync(response => response.Request.Method == "POST");
        await page.EvalOnSelectorAsync("#yaw", "r => { r.value = 35; r.dispatchEvent(new Event('input', { bubbles: true })); r.value = 40; r.dispatchEvent(new Event('change', { bubbles: true })); }");
        await second.WaitAsync(token);
        await page.WaitForFunctionAsync("() => document.querySelector('#shown').textContent === '40'").WaitAsync(token);
        await page.Clock.RunForAsync(200);

        Assert.Equal(0, early);
        Assert.Equal(["0:30", "0:40"], posts);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-604")]
    public async Task AnAnswerDoesNotMoveARangeThePointerHoldsAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var (site, model, posts) = Site();
        await using var app = await StartAsync(site, model, token);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await LaunchAsync(playwright);
        var page = await browser.NewPageAsync();
        await page.GotoAsync(Address(app) + "/turn");
        var box = (await page.Locator("#yaw").BoundingBoxAsync())!;

        await page.Mouse.MoveAsync(box.X + (box.Width * 0.7f), box.Y + (box.Height / 2));
        await page.Mouse.DownAsync();
        var held = await page.EvalOnSelectorAsync<string>("#yaw", "r => r.value");
        var noted = page.WaitForResponseAsync(response => response.Request.Method == "POST");
        await page.EvalOnSelectorAsync("#note", "n => { n.value = 'turn'; n.dispatchEvent(new Event('change', { bubbles: true })); }");
        await noted.WaitAsync(token);
        await page.WaitForFunctionAsync("() => document.querySelector('#shown').textContent === '99'").WaitAsync(token);
        var during = await page.EvalOnSelectorAsync<string>("#yaw", "r => r.value");
        var released = page.WaitForResponseAsync(response => response.Request.Method == "POST");
        await page.Mouse.UpAsync();
        await page.EvalOnSelectorAsync("#yaw", "r => r.dispatchEvent(new Event('change', { bubbles: true }))");
        await released.WaitAsync(token);
        await page.WaitForFunctionAsync("v => document.querySelector('#shown').textContent === v", held).WaitAsync(token);

        Assert.NotEqual("99", held);
        Assert.Equal(held, during);
        Assert.Single(posts, static post => post == "1:99");
        Assert.All(posts.Where(static post => post != "1:99"), post => Assert.Equal("0:" + held, post));
        Assert.Equal("0:" + held, posts[^1]);
    }

    private static (Site Site, Turntable Model, List<string> Posts) Site()
    {
        var model = new Turntable();
        var posts = new List<string>();
        var site = new Site();
        site.Engine.Plan = Plan;
        site.Engine.Fields = true;
        site.Engine.Command = _ =>
        {
            var posted = site.Engine.Posted!;
            model.Yaw = posted["_chg"] == "1" ? 99 : int.Parse(posted["f0"], CultureInfo.InvariantCulture);
            posts.Add(posted["_chg"] + ":" + model.Yaw.ToString(CultureInfo.InvariantCulture));
            return ValueTask.CompletedTask;
        };
        return (site, model, posts);
    }

    private static Task<IBrowser> LaunchAsync(IPlaywright playwright) =>
        playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });

    private static string Address(WebApplication app) => app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();

    private static async Task<WebApplication> StartAsync(Site site, Turntable model, CancellationToken token)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddHttpContextAccessor();
        var app = builder.Build();
        app.MapAiorosPages([new PageDefinition("/turn", "Pages/turn/Page.axaml", _ => model, [])]);
        await app.StartAsync(token);
        return app;
    }

    private sealed class Turntable : IPageModel
    {
        public string Title => "Turn";

        public int Yaw { get; set; } = 5;
    }
}
