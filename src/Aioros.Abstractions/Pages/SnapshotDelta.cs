using System.Buffers;
using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;

namespace Aioros.Pages;

/// <summary>
/// What a page's view-model graph holds that differs from a graph built anew, as entries by place: for an object built
/// anew too (the same instance, or one the restore finds at another place), the parts that changed; for an object
/// created since, its type and all its parts. An object at its place with nothing changed is left out, and so is every
/// object reachable from one a model was given, which is named only by its place.
/// </summary>
public sealed class SnapshotDelta
{
    private const int SameMode = int.MinValue;

    private readonly PageSnapshot _page;
    private readonly ModelGraph _current;
    private readonly List<DeltaEntry> _entries = [];
    private readonly HashSet<string> _dropped = new(StringComparer.Ordinal);

    private SnapshotDelta(PageSnapshot page, ModelGraph current)
    {
        _page = page;
        _current = current;
    }

    /// <summary>Whether nothing differs.</summary>
    public bool IsEmpty => _entries.Count == 0;

    /// <summary>The members left out for their size, as root places (<c>slot.field</c>).</summary>
    public IReadOnlyCollection<string> Dropped => _dropped;

    /// <summary>Compares <paramref name="current"/> with <paramref name="baseline"/>, the graph the page's loaders built.</summary>
    /// <param name="page">The page's graph.</param>
    /// <param name="baseline">The graph built anew.</param>
    /// <param name="current">The graph as the post left it.</param>
    /// <returns>What differs.</returns>
    public static SnapshotDelta Between(PageSnapshot page, ModelGraph baseline, ModelGraph current)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(current);
        var delta = new SnapshotDelta(page, current);
        foreach (var node in current.Nodes)
        {
            if (current.Shared(node.Instance))
            {
                continue;
            }

            if (baseline.Of(node.Instance) is { } built && built.Type == node.Type)
            {
                delta.Paired(node, built);
            }
            else
            {
                var at = baseline.At(node.Place);
                var type = page.Types[node.Type];
                var adopts = type.Kind != SnapshotKind.Built && at is not null && at.Type == node.Type && current.Of(at.Instance) is null && !(type.Fixed && at.Parts.Length != node.Parts.Length);
                delta._entries.Add(new DeltaEntry(node.Place, adopts ? -node.Type - 1 : node.Type, null, node.Parts, null));
            }
        }

