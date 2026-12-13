using System.Collections.Immutable;

namespace Aioros.Mcp;

/// <summary>
/// The app <c>aioros mcp</c> works on: the folder it was started in, the app's project relative to it (none when the folder
/// has no app), and the tool's Aioros version.
/// </summary>
public sealed record McpApp(string Folder, string? Project, string Version)
{
    /// <summary>The apps found when the folder holds several and none was chosen (<c>--project</c>): the session then answers only <c>app_ambiguous</c>.</summary>
    public ImmutableArray<string> Candidates { get; init; } = [];

    /// <summary>Whether the folder holds several apps and none was chosen.</summary>
    public bool Ambiguous => Project is null && Candidates.Length > 1;

    /// <summary>The app's own folder, where its <c>Pages</c> are and its sources are relative to.</summary>
    public string Root => Path.GetFullPath(Path.Combine(Folder, Path.GetDirectoryName(Project) ?? string.Empty));

    /// <summary>The app's root namespace, its project's name, as the template names it.</summary>
    public string Namespace => Path.GetFileNameWithoutExtension(Project) ?? "App";
}
