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

public sealed class NavigatedFieldScriptTests
{
    [Fact]
    [Trait("AC", "SSR-659")]
    public async Task AFieldTheVisitorTouchedTakesTheValueOfThePageALinkOpensAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var site = new Site();
        site.Engine.Command = static _ => ValueTask.CompletedTask;
        site.Engine.PlanFor = static definition => new RenderPlan([], [
            new LiteralNode(definition.Route == "/two"
                ? "<textarea id=\"t\" name=\"f0\" autofocus>Two text</textarea><a id=\"go\" href=\"/one\">One</a>"
                : "<textarea id=\"t\" name=\"f0\" autofocus>One text</textarea><a id=\"go\" href=\"/two\">Two</a>"),
        ], []);
        await using var app = await StartAsync(site, token);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync();
        var asked = new List<string>();
        page.Dialog += (_, dialog) => asked.Add(dialog.Message);
        await page.GotoAsync(Address(app) + "/one");
        await page.WaitForFunctionAsync("() => document.activeElement.id === 't'").WaitAsync(token);
        await page.Keyboard.PressAsync("End");
        await page.Keyboard.TypeAsync("!");
        await page.Keyboard.PressAsync("Backspace");

        await page.ClickAsync("#go");
        await page.WaitForFunctionAsync("() => location.pathname === '/two' && document.querySelector('#go').textContent === 'One'").WaitAsync(token);
        var second = await page.InputValueAsync("#t");
        await page.ClickAsync("#go");
        await page.WaitForFunctionAsync("() => location.pathname === '/one' && document.querySelector('#go').textContent === 'Two'").WaitAsync(token);

        Assert.Equal(("Two text", "One text"), (second, await page.InputValueAsync("#t")));
        Assert.Empty(asked);
    }

    [Fact]
    [Trait("AC", "SSR-661")]
    public async Task AFieldACommandRewroteIsNotAChangeTheVisitorMadeAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var site = new Site();
        static string One(string text) => $"<textarea id=\"t\" name=\"f0\" data-change data-delay=\"400\" autofocus>{text}</textarea><button id=\"bold\" type=\"submit\" name=\"_btn\" value=\"1|\">Bold</button><button id=\"undo\" type=\"submit\" name=\"_btn\" value=\"2|\">Undo</button><a id=\"go\" href=\"/two\">Two</a>";
        site.Engine.PlanFor = static definition => new RenderPlan([], [new LiteralNode(definition.Route == "/two" ? "<textarea id=\"t\" name=\"f0\" autofocus>Two text</textarea><a id=\"go\" href=\"/one\">One</a>" : One("One text"))], []);
        site.Engine.Command = _ =>
        {
            var bold = site.Engine.Posted!["_btn"] == "1|";
            site.Engine.Outcome = new PostOutcome(PostStatus.Rendered, FakeEngine.Page(reusable: false) with { Plan = new RenderPlan([], [new LiteralNode(One(bold ? "One **text**" : "One text"))], []) });
            return ValueTask.CompletedTask;
        };
        await using var app = await StartAsync(site, token);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync();
        await page.GotoAsync(Address(app) + "/one");
        await page.WaitForFunctionAsync("() => document.activeElement.id === 't'").WaitAsync(token);
        await page.EvaluateAsync("() => { window.asked = []; window.confirm = message => { window.asked.push(message); return false; }; document.querySelector('#t').setSelectionRange(4, 8); }");
        await page.ClickAsync("#bold");
        await page.WaitForFunctionAsync("() => document.querySelector('#t').value === 'One **text**'").WaitAsync(token);
        await page.ClickAsync("#undo");
        await page.WaitForFunctionAsync("() => document.querySelector('#t').value === 'One text'").WaitAsync(token);

        await page.ClickAsync("#go");
        var asked = await page.EvaluateAsync<string[]>("() => window.asked");
        await page.WaitForFunctionAsync("() => location.pathname === '/two' && document.querySelector('#go').textContent === 'One'").WaitAsync(token);

        Assert.Empty(asked);
        Assert.Equal("Two text", await page.InputValueAsync("#t"));
    }

    [Fact]
    [Trait("AC", "SSR-662")]
    public async Task APostThePageNoLongerMatchesKeepsWhatTheVisitorTypedAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var site = new Site();
        var posts = new List<string>();
        static string Shop(string query) => $"<input id=\"q\" name=\"f0\" data-change data-delay=\"50\" value=\"{query}\"><p id=\"found\">found {query}</p><button id=\"add\" type=\"submit\" name=\"_btn\" value=\"1|\">Add</button>";
        site.Engine.PlanFor = static _ => new RenderPlan([], [new LiteralNode(Shop(string.Empty))], []);
        site.Engine.Command = _ =>
        {
            var posted = site.Engine.Posted!;
            var query = posted.GetValueOrDefault("f0", string.Empty);
            posts.Add((posted.ContainsKey("_btn") ? "press " : "change ") + query);
            site.Engine.Outcome = posted.ContainsKey("_btn")
                ? new PostOutcome(PostStatus.Stale, null)
                : new PostOutcome(PostStatus.Rendered, FakeEngine.Page(reusable: false) with { Plan = new RenderPlan([], [new LiteralNode(Shop(query))], []) });
            return ValueTask.CompletedTask;
        };
        await using var app = await StartAsync(site, token);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync();
        await page.GotoAsync(Address(app) + "/one");
        await page.EvaluateAsync("() => window.kept = 1");
        await page.FillAsync("#q", "lamp");
        await page.WaitForFunctionAsync("() => document.querySelector('#found').textContent === 'found lamp'").WaitAsync(token);

        await page.ClickAsync("#add");
        await page.WaitForFunctionAsync("() => document.querySelector('#found').textContent === 'found lamp' && !document.querySelector('form').hasAttribute('aria-busy') && document.querySelector('#q').defaultValue === 'lamp'").WaitAsync(token);

        Assert.Equal(("lamp", 1), (await page.InputValueAsync("#q"), await page.EvaluateAsync<int>("() => window.kept")));
        Assert.Equal(["change lamp", "press lamp", "change lamp"], posts);
    }

    private static string Address(WebApplication app) => app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();

    private static async Task<WebApplication> StartAsync(Site site, CancellationToken token)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddHttpContextAccessor();
        var app = builder.Build();
        app.MapAiorosPages([Page("/one", "One"), Page("/two", "Two")]);
        await app.StartAsync(token);
        return app;
    }

    private static PageDefinition Page(string route, string title) => new(route, "Pages" + route + "/Page.axaml", _ => new Titled(title), []);

    private sealed class Titled(string title) : IPageModel
    {
        public string Title => title;
    }
}
