using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;

namespace Aioros.Pages;

/// <summary>
/// A digest of what the loaders built under each root member (<c>slot.field</c>) a snapshot names: a delta speaks of the
/// objects of the graph its post's loaders built by their places, so when the data under a member changed before the next
/// post (a server function saved what the page shows, another visitor edited it), those places name other objects, and
/// the snapshot's entries under that member are not restored: the member is kept as the next post's loaders built it.
/// </summary>
internal static class SnapshotBases
{
    private const int Length = 8;

    public static ImmutableDictionary<string, string> Of(ModelGraph baseline, IEnumerable<string> members)
    {
        var wanted = members.ToHashSet(StringComparer.Ordinal);
        return wanted.Count == 0 ? ImmutableDictionary<string, string>.Empty : Digests(baseline, wanted);
    }

    public static ImmutableHashSet<string> Drifted(ModelGraph baseline, IReadOnlyDictionary<string, string> bases)
    {
        if (bases.Count == 0)
        {
            return [];
        }

        var now = Digests(baseline, bases.Keys.ToHashSet(StringComparer.Ordinal));
        return [.. bases.Where(pair => !string.Equals(now[pair.Key], pair.Value, StringComparison.Ordinal)).Select(static pair => pair.Key)];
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
        var hashes = members.ToDictionary(static member => member, static _ => IncrementalHash.CreateHash(HashAlgorithmName.SHA256), StringComparer.Ordinal);
        try
        {
            foreach (var node in baseline.Nodes)
            {
                if (Member(node.Place) is { } member && hashes.TryGetValue(member, out var hash))
                {
                    Add(hash, baseline, node);
                }
            }

            return hashes.ToImmutableDictionary(static pair => pair.Key, static pair => Convert.ToBase64String(pair.Value.GetHashAndReset(), 0, 6)[..Length], StringComparer.Ordinal);
        }
        finally
        {
            foreach (var hash in hashes.Values)
            {
                hash.Dispose();
            }
        }
    }

    private static void Add(IncrementalHash hash, ModelGraph baseline, GraphNode node)
    {
        Add(hash, node.Place + "|" + node.Type.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|");
        foreach (var part in node.Parts)
        {
            Add(hash, baseline, part);
        }
    }

    private static void Add(IncrementalHash hash, ModelGraph baseline, in SnapshotAtom part)
    {
        switch (part.Kind)
        {
            case AtomKind.Text:
                Add(hash, "t" + part.Text!.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + part.Text);
                break;
            case AtomKind.Node:
                Add(hash, "r" + (baseline.Of(part.Node)?.Place ?? string.Empty) + ";");
                break;
            case AtomKind.Group:
                Add(hash, "(");
                foreach (var item in part.Group!)
                {
                    Add(hash, baseline, item);
                }

                Add(hash, ")");
                break;
            default:
                Add(hash, part.Kind == AtomKind.Null ? "n" : "k");
                break;
        }
    }

    private static void Add(IncrementalHash hash, string text) => hash.AppendData(Encoding.UTF8.GetBytes(text));
}
