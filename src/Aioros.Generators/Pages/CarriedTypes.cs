using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Pages;

/// <summary>The shapes of the collections a page carries, and which a get-only member's list is refilled in place.</summary>
internal static class CarriedTypes
{
    /// <summary>How types are named in the generated code: fully qualified, with no nullable reference annotation, which its file leaves off.</summary>
    public static readonly SymbolDisplayFormat Format = SymbolDisplayFormat.FullyQualifiedFormat
        .RemoveMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    private static readonly Dictionary<string, CarriedShape> Shapes = new(StringComparer.Ordinal)
    {
        ["System.Collections.Generic.List<T>"] = CarriedShape.List,
        ["System.Collections.Generic.HashSet<T>"] = CarriedShape.Set,
        ["System.Collections.Generic.Stack<T>"] = CarriedShape.Stack,
        ["System.Collections.Generic.Queue<T>"] = CarriedShape.Queue,
        ["System.Collections.Generic.SortedSet<T>"] = CarriedShape.SortedSet,
        ["System.Collections.Generic.LinkedList<T>"] = CarriedShape.LinkedList,
        ["System.Collections.Generic.SortedDictionary<TKey, TValue>"] = CarriedShape.SortedDictionary,
        ["System.Collections.ObjectModel.ObservableCollection<T>"] = CarriedShape.Observable,
        ["System.Collections.Immutable.ImmutableArray<T>"] = CarriedShape.ImmutableArray,
        ["System.Collections.Immutable.ImmutableList<T>"] = CarriedShape.ImmutableList,
        ["System.Collections.Immutable.ImmutableHashSet<T>"] = CarriedShape.ImmutableSet,
        ["System.Collections.Generic.IEnumerable<T>"] = CarriedShape.Sequence,
        ["System.Collections.Generic.IReadOnlyList<T>"] = CarriedShape.Sequence,
        ["System.Collections.Generic.IReadOnlyCollection<T>"] = CarriedShape.Sequence,
        ["System.Collections.Generic.IList<T>"] = CarriedShape.Sequence,
        ["System.Collections.Generic.ICollection<T>"] = CarriedShape.Sequence,
        ["System.Collections.Generic.ISet<T>"] = CarriedShape.Set,
        ["System.Collections.Generic.IReadOnlySet<T>"] = CarriedShape.Set,
        ["System.Collections.Generic.Dictionary<TKey, TValue>"] = CarriedShape.Dictionary,
        ["System.Collections.Generic.IDictionary<TKey, TValue>"] = CarriedShape.Dictionary,
        ["System.Collections.Generic.IReadOnlyDictionary<TKey, TValue>"] = CarriedShape.Dictionary,
        ["System.Collections.Immutable.ImmutableDictionary<TKey, TValue>"] = CarriedShape.ImmutableDictionary,
        ["System.Collections.Immutable.IImmutableDictionary<TKey, TValue>"] = CarriedShape.ImmutableDictionary,
    };

    /// <summary>The shape of a collection type, or nothing for another type; an array's is <see cref="CarriedShape.Array"/>.</summary>
    public static CarriedShape? Shape(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol { Rank: 1 } => CarriedShape.Array,
        INamedTypeSymbol { IsGenericType: true } named when Shapes.TryGetValue(named.OriginalDefinition.ToDisplayString(), out var shape) => shape,
        _ => null,
    };

    /// <summary>Whether the type is a collection the web carries the items of.</summary>
    public static bool Collection(ITypeSymbol type) => Shape(type) is not null;

    /// <summary>The type of a collection's items, or nothing for another type or a dictionary.</summary>
    public static ITypeSymbol? Item(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol { Rank: 1 } array => array.ElementType,
        INamedTypeSymbol { TypeArguments.Length: 1 } named when Shape(type) is not null => named.TypeArguments[0],
        _ => null,
    };

    /// <summary>
    /// Whether a get-only member holding the type is refilled in place: a stack, a queue, or a list, a set, a linked list,
    /// an observable collection or a dictionary that is a collection of its items, cleared and added to (GENERATOR-696).
    /// </summary>
    public static bool Refillable(ITypeSymbol type) => type is INamedTypeSymbol named && Shape(named) switch
    {
        CarriedShape.Stack or CarriedShape.Queue => true,
        CarriedShape.List or CarriedShape.Set or CarriedShape.SortedSet or CarriedShape.LinkedList or CarriedShape.Observable or CarriedShape.Dictionary or CarriedShape.SortedDictionary =>
            named.AllInterfaces.Prepend(named).Any(static face => face.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_ICollection_T),
        _ => false,
    };

