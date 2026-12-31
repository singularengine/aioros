using System.Collections.Immutable;
using System.ComponentModel;
using System.Globalization;
using System.Threading.Channels;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Tests.Snapshots;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

using static Aioros.Targets.Ssr.Tests.Pages.InstantPhone;

namespace Aioros.Targets.Ssr.Tests.Pages;

public sealed class InstantAnswerScriptTests
{
    private const string Frames = "() => { window.shown = []; const record = () => { window.shown.push(document.querySelector('#stack').className + '|' + (document.querySelector('#title')?.textContent ?? '')); requestAnimationFrame(record); }; record(); }";

    private const string Recorded = "() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(() => done(window.shown))))";

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-977")]
    public async Task AWarmUpAnswersWhatAViewOnlyCommandChangesAndChangesNothingKeptAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var phone = await PhoneSite.StartAsync(cancellationToken);
        var page = await phone.OpenAsync();
        var warmed = page.WaitForResponseAsync(response => response.Request.Headers.ContainsKey("x-aioros-instant"));

        await page.DispatchEventAsync("#row-s4", "pointerdown", new { bubbles = true, pointerType = "touch" });
        var warm = await warmed.WaitAsync(cancellationToken);
        var body = await warm.TextAsync();
        var pushes = await page.EvaluateAsync<int>("() => window.pushed");
        await phone.RenameAsync(page, "s30", "Zed");

        Assert.Equal(200, warm.Status);
        Assert.Contains("application/json", await warm.HeaderValueAsync("content-type") ?? string.Empty, StringComparison.Ordinal);
        Assert.StartsWith("{\"p\":[", body, StringComparison.Ordinal);
        Assert.Contains("Chat s4", body, StringComparison.Ordinal);
        Assert.Equal(string.Empty, phone.World.Held!.Open);
        Assert.DoesNotContain(phone.World.Held, phone.World.Ran());
        Assert.Single(phone.World.Ran());
        Assert.Equal("off", await page.GetAttributeAsync("#stack", "class"));
        Assert.Equal(pushes + 1, await page.EvaluateAsync<int>("() => window.pushed"));
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-978")]
    public async Task AWarmUpOfAnythingElseIsAnsweredWithNoContentAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var phone = await PhoneSite.StartAsync(cancellationToken);
        var page = await phone.OpenAsync();
        string[] pressed = [await page.GetAttributeAsync("#save", "value") ?? string.Empty, await page.GetAttributeAsync("#locked", "value") ?? string.Empty, "99999|x"];

        var statuses = await page.EvaluateAsync<int[]>("""
            async values => {
              const out = [];
              for (const value of values) {
                const data = new FormData(document.querySelector('form'));
                data.set('_btn', value);
                const answer = await fetch(location.href, { method: 'POST', body: new URLSearchParams(data), headers: { 'X-Aioros-Instant': '1', 'X-Aioros-Navigation': '1', 'X-Aioros-Plan': document.querySelector('meta[name=aioros-plan]').content } });
                out.push(answer.status);
              }
              return out;
            }
            """, pressed);

        Assert.Equal([204, 204, 204], statuses);
        Assert.Empty(phone.World.Ran());
        Assert.Equal(0, phone.World.Held!.Saved);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-979")]
    public async Task AClickOnAWarmedViewOnlyButtonShowsItsAnswerBeforeThePostsAnswerAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var phone = await PhoneSite.StartAsync(cancellationToken);
        var page = await phone.OpenAsync();
        var held = await PhoneSite.HoldPostsAsync(page);
        await PhoneSite.WarmAsync(page, "#row-s4");

        await page.ClickAsync("#row-s4");
        var post = await held.Reader.ReadAsync(cancellationToken);
        await page.WaitForFunctionAsync("() => document.querySelector('#stack').className === 'on' && document.querySelector('#title').textContent === 'Chat s4'").WaitAsync(cancellationToken);
        await page.EvaluateAsync("() => { window.changed = 0; new MutationObserver(records => window.changed += records.length).observe(document.querySelector('.aioros-body'), { subtree: true, childList: true, attributes: true, characterData: true }); }");
        var answered = page.WaitForResponseAsync(response => response.Request.Method == "POST" && !response.Request.Headers.ContainsKey("x-aioros-instant"));
        await post.ContinueAsync();
        var answer = await answered.WaitAsync(cancellationToken);
        await page.WaitForFunctionAsync("() => !document.querySelector('form').hasAttribute('aria-busy')").WaitAsync(cancellationToken);

