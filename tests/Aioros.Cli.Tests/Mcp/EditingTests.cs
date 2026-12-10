using System.Text.Json;
using ModelContextProtocol.Protocol;

namespace Aioros.Cli.Tests.Mcp;

public sealed class EditingTests
{
    private const string Home = "Pages/Page.axaml";

    private static string Code(JsonElement answer) => answer.GetProperty("error").GetProperty("code").GetString()!;

    [Fact]
    [Trait("AC", "MCP-05")]
    public async Task APushIsKeptInMemoryAndShownAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var mcp = await McpHarness.ServeAsync(app.Tools());

        var (first, answer) = await mcp.CallAsync("xaml_push", new() { ["source"] = Home, ["xaml"] = DesignedApp.Page("pushed") });
        var (_, next) = await mcp.CallAsync("xaml_push", new() { ["source"] = Home, ["xaml"] = DesignedApp.Page("pushed again"), ["frames"] = "none" });
        var (unframed, _) = await mcp.CallAsync("xaml_push", new() { ["source"] = Home, ["xaml"] = DesignedApp.Page("third"), ["frames"] = "none" });

        Assert.Equal((Home, 1, true), (answer.GetProperty("source").GetString(), answer.GetProperty("version").GetInt32(), answer.GetProperty("applied").GetBoolean()));
        Assert.Equal(JsonValueKind.Null, answer.GetProperty("error").ValueKind);
        Assert.False(answer.GetProperty("restyled").GetBoolean());
        var web = answer.GetProperty("targets").GetProperty("web");
        Assert.True(web.GetProperty("shown").GetBoolean());
        Assert.True(web.GetProperty("tookMs").GetDouble() >= 0);
        Assert.Equal("engine", web.GetProperty("by").GetString());
        var image = Assert.IsType<ImageContentBlock>(first.Content[web.GetProperty("imageIndex").GetInt32()]);
        Assert.Equal("image/png", image.MimeType);
        Assert.Equal(DesignedApp.Png, image.DecodedData.ToArray());
        Assert.Equal(2, next.GetProperty("version").GetInt32());
        Assert.False(next.GetProperty("targets").GetProperty("web").TryGetProperty("imageIndex", out _));
        Assert.DoesNotContain(unframed.Content, static block => block is ImageContentBlock);
        Assert.Equal(DesignedApp.Page("home"), await app.ReadAsync(Home));
        var pushed = app.Requests.Where(static request => request.Path == "/_aioros/design/xaml").Select(static request => request.Body!["xaml"]!.GetValue<string>());
        Assert.Equal([DesignedApp.Page("pushed"), DesignedApp.Page("pushed again"), DesignedApp.Page("third")], pushed);
        Assert.Contains(app.Requests, static request => request.Path.StartsWith("/_aioros/capture?path=%2F&", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "MCP-06")]
    public async Task APushThatFailsKeepsTheLastValidVersionAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var mcp = await McpHarness.ServeAsync(app.Tools());
        var broken = DesignedApp.Head + "  <broken>\n";

        await mcp.CallAsync("xaml_push", new() { ["source"] = Home, ["xaml"] = DesignedApp.Page("valid"), ["frames"] = "none" });
        var (_, failed) = await mcp.CallAsync("xaml_push", new() { ["source"] = Home, ["xaml"] = broken, ["frames"] = "none" });
        var (_, read) = await mcp.CallAsync("xaml_get", new() { ["source"] = Home });

