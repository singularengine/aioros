namespace Aioros.Mcp.Agents;

/// <summary>The app's <c>AGENTS.md</c>, where <c>aioros init-agents</c> writes how agents build the interface with <c>aioros mcp</c>, the web patterns and where client and server code go.</summary>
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
        - Where each kind of code goes and what runs where: the section "Client and server code in an Aioros app".
        - Before inventing a pattern, ask `search_docs`.
        - Read every `AIOROS` diagnostic's message: it says what to change.

        """;

    public const string ClientServerHeading = "## Client and server code in an Aioros app";

    public const string ClientServer = ClientServerHeading + """


        The installed client runs on every user's machine, where anyone can decompile it, and every server function is a
        public HTTP route (`POST /_sf/{group}/{function}`). Follow these rules in order:

        1. **Contracts**, the public API: a server function's interface, the DTO records it takes and returns, and a
           loader's data record. Put them beside the model, or in a contracts project the app references without
           `Aioros="Server"` (optionally `Aioros="Contract"`, which then holds every interface).
        2. **Client code**, every file that is not a server file: pages, view models, `Program.cs`, client loaders. It
           reaches the server only through a server function's interface or a loader's data. Never use a `DbContext`,
           an entity or any other backend type in a view model.
        3. **Server code**, which the installed client is built without: `Page.Loader.cs`, `*.Server.cs`, the `Server/`
           folder, and `Program.Server.cs`. Function implementations, the `DbContext`, secrets and server-only services
           go there. Every file under `Server/`, C# or not (JSON, keys, `.resx`), stays out, and the names match in any case.
        4. **Registrations.** `AddServerFunction`, the `DbContext`, authentication and server-only endpoints go in
           `static partial void Server(WebApplicationBuilder builder)` and `Server(WebApplication app)` on
           `static partial class AiorosApplication`, in `Program.Server.cs`. `Program.cs` holds only what every host runs.
        5. **Async startup.** `Server(app)` cannot be awaited: a migration or a seed is an `IHostedService` registered in
           `Server(builder)` with `builder.Services.AddHostedService<T>()`.
        6. **Backend projects.** Mark the backend `<ProjectReference ... Aioros="Server" />`. That is enough: its packages
           stay out of the client with it. No client project references it.
        7. **Access.** Every server function implementation has `[Authorize]`, or `[AllowAnonymous]` only when anyone may
           call it, signed in or not, and never on a class or interface over a method's `[Authorize]`, or beside it, which it cancels.
           An inherited `[Authorize]` or a custom attribute deriving from `AuthorizeAttribute` counts when its roles and policy
           are constants. Put access attributes only on a loader's class or its load method, a page model's class, or a server
           function's implementation, class or interface and their methods: anywhere else they protect nothing. Every loader
           is a public HTTP endpoint on `/_data`: one without `[Authorize]` serves its data to anyone, a desktop-only page's included.
           A page with `[AllowAnonymous]` under a protected layout shows that layout's data to anonymous visitors: keep data
           only signed-in users may see out of a layout public pages share.
        8. **DTOs, not entities.** A server function returns records with only what the client needs, never an entity of
           a `DbContext` or a type from server code.
        9. **Client settings.** The installed client ships only `appsettings.Client.json`: no secret, connection string,
           password, credential, key or token, at any depth; no published text file holds one either, whatever its name.
           A flagged value that is not a secret gets its own `AiorosSecretScanAllow` item (the published file and its
           `Key`, a `Pattern` its whole value matches, or for a provider's key its `Sha256`), never a whole file; a
           private key is never allowed. Build file paths from `builder.Environment.ContentRootPath` or a
           per-user folder, never relative to the working directory.
        10. **Client loaders.** `Page.Client.Loader.cs` only beside a page marked `a:Page.Platforms="Desktop"` that reads
            the user's machine (a keychain, local files, a local CLI), never with a `Page.Loader.cs`. For what the server
            holds it calls a server function. Every other loader is `Page.Loader.cs`.
        11. **Strict boundary.** An app that declares its client and server boundary (a `Server/` folder, a `*.Server.cs`
            file such as `Program.Server.cs`, a reference marked `Aioros="Server"` or `Aioros="Contract"`, or
            `<AiorosServer>` in its project) gets `AIOROS046`, `AIOROS048`, `AIOROS049`, `AIOROS050` and `AIOROS052` as
            errors in every build. Fix them; never add `<AiorosClient>false</AiorosClient>`, which lowers them to warnings,
            except for the time of a migration. An app that never opted into the split sees them as warnings: fix them too.

        | Diagnostic | Do |
        | --- | --- |
        | `AIOROS045` | The page compiles on its first request: make its model build without a signed-in user or a missing record, or accept it |
        | `AIOROS046` | Add `[Authorize]` to the function, or `[AllowAnonymous]` when anyone may call it (rule 7) |
        | `AIOROS047` | Remove the secret from `appsettings.Client.json` or the named file and read it on the server (rule 9); allow a value that is not a secret with an `AiorosSecretScanAllow` item, and remove an entry that allows nothing |
        | `AIOROS048` | Move the registration into `Server(builder)` or `Server(app)` in `Program.Server.cs` (rule 4) |
        | `AIOROS049` | Call the server type through a server function, or move the code into a server file (rule 2) |
        | `AIOROS050` | Mark the named client reference `Aioros="Server"` too, or drop its dependency on the server project (rule 6) |
        | `AIOROS051` | Remove what brings the named library, server file, its copy or link, or `Server/` resource into the client installer; publish without `PublishSingleFile`; a client file that is legitimately the same as a server file gets its own `AiorosServerContentAllow` item naming its `Source` |
        | `AIOROS052` | Move the interface into client code or the contracts project, and return a DTO (rules 1 and 8) |
        | `AIOROS053` | Move the interface into the project marked `Aioros="Contract"` |
        | `AIOROS054` | Mark the page `a:Page.Platforms="Desktop"`, or rename the file `Page.Loader.cs` (`Layout.Loader.cs` for a layout) |
        | `AIOROS055` | Keep `Page.Client.Loader.cs` and call a server function, or keep `Page.Loader.cs` alone |
        | `AIOROS056` | Move the `[AllowAnonymous]` off the class or interface onto the methods anyone may call (rule 7) |
        | `AIOROS057` | Add `[Authorize]` to the desktop-only page's loader, or `[AllowAnonymous]` if anyone may read it (rule 7) |
        | `AIOROS058` | Give the access attribute constant roles and policy, or use `[Authorize]` itself (rule 7) |
        | `AIOROS059` | Move the access attribute to the loader's class or load method, the page model's class, or the function (rule 7) |

        Ask `search_docs` for "client and server code" for the full example.

        """;

    /// <summary>Appends the sections <c>AGENTS.md</c> lacks after what it holds, or creates it; whether the file changed.</summary>
    public static async Task<bool> WriteAsync(string folder, CancellationToken cancellationToken)
    {
        var path = Path.Combine(folder, Name);
        var text = File.Exists(path) ? await File.ReadAllTextAsync(path, cancellationToken) : string.Empty;
        var missing = string.Join('\n', new[] { (Heading: Heading, Text: Section), (Heading: WebPatternsHeading, Text: WebPatterns), (Heading: ClientServerHeading, Text: ClientServer) }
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
