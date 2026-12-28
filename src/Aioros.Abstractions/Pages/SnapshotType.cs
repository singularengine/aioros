using System.Collections.Immutable;

namespace Aioros.Pages;

/// <summary>How a type of a page's view-model graph is held in a snapshot and created again.</summary>
public enum SnapshotKind
{
    /// <summary>An object of the app's, whose parts are its instance fields, in their declared order.</summary>
    Members,

    /// <summary>A collection whose parts are its items (a dictionary's are its entries), refilled in place.</summary>
    Collection,

    /// <summary>An immutable collection, built again from its items when it is new and never written in place.</summary>
    Built,
}

/// <summary>
/// A type of a page's view-model graph, as the generator writes it for every type the graph can hold: how its parts are
/// read, how an instance is created and filled again, and, for an object, the names of its fields.
/// </summary>
public sealed class SnapshotType
{
    /// <summary>The type's full name, for logs.</summary>
    public required string Name { get; init; }

    /// <summary>How the type is held.</summary>
    public SnapshotKind Kind { get; init; }

    /// <summary>The names of an object's fields, one per part, for logs; empty for a collection.</summary>
    public ImmutableArray<string> Fields { get; init; } = [];

    /// <summary>Reads an instance's parts in order.</summary>
    public required Action<object, SnapshotParts> Read { get; init; }

    /// <summary>Creates an instance for the number of parts it will hold (an array's length), or nothing when the type cannot be created.</summary>
    public Func<int, object>? Create { get; init; }

    /// <summary>Writes the parts a snapshot holds into an instance, or nothing for a collection that cannot be refilled (a read-only wrapper of another one).</summary>
    public Action<object, SnapshotFill>? Fill { get; init; }

    /// <summary>Builds an immutable instance from all its parts.</summary>
    public Func<SnapshotFill, object?>? Build { get; init; }

    /// <summary>Whether an instance holds a fixed number of items (an array), so one of another length is never filled in its place.</summary>
    public bool Fixed { get; init; }

    /// <summary>
    /// Whether every field of the type is read-only (a record): an object of it that replaces another is never written
    /// into the instance the new model holds at its place, which may be shared (a static field's), but created anew and
    /// lent that instance's environment fields (<see cref="Lend"/>).
    /// </summary>
    public bool Immutable { get; init; }

    /// <summary>
    /// Whether the app's static members hold instances of the type: one at a model's place may be every request's, so it
    /// is never written into, nor anything it holds, but created anew and lent its environment fields (<see cref="Lend"/>).
    /// </summary>
    public bool Shared { get; init; }

    /// <summary>
    /// For an object, what the type's own code proves of each field's value, by field: 1 when every value its code puts in
    /// the field is an object it creates there, so the object is as new as the instance holding it, 2 when the items it
    /// puts in that collection are such objects too, 0 otherwise. A restore writes only into objects this proves were
    /// created for the request (<see cref="SnapshotRestore"/>); an empty array proves nothing.
    /// </summary>
    public ImmutableArray<byte> Owns { get; init; } = [];

    /// <summary>Copies the fields the snapshot keeps as the new model has them (a command, a delegate) from the first object to the second.</summary>
    public Action<object, object>? Lend { get; init; }
}

/// <summary>
/// The view-model graph of a page, as the generator found it: the types it can hold, the root type of each of the page's
/// models (its layouts', then its own), the fields a page leaves out (<c>a:Web.Forget</c>), and a digest of all of it,
/// so a snapshot written by another build is never read.
/// </summary>
/// <param name="Types">The types the graph can hold, a closed set known at build time.</param>
/// <param name="Roots">For each model's slot, the index in <paramref name="Types"/> of a model's runtime type, or -1; nothing for a slot the graph does not hold.</param>
/// <param name="Schema">A digest of the types, their fields and the roots.</param>
public sealed record PageSnapshot(ImmutableArray<SnapshotType> Types, ImmutableArray<Func<object, int>?> Roots, string Schema)
{
    /// <summary>The fields the page leaves out, each as its type's index times 65,536 plus the field's index.</summary>
    public ImmutableHashSet<int> Forgotten { get; init; } = [];

    /// <summary>
    /// The fields always restored through their members' setters, after the rest of the graph, because their change hooks
    /// build what the snapshot never holds (a geometry, a pipeline's value, a forgotten field).
    /// </summary>
    public ImmutableHashSet<int> Replays { get; init; } = [];

    /// <summary>
    /// The fields whose members' change hooks build other fields of the graph, mapped to those: a member is restored
    /// through its setter when a snapshot left one of them out for its size.
    /// </summary>
    public ImmutableDictionary<int, ImmutableArray<int>> Builders { get; init; } = ImmutableDictionary<int, ImmutableArray<int>>.Empty;

    /// <summary>The key of a type's field in <see cref="Forgotten"/> and <see cref="Builders"/>.</summary>
    /// <param name="type">The type's index.</param>
    /// <param name="field">The field's index.</param>
    /// <returns>The key.</returns>
    public static int Key(int type, int field) => (type << 16) | field;
}
