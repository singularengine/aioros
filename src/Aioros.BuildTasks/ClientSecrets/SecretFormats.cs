using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Aioros.BuildTasks.ClientSecrets;

/// <summary>
/// What looks like a secret: the names of configuration keys that hold one, and the formats of well-known credentials,
/// each matched as a whole token and checked where its format allows (a JSON Web Token's header, a connection string's
/// other keys), as gitleaks anchors its rules and GitHub's secret scanning keeps provider patterns precise; an ambiguous
/// <c>Key</c> counts only for a value as random as a key, as gitleaks asks a generic key for a minimum entropy.
/// </summary>
internal static class SecretFormats
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private const RegexOptions Options = RegexOptions.CultureInvariant | RegexOptions.Compiled;

    private static readonly HashSet<string> Whole = new(StringComparer.Ordinal) { "token", "pwd", "credential", "credentials" };

    private static readonly string[] Endings =
    [
        "connectionstring", "connectionstrings", "connstr", "secret", "secrets", "password", "passwd", "passphrase",
        "apikey", "accesskey", "secretkey", "privatekey", "signingkey", "encryptionkey", "masterkey",
        "accesstoken", "refreshtoken", "bearertoken", "authtoken", "apitoken",
    ];

    private static readonly HashSet<string> Samples = new(StringComparer.Ordinal)
    {
        "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiIxMjM0NTY3ODkwIiwibmFtZSI6IkpvaG4gRG9lIiwiaWF0IjoxNTE2MjM5MDIyfQ.SflKxwRJSMeKKF2QT4fwpMeJf36POk6yJV_adQssw5c",
    };

    private static readonly Regex ConnectionKeys = new(
        "(?:^|;)[ \\t]*(?:server|host|data ?source|address|addr|network address|user ?id|uid|user ?name|user|database|initial catalog|port|dsn|provider)[ \\t]*=",
        Options | RegexOptions.IgnoreCase | RegexOptions.Multiline, Timeout);

    private static readonly byte[] Digits = Alphabet();

    /// <summary>The value formats, in the order they are reported, each with the check its candidates must pass.</summary>
    public static readonly IReadOnlyList<Format> Values =
    [
        new("a connection string's password", new Regex("(?:^|;)[ \\t]*(?:password|pwd)[ \\t]*=[ \\t]*[^;\\s]", Options | RegexOptions.IgnoreCase | RegexOptions.Multiline, Timeout), Connection),
        new("a private key", new Regex("-----BEGIN [A-Z ]*PRIVATE KEY( BLOCK)?-----", Options, Timeout), null),
        new("a GitHub token", new Regex("(?<![A-Za-z0-9_])(gh[pousr]_[0-9A-Za-z]{30,}|github_pat_[0-9A-Za-z_]{20,})(?![A-Za-z0-9_])", Options, Timeout), null),
        new("a Stripe key", new Regex("(?<![A-Za-z0-9_])([rs]k_(live|test)_[0-9A-Za-z]{10,}|whsec_[0-9A-Za-z]{20,})(?![A-Za-z0-9_])", Options, Timeout), null),
        new("a Slack token", new Regex("(?<![A-Za-z0-9_-])xox[abposr]-[0-9A-Za-z-]{10,}", Options, Timeout), null),
        new("an AWS access key", new Regex("(?<![A-Za-z0-9])(AKIA|ASIA)[0-9A-Z]{16}(?![A-Za-z0-9])", Options, Timeout), null),
        new("a Google API key", new Regex("(?<![A-Za-z0-9_+/-])AIza[0-9A-Za-z_-]{35}(?![A-Za-z0-9_+/=-])", Options, Timeout), null),
        new("a JSON Web Token", new Regex("(?<![A-Za-z0-9_-])eyJ[0-9A-Za-z_-]{8,}\\.eyJ[0-9A-Za-z_-]{8,}\\.[0-9A-Za-z_-]{8,}(?![A-Za-z0-9_-])", Options, Timeout), Token),
    ];

    /// <summary>Whether a configuration path's segment names a secret, given the value it holds when it is a string.</summary>
    public static bool Named(string segment, string? value, bool last)
    {
        var name = new string([.. segment.Where(character => character is not ('-' or '_' or '.')).Select(char.ToLowerInvariant)]);
        return Whole.Contains(name)
            || Endings.Any(ending => name.EndsWith(ending, StringComparison.Ordinal))
            || (last && name == "key" && value is not null && Random(value));
    }

    /// <summary>
    /// The base64 runs of a text that decode to printable text, with where each starts: at least 32 characters, decoded
    /// once and only up to 64 KB, as gitleaks decodes printable base64 to a bounded depth.
    /// </summary>
    public static IEnumerable<(int Index, string Text)> Decoded(string text, int from, int limit)
    {
        var start = from;
        while (start > 0 && start < text.Length && IsDigit(text[start - 1]))
        {
            start++;
        }

        var index = start;
        while (index < limit)
        {
            if (!IsDigit(text[index]))
            {
                index++;
                continue;
            }

            var end = index;
            while (end < text.Length && IsDigit(text[end]))
            {
                end++;
            }

            if (end - index >= 32 && Prefix(text, index) && Printable(text.Substring(index, Math.Min(end - index, 65536))) is { } decoded)
            {
                yield return (index, decoded);
            }

            index = end;
        }
    }

    private static bool IsDigit(char character) => character < 128 && Digits[character] != 0xFF;

    /// <summary>Whether the first 32 characters of a run decode to at least 90% printable bytes, read without allocating.</summary>
    private static bool Prefix(string text, int index)
    {
        var refused = 0;
        for (var quartet = 0; quartet < 8; quartet++)
        {
            var at = index + (quartet * 4);
            var bits = (Digits[text[at]] << 18) | (Digits[text[at + 1]] << 12) | (Digits[text[at + 2]] << 6) | Digits[text[at + 3]];
            refused += (Unprintable(bits >> 16) ? 1 : 0) + (Unprintable((bits >> 8) & 0xFF) ? 1 : 0) + (Unprintable(bits & 0xFF) ? 1 : 0);
            if (refused > 2)
            {
                return false;
            }
        }

        return true;
    }

    private static bool Unprintable(int value) => value is not (>= 32 and < 127 or '\t' or '\r' or '\n');

    private static byte[] Alphabet()
    {
        var digits = Enumerable.Repeat((byte)0xFF, 128).ToArray();
        const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
        for (var index = 0; index < Letters.Length; index++)
        {
            digits[Letters[index]] = (byte)index;
        }

        digits['+'] = digits['-'] = 62;
        digits['/'] = digits['_'] = 63;
        return digits;
    }

    private static string? Printable(string run)
    {
        var standard = run.Replace('-', '+').Replace('_', '/');
        var length = standard.Length / 4 * 4;
        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(standard.Substring(0, length));
        }
        catch (FormatException)
        {
            return null;
        }

        var printable = bytes.Count(value => value is >= 32 and < 127 or (byte)'\t' or (byte)'\r' or (byte)'\n');
        return printable * 10 >= bytes.Length * 9 ? Encoding.ASCII.GetString(bytes) : null;
    }

    private static bool Random(string value)
    {
        if (value.Length < 16 || value.Any(char.IsWhiteSpace))
        {
            return false;
        }

        var entropy = value.GroupBy(character => character).Sum(group =>
        {
            var share = (double)group.Count() / value.Length;
            return -share * Math.Log(share, 2);
        });
        return entropy >= 3.5;
    }

    private static bool Connection(string text, Match match)
    {
        var start = text.LastIndexOf('\n', match.Index) + 1;
        var end = text.IndexOf('\n', match.Index);
        var line = text.Substring(start, (end < 0 ? text.Length : end) - start);
        return ConnectionKeys.IsMatch(line);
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

/// <summary>A value format: the kind it is reported as, its pattern, and the check a candidate must pass, if any.</summary>
internal sealed class Format(string kind, Regex pattern, Func<string, Match, bool>? check)
{
    public string Kind { get; } = kind;

    public Regex Pattern { get; } = pattern;

    public bool Holds(string text, Match match) => check?.Invoke(text, match) ?? true;
}
