using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Documents;
using Aioros.Targets.Ssr.Hosting;
using Microsoft.Playwright;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>A compiled page in Chromium: its texts with the bounds of their lines, as the compatibility bench reads them, and its tab order.</summary>
internal static class BrowserLayout
{
    private const string FontRoot = "https://fonts.aioros.test";

    private const string Texts = """
        () => {
          const out = [], walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT)
          for (let node = walker.nextNode(); node; node = walker.nextNode()) {
            if (!node.textContent.trim()) continue
            const range = document.createRange()
            range.selectNodeContents(node)
            const rects = [...range.getClientRects()].filter(rect => rect.width > 0 && rect.height > 0)
            if (!rects.length) continue
            const left = Math.min(...rects.map(r => r.left)), top = Math.min(...rects.map(r => r.top))
            out.push([node.textContent.trim(), left, top, Math.max(...rects.map(r => r.right)) - left, Math.max(...rects.map(r => r.bottom)) - top].join('\t'))
          }
          return out.join('\n')
        }
        """;

    public static Task<ImmutableArray<LaidOutText>> TextsAsync(CompiledPage page, int width, int height) => TextsAsync(page, EngineFixture.Body(page), width, height);

    /// <summary>The texts of a body the page's plan wrote for a model, laid out with the page's styles.</summary>
    public static Task<ImmutableArray<LaidOutText>> TextsAsync(CompiledPage page, string body, int width, int height) => TextsAsync(page, body, width, height, []);

    /// <summary>The texts of a body the page's plan wrote for a model, laid out with the page's styles and the given modules of the framework's script, once they ran and a frame was laid out.</summary>
    public static async Task<ImmutableArray<LaidOutText>> TextsAsync(CompiledPage page, string body, int width, int height, IEnumerable<ReadOnlyMemory<byte>> modules)
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var tab = await WithFontsAsync(await browser.NewPageAsync(new() { ViewportSize = new() { Width = width, Height = height } }));
        await ShowAsync(tab, Document(page, body));
        foreach (var module in modules)
        {
            await tab.AddScriptTagAsync(new() { Content = Encoding.UTF8.GetString(module.Span), Type = "module" });
            await tab.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");
        }

