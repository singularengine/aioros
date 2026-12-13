# Concepts

The handful of ideas you need to build an app with Aioros. It assumes you know some XAML and C#, and it does not assume you know the web.

## Contents

- [Pages and routes](#pages-and-routes)
- [Layouts](#layouts)
- [View models](#view-models)
- [Loaders](#loaders)
- [Commands and fields](#commands-and-fields)
- [Lists](#lists)
- [Navigation](#navigation)
- [Styles and themes](#styles-and-themes)
- [Hints for the web](#hints-for-the-web)
- [Services and server functions](#services-and-server-functions)
- [Live pages](#live-pages)
- [The desktop](#the-desktop)
- [What the build checks](#what-the-build-checks)

## Pages and routes

A page is a `Page.axaml` file, and its folder under `Pages` is its route. The rules follow the Next.js App Router:

| Path | Route |
| --- | --- |
| `Pages/Page.axaml` | `/` |
| `Pages/about/Page.axaml` | `/about` |
| `Pages/issues/[id]/Page.axaml` | `/issues/{id}` |
| `Pages/docs/[...path]/Page.axaml` | `/docs/{*path}` |
| `Pages/(marketing)/pricing/Page.axaml` | `/pricing`; a `(group)` folder does not change the URL |
| `Pages/_shared/Card.axaml` | No route; a `_private` folder is never routed |

`Pages/NotFound.axaml` is shown for a route that does not exist, and `Pages/Error.axaml` for an unhandled error.

The error page answers only the requests that reach Aioros, so endpoints the app maps itself, such as an API, keep their own error handling. An app with a fallback of its own, such as an SPA's, calls `app.MapAioros(notFound: false)`.

A page sets its title and description in XAML with `a:Page.Title` and `a:Page.Description`. A layout can set `a:Page.TitleTemplate`, such as `%s · My App`.

## Layouts

A `Layout.axaml` wraps every page in its folder and below it. It says where the page goes with `<a:Outlet />`:

```xml
<UserControl xmlns="https://github.com/avaloniaui" xmlns:a="https://aioros.dev"
             a:Page.Title="MyApp" a:Page.TitleTemplate="%s · MyApp">
  <StackPanel>
    <Border Padding="24,14">
      <Border a:Web.Href="/about"><TextBlock Text="About" /></Border>
    </Border>
    <Border Padding="32" MaxWidth="900">
      <a:Outlet />
    </Border>
  </StackPanel>
</UserControl>
```

Layouts nest. Moving between two pages that share a layout replaces only what changed.

## View models

A page names its view model with `x:DataType`. A source generator builds it, with its services from dependency injection. The view model is ordinary MVVM and has no web code in it, which is what lets the same class run on the desktop.

## Loaders

When a page needs data, add a loader beside it: `Page.Loader.cs` next to `Page.axaml`. It runs on the server; a page only the desktop shows can read the user's machine instead, through `Page.Client.Loader.cs` (see [the desktop](#the-desktop)). A loader is a class whose services come through its constructor. Its route parameters arrive as arguments:

```csharp
using Aioros.Pages;

public sealed class IssueLoader(IIssueFunctions issues)
{
    public async Task<LoaderResult<IssueData>> LoadAsync(string id) =>
        await issues.FindAsync(id) is { } issue
            ? LoaderResult.With(new IssueData(issue), issue.Title)
            : LoaderResult.NotFound();
}
```

The view model takes the loader's data in its constructor:

```csharp
public sealed partial class IssueViewModel(IssueData data, IIssueFunctions issues) : ObservableObject
{
    // ...
}
```

A loader can also answer with `LoaderResult.Redirect("/login")`. The loaders of a page and its layouts run in parallel. Marking a loader `[Cached(60)]` declares that its data is the same for every visitor for 60 seconds, so the page can be served from the cache.

## Commands and fields

On the web, a button with a `Command` is a real form submission. The framework's small script sends it with `fetch` and applies the answer in place, keeping the scroll and the focus. Without the script, the page still works as a plain form.

```mermaid
sequenceDiagram
    participant B as Browser
    participant S as Server
    participant V as View model
    B->>S: POST the form's fields and the pressed button
    S->>V: Bind the fields, then run the command
    S->>S: Run the loaders again and render
    S-->>B: Only what changed
```

A few things follow from this model:

- **Each request gets a fresh view model.** After a command succeeds, the loaders run again and the page is rendered from the new data. State that is neither a posted field nor loader data does not survive, including the state of the view models it holds, such as a list item's `IsFormOpen` set by that item's command. To keep it, add a public `void Receive(TData data)` to the view model: it is then kept across the command, with its items, and receives the new data. Warning `AIOROS017` points at a view model that would lose such state. State that should be shareable can live in the URL instead.
- **A page keeps the state it lists.** State the page's own view model holds between posts, such as an open sheet, a selected row or a page number, is listed in the XAML, on the page's root or the element whose data context holds it: `a:Web.Keep="IsSheetOpen, SelectedSku, Page"`. The build checks every name against the `x:DataType`. Each answer carries the listed values that differ from the loaders' in one sealed hidden field, and the next post restores them into its new view model before its fields are bound and its command runs. The view model needs no attribute and no base class, and the desktop ignores the list. Warning `AIOROS044` points at a command that sets state the page shows without keeping it. List UI state only. A kept value comes back from the visitor's browser: sealed, so it is a value the server wrote, for that path and that visitor and within `KeptStateLifetime` (8 hours by default), but possibly an old one, restored over what the loaders just produced. Restoring it runs the member's setter and its `On…Changed` hooks before the command, on every post. Check a kept id against the current user and data in the command, and in any setter or hook that loads by it, as you check a posted field; never keep a flag or a value that grants anything.
- **Two-way fields travel with the next post.** A `TextBox` bound two way sends its value when a button is pressed. A selection bound two way, such as a `ComboBox`, a `ListBox` or a `TabControl`, posts as soon as it changes. To post a text box as the user types, set `Delay` on its binding, or `a:Web.Delay` to do that only on the web.
- **Validation is `INotifyDataErrorInfo`.** A command that leaves errors on the model is treated as failed: the loaders do not run again, and the fields show their messages.
- **A command navigates through `INavigator`.** See [Navigation](#navigation).

## Lists

Bind an `ItemsControl`, `ListBox`, `TabControl` or data grid to a collection as usual. Fields and buttons inside a list item are tied to that item by a key: `a:Web.ItemKey` on the list if you set one, otherwise the item's `Id`, otherwise the item itself when it is a text or a number.

If the list changed since the page was written, for example because someone else deleted a row, the post is refused instead of acting on the wrong item. The page reloads and offers back what the visitor typed.

Items without any identity can only be counted. The build warns about those lists, and setting `a:Web.ItemKey` fixes it.

## Navigation

Links are written with `HyperlinkButton` and its `NavigateUri`, or with `a:Web.Href` on any control. The script fetches the new page and swaps in what changed. A link written with `a:Web.Href` is marked when it points to the current page, so a `:current` style can highlight it.

From a view model, take `INavigator` through the constructor:

```csharp
await navigator.GoToAsync("/issues");
```

## Styles and themes

Styles are Avalonia styles: selectors, classes, control themes, `:pointerover`, transitions and animations. You write them once in XAML, and the framework writes the equivalent CSS for the web.

```xml
<Style Selector="Border.nav:pointerover">
  <Setter Property="Background" Value="#14808080" />
</Style>
```

Light and dark themes come from your theme's resources. A link to `/theme/toggle` switches them. The setting `Aioros:Theme` chooses the default: `light`, `dark` or `system`. Without it, the web starts in the theme `App.axaml` asks for with `RequestedThemeVariant` (`Dark` or `Light`), as the desktop does, and in `light` when it asks for none.

For a full design system, [Aioros.Cosmo](https://github.com/singularengine/aioros-cosmo) provides components and themes, and [Aioros.Pictor](https://github.com/singularengine/aioros-pictor) provides charts.

## Hints for the web

The XAML namespace `https://aioros.dev` adds hints that apply on the web and are ignored on the desktop. These are the ones you will use first:

| Hint | What it does |
| --- | --- |
| `a:Web.Href` | Makes any control a link |
| `a:Web.StackBelow` | Stacks a grid's columns below a width in pixels |
| `a:Web.HideBelow`, `a:Web.HideAbove` | Hides a control by viewport width |
| `a:Web.Delay` | Posts a text box a moment after the user stops typing |
| `a:Web.Live` | Keeps the page up to date as data changes |
| `a:Web.ItemKey` | Names what identifies a list's items |

When the behavior must differ by platform, `OnPlatform` accepts a `Web` value.

## Services and server functions

Services are registered on `builder.Services`, as in any ASP.NET Core app. A page's view models live in one scope per request on the web and one per page on the desktop.

A service that must always run on the server, because it touches the database or holds a secret, is declared as a server function. Its registration, like everything only the server runs, goes in the generated server entry point, which you implement in `Program.Server.cs`:

```csharp
static partial class AiorosApplication
{
    static partial void Server(WebApplicationBuilder builder)
    {
        builder.AddServerFunction<IIssueFunctions, IssueFunctions>();
        builder.Services.AddDbContext<IssuesDb>();
    }

    static partial void Server(WebApplication app) => app.MapGet("/export.json", ExportAsync);
}
```

The host calls `Server(builder)` at the end of `CreateBuilder` and `Server(app)` in `MapAioros`, on the website and in the desktop app that runs its server in process, never in the installed client. A partial method that may be left out must return `void`, so `Server(app)` cannot be awaited: asynchronous startup work, such as migrating or seeding a database, goes in a hosted service registered in `Server(builder)`, whose `StartAsync` the host awaits before the server takes requests:

```csharp
builder.Services.AddHostedService<SeedOnStart>();

sealed class SeedOnStart(IServiceScopeFactory scopes) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<Seeder>().SeedAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
```

On the web it is called in process. In an installed desktop app, the same interface is implemented by a generated HTTP client, so the view models do not change.

Every server function is a public HTTP endpoint (`POST /_sf/{group}/{function}`): the installed app needs it, so anyone who finds the route can call it. Who may call each function is `[Authorize]` on its implementation, as on a controller action, or `[AllowAnonymous]` when anyone may, signed in or not:

```csharp
[Authorize]
public sealed class IssueFunctions(Store store) : IIssueFunctions
{
    [AllowAnonymous]
    public Task<Issue[]> ListAsync() => store.ListAsync();

    public Task SaveAsync(IssueChanges changes) => store.SaveAsync(changes);
}
```

A function with neither is open to anyone and the build warns about it (`AIOROS046`, whose code fix adds `[Authorize]`); it will be an error at the beta. An app-wide `FallbackPolicy` (`AddAuthorization(options => options.FallbackPolicy = ...)`) also guards a function without a rule, as it guards an ASP.NET Core endpoint without one, and never one with `[AllowAnonymous]`; the build cannot see it, so the warning stays until the function says which it is. The rule holds on every path: a call from a page's command on the website is checked against the request's user exactly as a call from the installed app, and is refused with the same exceptions.

## Live pages

Set `a:Web.Live="True"` on a page, and the server pushes changes over Server-Sent Events as its data changes. Only the loaders that read the changed data run again, and only what changed is sent.

## The desktop

`dotnet run -- --desktop` opens the same app in a native window. The XAML runs natively, with no browser and no translation, and the pages, view models and services are the ones the web uses.

An installed client, built with `aioros build --installer --server=https://your.site`, works against your server and runs on every user's machine, where anyone can read its files. So it ships one settings file, `appsettings.Client.json`, which it reads from its own folder, whatever directory it was started from, over `appsettings.json` and under the environment and the command line. Your other `appsettings*.json` files and the symbols (`.pdb`) stay out of it; the symbols are kept in `.aioros/installer/symbols` to read crash reports. The publish fails with `AIOROS047` if the client's output holds another settings file, a `.pdb`, or a setting in `appsettings.Client.json` that looks like a secret: a connection string, a key named like `Secret`, `Password`, `ApiKey` or `Token`, or a value in a known secret format. Keep those on the server and reach them through a server function. An installer built without `--server` runs your server in process, so it ships your configuration as before.

The installed client is also compiled without your server code, so the installer holds no query, loader body or backend package to decompile. The build leaves out the server files: every `*.Loader.cs` but client loaders, every `*.Server.cs` and everything under the project's `Server/` folder, along with each `ProjectReference` or `PackageReference` marked `Aioros="Server"`:

```xml
<ProjectReference Include="../Shop.Data/Shop.Data.csproj" Aioros="Server" />
<PackageReference Include="Npgsql.EntityFrameworkCore.PostgreSQL" Aioros="Server" />
```

Mark the backend project and let it bring its own packages: everything a server-marked project or package brings, its transitive packages included (Entity Framework, a database driver and its native libraries), stays out of the client, unless client code references the same package itself. A type the client needs cannot live in a server-marked project, though: when the client build fails because a page or a model names a backend type, move the data records and the function interfaces into client code, or into a contracts project that both the app and the backend reference without the mark.

```xml
<ProjectReference Include="../Shop.Contracts/Shop.Contracts.csproj" />
<ProjectReference Include="../Shop.Data/Shop.Data.csproj" Aioros="Server" />
```

The generators still read those files, so the client gets each loader's stub and each function's client with the same contracts as the server's; it reads its data from the server's `/_data` and calls its functions over `/_sf`, and registers their clients itself. Everything else is client code and must compile without them: a loader's data record and a function's interface live beside the model, and `Program.cs` holds only what every host runs. A registration of the server written in client code (`AddServerFunction`, `builder.Server(...)`) is warned about (`AIOROS048`); with `<AiorosClient>true</AiorosClient>` in the project, which says the app ships a client installer, it is an error. A client build refuses to start without its server: in `Development`, set `Aioros:Server`.

The editor tells you where client code crosses that line, in every build and not only when you build the installer. A client file that uses a type or a member declared only in a server file, or a type of an assembly only your server references bring, is warned about at its line (`AIOROS049`): it would not exist in the installed client, so call it through a server function or move the code into a server file. A package your backend uses is server-only only if no client reference brings it too, so the desktop's own local SQLite or EF Core stays client code. A client project that references a server-marked one is warned about too (`AIOROS050`): the installed client would still carry the server's assembly through it, or at least the packages it brings, even when the compiler drops a reference nothing uses. Both are errors with `<AiorosClient>true</AiorosClient>`.

A page that only the desktop shows (`a:Page.Platforms="Desktop"`) often reads the user's own machine: a keychain, local repositories, a local CLI. The server cannot see any of that, so name its loader `Page.Client.Loader.cs` instead of `Page.Loader.cs`. A client loader is client code: it compiles into the installed client and runs in the app's own process in every desktop role, so the installed client never asks `/_data` for it and the server never runs it. It may use whatever the machine offers, but not server code (`AIOROS049`); for what the server holds, it calls a server function. Every other loader stays on the server, so the secure choice is the default. Only a page the web never renders can have one: a client loader beside a page the web also renders, a layout or a view, which web pages can share, is an error (`AIOROS054`), and a desktop-only page with both a client and a server loader is an error too (`AIOROS055`): its data comes from one place.

```
Pages/repos/Page.axaml              a:Page.Platforms="Desktop"
Pages/repos/Page.Client.Loader.cs   reads the local repositories, runs on the user's machine
```

A server function's contract crosses the network, so what it takes and returns must be client code: a type from a server file or a server-only assembly is reported at the method (`AIOROS052`), as is an interface declared in a server file, and an entity your server's `DbContext` maps with a `DbSet<T>`, which would send every column it maps, whether returned itself or held by a DTO's properties, wherever the DTO is declared; return a DTO with what the client needs. Mark a shared contracts project `Aioros="Contract"` to require every server function's interface to live there (`AIOROS053`).

After a client installer's publish, the build reads what it published and fails with `AIOROS051` if the server's code got in anyway: a library only your server references bring, listed in the installer's `.deps.json` or published as an assembly, or a type compiled from a server file. It names the library and the client reference that brings it, or the type and its file. There is no fixed list of server-only packages: a database package is server-only because you marked the reference that brings it `Aioros="Server"`, not because of its name.

Where the right behavior depends on the platform and on your app, such as a real file path or a very large file, the framework does not guess. It gives you `OnPlatform` to branch.

## What the build checks

The compiler catches what would otherwise show up in production. Each diagnostic has an `AIOROS` code, and the message says what to change. For example:

| Diagnostic | What it reports |
| --- | --- |
| `AIOROS010` | A page that cannot become a render plan, with the reason and the XAML element |
| `AIOROS045` | A page the precompilation could not compile because its model redirected or was not found at build time: its first request compiles it, and the engine renders every request of it if its plan cannot be kept. A warning, or an error with `<AiorosPlanFallback>error</AiorosPlanFallback>` in the project |
| `AIOROS012` | A page view model registered as a singleton, which would be shared between users |
| `AIOROS013` | Static mutable state in a view model |
| `AIOROS014` | A process-wide messenger or service locator |
| `AIOROS024` | `[Cached]` on a loader that reads the user or the cookies |
| `AIOROS033` | A list with fields in its items and no identity |
| `AIOROS040` | Page state serialized by hand through `a:Web.State`, which `a:Web.Keep` keeps: a named property the element or its style binds, in any binding, or an attached property of the app (a binding set in code-behind is out of the build's sight) |
| `AIOROS041`–`AIOROS043` | A member in `a:Web.Keep` that does not exist, cannot be set or has a type the web cannot keep |
| `AIOROS044` | A command that sets state its page shows without keeping it |
| `AIOROS046` | A server function with neither `[Authorize]` nor `[AllowAnonymous]`, which anyone can call over HTTP without signing in. A warning until the beta, then an error |
| `AIOROS047` | A client installer's output that holds a server settings file, a `.pdb`, or a setting in `appsettings.Client.json` that looks like a secret |
| `AIOROS048` | A registration of the server (`AddServerFunction`, `builder.Server(...)`) written in client code, which the installed client would carry. A warning, or an error with `<AiorosClient>true</AiorosClient>` |
| `AIOROS049` | Client code that uses a type or member declared only in a server file, or a type of an assembly only a reference marked `Aioros="Server"` brings: it does not exist in the installed client. A warning, or an error with `<AiorosClient>true</AiorosClient>` |
| `AIOROS050` | A client reference that depends on a reference marked `Aioros="Server"`, so the installed client still carries it. A warning, or an error with `<AiorosClient>true</AiorosClient>` |
| `AIOROS051` | A client installer's publish that holds a library only the references marked `Aioros="Server"` bring, or a type compiled from a server file |
| `AIOROS052` | A server function whose interface is declared in server code, or which takes or returns a server-only type or an entity a server `DbContext` maps. A warning, or an error with `<AiorosClient>true</AiorosClient>` |
| `AIOROS053` | A server function's interface outside the project marked `Aioros="Contract"`, once one is |
| `AIOROS054` | A client loader (`Page.Client.Loader.cs`) beside a page the web also renders, a layout or a view: it runs on the user's machine only |
| `AIOROS055` | A page the web never renders with both a client loader and a server loader |

For how all of this works underneath, read the [architecture](architecture.md).
