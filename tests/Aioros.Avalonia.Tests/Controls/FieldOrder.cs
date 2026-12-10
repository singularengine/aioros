using System.Collections.Immutable;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Aioros.Avalonia.Tests.Controls;

public static partial class FieldOrder
{
    public static ImmutableDictionary<string, string> Translate(string html, (string Key, string Value)[] fields)
    {
        var names = Ordered(FieldName().Matches(html));
        var buttons = Ordered(ButtonName().Matches(html));
        var builder = ImmutableDictionary.CreateBuilder<string, string>();
        foreach (var (key, value) in fields)
        {
            var translated = key.StartsWith('f') && Token(key[1..], names) is { } token ? "f" + token : key;
            var posted = key == "_btn" && value.IndexOf('|', StringComparison.Ordinal) is var bar and > 0 && Token(value[..bar], buttons) is { } pressed ? pressed + value[bar..]
                : key == "_chg" && Token(value, names) is { } changed ? changed
                : value;
            builder[translated] = posted;
        }

        return builder.ToImmutable();
    }

    private static Dictionary<string, List<string>> Ordered(MatchCollection matches)
    {
        var order = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var token in matches.Select(static match => match.Groups[1].Value).Distinct(StringComparer.Ordinal))
        {
            var bare = token.Split('~')[0];
            var dot = bare.LastIndexOf('.');
            var prefix = dot < 0 ? string.Empty : bare[..(dot + 1)];
            if (!order.TryGetValue(prefix, out var list))
            {
                order[prefix] = list = [];
            }

            if (!list.Contains(bare))
            {
                list.Add(bare);
            }
        }

        return order;
    }

    private static string? Token(string old, Dictionary<string, List<string>> order)
    {
        var bare = old.Split('~')[0];
        var rest = old[bare.Length..];
        var dot = bare.LastIndexOf('.');
        var prefix = dot < 0 ? string.Empty : bare[..(dot + 1)];
        return int.TryParse(bare[prefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index < (1 << 30)
            && order.TryGetValue(prefix, out var list) && index < list.Count ? list[index] + rest : null;
    }

    [GeneratedRegex("name=\"f([^\"]+)\"")]
    private static partial Regex FieldName();

    [GeneratedRegex("name=\"_btn\" value=\"([^|\"]*)\\|")]
    private static partial Regex ButtonName();
}
