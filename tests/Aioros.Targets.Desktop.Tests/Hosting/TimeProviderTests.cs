using Aioros.Hosting;
using Aioros.Targets.Desktop.Tests.Navigation;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;

namespace Aioros.Targets.Desktop.Tests.Hosting;

public sealed class TimeProviderTests
{
    [Fact]
    [Trait("AC", "SSR-531")]
    public async Task TheHostGivesTheSystemClockUnlessTheAppGivesItsOwnAsync()
    {
        var clocks = new List<(AiorosRole, bool)>();
        foreach (var builder in (WebApplicationBuilder[])[AiorosHost.CreateBuilder([], App()), AiorosHost.CreateBuilder([AiorosMode.DesktopFlag], App()), AiorosHost.CreateBuilder(["--Aioros:Server=http://server.test", AiorosMode.DesktopFlag], App())])
        {
            builder.Services.AddSingleton<Ticks>();
            builder.Services.AddHostedService<Ticker>();
            await using var app = builder.Build();
            await app.StartAsync(TestContext.Current.CancellationToken);
            clocks.Add((builder.Role, app.Services.GetRequiredService<Ticks>().Clock is Aioros.Runtime.Rendering.PostClock { Inner: var inner } && ReferenceEquals(inner, TimeProvider.System)));
            await app.StopAsync(TestContext.Current.CancellationToken);
        }

        var fake = new FakeTimeProvider();
        var own = AiorosHost.CreateBuilder([], App());
        own.Services.AddSingleton<TimeProvider>(fake);
        var added = WebApplication.CreateBuilder();
        added.Services.AddSingleton<TimeProvider>(fake);
        AiorosHost.AddAioros(added, [], App());
        await using var ownApp = own.Build();
        await using var addedApp = added.Build();

        Assert.Equal([(AiorosRole.Server, true), (AiorosRole.InProcess, true), (AiorosRole.Client, true)], clocks);
        Assert.Same(fake, ownApp.Services.GetRequiredService<TimeProvider>());
        Assert.Same(fake, addedApp.Services.GetRequiredService<TimeProvider>());
    }

    private static AiorosApp App() => new([], static () => typeof(TestApp), typeof(DesktopFixture).Assembly, AppContext.BaseDirectory);

    internal sealed class Ticks
    {
        public TimeProvider? Clock { get; set; }
    }

    internal sealed class Ticker(Ticks ticks, TimeProvider clock) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken)
        {
            ticks.Clock = clock;
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
