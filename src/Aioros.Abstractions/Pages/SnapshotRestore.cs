using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;

namespace Aioros.Pages;

/// <summary>
/// A snapshot of a page's view-model graph read back into the models a request built anew, as Livewire hydrates a
/// component from its snapshot: every object the snapshot names is matched with the instance the new models hold at the
/// place it names (so what their constructors wired to it stays wired), or created among the graph's own types when it is
/// new, and only the parts that changed are written, quietly into their storage. Lists that raise their changes are
/// edited through their own methods, members whose change hooks build what the snapshot never holds are set through
/// their setters after the rest, and the graph is written once more when any of those ran code, so the snapshot wins.
/// </summary>
public sealed class SnapshotRestore : IDisposable
{
    /// <summary>The most entries a snapshot may hold.</summary>
    public const int MaxEntries = ModelGraph.MaxObjects;

    /// <summary>The deepest JSON a snapshot's entries may nest: an entry, its parts and groups 32 deep.</summary>
    public const int MaxDepth = 40;

    private readonly PageSnapshot _page;
    private readonly JsonDocument _document;
    private readonly List<Entry> _entries = [];
    private readonly Dictionary<string, Entry> _byPlace = new(StringComparer.Ordinal);
    private readonly HashSet<int> _leftOut = [];
    private readonly ImmutableArray<string> _dropped;
    private readonly Dictionary<string, object?> _targets = new(StringComparer.Ordinal);
    private readonly HashSet<object> _claimed = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<string> _building = new(StringComparer.Ordinal);
    private readonly List<Action> _later = [];
    private readonly SnapshotDrift _drifted;
    private readonly HashSet<string> _shared = new(StringComparer.Ordinal);
    private ModelGraph? _fresh;
    private SnapshotCopies? _copies;
    private bool _raised;

    private SnapshotRestore(PageSnapshot page, JsonDocument document, ImmutableArray<string> dropped, SnapshotDrift drifted)
    {
        _drifted = drifted;
        _page = page;
        _document = document;
        _dropped = dropped;
    }

    /// <summary>Why the snapshot was refused, or nothing.</summary>
    public string? Refusal { get; private set; }

    /// <summary>Reads a snapshot's entries, as <see cref="SnapshotDelta.Write"/> wrote them.</summary>
    /// <param name="page">The page's graph.</param>
    /// <param name="entries">The entries' JSON array.</param>
    /// <param name="dropped">The root members the snapshot left out for their size.</param>
    /// <param name="why">Why the entries were refused.</param>
    /// <returns>The snapshot, or nothing when its entries are not well formed.</returns>
    public static SnapshotRestore? Read(PageSnapshot page, ReadOnlyMemory<byte> entries, ImmutableArray<string> dropped, out string? why) =>
        Read(page, entries, dropped, SnapshotDrift.None, out why);

    /// <summary>
    /// Reads a snapshot's entries, leaving out those under the root members whose objects moved since it was taken, and
    /// naming each object where the loaders built it now (<see cref="ModelGraph.Drifted"/>).
    /// </summary>
    /// <param name="page">The page's graph.</param>
    /// <param name="entries">The entries' JSON array.</param>
    /// <param name="dropped">The root members the snapshot left out for their size.</param>
    /// <param name="drifted">What changed under the root members the snapshot names since it was taken.</param>
    /// <param name="why">Why the entries were refused.</param>
    /// <returns>The snapshot, or nothing when its entries are not well formed.</returns>
    public static SnapshotRestore? Read(PageSnapshot page, ReadOnlyMemory<byte> entries, ImmutableArray<string> dropped, SnapshotDrift drifted, out string? why)
    {
        ArgumentNullException.ThrowIfNull(drifted);
        ArgumentNullException.ThrowIfNull(page);
        why = null;
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(entries, new JsonDocumentOptions { MaxDepth = MaxDepth });
        }
        catch (JsonException)
        {
            why = "it does not parse";
            return null;
        }

