using Microsoft.AspNetCore.Http;

namespace Aioros.Targets.Ssr.Documents;

/// <summary>
/// The grid module of the framework's script, loaded only by pages holding a data grid (<c>data-aioros-grid</c>): as
/// Avalonia's <c>DataGrid</c> and the WAI-ARIA grid pattern, a click on a cell makes it the current cell and selects its
/// row, the arrows, Home, End, Ctrl+Home, Ctrl+End, Page Up, Page Down and Enter move the current cell, F2 or a click on
/// the current cell of an editable column edits it in place, Enter commits and moves down, Tab and Shift+Tab commit and
/// move to the next or previous editable cell, Escape cancels; the row's radio carries the current cell and the commit to
/// the server, which binds them as the desktop grid takes the same input. The current cell keeps its place across answers,
/// takes the one the server wrote when its code moved it, and stays in view, under the grid's held headers and columns.
/// </summary>
public static class GridScript
{
    public const string Prefix = "/_aioros/grid/";

    private static readonly ScriptModule Module = new(Prefix, ScriptSources.Read("grid"));

    /// <summary>The module's source, as it is served.</summary>
    public static ReadOnlyMemory<byte> Bytes => Module.Bytes;

    /// <summary>The module's path, named by its hash.</summary>
    public static string Path => Module.Path;

    public static Task ServeAsync(HttpContext http, string name) => Module.ServeAsync(http, name);
}
