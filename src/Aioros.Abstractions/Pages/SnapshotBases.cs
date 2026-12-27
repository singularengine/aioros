using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;

namespace Aioros.Pages;

/// <summary>
/// A digest of what the loaders built under each root member (<c>slot.field</c>) a snapshot names: a delta speaks of the
/// objects of the graph its post's loaders built by their places, so when the data under a member changed before the next
/// post (a server function saved what the page shows, another visitor edited it), those places name other objects, and
/// the snapshot's entries under that member are not restored: the member is kept as the next post's loaders built it.
/// Each digest has two halves, the shape (the places, the types and the references) and everything; when only the values
/// changed, the objects are where they were, and the parts the post changed on objects that kept their place are still
/// written over what the loaders built.
/// </summary>
internal static class SnapshotBases
{
    public const int IdentityLength = 6;

    private const int Length = 8;

    public static ImmutableDictionary<string, string> Of(ModelGraph baseline, IEnumerable<string> members)
    {
        var wanted = members.ToHashSet(StringComparer.Ordinal);
        return wanted.Count == 0 ? ImmutableDictionary<string, string>.Empty : Digests(baseline, wanted);
    }

    public static (ImmutableHashSet<string> Reshaped, ImmutableHashSet<string> Changed) Drifted(ModelGraph baseline, IReadOnlyDictionary<string, string> bases)
    {
        if (bases.Count == 0)
        {
            return ([], []);
        }

        var now = Digests(baseline, bases.Keys.ToHashSet(StringComparer.Ordinal));
        var changed = bases.Where(pair => !string.Equals(now[pair.Key], pair.Value, StringComparison.Ordinal)).ToList();
        return ([.. changed.Where(pair => !now[pair.Key].AsSpan(0, Length).SequenceEqual(pair.Value.AsSpan(0, Math.Min(Length, pair.Value.Length)))).Select(static pair => pair.Key)],
            [.. changed.Select(static pair => pair.Key)]);
    }

