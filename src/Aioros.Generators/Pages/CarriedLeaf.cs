using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Pages;

/// <summary>
/// The code that reads one state member of an owner as text and writes its text back: through the field it is stored in
/// (an <c>[UnsafeAccessor]</c>), so no setter and no change hook runs, or through its public accessors when the build
/// cannot name the field. A view model it holds is filled in place, a list of view models restored into the instances
/// it holds, and a reference to one of a list's items read back into that item.
/// </summary>
internal static class CarriedLeaf
{
    private const string Items = "global::Aioros.Pages.KeptItems";

    /// <summary>The expression of the member's value on <paramref name="owner"/>, or nothing when the generated code cannot read it.</summary>
    public static string? Read(CarriedCode code, CarriedEntry entry, string owner)
    {
        if (entry.Static is { } shared)
        {
            return shared;
        }

        if (Accessor(code, entry) is { } accessor)
        {
            return accessor + "(" + owner + ")";
        }

        return entry.Storage.Property is { } property ? owner + "." + property : null;
    }

    /// <summary>The statement that sets the member to <paramref name="value"/>, or nothing when it cannot be set.</summary>
    public static string? Assign(CarriedCode code, CarriedEntry entry, string owner, string value)
    {
        if (Accessor(code, entry) is { } accessor)
        {
            return accessor + "(" + owner + ") = " + value + ";";
        }

        return entry.Storage.Settable && entry.Storage.Property is { } property ? owner + "." + property + " = " + value + ";" : null;
    }

    /// <summary>The codec of the member's value, its items' key named for a list of view models.</summary>
    public static CarriedCodec? Codec(CarriedCode code, CarriedEntry entry, out string why) => entry.Kind == CarriedKind.Contents
        ? code.Contents(entry.Type, code.KeyOf?.Invoke(entry), out why)
        : code.Of(entry.Kind == CarriedKind.Reference ? entry.List!.Type : entry.Type, code.KeyOf?.Invoke(entry), out why);

    /// <summary>The expression of the member's text on <paramref name="owner"/>, or nothing when it cannot be carried.</summary>
    public static string? Text(CarriedCode code, CarriedEntry entry, string owner)
    {
        if (Read(code, entry, owner) is not { } read)
        {
            return null;
        }

        if (entry.Kind == CarriedKind.Reference)
        {
            return Read(code, entry.List!, owner) is { } list && ItemKey(code, entry) is var key
                ? Items + ".Refer<" + CarriedCode.Name(entry.Type) + ">(" + Sequence(entry, list) + ", " + read + ", " + Key(key) + ")"
                : null;
        }

        if (entry.Tupled)
        {
            return CarriedTuples.Text(code, entry, owner, read);
        }

        if (entry.Sources is { } sources)
        {
            return HeldText(code, entry, sources, owner, read);
        }

        return Codec(code, entry, out _) is { } codec ? "C" + codec.Id + "(" + read + ")" : null;
    }

    private static string? HeldText(CarriedCode code, CarriedEntry entry, IReadOnlyList<CarriedEntry> sources, string owner, string read) =>
        Codec(code, entry, out _) is { Item: { } item } codec && Sources(code, entry, sources, owner) is { } held
            ? Items + ".JoinHeld<" + codec.ItemType + ">(" + read + ", " + held + ", " + Key(code.KeyOf?.Invoke(entry)) + ", C" + item.Id + ")"
            : null;

    private static string? HeldWrite(CarriedCode code, CarriedEntry entry, IReadOnlyList<CarriedEntry> sources, string owner, string text, string read, CarriedCodec codec) =>
        codec.Item is { } item && Sources(code, entry, sources, owner) is { } held
            ? "var c = " + read + "; if (c != null && " + text + " != null) { if (!" + Items + ".TryReadHeld<" + codec.ItemType + ">(c, " + text + ", " + held + ", " + Key(code.KeyOf?.Invoke(entry)) + ", F" + item.Id + ", "
                + item.Creator + ", out var items)) return false; " + Items + ".Refill(c, items); }"
            : null;

    /// <summary>The array of the lists that hold a list's items, as the code of <paramref name="owner"/>'s members.</summary>
    private static string? Sources(CarriedCode code, CarriedEntry entry, IReadOnlyList<CarriedEntry> sources, string owner)
    {
        var item = CarriedCode.Name(CarriedTypes.Item(entry.Type)!);
        var reads = sources.Select(source => Read(code, source, owner)).ToList();
        return reads.Exists(static read => read is null)
            ? null
            : "new global::System.Collections.Generic.IEnumerable<" + item + ">[] { " + string.Join(", ", reads) + " }";
    }

