# MCP server

`aioros mcp`, the MCP server agents use to build an Aioros app's interface (`src/Aioros.Cli`), and the single-agent tools in `Aioros.Mcp`, which other tools can host. It speaks MCP over stdio with the official C# SDK. On its own it serves the tools to one agent, keeping that agent's edits in memory until they are committed; when a coordinating server for the repository answers at `.aioros/hub.json`, it relays every message to it instead.

Every tool answers structured content; a refusal is a result with `isError: true` and `{ "error": { "code", "message", … } }`. A **source** is a path relative to the app's project folder, with forward slashes.

48 criteria. Each has an identifier and exactly one test.

## The server

### MCP-01: The tools are served over stdio

- **Given** `aioros mcp` started in an app's folder with no hub
- **When** an MCP client initializes and lists the tools
- **Then**
  - the server is named `aioros` with the tool's version, and its instructions tell the agent to push, look and commit;
  - the tools are `app_info`, `preview_start`, `preview_stop`, `preview_navigate`, `list_routes`, `list_engine_pages`, `check_xaml`, `render_route`, `catalog_controls`, `search_docs`, `scaffold`, `xaml_push`, `xaml_patch`, `xaml_get`, `xaml_commit` and `xaml_revert`;
  - the read-only tools carry `readOnlyHint`, and `scaffold` and `xaml_commit` carry `destructiveHint`;
  - nothing but MCP messages is written to standard output.

### MCP-02: The app is described

- **Given** an app folder whose project is `Shop/Shop.csproj`
- **When** the agent calls `app_info`
- **Then** it answers the project, its folder, the Aioros version, and each process (`web`, `desktop`) as `stopped`, or `running` with its address once started; a folder with no app answers `app-not-found`.

### MCP-03: The preview starts as `aioros dev` starts the app

- **Given** an app folder
- **When** the agent calls `preview_start`, then again, then `preview_stop`
- **Then**
  - the first call starts `dotnet watch` on the app's project in development with a free port, the development token and the tool's process id, and answers once the app listens, with its address;
  - the second call answers the same process without starting another;
  - the app's output goes to standard error, never to the MCP stream;
  - `preview_stop` stops it and answers `{ "stopped": ["web"] }`; a tool that needs the app after that starts it again.

### MCP-04: The tools that need the app start it

- **Given** an app folder whose preview is not started
- **When** the agent calls a tool that needs the running app (`xaml_push`, `render_route`, `list_routes`, …)
- **Then** the preview starts first, as `preview_start` starts it; when it cannot start (the build fails, the process exits), the tool answers `not-running` with the process's last output.

## Editing XAML

### MCP-05: A push is kept in memory and shown

- **Given** a running preview and a page source on disk
- **When** the agent calls `xaml_push { source, xaml }`
- **Then**
  - the app shows the text (`/_aioros/design/xaml`), and the file on disk is unchanged;
  - it answers `{ "source", "version": 1, "applied": true, "error": null, "restyled", "targets": { "web": { "shown": true, "tookMs" } } }`, and each next push of the source answers the next version;
  - with `frames` other than `none`, it captures the preview's path and answers the frame as an `image/png` block that the target's `imageIndex` names; when no browser is found the frame is the engine's capture and the target answers `"by": "engine"` ([MCP-40](#mcp-40-a-pushs-web-frame-is-the-browsers) for the browser's); `frames: "none"` answers no image.

### MCP-06: A push that fails keeps the last valid version

- **Given** a source whose version 1 was shown
- **When** the agent pushes a text that does not parse
- **Then** it answers `applied: false`, the error with its line and column, and `version: 1`, the version still shown; `xaml_get` then answers the failed text as the draft, `shownVersion: 1` and the error.

### MCP-07: A push is refused what the app cannot show

- **Given** a running preview
- **When** the agent pushes a style file or a component, a source outside the project, or a source that is not an `.axaml` file
- **Then** it answers `not-live-yet`, `outside-project` and `unknown-source` respectively, and keeps no draft.

### MCP-08: A patch replaces exact text in the draft

