using System.ComponentModel;
using System.Text.Json.Nodes;
using Aioros.Mcp.Editing;
using Aioros.Mcp.Guides;
using Aioros.Mcp.Scaffolding;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Aioros.Mcp.Tools;

/// <summary>The tools that guide an agent: the controls Aioros writes, its documentation, and new pages by convention.</summary>
[McpServerToolType]
public sealed class GuideTools(McpApp app)
{
    [McpServerTool(Name = "catalog_controls", ReadOnly = true, OpenWorld = false)]
    [Description("Finds the controls Aioros writes for the web: each with its type, family, the web element, status and acceptance criteria.")]
    public static CallToolResult Catalog(
        [Description("Words to find in the type or the web element, any case: checkbox, <progress>")] string? query = null,
        [Description("A family: Text, Buttons, Ranges, Items, Navigation, Media or Layout")] string? family = null)
    {
        var controls = Docs.AllControls
            .Where(control => family is null || string.Equals(control.Family, family, StringComparison.OrdinalIgnoreCase))
            .Where(control => string.IsNullOrWhiteSpace(query) || control.Type.Contains(query, StringComparison.OrdinalIgnoreCase) || control.Web.Contains(query, StringComparison.OrdinalIgnoreCase));
        return Answers.Ok(new JsonObject
        {
            ["controls"] = new JsonArray([.. controls.Select(static control => (JsonNode)new JsonObject
            {
                ["type"] = control.Type,
                ["family"] = control.Family,
                ["web"] = control.Web,
                ["status"] = control.Status,
                ["criteria"] = new JsonArray([.. control.Criteria.Select(static criterion => (JsonNode)criterion)]),
            })]),
        });
    }

    [McpServerTool(Name = "search_docs", ReadOnly = true, OpenWorld = false)]
    [Description("Searches Aioros's documentation at this version: the sections holding the most of the query's words first.")]
    public static CallToolResult Search([Description("The words to find")] string query, [Description("The most hits to answer")] int limit = 5) =>
        Answers.Ok(new JsonObject
        {
            ["hits"] = new JsonArray([.. Docs.Search(query, limit).Select(section => (JsonNode)new JsonObject
            {
                ["doc"] = section.Doc,
                ["heading"] = section.Heading,
                ["excerpt"] = Docs.Excerpt(section, query),
                ["address"] = section.Address,
            })]),
        });

    [McpServerTool(Name = "scaffold", Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description("Writes a page (with its loader and view model when asked), a layout, a not-found or an error page at the route's folder under Pages, or a server function (its contract in Models, its implementation under Server/ and its registration in Program.Server.cs), never over an existing file.")]
    public async Task<CallToolResult> ScaffoldAsync(
        [Description("page, layout, not-found, error or function")] string kind,
        [Description("The route: /inbox/{id}")] string route = "/",
        [Description("The page's view model class, written in Models")] string? model = null,
        [Description("Write the page's loader: Page.Loader.cs, which runs on the server, or Page.Client.Loader.cs with desktop: true")] bool loader = false,
        [Description("Make the page desktop-only (a:Page.Platforms=\"Desktop\"). It writes no loader by itself: with loader: true, the loader is Page.Client.Loader.cs, which runs on the user's machine and reads workstation state such as a keychain, local files or a local CLI")] bool desktop = false,
        [Description("Answer the files without writing them")] bool dryRun = false,
        [Description("The server function's name, with kind function: Orders writes Models/IOrdersFunctions.cs, Server/OrdersFunctions.cs and its registration in Program.Server.cs")] string? name = null,
        CancellationToken cancellationToken = default)
    {
        if (!Scaffolder.Kinds.Contains(kind))
        {
            return Answers.Refused("invalid-arguments", $"kind is one of {string.Join(", ", Scaffolder.Kinds)}.");
        }

        if (kind == "function")
        {
            return await FunctionAsync(name, dryRun, cancellationToken);
        }

        if (Scaffolder.Plan(app, kind, route, model, loader, desktop) is not { } files || files.Any(file => Sources.PathOf(app, file.Source) is null))
        {
            return Answers.Refused("outside-project", $"'{route}' leaves the app's Pages folder.");
        }

        var existing = files.Where(file => File.Exists(Sources.PathOf(app, file.Source))).Select(static file => file.Source).ToList();
        if (existing.Count > 0)
        {
            return Answers.Refused("exists", $"{string.Join(", ", existing)} already exists; nothing was written.", new JsonObject { ["files"] = new JsonArray([.. existing.Select(static file => (JsonNode)file)]) });
        }

        var names = new JsonArray([.. files.Select(static file => (JsonNode)file.Source)]);
        if (dryRun)
        {
            return Answers.Ok(new JsonObject { ["files"] = names });
        }

        foreach (var (source, text) in files)
        {
            var path = Sources.PathOf(app, source)!;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, text, cancellationToken);
        }

        return Answers.Ok(new JsonObject { ["written"] = names });
    }

    private async Task<CallToolResult> FunctionAsync(string? requested, bool dryRun, CancellationToken cancellationToken)
    {
        if (FunctionScaffold.Name(requested) is not { } name)
        {
            return Answers.Refused("invalid-arguments", "name is the server function's name, a C# identifier such as Orders.");
        }

        var files = FunctionScaffold.Files(app, name);
        var existing = files.Where(file => File.Exists(Sources.PathOf(app, file.Source))).Select(static file => file.Source).ToList();
        if (existing.Count > 0)
        {
            return Answers.Refused("exists", $"{string.Join(", ", existing)} already exists; nothing was written.", new JsonObject { ["files"] = new JsonArray([.. existing.Select(static file => (JsonNode)file)]) });
        }

        var program = Sources.PathOf(app, FunctionScaffold.ProgramServer)!;
        if (FunctionScaffold.Program(app, name, File.Exists(program) ? await File.ReadAllTextAsync(program, cancellationToken) : null) is not { } registered)
        {
            return Answers.Refused("program-server", $"{FunctionScaffold.ProgramServer} has no block-bodied Server(WebApplicationBuilder builder) to register the function in; add {FunctionScaffold.Registration(name)} to it. Nothing was written.");
        }

        var names = new JsonArray([.. files.Select(static file => (JsonNode)file.Source), FunctionScaffold.ProgramServer]);
        if (dryRun)
        {
            return Answers.Ok(new JsonObject { ["files"] = names });
        }

        foreach (var (source, text) in files.Append((FunctionScaffold.ProgramServer, registered)))
        {
            var path = Sources.PathOf(app, source)!;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, text, cancellationToken);
        }

        return Answers.Ok(new JsonObject { ["written"] = names });
    }
}
