using Aioros.Avalonia.Tests.Controls;
using Aioros.Avalonia.Tests.Models;
using Aioros.Pages;
using Aioros.Targets.Ssr.Pages;
using Aioros.Runtime.Rendering;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Time.Testing;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed class PostClockTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "SSR-654")]
    public async Task APostsAnswerWaitsForTheShortTimersItsBindingStartedAsync()
    {
        var planned = await TypedAsync(models => PageServer.StartPlannedAsync(fixture, fixture.Engine, PageServer.Page("/search", "DebouncedSearch", _ => models())));
        var engine = await TypedAsync(models => PageServer.StartAsync(fixture, PageServer.Page("/search", "DebouncedSearch", _ => models())));
        var fake = new FakeTimeProvider();
        var clock = new PostClock(fake);
        PostClock.Watch();
        using var later = clock.CreateTimer(static _ => { }, null, TimeSpan.FromSeconds(2), Timeout.InfiniteTimeSpan);
        using var cancelled = clock.CreateTimer(static _ => { }, null, TimeSpan.FromMilliseconds(100), Timeout.InfiniteTimeSpan);
        cancelled.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        var settled = PostClock.SettledAsync();
        PostClock.Current = null;

        Assert.Contains("found lamp", planned, StringComparison.Ordinal);
        Assert.Contains("found lamp", engine, StringComparison.Ordinal);
        Assert.True(settled.IsCompletedSuccessfully);
    }

    private static async Task<string> TypedAsync(Func<Func<DebouncedSearch>, Task<WebApplication>> start)
    {
        var fake = new FakeTimeProvider();
        var waiting = new TaskCompletionSource<PostTimers?>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var app = await start(() => new DebouncedSearch(new PostClock(fake), waiting));
        using var client = app.GetTestClient();
        var written = await client.GetStringAsync(new Uri("/search", UriKind.Relative), TestContext.Current.CancellationToken);
        var form = PostedForms.Of(written).SetItems(Names.Form(written, ("f0", "lamp"), (PlanForms.ChangeField, "0")));
        using var content = new FormUrlEncodedContent(form);
        var posting = client.PostAsync(new Uri("/search", UriKind.Relative), content, TestContext.Current.CancellationToken);
        var timers = await waiting.Task;
        await Task.WhenAny(posting, timers!.Waited);
        fake.Advance(TimeSpan.FromMilliseconds(250));
        using var answer = await posting;
        return await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }
}