        var texts = await tab.EvaluateAsync<string>(Texts);
        return [.. texts.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Split('\t')).Select(cells => new LaidOutText(cells[0], Number(cells[1]), Number(cells[2]), Number(cells[3]), Number(cells[4])))];
    }

    /// <summary>The text of each element Tab moves the focus to, starting from the element a selector finds.</summary>
    public static async Task<ImmutableArray<string>> TabsAsync(CompiledPage page, string start, int presses)
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var tab = await WithFontsAsync(await browser.NewPageAsync());
        await ShowAsync(tab, Document(page));
        await tab.FocusAsync(start);
        var focused = new List<string>();
        for (var press = 0; press < presses; press++)
        {
            await tab.Keyboard.PressAsync("Tab");
            focused.Add(await tab.EvaluateAsync<string>("() => document.activeElement === document.body ? 'body' : document.activeElement.textContent.trim()"));
        }

        return [.. focused];
    }

    /// <summary>What a script returns about the page laid out in Chromium at a viewport size.</summary>
    public static Task<string> EvaluateAsync(CompiledPage page, int width, int height, string script) => EvaluateAsync(page, EngineFixture.Body(page), width, height, script);

    /// <summary>What a script returns about a body of the page, written for its models, laid out in Chromium at a viewport size.</summary>
    public static async Task<string> EvaluateAsync(CompiledPage page, string body, int width, int height, string script)
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var tab = await WithFontsAsync(await browser.NewPageAsync(new() { ViewportSize = new() { Width = width, Height = height } }));
        await ShowAsync(tab, Document(page, body));
        return await tab.EvaluateAsync<string>(script);
    }

    /// <summary>What a script returns about the page laid out in Chromium at a viewport size, once an element was clicked and a condition holds.</summary>
    public static async Task<string> ClickAndEvaluateAsync(CompiledPage page, int width, int height, string selector, string until, string script)
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var tab = await WithFontsAsync(await browser.NewPageAsync(new() { ViewportSize = new() { Width = width, Height = height } }));
        await ShowAsync(tab, Document(page));
        await tab.ClickAsync(selector);
        await tab.WaitForFunctionAsync(until, null, new() { PollingInterval = 20, Timeout = 10000 });
        return await tab.EvaluateAsync<string>(script);
    }

    /// <summary>
    /// Runs steps on the page laid out in Chromium at a viewport size, with the browser's clock installed for the steps to
    /// move by hand and the given modules of the framework's script loaded into it.
    /// </summary>
    public static async Task<T> ClockedAsync<T>(CompiledPage page, int width, int height, IEnumerable<ReadOnlyMemory<byte>> modules, Func<IPage, Task<T>> steps)
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var tab = await WithFontsAsync(await browser.NewPageAsync(new() { ViewportSize = new() { Width = width, Height = height } }));
        await tab.Clock.InstallAsync(new() { TimeDate = DateTime.UnixEpoch });
        await tab.Clock.PauseAtAsync(DateTime.UnixEpoch.AddMilliseconds(1024));
        await ShowAsync(tab, Document(page));
        foreach (var module in modules)
        {
            await tab.AddScriptTagAsync(new() { Content = Encoding.UTF8.GetString(module.Span), Type = "module" });
        }

        return await steps(tab);
    }

    /// <summary>The page laid out in Chromium at a viewport size, as a PNG.</summary>
    public static Task<byte[]> ScreenshotAsync(CompiledPage page, int width, int height) => ScreenshotAsync(page, EngineFixture.Body(page), width, height);

    /// <summary>A body of the page, written for its models, laid out in Chromium at a viewport size, as a PNG.</summary>
    public static async Task<byte[]> ScreenshotAsync(CompiledPage page, string body, int width, int height)
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox", "--force-color-profile=srgb"] });
        var tab = await WithFontsAsync(await browser.NewPageAsync(new() { ViewportSize = new() { Width = width, Height = height } }));
        await ShowAsync(tab, Document(page, body));
        return await tab.ScreenshotAsync();
    }

    /// <summary>A body of the page, written for its models, laid out in Chromium at a viewport size with the given modules of the framework's script loaded into it and run for two frames, as a PNG.</summary>
    public static async Task<byte[]> ScriptedScreenshotAsync(CompiledPage page, string body, int width, int height, IEnumerable<ReadOnlyMemory<byte>> modules)
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox", "--force-color-profile=srgb"] });
        var tab = await WithFontsAsync(await browser.NewPageAsync(new() { ViewportSize = new() { Width = width, Height = height } }));
        await ShowAsync(tab, Document(page, body));
        foreach (var module in modules)
        {
            await tab.AddScriptTagAsync(new() { Content = Encoding.UTF8.GetString(module.Span), Type = "module" });
        }

        await tab.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");
        return await tab.ScreenshotAsync();
    }

    /// <summary>
    /// The page laid out in Chromium at a viewport size, as a PNG, opened from an origin that answers the framework's image
    /// addresses (<c>/_aioros/images/…</c>) with the app's files, as the web host serves them, with the given modules of the
    /// framework's script loaded into it.
    /// </summary>
    public static async Task<byte[]> ServedScreenshotAsync(CompiledPage page, int width, int height, IEnumerable<ReadOnlyMemory<byte>>? modules = null)
    {
        const string Origin = "https://app.aioros.test";
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox", "--force-color-profile=srgb"] });
        var tab = await WithFontsAsync(await browser.NewPageAsync(new() { ViewportSize = new() { Width = width, Height = height } }));
        var document = Document(page);
        await tab.RouteAsync(Origin + "/**", async route =>
        {
            var path = new Uri(route.Request.Url).AbsolutePath;
            if (path == "/")
            {
                await route.FulfillAsync(new() { Body = document, ContentType = "text/html" });
                return;
            }

            var parts = path.Split('/', 5);
            var image = parts.Length == 5 && path.StartsWith("/_aioros/images/", StringComparison.Ordinal)
                ? await global::Aioros.Avalonia.Hosting.AvaloniaResourceFiles.ReadImageAsync(parts[3], Uri.UnescapeDataString(parts[4].Split('/', 2)[0]), Uri.UnescapeDataString(parts[4].Split('/', 2)[1]), new Uri(route.Request.Url).Query, CancellationToken.None)
                : null;
            await (image is { } served ? route.FulfillAsync(new() { BodyBytes = served.Bytes, ContentType = served.ContentType }) : route.FulfillAsync(new() { Status = 404 }));
        });
        await tab.GotoAsync(Origin + "/");
        foreach (var module in modules ?? [])
        {
            await tab.AddScriptTagAsync(new() { Content = Encoding.UTF8.GetString(module.Span), Type = "module" });
        }

        await tab.EvaluateAsync("""
            () => {
              const urls = new Set([...document.querySelectorAll('*')].flatMap(e => [...getComputedStyle(e).backgroundImage.matchAll(/url\("?([^")]+)"?\)/g)].map(m => m[1]))
                .concat([...document.querySelectorAll('img')].map(i => i.src), [...document.querySelectorAll('image')].map(i => i.href.baseVal)))
              return Promise.all([document.fonts.ready, ...[...urls].map(u => { const i = new Image(); i.src = u; return i.decode().catch(() => 0) })]).then(() => true)
            }
            """);
        await tab.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");
        return await tab.ScreenshotAsync();
    }

    /// <summary>The page as the web target writes it, its base styles and the page's own around its body.</summary>
    private static string Document(CompiledPage page) => Document(page, EngineFixture.Body(page));

    private static string Document(CompiledPage page, string body)
    {
        var parts = DocumentParts.For(page, new SsrOptions { HeadCss = WebFonts.Css(FontRoot) }, live: false);
        return "<!doctype html><html lang=\"en\">" + Encoding.UTF8.GetString(parts.Head) + "Layout" + Encoding.UTF8.GetString(parts.AfterTitle)
            + Encoding.UTF8.GetString(parts.Css) + Encoding.UTF8.GetString(parts.Start) + Encoding.UTF8.GetString(DocumentParts.BodyOpen)
            + body + Encoding.UTF8.GetString(parts.Tail);
    }

    /// <summary>Whether an element is shown, and its box, in a post's answer laid out in Chromium with JavaScript on or off.</summary>
    public static async Task<(bool Visible, Microsoft.Playwright.LocatorBoundingBoxResult? Box)> ShownAsync(CompiledPage page, string body, bool javaScript, string selector)
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        await using var context = await browser.NewContextAsync(new() { JavaScriptEnabled = javaScript, ViewportSize = new() { Width = 800, Height = 600 } });
        var tab = await WithFontsAsync(await context.NewPageAsync());
        await ShowAsync(tab, Document(page, body));
        return (await tab.IsVisibleAsync(selector), await tab.Locator(selector).BoundingBoxAsync());
    }

    /// <summary>
    /// A tab that is answered the framework's Inter files, as the web target serves them, so the web lays its texts out in the
    /// font the desktop draws with rather than in whatever font the machine falls back to.
    /// </summary>
    /// <summary>A tab of <paramref name="browser"/> showing a body the page's plan wrote, laid out with the page's styles and fonts.</summary>
    public static async Task<IPage> ShowAsync(IBrowser browser, CompiledPage page, string body, BrowserNewPageOptions options)
    {
        ArgumentNullException.ThrowIfNull(browser);
        var tab = await WithFontsAsync(await browser.NewPageAsync(options));
        await ShowAsync(tab, Document(page, body));
        return tab;
    }

    private static async Task<IPage> WithFontsAsync(IPage tab)
    {
        await tab.RouteAsync(FontRoot + "/**", async route =>
        {
            var file = await WebFonts.ReadAsync(route.Request.Url[(FontRoot.Length + 1)..], CancellationToken.None);
            await (file is null
                ? route.FulfillAsync(new() { Status = 404 })
                : route.FulfillAsync(new() { BodyBytes = file, ContentType = "font/woff2", Headers = new Dictionary<string, string>(StringComparer.Ordinal) { ["Access-Control-Allow-Origin"] = "*" } }));
        });
        return tab;
    }

    private static async Task ShowAsync(IPage tab, string document)
    {
        await tab.SetContentAsync(document);
        await tab.EvaluateAsync("() => document.fonts.ready.then(() => true)");
    }

    private static double Number(string text) => double.Parse(text, CultureInfo.InvariantCulture);
}
