using System.Text;
using Aioros.Navigation;
using Aioros.Pages;
using Aioros.Runtime.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Pages;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Aioros.Targets.Ssr.Tests.Pages;

public sealed class GoingBackTests
{
    [Fact]
    [Trait("AC", "SSR-900")]
    public void APageRequestNamesThePageTheVisitorCameFrom()
    {
        string?[] referrers =
        [
            Referrer("X-Aioros-From", "https://example.com/store"),
            Referrer("Referer", "https://example.com/store?tab=2"),
            Referrer("Referer", "https://elsewhere.example/store"),
            Referrer("X-Aioros-From", "/inbox"),
            Referrer(null, null),
        ];

        Assert.Equal(["/store", "/store?tab=2", null, null, null], referrers);
    }

    [Fact]
    [Trait("AC", "SSR-901")]
    public async Task ACommandThatGoesBackAnswersThePageToGoBackToAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var site = new Site();
        site.Engine.Command = static models => ((Returner)models[^1]!).BackAsync();
        site.Engine.PlanFor = static definition => new RenderPlan([], [
            new LiteralNode(definition.Route == "/place"
                ? "<p id=\"place\">Saltglass Lagoon</p><button id=\"back\" name=\"_btn\" value=\"0|\">Back</button>"
                : "<p id=\"home\">Map</p><a id=\"go\" href=\"/place\">Saltglass Lagoon</a>"),
        ], []);
        PageDefinition[] pages = [Page("/home"), Page("/place")];
        var plain = Site.Http(navigator: true);
        plain.Request.Path = "/place";
        plain.Request.Method = "POST";
        plain.Request.ContentType = "application/x-www-form-urlencoded";
        plain.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("_btn=0%7C"));
        plain.Request.Host = new HostString("host");
        plain.Request.Headers.Referer = "http://host/home";
        await site.Handler.PostAsync(plain, pages[1]);
        await using var app = await StartAsync(site, pages, token);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync();
        await page.GotoAsync(Address(app) + "/home");

        await page.ClickAsync("#go");
        await page.WaitForFunctionAsync("() => document.getElementById('place')").WaitAsync(token);
        var opened = await page.EvaluateAsync<int>("() => history.length");
        await page.ClickAsync("#back");
        await page.WaitForFunctionAsync("() => document.getElementById('home') && location.pathname === '/home'").WaitAsync(token);
        var (length, index) = (await page.EvaluateAsync<int>("() => history.length"), await page.EvaluateAsync<int>("() => history.state?.aiorosIndex ?? 0"));

        Assert.Equal((303, "/home"), (plain.Response.StatusCode, plain.Response.Headers.Location.ToString()));
        Assert.Equal((opened, 0), (length, index));
    }

    private static string? Referrer(string? header, string? value)
    {
        var http = new DefaultHttpContext();
        http.Request.Scheme = "https";
        http.Request.Host = new HostString("example.com");
        http.Request.Path = "/inbox";
        if (header is not null)
        {
            http.Request.Headers[header] = value;
        }

        return PageModels.Request(http).Referrer;
    }

    private static string Address(WebApplication app) => app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();

    private static async Task<WebApplication> StartAsync(Site site, PageDefinition[] pages, CancellationToken token)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddHttpContextAccessor().AddPageNavigator();
        var app = builder.Build();
        app.MapAiorosPages(pages);
        await app.StartAsync(token);
        return app;
    }

    private static PageDefinition Page(string route) => new(route, "Pages" + route + "/Page.axaml", services => new Returner(services.GetRequiredService<INavigator>()), []);

    private sealed class Returner(INavigator navigator) : IPageModel
    {
        private string? _from;

        public ValueTask LoadAsync(PageRequest request, CancellationToken cancellationToken)
        {
            _from = request.Referrer;
            return ValueTask.CompletedTask;
        }

        public ValueTask BackAsync() => navigator.NavigateAsync(new NavigationRequest(_from ?? "/") { Back = true }, CancellationToken.None);
    }
}
