using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace Aioros.Cli.Tests.Production;

/// <summary>
/// The off-plan crawl of <c>bench/offplan/drive.py</c>, as a visitor without a browser: from the start page it follows
/// same-site links breadth first up to a page limit, and on each page posts the form once per input (a changed text, a
/// toggled box, the next option or radio, a stepped number) and once per enabled button, with the other fields as the
/// page wrote them.
/// </summary>
internal static partial class OffPlanCrawl
{
    private const int MostInputs = 30;

    private const int MostButtons = 20;

    private static readonly string[] Unposted = ["hidden", "submit", "button", "file", "image", "reset"];

    /// <summary>Crawls the app at the client's address and returns the pages it visited and the posts it made.</summary>
    public static async Task<(int Pages, int Posts)> RunAsync(HttpClient client, int limit, CancellationToken cancellationToken)
    {
        var routes = new Queue<string>(["/"]);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var posts = 0;
        while (routes.Count > 0 && visited.Count < limit)
        {
            var path = routes.Dequeue();
            if (visited.Contains(path) || path.StartsWith("/_", StringComparison.Ordinal) || Skipped().IsMatch(path))
            {
                continue;
            }

            visited.Add(path);
            using var response = await client.GetAsync(new Uri(path, UriKind.Relative), cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                continue;
            }

            var page = Page.Of(await response.Content.ReadAsStringAsync(cancellationToken));
            foreach (var link in page.Links.Where(link => !visited.Contains(link)))
            {
                routes.Enqueue(link);
            }

            posts += await PostPageAsync(client, page, page.Action is ['/', ..] ? page.Action : path, cancellationToken);
        }

        return (visited.Count, posts);
    }

    private static async Task<int> PostPageAsync(HttpClient client, Page page, string action, CancellationToken cancellationToken)
    {
        var fields = Successful(page);
        var posts = 0;
        foreach (var (name, changes, change) in Variants(page).Take(MostInputs))
        {
            if (change(fields) is { } posted)
            {
                await PostAsync(client, action, changes ? [.. posted, ("_chg", name[1..])] : posted, cancellationToken);
                posts++;
            }
        }

        foreach (var button in page.Buttons.Distinct(StringComparer.Ordinal).Take(MostButtons))
        {
            await PostAsync(client, action, [.. fields, ("_btn", button)], cancellationToken);
            posts++;
        }

        return posts;
    }

    private static async Task PostAsync(HttpClient client, string action, List<(string Key, string Value)> fields, CancellationToken cancellationToken)
    {
        using var form = new FormUrlEncodedContent(fields.Select(static field => new KeyValuePair<string, string>(field.Key, field.Value)));
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(action, UriKind.Relative)) { Content = form };
        request.Headers.Add("Origin", client.BaseAddress!.GetLeftPart(UriPartial.Authority));
        using var response = await client.SendAsync(request, cancellationToken);
        await response.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    private static List<(string Key, string Value)> Successful(Page page)
    {
        var fields = new List<(string Key, string Value)>();
        foreach (var input in page.Inputs)
        {
            var kind = Kind(input);
            if (input.ContainsKey("disabled") || kind is "submit" or "button" or "image" or "reset" or "file")
            {
                continue;
            }

            if (kind is "checkbox" or "radio")
            {
                if (input.ContainsKey("checked"))
                {
                    fields.Add((Name(input), input.GetValueOrDefault("value") ?? "on"));
                }
            }
            else
            {
                fields.Add((Name(input), input.GetValueOrDefault("value") ?? string.Empty));
            }
        }

        foreach (var select in page.Selects.Where(static select => !select.Attributes.ContainsKey("disabled")))
        {
            if ((select.Selected ?? select.Options.FirstOrDefault()) is { } value)
            {
                fields.Add((Name(select.Attributes), value));
            }
        }

        return fields;
    }

    private static List<(string Name, bool Changes, Func<List<(string Key, string Value)>, List<(string Key, string Value)>?> Change)> Variants(Page page)
    {
        var variants = new List<(string Name, bool Changes, Func<List<(string Key, string Value)>, List<(string Key, string Value)>?> Change)>();
        var seen = new HashSet<(string, string)>();
        foreach (var input in page.Inputs)
        {
            var (name, kind) = (Name(input), Kind(input));
            if (input.ContainsKey("disabled") || name.StartsWith('_') || Unposted.Contains(kind) || !seen.Add((name, kind)))
            {
                continue;
            }

            variants.Add((name, input.ContainsKey("data-change"), Changed(page, input, name, kind)));
        }

        foreach (var select in page.Selects.Where(static select => !select.Attributes.ContainsKey("disabled") && select.Options.Count >= 2))
        {
            var name = Name(select.Attributes);
            var current = select.Selected is { Length: > 0 } selected ? selected : select.Options[0];
            var other = select.Options.First(option => option != current);
            variants.Add((name, select.Attributes.ContainsKey("data-change"), fields => [.. fields.Select(field => field.Key == name ? (field.Key, other) : field)]));
        }

        return variants;
    }

    private static Func<List<(string Key, string Value)>, List<(string Key, string Value)>?> Changed(Page page, Dictionary<string, string?> input, string name, string kind) => kind switch
    {
        "checkbox" => fields => Toggled(fields, input, name),
        "radio" => fields => Other(page, name) is { } value ? [.. fields.Where(field => field.Key != name), (name, value)] : null,
        "number" or "range" => fields => Set(fields, name, _ => Stepped(input)),
        "date" or "time" or "color" => static _ => null,
        _ => fields => Set(fields, name, static value => value + "x"),
    };

