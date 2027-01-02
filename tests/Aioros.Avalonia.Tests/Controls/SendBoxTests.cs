using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Pages;
using Microsoft.Playwright;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class SendBoxTests(EngineFixture fixture)
{
    [Theory(Timeout = 120_000)]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("AC", "SSR-1020")]
    public async Task ASendBoxIsEmptiedAfterEverySendAsync(bool live)
    {
        var box = new MessageBox();
        await using var app = await PageServer.StartServedAsync(fixture, new PageDefinition("/messages", "Pages/Messages/Page.axaml", _ => box, [], Live: live));
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync();
        await page.GotoAsync(PageServer.Address(app) + "/messages");
        var shown = new List<string>();
        string[] words = ["uno", "dos", "tres", "cuatro", "cinco", "seis"];

        for (var i = 0; i < words.Length; i++)
        {
            await page.ClickAsync("textarea");
            await page.Keyboard.TypeAsync(words[i]);
            await page.RunAndWaitForResponseAsync(() => i < 3 ? page.Keyboard.PressAsync("Enter") : page.ClickAsync("button:has-text('Send')"), static response => response.Request.Method == "POST");
            await page.WaitForFunctionAsync("() => !document.querySelector('form').hasAttribute('aria-busy')", null, new() { PollingInterval = 10 }).WaitAsync(TestContext.Current.CancellationToken);
            shown.Add(await page.EvaluateAsync<string>("() => { const t = document.querySelector('textarea'); return t.value + '|' + (document.activeElement === t); }"));
        }

        Assert.Equal(words, box.Sent);
        Assert.Equal(["|true", "|true", "|true", "|false", "|false", "|false"], shown);
    }
}