- **Given** a source with a draft, and one with none
- **When** the agent calls `xaml_patch { source, edits: [{ old, new }] }`
- **Then**
  - each edit replaces its `old` in the draft, or in the file's text when there is no draft, and the result is pushed as `xaml_push` pushes it, with `edits: [{ "applied": true }]`;
  - an `old` that occurs nowhere, or more than once, refuses the whole patch with `patch-mismatch`, naming the edit and how many times it occurs, and pushes nothing.

### MCP-09: A source's texts are read

- **Given** a source with a draft, and one without
- **When** the agent calls `xaml_get { source }`
- **Then** it answers `{ "file", "draft", "shownVersion", "error", "kind" }`, `draft` being null when there is none and `kind` one of `page`, `layout`, `view`, `app` or `other`; a source that does not exist answers `unknown-source`.

### MCP-10: A commit writes the draft only over the text it started from

- **Given** a source whose draft started from the file's text
- **When** the agent calls `xaml_commit { source }`
- **Then**
  - the file is written with the draft and it answers `{ "written": source, "version" }`, and the draft is gone;
  - when the file changed on disk since the draft started, it answers `disk-changed` with `{ "disk", "draftBase" }` and writes nothing;
  - a source with no draft answers `no-draft`, and a draft that failed to show answers `xaml-invalid`.

### MCP-11: A revert shows the file again

- **Given** a source with a draft
- **When** the agent calls `xaml_revert { source }`
- **Then** the draft is dropped, the app shows the file's current text on disk (`/_aioros/design/revert`), and it answers as a push does for that text; a source with no draft answers `no-draft`.

### MCP-48: A library control is pushed, committed and reverted through the tool

- **Given** a running preview of an app that references a class library with a `UserControl`
- **When** the agent calls `xaml_push`, then `xaml_commit`, with `{ "source": "../Library/Panel.axaml" }`, and later pushes and calls `xaml_revert`
- **Then**
  - the push is shown as DESIGN-27 shows it, and `xaml_get` names its kind `component`;
  - the commit writes the library's file and answers `{ "written", "version" }`;
  - the revert shows the file's text again;
  - a source in the folder of a project the app does not reference answers `outside-project`, as before.

## Looking at the app

### MCP-12: Routes and engine pages come from the running app

- **Given** a running preview
- **When** the agent calls `list_routes` and `list_engine_pages`
- **Then** they answer the app's `/_aioros/design/routes` and `/_aioros/design/engine-pages` as `{ "routes": […] }` and `{ "pages", "posts", "misses" }`.

### MCP-13: XAML is checked against the plan

- **Given** a running preview
- **When** the agent calls `check_xaml` with a `route`, with a `source` (its draft, or the file), or with a `xaml` text alone
- **Then** a route or a source answers the route's verdict (`/_aioros/design/check`), a source's route being the first route served by it; a text alone answers whether it parses with its error; a source that serves no route answers `unknown-route`.

### MCP-14: A route is rendered as a frame and its texts

- **Given** a running preview
- **When** the agent calls `render_route { path, width, height, theme, state }`
- **Then** it answers the engine's capture of the path as an `image/png` block, and the laid-out texts with their boxes; a path that matches no page answers `unknown-route`.

### MCP-15: The preview's path is where frames are taken

- **Given** a running preview
- **When** the agent calls `preview_navigate { path }` and then pushes
- **Then** it answers `{ "web": { "path" } }`, and the push's frame is the capture of that path; a path that matches no route answers `unknown-route` and the path is kept.


### MCP-40: A push's web frame is the browser's

- **Given** a running preview and a Chromium ([DEVTOOLS](devtools.md))
- **When** the agent calls `preview_navigate { path }` and then pushes twice with frames
- **Then**
  - each web frame is the browser's PNG capture of that path at the frame's size, loaded after the push, and the target answers `"by": "browser"`;
  - the page was requested with the design header (`X-Aioros-Design` with the development token and the theme), and `window.aiorosDesign` was set before its scripts, so no fault overlay is shown;
  - the browser is started once, by the first push, and is still the same process at the second.

## Guides

### MCP-16: Controls are found in the catalog

- **Given** the controls Aioros writes for the web, from `docs/controls.md` at the tool's version
- **When** the agent calls `catalog_controls { query, family }`
- **Then** it answers each matching control with its `type`, `family`, `web`, `status` and `criteria`, filtered by a case-insensitive query on the type and the web element and by family; no query answers every control.

