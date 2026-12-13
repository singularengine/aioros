using Aioros.Hosting;
using Aioros.Runtime.Functions;
using Aioros.Targets.Desktop.Tests.Navigation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Desktop.Tests.Hosting;

public sealed class ClientBuildHostTests
{
    private const string Remote = "--Aioros:Server=http://server.test";

    [Fact]
    [Trait("AC", "CLIENT-08")]
    public async Task TheServerEntryPointRunsOnlyWhereTheServerRunsAsync()
    {
        var ran = new List<string>();
        var app = App() with
        {
            ServerServices = builder => ran.Add("builder:" + builder.Services.Any(service => service.ServiceType == typeof(AiorosMode))),
            ServerPipeline = web => ran.Add("app:" + ((IEndpointRouteBuilder)web).DataSources.Count),
        };

        var seen = new List<(AiorosRole Role, string Ran)>();
        foreach (var args in (string[][])[[], [AiorosMode.DesktopFlag], [Remote, AiorosMode.DesktopFlag]])
        {
            ran.Clear();
            var builder = AiorosHost.CreateBuilder(args, app);
            var created = string.Join(",", ran);
            await using var web = builder.Build();
            web.MapAioros();
            seen.Add((builder.Role, created + "|" + string.Join(",", ran)));
        }

        Assert.Equal((AiorosRole.Server, "builder:True|builder:True,app:0"), seen[0]);
        Assert.Equal((AiorosRole.InProcess, "builder:True|builder:True,app:0"), seen[1]);
        Assert.Equal((AiorosRole.Client, "|"), seen[2]);
    }

    [Fact]
    [Trait("AC", "CLIENT-09")]
    public async Task TheInstalledClientRegistersTheClientOfEveryFunctionItselfAsync()
    {
        var group = new ServerFunctionGroup(typeof(IGreeter), "greeter", "contract", [], static http => new Greeter(http));
        var client = AiorosHost.CreateBuilder([Remote, AiorosMode.DesktopFlag], App() with { Functions = [group] });
        var inProcess = AiorosHost.CreateBuilder([AiorosMode.DesktopFlag], App() with { Functions = [group] });

        await using var installed = client.Build();
        await using var local = inProcess.Build();
        var greeter = Assert.IsType<Greeter>(installed.Services.GetService<IGreeter>());

        Assert.Equal(new Uri("http://server.test"), greeter.Http.BaseAddress);
        Assert.Null(local.Services.GetService<IGreeter>());
    }

    [Fact]
    [Trait("AC", "CLIENT-10")]
    public void AClientBuildNeverRunsWithoutItsServer()
    {
        var built = App() with { ClientBuild = true, Server = "https://shop.example" };

        var development = Assert.Throws<InvalidOperationException>(() => AiorosHost.CreateBuilder([AiorosMode.DesktopFlag, "--environment=Development"], built));
        var website = Assert.Throws<InvalidOperationException>(() => AiorosHost.CreateBuilder(["--environment=Production"], built));
        var installed = AiorosHost.CreateBuilder([AiorosMode.DesktopFlag, "--environment=Production"], built);
        var configured = AiorosHost.CreateBuilder([Remote, AiorosMode.DesktopFlag, "--environment=Development"], built);

        Assert.StartsWith("This app was built as a client of a remote server (AiorosClientBuild), without its server files and references, so it cannot run with its server in process: it runs only as the installed client.", development.Message, StringComparison.Ordinal);
        Assert.Contains("Set Aioros:Server", development.Message, StringComparison.Ordinal);
        Assert.Contains("build without AiorosServer", development.Message, StringComparison.Ordinal);
        Assert.Contains("cannot run as the website", website.Message, StringComparison.Ordinal);
        Assert.Equal((AiorosRole.Client, AiorosRole.Client), (installed.Role, configured.Role));
    }

    private static AiorosApp App() => new([], static () => typeof(TestApp), typeof(DesktopFixture).Assembly, AppContext.BaseDirectory);

    public interface IGreeter;

    private sealed class Greeter(HttpClient http) : IGreeter
    {
        public HttpClient Http { get; } = http;
    }
}
