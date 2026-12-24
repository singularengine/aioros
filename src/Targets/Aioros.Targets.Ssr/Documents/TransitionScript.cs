using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Documents;

/// <summary>
/// The transition module of the framework's script, loaded only by pages holding a <c>TransitioningContentControl</c>
/// with a page transition (<c>data-aioros-transition</c>): when an answer changes the content it shows, the content it
/// showed stays over the new one in an inert layer, its fields unnamed, and leaves as Avalonia's transition takes the old
/// presenter out while the new one comes in, both at once and for its duration with each one's easing: a cross-fade
/// fades it out and the new content in, a page slide moves it out one way and the new content in from the other, a 3D
/// rotation turns both as two faces of a cube about the box's center, a quarter turn each (Avalonia's
/// <c>Rotate3DTransition</c>, its depth the box's length unless it names one), and the layer is removed once it has left. The content a page opens with, an answer that writes the same content, and a
/// visitor who prefers reduced motion play nothing.
/// </summary>
public static class TransitionScript
{
    public const string Prefix = "/_aioros/transition/";

    private static readonly ScriptModule Module = new(Prefix, ScriptSources.Read("transition"));

    public static string Path => Module.Path;

    /// <summary>The module's source, as it is served.</summary>
    public static ReadOnlyMemory<byte> Bytes => Module.Bytes;

    public static Task ServeAsync(HttpContext http, string name) => Module.ServeAsync(http, name);
}
