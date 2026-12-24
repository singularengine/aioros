namespace Aioros.Avalonia.Hosting;

/// <summary>
/// Names where a plan's body first differs from Avalonia's render: the HTML element it is in and what of it differs, its
/// text, an attribute, a declaration of its inline style, or a declaration of its class (the two classes' rules compared),
/// so a self-check failure says what to look at rather than a byte offset alone.
/// </summary>
internal static class RenderDifferences
{
    public static string Describe(string expected, string actual, int at, string expectedCss, string actualCss)
    {
        var open = expected.LastIndexOf('<', Math.Max(0, Math.Min(at, expected.Length - 1)));
        if (open < 0)
        {
            return "before the first element";
        }

        var element = Element(expected, open);
        var close = expected.IndexOf('>', open);
        if (close >= 0 && close < at)
        {
            return $"the content of {element}";
        }

        var assign = expected.LastIndexOf("=\"", Math.Max(open, at - 1), Math.Max(0, at - open), StringComparison.Ordinal);
        if (assign < 0)
        {
            return $"the tag of {element}";
        }

        if (expected.IndexOf('"', assign + 2) is var quote && quote >= 0 && quote < at)
        {
            return $"the attributes of {element}";
        }

        var name = AttributeName(expected, assign);
        return name switch
        {
            "style" => $"{Declaration(expected, assign + 2, at)} in the inline style of {element}",
            "class" => $"the class of {element}{Classes(expected, actual, at, expectedCss, actualCss)}",
            _ => $"the {name} attribute of {element}",
        };
    }

    private static string Element(string html, int open)
    {
        var end = open + 1;
        while (end < html.Length && (char.IsAsciiLetterOrDigit(html[end]) || html[end] == '-'))
        {
            end++;
        }

        var tag = html[(open + 1)..end];
        var classes = Attribute(html, open, "class");
        return classes is null ? $"a <{tag}>" : $"a <{tag} class=\"{classes}\">";
    }

    private static string? Attribute(string html, int open, string name)
    {
        var close = html.IndexOf('>', open);
        var marker = " " + name + "=\"";
        var at = html.IndexOf(marker, open, (close < 0 ? html.Length : close) - open, StringComparison.Ordinal);
        if (at < 0)
        {
            return null;
        }

        var start = at + marker.Length;
        var end = html.IndexOf('"', start);
        return end < 0 ? null : html[start..end];
    }

    private static string AttributeName(string html, int assign)
    {
        var start = assign;
        while (start > 0 && (char.IsAsciiLetterOrDigit(html[start - 1]) || html[start - 1] is '-' or ':'))
        {
            start--;
        }

        return html[start..assign];
    }

    private static string Declaration(string html, int start, int at)
    {
        var begin = Math.Max(start, html.LastIndexOf(';', Math.Max(start, at - 1), Math.Max(0, at - start)) + 1);
        var colon = html.IndexOf(':', begin);
        return colon < 0 || colon > html.IndexOf('"', begin) ? "a declaration" : $"\"{html[begin..colon]}\"";
    }

    /// <summary>The first declaration the class Avalonia wrote and the class the plan wrote at the same place disagree on.</summary>
    private static string Classes(string expected, string actual, int at, string expectedCss, string actualCss)
    {
        var (mine, theirs) = (Token(expected, at), Token(actual, at));
        if (Rule(expectedCss, mine) is not { } written || Rule(actualCss, theirs) is not { } planned)
        {
            return $" (Avalonia's .{mine}, the plan's .{theirs})";
        }

        var declarations = planned.ToHashSet(StringComparer.Ordinal);
        var differing = written.FirstOrDefault(declaration => !declarations.Contains(declaration))
            ?? planned.FirstOrDefault(declaration => !written.Contains(declaration));
        return differing is null
            ? $" (Avalonia's .{mine}, the plan's .{theirs})"
            : $": \"{differing[..Math.Max(0, differing.IndexOf(':', StringComparison.Ordinal))]}\" differs (Avalonia's .{mine}{{{string.Join(';', written)}}}, the plan's .{theirs}{{{string.Join(';', planned)}}})";
    }

    private static string Token(string html, int at)
    {
        var (start, end) = (Math.Min(at, html.Length), Math.Min(at, html.Length));
        while (start > 0 && html[start - 1] is not (' ' or '"'))
        {
            start--;
        }

        while (end < html.Length && html[end] is not (' ' or '"'))
        {
            end++;
        }

        return html[start..end];
    }

    private static string[]? Rule(string css, string name)
    {
        var head = "." + name + "{";
        var line = css.Split('\n').FirstOrDefault(rule => rule.StartsWith(head, StringComparison.Ordinal));
        return line is null ? null : line[head.Length..line.LastIndexOf('}')].Split(';', StringSplitOptions.RemoveEmptyEntries);
    }
}
