using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Aioros.Mcp.Hub;

/// <summary>
/// The <c>MCP-Protocol-Version</c> header of a relayed <c>initialize</c>: the version its own body declares, never the one
/// the hub transport kept from an earlier <c>server/discover</c>, such as a probe the agent gave up on before its answer came
/// back and then followed with the handshake. Only a version of the form <c>YYYY-MM-DD</c>, as MCP names its versions, is
/// set, through the validating <c>Add</c>; any other leaves the header off, so no text in a body becomes a line of the request.
/// </summary>
internal static partial class HandshakeVersion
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
        if (JsonNode.Parse(body) is JsonObject { } message && message["params"]?["protocolVersion"] is JsonValue value && value.TryGetValue(out string? version) && Dated().IsMatch(version))
        {
            request.Headers.Add(Header, version);
        }
    }

    [GeneratedRegex(@"\A\d{4}-\d{2}-\d{2}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Dated();
}
