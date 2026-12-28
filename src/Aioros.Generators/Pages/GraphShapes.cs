using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Pages;

/// <summary>How a value of a declared type is held in a page's view-model snapshot.</summary>
internal enum HeldAs
{
    Keep,
    Text,
    Node,
    Group,
    Nullable,
    Pair,
    Items,
}

/// <summary>
/// How a value of one declared type is held in the snapshot of a page's view-model graph: kept as the model built anew
/// has it (a service, a command, what the web cannot carry), as invariant text, as a reference to an object of the graph
/// (its runtime type chosen among a closed set), or as a group of parts (a struct, a tuple, an entry, an immutable array).
/// </summary>
internal sealed class ValueShape(int id, HeldAs kind, string type)
{
    public int Id { get; } = id;

    public HeldAs Kind { get; } = kind;

    /// <summary>The declared type, as the generated code names it.</summary>
    public string Type { get; } = type;

    /// <summary>For text, the expression of the text of <c>v</c>.</summary>
    public string? Format { get; set; }

    /// <summary>For text, the expression that reads <c>s</c> into <c>out x</c>, or nothing for a string.</summary>
    public string? Parse { get; set; }

    /// <summary>Whether a node shape holds any object of the graph's types: a member declared <c>object</c>, which keeps the new model's value when it holds anything else.</summary>
    public bool Open { get; set; }

    /// <summary>For a reference, the graph's types an object's exact runtime type may be, in order.</summary>
    public List<GraphType> Nodes { get; } = [];

    /// <summary>For a reference, the graph's type of any other object of the declared collection interface, and the test for one.</summary>
    public (GraphType Type, string Test)? Fallback { get; set; }

    /// <summary>For a group, its parts: the expression that reads each from <c>c</c>, the one that refers to it in <c>c</c>, and its shape.</summary>
    public List<(string Read, string Ref, ValueShape Shape)> Members { get; } = [];

    /// <summary>For a group of a struct's own fields, the struct, whose fields are reached through accessors.</summary>
    public bool Struct { get; set; }

    /// <summary>For a nullable value, the value's shape; for an immutable array, its items'.</summary>
    public ValueShape? Inner { get; set; }

    /// <summary>For a key and value pair, the key's and the value's shapes.</summary>
    public (ValueShape Key, ValueShape Value)? Pair { get; set; }

    /// <summary>For a value kept because the web cannot carry it though it is data, why.</summary>
    public string? Why { get; set; }
}

/// <summary>How a collection of the graph is read, refilled and created again.</summary>
internal enum ItemsKind
{
    List,
    Observable,
    Collection,
    Stack,
    Queue,
    Map,
    Array,
    Built,
    Wrapper,
}

/// <summary>A type of a page's view-model graph: an object of the app's with its fields, or a collection with its items.</summary>
internal sealed class GraphType(int index, ITypeSymbol symbol, string name)
{
    public int Index { get; } = index;

    public ITypeSymbol Symbol { get; } = symbol;

    /// <summary>The type as the generated code names it.</summary>
    public string Name { get; } = name;

    /// <summary>For an object of the app's, its fields in order.</summary>
    public List<GraphField>? Fields { get; set; }

    /// <summary>For an object, the expression that creates one, or nothing for an abstract one.</summary>
    public string? Create { get; set; }

    /// <summary>For a collection, how it is refilled.</summary>
    public ItemsKind Items { get; set; }

    /// <summary>For a collection, its items' shape; for a dictionary, its entries' (a pair).</summary>
    public ValueShape? Item { get; set; }

    /// <summary>For a collection, its items' type as the generated code names it.</summary>
    public string? ItemType { get; set; }

    /// <summary>For an immutable collection, the expression that builds one from <c>items</c>.</summary>
    public string? Build { get; set; }

    /// <summary>For a library's data object, its parts: each public property it is read by and its shape, the constructor's first.</summary>
    public List<(string Property, ValueShape Shape)>? Parts { get; set; }

    /// <summary>For a library's data object, how many of its parts its public constructor takes, in order; the others are set after it.</summary>
    public int Constructed { get; set; }

    /// <summary>For an object, the type that gives the accessors their declared names, by field.</summary>
    public bool IsObject => Fields is not null;
}

