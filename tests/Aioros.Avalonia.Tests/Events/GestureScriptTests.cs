using System.Net;
using Aioros.Avalonia.Tests.Controls;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Microsoft.Playwright;

namespace Aioros.Avalonia.Tests.Events;

public sealed class GestureScriptTests(EngineFixture fixture)
{
    private const string Idle = "() => !document.querySelector('form[aria-busy=\"true\"]')";

    [Fact]
    [Trait("AC", "POINTER-12")]
    public async Task APressHeldInTheBrowserPostsItsHoldAndNoTapAsync()
    {
        var model = new Gesturing();
        var (session, tab, posted) = await OpenAsync(model, new() { ViewportSize = new() { Width = 800, Height = 900 } }, clocked: true);
        await using var _ = session;
        var tile = await tab.Locator("[data-aioros-events=\"tn\"]").BoundingBoxAsync();
        var (x, y) = (tile!.X + 150, tile.Y + 40);

        await tab.Mouse.MoveAsync(x, y);
        await tab.Mouse.DownAsync();
        await AnsweredAsync(tab, () => tab.Clock.RunForAsync(300));
        await AnsweredAsync(tab, () => tab.Mouse.UpAsync());
        await tab.Mouse.DownAsync();
        await tab.Clock.RunForAsync(100);
        await AnsweredAsync(tab, () => tab.Mouse.UpAsync());
        await tab.Mouse.DownAsync();
        await tab.Mouse.MoveAsync(x + 8, y);
        await tab.Clock.RunForAsync(400);
        await tab.Mouse.UpAsync();
        await tab.Mouse.MoveAsync(x, y);
        await AnsweredAsync(tab, () => tab.Mouse.ClickAsync(x, y));

        Assert.Equal(["n|s", "n|e", "t", "t"], posted.Select(static value => value.Split('|') is [_, "n", var state, ..] ? "n|" + state : value.Split('|')[1]));
        Assert.Equal(["holding Started 150,40 Mouse Tile", "holding Completed 150,40 Mouse Tile", "right Tile", "tapped Tile", "tapped Tile"], model.Log);
    }

