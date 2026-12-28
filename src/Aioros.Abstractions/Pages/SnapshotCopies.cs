using System.Buffers;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Aioros.Pages;

/// <summary>
/// The objects a restore copies instead of writing into: an object the models built anew hold that the build cannot
/// prove was created for this request (its field is filled from a parameter, a static member, a method's result) may be
/// another request's, as a singleton's list is every visitor's. When the snapshot changes one, the restore writes into a
/// copy, the visitor's own, as Livewire hydrates a component into objects it builds and never into the container's; the
/// copy takes the object's place wherever the visitor's graph holds it, so each holder that is not proven the request's
/// is copied in turn, up to the models, which are. What a model was given is never written and never copied: the
/// visitor's graph shows it as the next post's models hold it.
/// </summary>
internal sealed class SnapshotCopies(SnapshotRestore restore, PageSnapshot page, ModelGraph fresh)
{
    private readonly Dictionary<object, object?> _copies = new(ReferenceEqualityComparer.Instance);
    private readonly List<GraphNode> _order = [];
    private readonly Dictionary<object, SortedSet<int>> _redirects = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<object, (bool All, HashSet<int> Parts)> _written = new(ReferenceEqualityComparer.Instance);
    private readonly List<JsonDocument> _documents = [];
    private Dictionary<object, List<(GraphNode Holder, int Part)>>? _holders;
    private Dictionary<object, GraphNode>? _originals;
    private int _keys;

    /// <summary>The writes the copies need: each holder's parts that must name a copy, and every item of a copied collection.</summary>
    public List<(object Target, int Type, JsonElement Parts, string Place)> Patches { get; } = [];

    /// <summary>Notes that a snapshot entry writes <paramref name="parts"/> into <paramref name="target"/>, so a copy's holder is not written over them.</summary>
    public void Writes(object target, JsonElement parts)
    {
        var all = parts.ValueKind == JsonValueKind.Array;
        var held = new HashSet<int>();
        if (parts.ValueKind == JsonValueKind.Object)
        {
            foreach (var part in parts.EnumerateObject())
            {
                if (int.TryParse(part.Name, NumberStyles.None, CultureInfo.InvariantCulture, out var index))
                {
                    held.Add(index);
                }
            }
        }

        _written[target] = (all, held);
    }

    /// <summary>Whether the snapshot's <paramref name="parts"/> would change <paramref name="target"/>, the object the models built anew hold at their place.</summary>
    public bool Changes(object target, JsonElement parts, string place)
    {
        if (fresh.Of(target) is not { } node)
        {
            return true;
        }

        if (parts.ValueKind != JsonValueKind.Array)
        {
            return parts.EnumerateObject().Any(part => !int.TryParse(part.Name, NumberStyles.None, CultureInfo.InvariantCulture, out var index) || index >= node.Parts.Length || Changes(part.Value, node.Parts[index], ModelGraph.Place(place, index)));
        }

        return (page.Types[node.Type].Kind != SnapshotKind.Members && parts.GetArrayLength() != node.Parts.Length) || Changes(parts, node.Parts, place);
    }

    private bool Changes(JsonElement parts, SnapshotAtom[] atoms, string place)
    {
        var index = 0;
        foreach (var part in parts.EnumerateArray())
        {
            if (index >= atoms.Length || Changes(part, atoms[index], ModelGraph.Place(place, index)))
            {
                return true;
            }

            index++;
        }

        return false;
    }

    private bool Changes(JsonElement part, SnapshotAtom atom, string place) => part.ValueKind switch
    {
        JsonValueKind.False => false,
        JsonValueKind.String => atom.Kind != AtomKind.Text || !string.Equals(atom.Text, part.GetString(), StringComparison.Ordinal),
        JsonValueKind.Null => atom.Kind != AtomKind.Null,
        JsonValueKind.True => atom.Kind != AtomKind.Node || !ReferenceEquals(restore.Resolve(place), atom.Node),
        JsonValueKind.Object => atom.Kind != AtomKind.Node || !part.TryGetProperty("r", out var at) || at.ValueKind != JsonValueKind.String || !ReferenceEquals(restore.Resolve(at.GetString()!), atom.Node),
        JsonValueKind.Array => atom.Kind != AtomKind.Group || part.GetArrayLength() != atom.Group!.Length || Changes(part, atom.Group, place),
        _ => true,
    };