        Assert.Contains("application/json", await answer.HeaderValueAsync("content-type") ?? string.Empty, StringComparison.Ordinal);
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.changed"));
        Assert.Equal("s4", phone.World.Held!.Open);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-980")]
    public async Task APredictionALiveUpdateOrTheServerOverridesIsReplacedOnceWithNoStepBackAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var phone = await PhoneSite.StartAsync(cancellationToken);
        var page = await phone.OpenAsync();
        var held = await PhoneSite.HoldPostsAsync(page);
        await PhoneSite.WarmAsync(page, "#row-s4");
        await page.EvaluateAsync(Frames);

        await page.ClickAsync("#row-s4");
        var post = await held.Reader.ReadAsync(cancellationToken);
        await page.WaitForFunctionAsync("() => document.querySelector('#title')?.textContent === 'Chat s4'").WaitAsync(cancellationToken);
        await phone.RenameAsync(page, "s4", "Renamed");
        var shownOverPush = await page.EvaluateAsync<string>("() => document.querySelector('#stack').className + '|' + document.querySelector('#title').textContent");
        await post.ContinueAsync();
        await page.WaitForFunctionAsync("() => document.querySelector('#title')?.textContent === 'Renamed' && !document.querySelector('form').hasAttribute('aria-busy')").WaitAsync(cancellationToken);
        var frames = Shown(await page.EvaluateAsync<string[]>(Recorded));

        Assert.Equal("on|Chat s4", shownOverPush);
        Assert.Equal(["off|", "on|Chat s4", "on|Renamed"], frames);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-981")]
    public async Task ASecondPressWhileAPostIsInFlightWaitsForItsAnswerAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var phone = await PhoneSite.StartAsync(cancellationToken);
        var page = await phone.OpenAsync();
        var held = await PhoneSite.HoldPostsAsync(page);
        await PhoneSite.WarmAsync(page, "#row-s4");
        await page.EvaluateAsync(Frames);
        var order = Channel.CreateUnbounded<string>();
        page.Request += (_, request) => Note(order, request, "post");
        page.Response += (_, response) => Note(order, response.Request, "answer");

        await page.ClickAsync("#row-s4");
        var first = await held.Reader.ReadAsync(cancellationToken);
        await page.WaitForFunctionAsync("() => document.querySelector('#stack').className === 'on'").WaitAsync(cancellationToken);
        await page.ClickAsync("#back");
        await first.ContinueAsync();
        var second = await held.Reader.ReadAsync(cancellationToken);
        var pressed = second.Request.PostData ?? string.Empty;
        await second.ContinueAsync();
        await page.WaitForFunctionAsync("() => document.querySelector('#stack').className === 'off' && !document.querySelector('form').hasAttribute('aria-busy')").WaitAsync(cancellationToken);
        var frames = Shown(await page.EvaluateAsync<string[]>(Recorded));

        Assert.Equal(["post", "answer", "post", "answer"], await ReadAsync(order, 4));
        Assert.Contains(Uri.EscapeDataString(await page.GetAttributeAsync("#back", "value") ?? "-"), pressed, StringComparison.Ordinal);
        Assert.Equal(["off|", "on|Chat s4", "off|"], frames);
        Assert.Equal(string.Empty, phone.World.Held!.Open);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-982")]
    public async Task ASwipeAcrossTheRowsRunsNoCommandAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var phone = await PhoneSite.StartAsync(cancellationToken);
        var page = await phone.OpenAsync(touch: true);
        var address = page.Url;
        var posts = new List<bool>();
        page.Request += (_, request) =>
        {
            if (request.Method == "POST")
            {
                posts.Add(request.Headers.ContainsKey("x-aioros-instant"));
            }
        };
        var session = await page.Context.NewCDPSessionAsync(page);
        var start = await page.EvaluateAsync<double[]>("() => { const row = [...document.querySelectorAll('.row')].filter(row => row.getBoundingClientRect().bottom < innerHeight).pop().getBoundingClientRect(); return [row.left + row.width / 2, row.top + row.height / 2]; }");
        var (x, bottom, top) = (start[0], start[1], 40.0);
        await page.EvaluateAsync("() => { window.ended = 0; addEventListener('touchend', () => window.ended++); }");

