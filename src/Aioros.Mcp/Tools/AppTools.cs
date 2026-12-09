using System.Collections.Immutable;
using System.ComponentModel;
using System.Text.Json.Nodes;
using Aioros.Mcp.Editing;
using Aioros.Mcp.Preview;
using Aioros.Routing.Tables;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Aioros.Mcp.Tools;

/// <summary>The tools that run and look at the app: its description, its preview, its routes, its plans and its frames.</summary>
[McpServerToolType]
public sealed class AppTools(McpApp app, IPreview preview, AppClient client, Designer designer, PreviewPath shown)
{
    [McpServerTool(Name = "app_info", ReadOnly = true, OpenWorld = false)]
    [Description("Describes the app: its project, folder, Aioros version, and whether its web and desktop processes run.")]
    public CallToolResult Info()
    {
        if (app.Project is null)
        {
            return Answers.Refused("app-not-found", $"No Aioros app was found in {app.Folder}: run aioros mcp in the app's folder or its parent.");
        }

        return Answers.Ok(new JsonObject
        {
            ["project"] = app.Project,
            ["folder"] = app.Root,
            ["version"] = app.Version,
            ["processes"] = new JsonObject { ["web"] = Web(preview.Status), ["desktop"] = new JsonObject { ["state"] = "stopped" } },
        });
    }

