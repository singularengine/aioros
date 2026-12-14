# Moving an app to the client and server split

From this release, an installed client (`aioros build --installer --server=https://your.site`) is built without your server code and ships no server settings. This guide shows how to migrate an existing app. [Client and server code](concepts.md#client-and-server-code) explains the model; this page is the checklist.

## Who needs it

- **An app that ships a client installer** follows every step below. Its installer build changes, and some of those changes stop it from compiling or starting until the app is moved. Once it declares its client and server boundary (a server file, a reference marked `Aioros="Server"`, or `<AiorosServer>`), the boundary's diagnostics and `AIOROS046` are errors in every build; [the steps](#steps) say how to keep them warnings while it moves.
- **Every other app**, a website alone or a desktop app that runs its server in process, compiles every file as before. It sees warnings (`AIOROS046`, `AIOROS048`) and one behavior change, the `FallbackPolicy` of [step 2](#2-state-who-may-call-each-server-function), and nothing else breaks.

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
| A server function without `[Authorize]` or `[AllowAnonymous]` (`AIOROS046`) | Every build | An error in an app that declares its client and server boundary (`Server/`, `*.Server.cs`, a reference marked `Aioros="Server"` or `Aioros="Contract"`, or `AiorosServer`), unless it sets `<AiorosClient>false</AiorosClient>`; a warning in an app that never opted into the split, an error everywhere at the beta |
| An `[Authorize]` that an `[AllowAnonymous]` farther away or beside it cancels (`AIOROS056`), and a desktop-only page's server loader without an access rule (`AIOROS057`) | Every build | Warnings |
| An `[Authorize]` inherited from a base class or an overridden method, and an attribute deriving from `AuthorizeAttribute` or `AllowAnonymousAttribute`, now protect or open a page, a view or a server function as in ASP.NET Core; one whose roles or policy the build cannot read is `AIOROS058` | Every build | Behavior: such pages and functions were open before; an error for an unreadable rule |
| An `[Authorize]` or `[AllowAnonymous]` on a loader's load method now protects or opens its page, layout or view with its class's rule; an access attribute anywhere else the build never read one is `AIOROS059` | Every build | Behavior: such pages were open before; an error for a misplaced attribute |
| A rule's `AuthenticationSchemes` are honored on a page, its `/_data`, a view and a server function: a rule naming `Bearer` refuses a cookie sign-in with `401` | Every build | Behavior: callers signed in with another scheme were admitted before |
| The not-found page, the error page and the desktop-only stand-in are shown only under their own rules and their layouts': `/_data` for an unknown path answers `401` or `403` when the not-found page's rules refuse the caller, and elsewhere a refused special page leaves the answer's status without the page | Website | Behavior: such answers showed these pages' data to anyone before |
| `AuthorizeFolder("/")` and `AllowAnonymousToFolder("/")` also apply to the not-found page, the error page and the desktop-only stand-in: with `AuthorizeFolder("/")` an anonymous visitor to an unknown address gets the sign-in redirect instead of the not-found page | Website | Behavior: an unknown address answered `404` with the not-found page to anyone before |
| The secret check also reports a `*_KEY` line holding a random value, a `PW` name, a quoted passphrase after `=`, and a capitalized word after `=` (`ADMIN_PW=Winter`) | Client installer | Errors for values that shipped before |
| The website refuses to start when one of its access rules could not be read at build time (only possible with `AIOROS058` suppressed), and such a rule refuses every request with `403` | Website | Breaks at startup |
| The website refuses to start when it would run a client loader beside a page it renders, a layout or a view (only possible with `AIOROS054` suppressed) | Website | Breaks at startup |
| A server registration in client code (`AIOROS048`), client code that uses server code (`AIOROS049`), a client reference that brings a server one (`AIOROS050`), a server function's contract that holds server types or entities (`AIOROS052`) | Every build | Errors in an app that declares its client and server boundary, or with `<AiorosClient>true</AiorosClient>`; warnings with `<AiorosClient>false</AiorosClient>` and in an app that never opted into the split (a loader such as `Page.Loader.cs` declares nothing) |

## Steps

Update the `Aioros` packages, build, and keep the list of warnings: each step below clears some of them. Step 1 creates the app's first server file, which declares its client and server boundary, and so does an app that already has a `Server/` folder, a `*.Server.cs` file, a reference marked `Aioros="Server"` or `Aioros="Contract"`, or `<AiorosServer>` in its project: from then on `AIOROS046`, `AIOROS048`, `AIOROS049`, `AIOROS050` and `AIOROS052` are errors. To move step by step, add `<AiorosClient>false</AiorosClient>` to the app's project before you start, which keeps them warnings, and remove it at [step 9](#9-make-the-boundary-an-error). The publish's leak check (`AIOROS051`) and an unreadable access rule (`AIOROS058`) stay errors.

### 1. Move the server's registrations into Program.Server.cs

Create `Program.Server.cs` beside `Program.cs` and implement the generated server entry point. Move into it every line only the server runs: `AddServerFunction`, the `DbContext`, authentication, server-only endpoints, and the body of any `builder.Server(...)`. `AIOROS048` points at each one left in `Program.cs`.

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

Move each server function's implementation, and the services only it uses, into the `Server/` folder or a `*.Server.cs` file. Loaders are already server files when they are named `Page.Loader.cs`. Keep each function's interface and each loader's data record in client code, beside the model: a record declared inside `Page.Loader.cs` must move out of it, or the client will not compile.

### 4. Mark the backend

Mark the project that holds the database and the server's logic:

```xml
<ProjectReference Include="../Shop.Data/Shop.Data.csproj" Aioros="Server" />
```

Marking only the backend is enough. Every package it brings, Entity Framework, the database driver and its native libraries included, stays out of the client with it; you do not need to add or mark a `PackageReference` for them in the app. Mark a package the app references directly only when the server alone uses it. If another client project references the backend, `AIOROS050` names the chain: mark that project too, or remove its dependency.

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

Once the build has no warnings, remove `<AiorosClient>false</AiorosClient>` from the app's project. The app declares its boundary through its server files and its marked references, so its client switch (`AiorosClient`) is on by default, and `AIOROS046`, `AIOROS048`, `AIOROS049`, `AIOROS050` and `AIOROS052` fail every build from now on, the editor's included, not only the installer's. Naming the server in the project (`<AiorosServer>https://your.site</AiorosServer>`) is optional; `aioros build --installer --server=` can still pass it.

### 10. Build the installer

Build it with `aioros build --installer --server=https://your.site`. The publish ends with `Leak check: the client installer in … holds no server reference and no server file.`, or fails with `AIOROS051` naming the library and the reference that brings it, or the type and its file. A client file that is legitimately the same as a server file (an empty list, a shared logo) is allowed by `<AiorosServerContentAllow Include="wwwroot/logo.png" Source="Server/logo.png" />`, one file at a time. To run the client build locally in `Development`, set `Aioros:Server` to your website's address.
