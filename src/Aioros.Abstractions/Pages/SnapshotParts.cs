namespace Aioros.Pages;

internal enum AtomKind : byte
{
    Keep,
    Null,
    Text,
    Node,
    Group,
}

internal readonly record struct SnapshotAtom(AtomKind Kind, string? Text = null, object? Node = null, int Type = -1, SnapshotAtom[]? Group = null, bool Given = false)
{
    public static SnapshotAtom Kept { get; } = new(AtomKind.Keep);

    public static bool Same(in SnapshotAtom left, in SnapshotAtom right)
    {
        if (left.Kind != right.Kind)
        {
            return false;
        }

        switch (left.Kind)
        {
            case AtomKind.Text:
                return string.Equals(left.Text, right.Text, StringComparison.Ordinal);
            case AtomKind.Node:
                return ReferenceEquals(left.Node, right.Node);
            case AtomKind.Group:
                if (left.Group!.Length != right.Group!.Length)
                {
                    return false;
                }

                for (var index = 0; index < left.Group.Length; index++)
                {
                    if (!Same(left.Group[index], right.Group[index]))
                    {
                        return false;
                    }
                }

                return true;
            default:
                return true;
        }
    }
}

/// <summary>
/// The parts of one object of a page's view-model graph, as its type's generated reader writes them in order: a value
/// as its invariant text, an object of the graph (an app's object, a collection) by reference, a value of several parts
/// (a struct, a tuple, a dictionary's entry) as a group, and a part the graph does not hold as kept.
/// </summary>
public sealed class SnapshotParts
{
    private readonly List<SnapshotAtom> _parts = [];
    private readonly Stack<List<SnapshotAtom>> _groups = [];
    private List<SnapshotAtom> _current;

    internal SnapshotParts() => _current = _parts;

    /// <summary>Writes a value's invariant text, or <see langword="null"/> for a null value.</summary>
    /// <param name="text">The text.</param>
    public void Text(string? text) => _current.Add(text is null ? new SnapshotAtom(AtomKind.Null) : new SnapshotAtom(AtomKind.Text, text));

    /// <summary>Writes an object of the graph by reference: <paramref name="type"/> gives the index of its runtime type among the graph's, -1 for one the graph cannot hold, which is kept.</summary>
    /// <param name="value">The object, or nothing.</param>
    /// <param name="type">The index of an object's runtime type.</param>
    public void Node(object? value, Func<object, int> type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (value is null)
        {
            _current.Add(new SnapshotAtom(AtomKind.Null));
            return;
        }

        var index = type(value);
        _current.Add(index < 0 ? SnapshotAtom.Kept : new SnapshotAtom(AtomKind.Node, Node: value, Type: index));
    }

    /// <summary>
    /// Writes an object the model was given (a service the container hands its constructor, an object a static member
    /// holds) by reference: the graph walks it so the model's own members can name the objects it holds by their places,
    /// but nothing reachable from it is ever carried in a snapshot or written by a restore, since another request may hold it.
    /// </summary>
    /// <param name="value">The object, or nothing.</param>
    /// <param name="type">The index of an object's runtime type.</param>
    public void Given(object? value, Func<object, int> type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var index = value is null ? -1 : type(value);
        _current.Add(index < 0 ? SnapshotAtom.Kept : new SnapshotAtom(AtomKind.Node, Node: value, Type: index, Given: true));
    }

    /// <summary>Writes a part the graph does not hold, which a restore leaves as the model has it.</summary>
    public void Keep() => _current.Add(SnapshotAtom.Kept);

    /// <summary>Starts a group of parts, written until <see cref="Close"/>.</summary>
    public void Open()
    {
        _groups.Push(_current);
        _current = [];
    }

    /// <summary>Ends the group <see cref="Open"/> started.</summary>
    public void Close()
    {
        var group = _current;
        _current = _groups.Pop();
        _current.Add(new SnapshotAtom(AtomKind.Group, Group: [.. group]));
    }

    internal SnapshotAtom[] Take()
    {
        var taken = _parts.ToArray();
        _parts.Clear();
        _groups.Clear();
        _current = _parts;
        return taken;
    }
}
