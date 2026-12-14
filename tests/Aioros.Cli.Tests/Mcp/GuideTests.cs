using System.Text.Json;

namespace Aioros.Cli.Tests.Mcp;

public sealed class GuideTests
{
    private static string Code(JsonElement answer) => answer.GetProperty("error").GetProperty("code").GetString()!;

    [Fact]
    [Trait("AC", "MCP-16")]
    public async Task ControlsAreFoundInTheCatalogAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var mcp = await McpHarness.ServeAsync(app.Tools());

        var (_, textBox) = await mcp.CallAsync("catalog_controls", new() { ["query"] = "textbox" });
        var (_, buttons) = await mcp.CallAsync("catalog_controls", new() { ["query"] = "checkbox", ["family"] = "Buttons" });
        var (_, byElement) = await mcp.CallAsync("catalog_controls", new() { ["query"] = "<progress>" });
        var (_, all) = await mcp.CallAsync("catalog_controls");

        var control = textBox.GetProperty("controls").EnumerateArray().Single(static control => control.GetProperty("type").GetString() == "Avalonia.Controls.TextBox");
        Assert.Equal(("Text", "done"), (control.GetProperty("family").GetString(), control.GetProperty("status").GetString()));
        Assert.Contains("<input>", control.GetProperty("web").GetString(), StringComparison.Ordinal);
        Assert.Contains("TEXT-02", control.GetProperty("criteria").EnumerateArray().Select(static criterion => criterion.GetString()));
        Assert.All(buttons.GetProperty("controls").EnumerateArray(), static control => Assert.Equal("Buttons", control.GetProperty("family").GetString()));
        Assert.Contains("Avalonia.Controls.CheckBox", buttons.GetProperty("controls").EnumerateArray().Select(static control => control.GetProperty("type").GetString()));
        Assert.Contains("Avalonia.Controls.ProgressBar", byElement.GetProperty("controls").EnumerateArray().Select(static control => control.GetProperty("type").GetString()));
        Assert.True(all.GetProperty("controls").GetArrayLength() > 100);
    }

    [Fact]
    [Trait("AC", "MCP-17")]
    public async Task TheDocumentationIsSearchedAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var mcp = await McpHarness.ServeAsync(app.Tools());

        var (_, found) = await mcp.CallAsync("search_docs", new() { ["query"] = "loader constructor parameters", ["limit"] = 3 });
        var (_, nothing) = await mcp.CallAsync("search_docs", new() { ["query"] = "zzqxv" });

        var hits = found.GetProperty("hits").EnumerateArray().ToList();
        Assert.InRange(hits.Count, 1, 3);
        var loaders = hits.Single(static hit => hit.GetProperty("heading").GetString() == "Loaders");
        Assert.Equal(("concepts", "aioros://docs/concepts#loaders"), (loaders.GetProperty("doc").GetString(), loaders.GetProperty("address").GetString()));
        Assert.Contains("loader", loaders.GetProperty("excerpt").GetString(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, nothing.GetProperty("hits").GetArrayLength());

        foreach (var (query, section) in new[]
        {
            ("server function authorize", "concepts#services-and-server-functions"),
            ("Program.Server.cs", "client-server-migration#1-move-the-servers-registrations-into-programservercs"),
            ("client loader", "concepts#desktop-only-pages"),
            ("AIOROS049", "concepts#what-the-build-checks-on-the-boundary"),
            ("appsettings.Client.json", "concepts#the-clients-settings-and-files"),
            ("migrate client installer", "client-server-migration#moving-an-app-to-the-client-and-server-split"),
        })
        {
            var (_, answer) = await mcp.CallAsync("search_docs", new() { ["query"] = query, ["limit"] = 3 });
            Assert.Contains("aioros://docs/" + section, answer.GetProperty("hits").EnumerateArray().Select(static hit => hit.GetProperty("address").GetString()));
        }

        var (_, code) = await mcp.CallAsync("search_docs", new() { ["query"] = "AIOROS054", ["limit"] = 1 });
        Assert.Equal("aioros://docs/concepts#what-the-build-checks-on-the-boundary", code.GetProperty("hits")[0].GetProperty("address").GetString());
    }

    [Fact]
    [Trait("AC", "MCP-18")]
    public async Task PagesAreScaffoldedByConventionAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var mcp = await McpHarness.ServeAsync(app.Tools());

        var (_, dry) = await mcp.CallAsync("scaffold", new() { ["kind"] = "page", ["route"] = "/inbox/{id}", ["model"] = "InboxModel", ["loader"] = true, ["dryRun"] = true });
        var dryWrote = File.Exists(app.PathOf("Pages/inbox/[id]/Page.axaml"));
        var (_, page) = await mcp.CallAsync("scaffold", new() { ["kind"] = "page", ["route"] = "/inbox/{id}", ["model"] = "InboxModel", ["loader"] = true });
        var (_, desktop) = await mcp.CallAsync("scaffold", new() { ["kind"] = "page", ["route"] = "/machine", ["model"] = "MachineModel", ["loader"] = true, ["desktop"] = true });
        var (_, desktopOnly) = await mcp.CallAsync("scaffold", new() { ["kind"] = "page", ["route"] = "/keys", ["desktop"] = true });
        var scaffold = (await mcp.Client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken)).Single(static tool => tool.Name == "scaffold").JsonSchema.GetProperty("properties");
        var (_, layout) = await mcp.CallAsync("scaffold", new() { ["kind"] = "layout", ["route"] = "/inbox" });
        var (_, notFound) = await mcp.CallAsync("scaffold", new() { ["kind"] = "not-found", ["route"] = "/inbox" });
        var (refused, exists) = await mcp.CallAsync("scaffold", new() { ["kind"] = "page", ["route"] = "/about" });
        var (_, outside) = await mcp.CallAsync("scaffold", new() { ["kind"] = "page", ["route"] = "/../escape" });

        string[] files = ["Pages/inbox/[id]/Page.axaml", "Pages/inbox/[id]/Page.Loader.cs", "Models/InboxModel.cs"];
        Assert.Equal(files, dry.GetProperty("files").EnumerateArray().Select(static file => file.GetString()));
        Assert.False(dryWrote);
        Assert.Equal(files, page.GetProperty("written").EnumerateArray().Select(static file => file.GetString()));
        var xaml = await app.ReadAsync("Pages/inbox/[id]/Page.axaml");
        Assert.Contains("xmlns:m=\"using:Shop.Models\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:DataType=\"m:InboxModel\"", xaml, StringComparison.Ordinal);
        var loader = await app.ReadAsync("Pages/inbox/[id]/Page.Loader.cs");
        Assert.Contains("public sealed class InboxLoader", loader, StringComparison.Ordinal);
        Assert.Contains("Load(string id)", loader, StringComparison.Ordinal);
        var model = await app.ReadAsync("Models/InboxModel.cs");
        Assert.Contains("partial class InboxModel(InboxData data)", model, StringComparison.Ordinal);
        Assert.Contains("public sealed record InboxData(string Id);", model, StringComparison.Ordinal);
        Assert.DoesNotContain("record InboxData", loader, StringComparison.Ordinal);
        Assert.Contains("using Shop.Models;", loader, StringComparison.Ordinal);
        Assert.Equal(["Pages/machine/Page.axaml", "Pages/machine/Page.Client.Loader.cs", "Models/MachineModel.cs"], desktop.GetProperty("written").EnumerateArray().Select(static file => file.GetString()));
        Assert.Contains("a:Page.Platforms=\"Desktop\"", await app.ReadAsync("Pages/machine/Page.axaml"), StringComparison.Ordinal);
        Assert.Contains("public sealed class MachineLoader", await app.ReadAsync("Pages/machine/Page.Client.Loader.cs"), StringComparison.Ordinal);
        Assert.Equal(["Pages/keys/Page.axaml"], desktopOnly.GetProperty("written").EnumerateArray().Select(static file => file.GetString()));
        Assert.Contains("with loader: true", scaffold.GetProperty("desktop").GetProperty("description").GetString(), StringComparison.Ordinal);
        Assert.Contains("Page.Client.Loader.cs with desktop: true", scaffold.GetProperty("loader").GetProperty("description").GetString(), StringComparison.Ordinal);
        Assert.Equal(["Pages/inbox/Layout.axaml"], layout.GetProperty("written").EnumerateArray().Select(static file => file.GetString()));
        Assert.Contains("<a:Outlet />", await app.ReadAsync("Pages/inbox/Layout.axaml"), StringComparison.Ordinal);
        Assert.Equal(["Pages/inbox/NotFound.axaml"], notFound.GetProperty("written").EnumerateArray().Select(static file => file.GetString()));
        Assert.True(refused.IsError);
        Assert.Equal("exists", Code(exists));
        Assert.Equal(DesignedApp.Page("about"), await app.ReadAsync("Pages/about/Page.axaml"));
        Assert.Equal("outside-project", Code(outside));
        Assert.False(Directory.Exists(Path.Combine(app.Folder.FullName, "Shop", "escape")));
    }

    [Fact]
    [Trait("AC", "MCP-63")]
    public async Task AServerFunctionIsScaffoldedIntoItsPlacesAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        await using var mcp = await McpHarness.ServeAsync(app.Tools());
        const string Custom = """
            using Shop.Data;

            static partial class AiorosApplication
            {
                static partial void Server(WebApplicationBuilder services)
                {
                    services.Services.AddSingleton<Store>();
                }

                static partial void Server(WebApplication app) => app.MapGet("/health", () => "ok");
            }

            """;

        var (_, dry) = await mcp.CallAsync("scaffold", new() { ["kind"] = "function", ["name"] = "Orders", ["dryRun"] = true });
        var dryWrote = File.Exists(app.PathOf("Server/OrdersFunctions.cs")) || File.Exists(app.PathOf("Program.Server.cs"));
        var (_, created) = await mcp.CallAsync("scaffold", new() { ["kind"] = "function", ["name"] = "Orders" });
        var contract = await app.ReadAsync("Models/IOrdersFunctions.cs");
        var implementation = await app.ReadAsync("Server/OrdersFunctions.cs");
        var program = await app.ReadAsync("Program.Server.cs");
        var (_, again) = await mcp.CallAsync("scaffold", new() { ["kind"] = "function", ["name"] = "Orders" });
        await File.WriteAllTextAsync(app.PathOf("Program.Server.cs"), Custom, TestContext.Current.CancellationToken);
        var (_, edited) = await mcp.CallAsync("scaffold", new() { ["kind"] = "function", ["name"] = "billing" });
        var editedProgram = await app.ReadAsync("Program.Server.cs");
        await File.WriteAllTextAsync(app.PathOf("Program.Server.cs"), "static partial class AiorosApplication\n{\n    static partial void Server(WebApplicationBuilder builder) => builder.Services.AddSingleton<object>();\n}\n", TestContext.Current.CancellationToken);
        var (_, refused) = await mcp.CallAsync("scaffold", new() { ["kind"] = "function", ["name"] = "Stock" });
        var (_, invalid) = await mcp.CallAsync("scaffold", new() { ["kind"] = "function", ["name"] = "9lives" });

        string[] files = ["Models/IOrdersFunctions.cs", "Server/OrdersFunctions.cs", "Program.Server.cs"];
        Assert.Equal(files, dry.GetProperty("files").EnumerateArray().Select(static file => file.GetString()));
        Assert.False(dryWrote);
        Assert.Equal(files, created.GetProperty("written").EnumerateArray().Select(static file => file.GetString()));
        Assert.Contains("namespace Shop.Models;", contract, StringComparison.Ordinal);
        Assert.Contains("public interface IOrdersFunctions", contract, StringComparison.Ordinal);
        Assert.Contains("namespace Shop.Server;", implementation, StringComparison.Ordinal);
        Assert.Contains("[Authorize]\npublic sealed class OrdersFunctions : IOrdersFunctions", implementation, StringComparison.Ordinal);
        Assert.Equal("""
            using Shop.Models;
            using Shop.Server;

            static partial class AiorosApplication
            {
                static partial void Server(WebApplicationBuilder builder)
                {
                    builder.AddServerFunction<IOrdersFunctions, OrdersFunctions>("orders");
                }
            }

            """, program);
        Assert.Equal("exists", Code(again));
        Assert.Equal(["Models/IBillingFunctions.cs", "Server/BillingFunctions.cs", "Program.Server.cs"], edited.GetProperty("written").EnumerateArray().Select(static file => file.GetString()));
        Assert.Equal("""
            using Shop.Data;
            using Shop.Models;
            using Shop.Server;

            static partial class AiorosApplication
            {
                static partial void Server(WebApplicationBuilder services)
                {
                    services.AddServerFunction<IBillingFunctions, BillingFunctions>("billing");
                    services.Services.AddSingleton<Store>();
                }

                static partial void Server(WebApplication app) => app.MapGet("/health", () => "ok");
            }

            """, editedProgram);
        Assert.Equal("program-server", Code(refused));
        Assert.Contains("builder.AddServerFunction<IStockFunctions, StockFunctions>(\"stock\");", refused.GetProperty("error").GetProperty("message").GetString(), StringComparison.Ordinal);
        Assert.False(File.Exists(app.PathOf("Server/StockFunctions.cs")));
        Assert.Equal("invalid-arguments", Code(invalid));
    }
}
