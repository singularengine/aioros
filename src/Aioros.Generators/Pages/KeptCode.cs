using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Pages;

/// <summary>
/// The types a page may keep (<c>a:Web.Keep</c>) and the code that reads and writes a kept member as text: a string, a
/// number, a bool, an enum, a date, a time, a <c>Guid</c>, their nullables, a positional record of them, and arrays,
/// lists, hash sets, immutable arrays and immutable lists of either, the scalar types Blazor's
/// <c>[SupplyParameterFromQuery]</c> takes and the records its persisted component state serializes.
/// </summary>
internal static class KeptCode
{
    private const string Values = "global::Aioros.Pages.KeptValues";

    private static readonly HashSet<string> ValueTypes = new(System.StringComparer.Ordinal)
    {
        "System.DateOnly", "System.DateTimeOffset", "System.TimeOnly", "System.TimeSpan", "System.Guid",
    };

    /// <summary>How a type is kept, or nothing when it cannot be.</summary>
    public static KeptType? Of(ITypeSymbol type)
    {
        if ((Scalar(type) ?? Record(type)) is { } scalar)
        {
            return scalar;
        }

        var (shape, item) = type switch
        {
            IArrayTypeSymbol { Rank: 1 } array => (Shape.Array, array.ElementType),
            INamedTypeSymbol { IsGenericType: true, TypeArguments.Length: 1 } named when Collection(named) is { } collection => (collection, named.TypeArguments[0]),
            _ => (Shape.Scalar, null as ITypeSymbol),
        };
        return item is not null && (Scalar(item) ?? Record(item)) is { Nullable: false } element ? new KeptType(element.Kind, element.Type, false, shape) { Fields = element.Fields } : null;
    }

    /// <summary>The reader: <paramref name="value"/>'s text, null for null.</summary>
    public static string Read(KeptType type, string value) => type.Shape switch
    {
        Shape.Scalar => Format(type, value),
        Shape.Immutable => value + ".IsDefault ? null : " + Joined(type, value),
        _ => value + " is { } c ? " + Joined(type, "c") + " : null",
    };

    /// <summary>The statements that write <paramref name="text"/> into <paramref name="target"/>, returning whether it was one of the type's values.</summary>
    public static string Write(KeptType type, string target, bool settable)
    {
        if (type.Shape == Shape.Scalar)
        {
            return type.Kind == Kind.String
                ? target + " = text!; return true;"
                : (type.Nullable || type.Kind == Kind.Record ? "if (text is null) { " + target + " = null!; return true; } " : string.Empty)
                    + "if (!" + Parse(type, "text") + ") return false; " + target + " = v; return true;";
        }

        var empty = type.Shape == Shape.Immutable ? "default" : "null!";
        var none = settable ? "if (text is null) { " + target + " = " + empty + "; return true; } " : "if (text is null) return true; ";
        var items = "var items = new global::System.Collections.Generic.List<" + type.Type + ">(texts.Length); foreach (var t in texts) { "
            + (type.Kind == Kind.String ? "items.Add(t ?? string.Empty); } " : "if (!" + Parse(type, "t") + ") return false; items.Add(v); } ");
        var assign = settable
            ? type.Shape switch
            {
                Shape.Array => target + " = items.ToArray(); ",
                Shape.List => target + " = items; ",
                Shape.Set => target + " = new global::System.Collections.Generic.HashSet<" + type.Type + ">(items); ",
                Shape.ImmutableList => target + " = global::System.Collections.Immutable.ImmutableList.CreateRange(items); ",
                _ => target + " = global::System.Collections.Immutable.ImmutableArray.CreateRange(items); ",
            }
            : "if (" + target + " is not { } kept) return true; kept.Clear(); foreach (var item in items) kept.Add(item); ";
        return none + "if (!" + Values + ".TrySplit(text, out var texts)) return false; " + items + assign + "return true;";
    }

    /// <summary>Whether a get-only member of this type is still written, its collection cleared and filled.</summary>
    public static bool Refills(KeptType type) => type.Shape is Shape.List or Shape.Set;

