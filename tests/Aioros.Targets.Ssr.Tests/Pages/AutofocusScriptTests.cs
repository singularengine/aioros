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

public sealed class AutofocusScriptTests
{
    private const string Active = "() => document.activeElement.id || document.activeElement.tagName";

    [Fact]
    [Trait("AC", "HANDLERS-21")]
    public async Task APageReachedByTheNavigationScriptFocusesItsAutofocusElementAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var site = new Site();
        site.Engine.Command = static _ => ValueTask.CompletedTask;
        site.Engine.PlanFor = static definition => new RenderPlan([], [
            new LiteralNode(definition.Route == "/write"
                ? "<input id=\"draft\" name=\"f0\" autofocus><button type=\"button\" id=\"other\">Other</button><button id=\"send\" name=\"_btn\" value=\"0|\">Send</button>"
                : "<input id=\"name\" name=\"f0\" autofocus><a id=\"go\" href=\"/write\">Write</a>"),
        ], []);
        await using var app = await StartAsync(site, token);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync();
        await page.GotoAsync(Address(app) + "/home");
        await page.WaitForFunctionAsync("() => document.activeElement.id === 'name'").WaitAsync(token);

        await page.EvaluateAsync("() => window.stayed = true");
        await page.ClickAsync("#go");
        await page.WaitForFunctionAsync("() => location.pathname === '/write' && document.getElementById('draft')").WaitAsync(token);
        var shown = await page.EvaluateAsync<string>(Active);
        var stayed = await page.EvaluateAsync<bool>("() => window.stayed === true");
        var answered = page.WaitForResponseAsync(static response => response.Request.Method == "POST");
        await page.ClickAsync("#send");
        await answered.WaitAsync(token);
        await page.WaitForFunctionAsync("() => !document.querySelector('form[aria-busy]')").WaitAsync(token);

        Assert.True(stayed);
        Assert.Equal("draft", shown);
        Assert.Equal("send", await page.EvaluateAsync<string>(Active));
    }

    [Fact]
    [Trait("AC", "SSR-972")]
    public async Task ALabelFocusesItsTargetWhenPressedOrClickedByItsAccessKeyAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var site = new Site();
        site.Engine.PlanFor = static _ => new RenderPlan([], [
            new LiteralNode("<label id=\"label-of-0\" data-aioros-for=\"volume\" accesskey=\"v\">Volume</label><input type=\"range\" id=\"volume\" aria-labelledby=\"label-of-0\">"
                + "<label data-aioros-for=\"wrap\"><span id=\"inner\">Wrap</span></label><div id=\"wrap\"><input type=\"checkbox\" id=\"box\"></div><button type=\"button\" id=\"other\">Other</button>"),
        ], []);
        await using var app = await StartAsync(site, token);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync();
        await page.GotoAsync(Address(app) + "/home");
        await page.WaitForFunctionAsync("() => !!window.aioros").WaitAsync(token);
        var seen = new List<string>();

        await page.ClickAsync("#label-of-0");
        seen.Add(await page.EvaluateAsync<string>(Active));
        await page.ClickAsync("#inner");
        seen.Add(await page.EvaluateAsync<string>(Active));
        await page.FocusAsync("#other");
        await page.EvaluateAsync("() => document.getElementById('label-of-0').click()");
        seen.Add(await page.EvaluateAsync<string>(Active));

        Assert.Equal(["volume", "box", "volume"], seen);
        Assert.False(await page.IsCheckedAsync("#box"));
    }

    [Fact]
    [Trait("AC", "SSR-973")]
    public async Task AnEnterWhileSuggestionsShowDoesNotPressTheDefaultButtonAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var site = new Site();
        site.Engine.Command = static _ => ValueTask.CompletedTask;
        site.Engine.PlanFor = static _ => new RenderPlan([], [
            new LiteralNode("<input type=\"text\" id=\"species\" name=\"f0\" list=\"dl1\" data-aioros-suggest=\"1 s\"><datalist id=\"dl1\"><option value=\"Tench\"><option value=\"Perch\"></datalist>"
                + "<button id=\"log\" name=\"_btn\" value=\"0|\" data-aioros-default>Log</button>"),
        ], []);
        await using var app = await StartAsync(site, token);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync();
        var posts = 0;
        page.Request += (_, request) => posts += request.Method == "POST" ? 1 : 0;
        await page.GotoAsync(Address(app) + "/home");
        await page.WaitForFunctionAsync("() => !!window.aioros").WaitAsync(token);
        var seen = new List<int>();

        await page.FocusAsync("#species");
        await page.Keyboard.TypeAsync("Te");
        await page.Keyboard.PressAsync("Enter");
        var clicked = page.WaitForResponseAsync(static response => response.Request.Method == "POST");
        await page.ClickAsync("#log");
        await clicked.WaitAsync(token);
        await page.WaitForFunctionAsync("() => !document.querySelector('form[aria-busy]')").WaitAsync(token);
        seen.Add(posts);
        await page.FillAsync("#species", string.Empty);
        await page.FocusAsync("#species");
        await page.Keyboard.TypeAsync("Zz");
        var entered = page.WaitForResponseAsync(static response => response.Request.Method == "POST");
        await page.Keyboard.PressAsync("Enter");
        await entered.WaitAsync(token);
        seen.Add(posts);

        Assert.Equal([1, 2], seen);
    }

    private static string Address(WebApplication app) => app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();

    private static async Task<WebApplication> StartAsync(Site site, CancellationToken token)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddHttpContextAccessor();
        var app = builder.Build();
        app.MapAiorosPages([Page("/home", "Home"), Page("/write", "Write")]);
        await app.StartAsync(token);
        return app;
    }

    private static PageDefinition Page(string route, string title) => new(route, "Pages" + route + "/Page.axaml", _ => new Titled(title), []);

    private sealed class Titled(string title) : IPageModel
    {
        public string Title => title;
    }
}
