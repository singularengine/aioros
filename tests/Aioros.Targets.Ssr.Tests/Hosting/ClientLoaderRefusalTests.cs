using Aioros.Pages;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Tests.Pages;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Ssr.Tests.Hosting;

public sealed class ClientLoaderRefusalTests
{
    private static readonly LoaderDefinition Local = new((_, _, _) => ValueTask.FromResult(new LoaderOutcome("machine")), (_, data) => data) { Local = true };

    [Fact]
    [Trait("AC", "CLIENT-32")]
    public async Task TheWebsiteNeverRunsAClientLoaderAsync()
    {
        PageDefinition[][] refused =
        [
            [new PageDefinition("/machine", "Pages/machine/Page.axaml", _ => null, []) { Loader = Local }],
            [new PageDefinition("/machine", "Pages/machine/Page.axaml", _ => null, [new LayoutDefinition("Pages/Layout.axaml", _ => null) { Loader = Local }]) { Platforms = PagePlatforms.Desktop }],
            [new PageDefinition("/machine", "Pages/machine/Page.axaml", _ => null, []) { Platforms = PagePlatforms.Desktop, Views = [new ViewInstance("card", 1, new ViewDefinition("Views/Card.axaml", _ => null) { Loader = Local })] }],
        ];

        var messages = refused.Select(pages => Assert.Throws<InvalidOperationException>(() => Map(pages)).Message).ToList();
        await using var accepted = Map([new PageDefinition("/machine", "Pages/machine/Page.axaml", _ => null, []) { Platforms = PagePlatforms.Desktop, Loader = Local }]);

        Assert.Equal(
            "The website cannot serve '/machine': 'Pages/machine/Page.axaml' has a client loader, which runs on the user's machine only, never on the website (AIOROS054). Mark the page a:Page.Platforms=\"Desktop\" when only the desktop shows it, or rename the loader's file Page.Loader.cs (Layout.Loader.cs, View.Loader.cs) to load its data on the server.",
            messages[0]);
        Assert.Contains("'Pages/Layout.axaml' has a client loader", messages[1], StringComparison.Ordinal);
        Assert.Contains("'Views/Card.axaml' has a client loader", messages[2], StringComparison.Ordinal);
    }

    private static WebApplication Map(PageDefinition[] pages)
    {
        var site = new Site();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options);
        var app = builder.Build();
        app.MapAiorosPages(pages);
        return app;
    }
}
