using System.Text.Json;

namespace Aioros.Runtime.Rendering;

/// <summary>A radio's position in a group whose members a list's items hold, counted in the order they are written: its value.</summary>
public sealed record GroupPositionNode(string Key) : IPlanNode
{
    public void Write(ref HtmlOutput output, RenderScope scope) => output.WriteNumber(output.NextMember(Key));

    internal static string? Serialize(Utf8JsonWriter writer, GroupPositionNode position)
    {
        writer.WriteString("t", "group-at");
        writer.WriteString("k", position.Key);
        return null;
    }

    internal static GroupPositionNode Read(JsonElement element) => new(element.GetProperty("k").GetString()!);
}
