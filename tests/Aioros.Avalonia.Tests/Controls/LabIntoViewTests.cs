using Aioros.Pages;
using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Targets.Ssr.Pages;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Playwright;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class LabIntoViewTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "LAYOUT-130")]
    public async Task AnElementThePagesCodeBringsIntoViewIsBroughtIntoTheBrowsersViewAsync()
    {
        var hall = new Hall();
        await using var app = await PageServer.StartServedAsync(fixture, PageServer.Page("/hall", "IntoView", _ => hall));
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 600, Height = 700 } });
        await page.GotoAsync(PageServer.Address(app) + "/hall");
        var offsets = new List<string>();
        foreach (var pick in new[] { 7, 0, 2 })
        {
            await page.Locator("[role=radiogroup] label").Nth(pick).ClickAsync();
            await page.WaitForFunctionAsync($"() => !document.querySelector('form[aria-busy=\"true\"]') && document.querySelector('[aria-label=\"w{pick}\"]')?.closest('[data-aioros-into-view]')");
            await page.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");
            offsets.Add(await page.EvaluateAsync<string>("() => { const s = [...document.querySelectorAll('*')].find(e => e.scrollWidth > e.clientWidth + 1 && getComputedStyle(e).overflowX == 'auto'); return s.clientWidth + ':' + s.scrollLeft; }"));
        }

        Assert.Equal(["600:1800", "600:0", "600:300"], offsets);
    }

    [Fact]
    [Trait("AC", "ENGINE-600")]
    public async Task APostWhoseHandlersBringAnElementIntoViewIsAnsweredWithItMarkedAsync()
    {
        foreach (var layouts in new[] { ImmutableArray<LayoutDefinition>.Empty, [new LayoutDefinition("Pages/PlainShell/Layout.axaml", static _ => null)] })
        {
            var model = new Hall();
            await using var app = await PageServer.StartPlannedAsync(fixture, fixture.Engine, new PageDefinition("/outline", "Pages/Outline/Page.axaml", _ => model, layouts));
            using var client = app.GetTestClient();
            var written = await client.GetStringAsync(new Uri("/outline", UriKind.Relative), TestContext.Current.CancellationToken);
            var list = Regex.Match(written, "type=\"radio\"[^>]*name=\"([^\"]+)\"").Groups[1].Value;

            var picked = await PostAsync(client, PostedForms.Of(written).SetItem(list, "5"));
            var kept = await PostAsync(client, PostedForms.Of(picked).SetItem(list, "5"));

            Assert.DoesNotContain("data-aioros-into-view", written, StringComparison.Ordinal);
            Assert.Equal(5, model.Picked);
            Assert.Matches("aria-label=\"w5\"[^>]*data-aioros-into-view|data-aioros-into-view[^>]*aria-label=\"w5\"|data-aioros-into-view[^>]*><div aria-label=\"w5\"", picked);
            Assert.All(Regex.Matches(picked, "<[^<]*data-aioros-into-view[^>]*>(?:<div aria-label=\"(w[0-9])\")?").Select(static mark => Regex.Match(mark.Value, "aria-label=\"(w[0-9])\"").Groups[1].Value), static label => Assert.Equal("w5", label));
            Assert.DoesNotContain("data-aioros-into-view", kept, StringComparison.Ordinal);
        }
    }

    [Fact]
    [Trait("AC", "ENGINE-601")]
    public async Task ACommandWhoseCodeBringsAnElementIntoViewIsAnsweredWithItsOwnRenderAsync()
    {
        var loads = 0;
        var loader = new LoaderDefinition((_, _, _) => ValueTask.FromResult(new LoaderOutcome(Interlocked.Increment(ref loads))), static (_, _) => new Hall());
        await using var app = await PageServer.StartPlannedAsync(fixture, fixture.Engine, new PageDefinition("/outline", "Pages/Outline/Page.axaml", static _ => null, []) { Loader = loader });
        using var client = app.GetTestClient();
        var written = await client.GetStringAsync(new Uri("/outline", UriKind.Relative), TestContext.Current.CancellationToken);
        var button = Regex.Match(written, "<button[^>]*name=\"(_btn)\" value=\"([^\"]+)\"[^>]*>Last<");

        var pressed = await PostAsync(client, PostedForms.Of(written).SetItem(button.Groups[1].Value, button.Groups[2].Value));

        Assert.True(button.Success);
        Assert.Equal(1, Volatile.Read(ref loads) - 1);
        Assert.Matches("aria-label=\"w7\"[^>]*data-aioros-into-view|data-aioros-into-view[^>]*aria-label=\"w7\"|data-aioros-into-view[^>]*><div aria-label=\"w7\"", pressed);
    }

    private static async Task<string> PostAsync(HttpClient client, ImmutableDictionary<string, string> form)
    {
        using var content = new FormUrlEncodedContent(form);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/outline", UriKind.Relative)) { Content = content };
        request.Headers.Add("X-Aioros-Navigation", "1");
        using var answer = await client.SendAsync(request, TestContext.Current.CancellationToken);
        return await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }
}
