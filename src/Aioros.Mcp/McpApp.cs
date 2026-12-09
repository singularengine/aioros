namespace Aioros.Mcp;

/// <summary>
/// The app <c>aioros mcp</c> works on: the folder it was started in, the app's project relative to it (none when the folder
/// has no app), and the tool's Aioros version.
/// </summary>
public sealed record McpApp(string Folder, string? Project, string Version)
{
    /// <summary>The app's own folder, where its <c>Pages</c> are and its sources are relative to.</summary>
    public string Root => Path.GetFullPath(Path.Combine(Folder, Path.GetDirectoryName(Project) ?? string.Empty));

    /// <summary>The app's root namespace, its project's name, as the template names it.</summary>
    public string Namespace => Path.GetFileNameWithoutExtension(Project) ?? "App";
}
