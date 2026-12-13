# Client build

An installer published for the Client role (`aioros build --installer --server=...`, which sets `AiorosInstalled` and `AiorosServer`, so `AiorosClientBuild`) runs on every user's machine against a remote server, and .NET assemblies decompile readily. The client build compiles the same project without its server part, marked by files and references, never by code stripped inside a file:

- **Server files:** `*.Loader.cs`, `*.Server.cs` and everything under the project's top-level `Server/` folder.
- **Server references:** a `ProjectReference` or `PackageReference` with `Aioros="Server"`.
- **The server entry point:** the generated `AiorosApplication` declares `static partial void Server(WebApplicationBuilder builder)` and `static partial void Server(WebApplication app)`, which the app implements in a server file, so that without the file C# removes the calls.

The generators read the left-out files as an analysis-only compilation, so the client gets the loaders' and functions' stubs, codecs and contracts without their bodies. Precedents: React Router and Remix `.server` modules, Next.js `server-only`, Leptos and Dioxus `#[server]` with `cfg(feature = "ssr")`, and Blazor's Server and Client projects (see the [architecture](../architecture.md#decisions)).

10 criteria. Each has an identifier and exactly one test.

## Installer

### CLIENT-01: A client installer carries no server code

- **Given** an app that takes Aioros from its NuGet package, with a page loader in `Pages/Page.Loader.cs`, a server function implemented in `Server/`, its registration in `Program.Server.cs` (`AiorosApplication.Server(builder)`), a `ProjectReference` to a backend library on `Microsoft.Data.Sqlite` and a `PackageReference`, both marked `Aioros="Server"`
- **When** it is published as a client installer
- **Then**
  - The app's assembly defines no type declared in a server file and holds no string written only in one, and references neither the backend nor the server package.
  - The publish folder holds neither the backend's assembly, nor the server package's, nor any package the backend brings with it, transitive ones included (`Microsoft.Data.Sqlite`, `SQLitePCLRaw`, the native `e_sqlite3` of every runtime), and its `deps.json` names none of them: marking the reference is enough, though NuGet restores those packages, since a package's build files never take part in a restore.
  - The app's assembly keeps the generated client of the function and the page's loader stub.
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
  - The registry lists the `orders` group once, with its client, its routes and the access rule read from `Orders`.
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
