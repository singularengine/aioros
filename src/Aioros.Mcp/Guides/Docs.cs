using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;

namespace Aioros.Mcp.Guides;

/// <summary>
/// Aioros's documentation at the tool's version, embedded in the assembly: the controls catalog of <c>docs/controls.md</c>
/// and the sections of every document, searched by how many of a query's words they hold.
/// </summary>
public static partial class Docs
{
    private static readonly ImmutableArray<(string Doc, string Text)> Documents = Load();

    private static readonly ImmutableArray<Section> Sections = [.. Documents.SelectMany(static document => Split(document.Doc, document.Text))];

    public static ImmutableArray<Control> AllControls { get; } = [.. Controls(Text("controls"))];

    /// <summary>
    /// The sections holding the most of the query's words first, at most <paramref name="limit"/>; among those, the ones
    /// holding the whole query, then a table row led by one of its words, then its words in their heading, then the most of its words for their length.
    /// </summary>
    public static IEnumerable<Section> Search(string query, int limit)
    {
        var words = Words().Matches(query ?? string.Empty).Select(static match => match.Value.ToLowerInvariant()).Where(static word => word.Length > 1).Distinct().ToList();
        var phrase = (query ?? string.Empty).Trim().ToLowerInvariant();
        return Sections
            .Select(section => (
                Section: section,
                Score: words.Count(word => section.Lower.Contains(word, StringComparison.Ordinal)),
                Phrase: words.Count > 1 && section.Lower.Contains(phrase, StringComparison.Ordinal),
                Defines: words.Any(word => section.Lower.Contains("\n| `" + word + "`", StringComparison.Ordinal)),
                Heading: words.Count(word => section.Heading.Contains(word, StringComparison.OrdinalIgnoreCase)),
                Density: words.Sum(word => Occurrences(section.Lower, word)) / (double)section.Lower.Length))
            .Where(static scored => scored.Score > 0)
            .OrderByDescending(static scored => scored.Score)
            .ThenByDescending(static scored => scored.Phrase)
            .ThenByDescending(static scored => scored.Defines)
            .ThenByDescending(static scored => scored.Heading)
            .ThenByDescending(static scored => scored.Density)
            .Take(Math.Max(1, limit))
            .Select(static scored => scored.Section);
    }

    private static int Occurrences(string text, string word)
    {
        var count = 0;
        for (var at = text.IndexOf(word, StringComparison.Ordinal); at >= 0; at = text.IndexOf(word, at + word.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    /// <summary>The excerpt of a section around the first of the query's words it holds.</summary>
    public static string Excerpt(Section section, string query)
    {
        ArgumentNullException.ThrowIfNull(section);
        var at = Words().Matches(query ?? string.Empty).Select(match => section.Lower.IndexOf(match.Value.ToLowerInvariant(), StringComparison.Ordinal)).Where(static at => at >= 0).DefaultIfEmpty(0).Min();
        var start = Math.Max(0, section.Body.LastIndexOf('\n', Math.Max(0, at - 1)) + 1);
        var excerpt = section.Body[start..Math.Min(section.Body.Length, start + 280)].Trim();
        return excerpt.Length == 0 ? section.Heading : excerpt;
    }

    private static string Text(string doc) => Documents.FirstOrDefault(document => document.Doc == doc).Text ?? string.Empty;

    private static ImmutableArray<(string Doc, string Text)> Load()
    {
        var assembly = typeof(Docs).Assembly;
        return [.. assembly.GetManifestResourceNames()
            .Where(static name => name.StartsWith("docs/", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(name =>
            {
                using var stream = assembly.GetManifestResourceStream(name)!;
                using var reader = new StreamReader(stream, Encoding.UTF8);
                return (Path.GetFileNameWithoutExtension(name), reader.ReadToEnd());
            })];
    }

    private static IEnumerable<Section> Split(string doc, string text)
    {
        var heading = doc;
        var body = new StringBuilder();
        foreach (var line in text.Split('\n'))
        {
            if (line.StartsWith('#'))
            {
                if (body.Length > 0)
                {
                    yield return new Section(doc, heading, body.ToString());
                }

                heading = line.TrimStart('#').Trim();
                body.Clear();
                continue;
            }

            body.Append(line).Append('\n');
        }

        if (body.Length > 0)
        {
            yield return new Section(doc, heading, body.ToString());
        }
    }

    private static IEnumerable<Control> Controls(string text)
    {
        foreach (var line in text.Split('\n').Where(static line => line.StartsWith("| `", StringComparison.Ordinal)))
        {
            var cells = Cells().Split(line.Trim().Trim('|')).Select(static cell => cell.Trim().Replace("\\|", "|", StringComparison.Ordinal)).ToArray();
            if (cells.Length >= 5)
            {
                yield return new Control(cells[0].Trim('`'), cells[1], cells[2], cells[3], [.. cells[4].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)]);
            }
        }
    }

    [GeneratedRegex(@"[\p{L}\p{N}_.-]+")]
    private static partial Regex Words();

    [GeneratedRegex(@"(?<!\\)\|")]
    private static partial Regex Cells();
}

/// <summary>A control of the catalog: its type, family, how the web writes it, its status and its criteria.</summary>
public sealed record Control(string Type, string Family, string Web, string Status, ImmutableArray<string> Criteria);

/// <summary>A section of a document: its document, its heading and its text.</summary>
public sealed record Section(string Doc, string Heading, string Body)
{
    public string Lower { get; } = (Heading + "\n" + Body).ToLowerInvariant();

    public string Address => "aioros://docs/" + Doc + "#" + Slug(Heading);

    private static string Slug(string heading) =>
        string.Concat(heading.ToLowerInvariant().Select(static character => char.IsLetterOrDigit(character) ? character : character is ' ' or '-' ? '-' : '\0').Where(static character => character != '\0'));
}
