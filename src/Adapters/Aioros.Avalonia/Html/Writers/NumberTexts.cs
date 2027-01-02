using System.Globalization;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Plans;
using Avalonia.Controls;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// A numeric box's text as Avalonia shows it through its <c>FormatString</c> (<c>Value.ToString(FormatString,
/// NumberFormat)</c>, or <c>string.Format</c> when the format holds <c>{0</c>): kept in an <c>&lt;input type="number"&gt;</c>
/// when the format's text is always an HTML number (<c>0.0</c>, <c>F2</c>), since the browser shows the value it is
/// given there, and otherwise written in a text input whose posted text Avalonia's own parsing reads (TEXT-105).
/// </summary>
internal static partial class NumberTexts
{
    private static readonly decimal[] Probes = [1234.5678m, -0.5m, 0m];

    private static readonly global::Avalonia.AvaloniaProperty[] Limits =
        [NumericUpDown.FormatStringProperty, NumericUpDown.ParsingNumberStyleProperty, NumericUpDown.MinimumProperty, NumericUpDown.MaximumProperty, NumericUpDown.IncrementProperty, NumericUpDown.ClipValueToMinMaxProperty, NumericUpDown.TextConverterProperty, NumericUpDown.NumberFormatProperty];

    /// <summary>Whether the box is written as a text input: its format writes text that is not always an HTML number.</summary>
    public static bool Typed(NumericUpDown number) =>
        number.FormatString is { Length: > 0 } format
        && (format.Contains("{0", StringComparison.Ordinal) || !Array.TrueForAll(Probes, probe => HtmlNumber().IsMatch(probe.ToString(format, CultureInfo.InvariantCulture))));

    /// <summary>
    /// Whether the plan binds the typed text as Avalonia does (TEXT-250): the box parses it itself, with no text converter,
    /// its format, parsing style and limits set in the page, and the number format of the request's culture, which a post
    /// gives it (<see cref="Bind"/>).
    /// </summary>
    public static bool Plannable(NumericUpDown number) =>
        number.TextConverter is null && (!number.IsSet(NumericUpDown.NumberFormatProperty) || ReferenceEquals(number.NumberFormat, NumberFormatInfo.CurrentInfo))
        && !Array.Exists(Limits, property => LocalBindings.IsBound(number, property));

    /// <summary>The format the box's value is written with: Avalonia's text in the request's culture for a text input, its invariant text through the format for a number input.</summary>
    public static Format Format(NumericUpDown number) =>
        Typed(number) ? Slots.FormatOf("number-text", number.FormatString) : Slots.FormatOf("invariant", number.FormatString is { Length: > 0 } format ? format : null);

    /// <summary>
    /// Binds a posted text as Avalonia binds typed text: through <c>Text</c>, which parses it with the box's
    /// <c>ParsingNumberStyle</c> and number format (the request's culture's unless the box sets one), strips the format's
    /// own characters, clamps or refuses a value outside the limits and leaves the value as it was when the text does not parse.
    /// </summary>
    public static void Bind(NumericUpDown number, string value)
    {
        if (!number.IsSet(NumericUpDown.NumberFormatProperty))
        {
            number.SetCurrentValue(NumericUpDown.NumberFormatProperty, NumberFormatInfo.CurrentInfo);
        }

        number.SetCurrentValue(NumericUpDown.TextProperty, value);
    }

    [GeneratedRegex(@"^-?[0-9]+(\.[0-9]+)?([eE][-+]?[0-9]+)?$", RegexOptions.CultureInvariant)]
    private static partial Regex HtmlNumber();
}
