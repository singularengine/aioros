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

public sealed class ListAnswerScriptTests
{
    private const string Rows = "() => [...document.querySelectorAll('#l > .row')].map(e => [e.textContent, e.kept ?? '-', e.getAnimations().length].join(':')).join(' ')";

    [Fact]
    [Trait("AC", "SSR-538")]
    public async Task AnAnswerThatAddsOrRemovesItemsKeepsTheItemsItHadAsync()
    {
        static string List(params string[] rows) =>
            "<style>.row{animation:enter 60s}@keyframes enter{from{opacity:0}}</style><div id=\"l\">" + string.Concat(rows.Select(row => $"<div class=\"row\">{row}</div>")) + "</div>";

        await using var stage = await Stage.StartAsync(List("B", "C", "D"), List("A", "B", "C", "D"), List("A", "B", "X", "C", "D"), List("A", "X", "C", "D"), List("A2", "X", "C", "D", "E"));
        await stage.Page.EvaluateAsync("() => document.querySelectorAll('#l > .row').forEach(e => { e.kept = e.textContent; e.getAnimations().forEach(a => a.finish()) })");
        await stage.NextAsync();
        var first = await stage.Page.EvaluateAsync<string>(Rows);
        await stage.Page.EvaluateAsync("() => document.querySelectorAll('#l > .row').forEach(e => { e.kept ??= e.textContent; e.getAnimations().forEach(a => a.finish()) })");
        await stage.NextAsync();
        var middle = await stage.Page.EvaluateAsync<string>(Rows);
        await stage.Page.EvaluateAsync("() => document.querySelectorAll('#l > .row').forEach(e => { e.kept ??= e.textContent; e.getAnimations().forEach(a => a.finish()) })");
        await stage.NextAsync();
        var fewer = await stage.Page.EvaluateAsync<string>(Rows);
        await stage.NextAsync();
        var changed = await stage.Page.EvaluateAsync<string>(Rows);

        Assert.Equal("A:-:1 B:B:0 C:C:0 D:D:0", first);
        Assert.Equal("A:A:0 B:B:0 X:-:1 C:C:0 D:D:0", middle);
        Assert.Equal("A:A:0 X:X:0 C:C:0 D:D:0", fewer);
        Assert.Equal("A2:A:0 X:X:0 C:C:0 D:D:0 E:-:1", changed);
    }

    /// <summary>A page that shows one markup per step, each post moving to the next, in Chromium.</summary>
    private sealed class Stage(WebApplication app, IPlaywright playwright, IBrowser browser, IPage page, Steps steps) : IAsyncDisposable
    {
        public IPage Page => page;

        private static string Address(WebApplication app) => app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();

        public static async Task<Stage> StartAsync(params string[] markups)
        {
            var steps = new Steps(markups);
            var site = new Site();
            site.Engine.Command = _ =>
            {
                steps.Index++;
                return ValueTask.CompletedTask;
            };
            site.Engine.Plan = new RenderPlan([], [
                new LiteralNode("<button id=\"next\">Next</button><i id=\"step\" data-n=\""), new ValueNode(static model => ((Steps)model!).Index),
                new LiteralNode("\"></i>"), new ValueNode(static model => ((Steps)model!).Markup, Raw: true),
            ], []);
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddHttpContextAccessor();
            var app = builder.Build();
            app.MapAiorosPages([new PageDefinition("/list", "Pages/list/Page.axaml", _ => steps, [])]);
            await app.StartAsync(TestContext.Current.CancellationToken);
            var playwright = await Playwright.CreateAsync();
            var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
            var page = await browser.NewPageAsync();
            await page.GotoAsync(Address(app) + "/list");
            return new Stage(app, playwright, browser, page, steps);
        }

        public async Task NextAsync()
        {
            var next = steps.Index + 1;
            await page.ClickAsync("#next");
            await page.WaitForFunctionAsync("n => document.getElementById('step').dataset.n === String(n)", next, new() { PollingInterval = 20 }).WaitAsync(TestContext.Current.CancellationToken);
        }

        public async ValueTask DisposeAsync()
        {
            await browser.DisposeAsync();
            playwright.Dispose();
            await app.DisposeAsync();
        }
    }

    private sealed class Steps(string[] markups) : IPageModel
    {
        public string Title => "List";

        public int Index { get; set; }

        public string Markup => markups[Math.Min(Index, markups.Length - 1)];
    }
}
