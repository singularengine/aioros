using System.Collections.Immutable;
using System.Security.Cryptography;
using Aioros.Avalonia.Forms;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Avalonia.Controls;

namespace Aioros.Avalonia.Hosting;

/// <summary>A page a post ran on, kept realized while its command waits on a prompt it opened, with the key (route or XAML) and theme it was posted on.</summary>
internal sealed record LivePage(Window Window, Control Root, ImmutableArray<object?> Models, Prompts Prompts)
{
    public string Key { get; init; } = string.Empty;

    public string Theme { get; init; } = string.Empty;
}

/// <summary>
/// The pages the engine keeps realized while their commands wait on prompts they opened (live prompts), all on
/// Avalonia's thread: a post from such a prompt that names its page in <c>_live</c> and carries the steps that page wrote
/// runs only its own step there, where replaying the steps on a page mounted again costs a render and a press for each
/// step. A page is kept only with the service scope its models came from (<see cref="PostScope"/>), which it disposes
/// when it lets the page go, or hands to the post that closed the prompt, whose answer is written from those models.
/// Any other post replays as before, so a page missing here (another server, an expired or released one) costs time,
/// never an answer, and no visitor needs to come back to the same server. At most <c>most</c> pages are kept, each for
/// <c>idle</c> after its last use on the engine's clock, as Blazor Server keeps a disconnected circuit for a bounded count
/// and time.
/// </summary>
internal sealed class LivePrompts
{
    public const int DefaultMost = 64;

    public static readonly TimeSpan DefaultIdle = TimeSpan.FromMinutes(3);

    private readonly Dictionary<string, Entry> _pages = new(StringComparer.Ordinal);
    private readonly TimeProvider _clock;
    private readonly Action<TimeSpan> _due;
    private readonly int _most;
    private readonly TimeSpan _idle;

    /// <summary>Live prompts on <paramref name="clock"/>, which calls <paramref name="expire"/> off the engine's thread when one may have expired; it queues <see cref="Expire"/> there.</summary>
    public LivePrompts(TimeProvider clock, Action expire, int most = DefaultMost, TimeSpan? idle = null)
    {
        _clock = clock;
        _most = most;
        _idle = idle ?? DefaultIdle;
        ITimer? timer = null;
        NeutralFlow.Start(() => timer = clock.CreateTimer(_ => expire(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan));
        _due = due => timer!.Change(due, Timeout.InfiniteTimeSpan);
    }

    public int Count => _pages.Count;

    public async Task<PostOutcome> PostAsync(string key, string theme, PostedForm form, ImmutableArray<object?> models, bool planAnswers, Func<bool>? leaves, Func<(Window Window, Control Root)> mount)
    {
        Expire();
        var values = form.Values.Remove(PlanForms.LiveField);
        if (Live(key, theme, form.Values) is not { } live)
        {
            return await EnginePosts.PostAsync(mount, models, form with { Values = values }, planAnswers, leaves, page => Keep(page with { Key = key, Theme = theme }));
        }

        live.Busy = true;
        var done = true;
        try
        {
            var page = live.Page;
            var status = await FormBinder.ContinueAsync(page.Window, page.Root, page.Models, form with { Values = values }, page.Prompts);
            var outcome = EnginePosts.Answer(page, status, planAnswers, leaves, null);
            done = status != PostStatus.Rendered || !page.Prompts.Opened();
            live.Used = _clock.GetUtcNow();
            return outcome with { Models = page.Models };
        }
        finally
        {
            live.Busy = false;
            if (done)
            {
                Release(live, PostScope.Current);
            }

            Schedule();
        }
    }

    /// <summary>Lets go of the pages last used longer ago than the idle time, their commands left waiting as a replayed page's are.</summary>
    public void Expire()
    {
        var now = _clock.GetUtcNow();
        foreach (var expired in _pages.Values.Where(live => !live.Busy && now - live.Used >= _idle).ToList())
        {
            Release(expired, null);
        }

        Schedule();
    }

    /// <summary>
    /// The live page a post names, when it may take the post: kept for the post's key and theme, not running another step,
    /// holding the steps the post carries, and the post in a scope of its own to hand the models to, sent by the visitor
    /// who opened the prompt, so a leaked <c>_live</c> is no capability for anyone else (ENGINE-501).
    /// </summary>
    private Entry? Live(string key, string theme, ImmutableDictionary<string, string> form) =>
        PostScope.Current is { } post
        && form.TryGetValue(PlanForms.LiveField, out var name) && _pages.TryGetValue(name, out var live) && !live.Busy
        && string.Equals(live.Visitor, post.Visitor, StringComparison.Ordinal)
        && live.Page.Key == key && live.Page.Theme == theme
        && form.TryGetValue(PlanForms.PromptField, out var steps) && live.Page.Prompts.Replay is { } replay
        && string.Equals(steps.ReplaceLineEndings("\n"), replay.ReplaceLineEndings("\n"), StringComparison.Ordinal)
            ? live
            : null;

    private string? Keep(LivePage page)
    {
        while (_pages.Count >= _most && _pages.Values.Where(static live => !live.Busy).MinBy(static live => live.Used) is { } oldest)
        {
            Release(oldest, null);
        }

        if (_pages.Count >= _most || PostScope.Current is not { } post || post.Keep() is not { } scope)
        {
            return null;
        }

        var name = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        _pages[name] = new Entry(name, page, scope) { Used = _clock.GetUtcNow(), Visitor = post.Visitor };
        Schedule();
        return name;
    }

    /// <summary>Unmounts a live page and hands its scope to the post that closed its prompt, or disposes it.</summary>
    private void Release(Entry live, PostScope? to)
    {
        if (!_pages.Remove(live.Name))
        {
            return;
        }

        PageWindows.Unmount(live.Page.Window, live.Page.Root);
        if (to is not null)
        {
            to.Adopt(live.Scope);
            return;
        }

        _ = live.Scope.DisposeAsync().AsTask().ContinueWith(static task => task.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    private void Schedule()
    {
        var oldest = _pages.Values.Where(static live => !live.Busy).Select(static live => (DateTimeOffset?)live.Used).Min();
        _due(oldest is { } used ? TimeSpan.FromTicks(Math.Max(0, (used + _idle - _clock.GetUtcNow()).Ticks)) : Timeout.InfiniteTimeSpan);
    }

    private sealed class Entry(string name, LivePage page, IAsyncDisposable scope)
    {
        public string Name { get; } = name;

        public LivePage Page { get; } = page;

        public IAsyncDisposable Scope { get; } = scope;

        public string? Visitor { get; init; }

        public DateTimeOffset Used { get; set; }

        public bool Busy { get; set; }
    }
}
