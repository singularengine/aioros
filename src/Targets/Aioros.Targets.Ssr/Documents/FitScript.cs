using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Documents;

/// <summary>
/// The fit module of the framework's script, loaded only by pages holding a stretched <c>Viewbox</c> whose child shows
/// the model's values (<c>data-aioros-fit</c>), a text it narrows, or a dock panel it shares: as Avalonia's <c>Viewbox</c> measures its child with unbounded room and
/// scales it by its <c>Stretch</c> and <c>StretchDirection</c> (<c>MediaExtensions.CalculateScaling</c>) into the room its
/// parent measures it with, the module measures the child at its own size and each axis's room as the mark names it (the
/// viewbox's own length, its stretched slot, its slot measured at full length, or none along an unbounded axis), scales
/// the child from its corner, gives the viewbox the scaled length where its slot does not stretch it, and aligns the child
/// inside where it does, a child that overflows kept at the corner, again whenever the box or the child changes size.
/// It also narrows a wrapping text in a box sized by its content (<c>data-aioros-shrink</c>) to its widest line, as
/// Avalonia's <c>TextBlock</c> desires it, letting it stretch again to the room wider content gives its box, on each
/// load, answer and resize. And it sizes the tracks of a dock panel whose children docked on one axis do not fit
/// (<c>data-aioros-dock</c>) as Avalonia's <c>DockPanel</c> arranges them, each at the smaller of what it wants and what
/// the children before it left, where a grid would share the room among them.
/// </summary>
public static class FitScript
{
    public const string Prefix = "/_aioros/fit/";

    private static readonly ScriptModule Module = new(Prefix, ScriptSources.Read("fit"));

    /// <summary>The module's source, as it is served.</summary>
    public static ReadOnlyMemory<byte> Bytes => Module.Bytes;

    /// <summary>The module's path, named by its hash.</summary>
    public static string Path => Module.Path;

    public static Task ServeAsync(HttpContext http, string name) => Module.ServeAsync(http, name);
}
