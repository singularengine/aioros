namespace Aioros.Runtime.Design;

/// <summary>Sources named relative to a project's folder, as tools name them: forward slashes, never leaving the folder.</summary>
public static class ProjectSources
{
    /// <summary>The full path of <paramref name="source"/> under <paramref name="projectDirectory"/>, or <see langword="null"/> when it is rooted or leaves the folder.</summary>
    public static string? PathOf(string projectDirectory, string source)
    {
        ArgumentNullException.ThrowIfNull(projectDirectory);
        if (string.IsNullOrWhiteSpace(source) || Path.IsPathRooted(source) || source.StartsWith('/') || source.StartsWith('\\'))
        {
            return null;
        }

        var root = Path.GetFullPath(projectDirectory);
        var full = Path.GetFullPath(Path.Combine(root, source.Replace('/', Path.DirectorySeparatorChar)));
        var prefix = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;
        return full.StartsWith(prefix, StringComparison.Ordinal) ? full : null;
    }

    /// <summary><paramref name="source"/> as tools name it: relative, with forward slashes.</summary>
    public static string Normalize(string source) => (source ?? string.Empty).Replace('\\', '/');
}
