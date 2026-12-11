using System.Net;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Hosting;
using Aioros.Avalonia.Tests.Controls;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed partial class LivePromptsTests(EngineFixture fixture)
{
    private const string Confirm = """
        <StackPanel>
          <TextBox Text="{Binding Name}" />
          <m:PromptHost />
          <Button Command="{Binding AskCommand}" Content="Ask" />
          <TextBlock Text="{Binding Answer}" />
        </StackPanel>
        """;

    private readonly ServiceProvider _services = new ServiceCollection().AddScoped<Tracked>().BuildServiceProvider();

    [Fact(Timeout = 60_000)]
    [Trait("AC", "ENGINE-500")]
    public async Task APromptLeftOpenStaysLiveAndItsNextStepRunsOnlyThereAsync()
    {
        var engine = Engine(new FakeTimeProvider());
        var first = new Confirming();
        var opened = await AskAsync(engine, first);
        var raw = EngineFixture.Body(opened.Outcome.Page!, first);
        var shown = Names.Ordinal(raw);
        var live = LivePattern().Match(raw).Groups[1].Value;
        var kept = await LiveAsync(engine);

        var second = new Confirming();
        var closed = await ScopedAsync(() => engine.PostXamlAsync(ControlHarness.Xaml(Confirm, nameof(Confirming)), [second], Names.Form(raw, ("f0", "Ada"), ("_prompt", Prompt(shown)), ("_live", live), (PromptText(shown), "Yes"), ("_btn", Button(shown, "OK"))), [], "light", TestContext.Current.CancellationToken).AsTask());
        var replayed = new Confirming();
        var replay = await fixture.PostShownAsync(Confirm, replayed, raw, ("f0", "Ada"), ("_prompt", Prompt(shown)), (PromptText(shown), "Yes"), ("_btn", Button(shown, "OK")));

        Assert.Matches("^[0-9a-f]{32}$", live);
        Assert.Equal(1, kept);
        Assert.Equal((1, 1, "Ada: Yes (0)"), (first.Asked, first.Answered, first.Answer));
        Assert.Equal((0, 0), (second.Asked, second.Answered));
        Assert.Same(first, Assert.Single(closed.Outcome.Models));
        Assert.Equal(EngineFixture.Body(replay.Page!, replayed), EngineFixture.Body(closed.Outcome.Page!, first));
        Assert.Equal(0, await LiveAsync(engine));
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "ENGINE-501")]
    public async Task APostALivePromptCannotTakeIsReplayedAsync()
    {
        var engine = Engine(new FakeTimeProvider());
        var opener = new Confirming();
        var opened = await AskAsync(engine, opener, "ada");
        var raw = EngineFixture.Body(opened.Outcome.Page!, new Confirming());
        var shown = Names.Ordinal(raw);
        var live = LivePattern().Match(raw).Groups[1].Value;
        var other = new Confirming();
        await ScopedAsync(() => engine.PostXamlAsync(ControlHarness.Xaml(Confirm, nameof(Confirming)), [other], Names.Form(raw, ("f0", "Ada"), ("_prompt", Prompt(shown)), ("_live", live), (PromptText(shown), "Yes"), ("_btn", Button(shown, "OK"))), [], "light", TestContext.Current.CancellationToken).AsTask(), "bob");
        var nudged = await ScopedAsync(() => engine.PostXamlAsync(ControlHarness.Xaml(Confirm, nameof(Confirming)), [new Confirming()], Names.Form(raw, ("f0", "Ada"), ("_prompt", Prompt(shown)), ("_live", live), (PromptText(shown), "Maybe"), ("_btn", Button(shown, "Nudge"))), [], "light", TestContext.Current.CancellationToken).AsTask(), "ada");

        var unknown = new Confirming();
        await CloseAsync(engine, unknown, raw, shown, new string('0', 32), scoped: true);
        var stale = new Confirming();
        await CloseAsync(engine, stale, raw, shown, live, scoped: true);
        var unscoped = new Confirming();
        await CloseAsync(engine, unscoped, raw, shown, live, scoped: false);

        Assert.True(nudged.Outcome.Shows);
        Assert.All([other, unknown, stale, unscoped], model => Assert.Equal((1, 1, "Ada: Yes (0)"), (model.Asked, model.Answered, model.Answer)));
        Assert.Equal((1, 0), (opener.Asked, opener.Answered));
        Assert.Equal(1, await LiveAsync(engine));
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "ENGINE-502")]
    public async Task LivePromptsAreBoundedInCountAndIdleTimeAsync()
    {
        var clock = new FakeTimeProvider();
        var engine = Engine(clock, most: 2);
        var opened = new List<Scoped>();
        for (var index = 0; index < 3; index++)
        {
            opened.Add(await AskAsync(engine, new Confirming()));
            clock.Advance(TimeSpan.FromSeconds(1));
        }

        await opened[0].Tracked.Disposed.WaitAsync(TestContext.Current.CancellationToken);
        var kept = await LiveAsync(engine);
        var waiting = (opened[1].Tracked.Disposed.IsCompleted, opened[2].Tracked.Disposed.IsCompleted);
        clock.Advance(LivePrompts.DefaultIdle);
        await Task.WhenAll(opened[1].Tracked.Disposed, opened[2].Tracked.Disposed).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, kept);
        Assert.Equal((false, false), waiting);
        Assert.Equal(0, await LiveAsync(engine));
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "ENGINE-503")]
    public async Task ThePostThatClosesALivePromptOwnsItsScopeAsync()
    {
        var engine = Engine(new FakeTimeProvider());
        var first = new Confirming();
        var opened = await AskAsync(engine, first);
        var raw = EngineFixture.Body(opened.Outcome.Page!, first);
        var shown = Names.Ordinal(raw);
        var closing = await ScopedAsync(() => engine.PostXamlAsync(ControlHarness.Xaml(Confirm, nameof(Confirming)), [new Confirming()], Names.Form(raw, ("f0", "Ada"), ("_prompt", Prompt(shown)), ("_live", LivePattern().Match(raw).Groups[1].Value), (PromptText(shown), "Yes"), ("_btn", Button(shown, "OK"))), [], "light", TestContext.Current.CancellationToken).AsTask());
        var afterAnswer = opened.Tracked.Disposed.IsCompleted;

        await closing.Scope.DisposeAsync();
        await opened.Tracked.Disposed.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal("Ada: Yes (0)", first.Answer);
        Assert.False(afterAnswer);
    }

    private AvaloniaPageEngine Engine(TimeProvider clock, int most = LivePrompts.DefaultMost) =>
        new(fixture.Host, fixture.Sources, 0, PremountOptions.None, clock, most);

    private async Task<Scoped> AskAsync(AvaloniaPageEngine engine, Confirming model, string? visitor = null)
    {
        var form = Names.Form(await fixture.HtmlAsync(Confirm, new Confirming()), ("f0", "Ada"), ("_btn", "0|"));
        return await ScopedAsync(() => engine.PostXamlAsync(ControlHarness.Xaml(Confirm, nameof(Confirming)), [model], form, [], "light", TestContext.Current.CancellationToken).AsTask(), visitor);
    }

    private async Task CloseAsync(AvaloniaPageEngine engine, Confirming model, string raw, string shown, string live, bool scoped)
    {
        var form = Names.Form(raw, ("f0", "Ada"), ("_prompt", "_btn=0%7C"), ("_live", live), (PromptText(shown), "Yes"), ("_btn", Button(shown, "OK")));
        Task<PostOutcome> PostAsync() => engine.PostXamlAsync(ControlHarness.Xaml(Confirm, nameof(Confirming)), [model], form, [], "light", TestContext.Current.CancellationToken).AsTask();
        if (scoped)
        {
            await ScopedAsync(PostAsync);
            return;
        }

        await PostAsync();
    }

    /// <summary>Runs a post in a service scope of its own, as a request with live prompts on does, sent by the visitor named.</summary>
    private async Task<Scoped> ScopedAsync(Func<Task<PostOutcome>> post, string? visitor = null)
    {
        var scope = PostScope.Open(_services.GetRequiredService<IServiceScopeFactory>(), visitor);
        var tracked = scope.Services.GetRequiredService<Tracked>();
        return new Scoped(await post(), tracked, scope);
    }

    private async Task<int> LiveAsync(AvaloniaPageEngine engine) =>
        await BackgroundWork.RunAsync(() => fixture.Host.InvokeAsync(() => engine.LivePromptCount, TestContext.Current.CancellationToken));

    private static string Prompt(string html) => WebUtility.HtmlDecode(PromptPattern().Match(html).Groups[1].Value);

    private static string PromptText(string html) => TextPattern().Match(html, html.IndexOf("<dialog", StringComparison.Ordinal)).Groups[1].Value;

    private static string Button(string html, string text) => ButtonPattern().Matches(html).First(match => match.Groups[2].Value == text).Groups[1].Value;

    [GeneratedRegex("name=\"_live\" value=\"([^\"]*)\"")]
    private static partial Regex LivePattern();

    [GeneratedRegex("name=\"_prompt\" value=\"([^\"]*)\"")]
    private static partial Regex PromptPattern();

    [GeneratedRegex("<input type=\"text\" name=\"(f[^\"]+)\"")]
    private static partial Regex TextPattern();

    [GeneratedRegex("name=\"_btn\" value=\"([^\"]*)\"[^>]*>(?:<[^>]+>)*([^<]*)<")]
    private static partial Regex ButtonPattern();

    private sealed record Scoped(PostOutcome Outcome, Tracked Tracked, PostScope Scope);

    /// <summary>A scoped service that tells when its scope disposed it.</summary>
    public sealed class Tracked : IAsyncDisposable
    {
        private readonly TaskCompletionSource _disposed = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Disposed => _disposed.Task;

        public ValueTask DisposeAsync()
        {
            _disposed.TrySetResult();
            return ValueTask.CompletedTask;
        }
    }
}
