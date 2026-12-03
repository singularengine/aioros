using System.Net;
using Aioros.Hosting;
using Aioros.Targets.Desktop.Tests.Navigation;
using Aioros.Targets.Ssr.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Desktop.Tests.Hosting;

public sealed class OwnBuilderTests
{
    [Fact]
    [Trait("AC", "SSR-441")]
    public async Task AiorosIsAddedToABuilderTheAppCreatedAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.Configuration.AddInMemoryCollection([new(AiorosHost.ThemeSetting, "dark")]);
        AiorosHost.AddAioros(builder, [], App());
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(new DeferredPageEngine(static () => Task.FromException<Aioros.Runtime.Rendering.IPageEngine>(new InvalidOperationException("This host renders no page."))));
        await using var app = builder.Build();
        app.MapAioros();
        await app.StartAsync(token);
        using var client = app.GetTestClient();
        using var robots = await client.GetAsync(new Uri("/robots.txt", UriKind.Relative), token);
        var plain = WebApplication.CreateBuilder();
        await using var without = plain.Build();
        var refused = Assert.Throws<InvalidOperationException>(() => without.MapAioros());

        Assert.Equal("dark", app.Services.GetRequiredService<SsrOptions>().Theme);
        Assert.Equal(AiorosRole.Server, builder.Role);
        Assert.Equal(HttpStatusCode.OK, robots.StatusCode);
        Assert.Contains("AiorosApplication.CreateBuilder", refused.Message, StringComparison.Ordinal);
        Assert.Contains("builder.AddAioros(args)", refused.Message, StringComparison.Ordinal);
    }

    private static AiorosApp App() => new([], static () => typeof(TestApp), typeof(DesktopFixture).Assembly, AppContext.BaseDirectory);
}
