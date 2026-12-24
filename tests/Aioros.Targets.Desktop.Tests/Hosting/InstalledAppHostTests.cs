using System.Reflection;
using Aioros.Hosting;
using Aioros.Runtime.Pages;
using Aioros.Runtime.SignIn;
using Aioros.Targets.Desktop.Hosting;
using Aioros.Targets.Desktop.Tests.Navigation;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Media.Transformation;
using Avalonia.Styling;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;

namespace Aioros.Targets.Desktop.Tests.Hosting;

public sealed class InstalledAppHostTests(DesktopFixture fixture)
{
    [Fact(Timeout = 30_000)]
    [Trait("AC", "DESKTOP-52")]
    public async Task TheDesktopLifetimeShutsDownWhenTheHostStopsAsync()
    {
        using var stopping = new CancellationTokenSource();
        var lifetime = new Lifetime();

        var shutDown = await fixture.OnUiAsync(async () =>
        {
            using var registration = DesktopHost.ShutDownWhenStopping(lifetime.Shutdown, stopping.Token);
            var before = lifetime.ShutDown.Task.IsCompleted;
            await stopping.CancelAsync();
            await lifetime.ShutDown.Task.WaitAsync(TestContext.Current.CancellationToken);
            return (before, Environment.CurrentManagedThreadId == lifetime.Thread);
        });

        Assert.Equal((false, true), shutDown);
    }

    [Fact(Timeout = 30_000)]
    [Trait("AC", "DESKTOP-151")]
    public async Task TheHostsStopShutsTheWindowDownAheadOfAFloodedUiThreadAsync()
    {
        using var stopping = new CancellationTokenSource();
        var lifetime = new Lifetime();
        var floods = 0;
        var posted = 1;
        var atShutdown = 0;
        using var registration = DesktopHost.ShutDownWhenStopping(() =>
        {
            atShutdown = Volatile.Read(ref floods);
            lifetime.Shutdown();
        }, stopping.Token);
        void Flood()
        {
            Interlocked.Increment(ref floods);
            for (var copy = 0; copy < 2 && Volatile.Read(ref posted) < 20_000; copy++)
            {
                Interlocked.Increment(ref posted);
                global::Avalonia.Threading.Dispatcher.UIThread.Post(Flood);
            }
        }

        await fixture.OnUiAsync(() =>
        {
            global::Avalonia.Threading.Dispatcher.UIThread.Post(Flood);
            return Task.FromResult(true);
        });
        var atStop = 0;
        using var stopped = stopping.Token.Register(() => atStop = Volatile.Read(ref floods));
        await stopping.CancelAsync();
        await lifetime.ShutDown.Task.WaitAsync(TestContext.Current.CancellationToken);
        Volatile.Write(ref posted, 20_000);

        Assert.InRange(atShutdown - atStop, 0, 64);
    }

    [Fact]
    [Trait("AC", "DESKTOP-115")]
    public async Task AWindowThatFailsToOpenEndsTheAppWithItsErrorAsync()
    {
        var logs = new OpeningLogs();
        var exits = new List<int>();

        var (failed, opened) = await fixture.OnUiAsync(async () =>
        {
            var broken = new Window { Content = new Border { Classes = { "spin" } } };
            broken.Styles.Add(new Style(selector => selector.OfType<Border>().Class("spin"))
            {
                Animations =
                {
                    new Animation
                    {
                        Duration = TimeSpan.FromSeconds(1),
                        Children = { new KeyFrame { Cue = new Cue(1), Setters = { new Setter(Visual.RenderTransformProperty, TransformOperations.Parse("rotate(360deg)")) } } },
                    },
                },
            });
            await DesktopOpening.OrExitAsync(() => { broken.Show(); return Task.CompletedTask; }, logs, exits.Add);
            broken.Close();
            var failed = (exits.ToArray(), logs.Entries);
            exits.Clear();
            var window = new Window();
            await DesktopOpening.OrExitAsync(() => { window.Show(); return Task.CompletedTask; }, logs, exits.Add);
            window.Close();
            return (failed, (exits.Count, logs.Entries.Count));
        });

        Assert.Equal([1], failed.Item1);
        var entry = Assert.Single(failed.Entries);
        Assert.StartsWith("Critical: ", entry, StringComparison.Ordinal);
        Assert.Contains("No animator registered for the property RenderTransform", entry, StringComparison.Ordinal);
        Assert.Equal((0, 1), opened);
    }

