using System.Collections.Generic;
using System.Linq;
using Microsoft.Build.Framework;

namespace Aioros.BuildTasks.ClientLeaks;

/// <summary>
/// The publish's items the leak check reads beside the published files: each published file with its source and its path
/// in the publish folder, each embedded resource with its source and the names it is embedded under, and the project's
/// root namespace, which names the resources of its <c>Server/</c> folder.
/// </summary>
internal sealed class ServerItems(IReadOnlyList<(string Source, string Target)> published, IReadOnlyList<(string Source, IReadOnlyList<string> Names)> resources, string rootNamespace)
{
    public IReadOnlyList<(string Source, string Target)> Published { get; } = published;

    public IReadOnlyList<(string Source, IReadOnlyList<string> Names)> Resources { get; } = resources;

    public string RootNamespace { get; } = rootNamespace;

    public static ServerItems From(IEnumerable<ITaskItem> published, IEnumerable<ITaskItem> resources, string rootNamespace) => new(
        [.. published.Select(item => (item.GetMetadata("FullPath"), item.GetMetadata("RelativePath").Replace('\\', '/')))],
        [.. resources.Select(item => (item.GetMetadata("FullPath"), Names(item)))],
        rootNamespace);

    private static IReadOnlyList<string> Names(ITaskItem resource)
    {
        var logical = resource.GetMetadata("LogicalName");
        var manifest = resource.GetMetadata("ManifestResourceName");
        return logical.Length > 0 ? [logical]
            : manifest.Length > 0 ? [manifest, manifest + ".resources"]
            : [];
    }
}