    private static List<(string Key, string Value)> Toggled(List<(string Key, string Value)> fields, Dictionary<string, string?> input, string name) =>
        input.ContainsKey("checked") ? [.. fields.Where(field => field.Key != name)] : [.. fields, (name, input.GetValueOrDefault("value") ?? "on")];

    private static List<(string Key, string Value)> Set(List<(string Key, string Value)> fields, string name, Func<string, string> value) =>
        [.. fields.Select(field => field.Key == name ? (field.Key, value(field.Value)) : field)];

    private static string? Other(Page page, string name) =>
        page.Inputs.Where(other => other.GetValueOrDefault("name") == name && !other.ContainsKey("checked") && !other.ContainsKey("disabled")).Select(static other => other.GetValueOrDefault("value")).FirstOrDefault();

    private static string Name(Dictionary<string, string?> attributes) => attributes.GetValueOrDefault("name") ?? string.Empty;

    private static string Stepped(Dictionary<string, string?> input)
    {
        var value = Number(input.GetValueOrDefault("value"), 0) is { } number && Number(input.GetValueOrDefault("step"), 1) is { } step ? number + step : 1;
        if (input.GetValueOrDefault("max") is { Length: > 0 } max && Number(max, 0) is { } top && value > top)
        {
            value = Number(input.GetValueOrDefault("min"), 0) ?? 0;
        }

        return double.IsInteger(value) ? ((long)value).ToString(CultureInfo.InvariantCulture) : value.ToString("R", CultureInfo.InvariantCulture);
    }

    private static double? Number(string? text, double empty) =>
        string.IsNullOrEmpty(text) ? empty : double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;

    private static string Kind(Dictionary<string, string?> input) => (input.GetValueOrDefault("type") ?? "text").ToLowerInvariant();

    [GeneratedRegex(@"\.(css|js|png|svg|ico|json|xml|txt)$")]
    private static partial Regex Skipped();

    [GeneratedRegex(@"<(script|style)\b[^>]*>.*?</\1\s*>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex Raw();

    [GeneratedRegex(@"<(/?)([a-zA-Z][a-zA-Z0-9-]*)((?:\s+[^\s=/>]+(?:\s*=\s*(?:""[^""]*""|'[^']*'|[^\s>]+))?)*)\s*/?>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"([^\s=/>]+)(?:\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+)))?")]
    private static partial Regex Attribute();

    private sealed record Select(Dictionary<string, string?> Attributes, List<string> Options)
    {
        public string? Selected { get; set; }
    }

    private sealed class Page
    {
        public List<Dictionary<string, string?>> Inputs { get; } = [];

        public List<string> Buttons { get; } = [];

        public List<string> Links { get; } = [];

        public List<Select> Selects { get; } = [];

        public string? Action { get; private set; }

        public static Page Of(string html)
        {
            var page = new Page();
            Select? open = null;
            var formed = false;
            foreach (Match tag in Tag().Matches(Raw().Replace(html, string.Empty)))
            {
                var name = tag.Groups[2].Value.ToLowerInvariant();
                if (tag.Groups[1].Length > 0)
                {
                    open = name == "select" ? null : open;
                    continue;
                }

                var attributes = Attributes(tag.Groups[3].Value);
                switch (name)
                {
                    case "form" when !formed:
                        (page.Action, formed) = (attributes.GetValueOrDefault("action") ?? string.Empty, true);
                        break;
                    case "a" when attributes.GetValueOrDefault("href") is ['/', ..] href:
                        page.Links.Add(href.Split('#')[0]);
                        break;
                    case "input" when attributes.GetValueOrDefault("name") is { Length: > 0 }:
                        page.Inputs.Add(attributes);
                        break;
                    case "button" when attributes.GetValueOrDefault("name") == "_btn" && !attributes.ContainsKey("disabled"):
                        page.Buttons.Add(attributes.GetValueOrDefault("value") ?? string.Empty);
                        break;
                    case "select" when attributes.GetValueOrDefault("name") is { Length: > 0 }:
                        open = new Select(attributes, []);
                        page.Selects.Add(open);
                        break;
                    case "option" when open is not null:
                        var value = attributes.GetValueOrDefault("value") ?? string.Empty;
                        open.Options.Add(value);
                        open.Selected = attributes.ContainsKey("selected") ? value : open.Selected;
                        break;
                    case "textarea" when attributes.GetValueOrDefault("name") is { Length: > 0 }:
                        attributes["type"] = "textarea";
                        page.Inputs.Add(attributes);
                        break;
                }
            }

            return page;
        }

        private static Dictionary<string, string?> Attributes(string text)
        {
            var attributes = new Dictionary<string, string?>(StringComparer.Ordinal);
            foreach (Match attribute in Attribute().Matches(text))
            {
                var value = attribute.Groups[2].Success ? attribute.Groups[2].Value : attribute.Groups[3].Success ? attribute.Groups[3].Value : attribute.Groups[4].Success ? attribute.Groups[4].Value : null;
                attributes.TryAdd(attribute.Groups[1].Value.ToLowerInvariant(), value is null ? null : WebUtility.HtmlDecode(value));
            }

            return attributes;
        }
    }
}
