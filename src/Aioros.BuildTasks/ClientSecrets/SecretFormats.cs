using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Aioros.BuildTasks.ClientSecrets;

/// <summary>
/// The formats of the values that look like a secret, each matched as a whole token and checked where its format allows
/// (a JSON Web Token's header, a connection string's other keys, a line's name), as gitleaks anchors its rules and GitHub's
/// secret scanning keeps provider patterns precise. Every pattern runs on .NET's non-backtracking engine where the runtime
/// has it, in time linear in the text as RE2 guarantees, so its boundaries are checked by hand around each match instead
/// of with lookarounds, and every check after a match reads a bounded window around it.
/// </summary>
internal static class SecretFormats
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    /// <summary>The non-backtracking engine when the runtime has it (.NET 7 and later), otherwise compiled backtracking bounded by the timeout.</summary>
    public static readonly RegexOptions Linear = RegexOptions.CultureInvariant | (Enum.IsDefined(typeof(RegexOptions), 1024) ? (RegexOptions)1024 : RegexOptions.Compiled);

    private const int Window = 256;

    private const string Word = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789_";

    private static readonly HashSet<string> Samples = new(StringComparer.Ordinal)
    {
        "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiIxMjM0NTY3ODkwIiwibmFtZSI6IkpvaG4gRG9lIiwiaWF0IjoxNTE2MjM5MDIyfQ.SflKxwRJSMeKKF2QT4fwpMeJf36POk6yJV_adQssw5c",
    };

    private static readonly Regex ConnectionKeys = new(
        "(?:^|;)[ \\t]*(?:server|host|data ?source|address|addr|network address|user ?id|uid|user ?name|user|database|initial catalog|port|dsn|provider)[ \\t]*=",
        Linear | RegexOptions.IgnoreCase | RegexOptions.Multiline, Timeout);

    /// <summary>The value formats, in the order they are reported, each with the check its candidates must pass.</summary>
    public static readonly IReadOnlyList<Format> Values =
    [
        new("a connection string's password", Evidence.Generic, Pattern("(?:^|;)[ \\t]*(?:password|pwd)[ \\t]*=[ \\t]*(?<value>[^;\\s\"'<>]+)", RegexOptions.IgnoreCase | RegexOptions.Multiline), null, null, Connection),
        new("a private key", Evidence.PrivateKey, Pattern("-----BEGIN [A-Z ]{0,64}PRIVATE KEY( BLOCK)?-----"), null, null, null),
        new("a GitHub token", Evidence.Provider, Pattern("gh[pousr]_[0-9A-Za-z]{30,}|github_pat_[0-9A-Za-z_]{20,}"), Word, Word, null),
        new("a Stripe key", Evidence.Provider, Pattern("[rs]k_(?:live|test)_[0-9A-Za-z]{10,}|whsec_[0-9A-Za-z]{20,}"), Word, Word, null),
        new("a Slack token", Evidence.Provider, Pattern("xox[abposr]-[0-9A-Za-z-]{10,}"), Word + "-", null, null),
        new("an AWS access key", Evidence.Provider, Pattern("(?:AKIA|ASIA)[0-9A-Z]{16}"), Word, Word, null),
        new("a Google API key", Evidence.Provider, Pattern("AIza[0-9A-Za-z_-]{35}"), Word + "+/-", Word + "+/=-", null),
        new("a JSON Web Token", Evidence.Provider, Pattern("eyJ[0-9A-Za-z_-]{8,}\\.eyJ[0-9A-Za-z_-]{8,}\\.[0-9A-Za-z_-]{8,}"), Word + "-", Word + "-", Token),
        new("a password in a URL", Evidence.Generic, Pattern("://[^\\s:/@?#\"'<>]{0,256}:(?<value>[^\\s/@?#\"'<>]{1,256})@"), null, null, Unplaceheld) { Lead = Scheme },
        new("an assigned secret", Evidence.Name, Pattern("(?:=[ \\t]*(?:\"(?<value>[^\"\\r\\n]{3,256})\"|'(?<value>[^'\\r\\n]{3,256})')|[=:][ \\t]*[\"']?(?<value>[^\\s\"']{3,})[\"']?)[ \\t]*,?[ \\t]*\\r?$", RegexOptions.Multiline), null, null, Unassigned) { Lead = Assignment },
    ];

    private static Regex Pattern(string pattern, RegexOptions options = RegexOptions.None) => new(pattern, Linear | options, Timeout);

    private static bool Connection(string text, Match match)
    {
        var from = match.Index;
        var stop = Math.Max(0, match.Index - Window);
        while (from > stop && text[from - 1] != '\n')
        {
            from--;
        }

        var to = match.Index + match.Length;
        var end = Math.Min(text.Length, to + Window);
        while (to < end && text[to] != '\n')
        {
            to++;
        }

        return ConnectionKeys.Match(text, from, to - from).Success && !SecretNames.Placeholder(match.Groups["value"].Value);
    }

    private static bool Unplaceheld(string text, Match match) => !SecretNames.Placeholder(match.Groups["value"].Value);

    /// <summary>Whether an assigned value is not a placeholder; a capitalized word reads as a label only after a <c>:</c>, as in a translation, never after an <c>=</c>.</summary>
    private static bool Unassigned(string text, Match match) => !SecretNames.Placeholder(match.Groups["value"].Value, labels: match.Value[0] == ':');

    /// <summary>Where a URL's scheme starts, before its <c>://</c>: a letter, then up to 31 letters, digits, <c>+</c>, <c>.</c> or <c>-</c>.</summary>
    private static Lead? Scheme(string text, Match match)
    {
        var start = match.Index;
        while (start > 0 && match.Index - start < 32 && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] is '+' or '.' or '-'))
        {
            start--;
        }

        while (start < match.Index && !char.IsLetter(text[start]))
        {
            start++;
        }

        return match.Index - start >= 2 ? new Lead(start, null) : null;
    }

    /// <summary>
    /// The name a line assigns its value to, read back from the <c>=</c> or <c>:</c> to the start of the line: indentation,
    /// an optional <c>export </c> or YAML <c>- </c>, and a name of at most 128 letters, digits, <c>_</c>, <c>.</c> or <c>-</c>,
    /// quoted or not; null when the line is not such an assignment or its name does not name a secret.
    /// </summary>
    private static Lead? Assignment(string text, Match match)
    {
        var end = Skip(text, match.Index, " \t");
        var quoted = end > 0 && text[end - 1] is '"' or '\'';
        end -= quoted ? 1 : 0;
        var start = end;
        while (start > 0 && end - start < 128 && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] is '_' or '.' or '-'))
        {
            start--;
        }

        if (start == end)
        {
            return null;
        }

        var name = text.Substring(start, end - start);
        var line = Opening(text, Skip(text, start - (quoted && start > 0 && text[start - 1] is '"' or '\'' ? 1 : 0), " \t"));
        return (line == 0 || text[line - 1] == '\n') && SecretNames.Line(name, Format.Value(match)) ? new Lead(line, name) : null;
    }

    private static int Opening(string text, int line)
    {
        if (line > 0 && text[line - 1] == '-')
        {
            return Skip(text, line - 1, " \t");
        }

        return line >= 6 && string.CompareOrdinal(text, line - 6, "export", 0, 6) == 0 && (line == 6 || text[line - 7] is ' ' or '\t' or '\n')
            ? Skip(text, line - 6, " \t")
            : line;
    }

    private static int Skip(string text, int index, string characters)
    {
        while (index > 0 && characters.IndexOf(text[index - 1]) >= 0)
        {
            index--;
        }

        return index;
    }

    private static bool Token(string text, Match match)
    {
        if (Samples.Contains(match.Value))
        {
            return false;
        }

        var header = match.Value.Substring(0, match.Value.IndexOf('.')).Replace('-', '+').Replace('_', '/');
        header = header.PadRight((header.Length + 3) / 4 * 4, '=');
        try
        {
            using var document = JsonDocument.Parse(Convert.FromBase64String(header));
            return document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("alg", out _);
        }
        catch (Exception problem) when (problem is FormatException or JsonException)
        {
            return false;
        }
    }
}

