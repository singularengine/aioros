using Aioros.Hosting;
using Aioros.Targets.Desktop.Tests.Navigation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Aioros.Targets.Desktop.Tests.Hosting;

public sealed class HostRoleTests
{
    private const string Remote = "--Aioros:Server=http://server.test";

    [Fact]
    [Trait("AC", "DESKTOP-41")]
    public void TheRoleFollowsHowTheAppStarts()
    {
        var none = new ConfigurationBuilder().Build();
        var remote = new ConfigurationBuilder().AddInMemoryCollection([new(AiorosFunctionRegistration.ServerSetting, "http://server.test")]).Build();
        var inProcess = AiorosHost.CreateBuilder([AiorosMode.DesktopFlag], App());
        var client = AiorosHost.CreateBuilder([Remote, AiorosMode.DesktopFlag], App());

        Assert.Equal(AiorosRole.Server, AiorosMode.From([], none).Role);
        Assert.Equal(AiorosRole.Server, AiorosMode.From([], remote).Role);
        Assert.Equal(AiorosRole.Server, AiorosMode.From([AiorosMode.PrecompileOption + "/tmp/plans.json"], none).Role);
        Assert.Equal(AiorosRole.InProcess, AiorosMode.From([AiorosMode.DesktopFlag], none).Role);
        Assert.Equal(AiorosRole.Client, AiorosMode.From([AiorosMode.DesktopFlag], remote).Role);
        Assert.Equal(AiorosRole.InProcess, inProcess.Role);
        Assert.Equal(AiorosRole.Client, client.Role);
        Assert.Equal(new Uri("http://server.test"), Mode(client).Server);
        Assert.Null(Mode(inProcess).Server);
    }

    [Fact]
    [Trait("AC", "PRODUCTION-36")]
    public void AnAppKnowsItIsBeingPrecompiled()
    {
        var precompiling = AiorosHost.CreateBuilder([AiorosMode.PrecompileOption + "aioros.plans.json"], App());
        var website = AiorosHost.CreateBuilder([], App());
        var desktop = AiorosHost.CreateBuilder([AiorosMode.DesktopFlag], App());

        Assert.Equal((true, false, false), (precompiling.Precompiling, website.Precompiling, desktop.Precompiling));
    }

