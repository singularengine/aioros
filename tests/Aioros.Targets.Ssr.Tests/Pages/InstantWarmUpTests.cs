using System.Threading.Channels;
using Aioros.Targets.Ssr.Pages;
using Microsoft.Extensions.Time.Testing;
using Microsoft.Playwright;
using static Aioros.Targets.Ssr.Tests.Pages.InstantPhone;

namespace Aioros.Targets.Ssr.Tests.Pages;

public sealed class InstantWarmUpTests
{
    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-985")]
    public async Task AHoverWarmsAButtonOnlyOnceThePointerRestsOnItAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var phone = await PhoneSite.StartAsync(cancellationToken);
        var page = await phone.OpenAsync(clock: true);
        var sent = Sent(page);
        var warmed = page.WaitForResponseAsync(response => response.Request.Headers.ContainsKey("x-aioros-instant"));

        await page.HoverAsync("#row-s4");
        await page.Clock.RunForAsync(64);
        await page.HoverAsync("#saved");
        await page.Clock.RunForAsync(200);
        await page.HoverAsync("#row-s5");
        await page.Clock.RunForAsync(64);
        await page.HoverAsync("#row-s6");
        await page.Clock.RunForAsync(65);
        var answer = await warmed.WaitAsync(cancellationToken);

        Assert.Equal(200, answer.Status);
        Assert.Equal(["s6"], sent);
        Assert.Equal(1, phone.World.WarmUps);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-986")]
    public async Task AHoverSweepAcrossTheRowsRunsAtMostOneWarmUpAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var phone = await PhoneSite.StartAsync(cancellationToken);
        var page = await phone.OpenAsync(clock: true, height: 1800);
        var sent = Sent(page);
        var warmed = page.WaitForResponseAsync(response => response.Request.Headers.ContainsKey("x-aioros-instant"));
        var centers = await page.EvaluateAsync<double[][]>("() => [...document.querySelectorAll('.row')].map(row => { const r = row.getBoundingClientRect(); return [r.left + r.width / 2, r.top + r.height / 2]; })");

        foreach (var center in centers)
        {
            await page.Mouse.MoveAsync((float)center[0], (float)center[1]);
            await page.Clock.RunForAsync(20);
        }

        await page.Clock.RunForAsync(200);
        await warmed.WaitAsync(cancellationToken);

        Assert.Equal(Rows, centers.Length);
        Assert.Equal(["s30"], sent);
        Assert.Equal(1, phone.World.WarmUps);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-987")]
    public async Task ANewerWarmUpCancelsTheOneStillInFlightAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var phone = await PhoneSite.StartAsync(cancellationToken);
        var page = await phone.OpenAsync(clock: true);
        var held = Channel.CreateUnbounded<IRoute>();
        await page.RouteAsync("**/phone", async route =>
        {
            if (route.Request.Headers.ContainsKey("x-aioros-instant") && Row(route.Request) == "s4")
            {
                held.Writer.TryWrite(route);
                return;
            }

            await route.ContinueAsync();
        });
        var failed = Channel.CreateUnbounded<string>();
        page.RequestFailed += (_, request) => failed.Writer.TryWrite(Row(request) ?? string.Empty);
        var warmed = page.WaitForResponseAsync(response => response.Request.Headers.ContainsKey("x-aioros-instant"));

        await page.HoverAsync("#row-s4");
        await page.Clock.RunForAsync(65);
        await held.Reader.ReadAsync(cancellationToken);
        await page.HoverAsync("#row-s5");
        await page.Clock.RunForAsync(65);
        var answer = await warmed.WaitAsync(cancellationToken);
        var cancelled = await failed.Reader.ReadAsync(cancellationToken);

        Assert.Equal("s4", cancelled);
        Assert.Equal("s5", Row(answer.Request));
        Assert.Equal(200, answer.Status);
    }

    [Fact]
    [Trait("AC", "SSR-988")]
    public void AVisitorsNewerWarmUpCancelsTheOneItStillRuns()
    {
        var gate = new WarmUpGate();
        var time = new FakeTimeProvider();

        using var first = gate.Enter("browser:a", time);
        using var other = gate.Enter("browser:b", time);
        using var second = gate.Enter("browser:a", time);

        Assert.True(first!.Token.IsCancellationRequested);
        Assert.False(second!.Token.IsCancellationRequested);
        Assert.False(other!.Token.IsCancellationRequested);
    }

    [Fact]
    [Trait("AC", "SSR-989")]
    public void AVisitorStartsABoundedNumberOfWarmUpsEachSecond()
    {
        var gate = new WarmUpGate();
        var time = new FakeTimeProvider();

        var admitted = Enumerable.Range(0, WarmUpGate.PerWindow + 1).Select(_ => Admitted(gate, "browser:a", time)).ToList();
        var another = Admitted(gate, "browser:b", time);
        var crowd = Enumerable.Range(0, WarmUpGate.MostVisitors).Select(index => gate.Enter("browser:c" + index, time)).ToList();
        var crowded = Admitted(gate, "browser:d", time);
        time.Advance(TimeSpan.FromMilliseconds(999));
        var early = Admitted(gate, "browser:a", time);
        crowd.ForEach(lease => lease?.Dispose());
        time.Advance(TimeSpan.FromMilliseconds(1));
        var later = Admitted(gate, "browser:a", time);
        var room = Admitted(gate, "browser:d", time);

        Assert.Equal([.. Enumerable.Repeat(true, WarmUpGate.PerWindow), false], admitted);
        Assert.True(another);
        Assert.Equal(WarmUpGate.MostVisitors, crowd.Count(lease => lease is not null));
        Assert.False(crowded);
        Assert.False(early);
        Assert.True(later);
        Assert.True(room);
    }

    [Fact]
    [Trait("AC", "SSR-1010")]
    public void MadeUpVisitorsThatRunNothingKeepNoVisitorOut()
    {
        var gate = new WarmUpGate();
        var time = new FakeTimeProvider();

        var bounded = Enumerable.Range(0, WarmUpGate.PerWindow).Count(_ => Admitted(gate, "browser:a", time));
        var made = Enumerable.Range(1, WarmUpGate.MostVisitors - 1).Count(index => Admitted(gate, "browser:m" + index, time));
        var ninth = Admitted(gate, "browser:a", time);
        var newcomer = Admitted(gate, "browser:late", time);
        var returning = Admitted(gate, "browser:m1", time);

        Assert.Equal((WarmUpGate.PerWindow, WarmUpGate.MostVisitors - 1), (bounded, made));
        Assert.False(ninth);
        Assert.True(newcomer);
        Assert.True(returning);
    }

    private static bool Admitted(WarmUpGate gate, string visitor, TimeProvider time)
    {
        using var lease = gate.Enter(visitor, time);
        return lease is not null;
    }

    private static List<string> Sent(IPage page)
    {
        var sent = new List<string>();
        page.Request += (_, request) =>
        {
            if (request.Headers.ContainsKey("x-aioros-instant") && Row(request) is { } row)
            {
                sent.Add(row);
            }
        };
        return sent;
    }

    private static string? Row(IRequest request) =>
        (request.PostData ?? string.Empty).Split('&').Select(Uri.UnescapeDataString).FirstOrDefault(field => field.StartsWith("_btn=", StringComparison.Ordinal)) is { } pressed
            ? pressed[(pressed.IndexOf('|', StringComparison.Ordinal) + 1)..]
            : null;
}
