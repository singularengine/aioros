using System.Collections.Immutable;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>
/// The names a page gives its fields and buttons, read from its HTML in document order: a field's structural id is a hash
/// of its control's place, so a test names a field by its order on the page (<c>f0</c> the first, <c>_btn</c> <c>0|</c> the
/// first button of its region), as a person reading the page would, and these turn one into the other.
/// </summary>
public static partial class Names
{
    /// <summary>The page's field names (<c>f…</c>) in the order their fields first appear.</summary>
    public static IReadOnlyList<string> Fields(string html) => [.. Order(FieldName().Matches(html)).Keys.Select(static token => "f" + token)];

    /// <summary>The page's button tokens in the order their buttons first appear.</summary>
    public static IReadOnlyList<string> Buttons(string html) => [.. Order(ButtonName().Matches(html)).Keys];

    /// <summary>The HTML with each field and button named by its order in its region, as the tests write them.</summary>
    public static string Ordinal(string html)
    {
        var fields = Order(FieldName().Matches(html));
        var buttons = Order(ButtonName().Matches(html));
        var named = FieldReference().Replace(html, match => fields.TryGetValue(match.Groups[2].Value, out var ordinal) ? match.Groups[1].Value + ordinal : match.Value);
        named = ButtonReference().Replace(named, match => buttons.TryGetValue(match.Groups[1].Value, out var ordinal) ? ordinal : match.Value);
        return Listed().Replace(named, match => match.Groups[1].Value + Hidden(match.Groups[2].Success ? match.Groups[2].Value : "prompt", match.Groups[4].Value, fields, buttons) + "\"");
    }

    /// <summary>A post that names fields and buttons by their order on the page, named as the page names them.</summary>
    public static ImmutableDictionary<string, string> Form(string html, params (string Key, string Value)[] fields)
    {
        var names = Inverse(Order(FieldName().Matches(html)));
        var buttons = Inverse(Order(ButtonName().Matches(html)));
        var builder = ImmutableDictionary.CreateBuilder<string, string>();
        foreach (var (key, value) in fields)
        {
            var name = key.StartsWith('f') && Actual(key[1..], names) is { } token ? "f" + token : key;
            builder[name] = key switch
            {
                "_btn" => Pressed(value, buttons),
                "_chg" => Actual(value, names) ?? value,
                "_prompt" or "_answers" or "_notice" => Hidden(key[1..], value, names, buttons),
                _ => value,
            };
        }

        return builder.ToImmutable();
    }

    /// <summary>A post that names fields and buttons by their order on the page the plan writes for this model.</summary>
    public static ImmutableDictionary<string, string> On(Aioros.Runtime.Rendering.CompiledPage page, object? model, params (string Key, string Value)[] fields) =>
        Form(Hosting.EngineFixture.Body(page, model), fields);

    /// <summary>The text with each of the page's field names replaced by the field's order on the page.</summary>
    public static string? Rename(string html, string? text)
    {
        var fields = Order(FieldName().Matches(html));
        return text is null ? null : Mentioned().Replace(text, match => fields.TryGetValue(match.Groups[1].Value, out var ordinal) ? "f" + ordinal : match.Value);
    }

    private static string Pressed(string value, Dictionary<string, string> buttons) =>
        value.IndexOf('|', StringComparison.Ordinal) is var bar and >= 0 && Actual(value[..bar], buttons) is { } token ? token + value[bar..] : value;

    private static string Hidden(string kind, string value, Dictionary<string, string> fields, Dictionary<string, string> buttons)
    {
        if (kind == "answers")
        {
            return Tokens(value, fields, buttons);
        }

        var steps = Step().Replace(value, match => match.Groups[1].Value + (match.Groups[1].Value.EndsWith("_btn=", StringComparison.Ordinal) ? Actual(match.Groups[2].Value, buttons) : Actual(match.Groups[2].Value, fields)) ?? match.Groups[2].Value);
        var end = steps.IndexOf('\n', StringComparison.Ordinal) is var line and >= 0 ? line : steps.IndexOf("&#10;", StringComparison.Ordinal);
        return kind != "notice" || end < 0 ? steps : Tokens(steps[..end], fields, buttons) + steps[end..];
    }

    private static string Tokens(string text, Dictionary<string, string> fields, Dictionary<string, string> buttons) =>
        Token().Replace(text, match =>
        {
            var token = match.Value;
            return token.StartsWith('f') ? "f" + (Actual(token[1..], fields) ?? token[1..]) : Actual(token, buttons) ?? token;
        });

    private static Dictionary<string, string> Order(MatchCollection matches)
    {
        var order = new Dictionary<string, string>(StringComparer.Ordinal);
        var next = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var token in matches.Select(static match => match.Groups[1].Value))
        {
            if (order.ContainsKey(token))
            {
                continue;
            }

            var dot = token.LastIndexOf('.');
            var prefix = dot < 0 ? string.Empty : token[..(dot + 1)];
            var index = next.GetValueOrDefault(prefix);
            next[prefix] = index + 1;
            order[token] = prefix + index.ToString(CultureInfo.InvariantCulture);
        }

        return order;
    }

    private static Dictionary<string, string> Inverse(Dictionary<string, string> order) =>
        order.ToDictionary(static pair => pair.Value, static pair => pair.Key, StringComparer.Ordinal);

    private static string? Actual(string ordinal, Dictionary<string, string> names)
    {
        var bare = ordinal.Split('~')[0];
        return names.TryGetValue(bare, out var token) ? token + ordinal[bare.Length..] : null;
    }

    [GeneratedRegex("name=\"f((?:\\d+(?:-[^.\"~]+)?\\.)?\\d+)[~\"]")]
    private static partial Regex FieldName();

    [GeneratedRegex("name=\"_btn\" value=\"((?:\\d+(?:-[^.\"~|]+)?\\.)?\\d+)[~|]")]
    private static partial Regex ButtonName();

    [GeneratedRegex("(?<=[\"\\s,])([fe])((?:\\d+(?:-[^.\"~\\s]+)?\\.)?\\d+)(?=[~\"\\s,|&])")]
    private static partial Regex FieldReference();

    [GeneratedRegex("(?<=value=\")((?:\\d+(?:-[^.\"~|]+)?\\.)?\\d+)(?=[~|])")]
    private static partial Regex ButtonReference();

    [GeneratedRegex("(name=\"_(answers|notice|prompt)\" value=\"|data-(replay)=\")([^\"]*)\"")]
    private static partial Regex Listed();

    [GeneratedRegex(@"\bf([0-9]+)\b")]
    private static partial Regex Mentioned();

    [GeneratedRegex(@"((?:^|[&;\n])(?:_btn=|_chg=|f))((?:\d+(?:-[^.""~|=&%\s]+)?\.)?\d+)(?=%7C|[|=&~\n]|$)")]
    private static partial Regex Step();

    [GeneratedRegex("f?(?:\\d+(?:-[^.\"~|\\s]+)?\\.)?\\d+(?=[~|\\s]|$)")]
    private static partial Regex Token();
}