    [Fact]
    [Trait("AC", "DESKTOP-42")]
    public async Task ServerRegistrationsAreSkippedInTheClientAsync()
    {
        var web = WebApplication.CreateBuilder();
        web.WebHost.UseTestServer();
        web.Services.AddSingleton(AiorosMode.From([], web.Configuration));

        var ran = new List<(AiorosRole, bool, string)>();
        foreach (var builder in (WebApplicationBuilder[])[web, AiorosHost.CreateBuilder([AiorosMode.DesktopFlag], App()), AiorosHost.CreateBuilder([Remote, AiorosMode.DesktopFlag], App())])
        {
            var signals = new Signals();
            builder.Services.AddSingleton(signals);
            builder.Server(services => services.AddSingleton<Store>().AddHostedService<Seeder>());
            await using var app = builder.Build();
            await app.StartAsync(TestContext.Current.CancellationToken);
            ran.Add((builder.Role, app.Services.GetService<Store>() is not null, string.Join(",", signals.Started)));
            await app.StopAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal((AiorosRole.Server, true, "seeder"), ran[0]);
        Assert.Equal((AiorosRole.InProcess, true, "seeder"), ran[1]);
        Assert.Equal((AiorosRole.Client, false, string.Empty), ran[2]);
    }

    [Fact]
    [Trait("AC", "DESKTOP-112")]
    public async Task TheInstalledClientReadsTheClientSettingsAsync()
    {
        var root = Directory.CreateTempSubdirectory("aioros-client-settings-");
        try
        {
            await File.WriteAllTextAsync(Path.Combine(root.FullName, "appsettings.json"), """{ "Shop": { "Banner": "server" } }""", TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(root.FullName, AiorosHost.ClientSettingsFile), """{ "Shop": { "Banner": "client", "Theme": "dark" } }""", TestContext.Current.CancellationToken);
            var contentRoot = "--contentRoot=" + root.FullName;

            var client = AiorosHost.CreateBuilder([contentRoot, Remote, AiorosMode.DesktopFlag], App());
            var overridden = AiorosHost.CreateBuilder([contentRoot, Remote, AiorosMode.DesktopFlag, "--Shop:Banner=argument"], App());
            var inProcess = AiorosHost.CreateBuilder([contentRoot, AiorosMode.DesktopFlag], App());
            var website = AiorosHost.CreateBuilder([contentRoot], App());
            var launched = AiorosHost.CreateBuilder([Remote, AiorosMode.DesktopFlag], App(), installedFolder: root.FullName);

            Assert.Equal(("client", "dark"), (client.Configuration["Shop:Banner"], client.Configuration["Shop:Theme"]));
            Assert.Equal("argument", overridden.Configuration["Shop:Banner"]);
            Assert.Equal(("server", null), (inProcess.Configuration["Shop:Banner"], inProcess.Configuration["Shop:Theme"]));
            Assert.Equal(("server", null), (website.Configuration["Shop:Banner"], website.Configuration["Shop:Theme"]));
            Assert.Equal(("client", "dark"), (launched.Configuration["Shop:Banner"], launched.Configuration["Shop:Theme"]));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    [Trait("AC", "DESKTOP-113")]
    public async Task AnInstalledAppsContentRootIsItsFolderAsync()
    {
        var folder = Directory.CreateTempSubdirectory("aioros-installed-");
        try
        {
            await File.WriteAllTextAsync(Path.Combine(folder.FullName, "appsettings.json"), """{ "Shop": { "Banner": "installed" } }""", TestContext.Current.CancellationToken);

            var inProcess = AiorosHost.CreateBuilder([AiorosMode.DesktopFlag], App(), installedFolder: folder.FullName);
            var client = AiorosHost.CreateBuilder([Remote, AiorosMode.DesktopFlag], App(), installedFolder: folder.FullName);
            var developed = AiorosHost.CreateBuilder([AiorosMode.DesktopFlag], App());

            Assert.Equal(AiorosRole.InProcess, inProcess.Role);
            Assert.Equal(Path.TrimEndingDirectorySeparator(folder.FullName), Path.TrimEndingDirectorySeparator(inProcess.Environment.ContentRootPath));
            Assert.Equal(Path.TrimEndingDirectorySeparator(folder.FullName), Path.TrimEndingDirectorySeparator(client.Environment.ContentRootPath));
            Assert.Equal(("installed", "installed"), (inProcess.Configuration["Shop:Banner"], client.Configuration["Shop:Banner"]));
            Assert.Equal(Path.TrimEndingDirectorySeparator(Directory.GetCurrentDirectory()), Path.TrimEndingDirectorySeparator(developed.Environment.ContentRootPath));
            Assert.NotEqual("installed", developed.Configuration["Shop:Banner"]);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    [Trait("AC", "DESKTOP-43")]
    public async Task HostedServicesOutsideTheServerRunInTheClientAsync()
    {
        var builder = AiorosHost.CreateBuilder([Remote, AiorosMode.DesktopFlag], App());
        var signals = new Signals();
        builder.Services.AddSingleton(signals);
        builder.Services.AddHostedService<Feed>();
        builder.Server(services => services.AddHostedService<Seeder>());
        await using var app = builder.Build();

        await app.StartAsync(TestContext.Current.CancellationToken);
        await app.StopAsync(TestContext.Current.CancellationToken);

        Assert.Equal(AiorosRole.Client, builder.Role);
        Assert.Equal(["feed"], signals.Started);
    }

    private static AiorosMode Mode(WebApplicationBuilder builder) =>
        (AiorosMode)builder.Services.Last(service => service.ServiceType == typeof(AiorosMode)).ImplementationInstance!;

    private static AiorosApp App() => new([], static () => typeof(TestApp), typeof(DesktopFixture).Assembly, AppContext.BaseDirectory);

    internal sealed class Signals
    {
        public List<string> Started { get; } = [];
    }

    internal sealed class Store
    {
        public string Name { get; } = "games";
    }

    internal sealed class Seeder(Signals signals) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken)
        {
            signals.Started.Add("seeder");
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    internal sealed class Feed(Signals signals) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken)
        {
            signals.Started.Add("feed");
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
