using System.Collections.Immutable;
using Aioros.Runtime.Caching;
using Aioros.Runtime.Functions;
using Microsoft.Extensions.Logging;

namespace Aioros.Runtime.Tests.Caching;

public sealed class DataVersionsTests
{
    [Fact(Timeout = 30_000)]
    [Trait("AC", "FUNCTIONS-25")]
    public async Task WatchersReceiveInvalidationsInBatchesAsync()
    {
        var versions = new DataVersions();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var watch = versions.WatchAsync(stop.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);

        new EvictingKeys(versions).Invalidate("sales");
        var first = await watch.MoveNextAsync() ? watch.Current : null;
        versions.Invalidate("issues");
        var commanded = DataKeys.Begin();
        new EvictingKeys(versions).Invalidate("issue:7");
        DataKeys.End();
        var second = await watch.MoveNextAsync() ? watch.Current : null;
        versions.InvalidateAll();
        var third = await watch.MoveNextAsync() ? watch.Current : null;
        var watching = versions.Watchers;
        await stop.CancelAsync();
        var after = versions.Watchers;
        versions.Invalidate("late");
        var more = await watch.MoveNextAsync();
        await watch.DisposeAsync();

        Assert.Equal(["sales"], first!.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(["issue:7", "issues"], second!.Keys.Order(StringComparer.Ordinal));
        Assert.False(first.All || second.All);
        Assert.Equal(["issue:7"], commanded.Invalidated);
        Assert.True(third!.All);
        Assert.Equal((1, 0, false), (watching, after, more));
    }

    [Fact(Timeout = 30_000)]
    [Trait("AC", "FUNCTIONS-50")]
    public async Task AnInvalidationMadeWhileAPageLoadsWakesNoLivePageAsync()
    {
        var logs = new Logs();
        var versions = new DataVersions(logs);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var watch = versions.WatchAsync(stop.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        var stamp = versions.Clock;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var later = await LoadAsync(versions, started.Task);
        started.SetResult();
        await later;
        versions.Invalidate("typing");
        var first = await watch.MoveNextAsync() ? watch.Current : null;
        await stop.CancelAsync();

        Assert.Equal(("typing", false), (string.Join(",", first!.Keys.Order(StringComparer.Ordinal)), first.All));
        Assert.False(versions.Current(stamp, ["rooms"]));
        Assert.Equal(2, logs.Warnings.Count);
        Assert.All(logs.Warnings, static warning => Assert.StartsWith("/r/{room} invalidated ", warning, StringComparison.Ordinal));
        Assert.Contains(logs.Warnings, static warning => warning.Contains("invalidated every key", StringComparison.Ordinal));
    }

    private static async Task<Task> LoadAsync(DataVersions versions, Task started)
    {
        LoadOrigins.Enter("/r/{room}");
        await Task.Yield();
        return LaterAsync(versions, started);
    }

    private static async Task LaterAsync(DataVersions versions, Task started)
    {
        await started;
        versions.Invalidate("rooms");
        versions.InvalidateAll();
        versions.Invalidate("rooms");
    }

    private sealed class Logs : ILogger<DataVersions>
    {
        private ImmutableList<string> _warnings = [];

        public ImmutableList<string> Warnings => Volatile.Read(ref _warnings);

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                ImmutableInterlocked.Update(ref _warnings, static (warnings, text) => warnings.Add(text), formatter(state, exception));
            }
        }
    }
}
