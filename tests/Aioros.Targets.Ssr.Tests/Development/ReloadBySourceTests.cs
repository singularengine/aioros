using Aioros.Development;
using Aioros.Events;
using Aioros.Pages;
using Aioros.Runtime.Events;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Development;
using Aioros.Targets.Ssr.Documents;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Tests.Pages;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Aioros.Targets.Ssr.Tests.Development;

public sealed class ReloadBySourceTests
{
    private const string Sources = "<meta name=\"aioros-sources\" content=\"[&quot;Pages/Layout.axaml&quot;,&quot;Pages/inbox/Page.axaml&quot;]\">";

    [Fact]
    [Trait("AC", "SSR-454")]
    public async Task APageInDevelopmentNamesTheSourcesItIsComposedFromAsync()
    {
        var development = new Site(new SsrOptions { Development = true });
        var production = new Site();
        var page = Site.Page(() => new Model(), () => new Model());
        var document = Site.Http();
        var navigation = Site.Http();
        navigation.Request.Headers[DocumentParts.NavigationHeader] = "1";
        var published = Site.Http();

        await development.Handler.GetAsync(document, page);
        await development.Handler.GetAsync(navigation, page);
        await production.Handler.GetAsync(published, page);

        Assert.Contains(Sources, Site.Body(document), StringComparison.Ordinal);
        Assert.Contains(Sources, Site.Body(navigation), StringComparison.Ordinal);
        Assert.DoesNotContain("aioros-sources", Site.Body(published), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "SSR-455")]
    public void AReloadSaysWhetherItsSourceComposesPages()
    {
        PageDefinition[] pages =
        [
            Site.Page(() => new Model(), () => new Model()),
            new("/outbox", "Pages/outbox/Page.axaml", _ => new Model(), [new LayoutDefinition("Pages/Layout.axaml", _ => new Model())]),
        ];
        var composed = DevelopmentChannel.Composed(pages);

        Assert.Equal(
            "event: reload\ndata: {\"source\":\"Pages/inbox/Page.axaml\",\"scoped\":true}\n\n",
            DevelopmentChannel.Format(new XamlReloaded("Pages/inbox/Page.axaml"), composed));
        Assert.Equal(
            "event: reload\ndata: {\"source\":\"Pages/Layout.axaml\",\"scoped\":true}\n\n",
            DevelopmentChannel.Format(new XamlReloaded("Pages/Layout.axaml"), composed));
        Assert.Equal(
            "event: reload\ndata: {\"source\":\"App.axaml\",\"scoped\":false}\n\n",
            DevelopmentChannel.Format(new XamlReloaded("App.axaml"), composed));
    }

    private const string FakeChannel = "window.EventSource = class { constructor() { window.channel = this; this.on = {}; } addEventListener(name, listener) { this.on[name] = listener; } close() {} };";

    private const string CountRefetches = "() => { window.refetched = 0; aioros.go = () => { window.refetched++; }; }";

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-456")]
    public async Task OnlyTheOpenPagesComposedFromTheChangedSourceRefetchAsync()
    {
        await using var open = await OpenAsync("/inbox", TestContext.Current.CancellationToken);
        var page = open.Page;

        Assert.Equal(0, await ReloadAsync(page, "{\"source\":\"Pages/outbox/Page.axaml\",\"scoped\":true}"));
        Assert.Equal(1, await ReloadAsync(page, "{\"source\":\"Pages/inbox/Page.axaml\",\"scoped\":true}"));

        await page.EvaluateAsync("() => { delete window.refetched; }");
        await page.ReloadAsync();
        await page.EvaluateAsync("() => aioros.go('/outbox')");
        await page.WaitForFunctionAsync("() => (document.querySelector('meta[name=aioros-sources]') || {}).content?.includes('Pages/outbox/Page.axaml')");
        await page.EvaluateAsync(CountRefetches);

        Assert.Equal(0, await DispatchAsync(page, "{\"source\":\"Pages/inbox/Page.axaml\",\"scoped\":true}"));
        Assert.Equal(1, await DispatchAsync(page, "{\"source\":\"Pages/outbox/Page.axaml\",\"scoped\":true}"));
        Assert.Equal(2, await DispatchAsync(page, "{\"source\":\"Pages/Layout.axaml\",\"scoped\":true}"));
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-457")]
    public async Task AChangeToAnApplicationSourceRefetchesEveryPageAsync()
    {
        await using var open = await OpenAsync("/inbox", TestContext.Current.CancellationToken);

        Assert.Equal(1, await ReloadAsync(open.Page, "{\"source\":\"App.axaml\",\"scoped\":false}"));
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-458")]
    public async Task AReloadThatNamesNoScopedSourceRefetchesAsBeforeAsync()
    {
        await using var open = await OpenAsync("/inbox", TestContext.Current.CancellationToken);

        Assert.Equal(1, await ReloadAsync(open.Page, "code"));
        Assert.Equal(2, await DispatchAsync(open.Page, "Pages/outbox/Page.axaml"));
    }

    private static async Task<int> ReloadAsync(IPage page, string data)
    {
        if (await page.EvaluateAsync<bool>("() => window.refetched === undefined"))
        {
            await page.EvaluateAsync(CountRefetches);
        }

        return await DispatchAsync(page, data);
    }

    private static async Task<int> DispatchAsync(IPage page, string data)
    {
        await page.EvaluateAsync("data => window.channel.on.reload({ data })", data);
        return await page.EvaluateAsync<int>("() => window.refetched");
    }

    private static async Task<OpenPage> OpenAsync(string path, CancellationToken cancellationToken)
    {
        var site = new Site(new SsrOptions { Development = true });
        site.Engine.Plan = new RenderPlan([], [new LiteralNode("<p>Mail</p>")], []);
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddSingleton<IEventBus, EventBus>().AddHttpContextAccessor();
        var app = builder.Build();
        LayoutDefinition[] layouts = [new("Pages/Layout.axaml", _ => new Model())];
        app.MapAiorosPages(
        [
            new PageDefinition("/inbox", "Pages/inbox/Page.axaml", static _ => new Model("Inbox"), [.. layouts]),
            new PageDefinition("/outbox", "Pages/outbox/Page.axaml", static _ => new Model("Outbox"), [.. layouts]),
        ]);
        await app.StartAsync(cancellationToken);
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        var playwright = await Playwright.CreateAsync();
        var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync();
        await page.AddInitScriptAsync(FakeChannel);
        await page.GotoAsync(address + path);
        await page.WaitForFunctionAsync("() => window.channel && window.channel.on.reload");
        return new OpenPage(app, playwright, browser, page);
    }

    private sealed class OpenPage(WebApplication app, IPlaywright playwright, IBrowser browser, IPage page) : IAsyncDisposable
    {
        public IPage Page => page;

        public async ValueTask DisposeAsync()
        {
            await browser.DisposeAsync();
            playwright.Dispose();
            await app.DisposeAsync();
        }
    }
}
