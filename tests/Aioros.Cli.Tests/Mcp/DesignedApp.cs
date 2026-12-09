using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aioros.Mcp;
using Aioros.Mcp.Preview;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;

namespace Aioros.Cli.Tests.Mcp;

/// <summary>
/// An app folder (<c>Shop/Shop.csproj</c> with its pages) and a stand-in for its running preview: the design endpoints and
/// the capture answered as the app answers them, every request kept.
/// </summary>
internal sealed class DesignedApp : IAsyncDisposable
{
    public const string Token = "0123456789abcdef";

    public const string Head = "<UserControl xmlns=\"https://github.com/avaloniaui\">\n";

    public static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 1, 2, 3];

    private DesignedApp(DirectoryInfo folder, WebApplication server)
    {
        Folder = folder;
        Server = server;
        App = new McpApp(folder.FullName, Path.Combine("Shop", "Shop.csproj"), "1.2.3");
        Preview = new FakePreview(new Uri("http://localhost:4100/"));
    }

    public DirectoryInfo Folder { get; }

    public WebApplication Server { get; }

    public McpApp App { get; }

    public FakePreview Preview { get; }

    /// <summary>The design user each request came with (<c>X-Aioros-Design-User</c>), by path with query; empty when none.</summary>
    public ConcurrentQueue<(string Path, string User)> Users { get; } = new();

    /// <summary>The requests the app answered: method, path with query, and body.</summary>
    public ConcurrentQueue<(string Method, string Path, JsonObject? Body)> Requests { get; } = new();

    public static string Page(string text) => Head + "  <TextBlock Text=\"" + text + "\" />\n</UserControl>";

    public static async Task<DesignedApp> StartAsync()
    {
        var folder = Directory.CreateTempSubdirectory("aioros-mcp-");
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        var server = builder.Build();
        var app = new DesignedApp(folder, server);
        await app.WriteAsync("Shop.csproj", "<Project Sdk=\"Microsoft.NET.Sdk.Web\" />");
        await app.WriteAsync("Pages/Page.axaml", Page("home"));
        await app.WriteAsync("Pages/Layout.axaml", Page("layout"));
        await app.WriteAsync("Pages/about/Page.axaml", Page("about"));
        app.Map();
        await server.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    public HttpMessageHandler Handler => Server.GetTestServer().CreateHandler();

    public Action<Microsoft.Extensions.DependencyInjection.IServiceCollection> Tools(IPreview? preview = null, IWebFrames? browser = null, string? user = null, INativePreview? native = null) =>
        services => McpServers.AddAiorosTools(services, App, preview ?? Preview, Handler, Token, user, browser ?? NoBrowser.Instance, native);

    public string PathOf(string source) => Path.Combine(Folder.FullName, "Shop", source);

    public async Task<string> WriteAsync(string source, string text)
    {
        var path = PathOf(source);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, text, TestContext.Current.CancellationToken);
        return path;
    }

    public Task<string> ReadAsync(string source) => File.ReadAllTextAsync(PathOf(source), TestContext.Current.CancellationToken);

    public async ValueTask DisposeAsync()
    {
        await Server.DisposeAsync();
        Folder.Delete(recursive: true);
    }

    private static readonly JsonArray Routes =
    [
        new JsonObject { ["route"] = "/", ["source"] = "Pages/Page.axaml", ["layouts"] = new JsonArray("Pages/Layout.axaml"), ["views"] = new JsonArray() },
        new JsonObject { ["route"] = "/about", ["source"] = "Pages/about/Page.axaml", ["layouts"] = new JsonArray("Pages/Layout.axaml"), ["views"] = new JsonArray() },
    ];

    private void Map()
    {
        Server.Use(async (http, next) =>
        {
            JsonObject? body = null;
            if (http.Request.ContentLength > 0 || http.Request.Method == "POST")
            {
                body = await JsonNode.ParseAsync(http.Request.Body, cancellationToken: http.RequestAborted) as JsonObject;
            }

            Requests.Enqueue((http.Request.Method, http.Request.Path + http.Request.QueryString, body));
            Users.Enqueue((http.Request.Path + http.Request.QueryString, http.Request.Headers["X-Aioros-Design-User"].ToString()));
            http.Items["body"] = body;
            if (http.Request.Headers["X-Aioros-Development-Token"] != Token)
            {
                http.Response.StatusCode = 403;
                return;
            }

            await next(http);
        });
        Server.MapPost("/_aioros/design/xaml", static (HttpContext http) => Push((JsonObject)http.Items["body"]!));
        Server.MapPost("/_aioros/design/revert", static (HttpContext http) => Results.Json(new JsonObject { ["applied"] = true, ["error"] = null, ["restyled"] = false }));
        Server.MapGet("/_aioros/design/routes", static () => Results.Json(new JsonObject { ["routes"] = Routes.DeepClone() }));
        Server.MapGet("/_aioros/design/engine-pages", static () => Results.Json(new JsonObject
        {
            ["pages"] = new JsonArray(new JsonObject { ["route"] = "/about", ["reason"] = "Button.Command is the action 'Missing'", ["at"] = null }),
            ["posts"] = new JsonArray(),
            ["misses"] = new JsonArray(),
        }));
        Server.MapPost("/_aioros/design/check", static (HttpContext http) => Guarded(http) && ((JsonObject)http.Items["body"]!)["route"]?.GetValue<string>() == "/admin"
            ? Results.Json(new JsonObject { ["refused"] = new JsonObject { ["code"] = "sign-in-required", ["message"] = SignIn }, ["plan"] = new JsonObject { ["reusable"] = false } })
            : Check((JsonObject)http.Items["body"]!));
        Server.MapGet("/_aioros/capture", static (HttpContext http) => Capture(http));
    }

    private const string SignIn = "The server asks for a sign-in before this call.";

    private static IResult Capture(HttpContext http) =>
        http.Request.Query["path"] == "/missing" ? Results.StatusCode(404)
        : Guarded(http) && http.Request.Query["path"] == "/admin" ? Results.Json(new JsonObject { ["code"] = "sign-in-required", ["message"] = SignIn }, statusCode: 401)
        : http.Request.Query["format"] == "json" ? Results.Json(new JsonObject
        {
            ["png"] = Convert.ToBase64String(Png),
            ["texts"] = new JsonArray(new JsonObject { ["text"] = "home", ["x"] = 10, ["y"] = 20, ["width"] = 40, ["height"] = 16 }),
        })
        : Results.Bytes(Png, "image/png");

    private static bool Guarded(HttpContext http) => http.Request.Headers["X-Aioros-Design-User"].Count == 0;

    private static IResult Push(JsonObject body)
    {
        var source = body["source"]!.GetValue<string>();
        var xaml = body["xaml"]!.GetValue<string>();
        if (source.StartsWith("Styles/", StringComparison.Ordinal) || source.StartsWith("Components/", StringComparison.Ordinal))
        {
            return Results.Json(new JsonObject { ["code"] = "not-live-yet" }, statusCode: 422);
        }

        return xaml.Contains("<broken", StringComparison.Ordinal)
            ? Results.Json(new JsonObject { ["applied"] = false, ["error"] = new JsonObject { ["message"] = "Unexpected element 'broken'", ["line"] = 2, ["column"] = 3 }, ["restyled"] = false })
            : Results.Json(new JsonObject { ["applied"] = true, ["error"] = null, ["restyled"] = xaml.Contains("<Style ", StringComparison.Ordinal) });
    }

    private static IResult Check(JsonObject body) => body["route"]?.GetValue<string>() switch
    {
        { } route => Results.Json(new JsonObject { ["parses"] = true, ["error"] = null, ["plan"] = new JsonObject { ["reusable"] = route == "/", ["failure"] = route == "/" ? null : "Button.Command is the action 'Missing'" } }),
        null => Results.Json(new JsonObject { ["parses"] = false, ["error"] = new JsonObject { ["message"] = "Unexpected end of file", ["line"] = 1, ["column"] = 12 } }),
    };

    public static JsonElement Element(JsonObject json) => JsonDocument.Parse(json.ToJsonString()).RootElement.Clone();
}

