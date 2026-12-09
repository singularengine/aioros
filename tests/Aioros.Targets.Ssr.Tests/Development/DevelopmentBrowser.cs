using Aioros.Events;
using Aioros.Pages;
using Aioros.Runtime.Events;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Tests.Pages;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Aioros.Targets.Ssr.Tests.Development;

/// <summary>An app in development serving <c>/inbox</c> and <c>/outbox</c> from one layout, open in Chromium with its development channel faked.</summary>
internal sealed class DevelopmentBrowser(WebApplication app, IPlaywright playwright, IBrowser browser, IPage page, string address) : IAsyncDisposable
{
    /// <summary>Replaces the development channel with one the test drives: <c>window.channel.on.reload({ data })</c>.</summary>
    public const string FakeChannel = "window.EventSource = class { constructor() { window.channel = this; this.on = {}; } addEventListener(name, listener) { this.on[name] = listener; } close() {} };";

    public IPage Page => page;

    public string Address => address;

    public static async Task<DevelopmentBrowser> OpenAsync(Site site, string path, CancellationToken cancellationToken, string? before = null)
    {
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
        await page.AddInitScriptAsync(FakeChannel + (before ?? string.Empty));
        await page.GotoAsync(address + path);
        await page.WaitForFunctionAsync("() => window.channel && window.channel.on.reload");
        return new DevelopmentBrowser(app, playwright, browser, page, address);
    }

    public async ValueTask DisposeAsync()
    {
        await browser.DisposeAsync();
        playwright.Dispose();
        await app.DisposeAsync();
    }
}