        Assert.False(failed.GetProperty("applied").GetBoolean());
        Assert.Equal(1, failed.GetProperty("version").GetInt32());
        var error = failed.GetProperty("error");
        Assert.Equal(("Unexpected element 'broken'", 2, 3), (error.GetProperty("message").GetString(), error.GetProperty("line").GetInt32(), error.GetProperty("column").GetInt32()));
        Assert.False(failed.GetProperty("targets").GetProperty("web").GetProperty("shown").GetBoolean());
        Assert.Equal(broken, read.GetProperty("draft").GetString());
        Assert.Equal(1, read.GetProperty("shownVersion").GetInt32());
        Assert.Equal(2, read.GetProperty("error").GetProperty("line").GetInt32());
    }

    [Fact]
    [Trait("AC", "MCP-07")]
    public async Task APushIsRefusedWhatTheAppCannotShowAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var mcp = await McpHarness.ServeAsync(app.Tools());
        var styles = "<Styles xmlns=\"https://github.com/avaloniaui\" />";

        var (style, notLive) = await mcp.CallAsync("xaml_push", new() { ["source"] = "Styles/Theme.axaml", ["xaml"] = styles });
        var (_, component) = await mcp.CallAsync("xaml_push", new() { ["source"] = "Components/Card.axaml", ["xaml"] = DesignedApp.Page("card") });
        var (_, outside) = await mcp.CallAsync("xaml_push", new() { ["source"] = "../Other/Page.axaml", ["xaml"] = DesignedApp.Page("out") });
        var (_, rooted) = await mcp.CallAsync("xaml_push", new() { ["source"] = "/etc/Page.axaml", ["xaml"] = DesignedApp.Page("out") });
        var (_, code) = await mcp.CallAsync("xaml_push", new() { ["source"] = "Pages/Page.Loader.cs", ["xaml"] = "class X;" });
        var (_, draft) = await mcp.CallAsync("xaml_get", new() { ["source"] = "Components/Card.axaml" });

        Assert.True(style.IsError);
        Assert.Equal(("not-live-yet", "not-live-yet"), (Code(notLive), Code(component)));
        Assert.Equal(("outside-project", "outside-project"), (Code(outside), Code(rooted)));
        Assert.Equal("unknown-source", Code(code));
        Assert.DoesNotContain(app.Requests, static request => request.Body?["source"]?.GetValue<string>() is "../Other/Page.axaml" or "/etc/Page.axaml" or "Pages/Page.Loader.cs");
        Assert.Equal("unknown-source", Code(draft));
    }

    [Fact]
    [Trait("AC", "MCP-08")]
    public async Task APatchReplacesExactTextInTheDraftAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var mcp = await McpHarness.ServeAsync(app.Tools());
        await app.WriteAsync("Pages/twice/Page.axaml", DesignedApp.Head + "  <TextBlock Text=\"a\" />\n  <TextBlock Text=\"a\" />\n</UserControl>");

        var (_, fromFile) = await mcp.CallAsync("xaml_patch", new() { ["source"] = Home, ["edits"] = new[] { new { old = "home", @new = "start" } }, ["frames"] = "none" });
        var (_, fromDraft) = await mcp.CallAsync("xaml_patch", new() { ["source"] = Home, ["edits"] = new[] { new { old = "start", @new = "begin" }, new { old = "TextBlock Text", @new = "TextBlock FontSize=\"20\" Text" } }, ["frames"] = "none" });
        var pushes = app.Requests.Count(static request => request.Path == "/_aioros/design/xaml");
        var (refused, absent) = await mcp.CallAsync("xaml_patch", new() { ["source"] = Home, ["edits"] = new[] { new { old = "begin", @new = "x" }, new { old = "nowhere", @new = "y" } } });
        var (_, ambiguous) = await mcp.CallAsync("xaml_patch", new() { ["source"] = "Pages/twice/Page.axaml", ["edits"] = new[] { new { old = "Text=\"a\"", @new = "Text=\"b\"" } } });
        var (_, read) = await mcp.CallAsync("xaml_get", new() { ["source"] = Home });

        Assert.Equal(1, fromFile.GetProperty("version").GetInt32());
        Assert.Equal([true], fromFile.GetProperty("edits").EnumerateArray().Select(static edit => edit.GetProperty("applied").GetBoolean()));
        Assert.Equal(2, fromDraft.GetProperty("version").GetInt32());
        Assert.Equal(DesignedApp.Head + "  <TextBlock FontSize=\"20\" Text=\"begin\" />\n</UserControl>", read.GetProperty("draft").GetString());
        Assert.True(refused.IsError);
        Assert.Equal("patch-mismatch", Code(absent));
        Assert.Equal((1, 0), (absent.GetProperty("error").GetProperty("edit").GetInt32(), absent.GetProperty("error").GetProperty("occurrences").GetInt32()));
        Assert.Equal((0, 2), (ambiguous.GetProperty("error").GetProperty("edit").GetInt32(), ambiguous.GetProperty("error").GetProperty("occurrences").GetInt32()));
        Assert.Equal(pushes, app.Requests.Count(static request => request.Path == "/_aioros/design/xaml"));
    }

    [Fact]
    [Trait("AC", "MCP-09")]
    public async Task ASourcesTextsAreReadAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var mcp = await McpHarness.ServeAsync(app.Tools());
        await app.WriteAsync("App.axaml", "<Application xmlns=\"https://github.com/avaloniaui\" />");
        await app.WriteAsync("Views/Card.axaml", DesignedApp.Page("card"));
        await mcp.CallAsync("xaml_push", new() { ["source"] = Home, ["xaml"] = DesignedApp.Page("draft"), ["frames"] = "none" });

        var (_, drafted) = await mcp.CallAsync("xaml_get", new() { ["source"] = Home });
        var (_, clean) = await mcp.CallAsync("xaml_get", new() { ["source"] = "Pages/about/Page.axaml" });
        var kinds = new List<string?>();
        foreach (var source in (string[])["Pages/Layout.axaml", "App.axaml", "Views/Card.axaml"])
        {
            kinds.Add((await mcp.CallAsync("xaml_get", new() { ["source"] = source })).Json.GetProperty("kind").GetString());
        }

        var (_, missing) = await mcp.CallAsync("xaml_get", new() { ["source"] = "Pages/nowhere/Page.axaml" });

        Assert.Equal((DesignedApp.Page("home"), DesignedApp.Page("draft"), 1, "page"), (drafted.GetProperty("file").GetString(), drafted.GetProperty("draft").GetString(), drafted.GetProperty("shownVersion").GetInt32(), drafted.GetProperty("kind").GetString()));
        Assert.Equal(JsonValueKind.Null, drafted.GetProperty("error").ValueKind);
        Assert.Equal(DesignedApp.Page("about"), clean.GetProperty("file").GetString());
        Assert.Equal(JsonValueKind.Null, clean.GetProperty("draft").ValueKind);
        Assert.Equal(0, clean.GetProperty("shownVersion").GetInt32());
        Assert.Equal(["layout", "app", "view"], kinds);
        Assert.Equal("unknown-source", Code(missing));
    }

    [Fact]
    [Trait("AC", "MCP-10")]
    public async Task ACommitWritesTheDraftOnlyOverTheTextItStartedFromAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var mcp = await McpHarness.ServeAsync(app.Tools());
        const string About = "Pages/about/Page.axaml";
        await mcp.CallAsync("xaml_push", new() { ["source"] = Home, ["xaml"] = DesignedApp.Page("committed"), ["frames"] = "none" });
        await mcp.CallAsync("xaml_push", new() { ["source"] = About, ["xaml"] = DesignedApp.Page("mine"), ["frames"] = "none" });
        await mcp.CallAsync("xaml_push", new() { ["source"] = "Pages/Layout.axaml", ["xaml"] = DesignedApp.Head + "<broken>", ["frames"] = "none" });
        await app.WriteAsync(About, DesignedApp.Page("theirs"));

        var (_, written) = await mcp.CallAsync("xaml_commit", new() { ["source"] = Home });
        var (_, after) = await mcp.CallAsync("xaml_get", new() { ["source"] = Home });
        var (refused, changed) = await mcp.CallAsync("xaml_commit", new() { ["source"] = About });
        var (_, none) = await mcp.CallAsync("xaml_commit", new() { ["source"] = Home });
        var (_, invalid) = await mcp.CallAsync("xaml_commit", new() { ["source"] = "Pages/Layout.axaml" });

        Assert.Equal((Home, 1), (written.GetProperty("written").GetString(), written.GetProperty("version").GetInt32()));
        Assert.Equal(DesignedApp.Page("committed"), await app.ReadAsync(Home));
        Assert.Equal(JsonValueKind.Null, after.GetProperty("draft").ValueKind);
        Assert.True(refused.IsError);
        Assert.Equal("disk-changed", Code(changed));
        Assert.Equal((DesignedApp.Page("theirs"), DesignedApp.Page("about")), (changed.GetProperty("error").GetProperty("disk").GetString(), changed.GetProperty("error").GetProperty("draftBase").GetString()));
        Assert.Equal(DesignedApp.Page("theirs"), await app.ReadAsync(About));
        Assert.Equal("no-draft", Code(none));
        Assert.Equal("xaml-invalid", Code(invalid));
        Assert.Equal(DesignedApp.Page("layout"), await app.ReadAsync("Pages/Layout.axaml"));
    }

    [Fact]
    [Trait("AC", "MCP-11")]
    public async Task ARevertShowsTheFileAgainAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var mcp = await McpHarness.ServeAsync(app.Tools());
        await mcp.CallAsync("xaml_push", new() { ["source"] = Home, ["xaml"] = DesignedApp.Page("draft"), ["frames"] = "none" });

        var (_, reverted) = await mcp.CallAsync("xaml_revert", new() { ["source"] = Home, ["frames"] = "none" });
        var (_, read) = await mcp.CallAsync("xaml_get", new() { ["source"] = Home });
        var (refused, none) = await mcp.CallAsync("xaml_revert", new() { ["source"] = Home });

        Assert.Equal((Home, true), (reverted.GetProperty("source").GetString(), reverted.GetProperty("applied").GetBoolean()));
        Assert.True(reverted.GetProperty("targets").GetProperty("web").GetProperty("shown").GetBoolean());
        Assert.Contains(app.Requests, static request => request.Path == "/_aioros/design/revert" && request.Body!["source"]!.GetValue<string>() == Home);
        Assert.Equal(JsonValueKind.Null, read.GetProperty("draft").ValueKind);
        Assert.True(refused.IsError);
        Assert.Equal("no-draft", Code(none));
    }

    [Fact]
    [Trait("AC", "MCP-48")]
    public async Task ALibraryControlIsPushedCommittedAndRevertedThroughTheToolAsync()
    {
        const string Panel = "../Library/Panel.axaml";
        const string Control = "<UserControl xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" x:Class=\"Library.Panel\">\n";
        await using var app = await DesignedApp.StartAsync();
        await app.WriteAsync("Shop.csproj", "<Project Sdk=\"Microsoft.NET.Sdk.Web\"><ItemGroup><ProjectReference Include=\"..\\Library\\Library.csproj\" /></ItemGroup></Project>");
        await app.WriteAsync("../Library/Library.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />");
        await app.WriteAsync(Panel, Control + "</UserControl>");
        await app.WriteAsync("../Other/Other.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />");
        await app.WriteAsync("../Other/Panel.axaml", Control + "</UserControl>");
        await using var mcp = await McpHarness.ServeAsync(app.Tools());

        var (pushFailed, pushed) = await mcp.CallAsync("xaml_push", new() { ["source"] = Panel, ["xaml"] = Control + "  <TextBlock Text=\"pushed\" />\n</UserControl>", ["frames"] = "none" });
        var (_, read) = await mcp.CallAsync("xaml_get", new() { ["source"] = Panel });
        var (_, written) = await mcp.CallAsync("xaml_commit", new() { ["source"] = Panel });
        await mcp.CallAsync("xaml_push", new() { ["source"] = Panel, ["xaml"] = Control + "  <TextBlock Text=\"again\" />\n</UserControl>", ["frames"] = "none" });
        var (revertFailed, _) = await mcp.CallAsync("xaml_revert", new() { ["source"] = Panel, ["frames"] = "none" });
        var (_, outside) = await mcp.CallAsync("xaml_push", new() { ["source"] = "../Other/Panel.axaml", ["xaml"] = Control + "</UserControl>", ["frames"] = "none" });

        Assert.NotEqual(true, pushFailed.IsError);
        Assert.Equal(1, pushed.GetProperty("version").GetInt32());
        Assert.Equal("component", read.GetProperty("kind").GetString());
        Assert.Equal((Panel, 1), (written.GetProperty("written").GetString(), written.GetProperty("version").GetInt32()));
        Assert.Equal(Control + "  <TextBlock Text=\"pushed\" />\n</UserControl>", await app.ReadAsync(Panel));
        Assert.NotEqual(true, revertFailed.IsError);
        Assert.Contains(app.Requests, request => request.Path == "/_aioros/design/revert" && request.Body?["source"]?.GetValue<string>() == Panel);
        Assert.Equal("outside-project", Code(outside));
    }
}
