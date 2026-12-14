# Client build

An installer published for the Client role (`aioros build --installer --server=...`, which sets `AiorosInstalled` and `AiorosServer`, so `AiorosClientBuild`) runs on every user's machine against a remote server, and .NET assemblies decompile readily. The client build compiles the same project without its server part, marked by files and references, never by code stripped inside a file:

- **Server files:** `*.Loader.cs` but client loaders (`*.Client.Loader.cs`), `*.Server.cs` and everything under the project's top-level `Server/` folder, C# or not (content, data, resources), whatever their case.
- **Server references:** a `ProjectReference` or `PackageReference` with `Aioros="Server"`.
- **The server entry point:** the generated `AiorosApplication` declares `static partial void Server(WebApplicationBuilder builder)` and `static partial void Server(WebApplication app)`, which the app implements in a server file, so that without the file C# removes the calls.

The generators read the left-out files as an analysis-only compilation, so the client gets the loaders' and functions' stubs, codecs and contracts without their bodies. Precedents: React Router and Remix `.server` modules, Next.js `server-only`, Leptos and Dioxus `#[server]` with `cfg(feature = "ssr")`, and Blazor's Server and Client projects (see the [architecture](../architecture.md#decisions)).

38 criteria. Each has an identifier and exactly one test.

## Installer

### CLIENT-01: A client installer carries no server code

- **Given** an app that takes Aioros from its NuGet package, with a page loader in `Pages/Page.Loader.cs`, a server function implemented in `Server/` whose method has `[Authorize]` with a role and a policy named by a constant declared there, a page loader inheriting `[Authorize]` with a role from its base class in `Server/`, a page loader with an attribute of `Server/` deriving from `AuthorizeAttribute` that sets another role, its registration in `Program.Server.cs` (`AiorosApplication.Server(builder)`), a `ProjectReference` to a backend library on `Microsoft.Data.Sqlite` and a `PackageReference`, both marked `Aioros="Server"`
- **When** it is published as a client installer
- **Then**
  - The app's assembly defines no type declared in a server file and holds no string written only in one, not even a role, a policy or a constant's value from an `[Authorize]` there, no published file holds one either, and it references neither the backend nor the server package.
  - The publish folder holds neither the backend's assembly, nor the server package's, nor any package the backend brings with it, transitive ones included (`Microsoft.Data.Sqlite`, `SQLitePCLRaw`, the native `e_sqlite3` of every runtime), and its `deps.json` names none of them: marking the reference is enough, though NuGet restores those packages, since a package's build files never take part in a restore.
  - The app's assembly keeps the generated client of the function and the page's loader stub.
  - The installer's leak check (`AIOROS051`) passes.
- **When** it is published as an installer without a server (the app with its server in process)
- **Then** all of them are published, as before.

### CLIENT-02: The client build loads its data and calls its functions on the server

- **Given** the same app published as a client installer, and built as the website
- **When** the client starts, with no display, against the running website
- **Then** its page shows the data the server's loader read, through `/_data`, and the result of a server function, through `/_sf`, both answered with `200`.

## Generator

### CLIENT-03: Contracts are the same in the server and the client build

- **Given** an app with a page whose loader in `Page.Loader.cs` returns a record, and a server function registered in `Program.Server.cs` with `[Authorize]` on its implementation in `Server/`
- **When** it is built normally, then as a client build with those files left out of the compilation and passed as server sources
- **Then** the page's `DataContract` and the function group's contract hash are equal in both builds, so a client never gets `426` from a server built from the same sources.

### CLIENT-04: A loader of a client build is a stub that names no server type

- **Given** a page whose model takes its loader's data, and a loader in `Page.Loader.cs` that a client build leaves out
- **When** the client build is generated
- **Then**
  - The page's definition keeps its loader with the data's codec and the model's creation, and the generated code names neither the loader nor the services it takes.
  - Calling the loader throws `InvalidOperationException` saying it runs on the server, which the installed client never does: it reads `/_data`.

### CLIENT-05: A function registered in a server file gets its client in the client build

