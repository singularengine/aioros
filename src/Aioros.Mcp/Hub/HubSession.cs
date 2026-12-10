using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Aioros.Mcp.Hub;

/// <summary>The repository's hub as <c>.aioros/hub.json</c> names it: its loopback address, its MCP path and its token.</summary>
public sealed record HubFile(Uri Address, string Mcp, string Token)
{
    public const string Path = ".aioros/hub.json";

    public Uri Endpoint => new(Address, Mcp);

    /// <summary>Whether the hub's endpoint is on the loopback address, the only place a hub is bridged to.</summary>
    public bool OnLoopback => Address.IsLoopback && Endpoint.IsLoopback;

    public static async Task<HubFile?> ReadAsync(string folder, CancellationToken cancellationToken)
    {
        var path = System.IO.Path.Combine(folder, Path);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var json = JsonNode.Parse(await File.ReadAllTextAsync(path, cancellationToken));
            return json?["address"]?.GetValue<string>() is { } address && Uri.TryCreate(address, UriKind.Absolute, out var uri) && json["token"]?.GetValue<string>() is { } token
                ? new HubFile(uri, json["mcp"]?.GetValue<string>() ?? "/mcp", token)
                : null;
        }
        catch (Exception failure) when (failure is JsonException or IOException or InvalidOperationException)
        {
            return null;
        }
    }
}

/// <summary>A session the hub opened for one agent (<c>session_open</c>): its name, its token and the design user it was opened as.</summary>
public sealed record HubSession(HubFile Hub, string Name, string Token, HubUser? User = null)
{
    /// <summary>
    /// Opens a session under <paramref name="name"/> with the hub's token, as <paramref name="user"/> when one is given (a
    /// hub whose <c>session_open</c> does not take a user ignores it): the session, the hub's refusal when it answers with
    /// one, or neither when it does not answer.
    /// </summary>
    public static async Task<HubOpening> OpenAsync(HubFile hub, string name, HubUser? user, HttpMessageHandler http, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(hub);
        try
        {
            var result = await CallAsync(hub, hub.Token, http, "session_open", Opening(name, user), cancellationToken);
            var answer = result.StructuredContent is { } content ? JsonNode.Parse(content.GetRawText()) as JsonObject : null;
            if (result.IsError == true)
            {
                return new HubOpening(null, HubRefusal.Of(answer));
            }

            return answer?["token"]?.GetValue<string>() is { } token ? new HubOpening(new HubSession(hub, answer["name"]?.GetValue<string>() ?? name, token, user), null) : HubOpening.None;
        }
        catch (Exception failure) when (failure is HttpRequestException or McpException or IOException or JsonException or InvalidOperationException or TaskCanceledException)
        {
            return HubOpening.None;
        }
    }

    /// <summary>Ends the session when the agent's stream ends.</summary>
    public async Task CloseAsync(HttpMessageHandler http, CancellationToken cancellationToken)
    {
        try
        {
            await CallAsync(Hub, Hub.Token, http, "session_close", new Dictionary<string, object?> { ["name"] = Name }, cancellationToken);
        }
        catch (Exception failure) when (failure is HttpRequestException or McpException or IOException or InvalidOperationException or TaskCanceledException)
        {
            return;
        }
    }

    /// <summary>The hub's Streamable HTTP endpoint, with <paramref name="token"/> as a bearer, or none when the client's handler sets it.</summary>
    public static HttpClientTransportOptions Transport(HubFile hub, string? token)
    {
        ArgumentNullException.ThrowIfNull(hub);
        return new HttpClientTransportOptions
        {
            Endpoint = hub.Endpoint,
            TransportMode = HttpTransportMode.StreamableHttp,
            AdditionalHeaders = token is null ? null : new Dictionary<string, string> { ["Authorization"] = new AuthenticationHeaderValue("Bearer", token).ToString() },
        };
    }

    private static Dictionary<string, object?> Opening(string name, HubUser? user) => user is null
        ? new() { ["name"] = name }
        : new() { ["name"] = name, ["user"] = user.Name, ["roles"] = user.Roles.ToArray() };

    private static async Task<CallToolResult> CallAsync(HubFile hub, string token, HttpMessageHandler http, string tool, Dictionary<string, object?> arguments, CancellationToken cancellationToken)
    {
        using var client = new HttpClient(http, disposeHandler: false);
        await using var transport = new HttpClientTransport(Transport(hub, token), client, NullLoggerFactory.Instance);
        await using var mcp = await McpClient.CreateAsync(transport, cancellationToken: cancellationToken);
        return await mcp.CallToolAsync(tool, arguments, cancellationToken: cancellationToken);
    }
}

/// <summary>What the hub answered <c>session_open</c>: the session, or its refusal, or neither when no hub answered.</summary>
public sealed record HubOpening(HubSession? Session, HubRefusal? Refusal)
{
    public static HubOpening None { get; } = new(null, null);
}

/// <summary>The hub's refusal of a session: its code, its message and the rest of what it said (a limit, for example).</summary>
public sealed record HubRefusal(string Code, string Message, JsonObject Details)
{
    public static HubRefusal Of(JsonObject? answer)
    {
        var error = answer?["error"] as JsonObject ?? [];
        var details = new JsonObject();
        foreach (var (key, value) in error.Where(static field => field.Key is not ("code" or "message")))
        {
            details[key] = value?.DeepClone();
        }

        return new HubRefusal(error["code"]?.GetValue<string>() ?? "refused", error["message"]?.GetValue<string>() ?? "The hub refused the session.", details);
    }
}
