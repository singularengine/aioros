using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Build.Framework;

namespace Aioros.BuildTasks.ClientLeaks;

/// <summary>
/// The project's <c>AiorosServerContentAllow</c> items: each allows one published file, by its path in the publish folder,
/// to hold the content of the one server file its <c>Source</c> names, for a client file that is legitimately the same
/// as a server one; never a server file published under its own path or by a publish item, and never a whole folder, as
/// GitHub's push protection lets one detected secret through at a time. It remembers which entries allowed something, so a
/// stale one is reported.
/// </summary>
internal sealed class ServerContentAllowances
{
    private readonly List<Entry> _entries;

    private ServerContentAllowances(List<Entry> entries, IReadOnlyList<string> problems)
    {
        _entries = entries;
        Problems = problems;
    }

    /// <summary>The published files of the entries that name no server file.</summary>
    public IReadOnlyList<string> Problems { get; }

    /// <summary>The published files of the entries that allowed nothing.</summary>
    public IEnumerable<string> Unused => _entries.Where(entry => !entry.Used).Select(entry => entry.Target).Distinct(StringComparer.OrdinalIgnoreCase);

    public static ServerContentAllowances From(IEnumerable<ITaskItem> items)
    {
        var entries = new List<Entry>();
        var problems = new List<string>();
        foreach (var item in items)
        {
            var target = Normalized(item.ItemSpec);
            var source = Normalized(item.GetMetadata("Source"));
            if (source.Length == 0)
            {
                problems.Add(target);
                continue;
            }

            entries.Add(new Entry(target, source));
        }

        return new ServerContentAllowances(entries, problems);
    }

    /// <summary>Whether an entry allows the published file <paramref name="target"/> to hold the content of the server file <paramref name="source"/>.</summary>
    public bool Allows(string target, string source)
    {
        var allowed = false;
        foreach (var entry in _entries.Where(entry => string.Equals(entry.Target, target, StringComparison.OrdinalIgnoreCase) && string.Equals(entry.Source, source, StringComparison.OrdinalIgnoreCase)))
        {
            entry.Used = true;
            allowed = true;
        }

        return allowed;
    }

    private static string Normalized(string path)
    {
        var normalized = path.Replace('\\', '/');
        while (normalized.StartsWith("./", StringComparison.Ordinal))
        {
            normalized = normalized.Substring(2);
        }

        return normalized.TrimStart('/');
    }

    private sealed class Entry(string target, string source)
    {
        public string Target { get; } = target;

        public string Source { get; } = source;

        public bool Used { get; set; }
    }
}
