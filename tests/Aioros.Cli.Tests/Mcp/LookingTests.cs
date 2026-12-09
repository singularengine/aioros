using System.Text.Json;
using ModelContextProtocol.Protocol;

namespace Aioros.Cli.Tests.Mcp;

public sealed class LookingTests
{
    private static string Code(JsonElement answer) => answer.GetProperty("error").GetProperty("code").GetString()!;

    [Fact]
    [Trait("AC", "MCP-12")]
    public async Task RoutesAndEnginePagesComeFromTheRunningAppAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var mcp = await McpHarness.ServeAsync(app.Tools());

        var (_, routes) = await mcp.CallAsync("list_routes");
        var (_, engine) = await mcp.CallAsync("list_engine_pages");

        Assert.Equal(["/", "/about"], routes.GetProperty("routes").EnumerateArray().Select(static route => route.GetProperty("route").GetString()));
        Assert.Equal("Pages/about/Page.axaml", routes.GetProperty("routes")[1].GetProperty("source").GetString());
        var page = Assert.Single(engine.GetProperty("pages").EnumerateArray());
        Assert.Equal(("/about", "Button.Command is the action 'Missing'"), (page.GetProperty("route").GetString(), page.GetProperty("reason").GetString()));
        Assert.Equal((JsonValueKind.Array, JsonValueKind.Array), (engine.GetProperty("posts").ValueKind, engine.GetProperty("misses").ValueKind));
    }

    [Fact]
    [Trait("AC", "MCP-13")]
    public async Task XamlIsCheckedAgainstThePlanAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var mcp = await McpHarness.ServeAsync(app.Tools());
        await app.WriteAsync("Views/Card.axaml", DesignedApp.Page("card"));

        var (_, route) = await mcp.CallAsync("check_xaml", new() { ["route"] = "/about" });
        var (_, source) = await mcp.CallAsync("check_xaml", new() { ["source"] = "Pages/Layout.axaml" });
        var (_, text) = await mcp.CallAsync("check_xaml", new() { ["xaml"] = "<UserControl" });
        var (refused, unrouted) = await mcp.CallAsync("check_xaml", new() { ["source"] = "Views/Card.axaml" });

        Assert.Equal("Button.Command is the action 'Missing'", route.GetProperty("plan").GetProperty("failure").GetString());
        Assert.True(source.GetProperty("plan").GetProperty("reusable").GetBoolean());
        Assert.False(text.GetProperty("parses").GetBoolean());
        Assert.Equal(12, text.GetProperty("error").GetProperty("column").GetInt32());
        var checks = app.Requests.Where(static request => request.Path == "/_aioros/design/check").Select(static request => request.Body!.Single()).Select(static field => (field.Key, field.Value!.GetValue<string>())).ToList();
        Assert.Equal([("route", "/about"), ("route", "/"), ("xaml", "<UserControl")], checks);
        Assert.True(refused.IsError);
        Assert.Equal("unknown-route", Code(unrouted));
    }

    [Fact]
    [Trait("AC", "MCP-14")]
    public async Task ARouteIsRenderedAsAFrameAndItsTextsAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var mcp = await McpHarness.ServeAsync(app.Tools());

        var (rendered, answer) = await mcp.CallAsync("render_route", new() { ["path"] = "/about", ["width"] = 390, ["height"] = 844, ["theme"] = "dark", ["state"] = "hover" });
        var (refused, missing) = await mcp.CallAsync("render_route", new() { ["path"] = "/missing" });

        var image = Assert.IsType<ImageContentBlock>(rendered.Content[answer.GetProperty("imageIndex").GetInt32()]);
        Assert.Equal(DesignedApp.Png, image.DecodedData.ToArray());
        var text = Assert.Single(answer.GetProperty("texts").EnumerateArray());
        Assert.Equal(("home", 40), (text.GetProperty("text").GetString(), text.GetProperty("width").GetInt32()));
        Assert.Contains(app.Requests, static request => request.Path == "/_aioros/capture?path=%2Fabout&width=390&height=844&theme=dark&state=hover&format=json");
        Assert.True(refused.IsError);
        Assert.Equal("unknown-route", Code(missing));
    }

    [Fact]
    [Trait("AC", "MCP-15")]
    public async Task ThePreviewsPathIsWhereFramesAreTakenAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var mcp = await McpHarness.ServeAsync(app.Tools());

        var (_, moved) = await mcp.CallAsync("preview_navigate", new() { ["path"] = "/about" });
        var (refused, unknown) = await mcp.CallAsync("preview_navigate", new() { ["path"] = "/nowhere" });
        await mcp.CallAsync("xaml_push", new() { ["source"] = "Pages/about/Page.axaml", ["xaml"] = DesignedApp.Page("about pushed") });

        Assert.Equal("/about", moved.GetProperty("web").GetProperty("path").GetString());
        Assert.True(refused.IsError);
        Assert.Equal("unknown-route", Code(unknown));
        var captures = app.Requests.Where(static request => request.Path.StartsWith("/_aioros/capture", StringComparison.Ordinal)).ToList();
        Assert.StartsWith("/_aioros/capture?path=%2Fabout&", Assert.Single(captures).Path, StringComparison.Ordinal);
    }
}
