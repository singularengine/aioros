using System;

namespace Aioros.Generators.ClientBuild;

/// <summary>
/// The files a client build leaves out, as <c>Aioros.targets</c> selects them: <c>*.Loader.cs</c> but client loaders
/// (<c>*.Client.Loader.cs</c>), <c>*.Server.cs</c> and everything under the project's top-level <c>Server/</c> folder.
/// </summary>
internal static class ServerFiles
{
    public const string ClientLoader = ".Client.Loader.cs";

    public static bool Contains(string path, string directory)
    {
        var relative = directory.Length > 0 && path.StartsWith(directory, StringComparison.Ordinal) ? path.Substring(directory.Length).TrimStart('/', '\\') : path;
        return relative.StartsWith("Server/", StringComparison.Ordinal)
            || relative.StartsWith("Server\\", StringComparison.Ordinal)
            || relative.EndsWith(".Server.cs", StringComparison.Ordinal)
            || (relative.EndsWith(".Loader.cs", StringComparison.Ordinal) && !relative.EndsWith(ClientLoader, StringComparison.Ordinal));
    }
}
