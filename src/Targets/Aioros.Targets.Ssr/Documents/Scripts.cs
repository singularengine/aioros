using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Documents;

/// <summary>
/// The framework's script, served as a file named by its hash and cached for a year (<c>immutable</c>), as Next.js,
/// Blazor and Turbo serve their runtimes, and referenced from each document's head with <c>defer</c>: it downloads
/// while the page is parsed and runs once it is, and a visitor's later documents no longer carry it.
/// </summary>
public static class Scripts
{
    public const string Prefix = "/_aioros/app/";

    private static readonly ScriptModule Module = new(Prefix, ScriptSources.Read("app")
        .Replace("/_aioros/morph.js", Beside(MorphScript.Path), StringComparison.Ordinal)
        .Replace("/_aioros/pointer.js", Beside(PointerScript.Path), StringComparison.Ordinal)
        .Replace("/_aioros/overlay.js", Beside(OverlayScript.Path), StringComparison.Ordinal)
        .Replace("/_aioros/keys.js", Beside(KeyboardScript.Path), StringComparison.Ordinal)
        .Replace("/_aioros/split.js", Beside(SplitScript.Path), StringComparison.Ordinal)
        .Replace("/_aioros/carousel.js", Beside(CarouselScript.Path), StringComparison.Ordinal)
        .Replace("/_aioros/filter.js", Beside(FilterScript.Path), StringComparison.Ordinal)
        .Replace("/_aioros/flags.js", Beside(FlagScript.Path), StringComparison.Ordinal)
        .Replace("/_aioros/scroll.js", Beside(ScrollScript.Path), StringComparison.Ordinal)
        .Replace("/_aioros/copy.js", Beside(CopyScript.Path), StringComparison.Ordinal)
        .Replace("/_aioros/choice.js", Beside(ChoiceScript.Path), StringComparison.Ordinal)
        .Replace("/_aioros/modal.js", Beside(ModalScript.Path), StringComparison.Ordinal)
        .Replace("/_aioros/range.js", Beside(RangeScript.Path), StringComparison.Ordinal)
        .Replace("/_aioros/scroller.js", Beside(ScrollerScript.Path), StringComparison.Ordinal)
        .Replace("/_aioros/swipe.js", Beside(SwipeScript.Path), StringComparison.Ordinal)
        .Replace("/_aioros/answer.js", Beside(AnswerScript.Path), StringComparison.Ordinal)
        .Replace("/_aioros/draft.js", Beside(DraftScript.Path), StringComparison.Ordinal)
        .Replace("/_aioros/reveal.js", Beside(RevealScript.Path), StringComparison.Ordinal)
        .Replace("/_aioros/transition.js", Beside(TransitionScript.Path), StringComparison.Ordinal)
        .Replace("/_aioros/fit.js", Beside(FitScript.Path), StringComparison.Ordinal)
        .Replace("/_aioros/share.js", Beside(ShareScript.Path), StringComparison.Ordinal)
        .Replace("/_aioros/tile.js", Beside(TileScript.Path), StringComparison.Ordinal)
        .Replace("/_aioros/sort.js", Beside(SortScript.Path), StringComparison.Ordinal)
        .Replace("/_aioros/grid.js", Beside(GridScript.Path), StringComparison.Ordinal)
        .Replace("/_aioros/events.js", Beside(EventScript.Path), StringComparison.Ordinal));

    /// <summary>
    /// A module's path relative to the script (<c>../morph/…</c>): the script's <c>import()</c> resolves it against its own
    /// URL, so it loads its modules under any <c>PathBase</c>.
    /// </summary>
    private static string Beside(string path) => ".." + path["/_aioros".Length..];

    /// <summary>The script's source, as it is served.</summary>
    public static ReadOnlyMemory<byte> Bytes => Module.Bytes;

    public static string Path => Module.Path;

    /// <summary>The element that loads it, in a document's head.</summary>
    public static string Tag => "<script src=\"" + Path + "\" defer></script>\n";

    public static Task ServeAsync(HttpContext http, string name) => Module.ServeAsync(http, name);



    public static readonly string OpenInApp = ScriptSources.Read("open");

    public static readonly string Development = "<script>\n" + ScriptSources.Read("development") + "</script>\n\n";

}