/// <summary>A preview that is started on demand at a fixed address, or fails with its output.</summary>
internal sealed class FakePreview(Uri address, string? failure = null) : IPreview
{
    private int _starts;

    private int _running;

    public int Starts => Volatile.Read(ref _starts);

    public PreviewStatus Status => Volatile.Read(ref _running) == 1 ? new PreviewStatus(address) : PreviewStatus.Stopped;

    public ValueTask<PreviewStatus> StartAsync(CancellationToken cancellationToken)
    {
        if (failure is not null)
        {
            return ValueTask.FromResult(new PreviewStatus(null, failure));
        }

        if (Interlocked.Exchange(ref _running, 1) == 0)
        {
            Interlocked.Increment(ref _starts);
        }

        return ValueTask.FromResult(new PreviewStatus(address));
    }

    public ValueTask<bool> StopAsync() => ValueTask.FromResult(Interlocked.Exchange(ref _running, 0) == 1);
}

/// <summary>A machine with no browser: every web frame is the engine's.</summary>
internal sealed class NoBrowser : IWebFrames
{
    public static readonly NoBrowser Instance = new();

    public Task<byte[]?> CaptureAsync(Uri app, string path, Aioros.Mcp.Editing.Frame frame, CancellationToken cancellationToken) => Task.FromResult<byte[]?>(null);
}
