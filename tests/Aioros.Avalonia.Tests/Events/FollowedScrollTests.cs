using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Microsoft.Playwright;

namespace Aioros.Avalonia.Tests.Events;

public sealed class FollowedScrollTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "HANDLERS-23")]
    public async Task AViewerThePagesCodeKeepsAtAnothersOffsetFollowsItInTheBrowserAsync()
    {
        await using var app = await PageServer.StartServedAsync(fixture, PageServer.Page("/strand", "Strand", _ => new Strand()));
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 600, Height = 400 } });
        await page.GotoAsync(PageServer.Address(app) + "/strand");
        const string Offsets = "() => { const g = document.querySelector('[data-aioros-follows]'), s = document.querySelector('[data-aioros-leads]'); return [s.scrollTop, g.scrollTop, g.scrollLeft].join(','); }";
        await page.WaitForFunctionAsync("() => document.querySelector('[data-aioros-leads]')?.scrollTop === 200");
        await page.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");
        var loaded = await page.EvaluateAsync<string>(Offsets);
        await page.EvaluateAsync("() => { document.querySelector('[data-aioros-leads]').scrollTop = 400; }");
        await page.WaitForFunctionAsync("() => document.querySelector('[data-aioros-follows]').scrollTop === 400");
        var scrolled = await page.EvaluateAsync<string>(Offsets);

        Assert.Equal("200,200,0", loaded);
        Assert.Equal("400,400,0", scrolled);
    }
}
