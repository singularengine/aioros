using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Microsoft.Playwright;

namespace Aioros.Avalonia.Tests.Events;

public sealed class HandledScriptTests(EngineFixture fixture)
{
    private const string Shown = "name => getComputedStyle(document.querySelector(`[aria-label=\"${name}\"]`)).opacity === '1'";

    private const string Idle = "() => !document.querySelector('form[aria-busy=\"true\"]')";

    private const string Frames = "() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))";

    [Fact]
    [Trait("AC", "HANDLERS-11")]
    public async Task SectionsAPagesCodeRevealsBecomeVisibleAsTheyScrollIntoViewAsync()
    {
        await using var app = await PageServer.StartServedAsync(fixture, PageServer.Page("/reveal", "Reveal", static _ => null));
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await LaunchAsync(playwright);
        var page = await browser.NewPageAsync();
        var (posts, flying, most) = (0, 0, 0);
        page.Request += (_, request) =>
        {
            if (request.Method == "POST")
            {
                posts++;
                most = Math.Max(most, ++flying);
            }
        };
        page.RequestFinished += (_, request) => flying -= request.Method == "POST" ? 1 : 0;

        await page.GotoAsync(PageServer.Address(app) + "/reveal");
        var hidden = await page.EvaluateAsync<bool>("() => ['s1', 's2', 's3'].every(name => getComputedStyle(document.querySelector(`[aria-label=\"${name}\"]`)).opacity === '0')");
        foreach (var name in new[] { "s1", "s2", "s3" })
        {
            await page.Locator($"[aria-label=\"{name}\"]").ScrollIntoViewIfNeededAsync();
            await page.WaitForFunctionAsync(Shown, name);
        }

        await page.WaitForFunctionAsync("() => !document.querySelector('[data-aioros-events*=\"v\"]') && !document.querySelector('form[aria-busy=\"true\"]')");
        var settled = posts;
        await page.EvaluateAsync("() => window.scrollTo(0, 0)");
        await page.EvaluateAsync(Frames);
        await page.EvaluateAsync("() => window.scrollTo(0, document.body.scrollHeight)");
        await page.EvaluateAsync(Frames);

        Assert.True(hidden);
        Assert.InRange(settled, 3, 9);
        Assert.Equal(1, most);
        Assert.Equal(settled, posts);
    }

    [Fact]
    [Trait("AC", "HANDLERS-12")]
    public async Task ADragReorderOfAListPostsOnceAndReordersOnTheServerAsync()
    {
        var model = new Handling();
        await using var app = await PageServer.StartServedAsync(fixture, PageServer.Page("/queue", "Queue", _ => model));
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await LaunchAsync(playwright);
        var page = await browser.NewPageAsync();
        var posted = new List<string>();
        page.Request += (_, request) =>
        {
            if (request.Method == "POST")
            {
                posted.Add(request.PostData ?? string.Empty);
            }
        };

        await page.GotoAsync(PageServer.Address(app) + "/queue");
        var grip = (await page.Locator("[aria-label=\"c\"] [data-aioros-events=\"g\"]").BoundingBoxAsync())!;
        var row = (await page.Locator("[aria-label=\"a\"]").BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(grip.X + grip.Width / 2, grip.Y + grip.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(grip.X + grip.Width / 2, grip.Y + grip.Height / 2 - 10, new() { Steps = 2 });
        await page.Mouse.MoveAsync(row.X + 60, row.Y + 20, new() { Steps = 8 });
        await page.Mouse.UpAsync();
        await page.WaitForFunctionAsync("() => !document.querySelector('form[aria-busy=\"true\"]') && document.querySelector('[aria-label]').getAttribute('aria-label') === 'c'");
        var order = await page.EvaluateAsync<string>("() => [...document.querySelectorAll('[aria-label]')].map(e => e.getAttribute('aria-label') + ' ' + e.textContent.trim()).join(',')");

        var post = Assert.Single(posted);
        Assert.Contains("_evt=", post, StringComparison.Ordinal);
        Assert.Contains("%7Cg%7C", post, StringComparison.Ordinal);
        Assert.Equal(["c", "a", "b"], model.Tracks.Select(static track => track.Id));
        Assert.Equal("c Gamma,a Alpha,b Beta", order);
    }

    [Fact]
    [Trait("AC", "HANDLERS-19")]
    public async Task ADragPostsOnceEachTimeTheTargetUnderThePointerChangesAsync()
    {
        var model = new Handling();
        await using var app = await PageServer.StartServedAsync(fixture, PageServer.Page("/handled", "Handled", _ => model));
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await LaunchAsync(playwright);
        var page = await browser.NewPageAsync();
        var posted = new List<string>();
        page.Request += (_, request) =>
        {
            if (request.Method == "POST" && System.Net.WebUtility.UrlDecode(request.PostData ?? string.Empty).Split('&').FirstOrDefault(static field => field.StartsWith("_evt=", StringComparison.Ordinal)) is { } posting)
            {
                posted.Add(posting[5..]);
            }
        };

        await page.GotoAsync(PageServer.Address(app) + "/handled");
        var rows = page.Locator("[data-aioros-events=\"oh\"]");
        await page.Locator("button").Last.ScrollIntoViewIfNeededAsync();
        await page.WaitForFunctionAsync("() => !document.querySelector('[data-aioros-events=\"v\"]') && !document.querySelector('form[aria-busy=\"true\"]')");
        var grip = (await page.Locator("[data-aioros-events=\"g\"]").Nth(2).BoundingBoxAsync())!;
        var (second, first) = ((await rows.Nth(1).BoundingBoxAsync())!, (await rows.Nth(0).BoundingBoxAsync())!);
        await page.Mouse.MoveAsync(grip.X + grip.Width / 2, grip.Y + grip.Height / 2);
        await page.Mouse.DownAsync();
        foreach (var (x, y, steps) in new[] { (grip.X + 40, grip.Y + grip.Height / 2, 6), (grip.X + 80, grip.Y + grip.Height / 2, 6), (second.X + 60, second.Y + 20, 12), (first.X + 60, first.Y + 20, 12) })
        {
            await page.Mouse.MoveAsync(x, y, new() { Steps = steps });
            await page.WaitForFunctionAsync(Idle);
        }

        await page.Mouse.UpAsync();
        await page.WaitForFunctionAsync("() => !document.querySelector('form[aria-busy=\"true\"]') && [...document.querySelectorAll('[data-aioros-events=\"oh\"]')][0].textContent.includes('Gamma')");

        var moves = posted.Where(static value => value.Split('|')[1] == "h").Select(static value => value.Split('|')).ToList();
        var hovers = moves.Select(static move => move[5]).ToList();
        Assert.Single(posted, static value => value.Split('|')[1] == "g");
        Assert.Equal("g", posted[^1].Split('|')[1]);
        Assert.InRange(hovers.Count, 1, 3);
        Assert.All(hovers.Zip(hovers.Skip(1)), static pair => Assert.NotEqual(pair.First, pair.Second));
        Assert.All(moves, static move => Assert.NotEqual(move[3], move[5]));
        Assert.Equal(["c", "a", "b"], model.Tracks.Select(static track => track.Id));
    }

    private static Task<IBrowser> LaunchAsync(IPlaywright playwright) =>
        playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
}
