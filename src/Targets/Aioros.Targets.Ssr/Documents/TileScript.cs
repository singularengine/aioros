using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Documents;

/// <summary>
/// The tile module of the framework's script, loaded only by pages holding a box without a length of its own whose image
/// brush shows a part of its bitmap or a stretched bitmap in a relative destination (<c>data-aioros-tile</c>): CSS cannot
/// cut or stretch a background image into a tile, and the tile depends on the box's size, which only layout gives, so the
/// module measures the box's padding box, works out the destination as Avalonia's <c>RelativeRect.ToPixels</c> does, and
/// sets the background to the served tile of that size (<c>?t=…</c>), at the destination when it does not tile and at minus
/// its offset when it does, again whenever the box changes size.
/// </summary>
public static class TileScript
{
    public const string Prefix = "/_aioros/tile/";

    private static readonly ScriptModule Module = new(Prefix, ScriptSources.Read("tile"));

    /// <summary>The module's source, as it is served.</summary>
    public static ReadOnlyMemory<byte> Bytes => Module.Bytes;

    /// <summary>The module's path, named by its hash.</summary>
    public static string Path => Module.Path;

    public static Task ServeAsync(HttpContext http, string name) => Module.ServeAsync(http, name);
}