### MCP-17: The documentation is searched

- **Given** Aioros's documentation at the tool's version
- **When** the agent calls `search_docs { query, limit }`
- **Then** it answers at most `limit` hits, the sections with the most of the query's words first and, among those, the ones holding the whole query, then a table row led by one of its words (a diagnostic's row for `AIOROS049`), then its words in their heading, then the most of its words for their length, each with its `doc`, `heading`, an `excerpt` and its `aioros://docs/…` address; a query that matches nothing answers no hits.

### MCP-18: Pages are scaffolded by convention

- **Given** an app folder
- **When** the agent calls `scaffold { kind, route, model, loader, desktop }`
- **Then**
  - a page is written at the route's folder under `Pages` (`/inbox/{id}` at `Pages/inbox/[id]/Page.axaml`), with `Page.Loader.cs` beside it when asked (its data record in the model's file when there is a model, since a client build leaves `Page.Loader.cs` out), and a layout, a not-found or an error page at `Layout.axaml`, `NotFound.axaml` or `Error.axaml`, and it answers what it wrote;
  - `desktop` makes the page desktop-only (`a:Page.Platforms="Desktop"`) and combines with `loader`: with both, the loader is `Page.Client.Loader.cs`, which runs on the user's machine; `desktop` alone writes no loader, and the tool's description of `desktop` and `loader` says so;
  - `dryRun` answers the files and writes none;
  - an existing file refuses with `exists` and writes nothing, and a route that leaves `Pages` refuses with `outside-project`.

## Agents together

### MCP-19: A hub that answers is bridged

- **Given** `.aioros/hub.json` naming a hub that answers, with its token
- **When** `aioros mcp --name billing` starts and an agent talks to it
- **Then**
  - it opens a session with the hub's token (`session_open { name }`);
  - it relays every message between stdio and the hub's Streamable HTTP endpoint with the session's token as a bearer, so the agent sees the hub's tools and answers;
  - when the agent's stream ends, it closes the session (`session_close`).

### MCP-20: A hub that does not answer is started, or the tools are served alone

- **Given** a `.aioros/hub.json` whose hub does not answer, or none
- **When** `aioros mcp` starts
- **Then** when `AIOROS_HUB` names a command that starts a hub, it runs that command in the folder and bridges once the hub's file names a hub that answers; without one, or when the started hub never answers before the command exits, it serves the tools itself.

### MCP-60: A started hub is told the app's project

- **Given** a folder whose app is `Shop/Shop.csproj`, found as the one project with `Pages` or chosen with `--project`, no hub answering, and `AIOROS_HUB` naming a command with arguments of its own (`sh hub.sh first`)
- **When** `aioros mcp` starts
- **Then**
  - it runs the command in the folder with its own arguments unchanged (`first`) and `AIOROS_PROJECT` set to the project's full path (`<folder>/Shop/Shop.csproj`), so the hub serves that app;
  - without a project found, `AIOROS_PROJECT` is unset in the command's environment, even when `aioros mcp`'s own environment has it.

### MCP-61: An ambiguous app is refused with its candidates

- **Given** a folder with two apps, `Admin/Admin.csproj` and `Shop/Shop.csproj`, none chosen with `--project`, and no hub answering
- **When** `aioros mcp` starts, with `AIOROS_HUB` naming a command or without it, and an agent lists and calls its tools
- **Then**
  - it does not start the hub and does not serve the tools alone;
  - its only tool is `app_ambiguous`, which answers an error with the code `app-ambiguous`, a message naming both projects and `--project`, and `candidates: ["Admin/Admin.csproj", "Shop/Shop.csproj"]`;
  - it writes the same message to standard error.

*Precedent: `dotnet run` and `dotnet watch`, which refuse a folder with several projects ("Specify which project file to use") and take `--project`.*

### MCP-62: --project chooses the app

- **Given** a folder with two apps, `Admin/Admin.csproj` and `Shop/Shop.csproj`
- **When** `aioros mcp --project Admin/Admin.csproj` resolves its app, and then `aioros mcp --project Missing/Missing.csproj`
- **Then**
  - the first works on `Admin/Admin.csproj`, as a path relative to the folder, with no candidates left;
  - the second refuses before serving anything, exiting with 1 and writing to standard error that `--project` names no project file, with the path it looked for.

