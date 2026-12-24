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

public sealed class DismissScriptTests
{
    [Fact]
    [Trait("AC", "SSR-533")]
    public async Task EscapeClosesTheOpenPaneAroundTheFocusAsync()
    {
        var model = new Panes();
        var site = new Site();
        site.Engine.Command = _ =>
        {
            model.Inner = site.Engine.Posted?.ContainsKey("f0") == true;
            model.Answers++;
            return ValueTask.CompletedTask;
        };
        site.Engine.Plan = new RenderPlan([], [
            new LiteralNode("<i id=\"answers\" data-n=\""), new ValueNode(static m => ((Panes)m!).Answers),
            new LiteralNode("\"></i><div><label data-aioros-dismiss><input type=\"checkbox\" hidden id=\"oc\" checked></label><aside><button type=\"button\" id=\"ob\">O</button></aside><div>"),
            new LiteralNode("<div><label data-aioros-dismiss data-change><input type=\"checkbox\" hidden id=\"ic\" name=\"f0\""), new ConditionNode(static m => ((Panes)m!).Inner, [new LiteralNode(" checked")]),
            new LiteralNode("></label><aside><button type=\"button\" id=\"ib\">I</button></aside><div>Inner</div></div></div></div>"),
            new LiteralNode("<div><label data-aioros-dismiss><input type=\"checkbox\" hidden id=\"tc\" checked></label><aside><button type=\"button\" id=\"tb\">T</button></aside></div><button type=\"button\" id=\"away\">Away</button>"),
        ], []);
        await using var app = await HostAsync(site, model);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync();
        await page.GotoAsync(Address(app) + "/panes");
        var posts = new List<string>();
        page.Request += (_, request) =>
        {
            if (request.Method == "POST")
            {
                posts.Add(Uri.UnescapeDataString(request.PostData ?? string.Empty));
            }
        };
        await page.EvaluateAsync("() => document.getElementById('tb').addEventListener('keydown', e => e.preventDefault())");
        const string State = "() => ['oc', 'ic', 'tc'].map(id => document.getElementById(id).checked).join()";
        async Task<string> EscapeAsync(string focus)
        {
            await page.FocusAsync(focus);
            await page.Keyboard.PressAsync("Escape");
            return await page.EvaluateAsync<string>(State);
        }

        var away = await EscapeAsync("#away");
        var handled = await EscapeAsync("#tb");
        var inner = await EscapeAsync("#ib");
        await page.WaitForFunctionAsync("() => document.getElementById('answers').dataset.n === '1' && !document.querySelector('form').hasAttribute('aria-busy')", null, new() { PollingInterval = 20 }).WaitAsync(TestContext.Current.CancellationToken);
        var answered = await page.EvaluateAsync<string>(State);
        var outer = await EscapeAsync("#ib");

        Assert.Equal(("true,true,true", "true,true,true"), (away, handled));
        Assert.Equal(("true,false,true", "true,false,true", "false,false,true"), (inner, answered, outer));
        Assert.Single(posts);
        Assert.Contains("_chg=0", posts[0], StringComparison.Ordinal);
        Assert.DoesNotContain("f0=", posts[0], StringComparison.Ordinal);
        Assert.False(model.Inner);
    }

    private static string Address(WebApplication app) => app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();

    private static async Task<WebApplication> HostAsync(Site site, Panes model)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddHttpContextAccessor();
        var app = builder.Build();
        app.MapAiorosPages([new PageDefinition("/panes", "Pages/panes/Page.axaml", _ => model, [])]);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private sealed class Panes : IPageModel
    {
        public string Title => "Panes";

        public bool Inner { get; set; } = true;

        public int Answers { get; set; }
    }
}