    /// <summary>
    /// The statements that write the text <paramref name="text"/> into the member of <paramref name="owner"/>, which
    /// <c>return false</c> when it is not one of the member's values and otherwise go on; nothing when it cannot be written.
    /// </summary>
    public static string? Write(CarriedCode code, CarriedEntry entry, string owner, string text)
    {
        if (Read(code, entry, owner) is not { } read)
        {
            return null;
        }

        if (entry.Kind == CarriedKind.Reference)
        {
            return Read(code, entry.List!, owner) is { } list && Assign(code, entry, owner, "v") is { } set
                ? "if (!" + Items + ".TryFind<" + CarriedCode.Name(entry.Type) + ">(" + Sequence(entry, list) + ", " + text + ", " + Key(ItemKey(code, entry)) + ", out var v)) return false; " + set
                : null;
        }

        if (entry.Tupled)
        {
            return CarriedTuples.Write(code, entry, owner, text, read);
        }

        if (Codec(code, entry, out _) is not { } codec)
        {
            return null;
        }

        if (entry.Kind is CarriedKind.Contents)
        {
            return "var c = " + read + "; if (!F" + codec.Id + "(c, " + text + ")) return false;";
        }

        if (entry.Kind is CarriedKind.Items)
        {
            if (entry.Sources is { } sources)
            {
                return HeldWrite(code, entry, sources, owner, text, read, codec);
            }

            if (CarriedTypes.Keyed(codec.Shape))
            {
                return "var c = " + read + "; if (c != null && " + text + " != null) { if (!P" + codec.Id + "(" + text + ", out var v)) return false; " + Items + ".Refill(c, global::System.Linq.Enumerable.ToList(v)); }";
            }

            var items = codec.Objects ? "R" + codec.Id + "(c, " + text + ", out var items)" : "R" + codec.Id + "(" + text + ", out var items)";
            return "var c = " + read + "; if (c != null && " + text + " != null) { if (!" + items + ") return false; " + Items + ".Refill(c, items); }";
        }

        return Value(code, entry, owner, text, read, codec);
    }

    private static string? Value(CarriedCode code, CarriedEntry entry, string owner, string text, string read, CarriedCodec codec)
    {
        var assign = Assign(code, entry, owner, "v");
        if (codec.Rebuild && !codec.Collection && assign is not null)
        {
            return "var c = " + read + "; if (!W" + codec.Id + "(c, " + text + ", out var v)) return false; if (!global::System.Object.ReferenceEquals(c, v)) { " + assign + " }";
        }

        if (codec.Fill)
        {
            return "var c = " + read + "; if (c != null && " + text + " != null) { if (!F" + codec.Id + "(c, " + text + ")) return false; }"
                + (assign is null ? string.Empty : " else { if (!P" + codec.Id + "(" + text + ", out var v)) return false; " + assign + " }");
        }

        if (assign is null)
        {
            return null;
        }

        if (codec.Objects)
        {
            var current = codec.Shape == CarriedShape.ImmutableArray ? "(" + read + ".IsDefault ? null : (global::System.Collections.Generic.IEnumerable<" + codec.ItemType + ">)" + read + ")" : read;
            return "if (" + text + " == null) { " + Assign(code, entry, owner, "default") + " } else { if (!R" + codec.Id + "(" + current + ", " + text + ", out var items)) return false; var v = "
                + CarriedTypes.Build(codec.Shape, codec.Type, codec.ItemType!, "items") + "; " + assign + " }";
        }

        return "if (!P" + codec.Id + "(" + text + ", out var v)) return false; " + assign;
    }

    /// <summary>The member written through its public setter, so its change hooks run, or the member itself when it has none.</summary>
    public static CarriedEntry Loud(CarriedEntry entry) =>
        entry.Kind is CarriedKind.Value or CarriedKind.Reference && Setter(entry) is { } property
            ? new CarriedEntry(entry.Name, entry.Type, new CarriedSlot(property, true, null), entry.Kind, entry.Symbol) { List = entry.List, Within = entry.Within, Static = entry.Static, Written = entry.Written }
            : entry;

    /// <summary>The public property a member is set through: its own, or the one a toolkit generates from its field.</summary>
    public static string? Setter(CarriedEntry entry) => entry.Symbol switch
    {
        IPropertySymbol { SetMethod.DeclaredAccessibility: Accessibility.Public, IsStatic: false } property => property.Name,
        IFieldSymbol field when entry.Storage is { Settable: true, Property: { } generated } && generated != field.Name => generated,
        _ => null,
    };

    private static string Key(string? key) => key is null ? "null" : "static i => " + key;

    private static string? ItemKey(CarriedCode code, CarriedEntry reference) =>
        reference.Within is null && reference.List!.Children is null && CarriedTypes.Item(reference.List.Type) is { } item && CarriedCode.Name(item) == CarriedCode.Name(reference.Type)
            ? code.KeyOf?.Invoke(reference.List)
            : null;

    private static string Sequence(CarriedEntry reference, string read)
    {
        var list = reference.List!;
        if (list.Children is { } children)
        {
            return Items + ".Walk<" + CarriedCode.Name(reference.Type) + ">(" + read + ", static i => " + children + ")";
        }

        if (reference.Within is { } within)
        {
            var items = "global::System.Collections.Generic.IEnumerable<" + CarriedCode.Name(reference.Type) + ">";
            return "(" + read + " == null ? null : global::System.Linq.Enumerable.SelectMany(" + read + ", static i => (" + items + ")i?." + within + " ?? global::System.Linq.Enumerable.Empty<" + CarriedCode.Name(reference.Type) + ">()))";
        }

        return CarriedTypes.Shape(list.Type) == CarriedShape.ImmutableArray ? "(" + read + ".IsDefault ? null : (global::System.Collections.Generic.IEnumerable<" + CarriedCode.Name(CarriedTypes.Item(list.Type)!) + ">)" + read + ")" : read;
    }

    private static string? Accessor(CarriedCode code, CarriedEntry entry) =>
        entry.Storage.Field is { } field ? code.Accessor(field.ContainingType, field.Name, field.Type)
        : entry.Storage.Backing is { } backing ? code.Accessor(entry.Symbol.ContainingType, backing, entry.Type)
        : null;
}
