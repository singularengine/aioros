using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Aioros.Events;
using Aioros.Hosting;
using Aioros.Targets.Desktop.Tests.Navigation;
using Aioros.Targets.Ssr.Development;
using Aioros.Targets.Ssr.Pages;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Aioros.Targets.Desktop.Tests.Development;

public sealed class DevelopmentStopTests
{
    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-530")]
    public async Task StoppingADevelopmentHostLogsNoErrorAsync()
    {
        var stopped = await RunAsync(stop: true);
        var disposed = await RunAsync(stop: false);
        var failing = await Record.ExceptionAsync(() => DevelopmentChannel.InvalidateAsync(new FailingBus(), new PlanCache(), TestContext.Current.CancellationToken));

        Assert.Equal(4, stopped.Services.Length);
        Assert.All(stopped.Services.Concat(disposed.Services), static status => Assert.Equal(TaskStatus.RanToCompletion, status));
        Assert.Empty(stopped.Logged);
        Assert.Empty(disposed.Logged);
        Assert.Equal("broken bus", Assert.IsType<InvalidOperationException>(failing).Message);
    }

    private static async Task<(ImmutableArray<TaskStatus> Services, ImmutableList<string> Logged)> RunAsync(bool stop)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var logs = new Logs();
        var builder = AiorosHost.CreateBuilder(
            ["--environment=Development", "--urls=http://127.0.0.1:0", "--" + AiorosHost.WatchSourcesSetting + "=false", "--" + AiorosHost.DevelopmentToolSetting + "=" + Environment.ProcessId],
            new([], static () => typeof(TestApp), typeof(DesktopFixture).Assembly, AppContext.BaseDirectory));
        builder.Logging.ClearProviders().AddProvider(logs);
        builder.Services.Configure<HostOptions>(static options => options.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.StopHost);
        ImmutableArray<BackgroundService> services;
        await using (var app = builder.Build())
        {
            app.MapAioros();
            services = [.. app.Services.GetServices<IHostedService>().OfType<BackgroundService>()];
            await app.StartAsync(cancellationToken);
            if (stop)
            {
                await app.StopAsync(cancellationToken);
            }
        }

        foreach (var service in services)
        {
            await service.ExecuteTask!.WaitAsync(cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }

        return ([.. services.Select(static service => service.ExecuteTask!.Status)], logs.Entries);
    }

    private sealed class FailingBus : IEventBus
    {
        public ValueTask PublishAsync<TEvent>(TEvent message, CancellationToken cancellationToken)
            where TEvent : notnull => ValueTask.CompletedTask;

        public IAsyncEnumerable<TEvent> SubscribeAsync<TEvent>(CancellationToken cancellationToken)
            where TEvent : notnull => FailAsync<TEvent>(cancellationToken);

        private static async IAsyncEnumerable<TEvent> FailAsync<TEvent>([EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await Task.Yield();
            if (!cancellationToken.IsCancellationRequested)
            {
                throw new InvalidOperationException("broken bus");
            }

            yield break;
        }
    }

    private sealed class Logs : ILoggerProvider, ILogger
    {
        private ImmutableList<string> _entries = [];

        public ImmutableList<string> Entries => Volatile.Read(ref _entries);

        public ILogger CreateLogger(string categoryName) =>
            categoryName.StartsWith("Aioros", StringComparison.Ordinal) || categoryName.StartsWith("Microsoft.Extensions.Hosting", StringComparison.Ordinal) ? this : NullLogger.Instance;

        public void Dispose()
        {
        }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                ImmutableInterlocked.Update(ref _entries, static (entries, entry) => entries.Add(entry), logLevel + ": " + formatter(state, exception) + " " + exception);
            }
        }
    }
}
