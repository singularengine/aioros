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

    public const string WebPatternsHeading = "## Web patterns in an Aioros app";

    public const string WebPatterns = WebPatternsHeading + """


        - State the page's view model holds between posts (an open sheet, a selected row, a page number) is listed in the
          XAML, on the page's root or the element whose data context holds it: `a:Web.Keep="IsSheetOpen, SelectedSku, Page"`.
          Never serialize it by hand through `a:Web.State` (error `AIOROS040`).
        - A list whose items hold fields or buttons gives them an identity: `a:Web.ItemKey` on the list, or an `Id` on the item.
        - View models stay framework-agnostic: no Aioros attribute and no base class; web behavior is declared in the XAML.
        - State that should be shareable lives in the URL.
        - Validation is `INotifyDataErrorInfo`; a command navigates through an `INavigator` taken in the constructor.
        - Every server function is a public HTTP endpoint (`/_sf/...`): give each implementation `[Authorize]`, or
          `[AllowAnonymous]` only when anyone may call it, signed in or not (warning `AIOROS046` otherwise). A page loader
          without `[Authorize]` serves its data to anyone too.
        - Server code lives in server files, which the installed client is built without: loaders in `Page.Loader.cs`,
          server function implementations and their services in `*.Server.cs` or the `Server/` folder, and their
          registrations in `AiorosApplication.Server(builder)` in `Program.Server.cs`, never in `Program.cs` (warning
          `AIOROS048`). A loader's data record and a function's interface stay in client code, beside the model, or in a
          contracts project referenced without a mark. Mark a backend project or package `Aioros="Server"` in the project
          file: the packages it brings stay out of the client with it. `Server(app)` cannot be awaited, so asynchronous
          startup work (a migration, a seed) goes in a hosted service registered in `Server(builder)`.
        - A page only the desktop shows (`a:Page.Platforms="Desktop"`) that reads the user's machine (a keychain, local
          files or repositories, a local CLI) names its loader `Page.Client.Loader.cs`: client code that runs in the app's
          own process in every desktop role, never on the server. It never uses server code (warning `AIOROS049`) and
          calls a server function for what the server holds. Only a page the web never renders has one (error
          `AIOROS054`), and never beside a `Page.Loader.cs` (error `AIOROS055`). Every other loader is `Page.Loader.cs`.
        - Client code (every other file) never names a server file's type or a server-marked assembly's type (warning
          `AIOROS049`): reach the server through a server function. A client project never references a server-marked
          one (warning `AIOROS050`). A server function takes and returns only client types: DTO records in client code or
          in a project marked `Aioros="Contract"`, never a type from the server or an entity of its `DbContext` (warning
          `AIOROS052`). A client installer whose publish still holds server code fails (error `AIOROS051`): read which
          reference brings it.
        - The installed client's settings live in `appsettings.Client.json`, the only settings file it ships: every user
          can read it, so never put a secret, a connection string or a key there (error `AIOROS047`).
        - Before inventing a pattern, ask `search_docs`.
        - Read every `AIOROS` diagnostic's message: it says what to change.

        """;

    /// <summary>Appends the sections <c>AGENTS.md</c> lacks after what it holds, or creates it; whether the file changed.</summary>
    public static async Task<bool> WriteAsync(string folder, CancellationToken cancellationToken)
    {
        var path = Path.Combine(folder, Name);
        var text = File.Exists(path) ? await File.ReadAllTextAsync(path, cancellationToken) : string.Empty;
        var missing = string.Join('\n', new[] { (Heading: Heading, Text: Section), (Heading: WebPatternsHeading, Text: WebPatterns) }
            .Where(section => !text.Contains(section.Heading, StringComparison.Ordinal))
            .Select(section => section.Text));
        if (missing.Length == 0)
        {
            return false;
        }

        var separator = text.Length == 0 ? string.Empty : text.EndsWith("\n\n", StringComparison.Ordinal) ? string.Empty : text.EndsWith('\n') ? "\n" : "\n\n";
        await File.WriteAllTextAsync(path, text + separator + missing, cancellationToken);
        return true;
    }
}