        await TouchAsync(session, "touchStart", (x, bottom));
        for (var step = 1; step <= Rows; step++)
        {
            await TouchAsync(session, "touchMove", (x, bottom - (bottom - top) * step / Rows));
        }

        await TouchAsync(session, "touchEnd", null);
        await page.WaitForFunctionAsync("() => window.ended === 1").WaitAsync(cancellationToken);
        await phone.RenameAsync(page, "s30", "Zed");

        Assert.All(posts, Assert.True);
        Assert.True(posts.Count <= 1);
        Assert.Equal("off", await page.GetAttributeAsync("#stack", "class"));
        Assert.Equal(address, page.Url);
        Assert.Equal(string.Empty, phone.World.Held!.Open);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-983")]
    public async Task ADataCommandIsShownWhenItsPostIsAnsweredAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var phone = await PhoneSite.StartAsync(cancellationToken);
        var page = await phone.OpenAsync();
        var held = await PhoneSite.HoldPostsAsync(page);
        var warmUps = 0;
        page.Request += (_, request) => warmUps += request.Headers.ContainsKey("x-aioros-instant") ? 1 : 0;

        await page.DispatchEventAsync("#save", "pointerdown", new { bubbles = true, pointerType = "touch" });
        await page.ClickAsync("#save");
        var post = await held.Reader.ReadAsync(cancellationToken);
        var before = await page.TextContentAsync("#saved");
        await post.ContinueAsync();
        await page.WaitForFunctionAsync("() => document.querySelector('#saved').textContent === '1'").WaitAsync(cancellationToken);

        Assert.Equal(0, warmUps);
        Assert.Equal("0", before);
        Assert.Equal(1, phone.World.Held!.Saved);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-984")]
    public async Task AnOpenPopoverWhoseAnchorThePredictionHidesStaysWhereItWasAsync()
    {
        const string Place = "() => { const p = document.getElementById('p'), r = p.getBoundingClientRect(); return [p.matches(':popover-open') ? 1 : 0, Math.round(r.left), Math.round(r.top)]; }";
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var phone = await PhoneSite.StartAsync(cancellationToken, popover: true);
        var page = await phone.OpenAsync();
        await page.WaitForFunctionAsync("() => document.getElementById('p').matches(':popover-open')").WaitAsync(cancellationToken);
        var before = await page.EvaluateAsync<int[]>(Place);
        var held = await PhoneSite.HoldPostsAsync(page);
        await PhoneSite.WarmAsync(page, "#row-s4");

        await page.EvaluateAsync("() => document.getElementById('row-s4').click()");
        var post = await held.Reader.ReadAsync(cancellationToken);
        await page.WaitForFunctionAsync("() => document.querySelector('#stack').className === 'on'").WaitAsync(cancellationToken);
        var predicted = await page.EvaluateAsync<int[]>(Place);
        await post.ContinueAsync();
        await page.WaitForFunctionAsync("() => !document.querySelector('form').hasAttribute('aria-busy')").WaitAsync(cancellationToken);
        var answered = await page.EvaluateAsync<int[]>(Place);

        Assert.True(before[1] >= 100 && before[2] >= 100);
        Assert.Equal(before, predicted);
        Assert.Equal(before, answered);
    }

    private static void Note(Channel<string> order, IRequest request, string what)
    {
        if (request.Method == "POST" && !request.Headers.ContainsKey("x-aioros-instant"))
        {
            order.Writer.TryWrite(what);
        }
    }

    private static async Task<List<string>> ReadAsync(Channel<string> order, int count)
    {
        var read = new List<string>();
        while (read.Count < count)
        {
            read.Add(await order.Reader.ReadAsync(TestContext.Current.CancellationToken));
        }

        return read;
    }

    private static List<string> Shown(string[] frames)
    {
        var shown = new List<string>();
        foreach (var frame in frames)
        {
            if (shown.Count == 0 || shown[^1] != frame)
            {
                shown.Add(frame);
            }
        }

        return shown;
    }

    private static Task<System.Text.Json.JsonElement?> TouchAsync(ICDPSession session, string type, (double X, double Y)? point) =>
        session.SendAsync("Input.dispatchTouchEvent", new Dictionary<string, object>
        {
            ["type"] = type,
            ["touchPoints"] = point is { } at ? new[] { new Dictionary<string, object> { ["x"] = at.X, ["y"] = at.Y } } : Array.Empty<object>(),
        });
}
