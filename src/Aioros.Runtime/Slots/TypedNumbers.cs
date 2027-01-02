using System.Globalization;
using Aioros.Runtime.Rendering;

namespace Aioros.Runtime.Slots;

/// <summary>
/// A number box written as a text input, its format being one the number input cannot show (TEXT-105), bound as
/// Avalonia's <c>NumericUpDown</c> binds typed text, and its spinner's presses as its <c>ButtonSpinner</c> spins it
/// (TEXT-235), in the request's culture, with no Avalonia type (TEXT-250, TEXT-251). A typed field's values are its
/// minimum, maximum, whether it clips a value outside them, its format and its parsing style; a spinner's are its
/// minimum, maximum, increment, and whether its minimum and maximum are set.
/// </summary>
public static class TypedNumbers
{
    /// <summary>The kind of a typed number box's field.</summary>
    public const string TextKind = "number-text";

    /// <summary>The kind of its spinner's field.</summary>
    public const string SpinKind = "number-spin";

    /// <summary>
    /// The typed text: the value left alone when the text is the one the box shows for it; otherwise parsed with the
    /// box's parsing style and the culture's number format (a percent format's percent sign stripped and the number read
    /// as hundredths), or, when the text shown for the value does not parse either, with the characters other than digits
    /// both texts hold stripped (<c>1,234</c> for <c>N0</c>, <c>70 kg</c>), then clamped when the box clips, refused past
    /// its limits otherwise; an empty text clears the value, and one that does not parse leaves it (Avalonia 12.2.1
    /// <c>NumericUpDown.ConvertTextToValue</c>, <c>ConvertTextToValueCore</c>).
    /// </summary>
    internal static FieldBinding Text(SlotSpec field, ValueGetter get, Action<object?, object?> set)
    {
        var (minimum, maximum) = (Decimal(field.Values[0]), Decimal(field.Values[1]));
        var clip = field.Values[2] == "clip";
        var format = field.Values[3];
        var style = (NumberStyles)int.Parse(field.Values[4], CultureInfo.InvariantCulture);
        return (scope, value) =>
        {
            if (value is null)
            {
                return;
            }

            var current = Current(get(scope));
            var numbers = NumberFormatInfo.CurrentInfo;
            var shown = current is { } known ? Shown(format, known, numbers) : string.Empty;
            if (value == shown)
            {
                return;
            }

            if (value.Length == 0)
            {
                set(scope, null);
                return;
            }

            if (Parse(value, shown, format, style, numbers) is not { } parsed)
            {
                return;
            }

            var result = clip ? Math.Clamp(parsed, minimum, maximum) : parsed;
            if (result >= minimum && result <= maximum && result != current)
            {
                set(scope, result);
            }
        };
    }

    /// <summary>
    /// A press of the spinner's increase or decrease button (<c>increase</c>, <c>decrease</c>): the value plus or minus the
    /// increment, clamped to the limits, from the minimum (or zero when none is set) on an increase and the maximum (or
    /// zero) on a decrease when the box holds no value; nothing in a direction Avalonia's <c>SetValidSpinDirection</c>
    /// does not allow, past a limit the value reached (<c>NumericUpDown.OnIncrement</c>, <c>OnDecrement</c>).
    /// </summary>
    internal static FieldBinding Spin(SlotSpec field, ValueGetter get, Action<object?, object?> set)
    {
        var (minimum, maximum, increment) = (Decimal(field.Values[0]), Decimal(field.Values[1]), Decimal(field.Values[2]));
        var (up, down) = (field.Values[3] == "1" ? minimum : 0, field.Values[4] == "1" ? maximum : 0);
        return (scope, value) =>
        {
            var current = Current(get(scope));
            var spun = value switch
            {
                "increase" when current is null || current < maximum => current + increment ?? up,
                "decrease" when current is null || current > minimum => current - increment ?? down,
                _ => (decimal?)null,
            };
            if (spun is { } result)
            {
                set(scope, Math.Clamp(result, minimum, maximum));
            }
        };
    }

    private static decimal? Parse(string text, string shown, string format, NumberStyles style, NumberFormatInfo numbers)
    {
        if (Percent(format))
        {
            return decimal.TryParse(text.Replace(numbers.PercentSymbol, null, StringComparison.Ordinal), NumberStyles.Any, numbers, out var hundredths) ? hundredths / 100 : null;
        }

        if (decimal.TryParse(text, style, numbers, out var parsed))
        {
            return parsed;
        }

        if (shown.Length == 0 || decimal.TryParse(shown, style, numbers, out _))
        {
            return null;
        }

        var marks = text.Where(static character => !char.IsDigit(character)).ToArray();
        if (shown.Where(static character => !char.IsDigit(character)).Except(marks).Any())
        {
            return null;
        }

        return decimal.TryParse(new string([.. text.Where(char.IsDigit)]), style, numbers, out var stripped) ? stripped : null;
    }

    private static bool Percent(string format) =>
        format.IndexOf('P', StringComparison.Ordinal) is >= 0 and var at && !(format[..at].Contains('\'', StringComparison.Ordinal) && format[at..].Contains('\'', StringComparison.Ordinal));

    private static string Shown(string format, decimal value, NumberFormatInfo numbers) =>
        format.Contains("{0", StringComparison.Ordinal) ? string.Format(numbers, format, value) : value.ToString(format, numbers);

    private static decimal? Current(object? value) => value is IConvertible number ? number.ToDecimal(CultureInfo.InvariantCulture) : null;

    private static decimal Decimal(string text) => decimal.Parse(text, NumberStyles.Number, CultureInfo.InvariantCulture);
}
