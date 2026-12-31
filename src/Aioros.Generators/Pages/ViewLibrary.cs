using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Pages;

/// <summary>
/// The members of the base library a view-only command may run (<see cref="ViewCommands"/>): those of its value types,
/// strings, culture and formatting, LINQ, spans and collections, which compute from what they are given and change at
/// most the collection or builder they run on, and CommunityToolkit's change notification. A collection's or a
/// builder's changing members run only on an object the visitor owns. Anything that reads the clock, chance, the
/// environment or a device, or reaches another process, is none of these.
/// </summary>
internal static class ViewLibrary
{
    private static readonly HashSet<string> Namespaces = new(StringComparer.Ordinal)
    {
        "System.Linq", "System.Collections.Generic", "System.Collections.ObjectModel", "System.Collections.Immutable", "System.Globalization", "System.Collections.Specialized",
    };

    private static readonly HashSet<string> Types = new(StringComparer.Ordinal)
    {
        "System.String", "System.Char", "System.Math", "System.MathF", "System.Convert", "System.Enum", "System.Object", "System.Nullable<T>", "System.Nullable", "System.TimeSpan",
        "System.DateTime", "System.DateTimeOffset", "System.DateOnly", "System.TimeOnly", "System.Guid", "System.Array", "System.MemoryExtensions", "System.Span<T>",
        "System.ReadOnlySpan<T>", "System.Index", "System.Range", "System.StringComparer", "System.Tuple", "System.FormattableString", "System.Text.StringBuilder",
        "System.Runtime.CompilerServices.DefaultInterpolatedStringHandler", "System.Text.StringBuilder.AppendInterpolatedStringHandler", "System.Decimal", "System.Boolean",
        "System.Byte", "System.SByte", "System.Int16", "System.UInt16", "System.Int32", "System.UInt32", "System.Int64", "System.UInt64", "System.Single", "System.Double",
        "System.IComparable<T>", "System.IEquatable<T>", "System.Collections.IEnumerable", "System.Collections.IEnumerator", "System.Collections.ICollection", "System.Collections.IList",
    };

    private static readonly HashSet<string> Nondeterministic = new(StringComparer.Ordinal) { "Now", "UtcNow", "Today", "NewGuid", "CreateVersion7" };

    private static readonly HashSet<string> Changing = new(StringComparer.Ordinal)
    {
        "Add", "AddRange", "Insert", "InsertRange", "Remove", "RemoveAt", "RemoveAll", "RemoveRange", "RemoveWhere", "Clear", "Move", "Sort", "Reverse", "Push", "Pop",
        "TryPop", "Enqueue", "Dequeue", "TryDequeue", "TryAdd", "TryRemove", "UnionWith", "ExceptWith", "IntersectWith", "SymmetricExceptWith", "Set_Item", "Fill", "Resize",
        "Copy", "CopyTo", "Append", "AppendLine", "AppendFormat", "AppendJoin", "Replace", "set_Item", "set_Length", "set_Capacity", "EnsureCapacity", "TrimExcess",
        "AddFirst", "AddLast", "AddBefore", "AddAfter", "RemoveFirst", "RemoveLast", "SetItem", "InsertItem", "RemoveItem", "ClearItems", "MoveItem",
    };

    /// <summary>Whether a library method may run in a view-only command, on a receiver the visitor owns or not; CommunityToolkit's change notification only on the visitor's own model, whose change handlers only change the view.</summary>
    public static bool Runs(IMethodSymbol method, bool owned, bool notifies)
    {
        var type = method.ContainingType;
        if (type is null || Nondeterministic.Contains(method.Name))
        {
            return false;
        }

        var space = type.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        if (space == "CommunityToolkit.Mvvm.ComponentModel")
        {
            return notifies && (method.Name.StartsWith("OnPropertyChang", StringComparison.Ordinal) || method.Name == "SetProperty");
        }

        if (space == "CommunityToolkit.Mvvm.Input")
        {
            return method.Name == "NotifyCanExecuteChanged";
        }

        if (!Holds(type))
        {
            return false;
        }

        return !Changes(method) || owned || type.SpecialType == SpecialType.System_String || (method.IsExtensionMethod && method.Name is "Append" or "Reverse");
    }

    /// <summary>Whether a library method changes the collection or builder it runs on, or the array it is given first.</summary>
    public static bool Changes(IMethodSymbol method) =>
        Changing.Contains(method.Name) && (!method.IsStatic || method.Parameters.Length > 0 && method.Parameters[0].Type is IArrayTypeSymbol);

    /// <summary>Whether reading a library property is reading a value: not the clock nor anything outside the process.</summary>
    public static bool Reads(IPropertySymbol property) =>
        !Nondeterministic.Contains(property.Name) && property.ContainingType is { } type && Holds(type)
        && !(property.IsStatic && type.ToDisplayString() is "System.Globalization.CultureInfo" && property.Name is not ("InvariantCulture" or "CurrentCulture" or "CurrentUICulture"));

    /// <summary>Whether a library type is one of the value, text, culture or collection types a view-only command may create and use.</summary>
    public static bool Holds(ITypeSymbol type)
    {
        if (type.SpecialType != SpecialType.None || type is IArrayTypeSymbol || type.TypeKind == TypeKind.Enum)
        {
            return true;
        }

        if (type is not INamedTypeSymbol named)
        {
            return false;
        }

        if (named.IsTupleType || named.OriginalDefinition.ToDisplayString().StartsWith("System.ValueTuple", StringComparison.Ordinal) || named.OriginalDefinition.ToDisplayString().StartsWith("System.Collections.Generic.KeyValuePair", StringComparison.Ordinal))
        {
            return true;
        }

        var space = named.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        return Namespaces.Contains(space) || Types.Contains(named.OriginalDefinition.ToDisplayString()) || Types.Contains(named.ToDisplayString())
            || (named.ContainingType is { } outer && Holds(outer));
    }
}
