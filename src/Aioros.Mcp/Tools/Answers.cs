using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;

namespace Aioros.Mcp.Tools;

/// <summary>
/// A tool's answer: its structured content, the same JSON as its text block for clients that read text only, and its
/// images; a refusal is an error result whose content names a code, as Studio's and Kensho's tools answer.
/// </summary>
public static class Answers
{
    public static CallToolResult Ok(JsonObject content, params IEnumerable<ContentBlock> images)
    {
        ArgumentNullException.ThrowIfNull(content);
        return new CallToolResult
        {
            StructuredContent = Element(content),
            Content = [new TextContentBlock { Text = content.ToJsonString() }, .. images],
        };
    }

    public static CallToolResult Refused(string code, string message, JsonObject? details = null)
    {
        var error = new JsonObject { ["code"] = code, ["message"] = message };
        foreach (var (name, value) in details ?? [])
        {
            error[name] = value?.DeepClone();
        }

        var content = new JsonObject { ["error"] = error };
        return new CallToolResult
        {
            IsError = true,
            StructuredContent = Element(content),
            Content = [new TextContentBlock { Text = content.ToJsonString() }],
        };
    }

    public static ImageContentBlock Png(byte[] png) => ImageContentBlock.FromBytes(png, "image/png");

    private static JsonElement Element(JsonObject content)
    {
        using var document = JsonDocument.Parse(content.ToJsonString());
        return document.RootElement.Clone();
    }

    internal static JsonObject Object(JsonElement element) =>
        JsonNode.Parse(element.GetRawText()) as JsonObject ?? [];
}
