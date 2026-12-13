using Aioros.Targets.Ssr.Pages;
using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Tests.Pages;

public sealed class PrefetchTests
{
    [Fact]
    [Trait("AC", "SSR-511")]
    public async Task APrefetchOfAPageWithoutAPlanIsNotRenderedByTheEngineAsync()
    {
        var unplanned = new Site { Engine = { Reusable = false } };
        var page = Site.Page(() => new Model());
        await unplanned.Handler.GetAsync(Site.Http(), page);
        var compiled = unplanned.Engine.Renders.Count;
        var prefetches = new List<DefaultHttpContext>();
        for (var round = 0; round < 3; round++)
        {
            prefetches.Add(await PrefetchAsync(unplanned, page));
        }

        var prefetched = unplanned.Engine.Renders.Count;
        var navigation = Site.Http();
        await unplanned.Handler.GetAsync(navigation, page);
        var loads = 0;
        var fresh = new Site { Engine = { Reusable = false } };
        var never = await PrefetchAsync(fresh, Site.Page(() => new Model(loads++.ToString(System.Globalization.CultureInfo.InvariantCulture))));
        var planned = new Site();
        await planned.Handler.GetAsync(Site.Http(), page);
        var answered = await PrefetchAsync(planned, page);

        Assert.All(prefetches, http => Assert.Equal((204, "no-store", string.Empty), (http.Response.StatusCode, http.Response.Headers.CacheControl.ToString(), Site.Body(http))));
        Assert.Equal(compiled, prefetched);
        Assert.Equal((200, prefetched + 1), (navigation.Response.StatusCode, unplanned.Engine.Renders.Count));
        Assert.Equal((204, 0, 0), (never.Response.StatusCode, fresh.Engine.Renders.Count, loads));
        Assert.Equal((200, 1), (answered.Response.StatusCode, planned.Engine.Renders.Count));
        Assert.Contains("<p>Inbox</p>", Site.Body(answered), StringComparison.Ordinal);
    }

    private static async Task<DefaultHttpContext> PrefetchAsync(Site site, Aioros.Pages.PageDefinition page)
    {
        var http = Site.Http();
        http.Request.Headers[PageHandler.PrefetchHeader] = "1";
        await site.Handler.GetAsync(http, page);
        return http;
    }
}
