using System.Collections.Immutable;
using System.Text.Json;

namespace Aioros.DevTools.Pages;

/// <summary>An element's border box in CSS pixels, from the document's origin.</summary>
public readonly record struct LayoutBox(double X, double Y, double Width, double Height);

/// <summary>
/// An element of a page's layout tree: its tag name in lower case, the index of its parent element in the tree (<c>-1</c>
/// for the root), its border box when it is laid out, and its place in the XAML (<c>data-aioros-src</c>) when the page
/// was answered in a design session.
/// </summary>
public sealed record LayoutNode(string Name, int Parent, LayoutBox? Box, string? Source);

/// <summary>
/// Reads a page's layout tree from Chromium's <c>DOMSnapshot.captureSnapshot</c> answer: the main document's node table,
/// whose strings are indexes into the answer's string table, joined with its layout table by node index. Elements only:
/// the document, text, comments and pseudo-elements are left out, and an element's parent is its nearest element ancestor.
/// </summary>
internal static class LayoutTrees
{
    private const int ElementNode = 1;

    public const string SourceAttribute = "data-aioros-src";

    public static ImmutableArray<LayoutNode> Read(JsonElement snapshot)
    {
        var strings = snapshot.GetProperty("strings");
        var document = snapshot.GetProperty("documents")[0];
        var nodes = document.GetProperty("nodes");
        var parents = nodes.GetProperty("parentIndex");
        var types = nodes.GetProperty("nodeType");
        var names = nodes.GetProperty("nodeName");
        var attributes = nodes.GetProperty("attributes");
        var pseudo = Indexes(nodes, "pseudoType");
        var boxes = Boxes(document.GetProperty("layout"));
        var count = types.GetArrayLength();
        var elementOf = new int[count];
        var tree = ImmutableArray.CreateBuilder<LayoutNode>();
        for (var node = 0; node < count; node++)
        {
            var parent = parents[node].GetInt32() is >= 0 and var above ? elementOf[above] : -1;
            if (types[node].GetInt32() != ElementNode || pseudo.Contains(node))
            {
                elementOf[node] = parent;
                continue;
            }

            elementOf[node] = tree.Count;
            tree.Add(new LayoutNode(
                strings[names[node].GetInt32()].GetString()!.ToLowerInvariant(),
                parent,
                boxes.TryGetValue(node, out var box) ? box : null,
                Source(attributes[node], strings)));
        }

        return tree.ToImmutable();
    }

    private static Dictionary<int, LayoutBox> Boxes(JsonElement layout)
    {
        var indexes = layout.GetProperty("nodeIndex");
        var bounds = layout.GetProperty("bounds");
        var boxes = new Dictionary<int, LayoutBox>(indexes.GetArrayLength());
        for (var entry = 0; entry < indexes.GetArrayLength(); entry++)
        {
            var rectangle = bounds[entry];
            boxes.TryAdd(indexes[entry].GetInt32(), new LayoutBox(rectangle[0].GetDouble(), rectangle[1].GetDouble(), rectangle[2].GetDouble(), rectangle[3].GetDouble()));
        }

        return boxes;
    }

    private static string? Source(JsonElement pairs, JsonElement strings)
    {
        for (var name = 0; name + 1 < pairs.GetArrayLength(); name += 2)
        {
            if (strings[pairs[name].GetInt32()].ValueEquals(SourceAttribute))
            {
                return strings[pairs[name + 1].GetInt32()].GetString();
            }
        }

        return null;
    }

    private static HashSet<int> Indexes(JsonElement nodes, string rare) =>
        nodes.TryGetProperty(rare, out var data) ? [.. data.GetProperty("index").EnumerateArray().Select(static index => index.GetInt32())] : [];
}
