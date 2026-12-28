using System.Collections.Immutable;
using System.Globalization;

namespace Aioros.Pages;

/// <summary>
/// The view-model graph of a page's models at one moment: every object reachable from them that the generated types can
/// hold, each once, at its place (the path of parts by which a walk in order first reaches it), with the parts read from
/// it then. A shared object or a cycle is one object reached again by reference.
/// </summary>
public sealed class ModelGraph
{
    /// <summary>The most objects a graph holds; a walk past it is not complete.</summary>
    public const int MaxObjects = 250_000;

    /// <summary>The longest place a graph holds, in characters; a walk deeper is not complete.</summary>
    public const int MaxPlace = 2_048;

    private readonly Dictionary<object, GraphNode> _byInstance = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<string, GraphNode> _byPlace = new(StringComparer.Ordinal);
    private readonly List<GraphNode> _nodes = [];
    private HashSet<object>? _shared;
    private HashSet<object>? _owned;

    private ModelGraph()
    {
    }

    /// <summary>Why the walk stopped before it reached every object, or nothing when it is complete.</summary>
    public string? Problem { get; private set; }

    /// <summary>The number of objects the graph holds.</summary>
    public int Count => _nodes.Count;

    internal PageSnapshot? Page { get; private init; }

    internal IReadOnlyList<GraphNode> Nodes => _nodes;

    /// <summary>Walks the graph of <paramref name="models"/>, those of the slots <paramref name="slots"/> accepts, or all of them.</summary>
    /// <param name="page">The page's graph.</param>
    /// <param name="models">The page's models, its layouts' first.</param>
    /// <param name="slots">Which slots to walk, or nothing for all.</param>
    /// <returns>The graph.</returns>
    public static ModelGraph Capture(PageSnapshot page, ImmutableArray<object?> models, Func<int, bool>? slots = null)
    {
        ArgumentNullException.ThrowIfNull(page);
        var graph = new ModelGraph { Page = page };
        if (models.IsDefault)
        {
            return graph;
        }

        var pending = new Stack<(object Instance, int Type, string Place)>();
        for (var slot = Math.Min(models.Length, page.Roots.Length) - 1; slot >= 0; slot--)
        {
            if ((slots is null || slots(slot)) && models[slot] is { } model && page.Roots[slot] is { } root && root(model) is var type and >= 0)
            {
                pending.Push((model, type, slot.ToString(CultureInfo.InvariantCulture)));
            }
        }

        graph.Walk(page, pending);
        return graph;
    }

    /// <summary>This graph with the objects of the slots <paramref name="slots"/> accepts taken from <paramref name="other"/> instead.</summary>
    /// <param name="other">The graph to take them from.</param>
    /// <param name="slots">The slots to take.</param>
    /// <returns>The graph.</returns>
    public ModelGraph With(ModelGraph other, Func<int, bool> slots)
    {
        ArgumentNullException.ThrowIfNull(other);
        ArgumentNullException.ThrowIfNull(slots);
        var graph = new ModelGraph { Problem = Problem ?? other.Problem, Page = Page ?? other.Page };
        foreach (var node in _nodes.Where(node => !slots(node.Slot)).Concat(other._nodes.Where(node => slots(node.Slot))).Where(node => graph._byInstance.TryAdd(node.Instance, node)))
        {
            graph._nodes.Add(node);
            graph._byPlace[node.Place] = node;
        }

        return graph;
    }

    /// <summary>
    /// This graph with each object a restore copied (<see cref="SnapshotRestore.Copies"/>) standing in for the object it
    /// copies, so what the post changes is measured against what the loaders built and the copy is named where they put it.
    /// </summary>
    /// <param name="restore">The restore that wrote into the models.</param>
    /// <returns>The graph, or this one when nothing was copied.</returns>
    public ModelGraph Rebased(SnapshotRestore restore)
    {
        ArgumentNullException.ThrowIfNull(restore);
        if (!restore.Copies)
        {
            return this;
        }

        var graph = new ModelGraph { Problem = Problem, Page = Page };
        foreach (var node in _nodes)
        {
            var rebased = new GraphNode(restore.Target(node.Instance), node.Type, node.Place, [.. node.Parts.Select(atom => Rebased(atom, restore))]);
            graph._nodes.Add(rebased);
            graph._byInstance[rebased.Instance] = rebased;
            graph._byPlace[rebased.Place] = rebased;
        }

        return graph;
    }

    private static SnapshotAtom Rebased(SnapshotAtom atom, SnapshotRestore restore) => atom.Kind switch
    {
        AtomKind.Node when atom.Node is { } node => atom with { Node = restore.Target(node) },
        AtomKind.Group => atom with { Group = [.. atom.Group!.Select(part => Rebased(part, restore))] },
        _ => atom,
    };

    private void Walk(PageSnapshot page, Stack<(object Instance, int Type, string Place)> pending)
    {
        var parts = new SnapshotParts();
        var found = new List<(object Instance, int Type, string Place)>();
        while (pending.TryPop(out var next))
        {
            if (_byInstance.ContainsKey(next.Instance))
            {
                continue;
            }

            if (_nodes.Count >= MaxObjects || next.Place.Length > MaxPlace)
            {
                Problem = _nodes.Count >= MaxObjects ? $"it holds more than {MaxObjects} objects" : $"an object lies deeper than a place of {MaxPlace} characters";
                return;
            }

            if (Read(page, next, parts) is not { } read)
            {
                return;
            }

            var node = new GraphNode(next.Instance, next.Type, next.Place, read);
            _nodes.Add(node);
            _byInstance[next.Instance] = node;
            _byPlace[next.Place] = node;
            found.Clear();
            Children(read, next.Place, found, given: true);
            Children(read, next.Place, found, given: false);
            for (var index = found.Count - 1; index >= 0; index--)
            {
                pending.Push(found[index]);
            }
        }
    }

