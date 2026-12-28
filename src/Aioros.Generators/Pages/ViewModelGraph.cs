using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Pages;

/// <summary>
/// The view-model graph the pages' models can hold, found at build time from their <c>x:DataType</c>s (decision "The
/// framework snapshots a page's view-model graph"): every type an object reachable from them can be, closed over the
/// compilation, with each of its instance fields (private ones, compiler backing fields and captured primary constructor
/// parameters included) and how its value is held. Collections of every kind, records, tuples, dictionaries and the
/// concrete types of an abstract member are in the graph; what runs the model (services and other given objects,
/// delegates, commands, tasks, observables, framework objects) is kept as the model built anew has it.
/// </summary>
internal sealed class ViewModelGraph(Compilation compilation, ReferencedProjects? referenced, Func<INamedTypeSymbol, string, bool> kept, Func<ITypeSymbol, bool> service, CancellationToken cancellationToken)
{
    private readonly Dictionary<string, ValueShape> _shapes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, GraphType> _types = new(StringComparer.Ordinal);
    private readonly List<GraphType> _ordered = [];
    private readonly Dictionary<string, ChangeHooks> _hooks = new(StringComparer.Ordinal);
    private readonly Dictionary<string, StateWrites> _writes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<INamedTypeSymbol>> _concrete = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> _data = new(StringComparer.Ordinal);
    private readonly HashSet<string> _probing = new(StringComparer.Ordinal);
    private HashSet<string>? _shared;
    private Compilation? _imported;
    private int _next;

    /// <summary>The graph's types, in the order their indices give.</summary>
    public IReadOnlyList<GraphType> Types => _ordered;

    /// <summary>The value shapes found, by id.</summary>
    public IEnumerable<ValueShape> Shapes => _shapes.Values.OrderBy(static shape => shape.Id);

    /// <summary>The shape of a model's declared type, a reference to the graph's objects, or nothing when the graph cannot hold it.</summary>
    public ValueShape? Root(INamedTypeSymbol model) => Of(model) is { Kind: HeldAs.Node } shape ? shape : null;

    /// <summary>The shape a value of <paramref name="type"/> is held in.</summary>
    public ValueShape Of(ITypeSymbol type)
    {
        var name = GraphTypes.Name(type);
        if (_shapes.TryGetValue(name, out var found))
        {
            return found;
        }

        if (Scalar(type, name) is { } scalar)
        {
            return _shapes[name] = scalar;
        }

        var shape = Classify(type, name);
        _shapes[name] = shape;
        Complete(shape, type);
        return shape;
    }

    /// <summary>The type as its own project's sources declare it: the app's symbol, or the one in a referenced project's compilation.</summary>
    public INamedTypeSymbol Source(INamedTypeSymbol type)
    {
        if (type.DeclaringSyntaxReferences.Length > 0 || referenced is null || type.ContainingAssembly is not { } assembly || !referenced.Builds(assembly.Name))
        {
            return type;
        }

        return referenced.Compilation(assembly.Name, cancellationToken)?.GetTypeByMetadataName(Metadata(type.OriginalDefinition)) ?? type;
    }

    /// <summary>What the change hooks of a type its sources declare write.</summary>
    public ChangeHooks Hooks(INamedTypeSymbol type) => Cached(_hooks, type, source => ChangeHooks.Of(source, Owning));

    /// <summary>What a type's own code writes after an instance is built.</summary>
    public StateWrites Writes(INamedTypeSymbol type) => Cached(_writes, type, source => StateWrites.Of(source, Owning));

    /// <summary>The compilation that binds a tree: the app's or a referenced project's.</summary>
    public Compilation? Owning(SyntaxTree tree) =>
        compilation.ContainsSyntaxTree(tree) ? compilation : referenced?.Owning(tree);

    /// <summary>Whether a type is the app's, or a referenced project's whose sources the build reads.</summary>
    public bool Own(INamedTypeSymbol type) =>
        Source(type).DeclaringSyntaxReferences.Length > 0 && type.ContainingAssembly is { } assembly
        && (SymbolEqualityComparer.Default.Equals(assembly, compilation.Assembly) || referenced?.Builds(assembly.Name) == true);