        var restore = new SnapshotRestore(page, document, dropped.IsDefault ? [] : dropped, drifted);
        if ((why = restore.Index()) is not null)
        {
            document.Dispose();
            return null;
        }

        return restore;
    }

    /// <summary>Restores the snapshot into <paramref name="models"/>, the models built anew; whether it was taken back, <see cref="Refusal"/> saying why not.</summary>
    /// <param name="models">The page's models, its layouts' first.</param>
    /// <returns>Whether every entry was restored.</returns>
    public bool Apply(ImmutableArray<object?> models)
    {
        _fresh = ModelGraph.Capture(_page, models);
        if (_fresh.Problem is { } problem)
        {
            return Fail($"the models built anew cannot be walked: {problem}");
        }

        foreach (var dropped in _dropped)
        {
            var dot = dropped.IndexOf('.', StringComparison.Ordinal);
            if (dot > 0 && _fresh.At(dropped[..dot]) is { } root && int.TryParse(dropped.AsSpan(dot + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var field))
            {
                _leftOut.Add(PageSnapshot.Key(root.Type, field));
            }
        }

        try
        {
            if (_entries.Where(static entry => entry.Type is null).Concat(_entries.Where(static entry => entry.Type is not null)).Any(entry => Resolve(entry.Place) is null && Refusal is not null)
                || !Own() || !Pass(quiet: false))
            {
                return false;
            }

            foreach (var replay in _later)
            {
                replay();
            }

            return (_later.Count == 0 && !_raised) || Pass(quiet: true);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return Fail($"restoring the view models threw {error.GetType().Name}: {error.Message}");
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _copies?.Release();
        _document.Dispose();
    }

    /// <summary>Whether the restore wrote into copies of objects the request did not create.</summary>
    public bool Copies => _copies?.Any == true;

    internal object Target(object instance) => _copies?.Target(instance) ?? instance;

    internal string Hold(object target, string key)
    {
        _targets[key] = target;
        return key;
    }

    internal object? Resolve(string place)
    {
        if (_targets.TryGetValue(place, out var known))
        {
            return known;
        }

        object? target;
        if (!_byPlace.TryGetValue(place, out var entry))
        {
            if (_drifted.Now(place) is not { } now)
            {
                return _targets[place] = null;
            }

            target = _fresh!.At(now)?.Instance;
            if (target is null)
            {
                return Refused($"it names {place}, which the models built anew do not hold");
            }
        }
        else if (entry.Type is not { } type)
        {
            if (_drifted.Now(entry.Moved ?? place) is not { } now)
            {
                return _targets[place] = null;
            }

            target = _fresh!.At(now)?.Instance;
            if (target is null || !_claimed.Add(target))
            {
                return Refused($"it names {entry.Moved ?? place}, which the models built anew do not hold, or names it twice");
            }
        }
        else
        {
            target = Created(entry, type);
        }

        _targets[place] = target;
        return target;
    }

    internal void Refuse(string why) => Refusal ??= why;

    internal bool Replays(int type, int field)
    {
        var key = PageSnapshot.Key(type, field);
        return _page.Replays.Contains(key) || (_leftOut.Count > 0 && _page.Builders.TryGetValue(key, out var built) && built.Any(_leftOut.Contains));
    }

    internal void Later(Action replay) => _later.Add(replay);

    internal void Raised() => _raised = true;

    private object? Created(Entry entry, int type)
    {
        var shape = _page.Types[type];
        if (entry.Adopts && !Beneath(entry.Place) && _drifted.Now(entry.Place) is { } now && _fresh!.At(now) is { } at && at.Type == type && !_claimed.Contains(at.Instance) && Adopted(entry, shape, at.Instance) is { } adopted)
        {
            return adopted;
        }

        if (!entry.Place.Contains('.', StringComparison.Ordinal))
        {
            return Refused($"it replaces the model at {entry.Place} with a {shape.Name} the models built anew do not hold");
        }

        if (shape.Kind == SnapshotKind.Built)
        {
            if (!_building.Add(entry.Place) || shape.Build is null)
            {
                return Refused($"it builds {shape.Name} at {entry.Place} from itself");
            }

            var fill = new SnapshotFill(this, entry.Parts, entry.Place);
            var built = shape.Build(fill);
            return Refusal is null ? built : null;
        }

        if (shape.Create is null || entry.Parts.ValueKind != JsonValueKind.Array)
        {
            return Refused($"it creates {shape.Name} at {entry.Place}, which the graph cannot create");
        }

        return shape.Create(entry.Parts.GetArrayLength());
    }

    private bool Beneath(string place)
    {
        for (var end = place.LastIndexOf('.'); end > 0; end = place.LastIndexOf('.', end - 1))
        {
            if (_fresh!.At(place[..end]) is { } above && _page.Types[above.Type].Shared)
            {
                return true;
            }
        }

        return false;
    }

    private object? Adopted(Entry entry, SnapshotType shape, object fresh)
    {
        if (!shape.Immutable && !shape.Shared && _fresh!.Owned(fresh))
        {
            _claimed.Add(fresh);
            return fresh;
        }

        if (shape.Create is null || entry.Parts.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        if (shape.Lend is null && shape.Kind == SnapshotKind.Members)
        {
            return SnapshotCopies.Cloned(fresh);
        }

        var created = shape.Create(entry.Parts.GetArrayLength());
        shape.Lend?.Invoke(fresh, created);
        return created;
    }

    /// <summary>
    /// Sends every entry that would write into an object the request does not own into a copy of it, and leaves out those
    /// that would write into an object a model was given; whether every copy could be made.
    /// </summary>
    private bool Own()
    {
        var copies = new SnapshotCopies(this, _page, _fresh!);
        var changed = new List<object>();
        foreach (var entry in _entries.Where(static entry => entry.Type is null && entry.Parts.ValueKind is JsonValueKind.Array or JsonValueKind.Object))
        {
            if (_targets[entry.Place] is { } target && _fresh!.Of(target) is not null && Changes(entry, target, copies))
            {
                changed.Add(target);
            }
        }

        if (changed.Count == 0)
        {
            return true;
        }

        _copies = copies;
        foreach (var target in changed)
        {
            copies.Copy(target);
        }

        if (!copies.Close())
        {
            return false;
        }

        foreach (var (place, target) in _targets.Where(pair => pair.Value is { } target && copies.Copied(target)).ToList())
        {
            _targets[place] = copies.Target(target!);
        }

        return true;
    }

    private bool Changes(Entry entry, object target, SnapshotCopies copies)
    {
        if (_fresh!.Shared(target))
        {
            _shared.Add(entry.Place);
            return false;
        }

        copies.Writes(target, entry.Parts);
        return !_fresh.Owned(target) && copies.Changes(target, entry.Parts, entry.Place);
    }

    /// <summary>
    /// Fills every entry, the deepest places first, so an object the restore creates holds its members, its lists
    /// included, before a list that raises its changes adds it (<see cref="SnapshotFill.Edit"/>): a handler the model's
    /// constructor attached to that list then sees the item the desktop's code added, whole (GENERATOR-734).
    /// </summary>
    private bool Pass(bool quiet) =>
        _entries.Where(static entry => entry.Parts.ValueKind is JsonValueKind.Array or JsonValueKind.Object).OrderByDescending(static entry => Depth(entry.Place)).All(entry => Filled(entry, quiet))
        && (_copies is null || _copies.Patches.All(patch => Patched(patch, quiet)));

    private static int Depth(string place) => place.Count(static c => c == '.');

    private bool Patched((object Target, int Type, JsonElement Parts, string Place) patch, bool quiet)
    {
        _page.Types[patch.Type].Fill!(patch.Target, new SnapshotFill(this, patch.Parts, patch.Place) { Quiet = quiet });
        return Refusal is null;
    }

    private bool Filled(Entry entry, bool quiet)
    {
        if (_targets[entry.Place] is not { } target || _shared.Contains(entry.Place))
        {
            return true;
        }

        var shape = _page.Types[entry.Type ?? (_fresh!.Of(target) ?? _copies!.Original(target))!.Type];
        if (shape.Kind == SnapshotKind.Built || (shape.Fill is null && entry.Type is null))
        {
            return true;
        }

        if (shape.Fill is null)
        {
            return Fail($"it fills {shape.Name} at {entry.Place}, which the graph cannot fill");
        }

        if (shape.Kind == SnapshotKind.Collection && entry.Parts.ValueKind != JsonValueKind.Array)
        {
            return Fail($"its entry at {entry.Place} does not list {shape.Name}'s items");
        }

        if (shape.Kind == SnapshotKind.Members && !Fits(entry.Parts, shape.Fields.Length))
        {
            return Fail($"its entry at {entry.Place} names a part {shape.Name} does not have");
        }

        shape.Fill(target, new SnapshotFill(this, entry.Parts, entry.Place) { Quiet = quiet });
        return Refusal is null;
    }

    private string? Index()
    {
        var root = _document.RootElement;
        if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() > MaxEntries)
        {
            return "its entries are not a list of at most " + MaxEntries;
        }

        var places = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in root.EnumerateArray())
        {
            if (Entry.Of(item, _page) is not { } entry || !Placed(entry.Place) || (entry.Moved is { } moved && !Placed(moved)) || !places.Add(entry.Place))
            {
                return "an entry is not well formed, names a place twice or creates a type the page does not hold";
            }

            if (!entry.Place.Contains('.', StringComparison.Ordinal) && (entry.Type is not null || entry.Moved is not null) && !entry.Adopts)
            {
                return "an entry creates or moves one of the page's models";
            }

            if (Kept(entry))
            {
                _byPlace.Add(entry.Place, entry);
                _entries.Add(entry);
            }
        }

        return null;
    }

    private bool Kept(Entry entry) =>
        _drifted.Reshaped.Count == 0 || (entry.Type is null && entry.Parts.ValueKind != JsonValueKind.Array) || !Under(entry.Place, _drifted.Reshaped);

    private static bool Under(string place, ImmutableHashSet<string> members) =>
        members.Count > 0 && SnapshotBases.Member(place) is { } member && members.Contains(member);

    internal static bool Placed(string place) =>
        place.Length is > 0 and <= ModelGraph.MaxPlace && place[0] != '.' && place[^1] != '.' && !place.Contains("..", StringComparison.Ordinal) && place.All(static c => c is '.' or (>= '0' and <= '9'));

    private object? Refused(string why)
    {
        Refuse(why);
        return null;
    }

    private bool Fail(string why)
    {
        Refuse(why);
        return false;
    }

    private sealed record Entry(string Place, string? Moved, int? Type, bool Adopts, JsonElement Parts)
    {
        public static Entry? Of(JsonElement item, PageSnapshot page)
        {
            if (item.ValueKind != JsonValueKind.Array || item.GetArrayLength() is < 2 or > 3 || item[0].ValueKind != JsonValueKind.String)
            {
                return null;
            }

            var parts = item.GetArrayLength() == 3 ? item[2] : default;
            var place = item[0].GetString()!;
            var mode = item[1];
            if (mode.ValueKind == JsonValueKind.String)
            {
                var moved = mode.GetString()!;
                return moved.Length == 0 ? new Entry(place, null, null, false, parts) : moved[0] == '=' ? new Entry(place, moved[1..], null, false, parts) : null;
            }

            if (mode.ValueKind != JsonValueKind.Number || !mode.TryGetInt32(out var number))
            {
                return null;
            }

            var adopts = number < 0;
            var type = adopts ? -number - 1 : number;
            return type < page.Types.Length ? new Entry(place, null, type, adopts, parts) : null;
        }
    }

    private static bool Fits(JsonElement parts, int fields) => parts.ValueKind switch
    {
        JsonValueKind.Array => parts.GetArrayLength() <= fields,
        JsonValueKind.Object => parts.EnumerateObject().All(part => int.TryParse(part.Name, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var index) && index < fields),
        _ => false,
    };
}
