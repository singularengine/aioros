using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Aioros.Generators.Pages;

/// <summary>
/// The members of a page's and its layouts' view models the web carries across posts (decision "Carried page state"):
/// every state member of each model (<see cref="CarriedState"/>), the state of the view models a model creates for
/// itself by its dotted path (<c>Board.Score</c>), each as code that reads it as text and writes it back
/// (<see cref="CarriedLeaf"/>), less those the page's XAML names in <c>a:Web.Forget</c>. A member whose type the web
/// cannot carry is <c>AIOROS044</c> at its declaration, once, unless every page that shows its model forgets it; a
/// service, a command, a task or another framework object is created again with the model and is not reported.
/// </summary>
internal sealed class CarriedMembers
{
    private const int Depth = 4;

    private readonly GeneratorOutput _output;
    private readonly Compilation _compilation;
    private readonly CarriedState _state;
    private readonly Dictionary<string, List<CarriedEntry>> _resolved = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<(CarriedEntry Entry, string Why)>> _uncarried = new(StringComparer.Ordinal);
    private readonly HashSet<string> _reported = new(StringComparer.Ordinal);
    private Dictionary<string, string> _keys = new(StringComparer.Ordinal);
    private Dictionary<string, string> _selected = new(StringComparer.Ordinal);

    public CarriedMembers(GeneratorOutput output, Compilation compilation, ReferencedProjects? referenced)
    {
        _output = output;
        _compilation = compilation;
        _state = new CarriedState(compilation, referenced, output.CancellationToken);
        Code = new CarriedCode(compilation)
        {
            Members = type => Resolve(type, inner: true),
            KeyOf = Key,
            Holds = type => _state.Holds(type, 0),
            Built = assembly => referenced?.Builds(assembly.Name) == true,
            Replays = (owner, entry) => Replay(owner, string.Empty, entry, Resolve(owner, inner: false), static _ => false) is { Always: true },
            Builds = (owner, entry) => _state.Hooks(owner).Builds(entry.Name, entry.Type),
        };
    }

    public CarriedCode Code { get; }

    /// <summary>
    /// The members a file's model carries, as code with <c>{SLOT}</c> where the model's slot goes, by path; those whose
    /// path or an owner's path the file forgets are left out, and the uncarried ones it does not forget are reported.
    /// </summary>
    public List<(string Path, string Code)> Of(INamedTypeSymbol model, XElement? root, Func<string, bool> forgotten, Location at)
    {
        _keys = root is null ? new(StringComparer.Ordinal) : Keys(root);
        _selected = root is null ? new(StringComparer.Ordinal) : Selections(root);
        var found = new List<(string Path, string Code)>();
        Walk(model, model, [], string.Empty, forgotten, at, found, new HashSet<string>(StringComparer.Ordinal));
        return found;
    }

    /// <summary>The code of one member reached through <paramref name="chain"/> from the model, or nothing, with why, when it cannot be carried.</summary>
    public string? Member(INamedTypeSymbol model, IReadOnlyList<CarriedEntry> chain, CarriedEntry leaf, string path, out string why, CarriedReplay? replay = null)
    {
        why = string.Empty;
        var codec = leaf.Kind == CarriedKind.Reference || leaf.Tupled ? null : CarriedLeaf.Codec(Code, leaf, out why);
        if (leaf.Kind != CarriedKind.Reference && !leaf.Tupled && codec is null)
        {
            return null;
        }

        var id = Code.Next().ToString(CultureInfo.InvariantCulture);
        var reach = Reach(chain, out var owner);
        if (reach is null || CarriedLeaf.Text(Code, leaf, owner) is not { } text || CarriedLeaf.Write(Code, leaf, owner, "s") is not { } write)
        {
            why = "the generated code cannot read or write it";
            return null;
        }

        Code.Add("internal static string M" + id + "(object m) { if (!(m is " + CarriedCode.Name(model) + " o0)) return null; " + reach.Replace("{NONE}", "null") + "return " + text + "; }");
        Code.Add("internal static bool N" + id + "(object m, string s) { if (!(m is " + CarriedCode.Name(model) + " o0)) return true; " + reach.Replace("{NONE}", "true") + "{ " + write + " } return true; }");
        var set = new List<string>();
        if (codec is { Collection: true } || leaf.Tupled)
        {
            set.Add("Collection = true");
        }

        if (replay is not null && Code.Loud(() => CarriedLeaf.Write(Code, CarriedLeaf.Loud(leaf), owner, "s")) is { } loud && loud != write)
        {
            Code.Add("internal static bool L" + id + "(object m, string s) { if (!(m is " + CarriedCode.Name(model) + " o0)) return true; " + reach.Replace("{NONE}", "true") + "{ " + loud + " } return true; }");
            set.Add("Replay = static (m, s) => " + CarriedCode.Class + ".L" + id + "(m, s)");
            if (replay.Always)
            {
                set.Add("Replays = true");
            }

            if (replay.Builds.Count > 0)
            {
                set.Add("Builds = [" + string.Join(", ", replay.Builds.Select(static built => SymbolDisplay.FormatLiteral(built, true))) + "]");
            }
        }

        return "new global::Aioros.Pages.KeptMember({SLOT}, " + SymbolDisplay.FormatLiteral(path, true) + ", static m => " + CarriedCode.Class + ".M" + id + "(m), static (m, s) => " + CarriedCode.Class + ".N" + id + "(m, s))"
            + (set.Count == 0 ? string.Empty : " { " + string.Join(", ", set) + " }");
    }