    private T Cached<T>(Dictionary<string, T> cache, INamedTypeSymbol type, Func<INamedTypeSymbol, T> build)
    {
        var name = type.OriginalDefinition.ToDisplayString();
        if (!cache.TryGetValue(name, out var found))
        {
            cache[name] = found = build(Source(type));
        }

        return found;
    }

    private ValueShape? Scalar(ITypeSymbol type, string name)
    {
        if (GraphTypes.Scalar(type) is { } scalar)
        {
            return new ValueShape(_next++, HeldAs.Text, name) { Format = scalar.Format, Parse = scalar.Parse };
        }

        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable && Of(nullable.TypeArguments[0]) is { Kind: HeldAs.Text or HeldAs.Group or HeldAs.Pair or HeldAs.Items } inner)
        {
            return new ValueShape(_next++, HeldAs.Nullable, name) { Inner = inner };
        }

        return null;
    }

    private ValueShape Classify(ITypeSymbol type, string name)
    {
        if (type is IArrayTypeSymbol array)
        {
            return array.Rank == 1 ? new ValueShape(_next++, HeldAs.Node, name) : Keep(name, "a multi-dimensional array has no items the web reads back in order; hold a jagged array or a list");
        }

        if (type.SpecialType == SpecialType.System_Object)
        {
            return new ValueShape(_next++, HeldAs.Node, name) { Open = true };
        }

        if (Opaque(type) || type is not INamedTypeSymbol named)
        {
            return Keep(name);
        }

        return Named(named, name);
    }

    private ValueShape Named(INamedTypeSymbol named, string name)
    {
        if (!Accessible(named))
        {
            return Keep(name, Own(named) ? "its type is not public, so the app's generated code cannot name it" : null);
        }

        if (!Own(named) || GraphTypes.Framework(named))
        {
            return Library(named, name);
        }

        return named.IsGenericType ? Keep(name, "its type is generic, which the graph does not carry") : named.IsValueType ? Struct(named, name) : new ValueShape(_next++, HeldAs.Node, name);
    }

    private ValueShape Library(INamedTypeSymbol named, string name)
    {
        var original = named.OriginalDefinition.ToDisplayString();
        if (named.IsTupleType)
        {
            var tuple = new ValueShape(_next++, HeldAs.Group, name);
            foreach (var element in named.TupleElements)
            {
                tuple.Members.Add(("c." + element.Name, "ref c." + element.Name, Of(element.Type)));
            }

            return tuple;
        }

        if (original == "System.Collections.Generic.KeyValuePair<TKey, TValue>")
        {
            return new ValueShape(_next++, HeldAs.Pair, name) { Pair = (Of(named.TypeArguments[0]), Of(named.TypeArguments[1])) };
        }

        if (original == "System.Collections.Immutable.ImmutableArray<T>")
        {
            return new ValueShape(_next++, HeldAs.Items, name) { Inner = Of(named.TypeArguments[0]) };
        }

        if (GraphTypes.Environment(named))
        {
            return Keep(name, named.IsValueType && named.ContainingNamespace?.ToDisplayString().StartsWith("Avalonia", StringComparison.Ordinal) == true ? "it is an Avalonia value the snapshot does not write as text" : null);
        }

        return Collection(named) || Data(named) ? new ValueShape(_next++, HeldAs.Node, name) : Keep(name);
    }

    /// <summary>
    /// The library's type as its assembly's metadata declares it, private members included (a reference compiled as an
    /// implementation, as a NuGet package's <c>lib</c> folder holds it), or nothing when the build cannot read it.
    /// </summary>
    public INamedTypeSymbol? Imported(INamedTypeSymbol type)
    {
        _imported ??= compilation.WithOptions(compilation.Options.WithMetadataImportOptions(MetadataImportOptions.All));
        return Find(_imported, type.OriginalDefinition);
    }

    /// <summary>A type of the metadata <see cref="Imported"/> reads, as the app's compilation names it, or nothing for one the app cannot name.</summary>
    public ITypeSymbol? Mapped(ITypeSymbol type)
    {
        switch (type)
        {
            case IArrayTypeSymbol array:
                return Mapped(array.ElementType) is { } element ? compilation.CreateArrayTypeSymbol(element, array.Rank) : null;
            case INamedTypeSymbol { IsGenericType: false, SpecialType: not SpecialType.None } special:
                return compilation.GetSpecialType(special.SpecialType);
            case INamedTypeSymbol named when Find(compilation, named.OriginalDefinition) is { } found:
                if (!named.IsGenericType)
                {
                    return found;
                }

                var arguments = named.TypeArguments.Select(Mapped).ToList();
                return arguments.TrueForAll(static argument => argument is not null) ? found.Construct([.. arguments!]) : null;
            default:
                return null;
        }
    }

    private static INamedTypeSymbol? Find(Compilation within, INamedTypeSymbol type) =>
        type.ContainingAssembly is { } assembly
            ? within.GetTypesByMetadataName(Metadata(type)).FirstOrDefault(found => found.ContainingAssembly?.Identity.Equals(assembly.Identity) == true)
            : null;

    /// <summary>
    /// Whether a library's class is data the graph holds by its public properties, as System.Text.Json reads a type it has
    /// no converter for: a public, concrete, non-generic class that runs nothing and is only its properties (no public
    /// method of its own but equality, text and deconstruction), whose public constructor takes a public property of the
    /// same name and type for each of its parameters, and every one of whose properties it is built from or can set holds
    /// a value the graph holds (<c>ValidationResult</c>'s message and member names).
    /// </summary>
    private bool Data(INamedTypeSymbol named)
    {
        var name = named.ToDisplayString();
        if (_data.TryGetValue(name, out var found))
        {
            return found;
        }

        if (!_probing.Add(name))
        {
            return true;
        }

        var data = named is { TypeKind: TypeKind.Class, IsAbstract: false, IsStatic: false, IsGenericType: false } && Accessible(named) && !GraphTypes.Environment(named) && Plain(named)
            && Members(named) is { Parts.Count: > 0 } built && built.Parts.TrueForAll(part => Holdable(part.Type));
        _probing.Remove(name);
        _data[name] = data;
        return data;
    }

    /// <summary>A library data class's parts, its chosen constructor's first, and how many that constructor takes.</summary>
    private static (List<IPropertySymbol> Parts, int Constructed)? Members(INamedTypeSymbol named)
    {
        var properties = Chain(named).SelectMany(static type => type.GetMembers().OfType<IPropertySymbol>())
            .Where(static property => property is { IsStatic: false, IsIndexer: false, DeclaredAccessibility: Accessibility.Public, GetMethod.DeclaredAccessibility: Accessibility.Public })
            .GroupBy(static property => property.Name, StringComparer.Ordinal).Select(static group => group.First()).ToList();
        var constructor = named.InstanceConstructors.Where(static constructor => constructor.DeclaredAccessibility == Accessibility.Public)
            .Select(constructor => (constructor, Taken: constructor.Parameters.Select(parameter => properties.Find(property => string.Equals(property.Name, parameter.Name, StringComparison.OrdinalIgnoreCase)
                && SymbolEqualityComparer.Default.Equals(property.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated), parameter.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated)))).ToList()))
            .Where(static candidate => candidate.Taken.TrueForAll(static property => property is not null))
            .OrderByDescending(static candidate => candidate.Taken.Count).FirstOrDefault();
        if (constructor.constructor is null)
        {
            return null;
        }

        var taken = constructor.Taken.OfType<IPropertySymbol>().ToList();
        var set = properties.Where(property => !taken.Contains(property, SymbolEqualityComparer.Default) && property.SetMethod is { IsInitOnly: false, DeclaredAccessibility: Accessibility.Public });
        return ([.. taken, .. set], taken.Count);
    }

    private static bool Plain(INamedTypeSymbol named) =>
        !Chain(named).SelectMany(static type => type.GetMembers().OfType<IMethodSymbol>())
            .Any(static method => method is { IsStatic: false, MethodKind: MethodKind.Ordinary, DeclaredAccessibility: Accessibility.Public } && method.Name is not ("Equals" or "GetHashCode" or "ToString" or "Deconstruct"));

    private static IEnumerable<INamedTypeSymbol> Chain(INamedTypeSymbol type)
    {
        for (var current = type; current is { SpecialType: SpecialType.None }; current = current.BaseType)
        {
            yield return current;
        }
    }

    /// <summary>Whether the graph holds a value of the type: a scalar, an object of the app's, a library's data, or a collection of them.</summary>
    private bool Holdable(ITypeSymbol type)
    {
        if (GraphTypes.Scalar(type) is not null)
        {
            return true;
        }

        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
        {
            return Holdable(nullable.TypeArguments[0]);
        }

        if (type is IArrayTypeSymbol { Rank: 1 } array)
        {
            return Holdable(array.ElementType);
        }

        if (type is not INamedTypeSymbol named || !Accessible(named) || GraphTypes.Environment(named))
        {
            return false;
        }

        if (Own(named))
        {
            return !named.IsGenericType;
        }

        return Map(named) is { } map ? Holdable(map.Key) && Holdable(map.Value) : Element(named) is { } element ? Holdable(element) : Data(named);
    }

    private void Complete(ValueShape shape, ITypeSymbol type)
    {
        if (shape.Kind != HeldAs.Node || shape.Open)
        {
            return;
        }

        if (type is IArrayTypeSymbol array)
        {
            if (Items(array.ElementType) is { } item)
            {
                shape.Nodes.Add(Register(array, ItemsKind.Array, item, null));
            }

            return;
        }

        var named = (INamedTypeSymbol)type;
        if (Own(named))
        {
            foreach (var concrete in Concrete(named))
            {
                shape.Nodes.Add(Object(concrete));
            }

            return;
        }

        if (!Collection(named) && Data(named))
        {
            shape.Nodes.Add(LibraryData(named));
            return;
        }

        Collections(shape, named);
    }

    private void Collections(ValueShape shape, INamedTypeSymbol named)
    {
        var map = Map(named);
        var element = map is null ? Element(named) : null;
        var item = map is { } entry ? Entry(entry.Key, entry.Value) : element is not null ? Items(element) : null;
        if (item is null)
        {
            shape.Why = Unheld(map, element);
            return;
        }

        foreach (var (metadata, kind) in map is null ? GraphTypes.Sequences : GraphTypes.Maps)
        {
            if (Candidate(named, metadata, element, map) is { } candidate)
            {
                shape.Nodes.Add(Register(candidate, kind, item, Built(metadata, element is null ? null : GraphTypes.Name(element), map)));
            }
        }

        if (named.TypeKind == TypeKind.Interface)
        {
            if (map is null && compilation.HasImplicitConversion(compilation.CreateArrayTypeSymbol(element!), named))
            {
                shape.Nodes.Add(Register(compilation.CreateArrayTypeSymbol(element!), ItemsKind.Array, item, null));
            }

            shape.Fallback = Fallback(named, element, map);
        }
        else if (shape.Nodes.Count == 0 && named is { IsAbstract: false, TypeKind: TypeKind.Class } && named.InstanceConstructors.Any(static constructor => constructor is { Parameters.Length: 0, DeclaredAccessibility: Accessibility.Public })
            && named.AllInterfaces.Any(static face => face.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_ICollection_T))
        {
            shape.Nodes.Add(Register(named, ItemsKind.Collection, item, null));
        }
    }

    private INamedTypeSymbol? Candidate(INamedTypeSymbol named, string metadata, ITypeSymbol? element, (ITypeSymbol Key, ITypeSymbol Value)? map)
    {
        if (compilation.GetTypeByMetadataName(metadata) is not { } open)
        {
            return null;
        }

        var candidate = map is { } pair ? open.Construct(pair.Key, pair.Value) : open.Construct(element!);
        return SymbolEqualityComparer.Default.Equals(candidate, named.WithNullableAnnotation(NullableAnnotation.NotAnnotated)) || (named.TypeKind == TypeKind.Interface && compilation.HasImplicitConversion(candidate, named))
            ? candidate
            : null;
    }

    private (GraphType, string)? Fallback(INamedTypeSymbol named, ITypeSymbol? element, (ITypeSymbol Key, ITypeSymbol Value)? map)
    {
        var target = map is { } pair
            ? compilation.GetTypeByMetadataName("System.Collections.Generic.Dictionary`2")?.Construct(pair.Key, pair.Value)
            : compilation.GetTypeByMetadataName(Set(named) ? "System.Collections.Generic.HashSet`1" : "System.Collections.Generic.List`1")?.Construct(element!);
        if (target is null || !compilation.HasImplicitConversion(target, named))
        {
            return null;
        }

        var item = map is { } entry ? Entry(entry.Key, entry.Value)! : Items(element!)!;
        var name = "sequence of " + GraphTypes.Name(named);
        if (!_types.TryGetValue(name, out var type))
        {
            type = new GraphType(_ordered.Count, named, GraphTypes.Name(named)) { Items = ItemsKind.Built, Item = item, ItemType = map is null ? GraphTypes.Name(element!) : null, Build = "new " + GraphTypes.Name(target) + "(items)" };
            _types[name] = type;
            _ordered.Add(type);
        }

        var enumerable = map is { } keyed
            ? "global::System.Collections.Generic.IEnumerable<global::System.Collections.Generic.KeyValuePair<" + GraphTypes.Name(keyed.Key) + ", " + GraphTypes.Name(keyed.Value) + ">>"
            : "global::System.Collections.Generic.IEnumerable<" + GraphTypes.Name(element!) + ">";
        return (type, "v is " + enumerable);
    }

    private static string? Built(string metadata, string? item, (ITypeSymbol Key, ITypeSymbol Value)? map) => metadata switch
    {
        "System.Collections.Immutable.ImmutableList`1" => "global::System.Collections.Immutable.ImmutableList.CreateRange<" + item + ">(items)",
        "System.Collections.Immutable.ImmutableHashSet`1" => "global::System.Collections.Immutable.ImmutableHashSet.CreateRange<" + item + ">(items)",
        "System.Collections.Immutable.ImmutableSortedSet`1" => "global::System.Collections.Immutable.ImmutableSortedSet.CreateRange<" + item + ">(items)",
        "System.Collections.Immutable.ImmutableDictionary`2" => "global::System.Collections.Immutable.ImmutableDictionary.CreateRange(items)",
        "System.Collections.Immutable.ImmutableSortedDictionary`2" => "global::System.Collections.Immutable.ImmutableSortedDictionary.CreateRange(items)",
        "System.Collections.ObjectModel.ReadOnlyCollection`1" => "new global::System.Collections.ObjectModel.ReadOnlyCollection<" + item + ">(items)",
        "System.Collections.ObjectModel.ReadOnlyObservableCollection`1" => "new global::System.Collections.ObjectModel.ReadOnlyObservableCollection<" + item + ">(new global::System.Collections.ObjectModel.ObservableCollection<" + item + ">(items))",
        "System.Collections.ObjectModel.ReadOnlyDictionary`2" => "new global::System.Collections.ObjectModel.ReadOnlyDictionary<" + GraphTypes.Name(map!.Value.Key) + ", " + GraphTypes.Name(map.Value.Value) + ">(global::System.Linq.Enumerable.ToDictionary(items))",
        _ => null,
    };

    private GraphType Register(ITypeSymbol symbol, ItemsKind kind, ValueShape item, string? build)
    {
        var name = GraphTypes.Name(symbol);
        if (!_types.TryGetValue(name, out var type))
        {
            var items = kind == ItemsKind.Wrapper ? ItemsKind.Built : kind;
            var element = symbol is IArrayTypeSymbol array ? array.ElementType : ((INamedTypeSymbol)symbol).TypeArguments.Length == 1 ? ((INamedTypeSymbol)symbol).TypeArguments[0] : null;
            type = new GraphType(_ordered.Count, symbol, name) { Items = items, Item = item, ItemType = element is null ? null : GraphTypes.Name(element), Build = build };
            _types[name] = type;
            _ordered.Add(type);
        }

        return type;
    }

    private GraphType Object(INamedTypeSymbol concrete)
    {
        var name = GraphTypes.Name(concrete);
        if (_types.TryGetValue(name, out var type))
        {
            return type;
        }

        type = new GraphType(_ordered.Count, concrete, name) { Fields = [] };
        _types[name] = type;
        _ordered.Add(type);
        type.Create = GraphFields.Create(concrete, Source(concrete));
        foreach (var field in GraphFields.Of(this, concrete, kept, service))
        {
            type.Fields.Add(field);
        }

        foreach (var field in type.Fields)
        {
            field.Shape = field.Given && !field.Type.IsValueType && field.Type.SpecialType != SpecialType.System_String ? Keep(GraphTypes.Name(field.Type)) : Of(field.Type);
        }

        return type;
    }

    /// <summary>A library's data class, read by its public properties and built again through its public constructor.</summary>
    private GraphType LibraryData(INamedTypeSymbol named)
    {
        var name = GraphTypes.Name(named);
        if (_types.TryGetValue(name, out var type))
        {
            return type;
        }

        var (parts, constructed) = Members(named)!.Value;
        type = new GraphType(_ordered.Count, named, name) { Items = ItemsKind.Built, Parts = [], Constructed = constructed };
        _types[name] = type;
        _ordered.Add(type);
        foreach (var part in parts)
        {
            type.Parts.Add((part.Name, Of(part.Type)));
        }

        return type;
    }

    private ValueShape Struct(INamedTypeSymbol named, string name)
    {
        var shape = new ValueShape(_next++, HeldAs.Group, name) { Struct = true };
        _shapes[name] = shape;
        foreach (var field in GraphFields.Of(this, named, kept, service))
        {
            var accessor = "S" + shape.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) + "_" + shape.Members.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
            shape.Members.Add((accessor + "(ref c)", "ref " + accessor + "(ref c)", Of(field.Type)));
            StructFields.Add((shape, accessor, field));
        }

        return shape;
    }

    /// <summary>The fields of the structs the graph holds, each with the accessor that reaches it in a copy.</summary>
    public List<(ValueShape Shape, string Accessor, GraphField Field)> StructFields { get; } = [];

    private string? Unheld((ITypeSymbol Key, ITypeSymbol Value)? map, ITypeSymbol? element)
    {
        var held = map is { } pair ? new[] { pair.Key, pair.Value } : element is not null ? [element] : [];
        var unheld = held.Select(Of).Where(static part => part.Kind == HeldAs.Keep).ToList();
        return unheld.Count > 0 && unheld.TrueForAll(static part => part.Why is null) ? null : "its items are values the snapshot cannot hold";
    }

    private ValueShape? Items(ITypeSymbol element) => Of(element) is { Kind: not HeldAs.Keep } item ? item : null;

    private ValueShape? Entry(ITypeSymbol key, ITypeSymbol value)
    {
        var pair = compilation.GetTypeByMetadataName("System.Collections.Generic.KeyValuePair`2")?.Construct(key, value);
        return pair is not null && Of(key).Kind != HeldAs.Keep && Of(value).Kind != HeldAs.Keep ? Of(pair) : null;
    }

    private List<INamedTypeSymbol> Concrete(INamedTypeSymbol declared)
    {
        var key = declared.OriginalDefinition.ToDisplayString();
        if (!_concrete.TryGetValue(key, out var found))
        {
            var assemblies = new List<IAssemblySymbol> { compilation.Assembly };
            if (declared.ContainingAssembly is { } declaring && !SymbolEqualityComparer.Default.Equals(declaring, compilation.Assembly))
            {
                assemblies.Add(declaring);
            }

            found = [.. assemblies.SelectMany(static assembly => PageLoaders.Types(assembly.GlobalNamespace))
                .Where(type => type is { IsAbstract: false, IsStatic: false, IsGenericType: false, TypeKind: TypeKind.Class } && Accessible(type) && Derives(type, declared))
                .Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)
                .OrderBy(static type => Depth(type) * -1)
                .ThenBy(static type => type.ToDisplayString(), StringComparer.Ordinal)];
            _concrete[key] = found;
        }

        return found;
    }

    private static int Depth(INamedTypeSymbol type)
    {
        var depth = 0;
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            depth++;
        }

        return depth;
    }

    private static bool Derives(INamedTypeSymbol type, INamedTypeSymbol target) =>
        SymbolEqualityComparer.Default.Equals(type, target)
        || (target.TypeKind == TypeKind.Interface
            ? type.AllInterfaces.Any(face => SymbolEqualityComparer.Default.Equals(face, target))
            : Bases(type).Any(base_ => SymbolEqualityComparer.Default.Equals(base_, target)));

    private static IEnumerable<INamedTypeSymbol> Bases(INamedTypeSymbol type)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            yield return current;
        }
    }

    /// <summary>Whether the app's generated code can name the type.</summary>
    public bool Nameable(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => Nameable(array.ElementType),
        INamedTypeSymbol named => Accessible(named),
        _ => false,
    };

    /// <summary>Whether the app's static members hold instances of the type, so one at a model's place may be every request's.</summary>
    public bool Shared(GraphType type)
    {
        _shared ??= SharedTypes.Of(_ordered.Select(item => item.Symbol is INamedTypeSymbol named ? Source(named).ContainingAssembly : null).OfType<IAssemblySymbol>().Distinct<IAssemblySymbol>(SymbolEqualityComparer.Default));
        return _shared.Contains(type.Name);
    }

    /// <summary>
    /// Whether every field of an object type is read-only and its first base the app does not own is <c>object</c>, so
    /// nothing it holds can change once it is built (a record).
    /// </summary>
    public bool Immutable(GraphType type)
    {
        var foreign = type.Symbol.BaseType;
        while (foreign is not null && Own(foreign))
        {
            foreign = foreign.BaseType;
        }

        return type.Fields is { Count: > 0 } fields && fields.TrueForAll(static field => field.ReadOnly) && foreign?.SpecialType is null or SpecialType.System_Object;
    }

    private bool Accessible(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.ContainingType)
        {
            if (SymbolEqualityComparer.Default.Equals(current.ContainingAssembly, compilation.Assembly)
                ? !compilation.IsSymbolAccessibleWithin(current.OriginalDefinition, compilation.Assembly)
                : current.DeclaredAccessibility != Accessibility.Public)
            {
                return false;
            }
        }

        return type.TypeArguments.All(argument => argument is not INamedTypeSymbol argumentType || Accessible(argumentType));
    }

    private static bool Opaque(ITypeSymbol type) =>
        type.TypeKind is TypeKind.Delegate or TypeKind.Pointer or TypeKind.FunctionPointer or TypeKind.Dynamic or TypeKind.TypeParameter or TypeKind.Error || type.IsRefLikeType
        || type.SpecialType is SpecialType.System_Delegate or SpecialType.System_MulticastDelegate || Behavior(type);

    private static bool Behavior(ITypeSymbol type) =>
        type.AllInterfaces.Append(type as INamedTypeSymbol).OfType<INamedTypeSymbol>().Any(static face => face.OriginalDefinition.ToDisplayString() is "System.Windows.Input.ICommand" or "System.IObservable<T>" or "System.IObserver<T>")
        || type.ToDisplayString().StartsWith("System.Threading.Tasks.", StringComparison.Ordinal);

    private static bool Collection(INamedTypeSymbol named) => Element(named) is not null || Map(named) is not null;

    private static ITypeSymbol? Element(INamedTypeSymbol named) =>
        named.AllInterfaces.Prepend(named).FirstOrDefault(static face => face.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T) is { } enumerable
        && Map(named) is null
            ? enumerable.TypeArguments[0]
            : null;

    private static (ITypeSymbol Key, ITypeSymbol Value)? Map(INamedTypeSymbol named) =>
        named.AllInterfaces.Prepend(named).FirstOrDefault(static face => face.OriginalDefinition.ToDisplayString() is "System.Collections.Generic.IDictionary<TKey, TValue>" or "System.Collections.Generic.IReadOnlyDictionary<TKey, TValue>") is { } map
            ? (map.TypeArguments[0], map.TypeArguments[1])
            : null;

    private static bool Set(INamedTypeSymbol named) =>
        named.AllInterfaces.Prepend(named).Any(static face => face.OriginalDefinition.ToDisplayString() is "System.Collections.Generic.ISet<T>" or "System.Collections.Generic.IReadOnlySet<T>");

    private ValueShape Keep(string name, string? why = null) => new(_next++, HeldAs.Keep, name) { Why = why };

    private static string Metadata(INamedTypeSymbol type) =>
        type.ContainingType is { } outer ? Metadata(outer) + "+" + type.MetadataName
        : type.ContainingNamespace is { IsGlobalNamespace: false } space ? space.ToDisplayString() + "." + type.MetadataName
        : type.MetadataName;
}
