using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia.Controls;

namespace Aioros.Avalonia.Html;

/// <summary>
/// The marks of a render for a design request: the first element opened while a control is written, its outermost, carries
/// the control's own place in the app's XAML as <c>data-aioros-src="&lt;file&gt;(&lt;line&gt;,&lt;column&gt;)"</c>, even when a
/// part of its template opens it, as Astro's dev toolbar marks an element with <c>data-astro-source-file</c> and
/// <c>data-astro-source-loc</c>. A control with no place of its own (an item a list generates) marks nothing, and nothing is
/// marked outside a design render.
/// </summary>
internal static class DesignMarks
{
    public const string Attribute = "data-aioros-src";

    public static string? Of(Control control) =>
        SourcePositions.Own(control) is { } position ? $" {Attribute}=\"{CssValues.Encode(position.ToString())}\"" : null;

    /// <summary>
    /// The place a design render's marks give the element open at <paramref name="offset"/> of the same render without its
    /// marks: the last mark written before it, or nothing before the first.
    /// </summary>
    public static SourcePosition? At(string designed, int offset)
    {
        const string Mark = " " + Attribute + "=\"";
        SourcePosition? found = null;
        var (plain, from) = (0, 0);
        for (var at = designed.IndexOf(Mark, StringComparison.Ordinal); at >= 0; at = designed.IndexOf(Mark, from, StringComparison.Ordinal))
        {
            plain += at - from;
            if (plain > offset)
            {
                break;
            }

            var end = designed.IndexOf('"', at + Mark.Length);
            found = Parsed(System.Net.WebUtility.HtmlDecode(designed[(at + Mark.Length)..end])) ?? found;
            from = end + 1;
        }

        return found;
    }

    private static SourcePosition? Parsed(string place)
    {
        var open = place.LastIndexOf('(');
        var comma = place.LastIndexOf(',');
        return open > 0 && comma > open && place.EndsWith(')')
            && int.TryParse(place.AsSpan(open + 1, comma - open - 1), System.Globalization.CultureInfo.InvariantCulture, out var line)
            && int.TryParse(place.AsSpan(comma + 1, place.Length - comma - 2), System.Globalization.CultureInfo.InvariantCulture, out var column)
                ? new SourcePosition(place[..open], line, column)
                : null;
    }

    /// <summary>The text with the mark after the name of the first element it opens, or null when it opens none.</summary>
    public static string? Place(string text, string mark)
    {
        for (var open = text.IndexOf('<'); open >= 0 && open + 1 < text.Length; open = text.IndexOf('<', open + 1))
        {
            if (char.IsAsciiLetter(text[open + 1]))
            {
                var name = open + 2;
                while (name < text.Length && (char.IsAsciiLetterOrDigit(text[name]) || text[name] == '-'))
                {
                    name++;
                }

                return string.Concat(text.AsSpan(0, name), mark, text.AsSpan(name));
            }
        }

        return null;
    }
}
