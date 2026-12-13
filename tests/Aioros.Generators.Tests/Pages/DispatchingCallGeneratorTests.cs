namespace Aioros.Generators.Tests.Pages;

public sealed class DispatchingCallGeneratorTests
{
    private const string Feeds = """
        using System;
        using System.Reactive.Subjects;
        using MediatR;
        using Prism.Events;
        using Mvvm = GalaSoft.MvvmLight.Messaging;
        using Toolkit = Microsoft.Toolkit.Mvvm.Messaging;

        namespace App.Models
        {
            public sealed record Saved(int Page);

            public sealed record Ping(int Page) : IRequest<int>;

            public sealed record Pinged(int Page) : INotification;

            public sealed class SavedEvent : PubSubEvent<Saved> { }

            public sealed class Counter : IObserver<int>
            {
                public int Total { get; private set; }

                public void OnNext(int value) => Total += value;

                public void OnError(Exception error) { }

                public void OnCompleted() { }
            }

            public sealed class FeedModel(IObserver<int> observer, IEventAggregator aggregator, IMediator mediator, ISender sender, IPublisher publisher, Mvvm.IMessenger messenger) : GalaSoft.MvvmLight.ViewModelBase
            {
                private readonly Subject<int> _subject = new();
                private readonly BehaviorSubject<int> _behavior = new(0);
                private readonly ReplaySubject<int> _replay = new();
                private readonly AsyncSubject<int> _async = new();
                private readonly ISubject<int> _held = new Subject<int>();
                private readonly Counter _counter = new();
                private SavedEvent? _saved;
                private Subject<int>? _created;
                private Ping? _ping;

                public int Page { get; set; }

                public void Next() => _subject.OnNext(Page);

                public void Behave() => _behavior.OnNext(Page);

                public void Replay() => _replay.OnNext(Page);

                public void End() => _async.OnCompleted();

                public void Fail() => _held.OnError(new InvalidOperationException());

                public void Observe() => observer.OnNext(Page);

                public void Publish() => aggregator.GetEvent<SavedEvent>().Publish(new Saved(Page));

                public void Mediate() => _ = mediator.Send(new Ping(Page));

                public void Notify() => _ = mediator.Publish(new Pinged(Page));

                public void Sent() => _ = sender.Send(new Ping(Page));

                public void Published() => _ = publisher.Publish(new Pinged(Page));

                public void Instance() => _ = new Mediator().Send(new Ping(Page));

                public void Lit() => Mvvm.Messenger.Default.Send(new Saved(Page));

                public void Injected() => messenger.Send(new Saved(Page));

                public void Announce() => Broadcast(0, Page, nameof(Page));

                public void Old() => Toolkit.WeakReferenceMessenger.Default.Send(new Saved(Page), 0);

                public void Fetch() => _saved = aggregator.GetEvent<SavedEvent>();

                public void Open() => _created = new Subject<int>();

                public void Request() => _ping = new Ping(Page);

                public void Tally() => _counter.OnNext(Page);
            }
        }
        """;

    private const string Waits = """
        using System;
        using System.Threading;
        using System.Threading.Channels;
        using System.Threading.Tasks;

        namespace App.Models
        {
            public sealed class WorkModel(IProgress<int> progress)
            {
                private readonly TaskCompletionSource<bool> _answer = new();
                private readonly TaskCompletionSource _done = new();
                private readonly Progress<int> _reported = new();
                private CancellationTokenSource _cancellation = new();
                private Channel<int> _channel = Channel.CreateUnbounded<int>();

                public int Page { get; set; }

                public bool Finished { get; set; }

                public void Answer() => _answer.SetResult(true);

                public void Accept() => _answer.TrySetResult(true);

                public void Fault() => _answer.TrySetException(new InvalidOperationException());

                public void Drop() => _answer.TrySetCanceled();

                public void Finish() => _done.SetResult();

                public void Stop() => _cancellation.Cancel();

                public void Halt() => _ = _cancellation.CancelAsync();

                public void Later() => _cancellation.CancelAfter(1000);

                public void Tell() => progress.Report(Page);

                public void Told() => ((IProgress<int>)_reported).Report(Page);

                public void Write() => _channel.Writer.TryWrite(Page);

                public void Written() => _ = _channel.Writer.WriteAsync(Page);

                public void Close() => _channel.Writer.Complete();

                public void Posted() => SynchronizationContext.Current?.Post(_ => Page = 0, null);

                public void Sent() => SynchronizationContext.Current?.Send(_ => Page = 0, null);

                public void Arm() => _cancellation = new CancellationTokenSource();

                public void Check() => Finished = _cancellation.Token.IsCancellationRequested;

                public void Done() => Finished = _answer.Task.IsCompleted;

                public void Open() => _channel = Channel.CreateUnbounded<int>();
            }
        }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-435")]
    public void ACommandThatPublishesToAnEventAggregatorAMediatorOrAnObserverIsNotListed()
    {
        var page = Assert.Single(new GeneratorHarness()
            .Library("Avalonia.Base", ToolkitStubs.Avalonia, Libraries.Framework)
            .Library("System.Reactive", DispatcherStubs.Reactive, Libraries.Framework)
            .Library("Prism", DispatcherStubs.Prism, Libraries.Framework)
            .Library("MediatR", DispatcherStubs.MediatR, Libraries.Framework)
            .Library("GalaSoft.MvvmLight", DispatcherStubs.MvvmLight, Libraries.Framework)
            .Library("Microsoft.Toolkit.Mvvm", DispatcherStubs.LegacyToolkit, Libraries.Framework)
            .Library("Shop.Modules", [Feeds], Libraries.FrameworkAndLibraries)
            .ReferencedSource("Models.cs", Feeds)
            .Xaml("Pages/feed/Page.axaml", Buttons(["Next", "Behave", "Replay", "End", "Fail", "Observe", "Publish", "Mediate", "Notify", "Sent", "Published", "Instance", "Lit", "Injected", "Announce", "Old", "Fetch", "Open", "Request", "Tally"]), "FeedModel")
            .Run().Pages(out _));

        Assert.Equal(["Fetch()", "Open()", "Request()", "Tally()"], page.AnywhereCommands);
    }

    [Fact]
    [Trait("AC", "GENERATOR-436")]
    public void ACommandThatCompletesCancelsOrReportsToAWaiterRegisteredElsewhereIsNotListed()
    {
        var page = Assert.Single(new GeneratorHarness()
            .Source(Waits)
            .Xaml("Pages/work/Page.axaml", Buttons(["Answer", "Accept", "Fault", "Drop", "Finish", "Stop", "Halt", "Later", "Tell", "Told", "Write", "Written", "Close", "Posted", "Sent", "Arm", "Check", "Done", "Open"]), "WorkModel")
            .Run().Pages(out _));

        Assert.Equal(["Arm()", "Check()", "Done()", "Open()"], page.AnywhereCommands);
    }

    private static string Buttons(string[] commands) =>
        "<StackPanel>" + string.Concat(commands.Select(command => $$"""<Button Command="{Binding {{command}}}" />""")) + "</StackPanel>";
}
