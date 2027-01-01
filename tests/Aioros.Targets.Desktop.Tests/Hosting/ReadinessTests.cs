using System.Collections.Immutable;
using System.Net;
using Aioros.Hosting;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Desktop.Tests.Navigation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Aioros.Targets.Desktop.Tests.Hosting;

public sealed class ReadinessTests
{
    private const string Check = "aioros-pages";

    [Fact]
    [Trait("AC", "SSR-1003")]
    public async Task ReadinessFailsWhileTheServerCannotRenderAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var failed = new DeferredPageEngine(static () => Task.FromException<IPageEngine>(new InvalidOperationException("Default font family name can't be null or empty.")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => failed.Engine);
        var starts = 0;
        var pending = new TaskCompletionSource<IPageEngine>();
        var starting = new DeferredPageEngine(() =>
        {
            starts++;
            return pending.Task;
        });
        _ = starting.Engine;

        var broken = await ProbeAsync(failed, token);
        var waiting = await ProbeAsync(starting, token);

        Assert.Equal((HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK), (broken.Health, broken.Alive));
        Assert.Equal((HealthStatus.Unhealthy, "The page engine failed to start: Default font family name can't be null or empty."), (broken.Entry.Status, broken.Entry.Description));
        Assert.Contains("ready", broken.Entry.Tags);
        Assert.IsType<InvalidOperationException>(broken.Entry.Exception);
        Assert.Equal((HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK), (waiting.Health, waiting.Alive));
        Assert.Equal((HealthStatus.Unhealthy, "The page engine is starting."), (waiting.Entry.Status, waiting.Entry.Description));
        Assert.Equal(1, starts);
    }

    [Fact]
    [Trait("AC", "SSR-1004")]
    public async Task ReadinessPassesOnceTheServerCanRenderAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var running = new DeferredPageEngine(static () => Task.FromResult<IPageEngine>(new IdleEngine()));
        await running.Engine;
        var starts = 0;
        var precompiled = new DeferredPageEngine(() =>
        {
            starts++;
            return Task.FromResult<IPageEngine>(new IdleEngine());
        });

        var started = await ProbeAsync(running, token);
        var deferred = await ProbeAsync(precompiled, token);

        Assert.Equal((HttpStatusCode.OK, HealthStatus.Healthy, "The page engine renders pages."), (started.Health, started.Entry.Status, started.Entry.Description));
        Assert.Equal((HttpStatusCode.OK, HealthStatus.Healthy, "The plans answer the pages; the page engine starts when a page needs it."), (deferred.Health, deferred.Entry.Status, deferred.Entry.Description));
        Assert.Equal((0, false), (starts, precompiled.Started));
    }

    private static async Task<(HttpStatusCode Health, HttpStatusCode Alive, HealthReportEntry Entry)> ProbeAsync(DeferredPageEngine engine, CancellationToken token)
    {
        var builder = AiorosHost.CreateBuilder(["--environment=Production"], new AiorosApp([], static () => typeof(TestApp), typeof(DesktopFixture).Assembly, AppContext.BaseDirectory));
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(engine);
        await using var app = builder.Build();
        app.MapHealthChecks("/health");
        app.MapHealthChecks("/alive", new HealthCheckOptions { Predicate = static check => check.Tags.Contains("live") });
        app.MapAioros();
        await app.StartAsync(token);
        using var client = app.GetTestClient();
        using var health = await client.GetAsync(new Uri("/health", UriKind.Relative), token);
        using var alive = await client.GetAsync(new Uri("/alive", UriKind.Relative), token);
        var report = await app.Services.GetRequiredService<HealthCheckService>().CheckHealthAsync(token);
        await app.StopAsync(token);
        return (health.StatusCode, alive.StatusCode, report.Entries[Check]);
    }

    private sealed class IdleEngine : IPageEngine
    {
        public ValueTask<CompiledPage> RenderAsync(PageDefinition page, ImmutableArray<object?> models, string theme, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<PostOutcome> PostAsync(PageDefinition page, ImmutableArray<object?> models, ImmutableDictionary<string, string> form, ImmutableArray<PostedFile> files, string theme, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
