# Moving an app to the client and server split

An installed client (`aioros build --installer --server=https://your.site`) is built without your server code and ships no server settings, and from 0.1.0-preview.18 every Aioros app, a website alone included, is written with its server code in server files. This guide shows how to migrate an existing app. [Client and server code](concepts.md#client-and-server-code) explains the model; this page is the checklist.

## Who needs it

- **Every app** moves its server code into server files, a website alone and a desktop app that runs its server in process included: from preview.18 the conventions are errors in every build. [Preview.18: the conventions in every app](#preview18-the-conventions-in-every-app) lists what changes; [the steps](#steps) move an app, and say how to keep the errors warnings for the time of the move.
- **An app that ships a client installer** also follows the installer's steps ([6](#6-write-the-clients-settings) to [10](#10-build-the-installer)). Its installer build changes, and some of those changes stop it from compiling or starting until the app is moved.

## Preview.18: the conventions in every app

Until preview.17, the boundary's diagnostics were errors only in an app that declared its client and server boundary, and warnings in a web-only app. From preview.18 they are errors in every app, whatever it declares, and three rules join them:

| Rule | Diagnostic | What to do |
| --- | --- | --- |
| A server function's implementation lives in server code: the `Server/` folder, a `*.Server.cs` file, or a project referenced with `Aioros="Server"`; and its interface is registered again only with server code | `AIOROS060`, at the implementing class, or at a later registration (`AddScoped<IOrders, ClientOrders>()`, a factory) that gives the interface a client body | Move the class under `Server/` ([step 3](#3-move-the-implementations-into-server-files)) |
| Server registrations go in `Program.Server.cs` or another server file: `AddServerFunction`, `builder.Server(...)`, `AddDbContext` and its pool and factory forms, `AddAuthentication`, `AddAuthorization`, Identity (`AddIdentity`, `AddIdentityCore`, `AddDefaultIdentity`, `AddIdentityApiEndpoints`, `AddEntityFrameworkStores`), `AddDataProtection`, and endpoints (`Map`, `MapGet`, `MapPost`, `MapPut`, `MapDelete`, `MapPatch`, `MapMethods`, `MapFallback`, `MapControllers` and its routes, `MapHub`, `MapIdentityApi`, a referenced library's method that takes an `IEndpointRouteBuilder`), and the pipeline's branches and terminal middleware (`app.Map`, `MapWhen`, `Run`, an `app.Use` lambda that never calls `next`) | `AIOROS048`, now an error in every app | Move them into `Server(builder)` or `Server(app)` ([step 1](#1-move-the-servers-registrations-into-programservercs)); `Program.cs` keeps the shared setup, such as `AddHealthChecks`, `AddOutputCache` or `MapAioros` |
| Known server-only libraries are used only from server code: Entity Framework Core, `Microsoft.Data.SqlClient`, `Microsoft.Data.Sqlite`, Npgsql, MySqlConnector, Dapper, ASP.NET Core Identity's stores and managers, and Data Protection; and a reference that brings one, directly or through another package or project, is marked | `AIOROS061`, naming the library; `AIOROS063`, naming the path of references that brings it | Move the code into a server file and reach it through a server function; a desktop client that really keeps a local database marks the package `Aioros="Client"` ([step 4](#4-mark-the-backend)) |
| The boundary is strict in every app: client code that uses server code (`AIOROS049`), a client reference that brings a server one (`AIOROS050`), a contract with server types or entities (`AIOROS052`), a function without an access rule (`AIOROS046`) | Errors in every app | Fix each as its message says |

What breaks: a web-only app with any of these now fails to build, its editor's build included. The most common cases are a server function implemented beside its interface in `Models/`, a `DbContext` registered in `Program.cs`, a `MapGet` or a terminal `app.Run` in `Program.cs`, a view model or a helper that opens a database connection, and an unmarked `PackageReference` to Entity Framework Core or a database driver, which now needs `Aioros="Server"`.

The transitional escape: `<AiorosClient>false</AiorosClient>` in the app's project lowers these errors to warnings while the app moves, and the build warns that it is transitional (`AIOROS062`). It will be removed at the beta, so remove it once the warnings are gone ([step 9](#9-make-the-boundary-an-error)). The publish's leak check (`AIOROS051`) and an unreadable access rule (`AIOROS058`) stay errors whatever it says.

A web-only app follows steps [1](#1-move-the-servers-registrations-into-programservercs) to [5](#5-move-the-contracts-out-of-the-backend) and [9](#9-make-the-boundary-an-error); the other steps concern the installer.

*Precedent: Next.js's `server-only` package fails the build when client code imports a module marked server-only, and Remix and React Router refuse a `.server` module in the client bundle, in every app and with no opt-in.*

## What breaks and what only warns

| Change | Where | Effect |
| --- | --- | --- |
| The client build leaves out `*.Loader.cs` (except `*.Client.Loader.cs`), `*.Server.cs`, the `Server/` folder and the references marked `Aioros="Server"` | Client installer | Breaks: a client file that names a type declared there no longer compiles |
| Every file under `Server/` stays out of the client, not only C#: content such as JSON, embedded `.resx` resources and their satellites; and the names match in any case (`server/`, `*.server.cs`, `*.loader.cs`) | Client installer | Breaks: a client that read such a file or resource no longer finds it; move what the client needs out of `Server/` |
| The client installer ships only `appsettings.Client.json`, and keeps its `.pdb` files in `.aioros/installer/symbols` | Client installer | Breaks: settings the client read from `appsettings.json` are gone until you copy them to `appsettings.Client.json` |
| The publish fails on a server settings file, a `.pdb`, a secret named in `appsettings.Client.json` or a secret-looking value in any published text file (`AIOROS047`), and on server code, a `Server/` file, its content under another name or a resource that reached the installer, or a single-file publish (`AIOROS051`) | Client installer | Breaks the publish until it is fixed |
| The host registers each server function's HTTP client in the installed client, and `ServerFunctionGroup.InProcess` is null there | Client installer | Breaks only an app that registered the clients itself: remove those registrations |
| A client build refuses to start in process or as the website | Client build | Breaks running it without a server: set `Aioros:Server` in `Development` |
| A loader beside a page the web also renders named `Page.Client.Loader.cs` (`AIOROS054`), or two loaders on a desktop-only page (`AIOROS055`) | Every build | Errors, for files that did not exist before this release |
| `Aioros="Contract"` on a reference requires every server function's interface to live there (`AIOROS053`) | Every build | An error you opt into |
| The app-wide `FallbackPolicy` guards each server function without a rule, answering `401` or `403`, instead of redirecting every anonymous `/_sf` call to the sign-in page | Every build | Behavior: `[AllowAnonymous]` functions are now reachable anonymously, as they say |
| An installed app takes its own folder as its content root, whatever directory it was started from | Installed apps | Behavior: paths built from the content root now point at the install folder |
| A server function without `[Authorize]` or `[AllowAnonymous]` (`AIOROS046`) | Every build | An error in every app from preview.18; a warning under the transitional `<AiorosClient>false</AiorosClient>` |
| An `[Authorize]` that an `[AllowAnonymous]` farther away or beside it cancels (`AIOROS056`), and a desktop-only page's server loader without an access rule (`AIOROS057`) | Every build | Warnings |
| An `[Authorize]` inherited from a base class or an overridden method, and an attribute deriving from `AuthorizeAttribute` or `AllowAnonymousAttribute`, now protect or open a page, a view or a server function as in ASP.NET Core; one whose roles or policy the build cannot read is `AIOROS058` | Every build | Behavior: such pages and functions were open before; an error for an unreadable rule |
| An `[Authorize]` or `[AllowAnonymous]` on a loader's load method now protects or opens its page, layout or view with its class's rule; an access attribute anywhere else the build never read one is `AIOROS059` | Every build | Behavior: such pages were open before; an error for a misplaced attribute |
| A rule's `AuthenticationSchemes` are honored on a page, its `/_data`, a view and a server function: a rule naming `Bearer` refuses a cookie sign-in with `401` | Every build | Behavior: callers signed in with another scheme were admitted before |
| The not-found page, the error page and the desktop-only stand-in are shown only under their own rules and their layouts': `/_data` for an unknown path answers `401` or `403` when the not-found page's rules refuse the caller, and elsewhere a refused special page leaves the answer's status without the page | Website | Behavior: such answers showed these pages' data to anyone before |
| `AuthorizeFolder("/")` and `AllowAnonymousToFolder("/")` also apply to the not-found page, the error page and the desktop-only stand-in: with `AuthorizeFolder("/")` an anonymous visitor to an unknown address gets the sign-in redirect instead of the not-found page | Website | Behavior: an unknown address answered `404` with the not-found page to anyone before |
| The secret check also reports a `*_KEY` line holding a random value, a `PW` name, a quoted passphrase after `=`, and a capitalized word after `=` (`ADMIN_PW=Winter`) | Client installer | Errors for values that shipped before |
| The website refuses to start when one of its access rules could not be read at build time (only possible with `AIOROS058` suppressed), and such a rule refuses every request with `403` | Website | Breaks at startup |
| The website refuses to start when it would run a client loader beside a page it renders, a layout or a view (only possible with `AIOROS054` suppressed) | Website | Breaks at startup |
| A server registration in client code (`AIOROS048`), client code that uses server code (`AIOROS049`), a client reference that brings a server one (`AIOROS050`), a server function's contract that holds server types or entities (`AIOROS052`), a server function implemented in client code (`AIOROS060`), a known server-only library used in client code (`AIOROS061`) | Every build | Errors in every app from preview.18, a web-only one included; warnings under the transitional `<AiorosClient>false</AiorosClient>`, which is itself reported (`AIOROS062`) |

## Steps

Update the `Aioros` packages and build: `AIOROS046`, `AIOROS048`, `AIOROS049`, `AIOROS050`, `AIOROS052`, `AIOROS060`, `AIOROS061` and `AIOROS063` are errors in every app. To move step by step, add `<AiorosClient>false</AiorosClient>` to the app's project before you start, which keeps them warnings (the build reports the property itself as `AIOROS062`), and remove it at [step 9](#9-make-the-boundary-an-error). Each step below clears some of them. The publish's leak check (`AIOROS051`) and an unreadable access rule (`AIOROS058`) stay errors.

### 1. Move the server's registrations into Program.Server.cs

Create `Program.Server.cs` beside `Program.cs` and implement the generated server entry point. Move into it every line only the server runs: `AddServerFunction`, the `DbContext`, authentication and authorization, Identity, Data Protection, the endpoints that answer requests (`MapGet`, `MapPost`, controllers, hubs), and the body of any `builder.Server(...)`. `AIOROS048` points at each one left in `Program.cs`. A helper that registers both shared and server-only services splits in two, its server half in a `*.Server.cs` file; a call that takes a server-only type as an argument can call a `static partial void` method declared in client code and implemented in the server file, which the installed client's build drops, as `Server(builder)` itself is.

```csharp
static partial class AiorosApplication
{
    static partial void Server(WebApplicationBuilder builder)
    {
        builder.Services.AddDbContext<ShopDb>();
        builder.AddServerFunction<IOrderFunctions, OrderFunctions>("orders");
    }

    static partial void Server(WebApplication app) => app.MapGet("/health/db", (ShopDb db) => db.Database.CanConnectAsync());
}
```

`Server(app)` returns `void` and cannot be awaited. Startup work you awaited in `Program.cs`, such as `await db.Database.MigrateAsync()` or a seed, moves into a hosted service registered in `Server(builder)` with `builder.Services.AddHostedService<SeedOnStart>()`; the host awaits its `StartAsync` before the server takes requests. Blocking on the task instead (`.Wait()`, `.Result`) holds a thread through startup. The [example](concepts.md#an-example) shows the hosted service.

### 2. State who may call each server function

Give every implementation `[Authorize]`, or `[AllowAnonymous]` when anyone may call it, signed in or not. `AIOROS046` lists each one, and its code fix adds `[Authorize]`. If the app relied on a `FallbackPolicy` to protect `/_sf`, it still protects each function without a rule, but now answers `401` or `403` instead of a sign-in redirect, and no longer covers a function marked `[AllowAnonymous]`.

### 3. Move the implementations into server files

Move each server function's implementation, and the services only it uses, into the `Server/` folder or a `*.Server.cs` file: `AIOROS060` points at each implementation left in client code. Loaders are already server files when they are named `Page.Loader.cs`. Keep each function's interface and each loader's data record in client code, beside the model: a record declared inside `Page.Loader.cs` must move out of it, or the client will not compile. A model whose methods read the database, as a record with a `SaveAsync(connection)` often does, becomes `partial`, with those methods in `Model.Server.cs` beside it. Code that uses a server-only library (`AIOROS061`) moves the same way.

### 4. Mark the backend

Mark the project that holds the database and the server's logic:

```xml
<ProjectReference Include="../Shop.Data/Shop.Data.csproj" Aioros="Server" />
```

Marking only the backend is enough. Every package it brings, Entity Framework, the database driver and its native libraries included, stays out of the client with it; you do not need to add or mark a `PackageReference` for them in the app. Mark a package the app references directly only when the server alone uses it. If another client project references the backend, `AIOROS050` names the chain: mark that project too, or remove its dependency.

The well-known server-only libraries (Entity Framework Core, `Microsoft.Data.SqlClient`, `Microsoft.Data.Sqlite`, Npgsql, MySqlConnector, Dapper, ASP.NET Core Identity's stores and managers, Data Protection) are server-only however the app references them. A `PackageReference` to one, or to a package or project that brings one, is `AIOROS063` until it is marked: mark it `Aioros="Server"` when only the server uses it (`<PackageReference Include="Microsoft.EntityFrameworkCore.Sqlite" Aioros="Server" />`), as the Showcase sample marks its Entity Framework and Identity packages. A desktop client that really keeps a local database, such as SQLite for offline notes, marks that package for the client, and every package it brings may then be used in client code:

```xml
<PackageReference Include="Microsoft.EntityFrameworkCore.Sqlite" Aioros="Client" />
```

Mark it only for a database the installed client keeps on the user's machine, never to silence `AIOROS061` for the server's own data.

### 5. Move the contracts out of the backend

The step most apps hit first. A record a server function returns, or a page binds, often lives in the backend next to the entities. Once the backend is marked, the client cannot compile it, and `AIOROS049` and `AIOROS052` point at each use. Create a contracts project for the server function interfaces and the records they take and return, referenced by the app without the server mark (and by the backend, if it builds those records):

```xml
<ProjectReference Include="../Shop.Contracts/Shop.Contracts.csproj" Aioros="Contract" />
```

`Aioros="Contract"` is optional; it makes the build require every server function's interface to live there (`AIOROS053`). Update the XAML namespaces of the pages that bind those records (`xmlns:c="using:Shop.Contracts"`). Where a function returned an entity of the `DbContext`, return a record with only what the client needs: an entity sends every column it maps, a password hash included.

### 6. Write the client's settings

Create `appsettings.Client.json` with the settings the installed client needs, and nothing else: every user can read it. A connection string, or a key named like `Secret`, `Password`, `Pass`, `Pw`, `Credentials`, `ApiKey`, `SigningKey` or `Token` at any depth, or a key ending in `Key` (`HmacKey`, `Jwt_Key`) that holds something other than a plain setting, fails the publish with `AIOROS047`, and so does, in any text file the client ships, whatever its extension, a value that looks like a private key, a provider's key or a token, base64 runs included, a `NAME=value` or `name: value` line giving a password, secret or token a real value, or a URL with a password; keep it on the server and reach it through a server function. Names such as `Shortcuts:Save:Key` (`Ctrl+S`), `Oidc:TokenEndpoint`, `MaxTokens` or `PasswordPolicy`, and placeholders such as `DB_PASSWORD=${DB_PASSWORD}`, pass. When a flagged value is not a secret, allow that one finding in the project: `Key="Analytics:Key"` allows the finding of that name only, never a provider's key found at it; `Pattern="demo-.*"` allows a password or a name's value it matches whole; `Sha256="..."`, the hash the error gives, allows one provider's key or token; nothing allows a private key. An entry that matches two findings fails the publish: give each its own. An entry names a published file, never a whole file, and the publish warns when one allows nothing.

### 7. Check file paths

An installed app's content root is now its own folder. A relative path, however, still resolves against the process's working directory, which is wherever the app was started from, so a relative SQLite `Data Source=app.db` opens a different file from a launcher than from a terminal. Build such paths from `builder.Environment.ContentRootPath`, or from a per-user folder (`Environment.SpecialFolder.LocalApplicationData`) for data the app writes.

### 8. Load desktop-only data on the user's machine

A page marked `a:Page.Platforms="Desktop"` whose loader reads the user's machine (a keychain, local files, a local CLI) ran that loader on the remote server in the installed client. Rename it `Page.Client.Loader.cs`, so it runs in the app. For anything the server holds, it calls a server function. See [desktop-only pages](concepts.md#desktop-only-pages).

### 9. Make the boundary an error

Once the build has no warnings, remove `<AiorosClient>false</AiorosClient>` from the app's project, and with it `AIOROS062`. The client switch (`AiorosClient`) is on in every app, so `AIOROS046`, `AIOROS048`, `AIOROS049`, `AIOROS050`, `AIOROS052`, `AIOROS060`, `AIOROS061` and `AIOROS063` fail every build from now on, the editor's included, not only the installer's. The property is transitional and will be removed at the beta. Naming the server in the project (`<AiorosServer>https://your.site</AiorosServer>`) is optional; `aioros build --installer --server=` can still pass it.

### 10. Build the installer

Build it with `aioros build --installer --server=https://your.site`. The publish ends with `Leak check: the client installer in … holds no server reference and no server file.`, or fails with `AIOROS051` naming the library and the reference that brings it, or the type and its file. A client file that is legitimately the same as a server file (an empty list, a shared logo) is allowed by `<AiorosServerContentAllow Include="wwwroot/logo.png" Source="Server/logo.png" />`, one file at a time. To run the client build locally in `Development`, set `Aioros:Server` to your website's address.
