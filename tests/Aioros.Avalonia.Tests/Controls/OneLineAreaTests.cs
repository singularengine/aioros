using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Pages;
using Microsoft.Playwright;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class OneLineAreaTests(EngineFixture fixture)
{
    [Fact(Timeout = 120_000)]
    [Trait("AC", "TEXT-258")]
    public async Task AOneLineTextAreaTakesNoLineBreakAndSubmitsOnEnterAsync()
    {
        var box = new MessageBox();
        await using var app = await PageServer.StartServedAsync(fixture, new PageDefinition("/notes", "Pages/LineNotes/Page.axaml", _ => box, []));
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var context = await browser.NewContextAsync();
        await context.GrantPermissionsAsync(["clipboard-read", "clipboard-write"], new() { Origin = PageServer.Address(app) });
        var page = await context.NewPageAsync();
        await page.GotoAsync(PageServer.Address(app) + "/notes");
        var area = page.Locator("textarea[data-aioros-line]");

        await area.ClickAsync();
        await page.Keyboard.TypeAsync("uno");
        await page.RunAndWaitForResponseAsync(() => page.Keyboard.PressAsync("Enter"), static response => response.Request.Method == "POST");
        await page.WaitForFunctionAsync("() => !document.querySelector('form').hasAttribute('aria-busy')", null, new() { PollingInterval = 10 }).WaitAsync(TestContext.Current.CancellationToken);
        await area.ClickAsync();
        await page.Keyboard.TypeAsync("dos");
        await page.EvaluateAsync("() => navigator.clipboard.writeText('tres\\ncuatro')");
        await page.Keyboard.PressAsync("Control+V");
        var pasted = await area.InputValueAsync();
        await page.RunAndWaitForResponseAsync(() => page.Keyboard.PressAsync("Shift+Enter"), static response => response.Request.Method == "POST");
        await page.WaitForFunctionAsync("() => !document.querySelector('form').hasAttribute('aria-busy')", null, new() { PollingInterval = 10 }).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal("dostres", pasted);
        Assert.Equal(["uno", "dostres"], box.Sent);
        Assert.DoesNotContain('\n', await area.InputValueAsync());
    }
}
