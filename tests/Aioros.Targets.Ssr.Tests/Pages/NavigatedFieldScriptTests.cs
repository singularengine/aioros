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
