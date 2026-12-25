using System.Text;
using System.Text.RegularExpressions;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Documents;
using Aioros.Targets.Ssr.Pages;
using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Tests.Pages;

public sealed class ChosenThemeTests
{
    private static readonly RenderPlan Shell = new([], [
        new LiteralNode("<nav>Shell</nav>"), new LiteralNode(PageRegion.Open), new LiteralNode("<p>Ticker</p>"), new LiteralNode(PageRegion.Close),
    ], []);

    [Fact]
    [Trait("AC", "SSR-660")]
    public async Task AThemeThePagesCodeChoseIsKeptAsTheVisitorsAndTheWholePageAnswersAsync()
    {
        var chosen = await PostAsync("dark");
        var plain = await PostAsync(null);

        Assert.Contains("theme=dark", chosen.Response.Headers.SetCookie.ToString(), StringComparison.Ordinal);
        Assert.False(chosen.Response.Headers.ContainsKey(PageHandler.PartialHeader));
        Assert.DoesNotContain("theme=", plain.Response.Headers.SetCookie.ToString(), StringComparison.Ordinal);
        Assert.Equal("1", plain.Response.Headers[PageHandler.PartialHeader].ToString());
    }

    private static async Task<DefaultHttpContext> PostAsync(string? theme)
    {
        var site = new Site();
        site.Engine.Plan = Shell;
        var page = Site.Page(() => new Model("Themed"));
        var shown = Site.Http();
        await site.Handler.GetAsync(shown, page);
        var signature = Regex.Match(Site.Body(shown), "<meta name=\"aioros-layout\" content=\"([0-9a-f]{16})\">").Groups[1].Value;
        site.Engine.Outcome = new PostOutcome(PostStatus.Rendered, FakeEngine.Page(reusable: false) with { Plan = Shell }) { Theme = theme };
        var http = Site.Http();
        http.Request.Method = "POST";
        http.Request.ContentType = "application/x-www-form-urlencoded";
        http.Request.Headers[DocumentParts.NavigationHeader] = "1";
        http.Request.Headers[PageHandler.LayoutHeader] = signature;
        http.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("f0=Ada&_btn=1%7Cx"));
        await site.Handler.PostAsync(http, page);
        return http;
    }
}