    /// <summary>
    /// What this graph, built by a post's loaders, holds under the root members (<c>slot.field</c>) a snapshot names, against
    /// what the graph it was taken against held there (<see cref="SnapshotDelta.Bases"/>): the members whose data changed,
    /// those of them whose objects moved, and where each object the snapshot names is now.
    /// </summary>
    /// <param name="baseline">The snapshot's digests.</param>
    /// <returns>The drift.</returns>
    public SnapshotDrift Drifted(SnapshotBaseline baseline)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        return SnapshotPairs.Drifted(this, baseline);
    }

    internal GraphNode? At(string place) => _byPlace.GetValueOrDefault(place);

    internal GraphNode? Of(object? instance) => instance is null ? null : _byInstance.GetValueOrDefault(instance);

    internal static string Place(string owner, int index) => owner + "." + index.ToString(CultureInfo.InvariantCulture);

    private SnapshotAtom[]? Read(PageSnapshot page, (object Instance, int Type, string Place) next, SnapshotParts parts)
    {
        if ((uint)next.Type >= (uint)page.Types.Length)
        {
            Problem = $"a type index {next.Type} is not one of the page's";
            return null;
        }

        var type = page.Types[next.Type];
        SnapshotAtom[] read;
        try
        {
            type.Read(next.Instance, parts);
            read = parts.Take();
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            parts.Take();
            Problem = $"reading {type.Name} at {next.Place} threw {error.GetType().Name}";
            return null;
        }

        if (type.Kind == SnapshotKind.Members && !page.Forgotten.IsEmpty)
        {
            for (var index = 0; index < read.Length; index++)
            {
                if (page.Forgotten.Contains(PageSnapshot.Key(next.Type, index)))
                {
                    read[index] = SnapshotAtom.Kept;
                }
            }
        }

        return read;
    }

    private void Children(SnapshotAtom[] parts, string place, List<(object Instance, int Type, string Place)> found, bool given)
    {
        for (var index = 0; index < parts.Length; index++)
        {
            var part = parts[index];
            if (part.Kind == AtomKind.Node && part.Given == given && !_byInstance.ContainsKey(part.Node!))
            {
                found.Add((part.Node!, part.Type, Place(place, index)));
            }
            else if (part.Kind == AtomKind.Group)
            {
                Children(part.Group!, Place(place, index), found, given);
            }
        }
    }

    /// <summary>
    /// Whether the object is reachable from one a model was given (<see cref="SnapshotParts.Given"/>), by any path: it may
    /// be another request's, so a snapshot never carries it and a restore never writes into it. The models themselves are
    /// the request's, whatever holds them.
    /// </summary>
    internal bool Shared(object instance) => (_shared ??= Given()).Contains(instance);

    /// <summary>
    /// Whether the object was created for the models this graph was walked from: a model itself, or an object reached from
    /// one only through fields whose type's own code creates every value it puts there (<see cref="SnapshotType.Owns"/>),
    /// and reachable from no object a model was given.
    /// </summary>
    internal bool Owned(object instance) => !Shared(instance) && (_owned ??= Created()).Contains(instance);

    private HashSet<object> Given()
    {
        var given = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<GraphNode>();
        void Visit(SnapshotAtom part, bool all)
        {
            if (part.Kind == AtomKind.Group)
            {
                foreach (var inner in part.Group!)
                {
                    Visit(inner, all);
                }
            }
            else if (part.Kind == AtomKind.Node && (all || part.Given) && Of(part.Node) is { } node && node.Place.Contains('.', StringComparison.Ordinal) && given.Add(node.Instance))
            {
                pending.Push(node);
            }
        }

        foreach (var part in _nodes.SelectMany(static node => node.Parts))
        {
            Visit(part, all: false);
        }

        while (pending.TryPop(out var node))
        {
            foreach (var part in node.Parts)
            {
                Visit(part, all: true);
            }
        }

        return given;
    }

    private HashSet<object> Created()
    {
        var owned = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var filled = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<GraphNode>(_nodes.Where(static node => !node.Place.Contains('.', StringComparison.Ordinal)));
        foreach (var root in pending)
        {
            owned.Add(root.Instance);
        }

        while (pending.TryPop(out var node))
        {
            for (var index = 0; index < node.Parts.Length; index++)
            {
                Own(node, index, owned, filled, pending);
            }
        }

        return owned;
    }

    private void Own(GraphNode node, int index, HashSet<object> owned, HashSet<object> filled, Stack<GraphNode> pending)
    {
        if (Proof(node, index, filled) is not (var proof and > 0) || node.Parts[index] is not { Kind: AtomKind.Node, Given: false, Node: { } child })
        {
            return;
        }

        var made = owned.Add(child);
        var items = proof > 1 && filled.Add(child);
        if ((made || items) && Of(child) is { } next)
        {
            pending.Push(next);
        }
    }

    private int Proof(GraphNode node, int index, HashSet<object> filled)
    {
        var type = Page!.Types[node.Type];
        return type.Kind != SnapshotKind.Members ? (filled.Contains(node.Instance) ? 1 : 0) : index < type.Owns.Length ? type.Owns[index] : 0;
    }
}

internal sealed class GraphNode(object instance, int type, string place, SnapshotAtom[] parts)
{
    public object Instance { get; } = instance;

    public int Type { get; } = type;

    public string Place { get; } = place;

    public SnapshotAtom[] Parts { get; } = parts;

    public int Slot { get; } = int.Parse(place.AsSpan(0, place.IndexOf('.') is var dot and >= 0 ? dot : place.Length), NumberStyles.None, CultureInfo.InvariantCulture);
}
