using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Documents;

/// <summary>
/// The share module of the framework's script, loaded only by pages holding grids whose columns share their sizes across
/// a bound list (<c>data-aioros-shares</c>, LAYOUT-205): as Avalonia's <c>SharedSizeScope</c> sizes every column of a group
/// to the widest of its members and lays the scope out again when a member changes, the module reads each member grid's
/// laid out tracks with the groups' widths cleared, sets each group's widest on its scope (<c>data-aioros-share</c>) as
/// the custom property the columns read, and measures again whenever a cell of a member changes size.
/// </summary>
public static class ShareScript
{
    public const string Prefix = "/_aioros/share/";

    private static readonly ScriptModule Module = new(Prefix, ScriptSources.Read("share"));

    /// <summary>The module's source, as it is served.</summary>
    public static ReadOnlyMemory<byte> Bytes => Module.Bytes;

    /// <summary>The module's path, named by its hash.</summary>
    public static string Path => Module.Path;

    public static Task ServeAsync(HttpContext http, string name) => Module.ServeAsync(http, name);
}