    /// <summary>Copies <paramref name="target"/> and, in turn, each holder of it the request does not own.</summary>
    public void Copy(object target)
    {
        var pending = new Queue<object>();
        Enqueue(target, pending);
        while (pending.TryDequeue(out var next))
        {
            foreach (var (holder, part) in Holders(next))
            {
                if (fresh.Shared(holder.Instance))
                {
                    continue;
                }

                if (!_redirects.TryGetValue(holder.Instance, out var parts))
                {
                    _redirects[holder.Instance] = parts = [];
                }

                parts.Add(part);
                if ((!fresh.Owned(holder.Instance) || page.Types[holder.Type].Kind == SnapshotKind.Built) && holder.Place.Contains('.', StringComparison.Ordinal))
                {
                    Enqueue(holder.Instance, pending);
                }
            }
        }
    }

    /// <summary>Creates the copies and the writes that make every holder name them; whether every copy could be made.</summary>
    public bool Close() => _order.All(Created) && _order.All(Built) && Redirected();

    private bool Created(GraphNode node)
    {
        var type = page.Types[node.Type];
        if (type.Kind == SnapshotKind.Members)
        {
            _copies[node.Instance] = Clone(node.Instance);
        }
        else if (type.Kind == SnapshotKind.Collection)
        {
            if (type.Create is null || type.Fill is null)
            {
                restore.Refuse($"it changes the {type.Name} at {node.Place}, which the request does not own and the graph cannot copy");
                return false;
            }

            _copies[node.Instance] = type.Create(node.Parts.Length);
        }

        return true;
    }

    private bool Built(GraphNode node)
    {
        var type = page.Types[node.Type];
        if (type.Kind == SnapshotKind.Built)
        {
            if (type.Build is null)
            {
                restore.Refuse($"it changes the {type.Name} at {node.Place}, which the graph cannot build again");
                return false;
            }

            _copies[node.Instance] = type.Build(new SnapshotFill(restore, Parse(Items(node)), node.Place));
        }
        else if (type.Kind == SnapshotKind.Collection && !Covered(node.Instance, all: true))
        {
            Patches.Add((_copies[node.Instance]!, node.Type, Parse(Items(node)), node.Place));
        }

        return restore.Refusal is null;
    }

    private bool Redirected()
    {
        foreach (var (holder, parts) in _redirects)
        {
            if (fresh.Of(holder) is not { } node || Copied(holder) && page.Types[node.Type].Kind != SnapshotKind.Members)
            {
                continue;
            }

            if (page.Types[node.Type].Kind == SnapshotKind.Collection && !Covered(holder, all: true))
            {
                Patches.Add((holder, node.Type, Parse(Items(node)), node.Place));
            }
            else if (page.Types[node.Type].Kind == SnapshotKind.Members && parts.Where(part => !Covered(holder, all: false, part)).ToList() is { Count: > 0 } open)
            {
                Patches.Add((Target(holder), node.Type, Parse(Members(node, open)), node.Place));
            }
        }

        return true;
    }

    /// <summary>The object the visitor's graph holds in place of <paramref name="instance"/>: its copy, or itself.</summary>
    public object Target(object instance) => _copies.TryGetValue(instance, out var copy) && copy is not null ? copy : instance;

    /// <summary>The node of the object <paramref name="copy"/> copies.</summary>
    public GraphNode? Original(object copy) =>
        (_originals ??= _order.Where(node => _copies[node.Instance] is not null).ToDictionary(node => _copies[node.Instance]!, static node => node, ReferenceEqualityComparer.Instance)).GetValueOrDefault(copy);

