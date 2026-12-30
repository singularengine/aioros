using System.Buffers;
using System.Buffers.Binary;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Aioros.Runtime.Rendering;

/// <summary>
/// The key of a list item in the names a page writes: the field's token, a <c>~</c> and 24 hexadecimal digits, 96 bits of SHA-256,
/// of the item's key (<c>f1~1a2b3c4d5e6f708192a3b4c5</c>), so a post says which item it is for and is refused when another item now stands
/// there (React's <c>key</c>, LiveView's stream ids). A nested list's key extends its outer item's; an item of a nested list
/// without identity adds its index to a state's name (<c>_s0~1a2b3c4d5e6f708192a3b4c5.2</c>), as ASP.NET MVC names a nested
/// collection's fields (<c>Items[2].Name</c>).
/// </summary>
public static class ItemKeys
{
    public const char Mark = '~';

    private const int Digits = 24;
    private const int ShapeDigits = 8;
    public const uint Basis = 2166136261;
    private const uint Prime = 16777619;
    private const uint NoIdentity = 2654435769;

    private static readonly UInt128 KeyBits = (UInt128.One << (Digits * 4)) - 1;

    private static readonly SearchValues<char> HexDigits = SearchValues.Create("0123456789abcdef");

    /// <summary>The key of the item with this key value inside <paramref name="outer"/>, or <paramref name="outer"/> when the value is null.</summary>
    public static UInt128? Combine(UInt128? outer, object? value)
    {
        if (value is null)
        {
            return outer;
        }

        Span<char> formatted = stackalloc char[64];
        var text = value is ISpanFormattable span && span.TryFormat(formatted, out var written, default, CultureInfo.InvariantCulture)
            ? formatted[..written]
            : (value as string ?? Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty).AsSpan();
        Span<byte> digest = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(MemoryMarshal.AsBytes(text), digest);
        if (outer is { } around)
        {
            Span<byte> both = stackalloc byte[(sizeof(ulong) * 2) + SHA256.HashSizeInBytes];
            BinaryPrimitives.WriteUInt128LittleEndian(both, around);
            digest.CopyTo(both[(sizeof(ulong) * 2)..]);
            SHA256.HashData(both, digest);
        }

        return BinaryPrimitives.ReadUInt128LittleEndian(digest) & KeyBits;
    }

    /// <summary>A list's shape with one more item: the item's key, or a constant for an item without an identity, so the shape follows the items' count.</summary>
    public static uint Mix(uint shape, UInt128? key) => (shape ^ (key is { } value ? (uint)value : NoIdentity)) * Prime;

    /// <summary>A list's shape with one more button of an item: the command it is bound to, so an item that writes other buttons at the same tokens is another shape; a button with no bound command leaves it as it was.</summary>
    public static uint MixCommand(uint shape, uint command) => command == 0 ? shape : (shape ^ command) * Prime;

    /// <summary>The mark of the command a button is bound to: the 32-bit FNV-1a hash of its binding's description, or <c>0</c> for none.</summary>
    public static uint CommandMark(string? description)
    {
        if (string.IsNullOrEmpty(description))
        {
            return 0;
        }

        var hash = Basis;
        foreach (var character in description)
        {
            hash = (hash ^ character) * Prime;
        }

        return hash == 0 ? Basis : hash;
    }

    /// <summary>The value of a region's shape mark: its digest and the id of the first field written in a list, which nothing before it can shift.</summary>
    public static string ShapeText(uint shape, int firstListed) =>
        shape.ToString("x8", CultureInfo.InvariantCulture) + "." + (firstListed < 0 ? string.Empty : firstListed.ToString(CultureInfo.InvariantCulture));

    /// <summary>A shape mark's digest.</summary>
    public static ReadOnlySpan<char> ShapeDigest(string? mark) => mark is null ? Basis.ToString("x8", CultureInfo.InvariantCulture) : mark.AsSpan(0, Math.Min(ShapeDigits, mark.Length));

    /// <summary>The id of the first field written in a list according to a shape mark, or the largest id when it wrote none.</summary>
    public static int ShapeFirst(string? mark) =>
        mark is not null && mark.Length > ShapeDigits + 1 && int.TryParse(mark.AsSpan(ShapeDigits + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var first) ? first : int.MaxValue;

    /// <summary>What a name carries after its token for this key: nothing without one.</summary>
    public static string Suffix(UInt128? key) => key is { } value ? Mark + value.ToString("x24", CultureInfo.InvariantCulture) : string.Empty;

    /// <summary>What a state's name carries after its number: its item's key and its place in that item, nothing without a key.</summary>
    public static string Suffix(UInt128? key, string? place) => key is null ? string.Empty : Suffix(key) + place;

    /// <summary>The place of an item of a list without identity inside the place around it (<c>.2</c>, <c>.0.2</c>).</summary>
    public static string Placed(string? outer, int index) => outer + "." + index.ToString(CultureInfo.InvariantCulture);

    /// <summary>Whether a posted token ends in an item's key, and a place after it.</summary>
    public static bool Keyed(ReadOnlySpan<char> token) => KeyAt(token) >= 0;

    /// <summary>A posted token without its item's key and place.</summary>
    public static ReadOnlySpan<char> Bare(ReadOnlySpan<char> token) => KeyAt(token) is var at and >= 0 ? token[..at] : token;

    private static int KeyAt(ReadOnlySpan<char> token)
    {
        var at = token.LastIndexOf(Mark);
        if (at < 0 || token.Length < at + 1 + Digits || token.Slice(at + 1, Digits).IndexOfAnyExcept(HexDigits) >= 0)
        {
            return -1;
        }

        var place = token[(at + 1 + Digits)..];
        while (!place.IsEmpty)
        {
            var digits = place.Length > 1 && place[0] == '.' ? place[1..].IndexOfAnyExceptInRange('0', '9') : 0;
            if (digits == 0)
            {
                return -1;
            }

            place = digits < 0 ? [] : place[(digits + 1)..];
        }

        return at;
    }
}
