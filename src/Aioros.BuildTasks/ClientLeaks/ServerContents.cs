using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace Aioros.BuildTasks.ClientLeaks;

/// <summary>
/// The published files that hold the content of a file under the project's <c>Server/</c> folder, whatever their name or
/// the way they got there (a link, a renaming copy), found by size and then by SHA-256, as Git identifies a file by the
/// hash of its content; links are followed, and a server file smaller than 16 bytes is left to the path checks, since
/// it would match every blank or trivial file.
/// </summary>
internal static class ServerContents
{
    private const long Smallest = 16;

    /// <summary>Each published file with the content of a server file, with that file relative to the project.</summary>
    public static IEnumerable<(string Target, string Source)> Copies(string project, IReadOnlyList<(string Path, string Relative)> published)
    {
        var folders = Directory.Exists(project) ? Directory.GetDirectories(project).Where(folder => string.Equals(Path.GetFileName(folder), "Server", StringComparison.OrdinalIgnoreCase)) : [];
        var servers = folders.SelectMany(folder => Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
            .Select(file => (Path: file, Size: Size(file)))
            .Where(file => file.Size >= Smallest)
            .GroupBy(file => file.Size)
            .ToDictionary(group => group.Key, group => group.Select(file => file.Path).OrderBy(file => file, StringComparer.Ordinal).ToList());
        if (servers.Count == 0)
        {
            yield break;
        }

        var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
        string Hash(string file)
        {
            if (!hashes.TryGetValue(file, out var hash))
            {
                using var stream = File.OpenRead(file);
                using var sha = SHA256.Create();
                hashes[file] = hash = Convert.ToBase64String(sha.ComputeHash(stream));
            }

            return hash;
        }

        foreach (var (path, relative) in published)
        {
            if (servers.TryGetValue(Size(path), out var candidates) && candidates.FirstOrDefault(candidate => Hash(candidate) == Hash(path)) is { } source)
            {
                yield return (relative, Relative(source, project));
            }
        }
    }

    private static long Size(string file) => new FileInfo(file).Length;

    private static string Relative(string file, string project)
    {
        var root = Path.GetFullPath(project).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(file);
        return (full.StartsWith(root, StringComparison.Ordinal) ? full.Substring(root.Length) : full).Replace('\\', '/');
    }
}
