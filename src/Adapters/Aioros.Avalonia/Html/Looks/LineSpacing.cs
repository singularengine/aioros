using System.Globalization;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// The height of a line of text as Avalonia gives it: its font's ascent, descent and line gap, in ems, rounded up to a
/// pixel, for every element (<c>*</c>), read from <see cref="Name"/> where an element's font is not the page's, so the
/// texts under a panel that sets another font (a page in Arabic) take that font's lines, as Avalonia's text lines do.
/// </summary>
internal static class LineSpacing
{
    /// <summary>The custom property an element whose font has other line metrics sets for itself and what it holds.</summary>
    public const string Name = "--aioros-line";

    public static string Rule(Control root) => Ratio(root) is { } ratio
        ? string.Create(CultureInfo.InvariantCulture, $"*{{line-height:round(up,calc(var({Name},{Math.Round(ratio, 5)})*1em),1px)}}\n")
        : string.Empty;

    public static double? Line(Control control, double fontSize) => Ratio(control) is { } ratio ? Math.Ceiling(Math.Round(ratio, 5) * fontSize) : null;

    /// <summary>The declaration of a family whose lines are not its parent's family's, or nothing.</summary>
    public static string? Changed(FontFamily family, FontFamily? inherited) =>
        Ratio(family) is { } ratio && (inherited is null || Ratio(inherited) is not { } parent || Math.Abs(Math.Round(ratio, 5) - Math.Round(parent, 5)) > 0.000005)
            ? string.Create(CultureInfo.InvariantCulture, $"{Name}:{Math.Round(ratio, 5)};")
            : null;

    private static double? Ratio(Control control) => Ratio(control.GetValue(TextElement.FontFamilyProperty));

    private static double? Ratio(FontFamily family)
    {
        if (!Resolved(new Typeface(family), out var glyph) || glyph.Metrics.DesignEmHeight == 0)
        {
            return null;
        }

        var metrics = glyph.Metrics;
        return (Math.Abs(metrics.Ascent) + Math.Abs(metrics.Descent) + metrics.LineGap) / (double)metrics.DesignEmHeight;
    }

    /// <summary>The face Avalonia draws the typeface with, or none for a family it cannot resolve, such as one whose relative source names no file.</summary>
    public static bool Resolved(Typeface typeface, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out GlyphTypeface? glyph)
    {
        try
        {
            return FontManager.Current.TryGetGlyphTypeface(typeface, out glyph);
        }
        catch (ArgumentException)
        {
            glyph = null;
            return false;
        }
    }
}
