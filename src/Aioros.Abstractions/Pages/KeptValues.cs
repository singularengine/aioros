using System.Buffers;
using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;

namespace Aioros.Pages;

/// <summary>
/// The text of a kept member's value (<see cref="KeptMember"/>), as the generator's code writes and reads it: invariant,
/// round-trip formats, enum names, and a collection as a JSON array of its items' texts of at most
/// <see cref="MaxItems"/> items. Every reader refuses a text that is not one of the type's values.
/// </summary>
public static class KeptValues
{
    /// <summary>The most items a kept collection may hold.</summary>
    public const int MaxItems = 1024;

    /// <summary>The text of a boolean.</summary>
    /// <param name="value">The value.</param>
    /// <returns><c>true</c> or <c>false</c>.</returns>
    public static string Format(bool value) => value ? "true" : "false";

    /// <summary>The invariant text of a value: an enum's name, a date's or a time's round-trip form.</summary>
    /// <typeparam name="T">The value's type.</typeparam>
    /// <param name="value">The value.</param>
    /// <returns>Its text.</returns>
    public static string Format<T>(T value)
        where T : struct, IFormattable =>
        value.ToString(value is DateTime or DateTimeOffset or DateOnly or TimeOnly ? "O" : null, CultureInfo.InvariantCulture);

    /// <summary>Reads a string, which any text is.</summary>
    /// <param name="text">The text.</param>
    /// <param name="value">The string.</param>
    /// <returns>Always <see langword="true"/>.</returns>
    public static bool TryString(string? text, out string? value)
    {
        value = text;
        return true;
    }

    /// <summary>Reads a boolean written by <see cref="Format(bool)"/>.</summary>
    /// <param name="text">The text.</param>
    /// <param name="value">The boolean.</param>
    /// <returns>Whether the text is one.</returns>
    public static bool TryBool(string? text, out bool value)
    {
        value = text == "true";
        return text is "true" or "false";
    }

    /// <summary>Reads an invariant value written by <see cref="Format{T}(T)"/>.</summary>
    /// <typeparam name="T">The value's type.</typeparam>
    /// <param name="text">The text.</param>
    /// <param name="value">The value.</param>
    /// <returns>Whether the text is one of the type's values.</returns>
    public static bool TryValue<T>(string? text, out T value)
        where T : struct, ISpanParsable<T>
    {
        value = default;
        if (text is null)
        {
            return false;
        }

        if (typeof(T) == typeof(DateTime))
        {
            var read = DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var date);
            value = (T)(object)date;
            return read;
        }

        if (typeof(T) == typeof(DateTimeOffset))
        {
            var read = DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var date);
            value = (T)(object)date;
            return read;
        }

        return T.TryParse(text, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>Reads an enum value by its name, refusing a number or a name the enum does not define.</summary>
    /// <typeparam name="T">The enum.</typeparam>
    /// <param name="text">The text.</param>
    /// <param name="value">The value.</param>
    /// <returns>Whether the text names one of the enum's values.</returns>
    public static bool TryEnum<T>(string? text, out T value)
        where T : struct, Enum
    {
        value = default;
        return text is { Length: > 0 } && !char.IsAsciiDigit(text[0]) && text[0] != '-' && Enum.TryParse(text, false, out value) && Enum.IsDefined(value);
    }

    /// <summary>Reads a flags enum's value by the names of its flags, as <see cref="Format{T}(T)"/> writes them, refusing a number or a name the enum does not define.</summary>
    /// <typeparam name="T">The enum.</typeparam>
    /// <param name="text">The text.</param>
    /// <param name="value">The value.</param>
    /// <returns>Whether the text names flags the enum defines.</returns>
    public static bool TryFlags<T>(string? text, out T value)
        where T : struct, Enum
    {
        value = default;
        return text is { Length: > 0 } && text.Split(',').All(static name => name.Trim() is { Length: > 0 } flag && !char.IsAsciiDigit(flag[0]) && flag[0] != '-')
            && Enum.TryParse(text, false, out value);
    }

    /// <summary>The text of a collection: a JSON array of its items' texts.</summary>
    /// <param name="items">The items' texts.</param>
    /// <returns>The collection's text.</returns>
    public static string Join(IEnumerable<string?> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartArray();
            foreach (var item in items)
            {
                writer.WriteStringValue(item);
            }

            writer.WriteEndArray();
        }

        return System.Text.Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>Reads the items' texts of a collection written by <see cref="Join"/>, at most <see cref="MaxItems"/>.</summary>
    /// <param name="text">The collection's text.</param>
    /// <param name="items">The items' texts.</param>
    /// <returns>Whether the text is a JSON array of strings of at most <see cref="MaxItems"/> items.</returns>
    public static bool TrySplit(string? text, out ImmutableArray<string?> items)
    {
        items = [];
        if (text is null)
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 2 });
            if (document.RootElement.ValueKind != JsonValueKind.Array || document.RootElement.GetArrayLength() > MaxItems)
            {
                return false;
            }

            var read = ImmutableArray.CreateBuilder<string?>(document.RootElement.GetArrayLength());
            foreach (var item in document.RootElement.EnumerateArray())
            {
                if (item.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
                {
                    return false;
                }

                read.Add(item.GetString());
            }

            items = read.MoveToImmutable();
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
