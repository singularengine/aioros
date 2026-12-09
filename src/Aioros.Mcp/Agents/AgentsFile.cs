namespace Aioros.Mcp.Agents;

/// <summary>The app's <c>AGENTS.md</c>, where <c>aioros init-agents</c> writes how agents build the interface with <c>aioros mcp</c>.</summary>
public static class AgentsFile
{
    public const string Name = "AGENTS.md";

    public const string Heading = "## Building the interface with aioros mcp";

    public const string Section = Heading + """


        Edit the app's XAML through the `aioros` MCP server (`aioros mcp`), not by writing `.axaml` files directly:

        1. **Push.** `xaml_push` (or `xaml_patch` for exact replacements) shows a source's text in the running app without
           saving it, and answers its version, its errors with line and column, and a frame of the preview.
        2. **Look.** `render_route` renders a path; `check_xaml` and `list_engine_pages` say whether a page's plan is kept;
           `list_routes`, `xaml_get`, `catalog_controls` and `search_docs` answer the rest.
        3. **Commit.** `xaml_commit` writes the draft to disk only over the text it started from; `xaml_revert` drops it.

        When a coordinating hub answers for this repository, claim a file before editing it with other tools, so no two
        agents edit the same source.

        """;

    /// <summary>Appends the section after what <c>AGENTS.md</c> holds, or creates it; whether the file changed.</summary>
    public static async Task<bool> WriteAsync(string folder, CancellationToken cancellationToken)
    {
        var path = Path.Combine(folder, Name);
        var text = File.Exists(path) ? await File.ReadAllTextAsync(path, cancellationToken) : string.Empty;
        if (text.Contains(Heading, StringComparison.Ordinal))
        {
            return false;
        }

        var separator = text.Length == 0 ? string.Empty : text.EndsWith("\n\n", StringComparison.Ordinal) ? string.Empty : text.EndsWith('\n') ? "\n" : "\n\n";
        await File.WriteAllTextAsync(path, text + separator + Section, cancellationToken);
        return true;
    }
}
