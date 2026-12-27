using System.Collections.Immutable;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Documents;
using Aioros.Targets.Ssr.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Aioros.Targets.Ssr.Tests.Pages;

public sealed class TransitionScriptTests
{
    private const string Leaving = "[data-aioros-leaving]";

    private const string Timing = "s => { const a = document.querySelector(s).getAnimations()[0]; if (!a) return 'none'; const t = a.effect.getTiming(), k = a.effect.getKeyframes(); return [t.duration, t.easing, ...k.map(f => f.opacity ?? f.transform)].join(' ') }";

    [Fact]
    [Trait("AC", "NAVIGATION-115")]
    public async Task ChangedTransitioningContentPlaysItsTransitionAsync()
    {
        static string Faded(string name) =>
            $"<div id=\"t\" style=\"position:relative\" data-aioros-transition=\"fade 400 ease-in ease-out\"><div id=\"c\"><input name=\"q\" value=\"{name}\">{name}</div></div>";
        static string Slid(string name) =>
            $"<div id=\"t\" style=\"position:relative;overflow:hidden\" data-aioros-transition=\"slide-x 300 linear linear 0\"><div id=\"c\">{name}</div></div>";

        await using var fade = await Stage.StartAsync(ReducedMotion.NoPreference, Faded("Earth"), Faded("Jupiter"), Faded("Jupiter"));
        var opened = await fade.Page.EvaluateAsync<int>("() => document.getAnimations().length");
        await fade.NextAsync();
        var layer = await fade.Page.EvaluateAsync<string>($"() => {{ const l = document.querySelector('#t > {Leaving}'); return [l.inert, l.querySelectorAll('[name]').length, l.textContent, document.querySelectorAll('[name=q]').length, document.getElementById('c').textContent].join(' ') }}");
        var leaving = await fade.Page.EvaluateAsync<string>(Timing, "#t > " + Leaving);
        var entering = await fade.Page.EvaluateAsync<string>(Timing, "#c");
        await fade.Page.EvaluateAsync("() => document.getAnimations().forEach(a => a.finish())");
        await fade.Page.WaitForFunctionAsync($"() => !document.querySelector('{Leaving}')", null, new() { PollingInterval = 20 }).WaitAsync(TestContext.Current.CancellationToken);
        await fade.NextAsync();
        var same = await fade.Page.EvaluateAsync<string>($"() => [document.querySelectorAll('{Leaving}').length, document.getAnimations().length].join(' ')");

        await using var slide = await Stage.StartAsync(ReducedMotion.NoPreference, Slid("Earth"), Slid("Jupiter"));
        await slide.NextAsync();
        var slidOut = await slide.Page.EvaluateAsync<string>(Timing, "#t > " + Leaving);
        var slidIn = await slide.Page.EvaluateAsync<string>(Timing, "#c");

        await using var reduced = await Stage.StartAsync(ReducedMotion.Reduce, Faded("Earth"), Faded("Jupiter"));
        await reduced.NextAsync();
        var still = await reduced.Page.EvaluateAsync<string>($"() => [document.querySelectorAll('{Leaving}').length, document.getAnimations().length, document.getElementById('c').textContent].join(' ')");

        Assert.Equal(0, opened);
        Assert.Equal("true 0 Earth 1 Jupiter", layer);
        Assert.Equal("400 ease-in 1 0", leaving);
        Assert.Equal("400 ease-out 0 1", entering);
        Assert.Equal("0 0", same);
        Assert.Equal("300 linear translateX(0px) translateX(100%)", slidOut);
        Assert.Equal("300 linear translateX(-100%) translateX(0px)", slidIn);
        Assert.Equal("0 0 Jupiter", still);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-120")]
    public async Task TheLeavingContentKeepsItsLookWhileItLeavesAsync()
    {
        static string Faded(string content) =>
            "<div id=\"t\" style=\"position:relative\" data-aioros-transition=\"fade 400 ease-in ease-out\"><div id=\"c\">" + content + "</div></div>";

        await using var stage = await Stage.StartAsync(ReducedMotion.NoPreference, [null, ".m{display:grid;grid-template-columns:1fr 1fr}", ".w{display:flex}"], Faded("Earth"), Faded("<div class=\"m\"><i>1</i><i>2</i></div>"), Faded("<div class=\"w\"><i>Mon</i></div>"));
        await stage.NextAsync();
        await stage.Page.EvaluateAsync("() => document.getAnimations().forEach(a => a.finish())");
        await stage.Page.WaitForFunctionAsync($"() => !document.querySelector('{Leaving}')", null, new() { PollingInterval = 20 }).WaitAsync(TestContext.Current.CancellationToken);
        await stage.NextAsync();
        var leaving = await stage.Page.EvaluateAsync<string>($"() => {{ const g = getComputedStyle(document.querySelector('#t > {Leaving} .m')); return [g.display, g.gridTemplateColumns.split(' ').length, document.head.querySelectorAll('style[data-aioros-style]').length].join(' ') }}");
        await stage.Page.EvaluateAsync("() => document.getAnimations().forEach(a => a.finish())");
        await stage.Page.WaitForFunctionAsync($"() => !document.querySelector('{Leaving}')", null, new() { PollingInterval = 20 }).WaitAsync(TestContext.Current.CancellationToken);
        var after = await stage.Page.EvaluateAsync<string>("() => [[...document.styleSheets].some(s => [...s.cssRules].some(r => r.selectorText === '.m')), getComputedStyle(document.querySelector('#c .w')).display].join(' ')");

        Assert.Equal("grid 2 1", leaving);
        Assert.Equal("false flex", after);
    }

    /// <summary>A page that shows one markup per step, each post moving to the next, in Chromium with the transition module loaded.</summary>
    private sealed class Stage(WebApplication app, IPlaywright playwright, IBrowser browser, IPage page, Steps steps) : IAsyncDisposable
    {
        public IPage Page => page;

        private static string Address(WebApplication app) => app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();

        public static Task<Stage> StartAsync(ReducedMotion motion, params string[] markups) => StartAsync(motion, [], markups);

        /// <summary>Starts the stage with the rule set each step contributes to the page under one key, as a slot renderer's styles are.</summary>
        public static async Task<Stage> StartAsync(ReducedMotion motion, ImmutableArray<string?> styles, params string[] markups)
        {
            var steps = new Steps(markups);
            var site = new Site();
            site.Engine.Command = _ =>
            {
                steps.Index++;
                return ValueTask.CompletedTask;
            };
            site.Engine.Plan = new RenderPlan([], [
                .. styles.Select(static (css, step) => css is null ? null : new ConditionNode(model => ((Steps)model!).Index == step, [new PageStyleNode("cal", css)])).OfType<IPlanNode>(),
                new LiteralNode("<button id=\"next\">Next</button><i id=\"step\" data-n=\""), new ValueNode(static model => ((Steps)model!).Index),
                new LiteralNode("\"></i>"), new ValueNode(static model => ((Steps)model!).Markup, Raw: true),
            ], []);
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddHttpContextAccessor();
            var app = builder.Build();
            app.MapAiorosPages([new PageDefinition("/transition", "Pages/transition/Page.axaml", _ => steps, [])]);
            await app.StartAsync(TestContext.Current.CancellationToken);
            var playwright = await Playwright.CreateAsync();
            var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
            var page = await browser.NewPageAsync(new() { ReducedMotion = motion });
            var devtools = await page.Context.NewCDPSessionAsync(page);
            await devtools.SendAsync("Animation.enable");
            await devtools.SendAsync("Animation.setPlaybackRate", new Dictionary<string, object> { ["playbackRate"] = 0 });
            var module = page.WaitForResponseAsync(response => response.Url.Contains(TransitionScript.Prefix, StringComparison.Ordinal));
            await page.GotoAsync(Address(app) + "/transition");
            await module.WaitAsync(TestContext.Current.CancellationToken);
            await page.EvaluateAsync("u => import(u).then(() => 0)", TransitionScript.Path);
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
        public string Title => "Transition";

        public int Index { get; set; }

        public string Markup => markups[Math.Min(Index, markups.Length - 1)];
    }
}
