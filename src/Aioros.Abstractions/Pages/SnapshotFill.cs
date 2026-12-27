using System.Globalization;
using System.Text.Json;

namespace Aioros.Pages;

/// <summary>
/// The parts a snapshot holds for one object of a page's view-model graph, read in order by its type's generated filler:
/// a part the snapshot does not hold (one that did not change, or one the graph keeps) reads as absent and leaves the
/// object's own value. Objects come back as the instances the restore chose for them, so shared objects and cycles stay
/// one object.
/// </summary>
public sealed class SnapshotFill
{
    private readonly SnapshotRestore _restore;
    private readonly Stack<(JsonElement Parts, int Next, string Place)> _outer = [];
    private JsonElement _parts;
    private int _next;
    private string _place;
    private string _last;

    internal SnapshotFill(SnapshotRestore restore, JsonElement parts, string place)
    {
        _restore = restore;
        _parts = parts;
        _place = place;
        _last = place;
    }

    /// <summary>The number of parts at the current level: an array's or a collection's items, a group's members.</summary>
    public int Count => _parts.ValueKind == JsonValueKind.Array ? _parts.GetArrayLength() : 0;

    internal bool Quiet { get; set; }

    /// <summary>Reads the next part as a value's text.</summary>
    /// <param name="text">The text, <see langword="null"/> for a null value.</param>
    /// <returns>Whether the snapshot holds the part.</returns>
    public bool Text(out string? text)
    {
        text = null;
        if (Next(out var part) is not { } value)
        {
            return false;
        }

        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                text = value.GetString();
                return true;
            case JsonValueKind.Null:
                return true;
            case JsonValueKind.False:
                return false;
            default:
                _restore.Refuse($"the part at {part} is not a value");
                return false;
        }
    }

    /// <summary>Reads the next part as an object of the graph.</summary>
    /// <param name="node">The instance the restore chose, <see langword="null"/> for a null reference.</param>
    /// <returns>Whether the snapshot holds the part.</returns>
    public bool Node(out object? node)
    {
        node = null;
        if (Next(out var part) is not { } value)
        {
            return false;
        }

        switch (value.ValueKind)
        {
            case JsonValueKind.Null:
                return true;
            case JsonValueKind.False:
                return false;
            case JsonValueKind.True:
                node = _restore.Resolve(part);
                return node is not null;
            case JsonValueKind.Object when value.TryGetProperty("r", out var at) && at.ValueKind == JsonValueKind.String:
                node = _restore.Resolve(at.GetString()!);
                return node is not null;
            default:
                _restore.Refuse($"the part at {part} is not an object's reference");
                return false;
        }
    }

    /// <summary>Starts reading the next part as a group (a struct, a tuple, an entry), read until <see cref="Close"/>.</summary>
    /// <returns>The number of the group's parts; -1 when the snapshot does not hold it, -2 for a null value (nothing to close).</returns>
    public int Open()
    {
        if (Next(out var part) is not { } value || value.ValueKind == JsonValueKind.False)
        {
            return -1;
        }

        if (value.ValueKind == JsonValueKind.Null)
        {
            return -2;
        }

        if (value.ValueKind != JsonValueKind.Array || _outer.Count >= 32)
        {
            _restore.Refuse($"the part at {part} is not a group");
            return -1;
        }

        _outer.Push((_parts, _next, _place));
        _parts = value;
        _next = 0;
        _place = part;
        return value.GetArrayLength();
    }

    /// <summary>Ends the group <see cref="Open"/> started.</summary>
    public void Close()
    {
        if (_outer.TryPop(out var outer))
        {
            (_parts, _next, _place) = outer;
        }
    }

    /// <summary>Refuses the snapshot: the part read last does not parse as its field's type.</summary>
    /// <param name="why">Why, as what the part does not do (<c>does not read as int</c>).</param>
    public void Refuse(string why) => _restore.Refuse($"the part at {_last} {why}");

    /// <summary>
    /// Writes a member read from the snapshot: into its storage now, or through its setter after the rest of the graph when
    /// the member's change hooks build what the snapshot does not hold (<see cref="PageSnapshot.Replays"/>).
    /// </summary>
    /// <param name="type">The index of the field's type.</param>
    /// <param name="field">The field's index.</param>
    /// <param name="quiet">Writes the field's storage.</param>
    /// <param name="replay">Writes the member through its setter.</param>
    public void Assign(int type, int field, Action quiet, Action replay)
    {
        ArgumentNullException.ThrowIfNull(quiet);
        ArgumentNullException.ThrowIfNull(replay);
        if (!_restore.Replays(type, field))
        {
            quiet();
        }
        else if (!Quiet)
        {
            _restore.Later(replay);
        }
    }

    /// <summary>Refills a collection with <paramref name="items"/>: cleared and added to, as a list, a set, a stack or a queue is.</summary>
    /// <typeparam name="T">The items' type.</typeparam>
    /// <param name="target">The collection.</param>
    /// <param name="items">The items, in order.</param>
    public static void Refill<T>(ICollection<T> target, IReadOnlyList<T> items)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(items);
        if (target.Count == items.Count && target.SequenceEqual(items))
        {
            return;
        }

        target.Clear();
        foreach (var item in items)
        {
            target.Add(item);
        }
    }

    /// <summary>
    /// Brings a list that raises its changes (an <c>ObservableCollection&lt;T&gt;</c>) to <paramref name="items"/> through its
    /// own methods, replacing, adding and removing only the items that differ, so the handlers the model attached to it see
    /// the changes the desktop's code made.
    /// </summary>
    /// <typeparam name="T">The items' type.</typeparam>
    /// <param name="target">The list.</param>
    /// <param name="items">The items, in order.</param>
    public void Edit<T>(IList<T> target, IReadOnlyList<T> items)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(items);
        var comparer = EqualityComparer<T>.Default;
        var shared = Math.Min(target.Count, items.Count);
        for (var index = 0; index < shared; index++)
        {
            if (!comparer.Equals(target[index], items[index]))
            {
                target[index] = items[index];
                _restore.Raised();
            }
        }

        while (target.Count > items.Count)
        {
            target.RemoveAt(target.Count - 1);
            _restore.Raised();
        }

        for (var index = target.Count; index < items.Count; index++)
        {
            target.Add(items[index]);
            _restore.Raised();
        }
    }

    /// <summary>Writes <paramref name="items"/> into an array of the same length.</summary>
    /// <typeparam name="T">The items' type.</typeparam>
    /// <param name="target">The array.</param>
    /// <param name="items">The items.</param>
    public void Copy<T>(T[] target, IReadOnlyList<T> items)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(items);
        if (target.Length != items.Count)
        {
            _restore.Refuse($"an array of {target.Length} items at {_place} was written with {items.Count}");
            return;
        }

        for (var index = 0; index < target.Length; index++)
        {
            target[index] = items[index];
        }
    }

    private JsonElement? Next(out string part)
    {
        var index = _next++;
        part = ModelGraph.Place(_place, index);
        _last = part;
        if (_parts.ValueKind == JsonValueKind.Array)
        {
            return index < _parts.GetArrayLength() ? _parts[index] : null;
        }

        return _parts.ValueKind == JsonValueKind.Object && _parts.TryGetProperty(index.ToString(CultureInfo.InvariantCulture), out var found) ? found : null;
    }
}
