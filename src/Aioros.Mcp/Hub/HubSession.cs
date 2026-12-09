using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol;
using ModelContextProtocol.Client;

namespace Aioros.Mcp.Hub;

/// <summary>The repository's hub as <c>.aioros/hub.json</c> names it: its loopback address, its MCP path and its token.</summary>
public sealed record HubFile(Uri Address, string Mcp, string Token)
{
    public const string Path = ".aioros/hub.json";

    public Uri Endpoint => new(Address, Mcp);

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

/// <summary>A session the hub opened for one agent (<c>session_open</c>): its name, color and token.</summary>
public sealed record HubSession(HubFile Hub, string Name, string Token)
{
    /// <summary>Opens a session under <paramref name="name"/> with the hub's token; none when the hub does not answer.</summary>
    public static async Task<HubSession?> OpenAsync(HubFile hub, string name, HttpMessageHandler http, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(hub);
        try
        {
            var answer = await CallAsync(hub, hub.Token, http, "session_open", name, cancellationToken);
            return answer?["token"]?.GetValue<string>() is { } token ? new HubSession(hub, answer["name"]?.GetValue<string>() ?? name, token) : null;
        }
        catch (Exception failure) when (failure is HttpRequestException or McpException or IOException or JsonException or InvalidOperationException or TaskCanceledException)
        {
            return null;
        }
    }

    /// <summary>Ends the session when the agent's stream ends.</summary>
    public async Task CloseAsync(HttpMessageHandler http, CancellationToken cancellationToken)
    {
        try
        {
            await CallAsync(Hub, Hub.Token, http, "session_close", Name, cancellationToken);
        }
        catch (Exception failure) when (failure is HttpRequestException or McpException or IOException or InvalidOperationException or TaskCanceledException)
        {
            return;
        }
    }

    public static HttpClientTransportOptions Transport(HubFile hub, string token)
    {
        ArgumentNullException.ThrowIfNull(hub);
        return new HttpClientTransportOptions
        {
            Endpoint = hub.Endpoint,
            TransportMode = HttpTransportMode.StreamableHttp,
            AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = new AuthenticationHeaderValue("Bearer", token).ToString() },
        };
    }

    private static async Task<JsonObject?> CallAsync(HubFile hub, string token, HttpMessageHandler http, string tool, string name, CancellationToken cancellationToken)
    {
        using var client = new HttpClient(http, disposeHandler: false);
        await using var transport = new HttpClientTransport(Transport(hub, token), client, NullLoggerFactory.Instance);
        await using var mcp = await McpClient.CreateAsync(transport, cancellationToken: cancellationToken);
        var result = await mcp.CallToolAsync(tool, new Dictionary<string, object?> { ["name"] = name }, cancellationToken: cancellationToken);
        return result.IsError == true || result.StructuredContent is not { } content ? null : JsonNode.Parse(content.GetRawText()) as JsonObject;
    }
}
