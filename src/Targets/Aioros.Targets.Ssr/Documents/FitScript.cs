using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Documents;

/// <summary>
/// The fit module of the framework's script, loaded only by pages holding a <c>Viewbox</c> whose child shows the model's
/// values (<c>data-aioros-fit</c>): as Avalonia's <c>Viewbox</c> measures its child with unbounded room and scales it by
/// its <c>Stretch</c> and <c>StretchDirection</c> (<c>MediaExtensions.CalculateScaling</c>) into the room it is given,
/// the module measures the child at its own size and scales it from its corner, aligned by the viewbox's alignment over the room left when it is smaller than the box and from the box's corner when it overflows it, again
/// whenever the box or the child changes size; an axis the box is not given takes the scaled child's length.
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