    [McpServerTool(Name = "preview_start", Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Starts the app with hot reload, as aioros dev does, unless it runs, and answers its address once it listens.")]
    public async Task<CallToolResult> StartAsync(CancellationToken cancellationToken = default)
    {
        var status = await preview.StartAsync(cancellationToken);
        return status.Running ? Answers.Ok(new JsonObject { ["web"] = Web(status) }) : Designer.NotRunning(AppAnswer.NotRunning(status.Output));
    }

    [McpServerTool(Name = "preview_stop", Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Stops the app; a tool that needs it later starts it again.")]
    public async Task<CallToolResult> StopAsync() =>
        Answers.Ok(new JsonObject { ["stopped"] = new JsonArray([.. (await preview.StopAsync() ? (string[])["web"] : []).Select(static name => (JsonNode)name)]) });

    [McpServerTool(Name = "preview_navigate", Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Moves the preview to a path; the frames of the next pushes are taken there.")]
    public async Task<CallToolResult> NavigateAsync([Description("The path, as a visitor requests it: /inbox/42")] string path, CancellationToken cancellationToken = default)
    {
        var routes = await client.GetAsync(AppClient.Design + "/routes", cancellationToken);
        if (Designer.Refusal(routes, path) is { } refused)
        {
            return refused;
        }

        var table = Routes(routes.Json!).Aggregate(RouteTable.Empty, static (table, route) => table.Add(route.Route));
        if (!table.Match(path).IsMatch)
        {
            return Answers.Refused("unknown-route", $"No page answers '{path}'; the preview stays at {shown.Current}.");
        }

        shown.Go(path);
        return Answers.Ok(new JsonObject { ["web"] = new JsonObject { ["path"] = path } });
    }

    [McpServerTool(Name = "list_routes", ReadOnly = true, OpenWorld = false)]
    [Description("Lists the app's routes with the source, layouts, views, loader, platforms and access of each.")]
    public Task<CallToolResult> RoutesAsync(CancellationToken cancellationToken = default) => PassAsync("/routes", cancellationToken);

    [McpServerTool(Name = "list_engine_pages", ReadOnly = true, OpenWorld = false)]
    [Description("Lists the pages the engine answers instead of a plan and why, the posts it answers, and the requests whose plan missed.")]
    public Task<CallToolResult> EnginePagesAsync(CancellationToken cancellationToken = default) => PassAsync("/engine-pages", cancellationToken);

    [McpServerTool(Name = "check_xaml", ReadOnly = true, OpenWorld = false)]
    [Description("Checks a route's plan as aioros build does, with its posts verified; or a source's first route; or whether a XAML text alone parses.")]
    public async Task<CallToolResult> CheckAsync(
        [Description("A route to check: /inbox")] string? route = null,
        [Description("A source whose first route is checked, with its draft as shown")] string? source = null,
        [Description("A XAML text to parse, alone")] string? xaml = null,
        CancellationToken cancellationToken = default)
    {
        if (source is not null)
        {
            source = Sources.Normalize(source);
            if (designer.Drafts.Of(source) is { Error: { } error })
            {
                return Answers.Ok(new JsonObject { ["parses"] = false, ["error"] = Designer.Json(error) });
            }

            var routes = await client.GetAsync(AppClient.Design + "/routes", cancellationToken);
            if (Designer.Refusal(routes, source) is { } refused)
            {
                return refused;
            }

            route = Routes(routes.Json!).FirstOrDefault(served => served.Sources.Contains(source))?.Route;
            if (route is null)
            {
                return Answers.Refused("unknown-route", $"'{source}' serves no route.");
            }
        }

        JsonObject body = route is not null ? new() { ["route"] = route } : xaml is not null ? new() { ["xaml"] = xaml } : [];
        if (body.Count == 0)
        {
            return Answers.Refused("invalid-arguments", "Give a route, a source or a xaml text.");
        }

        var answer = await client.PostAsync(AppClient.Design + "/check", body, cancellationToken);
        if (Designer.Refusal(answer, route ?? "the text") is { } refused)
        {
            return refused;
        }

        return answer.Json!["refused"]?["code"]?.GetValue<string>() is { } code ? Designer.SignIn(code, route!) : Answers.Ok(answer.Json);
    }

    [McpServerTool(Name = "render_route", ReadOnly = true, OpenWorld = false)]
    [Description("Renders a path with the engine and answers its frame (PNG) and its laid-out texts with their boxes.")]
    public async Task<CallToolResult> RenderAsync(
        [Description("The path: /inbox/42")] string path,
        [Description("The width in pixels")] int width = 1280,
        [Description("The height in pixels")] int height = 900,
        [Description("light or dark")] string theme = "light",
        [Description("normal, hover, pressed, focus or disabled")] string state = "normal",
        CancellationToken cancellationToken = default)
    {
        var answer = await client.CaptureAsync(path, new Frame(width, height, theme, state), texts: true, cancellationToken);
        if (Designer.Refusal(answer, path) is { } refused)
        {
            return refused;
        }

        var png = Convert.FromBase64String(answer.Json!["png"]?.GetValue<string>() ?? string.Empty);
        return Answers.Ok(new JsonObject { ["path"] = path, ["texts"] = answer.Json["texts"]?.DeepClone(), ["imageIndex"] = 1 }, Answers.Png(png));
    }

    private async Task<CallToolResult> PassAsync(string endpoint, CancellationToken cancellationToken)
    {
        var answer = await client.GetAsync(AppClient.Design + endpoint, cancellationToken);
        return Designer.Refusal(answer, endpoint) ?? Answers.Ok(answer.Json!);
    }

    private static JsonObject Web(PreviewStatus status) => status.Address is { } address
        ? new JsonObject { ["state"] = "running", ["address"] = address.ToString() }
        : new JsonObject { ["state"] = "stopped" };

    private static IEnumerable<Served> Routes(JsonObject answer) =>
        (answer["routes"] as JsonArray ?? []).OfType<JsonObject>().Select(static route => new Served(
            route["route"]?.GetValue<string>() ?? "/",
            [.. Strings(route["source"]), .. Strings(route["layouts"]), .. Strings(route["views"])]));

    private static IEnumerable<string> Strings(JsonNode? node) => node switch
    {
        JsonArray values => values.Select(static value => value?.GetValue<string>()).OfType<string>(),
        JsonValue value => [value.GetValue<string>()],
        _ => [],
    };

    private sealed record Served(string Route, ImmutableArray<string> Sources);
}
