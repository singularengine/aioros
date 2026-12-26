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

/// <summary>
/// Text every member of a list's items writes but the first, counted under a key: <c>tabindex="-1"</c> on each item's
/// tab stop after the first in a container Tab enters once (<c>KeyboardNavigation.TabNavigation="Once"</c>).
/// </summary>
public sealed record AfterFirstNode(string Key, string Text) : IPlanNode
{
    public void Write(ref HtmlOutput output, RenderScope scope)
    {
        if (output.NextMember(Key) > 0)
        {
            output.WriteRaw(Text);
        }
    }

    internal static string? Serialize(Utf8JsonWriter writer, AfterFirstNode after)
    {
        writer.WriteString("t", "after-first");
        writer.WriteString("k", after.Key);
        writer.WriteString("x", after.Text);
        return null;
    }

    internal static AfterFirstNode Read(JsonElement element) => new(element.GetProperty("k").GetString()!, element.GetProperty("x").GetString()!);
}
