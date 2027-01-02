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

public sealed class FocusKeptScriptTests
{
    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-657")]
    public async Task TheFocusedFieldKeepsTheFocusWhenAnAnswerRewritesItAsync()
    {
        var steps = new Steps();
        var site = new Site();
        site.Engine.Command = _ =>
        {
            steps.Index++;
            return ValueTask.CompletedTask;
        };
        site.Engine.Plan = new RenderPlan([], [
            new LiteralNode("<button id=\"next\" type=\"submit\" name=\"_btn\" value=\"0|\" hidden data-aioros-key=\"Enter\"></button><i id=\"step\" data-n=\""), new ValueNode(static model => ((Steps)model!).Index),
            new LiteralNode("\"></i>"), new ValueNode(static model => ((Steps)model!).Index == 0 ? "<section><input name=\"q\" value=\"hello world\"></section>" : "<div><input name=\"q\" value=\"hello world\"></div>", Raw: true),
        ], []);
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddHttpContextAccessor();
        await using var app = builder.Build();
        app.MapAiorosPages([new PageDefinition("/focus", "Pages/focus/Page.axaml", _ => steps, [])]);
        await app.StartAsync(TestContext.Current.CancellationToken);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync();

        await page.GotoAsync(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First() + "/focus").WaitAsync(TestContext.Current.CancellationToken);
        await page.EvaluateAsync("() => { const q = document.querySelector('[name=q]'); q.focus(); q.setSelectionRange(6, 11); }");
        await page.EvaluateAsync("() => document.getElementById('next').click()");
        await page.WaitForFunctionAsync("() => document.getElementById('step').dataset.n === '1'", null, new() { PollingInterval = 20 }).WaitAsync(TestContext.Current.CancellationToken);
        var focused = await page.EvaluateAsync<string>("() => { const a = document.activeElement; return [a.parentElement.tagName, a.name, a.value.slice(a.selectionStart, a.selectionEnd)].join(' '); }");

        Assert.Equal("DIV q world", focused);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-658")]
    public async Task AFocusedFieldTakesTheValueItsAnswerWroteUnlessTypedInSinceAsync()
    {
        var steps = new Steps();
        var site = new Site();
        site.Engine.Command = _ =>
        {
            steps.Index++;
            return ValueTask.CompletedTask;
        };
        site.Engine.Plan = new RenderPlan([], [
            new LiteralNode("<button id=\"next\" type=\"submit\" name=\"_btn\" value=\"0|\" hidden></button><i id=\"step\" data-n=\""), new ValueNode(static model => ((Steps)model!).Index),
            new LiteralNode("\"></i><textarea name=\"t\">"), new ValueNode(static model => ((Steps)model!).Index < 2 ? "draft" : "plain"), new LiteralNode("</textarea>"),
        ], []);
        var held = new HeldAnswers();
        await using var app = await StartAsync(site, steps, held);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync();

        await page.GotoAsync(Address(app) + "/focus").WaitAsync(TestContext.Current.CancellationToken);
        await page.FocusAsync("[name=t]");
        await page.EvaluateAsync("() => { const t = document.querySelector('[name=t]'); t.setSelectionRange(5, 5); }");
        await page.Keyboard.TypeAsync(" x");
        await PressAsync(page, 1);
        var sent = await page.EvaluateAsync<string>("() => document.querySelector('[name=t]').value");
        var hold = held.Next();
        await page.EvaluateAsync("() => document.getElementById('next').click()");
        await hold.Answered.Task.WaitAsync(TestContext.Current.CancellationToken);
        await page.Keyboard.TypeAsync(" y");
        hold.Release.SetResult();
        await page.WaitForFunctionAsync("() => document.getElementById('step').dataset.n === '2'", null, new() { PollingInterval = 20 }).WaitAsync(TestContext.Current.CancellationToken);
        var typed = await page.EvaluateAsync<string>("() => document.querySelector('[name=t]').value");
        await PressAsync(page, 3);
        var changed = await page.EvaluateAsync<string>("() => [document.querySelector('[name=t]').value, document.activeElement.name].join(' ')");

        Assert.Equal("draft", sent);
        Assert.Equal("draft y", typed);
        Assert.Equal("plain t", changed);
    }

    private static async Task PressAsync(IPage page, int step)
    {
        await page.EvaluateAsync("() => document.getElementById('next').click()");
        await page.WaitForFunctionAsync("n => document.getElementById('step').dataset.n === String(n)", step, new() { PollingInterval = 20 }).WaitAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<WebApplication> StartAsync(Site site, Steps steps, HeldAnswers held)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddHttpContextAccessor();
        var app = builder.Build();
        app.Use(held.HoldAsync);
        app.MapAiorosPages([new PageDefinition("/focus", "Pages/focus/Page.axaml", _ => steps, [])]);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private static string Address(WebApplication app) => app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();

    private sealed class Steps : IPageModel
    {
        public string Title => "Focus";

        public int Index { get; set; }
    }
}
