using System.Collections.Immutable;
using System.Xml.Linq;

namespace Aioros.Runtime.Design;

/// <summary>A project the app references, directly or through another reference: its folder and the assembly it builds.</summary>
public sealed record ReferencedProject(string Directory, string AssemblyName);

/// <summary>A source in a referenced project's folder: the project, and the file's path inside it, as its build names the XAML resource.</summary>
public sealed record LibrarySource(ReferencedProject Project, string Resource);

/// <summary>
/// The projects an app references, read from its project file and theirs (<c>ProjectReference</c>), as <c>dotnet watch</c>
/// maps a changed file to the project that compiles it through the project graph.
/// </summary>
public static class ReferencedProjects
{
    /// <summary>The projects the app in <paramref name="projectDirectory"/> references, transitively; none when the folder has no project file.</summary>
    public static async Task<ImmutableArray<ReferencedProject>> ReadAsync(string projectDirectory, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(projectDirectory);
        var root = Directory.Exists(projectDirectory)
            ? Directory.EnumerateFiles(projectDirectory, "*.csproj").Order(StringComparer.Ordinal).FirstOrDefault()
            : null;
        if (root is null)
        {
            return [];
        }

        var seen = new HashSet<string>(StringComparer.Ordinal) { Path.GetFullPath(root) };
        var pending = new Queue<string>([Path.GetFullPath(root)]);
        var found = ImmutableArray.CreateBuilder<ReferencedProject>();
        while (pending.TryDequeue(out var project))
        {
            foreach (var reference in await ReferencesAsync(project, cancellationToken))
            {
                if (!seen.Add(reference) || !File.Exists(reference))
                {
                    continue;
                }

                found.Add(new ReferencedProject(Path.GetDirectoryName(reference)!, await AssemblyNameAsync(reference, cancellationToken)));
                pending.Enqueue(reference);
            }
        }

        return found.ToImmutable();
    }

    /// <summary>The referenced project whose folder holds <paramref name="source"/>, named relative to <paramref name="projectDirectory"/>, with the file's path inside it; none for any other source.</summary>
    public static LibrarySource? Find(ImmutableArray<ReferencedProject> projects, string projectDirectory, string source)
    {
        ArgumentNullException.ThrowIfNull(projectDirectory);
        if (string.IsNullOrWhiteSpace(source) || Path.IsPathRooted(source) || source.StartsWith('/') || source.StartsWith('\\'))
        {
            return null;
        }

        var full = Path.GetFullPath(Path.Combine(Path.GetFullPath(projectDirectory), source.Replace('/', Path.DirectorySeparatorChar)));
        foreach (var project in projects.OrderByDescending(static project => project.Directory.Length))
        {
            var prefix = project.Directory.EndsWith(Path.DirectorySeparatorChar) ? project.Directory : project.Directory + Path.DirectorySeparatorChar;
            if (full.StartsWith(prefix, StringComparison.Ordinal))
            {
                return new LibrarySource(project, full[prefix.Length..].Replace(Path.DirectorySeparatorChar, '/'));
            }
        }

        return null;
    }

    private static async Task<IEnumerable<string>> ReferencesAsync(string project, CancellationToken cancellationToken)
    {
        var document = await LoadAsync(project, cancellationToken);
        var folder = Path.GetDirectoryName(project)!;
        return document.Descendants().Where(static element => element.Name.LocalName == "ProjectReference")
            .Select(static element => element.Attribute("Include")?.Value)
            .OfType<string>()
            .Select(include => Path.GetFullPath(Path.Combine(folder, include.Replace('\\', Path.DirectorySeparatorChar))))
            .ToList();
    }

    private static async Task<string> AssemblyNameAsync(string project, CancellationToken cancellationToken)
    {
        var named = (await LoadAsync(project, cancellationToken)).Descendants().FirstOrDefault(static element => element.Name.LocalName == "AssemblyName")?.Value.Trim();
        return string.IsNullOrEmpty(named) ? Path.GetFileNameWithoutExtension(project) : named;
    }

    private static async Task<XDocument> LoadAsync(string project, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(project);
        return await XDocument.LoadAsync(stream, LoadOptions.None, cancellationToken);
    }
}
