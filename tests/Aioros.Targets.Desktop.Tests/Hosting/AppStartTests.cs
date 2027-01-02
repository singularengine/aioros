using Aioros.Hosting;
using Aioros.Targets.Desktop.Tests.Navigation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Aioros.Targets.Desktop.Tests.Hosting;

public sealed class AppStartTests
{
    [Fact]
    [Trait("AC", "PRODUCTION-42")]
    public async Task APrecompilationExportsThePlansOnceTheAppHasStartedAsync()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var directory = Directory.CreateTempSubdirectory("aioros-precompile-start-");
        try
        {
            var plans = Path.Combine(directory.FullName, "aioros.plans.json");
            var waiting = new WaitingLog();
            var seeding = new Seeding();
            var builder = AiorosHost.CreateBuilder([AiorosMode.PrecompileOption + plans], App());
            builder.Logging.SetMinimumLevel(LogLevel.Debug).AddProvider(waiting);
            builder.Services.AddSingleton(seeding).AddHostedService<Seeder>();
            await using var app = builder.Build();
            var exitCode = Environment.ExitCode;

            var run = app.RunAsync(cancellation);
            await Task.WhenAny(waiting.Logged, run);
            var writtenWhileStarting = File.Exists(plans);
            seeding.Release();
            await run;
            Environment.ExitCode = exitCode;

            Assert.True(waiting.Logged.IsCompletedSuccessfully);
            Assert.False(writtenWhileStarting);
            Assert.Equal((true, false), (seeding.Started, seeding.Cancelled));
            Assert.True(File.Exists(plans));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    [Trait("AC", "PRODUCTION-47")]
    public async Task AWarmupRendersThePagesOnceTheAppHasStartedAsync()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var log = new WarmupLog();
        var seeding = new Seeding();
        var builder = AiorosHost.CreateBuilder(["--urls=http://127.0.0.1:0", "--environment=Production"], App());
        builder.Logging.SetMinimumLevel(LogLevel.Debug).AddProvider(log);
        builder.Services.AddSingleton(seeding).AddHostedService<Seeder>();
        await using var app = builder.Build();

        var start = app.StartAsync(cancellation);
        var first = await Task.WhenAny(log.Waiting, log.Finished);
        var finishedWhileStarting = log.Finished.IsCompleted;
        seeding.Release();
        await start;
        await log.Finished.WaitAsync(cancellation);
        await app.StopAsync(cancellation);

        Assert.Same(log.Waiting, first);
        Assert.False(finishedWhileStarting);
        Assert.Equal((true, false), (seeding.Started, seeding.Cancelled));
    }

    private static AiorosApp App() => new([], static () => typeof(TestApp), typeof(DesktopFixture).Assembly, AppContext.BaseDirectory);

    private sealed class Seeding
    {
        private readonly TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool Started { get; private set; }

        public bool Cancelled { get; private set; }

        public void Release() => release.TrySetResult();

        public async Task SeedAsync(CancellationToken cancellationToken)
        {
            try
            {
                await release.Task.WaitAsync(cancellationToken);
                Started = true;
            }
            catch (OperationCanceledException)
            {
                Cancelled = true;
                throw;
            }
        }
    }

    private sealed class Seeder(Seeding seeding) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken) => seeding.SeedAsync(cancellationToken);

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class WarmupLog : ILoggerProvider, ILogger
    {
        private readonly TaskCompletionSource waiting = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource finished = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Waiting => waiting.Task;

        public Task Finished => finished.Task;

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var message = formatter(state, exception);
            if (message == "The warm-up waits for the app's hosted services to start")
            {
                waiting.TrySetResult();
            }
            else if (message.StartsWith("Warm-up finished", StringComparison.Ordinal))
            {
                finished.TrySetResult();
            }
        }

        public void Dispose()
        {
        }
    }

    private sealed class WaitingLog : ILoggerProvider, ILogger
    {
        private readonly TaskCompletionSource logged = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Logged => logged.Task;

        public ILogger CreateLogger(string categoryName) => categoryName == "Aioros.Hosting.PlanExport" ? this : Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (formatter(state, exception) == "The precompilation waits for the app's hosted services to start")
            {
                logged.TrySetResult();
            }
        }

        public void Dispose()
        {
        }
    }
}