    /// <summary>Whether any object was copied.</summary>
    public bool Any => _copies.Values.Any(static copy => copy is not null);

    /// <summary>Whether <paramref name="instance"/> is copied.</summary>
    public bool Copied(object instance) => _copies.ContainsKey(instance);

    /// <summary>Lets go of the documents the writes were parsed into.</summary>
    public void Release()
    {
        foreach (var document in _documents)
        {
            document.Dispose();
        }
    }

    /// <summary>A shallow copy of an object of the app's: every field as it holds it, its events' handlers and its commands included.</summary>
    public static object Cloned(object target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return Clone(target);
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "MemberwiseClone")]
    private static extern object Clone(object target);

    private void Enqueue(object instance, Queue<object> pending)
    {
        if (_copies.ContainsKey(instance) || fresh.Of(instance) is not { } node)
        {
            return;
        }

        _copies[instance] = null;
        _order.Add(node);
        pending.Enqueue(instance);
    }

    private bool Covered(object holder, bool all, int part = -1) =>
        _written.TryGetValue(holder, out var written) && (written.All || (!all && written.Parts.Contains(part)));

    private List<(GraphNode Holder, int Part)> Holders(object instance)
    {
        if (_holders is null)
        {
            _holders = new(ReferenceEqualityComparer.Instance);
            foreach (var node in fresh.Nodes)
            {
                for (var index = 0; index < node.Parts.Length; index++)
                {
                    Hold(node, index);
                }
            }
        }

        return _holders.TryGetValue(instance, out var found) ? found : [];
    }

    private void Hold(GraphNode node, int index)
    {
        foreach (var held in Held(node.Parts[index]))
        {
            if (!_holders!.TryGetValue(held, out var list))
            {
                _holders[held] = list = [];
            }

            list.Add((node, index));
        }
    }

    private static IEnumerable<object> Held(SnapshotAtom atom)
    {
        if (atom.Kind == AtomKind.Node && !atom.Given)
        {
            yield return atom.Node!;
        }
        else if (atom.Kind == AtomKind.Group)
        {
            foreach (var inner in atom.Group!.SelectMany(Held))
            {
                yield return inner;
            }
        }
    }

    private string Items(GraphNode node) => Json(writer =>
    {
        writer.WriteStartArray();
        foreach (var part in node.Parts)
        {
            Atom(writer, part);
        }

        writer.WriteEndArray();
    });

    private string Members(GraphNode node, List<int> parts) => Json(writer =>
    {
        writer.WriteStartObject();
        foreach (var part in parts)
        {
            writer.WritePropertyName(part.ToString(CultureInfo.InvariantCulture));
            Atom(writer, node.Parts[part]);
        }

        writer.WriteEndObject();
    });

    private void Atom(Utf8JsonWriter writer, SnapshotAtom atom)
    {
        switch (atom.Kind)
        {
            case AtomKind.Text:
                writer.WriteStringValue(atom.Text);
                break;
            case AtomKind.Null:
                writer.WriteNullValue();
                break;
            case AtomKind.Node:
                writer.WriteStartObject();
                writer.WriteString("r", restore.Hold(Target(atom.Node!), "~" + (_keys++).ToString(CultureInfo.InvariantCulture)));
                writer.WriteEndObject();
                break;
            case AtomKind.Group:
                writer.WriteStartArray();
                foreach (var inner in atom.Group!)
                {
                    Atom(writer, inner);
                }

                writer.WriteEndArray();
                break;
            default:
                writer.WriteBooleanValue(false);
                break;
        }
    }

    private static string Json(Action<Utf8JsonWriter> write)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            write(writer);
        }

        return System.Text.Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private JsonElement Parse(string json)
    {
        var document = JsonDocument.Parse(json);
        _documents.Add(document);
        return document.RootElement;
    }
}
