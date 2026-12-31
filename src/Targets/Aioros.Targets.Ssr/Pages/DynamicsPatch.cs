using System.Text.Encodings.Web;
using System.Text.Json;
using Aioros.Runtime.Rendering;

namespace Aioros.Targets.Ssr.Pages;

/// <summary>
/// What changed between two dynamics of one plan (<see cref="PlanDynamics"/>), as the script applies it over the dynamics it
/// shows: <c>{"p":[[path,value],…],"s":rules}</c>, each path the indexes down the nested arrays to a value that differs,
/// a list whose length differs replaced whole, as a JSON Patch replaces at a path (RFC 6902). The script applies it over
/// the dynamics a live push brings as well, so a push that lands before the post's answer keeps the change on screen, as
/// React's <c>useOptimistic</c> keeps an optimistic state over the updates that arrive under it.
/// </summary>
internal static class DynamicsPatch
{
    private static readonly JsonWriterOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The patch from <paramref name="before"/> to <paramref name="after"/> with the rule sets to add, or nothing when nothing changed.</summary>
    public static PooledBuffer? Write(ReadOnlySpan<byte> before, ReadOnlySpan<byte> after, ReadOnlySpan<byte> styles)
    {
        using var was = JsonDocument.Parse(before.ToArray());
        using var now = JsonDocument.Parse(after.ToArray());
        var patch = new PooledBuffer();
        var changed = false;
        using (var json = new Utf8JsonWriter(patch, Options))
        {
            json.WriteStartObject();
            json.WriteStartArray("p");
            changed = Diff(json, was.RootElement, now.RootElement, []);
            json.WriteEndArray();
            if (!styles.IsEmpty)
            {
                json.WriteString("s", styles);
            }

            json.WriteEndObject();
        }

        if (changed)
        {
            return patch;
        }

        patch.Dispose();
        return null;
    }

    private static bool Diff(Utf8JsonWriter json, JsonElement was, JsonElement now, List<int> path)
    {
        if (was.ValueKind == JsonValueKind.Array && now.ValueKind == JsonValueKind.Array && was.GetArrayLength() == now.GetArrayLength())
        {
            var changed = false;
            for (var index = 0; index < now.GetArrayLength(); index++)
            {
                path.Add(index);
                changed |= Diff(json, was[index], now[index], path);
                path.RemoveAt(path.Count - 1);
            }

            return changed;
        }

        if (JsonElement.DeepEquals(was, now))
        {
            return false;
        }

        json.WriteStartArray();
        json.WriteStartArray();
        foreach (var index in path)
        {
            json.WriteNumberValue(index);
        }

        json.WriteEndArray();
        now.WriteTo(json);
        json.WriteEndArray();
        return true;
    }
}
