using System.Collections.Immutable;
using System.Text.Json;

namespace Aioros.Pages;

/// <summary>
/// Finds, in the graph a post's loaders built, the objects a snapshot names by their places in the graph it was taken
/// against. Under a member whose data did not change, every object is where it was. Under one whose data changed, an
/// object is found by its identity (<see cref="SnapshotBases.Identity"/>): at its place when the object there is it, or
/// at the one other place under the member that holds it, as a keyed list reconciles its items (React's keys, Entity
/// Framework's identity resolution). An object found nowhere stays at its place when the member kept its shape, the values
/// it was loaded with having changed (a clock, a seed, a saved edit), and is lost when the member's objects moved.
/// </summary>
internal static class SnapshotPairs
{
    public static SnapshotDrift Drifted(ModelGraph now, SnapshotBaseline baseline)
    {
        var (reshaped, changed) = SnapshotBases.Drifted(now, baseline.Members);
        if (changed.IsEmpty || now.Page is null)
        {
            return new SnapshotDrift(reshaped, changed);
        }

        var anchors = baseline.Objects.Where(pair => SnapshotBases.Member(pair.Key) is { } member && changed.Contains(member))
            .GroupBy(static pair => SnapshotBases.Member(pair.Key)!, StringComparer.Ordinal).ToDictionary(static group => group.Key, static group => group.ToList(), StringComparer.Ordinal);
        var nodes = now.Nodes.Where(node => SnapshotBases.Member(node.Place) is { } member && anchors.ContainsKey(member))
            .GroupBy(static node => SnapshotBases.Member(node.Place)!, StringComparer.Ordinal).ToDictionary(static group => group.Key, static group => group.ToList(), StringComparer.Ordinal);
        var paired = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
        var lost = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
        foreach (var (member, wanted) in anchors)
        {
            Pair(now, wanted, nodes.GetValueOrDefault(member) ?? [], reshaped.Contains(member), paired, lost);
        }

        return new SnapshotDrift(reshaped, changed) { Paired = paired.ToImmutable(), Lost = lost.ToImmutable() };
    }

    private static void Pair(ModelGraph now, List<KeyValuePair<string, string>> wanted, List<GraphNode> nodes, bool reshaped,
        ImmutableDictionary<string, string>.Builder paired, ImmutableHashSet<string>.Builder lost)
    {
        var known = new Dictionary<GraphNode, string>(ReferenceEqualityComparer.Instance);
        var identities = nodes.ToDictionary(static node => node.Place, node => SnapshotBases.Identity(now, node, known), StringComparer.Ordinal);
        var claimed = new HashSet<string>(StringComparer.Ordinal);
        var pending = new List<KeyValuePair<string, string>>();
        foreach (var anchor in wanted)
        {
            if (identities.TryGetValue(anchor.Key, out var identity) && identity == anchor.Value)
            {
                claimed.Add(anchor.Key);
                paired[anchor.Key] = anchor.Key;
            }
            else
            {
                pending.Add(anchor);
            }
        }

        var byIdentity = identities.Where(pair => !claimed.Contains(pair.Key)).ToLookup(static pair => pair.Value, static pair => pair.Key, StringComparer.Ordinal);
        var unpaired = new List<string>();
        foreach (var (place, identity) in pending)
        {
            var found = byIdentity[identity].Where(candidate => !claimed.Contains(candidate)).Take(2).ToList();
            if (found.Count == 1)
            {
                claimed.Add(found[0]);
                paired[place] = found[0];
            }
            else
            {
                unpaired.Add(place);
            }
        }

        foreach (var place in unpaired)
        {
            if (!reshaped && now.At(place) is not null && claimed.Add(place))
            {
                paired[place] = place;
                continue;
            }

            lost.Add(place);
        }
    }
}

/// <summary>What a snapshot records of the graph it was taken against (<see cref="SnapshotDelta.Bases"/>).</summary>
/// <param name="Members">A digest of what the loaders built under each root member (<c>slot.field</c>) the entries name: its shape, then everything.</param>
/// <param name="Objects">The identity of each object the entries name by its place under those members.</param>
public sealed record SnapshotBaseline(IReadOnlyDictionary<string, string> Members, IReadOnlyDictionary<string, string> Objects)
{
    /// <summary>Nothing recorded: every entry is restored where it names.</summary>
    public static SnapshotBaseline None { get; } = new(ImmutableDictionary<string, string>.Empty, ImmutableDictionary<string, string>.Empty);

