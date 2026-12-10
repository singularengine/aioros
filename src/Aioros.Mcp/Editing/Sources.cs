using Aioros.Routing.Files;

namespace Aioros.Mcp.Editing;

/// <summary>A source: a path relative to the app's folder, with forward slashes, that stays inside it.</summary>
public static class Sources
{
    public static string Normalize(string source) => (source ?? string.Empty).Replace('\\', '/');

    /// <summary>The source's file, or none when the source leaves the app's folder.</summary>
    public static string? PathOf(McpApp app, string source)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (source.Length == 0 || source[0] is '/' or '\\' || Path.IsPathRooted(source))
        {
            return null;
        }

        var root = app.Root;
        var path = Path.GetFullPath(Path.Combine(root, source));
        return path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal) ? path : null;
    }

    /// <summary>The source's file, in the app's folder or in the folder of a project the app references (a library control); none for any other source.</summary>
    public static async Task<string?> PathOfAsync(McpApp app, string source, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (PathOf(app, source) is { } file)
        {
            return file;
        }

        var projects = await Aioros.Runtime.Design.ReferencedProjects.ReadAsync(app.Root, cancellationToken);
        return Aioros.Runtime.Design.ReferencedProjects.Find(projects, app.Root, source) is { } library ? Path.Combine(library.Project.Directory, library.Resource) : null;
    }

    /// <summary>What the source is to the app: <c>page</c>, <c>layout</c>, <c>view</c>, <c>app</c>, <c>component</c> (a library control, outside the app's folder) or <c>other</c>.</summary>
    public static string KindOf(string source)
    {
        var name = Path.GetFileName(source);
        var paged = source.StartsWith(FileRoutes.PagesFolder + "/", StringComparison.Ordinal);
        return name switch
        {
            _ when source.StartsWith("../", StringComparison.Ordinal) && source.EndsWith(".axaml", StringComparison.Ordinal) => "component",
            "App.axaml" when !source.Contains('/', StringComparison.Ordinal) => "app",
            FileRoutes.PageFile or FileRoutes.NotFoundFile or FileRoutes.ErrorFile or FileRoutes.NativeOnlyFile when paged => "page",
            FileRoutes.LayoutFile when paged => "layout",
            _ when source.EndsWith(".axaml", StringComparison.Ordinal) && (paged || source.StartsWith("Views/", StringComparison.Ordinal)) => "view",
            _ => "other",
        };
    }
}