- **Given** `AddServerFunction<IOrders, Orders>("orders")` in `Program.Server.cs` and `[Authorize(Roles = "Staff")]` on `Orders` in `Server/Orders.cs`, both left out of a client build, and `[ServerFunctions("orders")]` on `IOrders` in client code
- **When** the client build is generated
- **Then**
  - The registry lists the `orders` group once, with its client and its routes, and without the access rule read from `Orders`: the server enforces it, so the generated client holds neither its role nor `Anonymous`, which the server build keeps.
  - The group has no in-process wrapper, and the generated code names no `Orders`.

### CLIENT-06: Problems in server files are reported by the server build only

- **Given** a server function without an access rule implemented in `Server/Orders.cs`, which the server build reports (`AIOROS046`)
- **When** the client build is generated with that file left out
- **Then** it reports nothing located in the server file and generates the client; the server build still reports it.

### CLIENT-07: Server code in a client file is reported

- **Given** `builder.AddServerFunction<IOrders, Orders>()` or `builder.Server(...)` in `Program.cs`
- **When** the project is analyzed
- **Then**
  - Each call is a warning, `AIOROS048`, saying the installed client would carry it and to move it into `AiorosApplication.Server(builder)` in a server file.
  - With `<AiorosClient>true</AiorosClient>`, it is an error.
- **When** the same calls are in `Program.Server.cs`, a `*.Loader.cs` file or under `Server/`
- **Then** nothing is reported.

## Host

### CLIENT-08: The server entry point runs only where the server runs

- **Given** an app whose entry point hands the host its `Server(builder)` and `Server(app)` methods
- **When** it starts as the website or as the desktop app with its server in process
- **Then** `Server(builder)` runs before `CreateBuilder` returns and `Server(app)` runs in `MapAioros`, before the website maps its pages.
- **When** it starts as the installed client
- **Then** neither runs.

### CLIENT-09: The installed client registers the client of every function itself

- **Given** an app whose function groups are generated, started as the installed client with no `AddServerFunction` call
- **When** a service resolves a function interface
- **Then** it gets the generated client, which calls the configured server.

### CLIENT-10: A client build never runs without its server

- **Given** an app built as a client (`AiorosClientBuild`)
- **When** it starts with no server (in `Development`, where the baked server is ignored, without `Aioros:Server`) or as the website
- **Then** `CreateBuilder` throws `InvalidOperationException` saying the build has no server code, that it runs only as the installed client, and to set `Aioros:Server` or to build without `AiorosServer` for an app with its server in process.

## Boundary