/// <summary>
/// What a finding is, which decides how an <c>AiorosSecretScanAllow</c> entry may allow it: a secret-like name (by its
/// key, a pattern on its value or the value's hash), a generic secret such as a password (by a pattern or the hash), a
/// provider's key (by the hash only) or a private key (never).
/// </summary>
internal enum Evidence
{
    Name,
    Generic,
    Provider,
    PrivateKey,
}

/// <summary>
/// A value format: the kind it is reported as, what it is, its pattern, the characters that may not touch it on either
/// side, and the check a candidate must pass, if any.
/// </summary>
internal sealed class Format(string kind, Evidence evidence, Regex pattern, string? before, string? after, Func<string, Match, bool>? check)
{
    /// <summary>Where a finding starts and the name it is assigned to, read around a match whose pattern starts at a literal; null when the match is not a finding.</summary>
    public Func<string, Match, Lead?>? Lead { get; set; }

    public string Kind { get; } = kind;

    public Evidence Evidence { get; } = evidence;

    public Regex Pattern { get; } = pattern;

    /// <summary>The value a match holds: the secret itself where the pattern captures it, otherwise the whole match.</summary>
    public static string Value(Match match) => match.Groups["value"] is { Success: true } value ? value.Value : match.Value;

    /// <summary>Where a match that is a whole token passing the format's check starts, with the name it is assigned to; null when it is not a finding.</summary>
    public Lead? Holds(string text, Match match)
    {
        var end = match.Index + match.Length;
        var whole = (before is null || match.Index == 0 || before.IndexOf(text[match.Index - 1]) < 0)
            && (after is null || end == text.Length || after.IndexOf(text[end]) < 0)
            && (check?.Invoke(text, match) ?? true);
        return !whole ? null : Lead is { } lead ? lead(text, match) : new Lead(match.Index, null);
    }
}

/// <summary>Where a finding starts in the text, and the name of the line that assigns it, if any.</summary>
internal sealed class Lead(int index, string? name)
{
    public int Index { get; } = index;

    public string? Name { get; } = name;
}
