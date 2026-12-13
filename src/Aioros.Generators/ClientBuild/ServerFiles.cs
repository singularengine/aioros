using System;

namespace Aioros.Generators.ClientBuild;

/// <summary>
/// The files a client build leaves out, as <c>Aioros.targets</c> selects them, whatever their case: <c>*.Loader.cs</c> but
/// client loaders (<c>*.Client.Loader.cs</c>), <c>*.Server.cs</c> and everything under the project's top-level
/// <c>Server/</c> folder, C# or not.
/// </summary>
internal static class ServerFiles
{
    public const string ClientLoader = ".Client.Loader.cs";

    public static bool Contains(string path, string directory)
    {
        var relative = directory.Length > 0 && path.StartsWith(directory, StringComparison.Ordinal) ? path.Substring(directory.Length).TrimStart('/', '\\') : path;
        return InFolder(relative)
            || relative.EndsWith(".Server.cs", StringComparison.OrdinalIgnoreCase)
            || (relative.EndsWith(".Loader.cs", StringComparison.OrdinalIgnoreCase) && !relative.EndsWith(ClientLoader, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Whether a file of any kind, relative to the project, is under its top-level <c>Server/</c> folder.</summary>
    public static bool InFolder(string relative) =>
        relative.StartsWith("Server/", StringComparison.OrdinalIgnoreCase) || relative.StartsWith("Server\\", StringComparison.OrdinalIgnoreCase);
}