    /// <summary>
    /// What the change hooks of <paramref name="entry"/> build that may not travel: its siblings the page carries, which a
    /// post may leave out for their size, and whether they write state the page does not carry at all (forgotten, or of
    /// a type the web cannot carry, or what a ReactiveUI pipeline observing it builds); nothing for a member whose hooks build neither.
    /// </summary>
    private CarriedReplay? Replay(INamedTypeSymbol owner, string prefix, CarriedEntry entry, List<CarriedEntry> carried, Func<string, bool> forgotten)
    {
        var hooks = _state.Hooks(owner);
        var builds = hooks.Builds(entry.Name, entry.Type);
        if (hooks.Observed(entry.Name))
        {
            return new CarriedReplay(true, [.. carried.Where(other => other.Name != entry.Name && builds.Contains(other.Name)).Select(other => prefix + other.Name)]);
        }

        if (builds.Count == 0)
        {
            return null;
        }

        bool Built(CarriedEntry other) => other.Name != entry.Name && (builds.Contains(other.Name) || (other.Storage.Field is { } field && builds.Contains(field.Name)));
        var always = _state.Of(owner).Any(other => Built(other) && (forgotten(prefix + other.Name) || !carried.Exists(kept => kept.Name == other.Name)))
            || carried.Exists(other => Built(other) && InPlace(other));
        var paths = carried.Where(Built).Select(other => prefix + other.Name).ToList();
        return always || paths.Count > 0 ? new CarriedReplay(always, paths) : null;
    }

    /// <summary>Whether a list's items are restored only into the instances it holds, so it travels only into what its builder's hooks made.</summary>
    private bool InPlace(CarriedEntry entry) => CarriedLeaf.Codec(Code, entry, out _) is { Objects: true, Item.Create: false };

    private void Walk(INamedTypeSymbol model, INamedTypeSymbol owner, List<CarriedEntry> chain, string prefix, Func<string, bool> forgotten, Location at, List<(string Path, string Code)> found, HashSet<string> seen)
    {
        if (chain.Count >= Depth || !seen.Add(owner.ToDisplayString()))
        {
            return;
        }

        var entries = Resolve(owner, inner: false);
        var carried = entries.Where(entry => !forgotten(prefix + entry.Name)).ToList();
        foreach (var entry in carried)
        {
            var path = prefix + entry.Name;
            if (entry.Kind == CarriedKind.Nested)
            {
                Walk(model, (INamedTypeSymbol)entry.Type, [.. chain, entry], path + ".", forgotten, at, found, seen);
                continue;
            }

            if (Member(model, chain, entry, path, out _, Replay(owner, prefix, entry, carried, forgotten)) is { } code)
            {
                found.Add((path, code));
            }
        }

        if (_uncarried.TryGetValue(owner.ToDisplayString(), out var uncarried))
        {
            foreach (var (entry, why) in uncarried.Where(item => !forgotten(prefix + item.Entry.Name)))
            {
                Report(entry, why, at);
            }
        }

        seen.Remove(owner.ToDisplayString());
    }

