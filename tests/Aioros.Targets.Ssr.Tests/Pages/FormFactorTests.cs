using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Pages;
using Aioros.Targets.Ssr.Themes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Ssr.Tests.Pages;

public sealed class FormFactorTests
{
    private const string Iphone = "Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 Safari/604.1";

    private const string Tablet = "Mozilla/5.0 (Linux; Android 14; SM-X710) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Safari/537.36";

    private const string Television = "Mozilla/5.0 (SMART-TV; Linux; Tizen 8.0) AppleWebKit/537.36 (KHTML, like Gecko) SamsungBrowser/7.0 Chrome/108.0 TV Safari/537.36 SmartTV";

    private const string Desktop = "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Safari/537.36";

    private static DefaultHttpContext Http(SsrOptions options, string agent, string? hint)
    {
        var http = Site.Http();
        http.RequestServices = new ServiceCollection().AddSingleton(options).BuildServiceProvider();
        http.Request.Headers.UserAgent = agent;
        if (hint is not null)
        {
            http.Request.Headers[VisitorFormFactors.Hint] = hint;
        }

        return http;
    }

    [Fact]
    [Trait("AC", "SSR-940")]
    public async Task APageIsRenderedForTheVisitorsFormFactorAsync()
    {
        var options = new SsrOptions { FormFactors = true };
        var site = new Site(options);
        DefaultHttpContext[] visitors = [Http(options, Desktop, "?1"), Http(options, Desktop, "?0"), Http(options, Iphone, null), Http(options, Tablet, null), Http(options, Television, null), Http(options, Iphone, null)];
        foreach (var http in visitors)
        {
            await site.Handler.GetAsync(http, Site.Page(() => new Model()));
        }

        var plain = new SsrOptions();
        var other = new Site(plain);
        var phone = Http(plain, Desktop, "?1");
        await other.Handler.GetAsync(phone, Site.Page(() => new Model()));

        Assert.Equal(["light.mobile", "light", "light.tv"], site.Engine.Renders.Select(static render => render.Theme));
        Assert.Equal(["light.mobile", "light", "light.mobile", "light.mobile", "light.tv", "light.mobile"], visitors.Select(ThemeSwitch.Of));
        Assert.Equal(3, site.Cache.Count);
        Assert.All(visitors, http => Assert.Contains("Sec-CH-UA-Mobile, User-Agent", http.Response.Headers.Vary.ToString(), StringComparison.Ordinal));
        Assert.Equal(["light"], other.Engine.Renders.Select(static render => render.Theme));
        Assert.DoesNotContain("User-Agent", phone.Response.Headers.Vary.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "SSR-941")]
    public async Task TheWarmupCompilesAPlanForEachFormFactorAsync()
    {
        var site = new Site(new SsrOptions { FormFactors = true });
        var plain = new Site();
        await using var services = new ServiceCollection().BuildServiceProvider();

        var outcome = Assert.Single(await Warmup.RunAsync([Site.Page(static () => new Model())], services, site.Handler, TestContext.Current.CancellationToken));
        var single = Assert.Single(await Warmup.RunAsync([Site.Page(static () => new Model())], services, plain.Handler, TestContext.Current.CancellationToken));

        Assert.Equal(["light", "dark", "light.mobile", "dark.mobile", "light.tv", "dark.tv"], outcome.Entries.Select(static entry => entry.Theme));
        Assert.Equal(6, site.Cache.Count);
        Assert.Equal(["light", "dark"], single.Entries.Select(static entry => entry.Theme));
    }
}