    [Fact]
    [Trait("AC", "DESKTOP-53")]
    public void TheBakedOriginIsTheInstalledAppsServerOutsideDevelopment()
    {
        var none = new ConfigurationBuilder().Build();
        var configured = new ConfigurationBuilder().AddInMemoryCollection([new(AiorosFunctionRegistration.ServerSetting, "http://dev.test:5317")]).Build();
        const string Baked = "https://shop.example";

        var installed = AiorosMode.From([AiorosMode.DesktopFlag], none, Baked);
        var overridden = AiorosMode.From([AiorosMode.DesktopFlag], configured, Baked);
        var development = AiorosMode.From([AiorosMode.DesktopFlag], none, Baked, development: true);
        var devServer = AiorosMode.From([AiorosMode.DesktopFlag], configured, Baked, development: true);
        var website = AiorosMode.From([], none, Baked);
        var built = AiorosHost.CreateBuilder([AiorosMode.DesktopFlag, "--environment=Production"], App() with { Server = Baked });
        var developing = AiorosHost.CreateBuilder([AiorosMode.DesktopFlag, "--environment=Development"], App() with { Server = Baked });

        Assert.Equal((AiorosRole.Client, new Uri(Baked)), (installed.Role, installed.Server));
        Assert.Equal(new Uri("http://dev.test:5317"), overridden.Server);
        Assert.Equal((AiorosRole.InProcess, null), (development.Role, development.Server));
        Assert.Equal(new Uri("http://dev.test:5317"), devServer.Server);
        Assert.Equal((AiorosRole.Server, null), (website.Role, website.Server));
        Assert.Equal(AiorosRole.Client, built.Role);
        Assert.Equal(AiorosRole.InProcess, developing.Role);
    }

    [Fact]
    [Trait("AC", "SIGNIN-12")]
    public void TheSignInIsComposedForTheRoleOfTheHost()
    {
        var web = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        web.Services.AddSingleton(AiorosMode.From([], web.Configuration));
        var inProcess = AiorosHost.CreateBuilder([AiorosMode.DesktopFlag], App());
        var client = AiorosHost.CreateBuilder(["--Aioros:Server=http://server.test", AiorosMode.DesktopFlag], App());
        foreach (var builder in (WebApplicationBuilder[])[web, inProcess, client])
        {
            builder.AddInstalledAppSignIn(static core => core.SetDefaultApplicationEntity<Application>());
        }

        using var clientServices = client.Services.BuildServiceProvider();
        var functions = new FakeHandlerBuilder(clientServices);
        foreach (var configure in clientServices.GetRequiredService<IOptionsMonitor<HttpClientFactoryOptions>>().Get("games").HttpMessageHandlerBuilderActions)
        {
            configure(functions);
        }

        var data = (RemoteLoaderResults)clientServices.GetRequiredService<ILoaderResults>();
        var handlers = new List<HttpMessageHandler>();
        for (var handler = typeof(HttpMessageInvoker).GetField("_handler", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(data.Http) as HttpMessageHandler; handler is not null; handler = (handler as DelegatingHandler)?.InnerHandler)
        {
            handlers.Add(handler);
        }


        Assert.True(Registered<IOpenIddictApplicationManager>(web));
        Assert.True(Registered<InstalledAppSignInOptions>(web));
        Assert.Contains(web.Services, service => service.ImplementationType?.Name == "ClientRegistration");
        Assert.False(Registered<SignInClient>(web));
        Assert.False(Registered<IOpenIddictApplicationManager>(inProcess));
        Assert.False(Registered<SignInClient>(inProcess));
        Assert.False(Registered<InstalledAppSignInOptions>(inProcess));
        Assert.True(Registered<Aioros.SignIn.InstalledAppSessions>(web));
        Assert.True(Registered<Aioros.SignIn.InstalledAppSessions>(inProcess));
        Assert.False(Registered<Aioros.SignIn.InstalledAppSessions>(client));
        Assert.False(Registered<IOpenIddictApplicationManager>(client));
        Assert.Equal("/login", clientServices.GetRequiredService<SignInClient>().Options.SignInPath);
        Assert.Contains(functions.AdditionalHandlers, static added => added is SignedInHandler);
        Assert.Single(handlers.OfType<SignedInHandler>());
        Assert.Equal(new Uri("http://server.test"), data.Http.BaseAddress);
    }

    private static bool Registered<T>(WebApplicationBuilder builder) => builder.Services.Any(static service => service.ServiceType == typeof(T));

    private static AiorosApp App() => new([], static () => typeof(TestApp), typeof(DesktopFixture).Assembly, AppContext.BaseDirectory);

    private sealed class Application
    {
        public string Name { get; } = "app";
    }

    private sealed class FakeHandlerBuilder(IServiceProvider services) : HttpMessageHandlerBuilder
    {
        public override IList<DelegatingHandler> AdditionalHandlers { get; } = [];

        public override string? Name { get; set; }

        public override HttpMessageHandler PrimaryHandler { get; set; } = new HttpClientHandler();

        public override IServiceProvider Services => services;

        public override HttpMessageHandler Build() => PrimaryHandler;
    }

    private sealed class OpeningLogs : ILogger
    {
        public List<string> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add(logLevel + ": " + formatter(state, exception) + " " + exception?.Message);
    }

    private sealed class Lifetime
    {
        public TaskCompletionSource ShutDown { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int Thread { get; private set; }

        public void Shutdown()
        {
            Thread = Environment.CurrentManagedThreadId;
            ShutDown.TrySetResult();
        }
    }
}
