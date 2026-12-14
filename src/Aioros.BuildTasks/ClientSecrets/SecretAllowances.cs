using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Build.Framework;

namespace Aioros.BuildTasks.ClientSecrets;

/// <summary>
/// The project's <c>AiorosSecretScanAllow</c> items: each allows, in the published file it names, only the findings it
/// names exactly, as gitleaks' <c>.gitleaksignore</c> allows one finding by its fingerprint and GitHub's push protection
/// lets one detected secret through at a time: a <c>Key</c> allows the finding of that name, never a value format found
/// at it; a <c>Pattern</c> allows a name's or a generic secret's value it matches whole; a <c>Sha256</c> allows the value
/// it hashes, the only way to allow a provider's key; and nothing allows a private key. An entry allows exactly one
/// finding: one that matches two different values fails the publish. It remembers which entries allowed something, so
/// a stale one is reported.
/// </summary>
internal sealed class SecretAllowances
{
    private static readonly Regex Hexadecimal = new("^[0-9A-Fa-f]{64}$", SecretFormats.Linear, SecretFormats.Timeout);

    private readonly List<Entry> _entries;

    private SecretAllowances(List<Entry> entries, IReadOnlyList<string> problems)
    {
        _entries = entries;
        Problems = problems;
    }

    /// <summary>The entries that cannot be used, by the file they name.</summary>
    public IReadOnlyList<string> Problems { get; }

    /// <summary>The entries that matched more than one finding, which allow none of them, each named by its file and what it gives; a <c>Sha256</c> entry's finding is its value, wherever it appears.</summary>
    public IEnumerable<string> Broad => _entries.Where(entry => entry.Values.Count > 1).Select(entry => entry.Name).Distinct(StringComparer.OrdinalIgnoreCase);

    /// <summary>The entries that allowed nothing, each named by its file and what it gives.</summary>
    public IEnumerable<string> Unused => _entries.Where(entry => !entry.Used).Select(entry => entry.Name).Distinct(StringComparer.OrdinalIgnoreCase);

    public static SecretAllowances From(IEnumerable<ITaskItem> items)
    {
        var entries = new List<Entry>();
        var problems = new List<string>();
        foreach (var item in items)
        {
            var file = item.ItemSpec.Replace('\\', '/').TrimStart('/');
            var key = item.GetMetadata("Key");
            var sha = item.GetMetadata("Sha256");
            var pattern = Whole(item.GetMetadata("Pattern"));
            if ((key.Length == 0 && sha.Length == 0 && pattern is null) || pattern is { Valid: false } || (sha.Length > 0 && !Hexadecimal.IsMatch(sha)))
            {
                problems.Add(file);
                continue;
            }

            var given = key.Length > 0 ? $"Key=\"{key}\"" : sha.Length > 0 ? $"Sha256=\"{sha.ToLowerInvariant()}\"" : $"Pattern=\"{item.GetMetadata("Pattern")}\"";
            entries.Add(new Entry($"'{file}' with {given}", file, key.Length > 0 ? key : null, pattern?.Expression, sha.Length > 0 ? sha.ToLowerInvariant() : null));
        }

        return new SecretAllowances(entries, problems);
    }

    /// <summary>The lowercase hexadecimal SHA-256 of a value's UTF-8 bytes.</summary>
    public static string Hash(string value)
    {
        using var sha = SHA256.Create();
        return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(value)).Select(part => part.ToString("x2", System.Globalization.CultureInfo.InvariantCulture)));
    }

    /// <summary>Whether an entry allows the finding of what <paramref name="evidence"/> says in <paramref name="file"/>, named <paramref name="key"/> and holding <paramref name="value"/>.</summary>
    public bool Allows(string file, Evidence evidence, string? key, string value)
    {
        if (evidence is Evidence.PrivateKey)
        {
            return false;
        }

        var allowed = false;
        string? hash = null;
        foreach (var entry in _entries.Where(entry => string.Equals(entry.File, file, StringComparison.OrdinalIgnoreCase)))
        {
            if ((entry.Key is null || (evidence is Evidence.Name && string.Equals(entry.Key, key, StringComparison.OrdinalIgnoreCase)))
                && (entry.Pattern is null || (evidence is not Evidence.Provider && entry.Pattern.IsMatch(value)))
                && (entry.Sha256 is null || entry.Sha256 == (hash ??= Hash(value))))
            {
                entry.Used = true;
                entry.Values.Add(entry.Sha256 is null ? (key ?? string.Empty) + "\n" + value : value);
                allowed = true;
            }
        }

        return allowed;
    }

    private static (bool Valid, Regex? Expression)? Whole(string pattern)
    {
        if (pattern.Length == 0)
        {
            return null;
        }

        try
        {
            _ = new Regex(pattern, SecretFormats.Linear, SecretFormats.Timeout);
            var expression = new Regex("^(?:" + pattern + ")\\z", SecretFormats.Linear, SecretFormats.Timeout);
            return expression.IsMatch(string.Empty) ? (false, null) : (true, expression);
        }
        catch (Exception problem) when (problem is ArgumentException or NotSupportedException)
        {
            return (false, null);
        }
    }

    private sealed class Entry(string name, string file, string? key, Regex? pattern, string? sha256)
    {
        public string Name { get; } = name;

        public string File { get; } = file;

        public string? Key { get; } = key;

        public Regex? Pattern { get; } = pattern;

        public string? Sha256 { get; } = sha256;

        public bool Used { get; set; }

        public HashSet<string> Values { get; } = new(StringComparer.Ordinal);
    }
}