    /// <summary>
    /// What names an object across two graphs the loaders built: its key, when its type has a field the way Entity Framework
    /// finds one by convention (<c>Id</c>, <c>Key</c> or the type's name followed by <c>Id</c>) holding a value, or else its
    /// type, the values it holds itself and the identities of the objects it references (a row wrapping a record is named by
    /// the record's key), so two objects of a type swapped by the loaders are told apart.
    /// </summary>
    public static string Identity(ModelGraph graph, GraphNode node, Dictionary<GraphNode, string> known)
    {
        if (known.TryGetValue(node, out var found))
        {
            return found;
        }

        known[node] = string.Empty;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Add(hash, node.Type.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|");
        var type = graph.Page!.Types[node.Type];
        if (type.Kind == SnapshotKind.Members && Key(type) is var key and >= 0 && key < node.Parts.Length && node.Parts[key].Kind == AtomKind.Text)
        {
            Add(hash, "k" + node.Parts[key].Text);
        }
        else
        {
            foreach (var part in node.Parts)
            {
                Value(hash, graph, part, known);
            }
        }

        return known[node] = Convert.ToBase64String(hash.GetHashAndReset(), 0, 6)[..IdentityLength];
    }

    /// <summary>The identities of the objects under each of <paramref name="members"/>, by place, leaving out those another object there shares.</summary>
    public static Dictionary<string, string> Identities(ModelGraph graph, IEnumerable<GraphNode> nodes, Dictionary<GraphNode, string> known)
    {
        var all = nodes.Select(node => (node.Place, Identity: Identity(graph, node, known), Member: Member(node.Place))).ToList();
        var shared = all.GroupBy(static found => (found.Member, found.Identity)).Where(static group => group.Count() > 1).Select(static group => group.Key).ToHashSet();
        return all.Where(found => !shared.Contains((found.Member, found.Identity))).ToDictionary(static found => found.Place, static found => found.Identity, StringComparer.Ordinal);
    }

    public static string? Member(string place)
    {
        var first = place.IndexOf('.', StringComparison.Ordinal);
        if (first < 0)
        {
            return null;
        }

        var second = place.IndexOf('.', first + 1);
        return second < 0 ? place : place[..second];
    }

    private static ImmutableDictionary<string, string> Digests(ModelGraph baseline, HashSet<string> members)
    {
        var hashes = members.ToDictionary(static member => member, static _ => (Shape: IncrementalHash.CreateHash(HashAlgorithmName.SHA256), All: IncrementalHash.CreateHash(HashAlgorithmName.SHA256)), StringComparer.Ordinal);
        try
        {
            foreach (var node in baseline.Nodes)
            {
                if (Member(node.Place) is { } member && hashes.TryGetValue(member, out var hash))
                {
                    Add(hash.Shape, hash.All, baseline, node);
                }
            }

            return hashes.ToImmutableDictionary(static pair => pair.Key, static pair => Text(pair.Value.Shape) + Text(pair.Value.All), StringComparer.Ordinal);
        }
        finally
        {
            foreach (var (shape, all) in hashes.Values)
            {
                shape.Dispose();
                all.Dispose();
            }
        }
    }

    private static string Text(IncrementalHash hash) => Convert.ToBase64String(hash.GetHashAndReset(), 0, 6)[..Length];

    private static int Key(SnapshotType type)
    {
        var name = type.Name.AsSpan(type.Name.LastIndexOfAny(['.', '+']) + 1);
        for (var index = 0; index < type.Fields.Length; index++)
        {
            var field = type.Fields[index];
            if (field.Equals("Id", StringComparison.OrdinalIgnoreCase) || field.Equals("Key", StringComparison.OrdinalIgnoreCase)
                || (field.Length == name.Length + 2 && field.EndsWith("Id", StringComparison.OrdinalIgnoreCase) && field.AsSpan(0, name.Length).Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                return index;
            }
        }

        return -1;
    }

    private static void Value(IncrementalHash hash, ModelGraph graph, in SnapshotAtom part, Dictionary<GraphNode, string> known)
    {
        switch (part.Kind)
        {
            case AtomKind.Text:
                Add(hash, "t" + part.Text!.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + part.Text);
                break;
            case AtomKind.Node:
                Add(hash, "r" + (graph.Of(part.Node) is { } child ? Identity(graph, child, known) : string.Empty) + ";");
                break;
            case AtomKind.Group:
                Add(hash, "(");
                foreach (var item in part.Group!)
                {
                    Value(hash, graph, item, known);
                }

                Add(hash, ")");
                break;
            default:
                Add(hash, part.Kind == AtomKind.Null ? "n" : "k");
                break;
        }
    }

    private static void Add(IncrementalHash shape, IncrementalHash all, ModelGraph baseline, GraphNode node)
    {
        var head = node.Place + "|" + node.Type.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|";
        Add(shape, head);
        Add(all, head);
        foreach (var part in node.Parts)
        {
            Add(shape, all, baseline, part);
        }
    }

    private static void Add(IncrementalHash shape, IncrementalHash all, ModelGraph baseline, in SnapshotAtom part)
    {
        switch (part.Kind)
        {
            case AtomKind.Text:
                Add(shape, "t");
                Add(all, "t" + part.Text!.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + part.Text);
                break;
            case AtomKind.Node:
                var reference = "r" + (baseline.Of(part.Node)?.Place ?? string.Empty) + ";";
                Add(shape, reference);
                Add(all, reference);
                break;
            case AtomKind.Group:
                Add(shape, "(");
                Add(all, "(");
                foreach (var item in part.Group!)
                {
                    Add(shape, all, baseline, item);
                }

                Add(shape, ")");
                Add(all, ")");
                break;
            default:
                var kind = part.Kind == AtomKind.Null ? "n" : "k";
                Add(shape, kind);
                Add(all, kind);
                break;
        }
    }

    private static void Add(IncrementalHash hash, string text) => hash.AppendData(Encoding.UTF8.GetBytes(text));
}
