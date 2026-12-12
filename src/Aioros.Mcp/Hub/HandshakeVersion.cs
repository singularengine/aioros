using System.Text.Json.Nodes;

namespace Aioros.Mcp.Hub;

/// <summary>
/// The <c>MCP-Protocol-Version</c> header of a relayed <c>initialize</c>: the version its own body declares, never the one
/// the hub transport kept from an earlier <c>server/discover</c>, such as a probe the agent gave up on before its answer came
/// back and then followed with the handshake.
/// </summary>
internal static class HandshakeVersion
{
    private const string Header = "MCP-Protocol-Version";

    private const string Method = "Mcp-Method";

    public static void Match(HttpRequestMessage request, byte[] body)
    {
        if (!request.Headers.TryGetValues(Method, out var methods) || !methods.Contains("initialize", StringComparer.Ordinal))
        {
            return;
        }

        request.Headers.Remove(Header);
        if (JsonNode.Parse(body) is JsonObject { } message && message["params"]?["protocolVersion"] is JsonValue value && value.TryGetValue(out string? version))
        {
            request.Headers.TryAddWithoutValidation(Header, version);
        }
    }
}
