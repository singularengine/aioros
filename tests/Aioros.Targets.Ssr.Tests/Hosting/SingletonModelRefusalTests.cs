using Aioros.Pages;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Tests.Pages;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Ssr.Tests.Hosting;

public sealed class SingletonModelRefusalTests
{
    [Fact]
    [Trait("AC", "SSR-974")]
    public async Task AWebsiteWhosePageModelIsASingletonDoesNotStartAsync()
    {
        var refused = Assert.Throws<InvalidOperationException>(() => Map(static services => services.AddSingleton<Ledger>()));
        await using var scoped = Map(static services => services.AddScoped<Ledger>());
        await using var created = Map(static _ => { });

        Assert.Equal(
            "The website cannot serve '/ledger': its model Aioros.Targets.Ssr.Tests.Hosting.SingletonModelRefusalTests+Ledger is registered as a singleton, so every visitor would be shown the state the last one posted. "
            + "Register it with AddScoped or AddTransient, or leave it out of the container for the page to create it; keep what visitors share in a service the model is given.",
            refused.Message);
    }

    private static WebApplication Map(Action<IServiceCollection> register)
    {
        var site = new Site();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddAiorosPages(site.Options);
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache);
        register(builder.Services);
        var app = builder.Build();
        app.MapAiorosPages([new PageDefinition("/ledger", "Pages/ledger/Page.axaml", static services => services.GetService<Ledger>() ?? new Ledger(), []) { Snapshot = new PageSnapshot([], [], "ledger"), Models = [typeof(Ledger)] }]);
        return app;
    }

    private sealed class Ledger : IPageModel
    {
        public string Title => "Ledger";
    }
}
