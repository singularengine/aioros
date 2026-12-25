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

public sealed class CopiedTextTests
{
    private const string Body = """<button type="submit" name="_btn" value="0|">Copy address</button><button type="submit" name="_btn" value="1|">Note</button>""";

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-881")]
    public async Task TheTextAPostsCodeCopiedReachesTheVisitorsClipboardAsync()
    {
        var site = new Site();
        site.Engine.Plan = new RenderPlan([], [new LiteralNode(Body)], []);
        site.Engine.Command = _ =>
        {
            var copies = site.Engine.Posted!["_btn"] == "0|";
            site.Engine.Outcome = new PostOutcome(PostStatus.Rendered, FakeEngine.Page(reusable: false) with { Plan = new RenderPlan([], [new LiteralNode(Body + (copies ? "<p id=\"copied\">Copied</p>" : "<p id=\"noted\">Noted</p>"))], []) })
            {
                Copied = copies ? "relay-7@mail.test, «Ops» & co" : null,
            };
            return ValueTask.CompletedTask;
        };
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddHttpContextAccessor();
        await using var app = builder.Build();
        app.MapAiorosPages([new PageDefinition("/relay", "Pages/relay/Page.axaml", _ => new Relay(), [])]);
        await app.StartAsync(TestContext.Current.CancellationToken);
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var context = await browser.NewContextAsync();
        await context.GrantPermissionsAsync(["clipboard-read", "clipboard-write"], new() { Origin = address });
        var page = await context.NewPageAsync();
        var bound = TestContext.Current.CancellationToken;
        await page.GotoAsync(address + "/relay");
        await page.EvaluateAsync("() => navigator.clipboard.writeText('before')");

        await page.ClickAsync("text=Note");
        await page.WaitForSelectorAsync("#noted").WaitAsync(bound);
        var untouched = await page.EvaluateAsync<string>("() => navigator.clipboard.readText()");
        var copiedAnswer = page.WaitForResponseAsync(response => response.Request.Method == "POST");
        await page.ClickAsync("text=Copy address");
        var header = (await copiedAnswer).Headers.GetValueOrDefault("x-aioros-copy");
        await page.WaitForSelectorAsync("#copied").WaitAsync(bound);
        await page.WaitForFunctionAsync("() => navigator.clipboard.readText().then(t => t !== 'before')").WaitAsync(bound);
        var copied = await page.EvaluateAsync<string>("() => navigator.clipboard.readText()");

        Assert.Equal("before", untouched);
        Assert.NotNull(header);
        Assert.Equal("relay-7@mail.test, «Ops» & co", copied);
    }

    private sealed class Relay : IPageModel
    {
        public string Title => "Relay";
    }
}
