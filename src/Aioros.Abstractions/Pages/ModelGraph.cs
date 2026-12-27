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
            Children(read, next.Place, found);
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

    private void Children(SnapshotAtom[] parts, string place, List<(object Instance, int Type, string Place)> found)
    {
        for (var index = 0; index < parts.Length; index++)
        {
            var part = parts[index];
            if (part.Kind == AtomKind.Node && !_byInstance.ContainsKey(part.Node!))
            {
                found.Add((part.Node!, part.Type, Place(place, index)));
            }
            else if (part.Kind == AtomKind.Group)
            {
                Children(part.Group!, Place(place, index), found);
            }
        }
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