    /// <summary>Whether a shape is a dictionary's, carried as its entries.</summary>
    public static bool Keyed(CarriedShape shape) => shape is CarriedShape.Dictionary or CarriedShape.SortedDictionary or CarriedShape.ImmutableDictionary;

    /// <summary>The code that builds a collection of the shape from <paramref name="items"/>, a list or an immutable array of the items, or a dictionary of the entries.</summary>
    public static string Build(CarriedShape shape, string type, string item, string items) => shape switch
    {
        CarriedShape.Array => "global::System.Linq.Enumerable.ToArray(" + items + ")",
        CarriedShape.List or CarriedShape.Sequence => "new global::System.Collections.Generic.List<" + item + ">(" + items + ")",
        CarriedShape.Set => "new global::System.Collections.Generic.HashSet<" + item + ">(" + items + ")",
        CarriedShape.Observable => "new global::System.Collections.ObjectModel.ObservableCollection<" + item + ">(" + items + ")",
        CarriedShape.Stack => "new global::System.Collections.Generic.Stack<" + item + ">(global::System.Linq.Enumerable.Reverse(" + items + "))",
        CarriedShape.Queue => "new global::System.Collections.Generic.Queue<" + item + ">(" + items + ")",
        CarriedShape.SortedSet => "new global::System.Collections.Generic.SortedSet<" + item + ">(" + items + ")",
        CarriedShape.LinkedList => "new global::System.Collections.Generic.LinkedList<" + item + ">(" + items + ")",
        CarriedShape.SortedDictionary => "new " + type + "(" + items + ")",
        CarriedShape.ImmutableArray => "global::System.Collections.Immutable.ImmutableArray.CreateRange(" + items + ")",
        CarriedShape.ImmutableList => "global::System.Collections.Immutable.ImmutableList.CreateRange(" + items + ")",
        CarriedShape.ImmutableSet => "global::System.Collections.Immutable.ImmutableHashSet.CreateRange(" + items + ")",
        CarriedShape.ImmutableDictionary => "global::System.Collections.Immutable.ImmutableDictionary.CreateRange(" + items + ")",
        _ => items,
    };

    /// <summary>
    /// Whether a type the web cannot carry is data a developer would expect it to: a type of the app's or its projects'
    /// sources, a collection, a dictionary or a tuple, or a value of Avalonia's; a service, a command, a task, a timer, a
    /// delegate or another object of a framework is created again with the model, as a model created anew has it.
    /// </summary>
    public static bool Data(ITypeSymbol type, Func<INamedTypeSymbol, bool> declared) => type switch
    {
        IArrayTypeSymbol array => Data(array.ElementType, declared) || Plain(array.ElementType),
        INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable => Data(nullable.TypeArguments[0], declared),
        INamedTypeSymbol { IsTupleType: true } => true,
        INamedTypeSymbol { TypeKind: TypeKind.Delegate } => false,
        INamedTypeSymbol named when Shape(named) is not null || Dictionary(named) || Sequence(named) => named.TypeArguments.Any(argument => Data(argument, declared) || Plain(argument)),
        INamedTypeSymbol named when declared(named) => true,
        INamedTypeSymbol named => named.IsValueType && named.ContainingNamespace?.ToDisplayString() is { } space && space.StartsWith("Avalonia", StringComparison.Ordinal),
        _ => false,
    };

    /// <summary>Whether the type is a generic collection of any kind: one that enumerates its items as <c>IEnumerable&lt;T&gt;</c>, or a type of <c>System.Collections</c> (a priority queue).</summary>
    public static bool Sequence(ITypeSymbol type) =>
        type is INamedTypeSymbol { IsGenericType: true } named
        && (named.AllInterfaces.Prepend(named).Any(static face => face.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T)
            || named.ContainingNamespace?.ToDisplayString().StartsWith("System.Collections", StringComparison.Ordinal) == true);

    private static bool Plain(ITypeSymbol type) => type.SpecialType is not SpecialType.None || type.TypeKind == TypeKind.Enum;

    private static bool Dictionary(INamedTypeSymbol named) =>
        named.IsGenericType && named.TypeArguments.Length == 2 && named.AllInterfaces.Prepend(named).Any(face => face.OriginalDefinition.ToDisplayString() is "System.Collections.Generic.IDictionary<TKey, TValue>" or "System.Collections.Generic.IReadOnlyDictionary<TKey, TValue>");
}

/// <summary>The shape of a collection a page carries, which says how it is built again from its items.</summary>
internal enum CarriedShape
{
    Array,
    List,
    Set,
    Observable,
    Stack,
    Queue,
    SortedSet,
    LinkedList,
    SortedDictionary,
    ImmutableArray,
    ImmutableList,
    ImmutableSet,
    Sequence,
    Dictionary,
    ImmutableDictionary,
}