    [Fact]
    [Trait("AC", "POINTER-14")]
    public async Task ASwipeInTheBrowserPostsOnceAtItsReleaseAsync()
    {
        var model = new Gesturing();
        var (session, tab, posted) = await OpenAsync(model, new() { ViewportSize = new() { Width = 800, Height = 900 } }, clocked: false);
        await using var _ = session;
        var line = tab.Locator("[data-aioros-swiper]");
        var box = await line.BoundingBoxAsync();
        var (x, y) = (box!.X + 250, box.Y + 10);
        var touchAction = await line.EvaluateAsync<string>("el => getComputedStyle(el).touchAction");

        await tab.Mouse.MoveAsync(x, y);
        await tab.Mouse.DownAsync();
        await tab.Mouse.MoveAsync(x, y + 40, new() { Steps = 4 });
        await tab.Mouse.UpAsync();
        await tab.Mouse.MoveAsync(x, y);
        await tab.Mouse.DownAsync();
        await tab.Mouse.MoveAsync(x - 4, y);
        await tab.Mouse.MoveAsync(x - 134, y, new() { Steps = 10 });
        await AnsweredAsync(tab, () => tab.Mouse.UpAsync());

        var swipe = Assert.Single(posted).Split('|');
        Assert.Equal("s", swipe[1]);
        Assert.Equal(129, swipe[2].Split(';').Sum(static step => double.Parse(step.Split(',')[0], System.Globalization.CultureInfo.InvariantCulture)), 1);
        Assert.Equal("pan-y", touchAction);
        Assert.True(model.Removed);
        Assert.DoesNotContain(model.Log, static line => line.StartsWith("tapped", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "POINTER-16")]
    public async Task APullInTheBrowserPastEightyPixelsPostsTheRefreshAsync()
    {
        var model = new Gesturing();
        var (session, tab, posted) = await OpenAsync(model, new() { ViewportSize = new() { Width = 390, Height = 844 }, HasTouch = true, IsMobile = true }, clocked: false);
        await using var _ = session;
        var box = await tab.Locator("[data-aioros-pull]").BoundingBoxAsync();
        var (x, y) = ((int)(box!.X + 150), (int)(box.Y + 20));
        var touch = await tab.Context.NewCDPSessionAsync(tab);
        await tab.EvaluateAsync("() => window.stayed = true");
        async Task PullAsync(int by)
        {
            Dictionary<string, object> Touch(string type, int at) => new() { ["type"] = type, ["touchPoints"] = type == "touchEnd" ? Array.Empty<object>() : new[] { new Dictionary<string, object> { ["x"] = x, ["y"] = at } } };
            await touch.SendAsync("Input.dispatchTouchEvent", Touch("touchStart", y));
            foreach (var step in Enumerable.Range(1, 10))
            {
                await touch.SendAsync("Input.dispatchTouchEvent", Touch("touchMove", y + (by * step / 10)));
            }

            await touch.SendAsync("Input.dispatchTouchEvent", Touch("touchEnd", y + by));
        }

        await PullAsync(50);
        await AnsweredAsync(tab, () => PullAsync(120));
        await tab.Locator("[data-aioros-pull]").EvaluateAsync("el => { const s = [...el.querySelectorAll('*')].find(n => /auto|scroll/.test(getComputedStyle(n).overflowY)); s.scrollTop = 100; return s.scrollTop; }");
        await PullAsync(120);
        await AnsweredAsync(tab, () => tab.Locator("[data-aioros-repeat]").EvaluateAsync("b => b.form.requestSubmit(b)"));

        Assert.Equal(["f"], posted.Select(static value => value.Split('|')[1]));
        Assert.Equal(["refresh", "refreshed"], model.Log);
        Assert.Contains("Synced now", await tab.InnerTextAsync("body"), StringComparison.Ordinal);
        Assert.True(await tab.EvaluateAsync<bool>("() => window.stayed === true"));
    }

    [Fact]
    [Trait("AC", "BUTTONS-330")]
    public async Task ARepeatButtonHeldInTheBrowserRepeatsItsCommandAsAvaloniaDoesAsync()
    {
        var model = new Gesturing();
        var (session, tab, _) = await OpenAsync(model, new() { ViewportSize = new() { Width = 800, Height = 900 } }, clocked: true);
        await using var __ = session;
        var (flying, most) = (0, 0);
        tab.Request += (_, request) => most = request.Method == "POST" ? Math.Max(most, ++flying) : most;
        tab.RequestFinished += (_, request) => flying -= request.Method == "POST" ? 1 : 0;
        await tab.Locator("[data-aioros-repeat]").HoverAsync();

        await tab.Mouse.DownAsync();
        await tab.Clock.RunForAsync(700);
        await tab.Mouse.UpAsync();
        await tab.Clock.ResumeAsync();
        await tab.WaitForFunctionAsync("() => document.body.innerText.includes('Repeats 5')");
        await tab.WaitForFunctionAsync(Idle);
        await PauseAsync(tab);
        var first = model.Repeats;
        await tab.Mouse.DownAsync();
        await tab.Clock.RunForAsync(200);
        await AnsweredAsync(tab, () => tab.Mouse.UpAsync());

        Assert.Equal(5, first);
        Assert.Equal(6, model.Repeats);
        Assert.Equal(1, most);
    }

    private async Task<(Opened Session, IPage Tab, List<string> Posted)> OpenAsync(Gesturing model, BrowserNewPageOptions options, bool clocked)
    {
        var app = await PageServer.StartServedAsync(fixture, PageServer.Page("/gestures", "Gestured", _ => model));
        var session = await DataGridTests.LaunchAsync();
        var tab = await session.NewPageAsync(options);
        var posted = new List<string>();
        tab.Request += (_, request) =>
        {
            if (request.Method == "POST")
            {
                posted.AddRange(WebUtility.UrlDecode(request.PostData ?? string.Empty).Split('&').Where(static field => field.StartsWith("_evt=", StringComparison.Ordinal)).Select(static field => field[5..]));
            }
        };
        if (clocked)
        {
            await tab.Clock.InstallAsync(new() { TimeDate = DateTime.UnixEpoch });
            await tab.Clock.PauseAtAsync(DateTime.UnixEpoch.AddMilliseconds(1024));
            await tab.AddInitScriptAsync("window.__clock = true");
        }

        await tab.GotoAsync(PageServer.Address(app) + "/gestures");
        await tab.EvaluateAsync($"() => import('{Aioros.Targets.Ssr.Documents.EventScript.Path}').then(() => true)");
        return (new Opened(app, session), tab, posted);
    }

    private sealed class Opened(Microsoft.AspNetCore.Builder.WebApplication app, DataGridTests.BrowserSession browser) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await browser.DisposeAsync();
            await app.DisposeAsync();
        }
    }

    private static async Task AnsweredAsync(IPage tab, Func<Task> act)
    {
        await tab.RunAndWaitForResponseAsync(act, static response => response.Request.Method == "POST");
        var clocked = await tab.EvaluateAsync<bool>("() => !!window.__clock");
        if (clocked)
        {
            await tab.Clock.ResumeAsync();
        }

        await tab.WaitForFunctionAsync(Idle);
        if (clocked)
        {
            await PauseAsync(tab);
        }
    }

    private static async Task PauseAsync(IPage tab) =>
        await tab.Clock.PauseAtAsync(DateTimeOffset.FromUnixTimeMilliseconds(await tab.EvaluateAsync<long>("() => Date.now()") + 1000).UtcDateTime);
}