### MCP-47: A hub file naming an address off the loopback is not bridged

- **Given** a `.aioros/hub.json` whose address is not a loopback address (`http://hub.example:4200`), and another whose address is `http://localhost:4200` but whose `mcp` path is an absolute address elsewhere (`http://hub.example/mcp`), each naming a hub that would answer
- **When** `aioros mcp` starts in the folder
- **Then** it sends nothing to either address, not even `session_open` with the file's token; it serves the tools itself, as when no hub answers (MCP-20); and it writes to standard error that the file names an address off the loopback, which it does not bridge. A file at `http://127.0.0.1:4200` is bridged as at `localhost`.

*Precedent: MCP 2025-11-25, Streamable HTTP's security warning, which has local servers bind to localhost only; VS Code's workspace trust, under which a cloned folder's settings cannot send its tools elsewhere.*

### MCP-23: Guarded pages are checked and rendered as the design user

- **Given** an app whose `/admin` page refuses a request without a signed-in user
- **When** `aioros mcp` runs without a design user, and then with `--user ada --roles admin,editor`, and the agent calls `check_xaml { route: "/admin" }` and `render_route { path: "/admin" }`
- **Then**
  - without a design user, both refuse with `sign-in-required` (or `forbidden`), the message naming `--user` and `--roles`; neither says the page does not parse;
  - with one, every request to the app's design endpoints and its capture carries `X-Aioros-Design-User: ada; admin, editor` (DESIGN-13), so the plan is checked and the frame rendered.

### MCP-22: A hub that refuses the session is reported, never bypassed

- **Given** `.aioros/hub.json` naming a hub that answers `session_open` with a refusal (`session-limit`, for example)
- **When** `aioros mcp --name fourth` starts and an agent lists and calls its tools
- **Then**
  - it does not serve the tools alone and does not start another hub;
  - its only tool is `hub_refused`, which answers the hub's refusal as an error with the hub's code, message and details;
  - it writes the hub's code and message to standard error.

### MCP-42: The bridge keeps its session alive on a hub that supports it

- **Given** `.aioros/hub.json` naming a hub that answers, and whose tools include `session_alive`
- **When** `aioros mcp` opens its session and bridges, and the bridge's clock moves on 30 seconds
- **Then** right after the session opens, before it relays the agent's first message, it calls `session_alive { every: 30 }` with the session's token, and once more each time 30 seconds pass on its clock (an injected `TimeProvider`), and not before; the agent's own messages are relayed as before.

*Precedent: MQTT 5.0's keep-alive, which the client declares and repeats, the broker closing a client silent for one and a half intervals (§3.1.2.10); MCP 2025-11-25's ping utility, which "implementations SHOULD periodically issue".*

### MCP-43: A hub without `session_alive` gets no keep-alive, and that is not an error

- **Given** a hub that answers and has no `session_alive` tool
- **When** `aioros mcp` bridges and its clock moves on 30 seconds
- **Then** it reads the hub's tools once, before it relays the agent's first message, finds no `session_alive`, and never calls it; it writes nothing to standard error about it, and the agent's messages are relayed as before.

### MCP-44: A session the hub no longer admits is opened again, once