    public static string Name(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    private static string Joined(KeptType type, string value) =>
        Values + ".Join(global::System.Linq.Enumerable.Select(" + value + ", static i => (string?)" + Format(type.Item, "i") + "))";

    private static string Format(KeptType type, string value, string name = "v") => type.Kind switch
    {
        Kind.String => value,
        Kind.Record => "(" + value + " is { } " + name + " ? " + Values + ".Join(new string?[] { "
            + string.Join(", ", type.Fields.Select((field, index) => "(string?)(" + Format(field.Type, name + "." + field.Name, name + "f" + index) + ")")) + " }) : null)",
        _ when type.Nullable => value + " is { } " + name + " ? " + Values + ".Format(" + name + ") : null",
        _ => Values + ".Format(" + value + ")",
    };

    private static string Parse(KeptType type, string text) => type.Kind switch
    {
        Kind.Bool => Values + ".TryBool(" + text + ", out var v)",
        Kind.Enum => Values + ".TryEnum<" + type.Type + ">(" + text + ", out var v)",
        Kind.Record => "(((global::System.Func<string?, (bool, " + type.Type + ")>)(static s => { " + Fields(type) + " }))(" + text + ") is (true, var v))",
        _ => Values + ".TryValue<" + type.Type + ">(" + text + ", out var v)",
    };

    private static string Fields(KeptType type)
    {
        var refuse = "return (false, default!);";
        var body = "if (!" + Values + ".TrySplit(s, out var p) || p.Length != " + type.Fields.Count + ") " + refuse + " ";
        foreach (var (field, index) in type.Fields.Select(static (field, index) => (field.Type, index)))
        {
            var name = "a" + index;
            var item = "p[" + index + "]";
            body += field.Kind == Kind.String
                ? "var " + name + " = " + item + "!; "
                : field.Type + (field.Nullable ? "? " : " ") + name + "; "
                    + (field.Nullable ? "if (" + item + " is null) " + name + " = null; else " : string.Empty)
                    + "{ if (!" + Parse(field, item) + ") " + refuse + " " + name + " = v; } ";
        }

        return body + "return (true, new " + type.Type + "(" + string.Join(", ", type.Fields.Select(static (_, index) => "a" + index)) + "));";
    }

    /// <summary>
    /// A positional record whose constructor's parameters are each kept as a scalar and read back from the property of
    /// the same name, kept as the array of their texts; nothing for another type.
    /// </summary>
    private static KeptType? Record(ITypeSymbol type)
    {
        if (type is not INamedTypeSymbol { IsRecord: true, IsAbstract: false } named)
        {
            return null;
        }

        foreach (var constructor in named.InstanceConstructors.Where(static constructor => constructor.DeclaredAccessibility == Accessibility.Public && constructor.Parameters.Length > 0))
        {
            var fields = constructor.Parameters.Select(parameter => (parameter.Name, Property: named.GetMembers(parameter.Name).OfType<IPropertySymbol>().FirstOrDefault(static property => property.DeclaredAccessibility == Accessibility.Public && property.GetMethod is not null), Kept: Scalar(parameter.Type), parameter.Type)).ToList();
            if (fields.TrueForAll(static field => field.Property is not null && field.Kept is not null && SymbolEqualityComparer.Default.Equals(field.Property.Type, field.Type)))
            {
                return new KeptType(Kind.Record, Name(named.WithNullableAnnotation(NullableAnnotation.NotAnnotated)), false, Shape.Scalar) { Fields = [.. fields.Select(static field => (field.Name, field.Kept!))] };
            }
        }

        return null;
    }

    private static KeptType? Scalar(ITypeSymbol type)
    {
        if (type.SpecialType == SpecialType.System_String)
        {
            return new KeptType(Kind.String, "string", false, Shape.Scalar);
        }

        var nullable = type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T };
        var inner = nullable ? ((INamedTypeSymbol)type).TypeArguments[0] : type;
        var kind = inner switch
        {
            { SpecialType: SpecialType.System_Boolean } => Kind.Bool,
            { TypeKind: TypeKind.Enum } => Kind.Enum,
            { SpecialType: >= SpecialType.System_SByte and <= SpecialType.System_Double } or { SpecialType: SpecialType.System_Decimal or SpecialType.System_DateTime } => Kind.Value,
            _ when ValueTypes.Contains(inner.ToDisplayString()) => Kind.Value,
            _ => (Kind?)null,
        };
        return kind is { } found ? new KeptType(found, Name(inner), nullable, Shape.Scalar) : null;
    }

    private static Shape? Collection(INamedTypeSymbol named) => named.OriginalDefinition.ToDisplayString() switch
    {
        "System.Collections.Generic.List<T>" => Shape.List,
        "System.Collections.Generic.HashSet<T>" => Shape.Set,
        "System.Collections.Immutable.ImmutableArray<T>" => Shape.Immutable,
        "System.Collections.Immutable.ImmutableList<T>" => Shape.ImmutableList,
        _ => null,
    };

    public enum Kind
    {
        String,
        Bool,
        Enum,
        Value,
        Record,
    }

    public enum Shape
    {
        Scalar,
        Array,
        List,
        Set,
        Immutable,
        ImmutableList,
    }
}

/// <summary>How a kept member's type is kept: the kind of its value (or its items'), that value's type name, whether it is a nullable value, and its collection shape.</summary>
internal sealed class KeptType(KeptCode.Kind kind, string type, bool nullable, KeptCode.Shape shape)
{
    public KeptCode.Kind Kind { get; } = kind;

    public string Type { get; } = type;

    public bool Nullable { get; } = nullable;

    public KeptCode.Shape Shape { get; } = shape;

    /// <summary>A record's fields, in its constructor's order, by the name of the property each is read from.</summary>
    public List<(string Name, KeptType Type)> Fields { get; set; } = [];

    /// <summary>The type of one of a collection's items.</summary>
    public KeptType Item => new(Kind, Type, false, KeptCode.Shape.Scalar) { Fields = Fields };
}