    private const string MembersEntry = "b";

    private const string ObjectsEntry = "i";

    private const int MaxMembers = 4096;

    private const int MemberLength = 16;

    /// <summary>Reads the digests a kept state's JSON holds, or nothing when they are not well formed.</summary>
    /// <param name="root">The kept state's JSON object.</param>
    /// <returns>The digests.</returns>
    public static SnapshotBaseline? Read(JsonElement root)
    {
        var members = Digests(root, MembersEntry, MaxMembers, MemberLength, static place => SnapshotBases.Member(place) == place);
        if (members is null)
        {
            return null;
        }

        var objects = Digests(root, ObjectsEntry, SnapshotRestore.MaxEntries, SnapshotBases.IdentityLength, place => SnapshotBases.Member(place) is { } member && members.ContainsKey(member));
        return objects is null ? null : new SnapshotBaseline(members, objects);
    }

    /// <summary>Writes the digests as two properties of a kept state's JSON object.</summary>
    /// <param name="writer">The writer, inside the object.</param>
    public void Write(Utf8JsonWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        Write(writer, MembersEntry, Members);
        Write(writer, ObjectsEntry, Objects);
    }

    private static void Write(Utf8JsonWriter writer, string name, IReadOnlyDictionary<string, string> digests)
    {
        if (digests.Count == 0)
        {
            return;
        }

        writer.WriteStartObject(name);
        foreach (var (place, digest) in digests.OrderBy(static pair => pair.Key, StringComparer.Ordinal))
        {
            writer.WriteString(place, digest);
        }

        writer.WriteEndObject();
    }

    private static Dictionary<string, string>? Digests(JsonElement root, string name, int most, int length, Func<string, bool> placed)
    {
        var digests = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!root.TryGetProperty(name, out var entry))
        {
            return digests;
        }

        if (entry.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var item in entry.EnumerateObject())
        {
            if (digests.Count >= most || !SnapshotRestore.Placed(item.Name) || !placed(item.Name) || item.Value.ValueKind != JsonValueKind.String
                || item.Value.GetString() is not { } digest || digest.Length != length || !digests.TryAdd(item.Name, digest))
            {
                return null;
            }
        }

        return digests;
    }
}

/// <summary>What changed under the root members a snapshot names since it was taken (<see cref="ModelGraph.Drifted"/>).</summary>
/// <param name="Reshaped">The members whose objects are not where they were: nothing under them is restored.</param>
/// <param name="Changed">Every member whose data changed, reshaped or not.</param>
public sealed record SnapshotDrift(ImmutableHashSet<string> Reshaped, ImmutableHashSet<string> Changed)
{
    /// <summary>Nothing changed.</summary>
    public static SnapshotDrift None { get; } = new([], []);

    /// <summary>Where the loaders now built each object the snapshot names under a member whose data changed, by its place then and now.</summary>
    public ImmutableDictionary<string, string> Paired { get; init; } = ImmutableDictionary<string, string>.Empty;

    /// <summary>The objects the snapshot names that the loaders no longer build where they can be found: what names them is left as built.</summary>
    public ImmutableHashSet<string> Lost { get; init; } = [];

    /// <summary>
    /// Where the object the snapshot names at <paramref name="place"/> is now, or nothing when it is lost: under a member
    /// whose objects moved, an object the snapshot did not find (one the post created there) is lost too.
    /// </summary>
    /// <param name="place">Its place in the graph the snapshot was taken against.</param>
    /// <returns>Its place now.</returns>
    public string? Now(string place)
    {
        ArgumentNullException.ThrowIfNull(place);
        if (Paired.TryGetValue(place, out var now))
        {
            return now;
        }

        return Lost.Contains(place) || (Reshaped.Count > 0 && SnapshotBases.Member(place) is { } member && Reshaped.Contains(member)) ? null : place;
    }
}
