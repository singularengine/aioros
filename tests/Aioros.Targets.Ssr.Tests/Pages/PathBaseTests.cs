using System.Net;
using Aioros.Pages;
using Aioros.Targets.Ssr.Documents;
using Aioros.Targets.Ssr.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;

namespace Aioros.Targets.Ssr.Tests.Pages;

public sealed class PathBaseTests
{
    private const string Links = "<a href=\"/about\">a</a><a href=\"//cdn.example/x\">b</a><a href=\"https://elsewhere.example/\">c</a><form action=\"/save\"></form><i style=\"background:url(/_aioros/fonts/i.png)\"></i>";

    [Fact]
    [Trait("AC", "SSR-442")]
    public async Task AnAppServedUnderASubPathWritesItsUrlsUnderItAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var site = new Site();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        await using var app = builder.Build();
        app.UsePathBase("/sample");
        app.UseAiorosPathBase();
        app.MapGet("/inbox", (HttpContext http) => site.Handler.GetAsync(http, Site.Page(() => new Model("Inbox"))));
        app.MapGet("/links", async (HttpContext http) =>
        {
            http.Response.ContentType = "text/html; charset=utf-8";
            await http.Response.WriteAsync(Links[..8], token);
            await http.Response.WriteAsync(Links[8..], token);
        });
        app.MapGet("/template", (HttpContext http) =>
        {
            http.Response.ContentType = "application/json; charset=utf-8";
            return http.Response.WriteAsync("{\"s\":[\"" + Links.Replace("\"", "\\\"", StringComparison.Ordinal) + "\"]}", token);
        });
        app.MapGet("/redirect", (HttpContext http) => site.Handler.GetAsync(http, new PageDefinition("/redirect", "Pages/redirect/Page.axaml", static _ => null, [])
        {
            Loader = new LoaderDefinition(static (_, _, _) => ValueTask.FromResult<LoaderOutcome>(LoaderResult.Redirect("/login")), static (_, data) => data),
        }));
        app.MapGet("/sitemap.xml", (HttpContext http) => Search.SearchEndpoints.SitemapAsync(http, [Site.Page(() => new Model())]));
        await app.StartAsync(token);
        using var client = app.GetTestClient();

        var document = await client.GetStringAsync(new Uri("/sample/inbox", UriKind.Relative), token);
        var links = await client.GetStringAsync(new Uri("/sample/links", UriKind.Relative), token);
        var template = await client.GetStringAsync(new Uri("/sample/template", UriKind.Relative), token);
        using var redirect = await client.GetAsync(new Uri("/sample/redirect", UriKind.Relative), token);
        var sitemap = await client.GetStringAsync(new Uri("/sample/sitemap.xml", UriKind.Relative), token);
        var plain = await client.GetStringAsync(new Uri("/links", UriKind.Relative), token);
        var script = System.Text.Encoding.UTF8.GetString(Scripts.Bytes.Span);

        Assert.Contains("<script src=\"/sample" + Scripts.Path + "\" defer></script>", document, StringComparison.Ordinal);
        Assert.Equal("<a href=\"/sample/about\">a</a><a href=\"//cdn.example/x\">b</a><a href=\"https://elsewhere.example/\">c</a><form action=\"/sample/save\"></form><i style=\"background:url(/sample/_aioros/fonts/i.png)\"></i>", links);
        Assert.Contains("href=\\\"/sample/about\\\"", template, StringComparison.Ordinal);
        Assert.Contains("href=\\\"//cdn.example/x\\\"", template, StringComparison.Ordinal);
        Assert.Equal((HttpStatusCode.Found, "/sample/login"), (redirect.StatusCode, redirect.Headers.Location?.OriginalString));
        Assert.Contains("<loc>http://localhost/sample/inbox</loc>", sitemap, StringComparison.Ordinal);
        Assert.Equal(Links, plain);
        Assert.Contains("../morph/", script, StringComparison.Ordinal);
        Assert.DoesNotContain("\"/_aioros/", script, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "SSR-450")]
    public async Task ASubPathIsWrittenEscapedAsync()
    {
        var token = TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        await using var app = builder.Build();
        var forwarded = new ForwardedHeadersOptions { ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedPrefix };
        forwarded.KnownIPNetworks.Clear();
        forwarded.KnownProxies.Clear();
        app.UseForwardedHeaders(forwarded);
        app.UseAiorosPathBase();
        app.MapGet("/links", (HttpContext http) =>
        {
            http.Response.ContentType = "text/html; charset=utf-8";
            return http.Response.WriteAsync(Links, token);
        });
        await app.StartAsync(token);
        using var client = app.GetTestClient();

        async Task<string> LinksUnderAsync(string prefix)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/links");
            request.Headers.TryAddWithoutValidation("X-Forwarded-Prefix", prefix);
            using var response = await client.SendAsync(request, token);
            return await response.Content.ReadAsStringAsync(token);
        }

        var injected = await LinksUnderAsync("/x\"><script>alert(1)</script>");
        var spaced = await LinksUnderAsync("/a b");
        var closing = await LinksUnderAsync("/x)");
        var plain = await LinksUnderAsync("/sample");

        Assert.StartsWith("<a href=\"/x%22%3E%3Cscript%3Ealert%281%29%3C/script%3E/about\">", injected, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>", injected, StringComparison.Ordinal);
        Assert.Contains("action=\"/a%20b/save\"", spaced, StringComparison.Ordinal);
        Assert.Contains("url(/x%29/_aioros/fonts/i.png)", closing, StringComparison.Ordinal);
        Assert.StartsWith("<a href=\"/sample/about\">", plain, StringComparison.Ordinal);
    }
}
