using Aioros.Mcp.Editing;
using Aioros.Mcp.Preview;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;

namespace Aioros.Mcp;

/// <summary>The single-agent tools of Aioros as an MCP server: registered into any host's services, and served over a pair of streams.</summary>
public static class McpServers
{
    public const string Name = "aioros";

    public const string Instructions = """
        Aioros builds web and desktop apps from XAML. Edit the interface through these tools, not by writing .axaml files:
        1. Push: xaml_push (or xaml_patch) shows a source's text in the running app without saving it, and answers its version, errors and a frame.
        2. Look: render_route and the push's frame show the page; check_xaml and list_engine_pages say whether its plan is kept; list_routes and xaml_get read the app.
        3. Commit: xaml_commit writes the draft to disk only over the text it started from; xaml_revert drops it.
        catalog_controls and search_docs answer which controls Aioros writes and how; scaffold creates pages, layouts and loaders by convention.
        When a coordinating hub answers for this repository, claim a file before editing it with other tools.
        """;

    /// <summary>
    /// Registers the tools working on <paramref name="app"/>, its preview, the client of its design endpoints with the
    /// development token, the user guarded pages are checked and rendered as (<c>name; role, role</c>), if any, and the
    /// browser that takes the web frames: <paramref name="browser"/>, or a headless Chromium; and the app's native renderer
    /// when <c>--native</c> runs one.
    /// </summary>
    public static IServiceCollection AddAiorosTools(IServiceCollection services, McpApp app, IPreview preview, HttpMessageHandler http, string token, string? designUser = null, IWebFrames? browser = null, INativePreview? native = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton(app).AddSingleton(preview).AddSingleton(new AppClient(preview, http, token, designUser))
            .AddSingleton<DraftBook>().AddSingleton<PreviewPath>().AddSingleton<Designer>();
        if (browser is null)
        {
            services.AddSingleton<IWebFrames>(_ => new BrowserFrames(token, designUser: designUser));
        }
        else
        {
            services.AddSingleton(browser);
        }

        if (native is not null)
        {
            services.AddSingleton(native);
        }

        services.AddMcpServer(options =>
        {
            options.ServerInfo = new() { Name = Name, Version = app.Version };
            options.ServerInstructions = Instructions;
        }).WithTools<Tools.AppTools>().WithTools<Tools.XamlTools>().WithTools<Tools.GuideTools>();
        return services;
    }

    /// <summary>Serves the registered tools over <paramref name="input"/> and <paramref name="output"/> until the client's stream ends.</summary>
    public static async Task RunAsync(IServiceProvider services, Stream input, Stream output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        await using var transport = new StreamServerTransport(input, output, Name, NullLoggerFactory.Instance);
        await using var server = McpServer.Create(transport, services.GetRequiredService<IOptions<McpServerOptions>>().Value, NullLoggerFactory.Instance, services);
        await server.RunAsync(cancellationToken);
    }
}
