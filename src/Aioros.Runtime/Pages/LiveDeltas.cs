using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aioros.Runtime.Pages;

/// <summary>
/// The text deltas of the installed app's live stream (<see cref="RemoteLiveKeys.DeltaEvent"/>): when a view's new answer
/// differs from the one before only by text appended to its strings, the stream sends each appended part with the
/// JSON Pointer (RFC 6901) of its string and the offset it goes at, tied to the answer it applies to by that answer's tag,
/// as RFC 3229 names a delta's base by its entity tag and the Vercel AI SDK's <c>text-delta</c>, OpenAI's
/// <c>response.output_text.delta</c> and Anthropic's <c>content_block_delta</c> carry only the new text of a part. A part
/// starts at a grapheme cluster's boundary (UAX #29), so it never holds half a surrogate pair or a mark without its base.
/// </summary>
public static class LiveDeltas
{
    /// <summary>The largest view answer the stream and the app keep as the base of later deltas.</summary>
    public const int MaxHeldBytes = 256 * 1024;

    private const char Separator = '/';

    private static readonly JsonWriterOptions Options = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>
    /// The tag of a view's answer: 64 bits of the SHA-256 of its values as JSON reads them, so two writings of the same
    /// answer (escaped differently) have one tag, and an answer rebuilt from a delta has the tag of the one the server read.
    /// </summary>
    public static string Tag(JsonElement answer)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Feed(hash, answer);
        Span<byte> digest = stackalloc byte[32];
        hash.GetHashAndReset(digest);
        return Convert.ToHexStringLower(digest[..8]);
    }

    /// <summary>
    /// The edits that make <paramref name="after"/> from <paramref name="before"/> when they differ only by text appended to
    /// their strings, none when they are equal; <see langword="null"/> when anything else changed.
    /// </summary>
    public static ImmutableArray<TextEdit>? Diff(JsonElement before, JsonElement after)
    {
        var edits = ImmutableArray.CreateBuilder<TextEdit>();
        return Walk(before, after, string.Empty, edits) ? edits.ToImmutable() : null;
    }

    /// <summary>
    /// The answer <paramref name="edits"/> (a delta's <c>edits</c>) make from <paramref name="held"/>: each keeps its
    /// string up to its offset and appends its text; <see langword="null"/> when an edit names no string of the answer or
    /// an offset past its end.
    /// </summary>
    public static JsonElement? Apply(JsonElement held, JsonElement edits)
    {
        if (edits.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var root = JsonNode.Parse(held.GetRawText());
        foreach (var edit in edits.EnumerateArray())
        {
            if (Edit(edit) is not { } parsed || Find(root, parsed.Path) is not JsonValue value || !value.TryGetValue<string>(out var text)
                || parsed.Offset < 0 || parsed.Offset > text.Length)
            {
                return null;
            }

            var changed = JsonValue.Create(string.Concat(text.AsSpan(0, parsed.Offset), parsed.Text));
            switch (value.Parent)
            {
                case JsonObject members:
                    members[value.GetPropertyName()] = changed;
                    break;
                case JsonArray items:
                    items[value.GetElementIndex()] = changed;
                    break;
                default:
                    root = changed;
                    break;
            }
        }

        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, Options))
        {
            if (root is null)
            {
                writer.WriteNullValue();
            }
            else
            {
                root.WriteTo(writer);
            }
        }

        using var document = JsonDocument.Parse(buffer.WrittenMemory);
        return document.RootElement.Clone();
    }

    /// <summary>Writes the edits as a delta's <c>edits</c>.</summary>
    public static void Write(Utf8JsonWriter writer, ImmutableArray<TextEdit> edits)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStartArray("edits");
        foreach (var edit in edits)
        {
            writer.WriteStartObject();
            writer.WriteString("p", edit.Path);
            writer.WriteNumber("o", edit.Offset);
            writer.WriteString("t", edit.Text);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    /// <summary>The last grapheme cluster boundary of <paramref name="text"/> at or before <paramref name="cut"/>.</summary>
    public static int Boundary(string text, int cut)
    {
        ArgumentNullException.ThrowIfNull(text);
        cut = Math.Clamp(cut, 0, text.Length);
        var position = Start(text, cut);
        while (position < cut)
        {
            var length = StringInfo.GetNextTextElementLength(text, position);
            if (position + length > cut)
            {
                return position;
            }

            position += length;
        }

        return cut;
    }

    /// <summary>
    /// A boundary at or before <paramref name="cut"/> to count clusters from: the last place between two printable ASCII
    /// characters, which no rule of UAX #29 joins, or the start of the text.
    /// </summary>
    private static int Start(string text, int cut)
    {
        for (var position = Math.Min(cut, text.Length - 1); position > 0; position--)
        {
            if (text[position] is >= ' ' and <= '~' && text[position - 1] is >= ' ' and <= '~')
            {
                return position;
            }
        }

        return 0;
    }

    private static bool Walk(JsonElement before, JsonElement after, string path, ImmutableArray<TextEdit>.Builder edits) =>
        before.ValueKind == after.ValueKind && before.ValueKind switch
        {
            JsonValueKind.Object => Members(before, after, path, edits),
            JsonValueKind.Array => Items(before, after, path, edits),
            JsonValueKind.String => Appended(before.GetString()!, after.GetString()!, path, edits),
            _ => before.GetRawText() == after.GetRawText(),
        };

    private static bool Members(JsonElement before, JsonElement after, string path, ImmutableArray<TextEdit>.Builder edits)
    {
        using var left = before.EnumerateObject();
        using var right = after.EnumerateObject();
        while (left.MoveNext())
        {
            if (!right.MoveNext() || left.Current.Name != right.Current.Name || !Walk(left.Current.Value, right.Current.Value, Child(path, Escape(left.Current.Name)), edits))
            {
                return false;
            }
        }

        return !right.MoveNext();
    }

    private static bool Items(JsonElement before, JsonElement after, string path, ImmutableArray<TextEdit>.Builder edits)
    {
        if (before.GetArrayLength() != after.GetArrayLength())
        {
            return false;
        }

        var index = 0;
        foreach (var (left, right) in before.EnumerateArray().Zip(after.EnumerateArray()))
        {
            if (!Walk(left, right, Child(path, (index++).ToString(CultureInfo.InvariantCulture)), edits))
            {
                return false;
            }
        }

        return true;
    }

    private static bool Appended(string old, string now, string path, ImmutableArray<TextEdit>.Builder edits)
    {
        if (old.Length == now.Length || !now.StartsWith(old, StringComparison.Ordinal))
        {
            return old == now;
        }

        var cut = Boundary(now, old.Length);
        edits.Add(new TextEdit(path, cut, now[cut..]));
        return true;
    }

    private static string Child(string path, string name) => string.Concat(path, Separator.ToString(), name);

    private static TextEdit? Edit(JsonElement edit) =>
        edit.ValueKind == JsonValueKind.Object
        && edit.TryGetProperty("p", out var path) && path.ValueKind == JsonValueKind.String
        && edit.TryGetProperty("o", out var offset) && offset.ValueKind == JsonValueKind.Number && offset.TryGetInt32(out var at)
        && edit.TryGetProperty("t", out var text) && text.ValueKind == JsonValueKind.String
            ? new TextEdit(path.GetString()!, at, text.GetString()!)
            : null;

    private static JsonNode? Find(JsonNode? root, string pointer)
    {
        if (pointer.Length == 0)
        {
            return root;
        }

        if (pointer[0] != Separator)
        {
            return null;
        }

        var node = root;
        foreach (var part in pointer[1..].Split(Separator))
        {
            var name = part.Replace("~1", Separator.ToString(), StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal);
            node = node switch
            {
                JsonObject members => members.TryGetPropertyValue(name, out var member) ? member : null,
                JsonArray items => int.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index < items.Count ? items[index] : null,
                _ => null,
            };
            if (node is null)
            {
                return null;
            }
        }

        return node;
    }

    private static string Escape(string name) => name.Replace("~", "~0", StringComparison.Ordinal).Replace(Separator.ToString(), "~1", StringComparison.Ordinal);

    private static void Feed(IncrementalHash hash, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                Mark(hash, 'o');
                foreach (var member in element.EnumerateObject())
                {
                    Text(hash, member.Name);
                    Feed(hash, member.Value);
                }

                Mark(hash, '}');
                break;
            case JsonValueKind.Array:
                Mark(hash, 'a');
                foreach (var item in element.EnumerateArray())
                {
                    Feed(hash, item);
                }

                Mark(hash, ']');
                break;
            case JsonValueKind.String:
                Mark(hash, 's');
                Text(hash, element.GetString()!);
                break;
            case JsonValueKind.Number:
                Mark(hash, 'n');
                Text(hash, element.GetRawText());
                break;
            default:
                Mark(hash, element.ValueKind switch { JsonValueKind.True => 't', JsonValueKind.False => 'f', _ => 'z' });
                break;
        }
    }

    private static void Mark(IncrementalHash hash, char mark) => hash.AppendData([(byte)mark]);

    private static void Text(IncrementalHash hash, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(length, bytes.Length);
        hash.AppendData(length);
        hash.AppendData(bytes);
    }
}

/// <summary>One edit of a text delta: the string at <paramref name="Path"/> (a JSON Pointer) kept up to <paramref name="Offset"/>, in UTF-16 code units, then <paramref name="Text"/>.</summary>
public readonly record struct TextEdit(string Path, int Offset, string Text);