    /// <summary>
    /// The state members of a type the generated code can carry, references to a list's items after the lists, and those
    /// it cannot carry noted, reported at once for a class carried inside another (<paramref name="inner"/>).
    /// </summary>
    private List<CarriedEntry> Resolve(INamedTypeSymbol type, bool inner)
    {
        var name = type.ToDisplayString();
        if (_resolved.TryGetValue(name, out var found))
        {
            if (inner && _uncarried.TryGetValue(name, out var noted))
            {
                noted.ForEach(item => Report(item.Entry, item.Why, null));
            }

            return found;
        }

        found = [];
        _resolved[name] = found;
        var uncarried = new List<(CarriedEntry, string)>();
        _uncarried[name] = uncarried;
        var entries = _state.Of(type);
        var references = new List<CarriedEntry>();
        foreach (var entry in entries)
        {
            if (entry.Kind == CarriedKind.Value && List(type, entries, entry, out var within) is { } list)
            {
                references.Add(new CarriedEntry(entry.Name, entry.Type, entry.Storage, CarriedKind.Reference, entry.Symbol) { List = list, Within = within });
                continue;
            }

            if (entry.Kind == CarriedKind.Nested)
            {
                found.Add(entry);
                continue;
            }

            if (Carried(entries, entry, uncarried) is { } carried)
            {
                found.Add(carried);
            }
        }

        var placed = found.Where(static entry => entry.Sources is not null).ToList();
        found.RemoveAll(placed.Contains);
        found.AddRange(placed);
        found.AddRange(references);
        var hooks = _state.Hooks(type);
        uncarried.RemoveAll(item => hooks.Received(item.Item1.Name) || found.Exists(kept => hooks.Builds(kept.Name, kept.Type).Contains(item.Item1.Name)));
        if (inner)
        {
            uncarried.ForEach(item => Report(item.Item1, item.Item2, null));
        }

        return found;
    }

    /// <summary>
    /// A get-only list of view models the owner's code fills after it is built whose items its other lists hold, those
    /// being lists of the same items it builds once and never changes (a box among a shop's produce, the starters among a
    /// squad), or lists its code fills with items it creates where the list itself creates none (the tallies a filtered
    /// view is refilled from, GENERATOR-692), which are restored before it: carried as which items it holds, by their places
    /// in those lists, so a post puts back the very instances, as the desktop's list holds them, and their state travels
    /// once, with the list that owns them.
    /// </summary>
    private CarriedEntry? Held(List<CarriedEntry> entries, CarriedEntry entry)
    {
        if (entry is not { Kind: CarriedKind.Items, Written: true } || CarriedTypes.Item(entry.Type) is not INamedTypeSymbol { TypeKind: TypeKind.Class, IsRecord: false } item
            || CarriedLeaf.Codec(Code, entry, out _) is not { Objects: true, Item.Fill: true })
        {
            return null;
        }

        var name = CarriedCode.Name(item);
        var sources = entries.Where(other => other != entry && other.Kind is CarriedKind.Items or CarriedKind.Contents && (!other.Written || (other.Creates && !entry.Creates)) && CarriedTypes.Shape(other.Type) != CarriedShape.ImmutableArray
            && CarriedTypes.Item(other.Type) is { } held && CarriedCode.Name(held) == name).ToList();
        return sources.Count == 0
            ? null
            : new CarriedEntry(entry.Name, entry.Type, entry.Storage, entry.Kind, entry.Symbol) { Written = entry.Written, Creates = entry.Creates, Sources = sources };
    }

    /// <summary>A member as the web carries it: as itself, or as which items its other lists hold; nothing, noted, when it cannot.</summary>
    private CarriedEntry? Carried(List<CarriedEntry> entries, CarriedEntry entry, List<(CarriedEntry, string)> uncarried)
    {
        if (entry.Refused is { } refused)
        {
            Uncarried(entry, refused, uncarried);
            return null;
        }

        var held = Held(entries, entry) ?? Tupled(entries, entry);
        if (held is null && CarriedLeaf.Codec(Code, entry, out var why) is null)
        {
            Uncarried(entry, why, uncarried);
            return null;
        }

        return held ?? entry;
    }

