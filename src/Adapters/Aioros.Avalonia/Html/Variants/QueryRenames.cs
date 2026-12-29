using System.Text;

namespace Aioros.Avalonia.Html.Variants;

/// <summary>
/// Renames the classes of a control's varied rules in what it wrote (<see cref="QueryOutputs"/>), in its own class
/// attributes only, its children's left as they wrote them, and gives its SVG element the class of its varied size.
/// The plan's literal texts are given in their order; a write whose class attributes are not the ones its record counts
/// is not renamed in full, which <see cref="Complete"/> tells.
/// </summary>
internal sealed class QueryRenames(Dictionary<string, string> renamed, string? size, List<bool> owned)
{
    private const string Classed = " class=\"";

    private int _seen;
    private int _renamed;
    private bool _sized = size is null;
    private bool _first = true;

    /// <summary>One literal text of what the control wrote, renamed.</summary>
    public string Rename(string text)
    {
        var result = new StringBuilder(text.Length);
        var at = 0;
        for (var start = text.IndexOf(Classed, StringComparison.Ordinal); start >= 0; start = text.IndexOf(Classed, at, StringComparison.Ordinal))
        {
            var open = start + Classed.Length;
            var close = text.IndexOf('"', open);
            if (close < 0)
            {
                break;
            }

            result.Append(text, at, open - at);
            var tokens = text[open..close].Split(' ');
            if (_seen < owned.Count && owned[_seen])
            {
                tokens = [.. tokens.Select(Renamed)];
            }

            _seen++;
            result.Append(string.Join(' ', tokens)).Append('"');
            at = close + 1;
        }

        var written = result.Append(text, at, text.Length - at).ToString();
        var first = _first;
        _first = false;
        return first ? Sized(written) : written;
    }

    private string Renamed(string token)
    {
        if (!renamed.TryGetValue(token, out var name))
        {
            return token;
        }

        _renamed++;
        return name;
    }

    /// <summary>Whether every class attribute the record counts was met, the given number of the rules' classes renamed and the size's class given.</summary>
    public bool Complete(int classes) => _seen == owned.Count && _renamed >= classes && _sized;

    private string Sized(string text)
    {
        var end = text.IndexOf('>', StringComparison.Ordinal);
        if (size is null || !text.StartsWith("<svg ", StringComparison.Ordinal) || end < 0)
        {
            return text;
        }

        _sized = true;
        var classed = text.IndexOf(Classed, 0, end, StringComparison.Ordinal);
        return classed < 0
            ? text[..4] + $" class=\"{size}\"" + text[4..]
            : text[..(classed + Classed.Length)] + size + " " + text[(classed + Classed.Length)..];
    }
}
