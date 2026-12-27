using System.Globalization;

namespace Aioros.Pages;

/// <summary>
/// The text of a value in a page's view-model snapshot (<see cref="SnapshotParts"/>), as the generator's code writes and
/// reads it: invariant, round-trip formats and enum names. Every reader refuses a text that is not one of the type's values.
/// </summary>
public static class KeptValues
{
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
}
