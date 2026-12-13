using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Build.Framework;

namespace Aioros.BuildTasks.ClientSecrets;

/// <summary>
/// The project's <c>AiorosSecretScanAllow</c> items: each allows, in the published file it names, the findings at its
/// <c>Key</c> or whose value matches its <c>Pattern</c>, never a whole file, as gitleaks' allowlists name a path with a
/// regular expression on the secret; it remembers which entries allowed something, so a stale one is reported.
/// </summary>
internal sealed class SecretAllowances
{
    private readonly List<Entry> _entries;

    private SecretAllowances(List<Entry> entries, IReadOnlyList<string> problems)
    {
        _entries = entries;
        Problems = problems;
    }

    /// <summary>The entries that cannot be used, by the file they name.</summary>
    public IReadOnlyList<string> Problems { get; }

    /// <summary>The files of the entries that allowed nothing.</summary>
    public IEnumerable<string> Unused => _entries.Where(entry => !entry.Used).Select(entry => entry.File).Distinct(StringComparer.OrdinalIgnoreCase);

    public static SecretAllowances From(IEnumerable<ITaskItem> items)
    {
        var entries = new List<Entry>();
        var problems = new List<string>();
        foreach (var item in items)
        {
            var file = item.ItemSpec.Replace('\\', '/').TrimStart('/');
            var key = item.GetMetadata("Key");
            var pattern = item.GetMetadata("Pattern");
            Regex? expression = null;
            if (pattern.Length > 0)
            {
                try
                {
                    expression = new Regex(pattern, RegexOptions.CultureInvariant, SecretFormats.Timeout);
                }
                catch (ArgumentException)
                {
                    problems.Add(file);
                    continue;
                }
            }

            if (key.Length == 0 && expression is null)
            {
                problems.Add(file);
                continue;
            }

            entries.Add(new Entry(file, key.Length > 0 ? key : null, expression));
        }

        return new SecretAllowances(entries, problems);
    }

    /// <summary>Whether an entry allows the finding in <paramref name="file"/> at <paramref name="key"/> holding <paramref name="value"/>.</summary>
    public bool Allows(string file, string? key, string value)
    {
        var allowed = false;
        foreach (var entry in _entries.Where(entry => string.Equals(entry.File, file, StringComparison.OrdinalIgnoreCase)))
        {
            if ((entry.Key is null || string.Equals(entry.Key, key, StringComparison.OrdinalIgnoreCase)) && (entry.Pattern is null || entry.Pattern.IsMatch(value)))
            {
                entry.Used = true;
                allowed = true;
            }
        }

        return allowed;
    }

    private sealed class Entry(string file, string? key, Regex? pattern)
    {
        public string File { get; } = file;

        public string? Key { get; } = key;

        public Regex? Pattern { get; } = pattern;

        public bool Used { get; set; }
    }
}
