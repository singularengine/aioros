using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Documents;

/// <summary>
/// The events module of the framework's script, loaded only by pages holding a control whose app code handles an input
/// event the web sends the server (<c>data-aioros-events</c>): it posts the control's token, the event and Avalonia's
/// arguments for it (the position on the control, the modifiers, the pointer's type, the key, the viewport) in
/// <c>_evt</c>, as a button posts its press: the pointer entering and leaving, a tap, a double tap and a context request,
/// a key's release, a drag dropped on a target (by HTML drag and drop, by the pointer on a touch screen), a press held,
/// a swipe let go and a pull to refresh as Avalonia's gestures recognize them, and the viewport when an element crosses a
/// tenth of its visibility, while one post at a time, the latest waiting for the answer, as
/// htmx's <c>intersect</c> trigger and Phoenix LiveView's <c>phx-viewport-top</c> send an element entering the viewport.
/// It also presses a held repeat button again on its <c>Delay</c> and <c>Interval</c> (<c>data-aioros-repeat</c>).
/// </summary>
public static class EventScript
{
    public const string Prefix = "/_aioros/events/";

    private static readonly ScriptModule Module = new(Prefix, ScriptSources.Read("events"));

    /// <summary>The module's source, as it is served.</summary>
    public static ReadOnlyMemory<byte> Bytes => Module.Bytes;

    /// <summary>The module's path, named by its hash.</summary>
    public static string Path => Module.Path;

    public static Task ServeAsync(HttpContext http, string name) => Module.ServeAsync(http, name);
}
