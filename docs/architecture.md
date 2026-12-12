# Architecture

How Aioros is put together: what the pieces are, what happens when a page is requested, and why it is built this way. Read this if you want to work on the framework or judge its design. To build an app with it, start with [Concepts](concepts.md).

## Contents

- [The system at a glance](#the-system-at-a-glance)
- [How a page is answered](#how-a-page-is-answered)
- [How a post is answered](#how-a-post-is-answered)
- [Live pages and hot reload](#live-pages-and-hot-reload)
- [The desktop](#the-desktop)
- [Layout](#layout)
- [Rules](#rules)
- [Decisions](#decisions)
- [Security](#security)

## The system at a glance

An Aioros app is XAML pages and C# view models. On the web, the server turns each page into HTML and CSS. On the desktop, the same XAML runs natively.

```mermaid
flowchart TD
    App["Your app: XAML pages, view models, services"]
    App --> Build["Build: routes, accessors, render plans"]
    Build --> Server["Web server: fills plans with data"]
    Build --> Desktop["Native window: runs the XAML"]
    Server --> Browser["Browser: HTML, CSS and one small script"]
    Desktop -->|"server functions over HTTP"| Server
```

Three parts do most of the work:

- **The page engine** runs Avalonia without a window. It lays a page out with its real styles and themes and writes the result as HTML. It compiles pages and answers the few requests a plan cannot.
- **Render plans** are what production serves. A plan is the page's fixed HTML with slots for the data. [Traced Render Compilation](trc.md) produces them.
- **The web target** is an ASP.NET Core host. It routes requests, runs loaders, fills plans and binds posts.

## How a page is answered

```mermaid
sequenceDiagram
    participant B as Browser
    participant R as Router
    participant L as Loaders
    participant P as Render plan
    B->>R: GET /issues/42
    R->>L: Run the loaders of the page and its layouts, in parallel
    L-->>P: Data for the view models
    P-->>B: HTML, written directly to the response
```

The route is found in a table generated at build time. The loaders run, the view models are created from their data, and the plan writes its bytes to the response through generated accessors. No control is created and no layout is computed, so production does not need Avalonia on this path.

A link click fetches the same page. The script swaps in what changed, so layouts stay in place and scroll and focus are kept.

If a plan is missing, the engine compiles the page on the first request and keeps the plan. Development always works this way, which is what makes hot reload simple. Production reads the plans that `aioros build` precompiled.

The engine runs Avalonia headless on a thread of its own. A process has one engine, because Avalonia's UI dispatcher belongs to one thread for the life of the process. Several hosts in one process, such as tests or a tool that starts the app, share it, each with its own XAML.

## How a post is answered

There is one interaction model, with no render modes to choose from. Every page is server-rendered HTML first, and every interaction is a post of an ordinary form.

```mermaid
flowchart TD
    Post["POST: the form's fields and the pressed button"] --> Check{"Same origin?"}
    Check -- No --> Refuse["Refused"]
    Check -- Yes --> Bind["Create the view models and bind the fields"]
    Bind --> Same{"Is the page the visitor saw still the same?"}
    Same -- No --> Stale["409: reload, offering the visitor's edits back"]
    Same -- Yes --> Run["Run the command"]
    Run --> Ok{"Did it succeed?"}
    Ok -- No --> Errors["Render the page with its validation messages"]
    Ok -- Yes --> Load["Run the loaders again and render"]
    Load --> Answer["Send only what changed"]
```

The server keeps no state per visitor between requests. View models are created for each request. After a command succeeds, a view model with a `Receive` method keeps its instance and is handed the new data, and one without it is created again from that data.

Fields and buttons are named in the page, so a post can only name something the page wrote. A button that the page did not write is refused. A field's name comes from its control's place in its region, the type, name and index of each of its ancestors, not from the order fields are written, so a control that is hidden or shown never moves another field's name, and the plan writes the names the engine writes. Inside a list, each name carries the key of its item, and a mark at the end of each region says what the lists held. Together they stop a post from landing on a different item when a list has changed.

What a control keeps only in the browser, such as the step of a wizard, travels in a hidden field sealed with ASP.NET Core Data Protection. It is opened only under the name it was written for, so it cannot be forged or moved to another control.

The state of a page that lives in its view model, such as an open sheet, a filter or a page number, travels the same way when the page lists it in `a:Web.Keep`. Each answer writes one sealed `_k` field with the kept members whose values differ from those the loaders give a view model created anew, and the next post restores them into its new view model before its fields are bound and its command runs. A view model created again after the command gets them too. A `_k` opens only on the path and for the visitor it was written for, and only within `KeptStateLifetime`; what it holds is UI state, which a command still checks against the current user and data.

The answer is usually a list of changed slots in JSON. When the plan cannot describe a change, the answer is an HTML fragment, and the script applies it by morphing the DOM.

## Live pages and hot reload

Both are streams of events over Server-Sent Events.

**Live pages** follow two sources: a view model's `PropertyChanged`, and the data keys invalidated in the app. An invalidation runs again only the loaders that read those keys.

A live page's stream and the installed app's `/_live` stream send a heartbeat after 15 quiet seconds (`Aioros:LiveHeartbeat`), so a proxy's idle timeout never cuts them. This follows SignalR's keep-alive.

The installed app's `/_live` stream names the keys its views read, and the app refetches what an invalidation reaches over `/_data`. The server may gather invalidations over a short window (`Aioros:LiveWindow`, up to one second), as Ably conflates a channel's messages. When the stream also names its page and views, a view whose new answer fits `Aioros:LiveDataBytes` (4 KiB by default) gets it in a `data` event, run once under the page's access rules with the stream's user, and the app takes it instead of refetching, as TanStack Query takes `setQueryData` from a socket ([SSR-466](acceptance/ssr.md#ssr-466-the-installed-apps-stream-merges-the-invalidations-of-the-servers-window), [SSR-468](acceptance/ssr.md#ssr-468-a-data-event-carries-a-small-views-results)). Its client is the named client `Aioros.Data` from `IHttpClientFactory`, so one handler covers `/_data`, `/_live` and the server functions.

**Hot reload** watches the project's XAML. A saved file drops the affected plans, and the open pages composed from it (its page or one of its layouts) refresh in place; a file no page is composed from, such as `App.axaml` or a style, refreshes every open page, as Vite's HMR updates only the modules whose import graph contains the changed file ([SSR-456](acceptance/ssr.md#ssr-456-only-the-open-pages-composed-from-the-changed-source-refetch)). After a XAML reload a page is answered by the engine first and its plan is verified afterwards with models loaded in a scope of its own, one verification at a time per page, as Vite serves a module after transpiling it and leaves type checking to another process ([SSR-459](acceptance/ssr.md#ssr-459-a-reloaded-page-is-answered-before-its-plan-is-verified)). Once a reload happened, the engine keeps the realized window of each page it answers (per route, theme and design render) and answers the next request in it with the request's models; when only the page's own XAML changed since, it compares the old and new text, swaps only the smallest element holding every change (the control a template or a property element belongs to, never the root) and leaves the layouts, their modals and the rest of the page realized and laid out; when nothing outside that element changed while it was swapped and the models bound (a text, a size, a field's numbering; a new list holding equal items, and the containers made again from it, are not a change), only the element is written and its body takes the old one's place in the last answer, the sheet rebuilt from the logged order of the rules, as React's reconciliation keeps an element whose type and position did not change and Blazor's render tree diff applies only the frames that changed. A layout, a style, `App.axaml`, a page with views, a named element or a binding that reads one renders the whole page again, as React Fast Refresh remounts what it cannot update in place, and every answer is the same as a full render of the new text. At most `Aioros:KeptPages` pages are kept (4 by default), the one answered longest ago closed first ([ENGINE-451](acceptance/engine.md#engine-451-an-edit-inside-a-page-swaps-only-the-element-it-changed)). A reload is laid out before it replaces the last valid text, and its failure names its line and column; a save read while an editor is still writing it reports nothing. A refresh after a reload keeps the open popovers and the checks and selections the person changed. C# edits go through .NET Hot Reload. If an edit cannot be applied, `aioros dev` restarts the app and the page refreshes when it is back. Build errors appear in an overlay on the page, or, when a design tool set `window.aiorosDesign` before the page's scripts ran, go to the tool as `aioros:failure` events instead.

Inside the process, components talk through an event bus built on `System.Threading.Channels`. There are no locks.

**The native renderer** is the desktop app run headless for a design tool (`aioros mcp --native`, or `AIOROS_DESKTOP_HEADLESS=1` with `AIOROS_RENDERER_TOKEN`). It opens no window of its own: the tool connects to a loopback port with its token and sends one JSON command per line, each view it opens getting its own window, navigator, theme and scenario. A view draws into one reused bitmap and writes its pixels to a ring file of its own, in a folder only its user reads (`XDG_RUNTIME_DIR`, memory-backed on Linux): a header and two buffers written alternately, each buffer's sequence odd while it is written and even once whole, so a reader detects a torn copy by reading the sequence before and after, as the Linux kernel's seqcount does. Frames never cross the channel, which carries only their announcements. A view is awake after an open, a push or an input, until five frames in a row change nothing while no animation runs, as a capture settles; an unchanged frame is not written, and writing or reading a frame allocates nothing ([RENDERER-06](acceptance/renderer.md#renderer-06-writing-and-reading-allocate-nothing), [RENDERER-08](acceptance/renderer.md#renderer-08-a-view-writes-frames-only-while-it-is-awake)). An open, a push, a navigation or an input answers once the view settles, or after six frames while it keeps changing, as an endless animation does: the wake goes on, but the tool does not wait for its limit ([RENDERER-20](acceptance/renderer.md#renderer-20-opening-and-pushing-answer-on-a-page-that-never-settles)). A push releases the page it replaced, and the tool starts the renderer with the workstation collector: a web project selects the server collector, whose heaps follow the machine's processors, and a window for one person needs one ([RENDERER-21](acceptance/renderer.md#renderer-21-the-tools-renderer-uses-the-workstation-collector), [RENDERER-22](acceptance/renderer.md#renderer-22-a-pushed-page-releases-the-page-it-replaced)). On Cosmo's `trace` page with its spinners, this took an open from 17.9 s to 1.5 s and a push from about 30 s to 0.55 s, and a renderer's resident memory from 571 MB to 352 MB on a 28-processor machine. A pushed source is shown in every view as a saved one is, without the fault overlay: its error goes back to the tool with its line and column and the views keep the last text that parsed. A page's `Page.scenarios.json` gives design data per scenario and slot, read through the loader's generated reader instead of running the loader, so a view opened under `default` never asks the page's services for it, as Storybook's `args` and Xcode Previews' sample data stand in for a live source. When a tool disconnects, its views close and their rings are deleted. Several tools may share one renderer, each owning the views it opened: the renderer stays up while any admitted tool is connected and exits when the last one leaves, as an X server started with `-terminate` exits when its last client disconnects, or when a tool sends `shutdown`, as the Language Server Protocol's `shutdown` request ends a server. The check for the last tool runs on the UI thread that admits tools, so one admitted while the last one is closing keeps it up ([RENDERER-25](acceptance/renderer.md#renderer-25-a-tool-that-disconnects-during-an-open-leaves-the-others-served) to [RENDERER-28](acceptance/renderer.md#renderer-28-a-tool-admitted-while-the-last-one-closes-keeps-the-renderer-up)). A view opens on the same design data source the web target takes in `X-Aioros-Design` (`source=real|mock:<scenario>|fake:<Type>`, through `DesignSources`, refused with its codes), so a tool compares both targets on the same data ([RENDERER-23](acceptance/renderer.md#renderer-23-a-view-opens-on-the-design-data-source-the-web-target-takes), [RENDERER-24](acceptance/renderer.md#renderer-24-an-unknown-design-data-source-is-refused-with-the-web-targets-codes)).

## The desktop

On the desktop there is no HTML. The target hosts the same XAML in a native Avalonia window and runs the same view models and loaders.

A service registered as a server function is called in process on the web. In an installed app the same interface is implemented by a generated HTTP client, and the database stays on the server. An installed app signs in through the system browser with PKCE.

## Layout

Aioros is one repository and one solution. Each concern is its own project, and the projects it may reference are fixed by its role.

| Project | Role |
| --- | --- |
| `src/Aioros.Abstractions` | Public contracts: composition, events, navigation, the UI tree |
| `src/Aioros.Routing` | Route templates, matching and route tables, with no UI and no host |
| `src/Aioros.Runtime` | Event bus, composition, render plans and their UTF-8 writer |
| `src/Aioros.Generators` | Source generators for accessors, routes and server functions, and the analyzers |
| `src/Aioros.CodeFixes` | The IDE's fixes for those diagnostics |
| `src/Adapters/Aioros.Avalonia` | The only engine project that references Avalonia: compiles pages to plans and binds posts |
| `src/Adapters/Aioros.ReactiveUI` | Optional support for ReactiveUI view models |
| `src/Targets/Aioros.Targets.Ssr` | The ASP.NET Core host and the browser's script |
| `src/Targets/Aioros.Targets.Desktop` | The native host |
| `src/Features/Aioros.Features.*` | Capabilities a target adds, such as `Live` and `HotReload` |
| `src/Aioros.Markup` | The `a:Web` hints, which reference only Avalonia so libraries can use them |
| `src/Platform/Aioros.Platform` | Settings that make any Avalonia app work well where it runs |
| `src/Aioros.Cli` | The `aioros` command |
| `src/Aioros.Mcp` | The MCP tools agents build the interface with, served by `aioros mcp` and hostable by any tool |
| `src/Aioros.DevTools` | A small DevTools protocol client tools show an app's pages in a headless Chromium with: contexts, frames, captures and input |
| `src/Aioros.Testing` | Checks an app's or a library's tests can call |
| `src/Aioros` | The package an app installs |
| `src/Aioros.SignIn` | An extension an app adds next to `Aioros`: the installed app's sign-in, the only project that references OpenIddict |

A new project is assigned a role in `tests/Aioros.ArchitectureTests/Workspaces/ProjectMaps.cs`, or the architecture tests fail.

Inside a project, folders and namespaces name what the code does, never a technical layer.

## Rules

`tests/Aioros.ArchitectureTests` reads every project with Roslyn and enforces the structure:

- Every project has a role, and references only what its role allows.
- Avalonia appears only in the adapter, the native target, the platform profile and the markup package.
- ASP.NET Core appears only in web targets and tools.
- Every class is `sealed` or `static`.
- There are no locks and no reflection on the request path.
- There are no comments, except XML documentation on the public API.
- No type is longer than 600 lines.
- Every shipped project targets every supported runtime: it takes `net10.0;net11.0` from `src/Directory.Build.props` and declares no framework itself, and a generator targets `netstandard2.0` only.
- Every acceptance criterion has exactly one test.

Each rule runs against the framework, a compliant fixture and a fixture that breaks it on purpose, so a rule cannot pass by finding nothing. The compiler adds banned APIs for anything that blocks a thread, the threading analyzers, and the trim and Native AOT analyzers on the production path, all as errors.

## Decisions

The choices that shape the system, and the reasons for them.

**HTML from the server, not WebAssembly.** Running Avalonia in the browser through WebAssembly was measured at 4.95 MB and 6.6 seconds to interactive on 4G for the first visit, with no accessible nodes and the page freezing during heavy work. HTML from the server avoids all of that and works with search engines and screen readers. What needs more than a server can drive runs in the native app.

**Compile the page, do not re-render it.** Rendering XAML per request would be far too slow, and building a parallel set of web components would mean maintaining every control twice. Tracing the real render gives the speed of a compiled template and the fidelity of the real framework. See [Traced Render Compilation](trc.md).

**Real controls where the web has them.** A `TextBox` is an `<input>`, a `ComboBox` is a `<select>`, an `Expander` is a `<details>`. The browser then provides focus, accessibility and form behavior for free. Only what the web lacks is drawn.

**Server-driven interactivity.** Commands run on the server and answers apply in place, the model of Phoenix LiveView, over plain HTTP. There is one small generic script, written once, and an app ships no JavaScript of its own. Pages keep working without it, as plain forms and links.

**Loaders outside the view model.** Data loading follows Remix and React Router. It keeps view models plain, lets the loaders of a page and its layouts run in parallel, and works the same on the desktop.

**File-based routes.** Routes follow the Next.js App Router, so a route needs no registration and a developer coming from the web already knows them.

**Stateless by default.** A request carries what it needs, so a server can restart or scale out without losing visitors. The exception is explicit: a live page holds a connection.

**A page names the state it keeps, in its XAML.** `a:Web.Keep="IsSheetOpen, Filter, Paging.Page"` on a page's or a layout's element lists members of its `x:DataType`. The generator resolves them at build time and emits code that reads and writes each one as text, so an unknown member, one that cannot be set or one of a type the web cannot keep is a build error at the attribute (`AIOROS041`–`AIOROS043`), and no reflection runs on the request path. The web writes the kept members whose values differ from the loaders' in one hidden `_k` field, sealed with Data Protection's time-limited protector under a purpose naming the request's path, its visitor (the signed-in user's name identifier, or the anonymous `aioros-visitor` id live prompts use) and the page's kept members, for `KeptStateLifetime` (8 hours by default), as Web Forms bound view state to its user with `ViewStateUserKey`. A post restores them after its loaders built its view model and before its fields and its command; one with a `_k` the server did not seal for that path and visitor, an expired one, one with a value that does not parse or that the model's setter throws for, and any `_k` on a host without a seal, is stale and sent back to the page. An answer leaves out, with a warning, a member over 1,024 items or one that would take `_k` past 64 KiB, so it never writes a state the next post refuses. Kept values are UI state only: a sealed value is one the server wrote, but possibly an old one, restored over the loaders' values and through the member's setter and `On…Changed` hooks before the command, so a command, and a setter that loads by a kept id, checks it against the current user and data as it checks a posted field, and a flag or value that grants anything is never kept. The view model stays plain C#, with no attribute and no base class, and the native targets, which keep the view model in memory, ignore the list. Livewire keeps a component's public properties the same way, in a checksummed snapshot it still treats as untrusted input, and Blazor names what it persists with `[PersistentState]` and protects it with Data Protection; ASP.NET Web Forms' view state was the warning about size and forgery, and its MAC became mandatory ("Farewell, EnableViewStateMac"). Before this, apps (and the agents writing them) serialized such state by hand into a string bound to an attached property of their own named in `a:Web.State`; that is now `AIOROS040`, for any binding of the named property on the element or in a style's setters, whatever its kind or mode, and a command that sets state its page shows without keeping it is `AIOROS044`. Keeping everything by default and keeping state on the server were weighed and set aside in the [design audit](audits/2026-12-12-ui-state-across-posts.md).

**Streaming, never locks.** Each piece of state has one owner, and readers get immutable snapshots. This keeps the request path free of contention and rules out a class of deadlocks.

**Specialize at build time.** Source generators resolve routes, accessors and server functions, so production needs no reflection and can run under Native AOT.

**Widen the plan before making the engine cheaper.** A post the plan cannot answer costs the engine a median of about 129 ms on the Gallery against about 2 ms on the plan, so the share of posts that leave the plan weighs more than the engine's speed: with 83.7% of a 711-post crawl on the plan, those medians give a mean post of about 23 ms, and 95% on the plan with an engine post of about 78 ms would give about 6 ms (estimates); the crawl of these changes measured 98.6% on the plan and a mean post of about 13 ms. An internal research report of 2026-12-11 (not public) ranked the work by measured or estimated effect, risk and fit with these rules, and the order holds: first, record why each answer left the plan (the `aioros.reason` tag and `AIOROS_OFFPLAN_LOG`), since no fix can be checked in production without it; then remove the exits that are the analysis being more careful than its own code justifies (navigation and server-function interfaces Aioros implements, the models-use-Avalonia gate, content constant in the XAML, unbound local selections, menu commands); then make the engine's own post cheaper (field lookup in the tree, a page mounted ahead, prompts kept live); and last, answer from fragments traced from a page, the riskiest, measured and not built. The precedents: the plan is a residual program and the engine its deoptimization, as Truffle's partial evaluation falls back to the interpreter when a speculation fails; a page is a template written once with holes filled per request, as Dioxus's `StringCache` renders SSR and Next.js's partial prerendering leaves holes for what cannot be prerendered (and reports at build time what blocks a route, as Aioros's warm-up names why a page left the plan); and state that must outlive a request lives in a service scope created with it, as Blazor's `CircuitFactory` opens one per circuit. Live sessions per visitor on ordinary pages were measured and dropped: they cost an order of magnitude more memory per page than in those frameworks and do not raise the ceiling of the engine's one thread. Measured history: [benchmarks](benchmarks.md#version-history).

**The app's converters wait for the engine, which starts with the host when they are needed.** An app's converter is its own code and may create an Avalonia object (a brush), and the first such object a request's thread creates takes Avalonia's dispatcher for it, after which the engine cannot start (AdvancedToDoList answered 500). A host whose engine starts on demand holds the converters until the engine has started, a converter slot missing to the engine before (ENGINE-483), and when its plans file runs any converter it begins the engine's start in the background as it starts (ENGINE-487), so the first visitor of such a page no longer pays the engine's cold start (about 650 ms); an app whose plans run none still never loads Avalonia. Once started, the engine renders the first such page without route parameters in the background (ENGINE-488), the plans file marking each page whose plan runs a converter, so the app's first post off the plan does not pay the first render of a page in Avalonia either (677 to 194 ms on AdvancedToDoList); the render runs as background work, behind requests, and its failure is only logged.

**A thin layer over Avalonia.** An ordinary MVVM app should port mostly unchanged, and Aioros appears in the XAML and in the composition rather than in view models. Avalonia is today's engine, kept behind one adapter, so the framework is not tied to it.

**Agents edit through the running app.** `aioros mcp` serves agents tools over stdio with the official MCP C# SDK: a push shows a source's text in the running app in memory (`/_aioros/design/xaml`) and answers its errors and a frame, and only a commit writes the file, over the text the draft started from. Next.js's dev server answers its MCP tools from the running app the same way; the bridge to a coordinating hub relays stdio to Streamable HTTP as mcp-proxy does; on a hub that lists `session_alive` it declares a 30-second keep-alive and repeats it on its `TimeProvider`, as an MQTT 5.0 client declares and repeats its keep-alive (§3.1.2.10), and a request the hub refuses with `401` is sent once more with a session opened again under the same name, as the C# SDK's clients restart a session the server no longer knows. The design endpoints answer only the tool that started the app, from loopback with its development token, and a tool that feeds the sources itself turns the file watchers off (`Aioros:WatchSources=false`).

**Tools see the browser through their own DevTools client.** `Aioros.DevTools` drives a headless Chromium over its pipe (`--remote-debugging-pipe`, as Playwright and Puppeteer launch it) with about twenty protocol commands, so no browser driver is a dependency: a browser context per view, so no two share cookies or storage (`Target.createBrowserContext`); a JPEG screencast whose frames are acknowledged after the consumer took them, as Playwright's `CRPage._onScreencastFrame` does, at a rate set by the view's state (every frame, every sixth, or stopped) with one frame in flight; PNG captures; and input. A frame is read from the socket into reused buffers without allocating, and the pending commands of a session fail with `target-gone` when it detaches, as Puppeteer's `CdpCDPSession.onClosed` does. A target's endpoint lets another process attach to it: the tool serves it on the loopback address with a random token (`ws://127.0.0.1:<port>/devtools/page/<id>?token=<token>`) and relays that process's commands to the target's session, refusing those that reach past it (`Target.*`, `Browser.*`, local files, navigations other than `http`, `https` or `about:blank`), so the browser itself has no port another process could find. `aioros mcp` answers a push's web frame from it when a Chromium is found, and from the engine's capture otherwise. A page's layout tree comes from `DOMSnapshot.captureSnapshot`, one call that returns every node with its layout box, rather than a script walking the DOM as Playwright's trace snapshotter does. Neither Playwright nor Puppeteer reads DOMSnapshot, so the reading follows the protocol's definition: the node table joined to the layout table by node index, elements only.

**A design request marks where each element comes from.** A request with the design header in development (`X-Aioros-Design`) is answered by the engine's design render (`IPageEngine.DesignAsync`), never a kept plan or the page cache, and its answer is never kept. In it, the outermost element of each control with a position in the app's XAML carries `data-aioros-src="<file>(<line>,<column>)"`, as Astro's compiler adds `data-astro-source-file` and `data-astro-source-loc` in development only. Plans are untouched, so every other answer stays byte for byte what it was. The mark rides the plan recorder: the control's mark waits for the first element opened while the control is written, so every writer gets it without change.

**A page can bind a contract before its view model exists.** An interface marked `[ViewContract]` as a page's `x:DataType` is resolved at build time to the app's one hand-written implementation, which becomes the page's model; none, or several, is a warning (`AIOROS035`, `AIOROS036`) rather than a silent choice. In design builds (`AiorosDesign`, true in Debug and false in Release) the generator also writes a mock of the contract into `Aioros.Generated.Design`, read from the page's `Page.scenarios.json` by the same reflection-free readers the loaders' data use, lists the contract's `[DesignData]` fakes, and lets a page with no implementation run on its `default` scenario's mock. Fakes live in `*.Design.cs` files, which a build without `AiorosDesign` leaves out of `Compile`, and the generator refuses a fake anywhere else (`AIOROS039`): Avalonia's `Design.*` and WPF's `d:` keep design data out of the running app through markup but still compile the classes they name, so a file rule, as .NET MAUI's single project uses for `*.Android.cs` and `Platforms/**`, is what keeps a fake's type out of a Release assembly. A Release build names no mock and no fake, and `*.scenarios.json` is never content. A design request chooses its data with `source=real|mock:<scenario>|fake:<Type>`. The precedents are Avalonia's `Design.DataContext` and WPF's `d:DesignInstance` (design-time data that never ships, beside the type the XAML binds to), Storybook's args (named data per story) and MSW's handlers (real or mocked data per request, with no change to the app's code).

**Names from the tree, not from the order of writing.** A field's id is a hash of its control's path in its region, which the plan carries in its id nodes. Numbering fields as a render wrote them made every control hidden or shown move the names after it, so a post from the page the browser showed could bind into another control ([#43](https://github.com/singularengine/aioros/issues/43), [#83](https://github.com/singularengine/aioros/issues/83), [#84](https://github.com/singularengine/aioros/issues/84), [#152](https://github.com/singularengine/aioros/issues/152)), patched case by case by renaming posted fields by position. Blazor numbers its render tree from the source and not from execution for the same reason, and React's `useId` derives an id from the component's path in the tree. The fields of a bound list's items keep their numbers and carry their item's key; two controls of one region whose paths hash alike leave the second numbered, never sharing a name.

**A post off the plan looks its names up in the tree before it writes the page.** The engine used to write the whole page, HTML and CSS, only to learn which control each posted name belongs to: a median 19.9 ms of a 53.1 ms engine post on the Gallery, 85% of it Avalonia opening and tracing controls. It now walks the realized page and hashes only the controls a post can name, as a router resolves only the path it is asked for (`matchit`), and falls back to the write whenever the walk cannot answer exactly: a name no shown control holds alone, a list item's, a view's or a slot's name, a list that does not realize its items, or a field the post leaves out whose control a missing value would change, such as a checked box. The test suite checks every lookup against the page's write (`FieldLookup.Verifying`), so a disagreement fails a test instead of binding into the wrong control.

**A route may keep a page mounted ahead of its posts off the plan.** `Aioros:Premount` keeps pages mounted, styled and laid out with no models (`PerPage`, `Pages:{route}`, at most `Most` in all and none added over `HeapMiB` of managed heap), and a post takes one and gives it its models through the data context, as a connection pool hands out a connection opened ahead and resets it before reuse (ADO.NET's `Max Pool Size`). A page serves one post and is mounted again after the answer, as background work started outside the post's flow (no `HttpContext`, user or `PostScope` flows into it, and it mounts in the invariant culture, ENGINE-506), so nothing a visitor did or was reaches the next. Avalonia keeps the templates it expanded when the data context changes, which removes the mount and settle of a post (7.5 ms of 40.7 on the Gallery), at about 6.7 MiB of heap per kept page. It is off by default because what a page does once when attached or loaded ran before the post without its models: a host that reads its data context or registers itself when attached, as a dialog host registers its identifier, sees the page mounted ahead instead, and 13 of the 781 engine tests (prompts and notices hosted that way) fail with every page mounted ahead. Taking the page out of its window while it waits, so that this code runs again with the models, applied the templates again and broke `TableView`, so a route opts in when its page does nothing on attach that depends on its models.

**A prompt left open may keep its page live for its next step.** With `Aioros:LivePrompts`, a post that presses a button or answers a prompt loads its models in a service scope of its own (`PostScope`); when its command opens a prompt and waits, the engine keeps the page realized with that scope, writes a `_live` name of 128 random bits beside the prompt's `_prompt`, and the next post that names it with the same steps runs only its own step there instead of replaying every step on a page mounted again (ENGINE-145). The scope is disposed when the engine lets the page go (at most 64 pages, three minutes idle on its `TimeProvider`), or handed to the post that closed the prompt, whose answer is written from those models, as Blazor's circuit owns the scope its `CircuitFactory` opened. Only the visitor who opened the prompt reaches its page: the post's scope names the signed-in user, or a random browser id in an `HttpOnly`, `SameSite=Strict` cookie, as Blazor Server keeps a circuit behind the connection that opened it, so a `_live` that leaks from an answer is no capability (ENGINE-501, SSR-494). Any post the engine cannot take that way is replayed, so a missing page costs time, never an answer, and no visitor has to come back to the same server. On the test prompt a 40-step dialog took 1641 ms on the engine replayed and 66 ms live (median step 40.7 against 1.5 ms, warm), and each live page held 1.27 MiB of managed heap there. It is off by default because the post's own scope is not the request's: a scoped service a middleware filled for the request (a tenant or current-user holder a query filter reads) is empty in it, which an authorization check written to pass on an empty holder turns into a way in; `SsrOptions.FillPostScope` copies such services from the request, and the host warns at startup while the option is on without it (SSR-495).

**A post off the plan is not answered from fragments traced from its page.** The plan already writes a page from a template with holes wherever the analysis proves its shape; the posts that leave it are those whose answers change shape: on the Gallery none of the 12 `/controls/items` answers keeps its page's shape and 5 of the 20 `/controls/navigation` answers do not, so a fragment found by mounting the page twice with marker values could answer at most half of them, would save only the answer write, and could not be trusted without the write that checks it ([benchmarks](benchmarks.md#engine-posts)).

**A control from a referenced library is pushed like the app's own.** A tool names it by its path from the app's folder (`../Library/Panel.axaml`), and the feed accepts it when that path lies in the folder of a project the app references, read from the `ProjectReference` items of the app's project file and theirs, transitively, as `dotnet watch` maps a changed file to the project that compiles it through the project graph. Any other path outside the app stays `outside-project`, and only a file whose root declares an `x:Class` deriving from `Control` is live, so a dictionary or a style of the library stays `not-live-yet`. The pushed text is parsed with the runtime loader, `LocalAssembly` set to the library's assembly so its `using:` namespaces and `x:Class` resolve there, and validated by populating a fresh instance and laying it out, so a failure reports its line and column in the control's own text. A compiled `InitializeComponent` never reads an override, so the engine re-populates each instance of that type, with the instance itself as the root, after a page is composed and whenever one is attached later: it is what HotAvalonia does to the live instances of a changed control, and what React Fast Refresh and Vite do for a component imported from a workspace package. Every page is then read again, on the web through `XamlReloaded` and in the native renderer by reloading every open view, the edited text staying in memory as every draft does until `xaml_commit` writes it to the library's file.
**A referenced project's view models are read from their sources.** The generator lists the commands that run on any thread (`AnywhereCommands`) by reading their code, and a type of another assembly that references Avalonia used to be judged as a whole, so every command of a view model kept in a project of its own, as most MVVM apps and the ones agents write keep them, went to the engine: a two-project app with CommunityToolkit `[RelayCommand]` methods over `[ObservableProperty]` partial properties answered 4% of a 124-post crawl on the plan, about 47 ms a post, against 100% and under 2 ms with the same code in one project. The build now passes the C# sources of the app's referenced projects to the generator (`Aioros.targets` repeats `ResolveProjectReferences`' call with the same global properties for `GenerateGlobalUsings` and `SourceFilesProjectOutputGroup`, as `dotnet watch` reads a project's files through the project graph), and the generator reads them in one semantic model with the app's (`Compilation.RemoveReferences` and `AddSyntaxTrees`), so those commands are proven as the app's own. What it cannot read faithfully stays judged as a whole: a project whose sources do not reach it (a package, `AiorosReferencedSources` set to `false`), and one whose sources do not bind there (a type not found, a name two namespaces declare). The setter a command assigns is read too, with the `On<Name>Changing` and `On<Name>Changed` methods CommunityToolkit's setter calls, which the generator cannot see generated.
**Two runtimes, one SDK.** The packages target .NET 11, the current release, and .NET 10, the long-term support release, so an app can stay on the supported runtime its operators prefer. The repository builds with the .NET 11 SDK (`global.json`) and installs the .NET 10 runtime next to it (`aioros.runtimes`, checked against security releases with the SDK). The language stays at C# 14, the version the .NET 10 SDK compiles, so the framework's code and the code its generators write in an app read the same on both. The .NET packages the libraries depend on follow the runtime of each build (`Directory.Packages.props`): 11.x for `net11.0`, 10.x for `net10.0`, so an app on .NET 10 keeps the `Microsoft.Extensions` versions of its own shared framework, and Entity Framework Core and `Microsoft.AspNetCore.TestHost` 11, which carry only `net11.0`, never reach a .NET 10 build. CI runs in the .NET 10 SDK image on Ubuntu 24.04 (`sdk:10.0-noble`) and installs the .NET 11 SDK into it: on the .NET 11 image's Ubuntu 26.04, FreeType loads the system HarfBuzz, whose symbols take the place of those of Avalonia's bundled HarfBuzzSharp, and the first text Avalonia shapes aborts the process (`free(): invalid pointer` in `hb_font_create`). The precedent is ASP.NET Core's own libraries and the `Microsoft.Extensions` packages, which target the current and the earlier supported runtime from one SDK, and the .NET templates' `--framework` choice.

**A clear guarantee.** What is guaranteed on the web is the base controls under the Fluent theme, Aioros.Cosmo and Aioros.Pictor, each checked by a test that walks every value an input can take. Third-party themes and libraries work on a best-effort basis, and the build reports what it cannot prove.

## Security

Aioros runs on ASP.NET Core and uses its authentication, authorization and Data Protection. On top of that, it adds the following:

- **Cross-site posts are refused** through `Sec-Fetch-Site` and `Origin`, the approach of Go's `CrossOriginProtection`.
- **Every document has a Content Security Policy** outside development. Scripts come from the app's origin only.
- **Links are limited to safe schemes.** A bound address can be relative, `http`, `https`, `mailto` or `tel`.
- **Values are escaped** by every slot of a plan.
- **Posted state is sealed**, and a posted button must be one the page wrote.
- **The headless browser has no DevTools port.** `Aioros.DevTools` drives Chromium over its pipe, with a fresh profile it deletes, so no other process of the user can drive it or read local files through it; another process reaches a target only through the tool's own loopback endpoint, with its token, confined to that target. The development token travels only in the design header of the app's own requests.
- **Design endpoints answer only their tool.** `/_aioros/design/*`, the capture and the `X-Aioros-Design` header (theme, culture) are honoured only in development, from the loopback address, with the development token the tool started the app with. So is `X-Aioros-Design-User` (`aioros mcp --user --roles`), the signed-in user a tool checks, captures and loads a guarded page as (page requests included, before the app authenticates them, and the native renderer's views through their `open` command): it stands for the developer at their own machine, as Next.js draft mode does, and never reaches a request from anywhere else. When the repository's hub refuses an agent's session, `aioros mcp` serves only that refusal: an agent never edits outside the hub that coordinates the others.
- **Private answers are not cached.** A page is cached only when every loader declares it public and it has no access rules.

To report a vulnerability, see the [security policy](../SECURITY.md).
