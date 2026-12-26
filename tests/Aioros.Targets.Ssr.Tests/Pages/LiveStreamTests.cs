using System.Windows.Input;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Runtime.Slots;

namespace Aioros.Targets.Ssr.Tests.Pages;

public sealed partial class LiveStateTests
{
    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-920")]
    public async Task ALivePagePushesEachValueItsStreamBindingsGiveAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var (site, page, polls) = Polled();
        await site.Handler.GetAsync(Site.Http(), page);
        var (stream, _) = await OpenAsync(site, page);
        var feed = polls[^1].Feed;
        await feed.Subscribed.WaitAsync(token);
        var writes = new List<string>();

        feed.Give("4 of 12 counted");
        writes.Add(await stream.Body.Writes.ReadAsync(token));
        polls[^1].Answer("Harbour ahead");
        writes.Add(await stream.Body.Writes.ReadAsync(token));
        await stream.DisposeAsync();

        Assert.Equal(["data: <p>4 of 12 counted|waiting</p>\n\n", "data: <p>4 of 12 counted|Harbour ahead</p>\n\n"], writes);
        Assert.Equal(1, feed.Subscriptions);
        Assert.Equal(0, feed.Open);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-921")]
    public async Task APostOnALiveConnectionWritesTheValuesTheConnectionsStreamsGaveAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var (site, page, polls) = Polled();
        await site.Handler.GetAsync(Site.Http(), page);
        var (stream, name) = await OpenAsync(site, page);
        await using var open = stream;
        var feed = polls[^1].Feed;
        await feed.Subscribed.WaitAsync(token);
        feed.Give("4 of 12 counted");
        await stream.Body.Writes.ReadAsync(token);

        var answer = await PostAsync(site, page, name);

        Assert.Contains("<p>4 of 12 counted|waiting</p>", await AnswerAsync(answer, token), StringComparison.Ordinal);
        Assert.Equal(1, feed.Subscriptions);
    }

    private static (Site Site, PageDefinition Page, List<Polls> Models) Polled()
    {
        var site = new Site();
        var models = new List<Polls>();
        var paths = new MemberPaths(new PollMembers(models), generated: false);
        site.Engine.Plan = new RenderPlan([], [new LiteralNode("<p>"), new ValueNode(paths.Getter("Feed^")), new LiteralNode("|"), new ValueNode(paths.Getter(StreamedPaths.Of("ExitPoll^", "waiting"))), new LiteralNode("</p>")], []);
        site.Engine.Command = static _ => ValueTask.CompletedTask;
        var page = new PageDefinition("/inbox", "Pages/inbox/Page.axaml", _ =>
        {
            var model = new Polls();
            models.Add(model);
            return model;
        }, [], Live: true);
        return (site, page, models);
    }

    private sealed class Polls
    {
        public Feed Feed { get; } = new("polls open");

        public TaskCompletionSource<string> Poll { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public string? Answered { get; private set; }

        public void Answer(string text)
        {
            Answered = text;
            Poll.SetResult(text);
        }
    }

    /// <summary>A cold observable that gives its first value to each subscription as it subscribes, as <c>StartWith</c> does, and each value it is given to its latest one.</summary>
    private sealed class Feed(string first) : IObservable<string>
    {
        private readonly TaskCompletionSource _subscribed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private IObserver<string>? _observer;
        private int _subscriptions;
        private int _open;

        public Task Subscribed => _subscribed.Task;

        public int Subscriptions => Volatile.Read(ref _subscriptions);

        public int Open => Volatile.Read(ref _open);

        public IDisposable Subscribe(IObserver<string> observer)
        {
            Interlocked.Increment(ref _subscriptions);
            Interlocked.Increment(ref _open);
            Volatile.Write(ref _observer, observer);
            observer.OnNext(first);
            _subscribed.TrySetResult();
            return new Unsubscribe(this, observer);
        }

        public void Give(string value)
        {
            Volatile.Read(ref _observer)?.OnNext(value);
        }

        private sealed class Unsubscribe(Feed feed, IObserver<string> observer) : IDisposable
        {
            public void Dispose()
            {
                Interlocked.Decrement(ref feed._open);
                Interlocked.CompareExchange(ref feed._observer, null, observer);
            }
        }
    }

    private sealed class PollMembers(List<Polls> models) : ISlotFallback
    {
        public Func<object, object?> Getter(Type owner, string member) => member switch
        {
            "Feed" => static polls => ((Polls)polls).Feed,
            "ExitPoll" => static polls => ((Polls)polls).Poll.Task,
            MemberPaths.Stream => stream => models.Find(polls => ReferenceEquals(polls.Poll.Task, stream))?.Answered,
            _ => throw new NotSupportedException(member),
        };

        public ValueGetter Getter(SlotSpec spec, MemberPaths paths) => throw new NotSupportedException(spec.Kind);

        public (Type ValueType, Action<object, object?> Set) Setter(Type owner, string member) => throw new NotSupportedException(member);

        public ValueFormatter Formatter(SlotSpec spec, MemberPaths paths) => throw new NotSupportedException(spec.Kind);

        public string Format(SlotSpec spec, object value) => throw new NotSupportedException(spec.Kind);

        public Func<ICommand, object?, ValueTask> Command(Type type) => throw new NotSupportedException(type.Name);

        public Type Type(string name) => throw new NotSupportedException(name);
    }
}
