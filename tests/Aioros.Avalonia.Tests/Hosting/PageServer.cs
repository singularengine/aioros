using Aioros.Avalonia.Tests.Models;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Pages;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Aioros.Avalonia.Tests.Hosting;

internal static class PageServer
{
    public const string ErrorTitle = "Something went wrong";

    public static Task<WebApplication> StartAsync(EngineFixture fixture, params PageDefinition[] pages) => StartAsync(fixture, fixture.Engine, null, pages);

    /// <summary>A server with services of the test's own and middleware it runs before the pages, such as one that signs a user in.</summary>
    public static Task<WebApplication> StartWithAsync(EngineFixture fixture, Action<IServiceCollection> services, Action<WebApplication> before, params PageDefinition[] pages) =>
        StartAsync(fixture, fixture.Engine, null, pages, services, before);

    /// <summary>A server listening on a free local port, for a browser to load and post its pages, as an app's does, answering through the plan where it can.</summary>
    public static Task<WebApplication> StartServedAsync(EngineFixture fixture, params PageDefinition[] pages) => StartAsync(fixture, fixture.Engine, new Plans.AdapterSlotResolver(), pages, served: true);

    /// <summary>The address a served server listens on.</summary>
    public static string Address(WebApplication app) =>
        app.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>().Features.Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()!.Addresses.First();

    /// <summary>A server whose posts the plan answers as an app's does, through the adapter's field resolver, beside <paramref name="engine"/>.</summary>
    public static Task<WebApplication> StartPlannedAsync(EngineFixture fixture, IPageEngine engine, params PageDefinition[] pages) => StartAsync(fixture, engine, new Plans.AdapterSlotResolver(), pages);

    /// <summary>A server for an app's generated pages, with the app's services, whose posts the plan answers through the adapter's field resolver when <paramref name="planned"/>.</summary>
    public static Task<WebApplication> StartAppAsync(EngineFixture fixture, IPageEngine engine, bool planned, Action<IServiceCollection> services, IEnumerable<PageDefinition> pages) =>
        StartAsync(fixture, engine, planned ? new Plans.AdapterSlotResolver() : null, [.. pages], services);

    private static async Task<WebApplication> StartAsync(EngineFixture fixture, IPageEngine engine, IFieldResolver? fields, PageDefinition[] pages, Action<IServiceCollection>? services = null, Action<WebApplication>? before = null, bool served = false)
    {
        var builder = WebApplication.CreateBuilder();
        if (served)
        {
            builder.WebHost.UseUrls("http://127.0.0.1:0");
        }
        else
        {
            builder.WebHost.UseTestServer();
        }

        builder.Logging.ClearProviders().AddProvider(fixture.Logs);
        builder.Services.AddAiorosPages(new SsrOptions { Error = new PageDefinition("/_error", "Pages/Simple/Page.axaml", static _ => new Article(ErrorTitle), []) })
            .AddSingleton(engine);
        if (fields is not null)
        {
            builder.Services.AddSingleton(fields);
        }

        services?.Invoke(builder.Services);

        var app = builder.Build();
        app.UseExceptionHandler(static errors => errors.Run(static http => http.RequestServices.GetRequiredService<PageHandler>().ErrorAsync(http)));
        before?.Invoke(app);
        app.MapAiorosPages(pages);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    public static PageDefinition Page(string route, string folder, Func<IServiceProvider, object?> model) => new(route, $"Pages/{folder}/Page.axaml", model, []);
}