Client code is every file of the app but its server files, and it compiles in the client build without them and without the server references. An analyzer reports, in every build and so in the editor while the code is written, client code that would not exist in the installed client. A warning in an app that never opted into the split, and an error in an app that declares its client and server boundary (see [Strict by default](#strict-by-default)). MSBuild describes the references to the analyzer in an additional file, as Roslyn's banned and public API analyzers read theirs.

### CLIENT-11: Client code that uses a server file's code is reported

- **Given** `Orders` declared in `Server/Orders.cs`, and a partial `Catalog` declared in `Models/Catalog.cs` whose method `Load` is declared in `Models/Catalog.Server.cs`
- **When** `OrdersModel`, in `Models/OrdersModel.cs`, holds an `Orders`, calls `Orders.Count()` and calls `Catalog.Load()`, and the project is analyzed
- **Then**
  - Each use is a warning, `AIOROS049`, at its line: `'OrdersModel' uses 'Orders', which is server-only (declared in Server/Orders.cs, a server file); it does not exist in the installed client. Call it through a server function, or move this code into a server file (*.Server.cs, *.Loader.cs or the Server/ folder).`, once per line and server file or reference, and `Catalog.Load` likewise.
  - Using `Catalog` itself, declared in client code, is not reported.
  - With `<AiorosClient>true</AiorosClient>`, they are errors.
- **When** the same code is in `Server/`, a `*.Server.cs` or a `*.Loader.cs` file, in any case (`server/`, `*.server.cs`)
- **Then** nothing is reported.

### CLIENT-12: Client code that uses a server reference's types is reported

- **Given** a reference to `Backend` marked `Aioros="Server"`, which declares `AppDbContext` and depends on the package `Microsoft.EntityFrameworkCore`, and the app's own package `Microsoft.Data.Sqlite`, which `Backend` also depends on
- **When** `UsersModel`, in client code, takes an `AppDbContext`, a `DbContext` and a `SqliteConnection`, and the project is analyzed
- **Then**
  - `AppDbContext` is `AIOROS049`: `'UsersModel' uses 'AppDbContext', which is server-only (declared in Backend, referenced with Aioros="Server"); ...`.
  - `DbContext` is `AIOROS049`, naming the reference that brings it: `(from Microsoft.EntityFrameworkCore, which only Backend brings, referenced with Aioros="Server")`.
  - `SqliteConnection` is not reported: a client reference brings it, as the desktop's local database does.
- **When** the app has no server reference
- **Then** nothing is reported.

### CLIENT-13: A client reference that brings a server reference is reported

- **Given** `Backend` marked `Aioros="Server"` and `Helpers`, a client project reference, which references `Backend`
- **When** the project is analyzed
- **Then**
  - It is a warning, `AIOROS050`: `'Backend' is referenced with Aioros="Server", but the client reference 'Helpers' depends on it (Helpers > Backend), so the installed client still carries it; mark 'Helpers' Aioros="Server" too, or remove its dependency on 'Backend'`.
  - Client code that uses `Backend`'s types is still `AIOROS049`.
  - With `<AiorosClient>true</AiorosClient>`, it is an error.

### CLIENT-14: The build describes the server references to the analyzer

- **Given** the app of CLIENT-01, a client file `Models/Leaky.cs` that uses the backend's `Stock`, and a client project reference `ClientSplit.Helpers` that references the backend
- **When** it is built normally, not as a client, with `AiorosClient` set to `false`
- **Then** the build succeeds and reports `AIOROS049` at `Models/Leaky.cs` and the line of the use, and `AIOROS050` naming `ClientSplit.Backend` and `ClientSplit.Helpers`, as warnings.

## Strict by default

An app declares its client and server boundary when it names its server in its project (`<AiorosServer>`, the origin the installed client calls), marks a reference `Aioros="Server"` or `Aioros="Contract"`, or holds server files of its own: the top-level `Server/` folder or a `*.Server.cs` file (`Program.Server.cs` included), whatever their case. A loader (`*.Loader.cs`) is not a declaration, since every web app with a loader has one. One package serves the website and the desktop, so nothing else in a project says it ships a client; an app that passes its server only through `aioros build --installer --server=` still declares the boundary through its files and references. Such an app's `AiorosClient` defaults to `true` before the analyzers' configuration is written, in every build and so in the editor's, which turns the boundary diagnostics (`AIOROS048`, `AIOROS049`, `AIOROS050`, `AIOROS052`) and `AIOROS046` into errors. An app that never opted into the split keeps them warnings. The publish leak check (`AIOROS051`) and an unreadable access rule (`AIOROS058`) are errors whatever the switch says.

*Precedent: Next.js's `server-only` fails the build once a module declares itself server-only, and Remix and React Router refuse a `.server` module the client imports, with no further opt-in; TypeScript's `strict` is the default of a new project and is turned off one flag at a time.*

### CLIENT-34: An app that names its server is strict by default

- **Given** an app whose project sets `AiorosServer` and not `AiorosClient`
- **When** it is built normally, and as a client installer (`AiorosInstalled`)
- **Then** the analyzers' configuration says `build_property.AiorosClient = true` in both.

### CLIENT-38: An app that declares its boundary in files or references is strict by default

- **Given** four apps without `AiorosServer` or `AiorosClient`: one with `server/Orders.cs` (any case), one with `Program.Server.cs`, one with a project reference marked `Aioros="Server"` and one with a project reference marked `Aioros="Contract"`
- **When** each is built normally
- **Then** the analyzers' configuration of each says `build_property.AiorosClient = true`.

### CLIENT-35: An explicit false keeps the boundary diagnostics warnings

- **Given** an app whose project sets `AiorosServer` and `<AiorosClient>false</AiorosClient>`, and holds `Server/Orders.cs`
- **When** it is built normally, and as a client installer
- **Then** the analyzers' configuration says `build_property.AiorosClient = false` in both, so the boundary diagnostics and `AIOROS046` are warnings; the leak check still fails the client publish (CLIENT-15).

### CLIENT-36: A web-only app keeps warnings

- **Given** an app that sets neither `AiorosServer` nor `AiorosClient`, has no server file and no marked reference, and has an ordinary loader, `Pages/Page.Loader.cs`
- **When** it is built normally, and as an installer with its server in process (`AiorosInstalled` alone)
- **Then** the analyzers' configuration says `build_property.AiorosClient = ` (empty) in both, so the boundary diagnostics are warnings (CLIENT-14).

### CLIENT-37: The editor's build of an app with a declared boundary fails on it

- **Given** the app of CLIENT-14, whose backend is marked `Aioros="Server"`, with no `AiorosServer` and no `AiorosClient`
- **When** it is built normally, not as a client, as the editor builds it
- **Then** the build fails with `error AIOROS049` at `Models/Leaky.cs` and the line of the use, and `error AIOROS050` naming `ClientSplit.Backend` and `ClientSplit.Helpers`.

## Leak check

After a client publish, the build reads the published assemblies with System.Reflection.Metadata and fails with `AIOROS051` when the server's code reached them. There is no list of server-only framework assemblies: EF Core, SQLite and ASP.NET Core are legitimately used by installed clients (a local database, the generic host), so a server assembly is one the app marks `Aioros="Server"`.

### CLIENT-15: A client installer that would carry a server reference fails

- **Given** the app of CLIENT-14, whose client project `ClientSplit.Helpers` uses the backend, without `Models/Leaky.cs`
- **When** it is published as a client installer
- **Then** the publish fails with `AIOROS051` saying that `ClientSplit.Backend`, referenced with `Aioros="Server"`, is in the installer, that `ClientSplit.Helpers` references it, and to mark the client reference `Aioros="Server"` or remove its dependency.

### CLIENT-16: A client installer with a type compiled from a server file fails

- **Given** the app of CLIENT-15 with a build step that adds `Server/Leak.cs` back to the compilation after the client build left it out
- **When** it is published as a client installer
- **Then** the publish fails with `AIOROS051` naming the type `ClientSplit.Server.Leak` and its server file `Server/Leak.cs`.

### CLIENT-20: A client installer carrying a package only a server reference brings fails

- **Given** the app of CLIENT-01, taking Aioros from its packed packages, with the build step that keeps the server references' packages out of the publish (`AiorosServerPackages`) taken away, as a packaging gap would
- **When** it is published as a client installer
- **Then** the publish fails with `AIOROS051` naming `Microsoft.Data.Sqlite.Core`, which only `ClientSplit.Backend` brings, and `Dapper`, referenced with `Aioros="Server"`.

### CLIENT-27: A client installer carries no file of the Server folder

- **Given** the app of CLIENT-01 with `Server/service-account.json` holding a private key, `Server/data/seed.json`, and `Server/Strings.resx` with its Spanish satellite `Server/Strings.es.resx`
- **When** it is published as a client installer
- **Then** the publish folder holds neither JSON file nor a satellite assembly, the app's assembly embeds no resource of the `Server/` folder, no published file holds any of their strings, and the leak check passes.
- **When** it is published as an installer with its server in process
- **Then** both files, the resource and its satellite are published, as before.

### CLIENT-28: A client installer carrying a server file fails

- **Given** the app of CLIENT-27 with build steps that add `Server/data/seed.json` to the client installer's publish under its own path and `Server/service-account.json` as `credentials/service-account.json`, after the client build left them out
- **When** it is published as a client installer
- **Then** the publish fails with `AIOROS051` naming `Server/data/seed.json`, a file of the `Server/` folder in the publish folder, and `credentials/service-account.json` with its source `Server/service-account.json`, and with `AIOROS047` saying `credentials/service-account.json` holds a value that looks like a private key at `private_key`, without the value.

### CLIENT-29: A client installer carrying a resource of the Server folder fails

- **Given** the app of CLIENT-27 with a build step that embeds `Server/Strings.resx` and `Server/Strings.es.resx` again after the client build left them out
- **When** it is published as a client installer
- **Then** the publish fails with `AIOROS051` naming the resource `ClientSplit.Server.Strings.resources` and its server file in `ClientSplit.dll`, and `ClientSplit.Server.Strings.es.resources` in the satellite `es/ClientSplit.resources.dll`; a resource whose name starts with the root namespace and `.Server.` fails likewise when its item is unknown.
- **When** the app has a client resource `Server.resx` at the project's root, embedded as `ClientSplit.Server.resources`
- **Then** the client installer keeps it and the leak check passes: the name rule covers only resources whose item is unknown, and this one's item is outside `Server/`.

### CLIENT-30: The server-file conventions ignore case

- **Given** the app of CLIENT-27 with `server/Lower.cs`, `Models/Pricing.server.cs` and `Pages/Extra.loader.cs`, each returning a marker, and its client loader renamed `Pages/machine/Page.CLIENT.loader.cs`
- **When** it is published as a client installer
- **Then** the app's assembly holds none of the three markers and keeps the client loader `ClientSplit.Pages.MachineLoader` with its strings; published with its server in process, it holds all three.
- **When** a build step adds `server/Lower.cs` back to the client compilation
- **Then** the publish fails with `AIOROS051` naming `ClientSplit.Lower.LowerProbe` and its server file `server/Lower.cs`: the build, the analyzer and the leak check classify files the same way, since a file system that ignores case (Windows, macOS) shows nothing wrong with `server/`.

### CLIENT-33: Server content that leaves the Server folder under another name fails

- **Given** the app of CLIENT-27 with `Config/linked.json`, a symbolic link to `Server/linked-source.json`; `Data`, a symbolic link to the folder `Server/datadir` holding `rows.json`; and a build step that copies `Server/copy-source.json` into the publish folder as `copied.json` without telling the publish
- **When** it is published as a client installer
- **Then** the publish fails with `AIOROS051` naming `Config/linked.json`, `Data/rows.json` and `copied.json`, each with the server file whose content it holds: the leak check compares the content of every published file with every file under `Server/` (links followed), so a file fails however it got there; a file under `Server/` smaller than 16 bytes, which holds nothing worth keeping from the client and would match every blank or trivial file, is left to the path checks.
- **Given** `Config/shared.json` and `Config/dup.json`, client files with the same content as `Server/shared.json` and `Server/dup.json`
- **When** the project lists `<AiorosServerContentAllow Include="Config/shared.json" Source="Server/shared.json" />`, an entry for `Config/tiny.json`, which holds no server content, one for `Config/dup.json` naming `Server/shared.json`, one for the renamed server file `credentials/service-account.json`, and one for `Config/other.json` without a `Source`
- **Then** `Config/shared.json` passes; `Config/dup.json` and `credentials/service-account.json` still fail; the entry without a `Source` fails the publish with `AIOROS051` saying it must name the server file; and the publish warns with `AIOROS051` for each entry that allows nothing: an entry allows one published file (relative to the publish folder, in any case) holding the content of the one server file it names, never a server file published under its own path or by a publish item.

*Precedent: Git and content-addressed stores identify a file by the hash of its content, not by its name; GitHub's push protection lets a developer allow one detected secret at a time.*

## Contracts

Everything a server function takes or returns crosses the network to the installed client, so it must exist there.

### CLIENT-17: A server function exchanges only client types

- **Given** `[ServerFunctions] IOrders` in client code, `Order` declared in `Server/Order.cs` and `AppDbContext` declared in `Backend`, marked `Aioros="Server"`
- **When** `IOrders` returns `Task<IReadOnlyList<Order>>`, takes an `AppDbContext` and returns a client record, and the project is analyzed
- **Then**
  - The first two are `AIOROS052` at their method: `'IOrders.Latest' returns 'Order', which is server-only (declared in Server/Order.cs, a server file); everything a server function takes or returns reaches the installed client, so use a contract type: a DTO in client code or in a project marked Aioros="Contract"`, and `takes` for the parameter; `AIOROS049` is not reported again for them.
  - The client record is not reported.
  - An interface registered with `AddServerFunction<IStock, Stock>()` without `[ServerFunctions]` is reported at its method when it is declared in the project, and at the registration when it comes from a referenced assembly.
  - A server function's interface declared in a server file is `AIOROS052`: `'IAudit' is a server function's interface, but it is declared in Server/IAudit.cs, a server file; the installed client calls it, so declare it in client code`.
  - With `<AiorosClient>true</AiorosClient>`, they are errors.

### CLIENT-18: A server function never exchanges an entity the server's database maps

- **Given** `ShopDb : DbContext` in `Server/ShopDb.cs` with a `DbSet<Customer>`, `Customer` declared in client code, and a client record `CustomerPage` holding a `List<Customer>`
- **When** a server function returns `Task<Customer>` and another returns `Task<CustomerPage>`
- **Then** both are `AIOROS052`: `'ICustomers.Find' returns 'Customer', an entity that 'ShopDb' maps (DbSet<Customer>); a server function sends all of it to the installed client, so return a DTO with only what the client needs`, and for the record `returns 'CustomerPage', which holds 'Customer' ...`; a type no `DbSet` maps is not reported.
- **Given** `Shop.Contracts`, a referenced project, declaring `Order`, a record `OrderEnvelope(Order Item, int Count)` and a class `OrderBox` with an `Order?` property, and `Shop.Backend`, referenced with `Aioros="Server"`, whose `DbContext` `OrdersDb` maps `DbSet<Order>`
- **When** server functions return `Task<OrderEnvelope>`, `Task<OrderBox>` and `Task<List<OrderBox>>`
- **Then** each is `AIOROS052`: `returns 'OrderEnvelope', which holds 'Order', an entity that 'OrdersDb' maps (DbSet<Order>) ...`, and the same with `'OrderBox'` for the other two.

### CLIENT-19: A contract project holds every server-function interface

- **Given** a project reference marked `Aioros="Contract"`, `Shop.Contracts`
- **When** a server function's interface is declared in the app instead
- **Then** it is an error, `AIOROS053`: `'IOrders' is a server function's interface outside the contract project; the app marks Shop.Contracts Aioros="Contract", which then holds every server function's interface, so move it there`.
- **When** the interface is in `Shop.Contracts`, or no reference is marked `Aioros="Contract"`
- **Then** nothing is reported.

## Client loaders

A page the web never renders (`a:Page.Platforms="Desktop"`) usually reads the workstation: a keychain, local repositories, a local CLI. Its loader named `Page.Client.Loader.cs` is client code: it compiles in every build and runs in the app's own process in every desktop role, the installed client included. Every other loader stays on the server. Precedents: SvelteKit's universal `+page.ts` beside `+page.server.ts`, React Router's `clientLoader` beside `loader`, and Next.js client components that fetch on their own (see the [architecture](../architecture.md#decisions)).

### CLIENT-21: A client loader is client code in every build

- **Given** a page with `a:Page.Platforms="Desktop"` whose model takes the data of its loader in `Pages/Page.Client.Loader.cs`
- **When** the client build is generated, and the server build
- **Then**
  - In both, the page's loader is marked `Local` and loading it returns the data its `Load` method returned, with the model created from it.
  - The client build's generated code names the client loader and no stub that refuses to run.
  - Nothing is reported.

### CLIENT-22: A client loader sits only beside a page the web never renders

- **Given** a loader in `Page.Client.Loader.cs`
- **When** its page has no `a:Page.Platforms`, or `a:Page.Platforms="Web, Desktop"`
- **Then** it is an error, `AIOROS054`, at the loader: `'App.Pages.MachineLoader' is a client loader, but 'Pages/Page.axaml' is also rendered on the web, and a client loader runs on the user's machine only; mark the page a:Page.Platforms="Desktop", or rename the file Page.Loader.cs to load its data on the server`.
- **When** it is a layout's (`Layout.Client.Loader.cs`) or a view's (`Card.Client.Loader.cs`), even beside a `Layout.Loader.cs`
- **Then** it is `AIOROS054` alone, offering only the rename, since a layout or a view has no platforms to mark: `'App.Pages.MachineLoader' is a client loader, but 'Pages/Layout.axaml' is a layout, which pages served on the web can share, and a client loader runs on the user's machine only; rename the file Layout.Loader.cs to load its data on the server`, and for the view `'Views/Card.axaml' is a view, which pages served on the web can show`; `AIOROS055` is not reported.
- **When** the page has `a:Page.Platforms="Desktop"` or `"Desktop, Mobile"`
- **Then** nothing is reported.

### CLIENT-23: A page loads its data in one place

- **Given** a desktop-only page with both `Page.Client.Loader.cs` and `Page.Loader.cs`
- **When** the project is built
- **Then** it is an error, `AIOROS055`, at the server loader, and only for such a page (a page the web renders gets `AIOROS054` alone): `'Pages/Page.axaml' has the client loader 'App.Pages.MachineLoader' and the server loader 'App.Pages.ServerLoader'; a page the web never renders loads its data once, so keep Page.Client.Loader.cs and call a server function for what the server holds, or keep Page.Loader.cs alone`, and the client loader stays the page's.
- **When** the same app is generated as a client build, with `Page.Loader.cs` left out as a server source
- **Then** nothing is reported there, as for every problem located in a server file (CLIENT-06).

### CLIENT-31: A desktop-only page's server loader states who may read it

- **Given** a page with `a:Page.Platforms="Desktop"` whose loader is in `Pages/Page.Loader.cs`, without `[Authorize]` or `[AllowAnonymous]` on it, its page's model or its layouts' loaders and models
- **When** the project is built
- **Then** it is a warning, `AIOROS057`, at the loader: `'App.Pages.ServerLoader' loads the data of 'Pages/Page.axaml', a page the web never renders, yet it answers /_data to anyone who asks, signed in or not, because neither it, its page nor its layouts have an access rule; add [Authorize] to the loader, or [AllowAnonymous] if anyone may read its data (a folder convention in MapAioros protects it too, but the build cannot see one, so state the rule on the loader)`: the web shows a stand-in, but `/_data` serves the installed client, and anyone else, as it serves every loader. A folder convention (`AuthorizeFolder`) is composed at run time, where the build cannot read it, so the message says so instead of passing over it.
- **When** the loader has `[Authorize]` or `[AllowAnonymous]`, or inherits one from its base class, a layout's loader has `[Authorize]`, the page is also rendered on the web (no `a:Page.Platforms`, or `"Web, Desktop"`), or the client build leaves the loader out as a server source
- **Then** nothing is reported.

*Precedent: `AIOROS046` for a server function without an access rule; Next.js and TanStack Start document every server entry point as public.*

### CLIENT-24: A client loader never uses server-only code

- **Given** a type declared in `Server/Vault.cs`, and a type of `Backend`, referenced with `Aioros="Server"`
- **When** `Pages/Page.Client.Loader.cs` uses them, and the project is analyzed
- **Then** each use is `AIOROS049` at its line, as for any client code, an error with `<AiorosClient>true</AiorosClient>`.
- **When** `Pages/Page.Loader.cs` uses them
- **Then** nothing is reported.

### CLIENT-25: A client loader runs where the app runs

- **Given** a desktop-only page whose loader is a client loader, and another whose layout has a server loader and whose page has a client loader
- **When** the installed client, whose data comes from a server's `/_data`, opens the first
- **Then** its loader runs in the app's process and its data is shown, with no request to the server.
- **When** it opens the second
- **Then** it asks `/_data` once, for the layout; the server answers the page's segment without running its loader, which runs in the app's process.
- **When** the desktop app with its server in process opens the first
- **Then** its loader runs in the app's process, as every loader does there.

### CLIENT-32: The website never runs a client loader

- **Given** a website whose pages, with `AIOROS054` suppressed, pair a client loader with a page the web renders, a layout or a view
- **When** it maps its pages
- **Then** it refuses to start with `InvalidOperationException`: `The website cannot serve '/machine': 'Pages/machine/Page.axaml' has a client loader, which runs on the user's machine only, never on the website (AIOROS054). Mark the page a:Page.Platforms="Desktop" when only the desktop shows it, or rename the loader's file Page.Loader.cs (Layout.Loader.cs, View.Loader.cs) to load its data on the server.`, naming the layout or the view when the loader is theirs, so no request reaches one, `/_data` or not.
- **When** the only client loader is the page's own and the page is desktop-only
- **Then** it maps its pages as before.

### CLIENT-26: A client installer keeps its client loaders

- **Given** the app of CLIENT-01 with a desktop-only page whose loader is in `Pages/machine/Page.Client.Loader.cs`
- **When** it is published as a client installer
- **Then** the app's assembly defines the client loader's type and holds its strings, while the server loader `ClientSplit.Pages.HomeLoader` stays out, and the installer's leak check passes.
