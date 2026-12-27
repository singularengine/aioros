using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Pages;

/// <summary>
/// The code that carries a list of value tuples a field of which is a view model the owner's other lists hold: each tuple
/// as the text of its fields by position, that view model as its place in those lists, or its own text when none holds
/// it, so the list is refilled with tuples that hold the very instances the page shows (GENERATOR-694).
/// </summary>
internal static class CarriedTuples
{
    private const string Items = "global::Aioros.Pages.KeptItems";
    private const string Values = "global::Aioros.Pages.KeptValues";

    /// <summary>The owner's other lists that hold items of <paramref name="type"/>, a view model whose own text the web can carry, or none.</summary>
    public static List<CarriedEntry> Holding(CarriedCode code, IReadOnlyList<CarriedEntry> entries, CarriedEntry entry, ITypeSymbol type) =>
        type is INamedTypeSymbol { TypeKind: TypeKind.Class, IsRecord: false } && code.Of(type, null, out _) is { Fill: true }
            ? [.. entries.Where(other => other != entry && other.Kind is CarriedKind.Items or CarriedKind.Contents && CarriedTypes.Shape(other.Type) != CarriedShape.ImmutableArray
                && CarriedTypes.Item(other.Type) is { } held && CarriedCode.Name(held) == CarriedCode.Name(type))]
            : [];

    /// <summary>The expression of the list's text on <paramref name="owner"/>, or nothing when the generated code cannot write it.</summary>
    public static string? Text(CarriedCode code, CarriedEntry entry, string owner, string read)
    {
        if (Fields(code, entry, owner) is not { } fields)
        {
            return null;
        }

        var texts = fields.Select(static field => field.Sources is { } sources
            ? Items + ".Hold<" + field.Type + ">(" + sources + ", t." + field.Name + ", C" + field.Codec.Id + ")"
            : "C" + field.Codec.Id + "(t." + field.Name + ")");
        return "(" + read + " == null ? null : " + Values + ".Join(global::System.Linq.Enumerable.Select<" + Tuple(entry) + ", string>(" + read + ", t => " + Values + ".Join(new string[] { " + string.Join(", ", texts) + " }))))";
    }

    /// <summary>The statements that refill the list from the text <paramref name="text"/>, returning false when it is not one, or nothing when they cannot be written.</summary>
    public static string? Write(CarriedCode code, CarriedEntry entry, string owner, string text, string read)
    {
        if (Fields(code, entry, owner) is not { } fields)
        {
            return null;
        }

        var reads = fields.Select(static (field, index) => field.Sources is { } sources
            ? "if (!" + Items + ".TryHold<" + field.Type + ">(" + sources + ", f[" + index + "], P" + field.Codec.Id + ", out var x" + index + ")) return false;"
            : "if (!P" + field.Codec.Id + "(f[" + index + "], out var x" + index + ")) return false;");
        var tuple = Tuple(entry);
        return "var c = " + read + "; if (c != null && " + text + " != null) { if (!" + Values + ".TrySplit(" + text + ", out var ts)) return false; var items = new global::System.Collections.Generic.List<" + tuple + ">(ts.Length); "
            + "foreach (var t in ts) { if (!" + Values + ".TrySplit(t, out var f) || f.Length != " + fields.Count + ") return false; " + string.Join(" ", reads) + " items.Add((" + string.Join(", ", fields.Select(static (_, index) => "x" + index)) + ")); } "
            + Items + ".Refill(c, items); }";
    }

    private static string Tuple(CarriedEntry entry) => CarriedCode.Name(CarriedTypes.Item(entry.Type)!);

    private static List<TupleField>? Fields(CarriedCode code, CarriedEntry entry, string owner)
    {
        var tuple = (INamedTypeSymbol)CarriedTypes.Item(entry.Type)!;
        var fields = new List<TupleField>();
        foreach (var (element, index) in tuple.TupleElements.Select(static (element, index) => (element, index)))
        {
            if (code.Of(element.Type, null, out _) is not { } codec)
            {
                return null;
            }

            var name = CarriedCode.Name(element.Type);
            var reads = entry.Sources!.Where(source => CarriedCode.Name(CarriedTypes.Item(source.Type)!) == name).Select(source => CarriedLeaf.Read(code, source, owner)).ToList();
            if (reads.Exists(static read => read is null))
            {
                return null;
            }

            var sources = reads.Count == 0 ? null : "new global::System.Collections.Generic.IEnumerable<" + name + ">[] { " + string.Join(", ", reads) + " }";
            fields.Add(new TupleField("Item" + (index + 1), name, codec, sources));
        }

        return fields;
    }

    private sealed class TupleField(string name, string type, CarriedCodec codec, string? sources)
    {
        public string Name { get; } = name;

        public string Type { get; } = type;

        public CarriedCodec Codec { get; } = codec;

        public string? Sources { get; } = sources;
    }
}
