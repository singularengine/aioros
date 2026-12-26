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

public sealed class QueuedChoiceScriptTests
{
    private static readonly RenderPlan Plan = new([], [
        new LiteralNode("<div data-change><input type=\"radio\" name=\"f0\" value=\"a\"><input type=\"radio\" name=\"f0\" value=\"b\"><input type=\"radio\" name=\"f0\" value=\"c\"></div>"),
    ], []);

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-902")]
    public async Task AChoiceAPagesScriptGivesAValueWhileAPostIsInFlightIsPostedWithThatValueAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var site = new Site();
        var posted = new List<string>();
        var entered = new TaskCompletionSource();
        var gate = new TaskCompletionSource();
        site.Engine.Plan = Plan;
        site.Engine.Fields = true;
        site.Engine.Command = async _ =>
        {
            posted.Add(site.Engine.Posted!["f0"]);
            if (posted.Count == 1)
            {
                entered.SetResult();
                await gate.Task;
            }
        };
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddHttpContextAccessor();
        await using var app = builder.Build();
        app.MapAiorosPages([new PageDefinition("/cells", "Pages/cells/Page.axaml", _ => new Cells(), [])]);
        await app.StartAsync(cancellationToken);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync();
        const string Choose = "([index, value]) => { const radio = document.querySelectorAll('input[name=f0]')[index]; radio.checked = true; radio.value = value; radio.dispatchEvent(new Event('change', { bubbles: true })); }";

        await page.GotoAsync(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First() + "/cells");
        var first = page.WaitForResponseAsync(response => response.Request.Method == "POST");
        await page.EvaluateAsync(Choose, new object[] { 1, "b,1" });
        await entered.Task.WaitAsync(cancellationToken);
        await page.EvaluateAsync(Choose, new object[] { 2, "c,2" });
        gate.SetResult();
        await first.WaitAsync(cancellationToken);
        await page.WaitForFunctionAsync("() => !document.querySelector('form').hasAttribute('aria-busy')").WaitAsync(cancellationToken);
        var values = await page.EvalOnSelectorAllAsync<string[]>("input[name=f0]", "radios => radios.map(radio => radio.value)");

        Assert.Equal(["b,1", "c,2"], posted);
        Assert.Equal(["a", "b", "c"], values);
    }

    private sealed class Cells : IPageModel
    {
        public string Title => "Cells";
    }
}