    /// <summary>
    /// A get-only list of value tuples a field of which is a view model the owner's other lists hold (an undo history of
    /// <c>(Tally Tally, int Before)</c>): carried as each tuple's fields, that view model as its place in those lists, the
    /// lists that own their items first, so an undo after a post changes the very instance the page shows (GENERATOR-694).
    /// </summary>
    private CarriedEntry? Tupled(List<CarriedEntry> entries, CarriedEntry entry)
    {
        if (entry is not { Kind: CarriedKind.Items, Written: true } || CarriedTypes.Item(entry.Type) is not INamedTypeSymbol { IsTupleType: true, TupleElements.Length: <= 7 } tuple)
        {
            return null;
        }

        var sources = new List<CarriedEntry>();
        foreach (var type in tuple.TupleElements.Select(static field => field.Type))
        {
            var holding = CarriedTuples.Holding(Code, entries, entry, type);
            if (holding.Count == 0 && Code.Of(type, null, out _) is null)
            {
                return null;
            }

            sources.AddRange(holding.Where(source => !sources.Contains(source)));
        }

        return sources.Count == 0
            ? null
            : new CarriedEntry(entry.Name, entry.Type, entry.Storage, entry.Kind, entry.Symbol)
            {
                Written = entry.Written,
                Tupled = true,
                Sources = [.. sources.OrderBy(source => Held(entries, source) is null ? 0 : 1)],
            };
    }

    /// <summary>
    /// Notes a member the web cannot carry when the desktop's instance would hold another value than a model created anew:
    /// one the type's code writes after it is built, or a list's selection the XAML binds; data only its constructor or
    /// its loader's <c>Receive</c> gives it is the same in a model created anew.
    /// </summary>
    private void Uncarried(CarriedEntry entry, string why, List<(CarriedEntry, string)> uncarried)
    {
        if (entry.Written || _selected.ContainsKey(entry.Name))
        {
            uncarried.Add((entry, why));
        }
    }

    /// <summary>
    /// The list of the same owner whose item a member of a class type refers to (<c>Selected</c> among <c>Tabs</c>): the
    /// one a list in the XAML shows with its <c>SelectedItem</c> bound to the member, or the only one of its type; else the
    /// only list whose items each hold a list of its type (<c>Current</c> among <c>Rows</c>' <c>Cells</c>), that inner
    /// list's member in <paramref name="within"/>. A record is a reference only when a list's selection binds it and it
    /// cannot travel as a value (it holds a geometry, an image).
    /// </summary>
    private CarriedEntry? List(INamedTypeSymbol owner, List<CarriedEntry> entries, CarriedEntry entry, out string? within)
    {
        within = null;
        if (entry.Type is not INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Interface } named || entry.Type.SpecialType == SpecialType.System_String || CarriedTypes.Collection(entry.Type)
            || (named.IsRecord && (!_selected.ContainsKey(entry.Name) || Code.Of(entry.Type, null, out _) is not null)))
        {
            return null;
        }

        var item = CarriedCode.Name(entry.Type);
        var lists = entries.Where(candidate => candidate.Kind is CarriedKind.Value or CarriedKind.Items && CarriedTypes.Item(candidate.Type) is { } held && CarriedCode.Name(held) == item).ToList();
        foreach (var property in Readable(owner).Where(property => lists.TrueForAll(list => list.Name != property.Name) && CarriedTypes.Item(property.Type) is { } held && CarriedCode.Name(held) == item))
        {
            lists.Add(new CarriedEntry(property.Name, property.Type, new CarriedSlot(property.Name, false, null), CarriedKind.Value, property));
        }

        if (_selected.TryGetValue(entry.Name, out var shown) && (Tree(owner, shown, named) ?? lists.FirstOrDefault(list => list.Name == shown) ?? Shared(shown, item)) is { } chosen)
        {
            return chosen;
        }

        if (lists.Count == 0 && !named.IsRecord && Nested(owner, item) is { } nested)
        {
            within = nested.Within;
            return nested.List;
        }