/// <summary>
/// A field of an object of the graph: its name in metadata (an auto-property's <c>&lt;Name&gt;k__BackingField</c>, a
/// primary constructor's <c>&lt;name&gt;P</c>), the member a developer names it by (the property it stores, the property a
/// toolkit generates from it), the type that declares it, its shape, and the setter its change hooks run through.
/// </summary>
internal sealed class GraphField(string name, string member, INamedTypeSymbol declaring, ITypeSymbol type, ISymbol? symbol)
{
    public string Name { get; } = name;

    public string Member { get; } = member;

    public INamedTypeSymbol Declaring { get; } = declaring;

    public ITypeSymbol Type { get; } = type;

    /// <summary>The field's or the property's declaration, for diagnostics; nothing for a generated one.</summary>
    public ISymbol? Symbol { get; } = symbol;

    public ValueShape? Shape { get; set; }

    /// <summary>The property whose setter runs the member's change hooks, or nothing when it has none the code can call.</summary>
    public (string Name, bool Accessible)? Setter { get; set; }

    /// <summary>Whether the type's code only gives the field what it was handed (a service, the loaders' data), so the graph keeps it.</summary>
    public bool Given { get; set; }

    /// <summary>Whether a static member gives the field its value, an object every request shares.</summary>
    public bool Static { get; set; }

    /// <summary>Whether the field is given but a page names it in <c>a:Web.Keep</c>, so it is held on the pages that keep it and kept on the others.</summary>
    public bool Lent { get; set; }

    /// <summary>Whether the field is <c>readonly</c> (an <c>init</c> property's or a positional record's included).</summary>
    public bool ReadOnly { get; set; }

    /// <summary>What the app's code proves of the field's value (<see cref="CreatedMembers"/>): 1 an object created there, 2 its items too, 0 nothing.</summary>
    public byte Owns { get; set; }

    /// <summary>Whether the field is given and the graph walks what it holds, so the model's own members can name those objects by their places.</summary>
    public bool Walked { get; set; }

    /// <summary>Whether a library's base class declares the field, read from its assembly's metadata, so its change hooks are the library's.</summary>
    public bool Library { get; set; }
}

/// <summary>The collections, scalars and environment types the graph knows by name.</summary>
internal static class GraphTypes
{
    public static readonly SymbolDisplayFormat Format = SymbolDisplayFormat.FullyQualifiedFormat
        .RemoveMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    public const string Values = "global::Aioros.Pages.KeptValues";

    private static readonly HashSet<string> Parsable = new(StringComparer.Ordinal)
    {
        "System.DateOnly", "System.DateTimeOffset", "System.TimeOnly", "System.TimeSpan", "System.Guid", "System.Half", "System.Int128", "System.UInt128",
    };

    private static readonly HashSet<string> AvaloniaValues = new(StringComparer.Ordinal)
    {
        "Avalonia.Media.Color", "Avalonia.Point", "Avalonia.Size", "Avalonia.Rect", "Avalonia.Thickness", "Avalonia.Vector", "Avalonia.CornerRadius",
    };

    private static readonly string[] Environments =
    [
        "System.Threading", "System.Reactive", "ReactiveUI", "CommunityToolkit", "Avalonia", "Microsoft.Extensions", "System.Net", "System.IO", "System.Diagnostics", "DynamicData",
    ];

    /// <summary>The collections whose runtime type a reference to an interface may be, by metadata name, with how each is refilled.</summary>
    public static readonly (string Metadata, ItemsKind Kind)[] Sequences =
    [
        ("System.Collections.Generic.List`1", ItemsKind.List),
        ("System.Collections.ObjectModel.ObservableCollection`1", ItemsKind.Observable),
        ("System.Collections.Generic.HashSet`1", ItemsKind.Collection),
        ("System.Collections.Generic.SortedSet`1", ItemsKind.Collection),
        ("System.Collections.Generic.LinkedList`1", ItemsKind.Collection),
        ("System.Collections.Generic.Stack`1", ItemsKind.Stack),
        ("System.Collections.Generic.Queue`1", ItemsKind.Queue),
        ("System.Collections.Immutable.ImmutableList`1", ItemsKind.Built),
        ("System.Collections.Immutable.ImmutableHashSet`1", ItemsKind.Built),
        ("System.Collections.Immutable.ImmutableSortedSet`1", ItemsKind.Built),
        ("System.Collections.ObjectModel.ReadOnlyCollection`1", ItemsKind.Wrapper),
        ("System.Collections.ObjectModel.ReadOnlyObservableCollection`1", ItemsKind.Wrapper),
    ];

