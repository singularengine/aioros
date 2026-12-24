using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Documents;

/// <summary>
/// The sort module of the framework's script, loaded only by pages holding a data grid whose columns sort
/// (<c>data-aioros-sort</c> on a header, <c>n</c> or <c>t</c>, and each cell's <c>data-aioros-sort-key</c>): as Avalonia's
/// <c>DataGridColumnHeader</c> sorts its grid's view when it is clicked, a click on a header sorts the table's rows by its
/// column, ascending first and then the other way at each click, Shift adding the column to the sort and Ctrl (Cmd on a Mac)
/// clearing it; numbers by their value, text as the page's language orders it, an empty key first, rows with equal keys in
/// the order the server wrote them; the header's <c>aria-sort</c> names the direction, which shows its glyph. The sort is
/// the visitor's, as the desktop view's is, so an answer that writes the rows again is sorted again.
/// </summary>
public static class SortScript
{
    public const string Prefix = "/_aioros/sort/";

    private static readonly ScriptModule Module = new(Prefix, ScriptSources.Read("sort"));

    /// <summary>The module's source, as it is served.</summary>
    public static ReadOnlyMemory<byte> Bytes => Module.Bytes;

    /// <summary>The module's path, named by its hash.</summary>
    public static string Path => Module.Path;

    public static Task ServeAsync(HttpContext http, string name) => Module.ServeAsync(http, name);
}
