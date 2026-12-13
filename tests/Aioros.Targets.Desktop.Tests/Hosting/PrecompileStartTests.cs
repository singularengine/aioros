using Aioros.Hosting;
using Aioros.Targets.Desktop.Tests.Navigation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Aioros.Targets.Desktop.Tests.Hosting;

public sealed class PrecompileStartTests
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