    /// <summary>The dictionaries whose runtime type a reference to a dictionary interface may be.</summary>
    public static readonly (string Metadata, ItemsKind Kind)[] Maps =
    [
        ("System.Collections.Generic.Dictionary`2", ItemsKind.Map),
        ("System.Collections.Generic.SortedDictionary`2", ItemsKind.Map),
        ("System.Collections.Immutable.ImmutableDictionary`2", ItemsKind.Built),
        ("System.Collections.Immutable.ImmutableSortedDictionary`2", ItemsKind.Built),
        ("System.Collections.ObjectModel.ReadOnlyDictionary`2", ItemsKind.Wrapper),
    ];

    /// <summary>The items' type of an array or of a generic collection of one type argument, or nothing for another type.</summary>
    public static ITypeSymbol? Item(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol { Rank: 1 } array => array.ElementType,
        INamedTypeSymbol { TypeArguments.Length: 1 } named when named.AllInterfaces.Prepend(named).Any(static face => face.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T) => named.TypeArguments[0],
        _ => null,
    };

    /// <summary>The name of a type in the generated code, fully qualified and without a nullable annotation.</summary>
    public static string Name(ITypeSymbol type) => type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(Format);

    /// <summary>The text shape's format and parse expressions for a scalar type, or nothing for another type.</summary>
    public static (string Format, string? Parse)? Scalar(ITypeSymbol type)
    {
        var name = Name(type);
        var display = type.ToDisplayString();
        if (type.SpecialType == SpecialType.System_String)
        {
            return ("v", null);
        }

        if (type.SpecialType == SpecialType.System_Boolean)
        {
            return (Values + ".Format(v)", Values + ".TryBool(s, out var x)");
        }

        if (type.TypeKind == TypeKind.Enum)
        {
            var flags = type.GetAttributes().Any(static attribute => attribute.AttributeClass?.ToDisplayString() == "System.FlagsAttribute");
            return (Values + ".Format(v)", Values + (flags ? ".TryFlags<" : ".TryEnum<") + name + ">(s, out var x)");
        }

        if (type.SpecialType is >= SpecialType.System_Char and <= SpecialType.System_Double or SpecialType.System_Decimal or SpecialType.System_DateTime || Parsable.Contains(display))
        {
            return (Values + ".Format(v)", Values + ".TryValue<" + name + ">(s, out var x)");
        }

        var parses = type.GetMembers("Parse").OfType<IMethodSymbol>().Any(static parse => parse is { IsStatic: true, Parameters.Length: 1 } && parse.Parameters[0].Type.SpecialType == SpecialType.System_String);
        return AvaloniaValues.Contains(display) && parses ? ("v.ToString()", "Parsed(() => " + name + ".Parse(s), out var x)") : null;
    }

    /// <summary>
    /// Whether a type is part of what runs the model rather than its data: a delegate, a command, a task, an observable, a
    /// disposable resource, or a type of a framework (threading, reactive streams, Avalonia's objects, the toolkits).
    /// </summary>
    public static bool Environment(ITypeSymbol type)
    {
        if (type.TypeKind is TypeKind.Delegate or TypeKind.Pointer or TypeKind.FunctionPointer or TypeKind.Dynamic or TypeKind.TypeParameter or TypeKind.Error || type.IsRefLikeType
            || type.SpecialType is SpecialType.System_Object or SpecialType.System_Delegate or SpecialType.System_MulticastDelegate)
        {
            return true;
        }

        var faces = type.AllInterfaces.Select(static face => face.OriginalDefinition.ToDisplayString()).Append(type.OriginalDefinition.ToDisplayString()).ToList();
        if (faces.Exists(static face => face is "System.Windows.Input.ICommand" or "System.IObservable<T>" or "System.IObserver<T>" or "System.IDisposable" or "System.IAsyncDisposable" or "System.IServiceProvider")
            || type.ToDisplayString().StartsWith("System.Threading.Tasks.", StringComparison.Ordinal))
        {
            return true;
        }

        return Framework(type);
    }

    /// <summary>Whether a type belongs to a framework's namespace (threading, reactive streams, Avalonia's objects, the toolkits), whose objects run the model.</summary>
    public static bool Framework(ITypeSymbol type)
    {
        var space = type.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        return !AvaloniaValues.Contains(type.ToDisplayString()) && Array.Exists(Environments, root => space == root || space.StartsWith(root + ".", StringComparison.Ordinal));
    }
}