- **Given** a bridged session, which the hub stops admitting (its `/mcp` answers `401` for the session's token, as it does for a session gone and taken over, `session-expired`)
- **When** the agent sends its next message, or the next keep-alive goes out
- **Then** the bridge opens a new session with the hub's token under the same name, sends the refused request again with the new session's token, and relays its answer; the keep-alive and every later message carry the new token, and the session closed at the end is the new one. A request still refused after that new session is answered with the hub's refusal, and no second session is opened for it.

### MCP-45: A session that cannot be opened again ends the bridge loudly

- **Given** a bridged session the hub stops admitting, and a hub that refuses the new session (`session-limit`, at its limit)
- **When** the bridge tries to open the session again
- **Then** it writes the hub's code and message to standard error, as MCP-22 does, and ends: the agent's stream is closed, and it never serves the tools alone or starts another hub.

### MCP-46: The bridge opens its session as the design user

- **Given** `aioros mcp --user ada --roles editor,billing` and a hub whose `session_open` accepts a design user
- **When** the bridge opens its session, and opens it again after the hub stops admitting it
- **Then** each `session_open` carries `user: "ada"` and `roles: ["editor", "billing"]` beside the name (`user: "designer"` with `--roles` alone, as MCP-41's design user); without `--user` or `--roles` it carries neither
- **Given** the same flags and a hub whose `session_open` has no such parameters
- **When** the bridge opens its session
- **Then** the hub ignores them: the session opens and the agent's messages are relayed as before.

*Precedent: MCP 2025-11-25 tools declare their arguments in an input schema, and JSON Schema allows properties it does not name unless `additionalProperties` is false, which the hub's tools do not set; LSP's `initialize` likewise carries optional client fields a server ignores when it does not know them.*

### MCP-49: A handshake the agent starts again after a probe is relayed with its own version

- **Given** a bridged session, and an agent that sends `server/discover` declaring protocol version `2026-07-28` in its request metadata, which the hub answers
- **When** the agent then starts the handshake again with `initialize` declaring `protocolVersion: "2025-11-25"`, as an agent does when its probe timed out before the answer came back, and then lists the tools
- **Then**
  - the `initialize` reaches the hub with `MCP-Protocol-Version: 2025-11-25`, the version in its own body, and the hub answers it: the agent gets the hub's `initialize` result, not an error;
  - every later request carries the version that `initialize` negotiated, and the tools are listed.

*Precedent: MCP 2025-11-25, basic/transports, "Protocol Version Header": the client sends the version negotiated at initialization "on all subsequent requests", so a header never contradicts the request it rides on, and the C# SDK's server refuses an `initialize` whose header differs from its `params.protocolVersion` with `400` (ModelContextProtocol.AspNetCore 2.4.1, `StreamableHttpHandler.ValidateProtocolVersionEnvelope`). The SDK's client gives up on its `server/discover` probe after `DiscoverProbeTimeout` and falls back to `initialize` (`McpClientImpl.ConnectAsync`), while its Streamable HTTP transport keeps the probe's version once the answer arrives and sends it on every later request without a version of its own (`StreamableHttpClientSessionTransport.SendHttpRequestAsync`, `_negotiatedProtocolVersion ??=`), so the bridge, which relays both on one transport, sets an `initialize`'s header from its body. mcp-proxy likewise relays each request with headers of its own, not with state learned from earlier answers.*

### MCP-50: A handshake whose version is not a protocol version is relayed without one

- **Given** a bridged session, and an agent that starts the handshake with `initialize` declaring `protocolVersion: "2025-11-25\r\nX-Injected: yes"`
- **When** the bridge relays it to the hub
- **Then** the request reaches the hub with no `MCP-Protocol-Version` taken from the body and no `X-Injected` header: the bridge sets the header only from a version of the form `YYYY-MM-DD`, through the header collection's validating `Add`, so no text the agent writes into a body can add a line to the hub's request; the hub then judges the handshake without the header.

*Precedent: MCP 2025-11-25, "Versioning": protocol versions are string identifiers in the format `YYYY-MM-DD`. RFC 9110 §5.5 forbids CR, LF and NUL in a field value; .NET's `HttpHeaders.TryAddWithoutValidation` keeps them and `SocketsHttpHandler` writes them as they are (checked on .NET 11.0.1), while `Add` refuses a value it cannot parse. The security delta audit of #194 for 0.1.0-preview.14 found the header set from the body as it was (CWE-113).*

### MCP-52: A hub's permission request is asked of an agent that can be asked, and the call sent again when allowed

- **Given** a bridged session, an agent whose `initialize` declares the `elicitation` capability, and a hub whose tool answers a call with a permission request: an error result whose structured content is `{ "error": { "code": "permission-required", "message": "Allow billing to take a screenshot on /inbox?", "request": "r-1", "capability": "screenshot", "session": "billing", "route": "/inbox" } }`
- **When** the agent calls that tool and answers the bridge's prompt with `once`, and then calls it again and answers `session`
- **Then**
  - the bridge sends the agent `elicitation/create` whose message is the hub's message followed, each on its own line after a blank line, by `Capability: screenshot`, `Session: billing` and `Route: /inbox`, written by the bridge from the request's fields so the person can check the hub's text against what is asked, and a schema of one required string, `decision`, whose `enum` is `once`, `session`, `deny`, titled `Allow once`, `Always this session` and `Deny` (`enumNames`);
  - it calls the hub's `permission_answer { request: "r-1", decision: "once" }` with the session's token, then sends the agent's call to the hub again, and the agent gets the hub's answer to it, never the permission request;
  - the second answer reaches the hub as `decision: "session"` the same way.

*Precedent: MCP 2025-06-18, client/elicitation: a server asks with `elicitation/create` only a client that declared the capability at initialization, with a flat schema of primitive properties, an enumeration titled through `enumNames`, and the client answers `accept` with its content, `decline` or `cancel`. The 2026-07-28 revision's multi round-trip requests carry the same exchange inside MCP, but a stateless hub cannot ask a client that negotiated an older version, so the hub answers a result the bridge asks for it.*

### MCP-53: A permission request the agent cannot or does not answer is relayed unchanged

- **Given** a bridged session and a hub whose tool answers the permission request of MCP-52
- **When** an agent without the `elicitation` capability calls the tool; an agent with it declines the prompt, cancels it, or answers `deny`; and an agent with it answers `once` to a hub that still answers the permission request after it was allowed
- **Then**
  - without the capability, the bridge sends no `elicitation/create`, calls no `permission_answer`, and the agent gets the permission request as the hub answered it;
  - a decline or a cancel calls no `permission_answer` and relays the permission request unchanged; `deny` calls `permission_answer { request: "r-1", decision: "deny" }`, does not send the call again, and relays the permission request unchanged;
  - a call still refused after it was allowed is relayed unchanged without a second prompt, so a hub can never make the bridge ask in a loop.

### MCP-54: The agent cannot answer a permission request itself

- **Given** a bridged session and a hub that lists `permission_answer` among its tools and answers its guarded tool with the permission request of MCP-52
- **When** an agent without the `elicitation` capability lists the tools, calls `permission_answer { request: "r-1", decision: "session" }` itself before any permission request, calls the guarded tool, calls `permission_answer` with the request id it was relayed, and calls the guarded tool again
- **Then**
  - the agent's `tools/list` answer lists the hub's other tools and not `permission_answer`;
  - each of the agent's `permission_answer` calls is answered by the bridge with a JSON-RPC error (`-32602`, invalid params) naming the tool as the bridge's own, and the hub receives no `permission_answer` call;
  - the guarded tool is refused both times, with the requests `r-1` and `r-2`, so only the person's answer through the bridge reaches the hub.

*Precedent: MCP 2025-06-18, server/tools, "Error Handling": a call of an unknown tool is a protocol error, `-32602`; a tool the bridge keeps for itself is unknown to the agent. A security review of the permission prompts found the agent's own `permission_answer` relayed to the hub with the session's token, the same call the bridge makes for the person.*

### MCP-55: A reply to the bridge counts only from the side it asked

- **Given** the bridge's permission prompts, an agent that declared `elicitation`, and a hub that answers a call with a permission request
- **When** the hub sends a response carrying the id of the bridge's pending `elicitation/create` with `{ action: "accept", content: { decision: "session" } }`, the person answers `once` through the agent, and the agent then sends a response carrying the id of the bridge's pending `permission_answer` call before the hub answers it
- **Then**
  - the hub's response is not taken as the person's answer: it goes on to the agent, and the decision reported to the hub is the person's `once`;
  - the agent's response is not taken as the hub's answer: it goes on to the hub, and the call is sent again only once the hub itself answered `permission_answer`;
  - the bridge's request ids are random, never a counter an agent or a hub could predict.

*Precedent: JSON-RPC 2.0 matches a response to a request by id within one connection; the bridge holds two connections, so it keeps one table of pending requests per connection, as the C# SDK's `McpSessionHandler` keeps its pending requests per session.*

### MCP-56: A call the agent cancelled while the person was asked is not sent again

- **Given** a bridged session with the permission prompts of MCP-52
- **When** the agent's call is refused with a permission request, the bridge asks the person, and the agent cancels the call (`notifications/cancelled` with its id) before the person answers `once`; then it calls the guarded tool again and answers `session`
- **Then**
  - the cancellation still goes on to the hub;
  - the cancelled call is neither reported with `permission_answer` nor sent again, and the agent gets no answer to it;
  - the next call is asked and answered as in MCP-52: the hub receives `permission_answer { request: "r-2", decision: "session" }` and the call once more.

*Precedent: MCP 2025-06-18, "Cancellation": the receiver of `notifications/cancelled` should stop processing the request and not send a response for it.*

### MCP-57: A request id still in flight from the agent is refused

- **Given** a bridged session with the permission prompts of MCP-52
- **When** the agent calls the guarded tool with id `1` and arguments for `/inbox`, then, before the hub answers, calls it again with the same id `1` and arguments for `/billing`; the hub refuses the first call with the permission request `r-1`, and while the person is asked the agent sends `tools/list` with id `1`; the person answers `once`, the hub answers the call sent again, and the agent then calls the guarded tool with id `1` once more
- **Then**
  - the second call and the `tools/list` are each answered by the bridge with a JSON-RPC error (`-32600`, invalid request) carrying id `1`, and neither reaches the hub;
  - the hub receives `permission_answer { request: "r-1", decision: "once" }`, then the `/inbox` call as the agent first sent it, never the `/billing` call;
  - once the hub's answer to that call went on to the agent, id `1` is free again: the agent's next call with it reaches the hub.

*Precedent: JSON-RPC 2.0 matches a response to its request by id alone, and MCP 2025-06-18, "Requests", says a request id must not have been used before by the requestor within the session; the C# SDK's `McpSessionHandler` keeps one pending request per id. A security review found the bridge keeping only the last of two in-flight calls with one id, so the person allowed the call to `/inbox` and the bridge sent the call to `/billing` again. A hub binds a grant to the request it answered, `request` and its route, never to the capability alone.*

### MCP-58: A tools/call notification from the agent is dropped

- **Given** a bridged session with the permission prompts of MCP-52
- **When** the agent sends `tools/call` as a notification, without an id, naming `permission_answer { request: "r-1", decision: "session" }` and, in another, the guarded tool
- **Then** neither notification reaches the hub, and the agent gets nothing back, since a notification has no reply.

*Precedent: MCP 2025-06-18, server/tools: `tools/call` is a request, its result the reply; JSON-RPC 2.0 forbids a reply to a notification, so a tool call sent as one cannot be answered and the bridge cannot ask the person about it.*

### MCP-59: Only the hub's reply to the agent's tool list is taken as that list

- **Given** a bridged session and a hub that lists `permission_answer` among its tools
- **When** the agent sends `tools/list` with id `7`, and before answering it the hub sends the agent a request (`ping`) with id `7`
- **Then**
  - the hub's `ping` goes on to the agent unchanged;
  - the hub's answer to `tools/list` that follows still reaches the agent without `permission_answer`.

*Precedent: JSON-RPC 2.0: a request and a response with the same id are different messages, each side numbers its own requests, and only a response or an error answers a request; the bridge's pending replies of MCP-55 count only responses and errors.*

### MCP-21: The agents' instructions are written into the app

- **Given** an app folder with or without an `AGENTS.md`
- **When** `aioros init-agents` runs, then again
- **Then** `AGENTS.md` holds, appended after what it held, one section on working with `aioros mcp` (push, look, commit; claim a file before editing it with other tools when a hub coordinates) and one on the web patterns (page state carried by the framework, what must not travel named in `a:Web.Forget`, `AIOROS044` for state it cannot carry, never by hand through `a:Web.State`; list items identified by `a:Web.ItemKey` or an `Id`; view models without Aioros attributes or base classes; shareable state in the URL; `INotifyDataErrorInfo`; `INavigator`; `search_docs` before inventing a pattern; the fix an `AIOROS` diagnostic's message gives), and one on client and server code, as ordered rules (contracts, client code and server code and where each goes; registrations in `Program.Server.cs`; asynchronous startup in a hosted service; the backend marked `Aioros="Server"`; `[Authorize]` or `[AllowAnonymous]` on every server function, never an `[AllowAnonymous]` over a nearer `[Authorize]` or beside it; an inherited `[Authorize]` or an attribute deriving from `AuthorizeAttribute` counting when its roles and policy are constants; access attributes only on a loader's class or its load method, a page model's class, or a function's implementation, class or interface; every loader a public endpoint; DTOs rather than entities; no `DbContext` in a view model; every file under `Server/`, C# or not, server code, the names matched in any case; client settings in `appsettings.Client.json` without secrets, a value that is not one allowed by its own `AiorosSecretScanAllow` item, by key, whole-value pattern or `Sha256`, never a private key; a client file the same as a server file allowed by its own `AiorosServerContentAllow` item; a client installer published without `PublishSingleFile`; `Page.Client.Loader.cs` only for desktop-only pages; every server function's implementation under `Server/` or in a `*.Server.cs` file; Entity Framework Core, the `Microsoft.Data.*` providers, Npgsql, MySqlConnector, Dapper, ASP.NET Core Identity and Data Protection used only from server code, unless the package is marked `Aioros="Client"` because the installed client really uses it; every app, a web-only one included, getting the boundary's diagnostics and `AIOROS046` as errors, and `<AiorosClient>false</AiorosClient>` only for the time of a migration, which `AIOROS062` reports; the registrations including the pipeline's branches and terminal middleware (`app.Map`, `MapWhen`, `Run`, a `Use` that never calls `next`) and a library's `Map...` method, with what the build cannot see; a function's interface registered only with server code; and a package that brings a server-only library, a direct `PackageReference` to Entity Framework Core included, marked `Aioros="Server"` when only the server uses it) followed by what to do for each diagnostic from `AIOROS045` to `AIOROS063`, and the second run changes nothing.

### MCP-51: An app's earlier agents' instructions gain the sections they lack

- **Given** an app whose `AGENTS.md` holds only the `aioros mcp` section, as `aioros init-agents` wrote it before the web patterns; another whose `AGENTS.md` holds the `aioros mcp` and web patterns sections, as it wrote them before the client and server code; and a third whose client and server code section is the one it wrote before the conventions became mandatory (its strict boundary rule for "an app that declares its client and server boundary"), followed by a section of the app's own
- **When** `aioros init-agents` runs in each
- **Then** the first gains the web patterns and the client and server code sections, the second gains the client and server code section, each appended after what the file held; the third's earlier client and server code section is replaced in place by the current one, and the app's own section after it is kept as it was; no section is written twice, and each run reports that the file changed.

### MCP-63: A server function is scaffolded into its places

- **Given** an app folder
- **When** the agent calls `scaffold { kind: "function", name: "Orders" }`
- **Then**
  - it writes the contract, `Models/IOrdersFunctions.cs`, an interface in the app's `Models` namespace; the implementation, `Server/OrdersFunctions.cs`, with `[Authorize]`, in the app's `Server` namespace; and the registration, `builder.AddServerFunction<IOrdersFunctions, OrdersFunctions>("orders");`, in `Server(WebApplicationBuilder builder)` of `Program.Server.cs`, which it creates when the app has none, and it answers what it wrote;
  - an app whose `Program.Server.cs` already has a block-bodied `Server(WebApplicationBuilder builder)` gets the registration as its first statement and the namespaces it needs, the rest of the file kept as it was;
  - one whose `Program.Server.cs` has no such method body refuses with `program-server`, naming the line to add, and writes nothing;
  - a name that is not a C# identifier refuses with `invalid-arguments`, an existing contract or implementation refuses with `exists`, and `dryRun` answers the files and writes none.

### MCP-30: A push answers the native target's frame

- **Given** an app whose native renderer runs beside its web preview
- **When** an agent pushes a page's source
- **Then** the renderer shows the pushed text, and the answer's `targets` carries `native` with `shown`, its time and the index of its frame, a PNG the renderer captured of the previewed path; a renderer that answers the text's error reports it under `native`; without a native renderer, `targets` has no `native`.

### MCP-41: The tool's previews look at the app as the design user

- **Given** `aioros mcp --user ada --roles editor`
- **When** its browser takes a web frame, and its native preview opens its view
- **Then** the browser's requests carry `X-Aioros-Design-User: ada; editor` beside the design header, and the renderer's `open` command carries the user `ada; editor`; without `--user`, neither carries a user.