        return lists.Count == 1 ? lists[0] : null;
    }

    /// <summary>
    /// The list a selection over a tree's nodes refers to (a <c>TreeView</c> of rooms and their chores, its
    /// <c>SelectedItem</c> of their common base type): the list the XAML shows, whose items are of the selection's type or
    /// derive from it, with their children, a list of nodes the selection's type, or else the items' type, holds. Nothing
    /// when the items hold no children and are of the selection's own type, a plain list.
    /// </summary>
    private CarriedEntry? Tree(INamedTypeSymbol owner, string shown, INamedTypeSymbol selection)
    {
        if (Readable(owner).FirstOrDefault(property => property.Name == shown) is not { } list || CarriedTypes.Shape(list.Type) is null or CarriedShape.ImmutableArray
            || CarriedTypes.Item(list.Type) is not INamedTypeSymbol { TypeKind: TypeKind.Class } node || !_compilation.HasImplicitConversion(node, selection))
        {
            return null;
        }

        var children = Children(selection, selection) is { } shared ? "i." + shared
            : Children(node, selection) is { } own ? "(i as " + CarriedCode.Name(node) + ")?." + own
            : null;
        var same = CarriedCode.Name(node) == CarriedCode.Name(selection);
        return children is null && same
            ? null
            : new CarriedEntry(list.Name, list.Type, new CarriedSlot(list.Name, false, null), CarriedKind.Value, list) { Children = children };
    }

    /// <summary>The public list of <paramref name="type"/> whose items are nodes of the tree, of <paramref name="selection"/>'s type or derived from it.</summary>
    private string? Children(INamedTypeSymbol type, INamedTypeSymbol selection) =>
        Readable(type).FirstOrDefault(property => CarriedTypes.Shape(property.Type) is { } shape && shape != CarriedShape.ImmutableArray
            && CarriedTypes.Item(property.Type) is INamedTypeSymbol held && _compilation.HasImplicitConversion(held, selection))?.Name;

    /// <summary>The only list of the owner whose items, view models, each hold a list of <paramref name="item"/>, and that inner list's member.</summary>
    private static (CarriedEntry List, string Within)? Nested(INamedTypeSymbol owner, string item)
    {
        var found = new List<(CarriedEntry, string)>();
        foreach (var property in Readable(owner))
        {
            if (CarriedTypes.Item(property.Type) is not INamedTypeSymbol { TypeKind: TypeKind.Class, IsRecord: false } held || held.SpecialType == SpecialType.System_String)
            {
                continue;
            }

            foreach (var inner in Readable(held).Where(inner => CarriedTypes.Shape(inner.Type) != CarriedShape.ImmutableArray && CarriedTypes.Item(inner.Type) is { } cell && CarriedCode.Name(cell) == item))
            {
                found.Add((new CarriedEntry(property.Name, property.Type, new CarriedSlot(property.Name, false, null), CarriedKind.Value, property), inner.Name));
            }
        }

        return found.Count == 1 ? found[0] : null;
    }

    /// <summary>A static list of the items, as an <c>{x:Static}</c> names it (<c>global::App.Sort.All</c>), or nothing when it names none.</summary>
    private CarriedEntry? Shared(string shown, string item)
    {
        var dot = shown.LastIndexOf('.');
        if (!shown.StartsWith("global::", StringComparison.Ordinal) || dot < 0
            || _compilation.GetTypeByMetadataName(shown.Substring(8, dot - 8)) is not { } type)
        {
            return null;
        }

        var member = type.GetMembers(shown.Substring(dot + 1)).FirstOrDefault(static member => member.IsStatic && member.DeclaredAccessibility == Accessibility.Public);
        var held = member switch
        {
            IPropertySymbol property => property.Type,
            IFieldSymbol field => field.Type,
            _ => null,
        };
        return held is not null && member is not null && CarriedTypes.Item(held) is { } of && CarriedCode.Name(of) == item
            ? new CarriedEntry(member.Name, held, new CarriedSlot(member.Name, false, null), CarriedKind.Value, member) { Static = shown }
            : null;
    }

    private static IEnumerable<IPropertySymbol> Readable(INamedTypeSymbol owner)
    {
        for (var current = owner; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            foreach (var property in current.GetMembers().OfType<IPropertySymbol>().Where(static property => !property.IsStatic && !property.IsIndexer && property.GetMethod is { DeclaredAccessibility: Accessibility.Public }))
            {
                yield return property;
            }
        }
    }

    /// <summary>The key of a list's items: <c>a:Web.ItemKey</c> on a list the XAML binds to it, or the items' <c>Id</c>, as code of an item <c>i</c>; nothing for items that are not view models or have neither.</summary>
    private string? Key(CarriedEntry list)
    {
        if (CarriedTypes.Item(list.Type) is not INamedTypeSymbol { TypeKind: TypeKind.Class } item || item.SpecialType == SpecialType.System_String)
        {
            return null;
        }

        var path = _keys.TryGetValue(list.Name, out var named) ? named : "Id";
        var segments = path.Split('.');
        ITypeSymbol current = item;
        foreach (var segment in segments)
        {
            if (Readable((INamedTypeSymbol)current).FirstOrDefault(property => property.Name == segment) is not { } property || property.Type is not INamedTypeSymbol next)
            {
                return null;
            }

            current = next;
        }

        return Code.Of(current, null, out _) is { Fill: false, Collection: false } codec ? "C" + codec.Id + "(i." + string.Join("?.", segments) + ")" : null;
    }

    private string? Reach(IReadOnlyList<CarriedEntry> chain, out string owner)
    {
        owner = "o0";
        var code = new System.Text.StringBuilder();
        for (var index = 0; index < chain.Count; index++)
        {
            if (CarriedLeaf.Read(Code, chain[index], owner) is not { } read)
            {
                return null;
            }

            var next = "o" + (index + 1).ToString(CultureInfo.InvariantCulture);
            code.Append("var ").Append(next).Append(" = ").Append(read).Append("; if (").Append(next).Append(" == null) return {NONE}; ");
            owner = next;
        }

        return code.ToString();
    }

    private void Report(CarriedEntry entry, string why, Location? at)
    {
        var symbol = entry.Symbol;
        var owner = symbol.ContainingType;
        if (!CarriedTypes.Data(entry.Type, type => _state.Read(type)) || !_reported.Add(owner.ToDisplayString() + "." + entry.Name))
        {
            return;
        }

        var location = Source(symbol) ?? at ?? Location.None;
        _output.ReportDiagnostic(Diagnostic.Create(Diagnostics.UncarriedState, location, owner.Name + "." + entry.Name, entry.Type.ToDisplayString(), why, entry.Name));
    }

    /// <summary>Where a member is declared, as a location in its file the diagnostic can name whatever compilation the file belongs to.</summary>
    private static Location? Source(ISymbol symbol) =>
        symbol.Locations.FirstOrDefault(static location => location.IsInSource) is { SourceTree: { } tree } location
            ? Location.Create(tree.FilePath, location.SourceSpan, location.GetLineSpan().Span)
            : null;

    private static string Last(string path) => path.Substring(path.LastIndexOf('.') + 1);

    /// <summary>The key each list's items take from <c>a:Web.ItemKey</c>, by the member the list's <c>ItemsSource</c> binds (its last segment).</summary>
    private static Dictionary<string, string> Keys(XElement root)
    {
        var keys = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var element in root.DescendantsAndSelf())
        {
            if (element.Attribute(XName.Get("Web.ItemKey", KeptMembers.AiorosNamespace))?.Value.Trim() is { Length: > 0 } key
                && element.Attribute("ItemsSource")?.Value is { } source && XamlPage.Path(source) is { } path)
            {
                keys[Last(path)] = key;
            }
        }

        return keys;
    }

    /// <summary>The list each member is the selection of, by the member a list's <c>SelectedItem</c> binds and the one its <c>ItemsSource</c> binds.</summary>
    private static Dictionary<string, string> Selections(XElement root)
    {
        var selected = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var element in root.DescendantsAndSelf())
        {
            if (element.Attribute("SelectedItem")?.Value is { } item && XamlPage.Path(item) is { } chosen
                && element.Attribute("ItemsSource")?.Value is { } source && (XamlPage.StaticMember(element, source) ?? (XamlPage.Path(source) is { } list ? Last(list) : null)) is { } shown)
            {
                selected[Last(chosen)] = shown;
            }
        }

        return selected;
    }
}

/// <summary>What a member's change hooks build: siblings the page carries, by path, and whether they also write state it never carries.</summary>
internal sealed class CarriedReplay(bool always, IReadOnlyList<string> builds)
{
    public bool Always { get; } = always;

    public IReadOnlyList<string> Builds { get; } = builds;
}