        return delta;
    }

    /// <summary>The root member (<c>slot.field</c>) whose entries take the most room, or nothing when no member can be left out.</summary>
    /// <returns>The member's place.</returns>
    public string? Largest()
    {
        var sizes = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var entry in _entries)
        {
            if (Member(entry.Place) is { } member)
            {
                sizes[member] = sizes.GetValueOrDefault(member) + Size(entry);
            }
            else if (entry.Changed is { } changed)
            {
                foreach (var (index, atom) in changed)
                {
                    var part = ModelGraph.Place(entry.Place, index);
                    sizes[part] = sizes.GetValueOrDefault(part) + Size(atom) + 4;
                }
            }
        }

        return sizes.Count == 0 ? null : sizes.MaxBy(static size => size.Value).Key;
    }

    /// <summary>Leaves out a root member (<c>slot.field</c>) and everything the graph reaches first through it; references to it are kept as the next post's models hold them.</summary>
    /// <param name="member">The member's place.</param>
    public void Drop(string member)
    {
        ArgumentNullException.ThrowIfNull(member);
        _dropped.Add(member);
        _entries.RemoveAll(entry => entry.Place == member || entry.Place.StartsWith(member + ".", StringComparison.Ordinal));
        var dot = member.IndexOf('.', StringComparison.Ordinal);
        var root = member[..dot];
        var field = int.Parse(member.AsSpan(dot + 1), NumberStyles.None, CultureInfo.InvariantCulture);
        if (_entries.Find(entry => entry.Place == root) is { } owner)
        {
            owner.Changed?.Remove(field);
            if (owner.All is { } all && field < all.Length)
            {
                all[field] = SnapshotAtom.Kept;
            }
        }

        _entries.RemoveAll(entry => entry.Place == root && entry.Changed is { Count: 0 } && entry.Moved is null);
    }

    /// <summary>The name of a member by its place, its model's type and its fields' names (<c>Shell.Menu</c>).</summary>
    /// <param name="member">The member's place.</param>
    /// <returns>The member's name.</returns>
    public string Name(string member)
    {
        ArgumentNullException.ThrowIfNull(member);
        var parts = member.Split('.');
        var node = _current.At(parts[0]);
        if (node is null)
        {
            return member;
        }

        var type = _page.Types[node.Type];
        var field = parts.Length > 1 && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index < type.Fields.Length ? "." + type.Fields[index] : string.Empty;
        return type.Name + field;
    }

    /// <summary>
    /// What <paramref name="baseline"/>, the graph the post's loaders built, holds under each root member the entries name,
    /// and the identity of each object the entries name there, so the next post finds those objects where its loaders built
    /// them, and restores nothing under a member whose objects moved since (<see cref="ModelGraph.Drifted"/>).
    /// </summary>
    /// <param name="baseline">The graph the delta was taken against.</param>
    /// <returns>The digests.</returns>
    public SnapshotBaseline Bases(ModelGraph baseline)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        var members = SnapshotBases.Of(baseline, Touched().Where(member => !LeftOut(member)));
        var anchors = Anchors().Where(anchor => Member(anchor.Place) is { } member && members.ContainsKey(member)).ToList();
        var built = Named(baseline, members);
        var created = anchors.Exists(static anchor => anchor.Created) ? Named(_current, members) : [];
        var objects = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (place, made) in anchors)
        {
            if ((made ? created : built).TryGetValue(place, out var identity))
            {
                objects.TryAdd(place, identity);
            }
        }

        return new SnapshotBaseline(members, objects);
    }

    /// <summary>Writes the entries as a JSON array into <paramref name="writer"/>.</summary>
    /// <param name="writer">The writer.</param>
    public void Write(Utf8JsonWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStartArray();
        foreach (var entry in _entries)
        {
            writer.WriteStartArray();
            writer.WriteStringValue(entry.Place);
            if (entry.Mode == SameMode)
            {
                writer.WriteStringValue(entry.Moved is null ? string.Empty : "=" + entry.Moved);
            }
            else
            {
                writer.WriteNumberValue(entry.Mode);
            }

            if (entry.Changed is { } changed)
            {
                writer.WriteStartObject();
                foreach (var (index, atom) in changed.OrderBy(static part => part.Key))
                {
                    writer.WritePropertyName(index.ToString(CultureInfo.InvariantCulture));
                    Atom(writer, atom, ModelGraph.Place(entry.Place, index));
                }

                writer.WriteEndObject();
            }
            else if (entry.All is { } all)
            {
                Atoms(writer, all, entry.Place);
            }

            writer.WriteEndArray();
        }

        writer.WriteEndArray();
    }

    /// <summary>The entries as JSON.</summary>
    /// <returns>The JSON text.</returns>
    public string Json()
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            Write(writer);
        }

        return System.Text.Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static string? Member(string place) => SnapshotBases.Member(place);

    private IEnumerable<string> Touched()
    {
        foreach (var entry in _entries)
        {
            foreach (var place in Places(entry))
            {
                if (Member(place) is { } member)
                {
                    yield return member;
                }
            }
        }
    }

    private static Dictionary<string, string> Named(ModelGraph graph, ImmutableDictionary<string, string> members) =>
        SnapshotBases.Identities(graph, graph.Nodes.Where(node => Member(node.Place) is { } member && members.ContainsKey(member)), new Dictionary<GraphNode, string>(ReferenceEqualityComparer.Instance));

    private IEnumerable<(string Place, bool Created)> Anchors()
    {
        var placed = _entries.Select(static entry => entry.Place).ToHashSet(StringComparer.Ordinal);
        foreach (var entry in _entries)
        {
            yield return (entry.Moved ?? entry.Place, entry.Mode != SameMode && entry.Mode >= 0);
            foreach (var place in (entry.All ?? []).Concat(entry.Changed?.Values ?? Enumerable.Empty<SnapshotAtom>()).SelectMany(Referenced).Where(place => !placed.Contains(place)))
            {
                yield return (place, false);
            }
        }
    }

    private IEnumerable<string> Places(DeltaEntry entry)
    {
        yield return entry.Place;
        if (entry.Moved is { } moved)
        {
            yield return moved;
        }

        foreach (var atom in (entry.All ?? []).Concat(entry.Changed?.Values ?? Enumerable.Empty<SnapshotAtom>()))
        {
            foreach (var place in Referenced(atom))
            {
                yield return place;
            }
        }
    }

    private IEnumerable<string> Referenced(SnapshotAtom atom)
    {
        if (atom is { Kind: AtomKind.Node, Given: false } && _current.Of(atom.Node) is { } node)
        {
            yield return node.Place;
        }
        else if (atom.Kind == AtomKind.Group)
        {
            foreach (var place in atom.Group!.SelectMany(Referenced))
            {
                yield return place;
            }
        }
    }

    private static int Size(DeltaEntry entry) =>
        entry.Place.Length + 8 + (entry.Changed?.Sum(static part => Size(part.Value) + 4) ?? 0) + (entry.All?.Sum(static atom => Size(atom) + 1) ?? 0);

    private static int Size(SnapshotAtom atom) => atom.Kind switch
    {
        AtomKind.Text => atom.Text!.Length + 2,
        AtomKind.Group => atom.Group!.Sum(static part => Size(part) + 1) + 2,
        _ => 5,
    };

    private void Paired(GraphNode node, GraphNode built)
    {
        var moved = built.Place == node.Place ? null : built.Place;
        if (_page.Types[node.Type].Kind == SnapshotKind.Members)
        {
            var changed = Enumerable.Range(0, node.Parts.Length).Where(index => index >= built.Parts.Length || !SnapshotAtom.Same(node.Parts[index], built.Parts[index])).ToDictionary(static index => index, index => node.Parts[index]);
            if (moved is not null || changed.Count > 0)
            {
                _entries.Add(new DeltaEntry(node.Place, SameMode, moved, null, changed));
            }

            return;
        }

        var same = node.Parts.Length == built.Parts.Length && node.Parts.Select((part, index) => SnapshotAtom.Same(part, built.Parts[index])).All(static same => same);
        if (moved is not null || !same)
        {
            _entries.Add(new DeltaEntry(node.Place, SameMode, moved, same ? null : node.Parts, null));
        }
    }

    private void Atoms(Utf8JsonWriter writer, SnapshotAtom[] atoms, string place)
    {
        writer.WriteStartArray();
        for (var index = 0; index < atoms.Length; index++)
        {
            Atom(writer, atoms[index], ModelGraph.Place(place, index));
        }

        writer.WriteEndArray();
    }

    private void Atom(Utf8JsonWriter writer, in SnapshotAtom atom, string position)
    {
        switch (atom.Kind)
        {
            case AtomKind.Text:
                writer.WriteStringValue(atom.Text);
                break;
            case AtomKind.Null:
                writer.WriteNullValue();
                break;
            case AtomKind.Group:
                Atoms(writer, atom.Group!, position);
                break;
            case AtomKind.Node when !atom.Given && _current.Of(atom.Node) is { } node && !LeftOut(node.Place):
                Reference(writer, node.Place, position);
                break;
            default:
                writer.WriteBooleanValue(false);
                break;
        }
    }

    private static void Reference(Utf8JsonWriter writer, string place, string position)
    {
        if (place == position)
        {
            writer.WriteBooleanValue(true);
            return;
        }

        writer.WriteStartObject();
        writer.WriteString("r", place);
        writer.WriteEndObject();
    }

    private bool LeftOut(string place) =>
        _dropped.Count > 0 && _dropped.Any(member => place == member || place.StartsWith(member + ".", StringComparison.Ordinal));

    private sealed record DeltaEntry(string Place, int Mode, string? Moved, SnapshotAtom[]? All, Dictionary<int, SnapshotAtom>? Changed);
}
