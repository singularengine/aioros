# Design endpoints

What the app answers in development to the tool that started it (`aioros mcp`, or any tool holding the development token): showing a source's text without saving it, showing the file again, the routes, a page's plan checked, the pages the engine answers, and design requests that fix a theme and a culture and mark each element's place in the XAML. Every endpoint answers only a request from the loopback address with the token (`ToolRequests`), as `/_aioros/capture` and `/_aioros/dev/build` do.

15 criteria. Each has an identifier and exactly one test.

## Showing a source

### DESIGN-01: A pushed source is shown without saving it

- **Given** an app in development whose page `Pages/Page.axaml` is a live source, and the tool's token
- **When** the tool posts `{ "source": "Pages/Page.axaml", "xaml": … }` to `/_aioros/design/xaml`
- **Then**
  - it answers `{ "applied": true, "error": null, "restyled": false }`;
  - the engine shows the posted text (`XamlReloaded` is published for the source, so open pages refetch as after a save);
  - the file on disk is unchanged;
  - a text that changes the looks of other XAML (`App.axaml`, a style) answers `restyled: true`.

### DESIGN-02: A pushed source that fails keeps the last text and says where

- **Given** a live source already shown
- **When** the tool posts a text that does not parse, or one that parses but fails when laid out
- **Then** it answers `{ "applied": false, "error": { "message": …, "line": …, "column": … } }` with the position of the failure, publishes `XamlReloadFailed` with the same position, and the source keeps showing its last valid text.

### DESIGN-03: Only live sources are pushed, and only inside the project

- **Given** an app whose live sources are its pages, layouts, placed views, special pages and `App.axaml`
- **When** the tool posts a style file, a resource dictionary or a component that is not one of them, a source that leaves the project (`../x.axaml`, an absolute path), or a body without a source or text
- **Then** it answers `422` with `{ "code": "not-live-yet" }`, `{ "code": "outside-project" }` or `400` respectively, and nothing is shown.

*Precedent: Aioros's ENGINE-09 and ENGINE-16 make pages and the application live; includes and components never read the overrides, so a push to them would be silently lost.*

### DESIGN-04: Reverting shows the file's text on disk

- **Given** a live source showing a pushed text, and its file on disk
- **When** the tool posts `{ "source": … }` to `/_aioros/design/revert`
- **Then**
  - the engine shows the file's current text as an override, never the compiled resource of the last build, and answers as a push does;
  - a source whose file does not exist answers `404` with `{ "code": "unknown-source" }`;
  - a source that leaves the project answers `422` with `{ "code": "outside-project" }`.

*Precedent: `XamlSources.Load` falls back to the compiled `avares://` resource of the last build, which can be older than the file, so removing the override would show an older text than the disk.*

### DESIGN-05: The design endpoints answer only the tool that started the app

- **Given** an app in development with a development token
- **When** any design endpoint is called without the token, with another token, from an address that is not loopback, or on an app that has no token
- **Then** it answers `403` and does nothing.

## Describing the app

### DESIGN-06: Routes are listed with what serves each

- **Given** an app with a page under a layout, with a loader, a placed view, a role and native-only pages
- **When** the tool gets `/_aioros/design/routes`
- **Then** each route lists its `route`, `source`, `layouts`, `views`, `loader` (whether it has one), `platforms` (`web`, `desktop`), `live` and `access` (`policy`, `roles`).

### DESIGN-07: A route's plan is checked with its posts verified

- **Given** an app with a page whose plan is kept and one the engine answers
- **When** the tool posts `{ "route": "/…" }` to `/_aioros/design/check`
- **Then**
  - it answers the page's verdict as `aioros build` would compute it: `{ "reusable", "failure", "at", "warnings", "posts": { "verified", "diverging", "unverified", "localInputs" } }`;
  - a path that matches no page answers `404` with `{ "code": "unknown-route" }`;
  - a body with `{ "xaml": … }` instead answers only whether it parses: `{ "parses": false, "error": { "message", "line", "column" } }` or `{ "parses": true }`.

### DESIGN-08: The engine's pages and misses are listed

- **Given** an app with a page the engine answers and a request the engine answered because its plan missed
- **When** the tool gets `/_aioros/design/engine-pages`
- **Then** it lists each page the engine answers with its route, its reason and where in its XAML (`at`), each page whose posts diverge with the field and the difference, and each miss by route and answer with its count and last reason.

### DESIGN-31: A route checked again with its plan unchanged is answered without the engine

- **Given** a page whose plan the tool has checked, its posts verified through the engine
- **When** the tool checks the route again and nothing has dropped the page's plan
- **Then** it answers the same verdict (the same verified, diverging and proven fields) and the engine answers no post for it
- **When** a reload drops the page's plans (a pushed or saved XAML) and the tool checks the route again
- **Then** its posts are verified through the engine again.

*Precedent: TypeScript's and Roslyn's incremental checks, which keep a file's diagnostics until its inputs change; the plan's identity is the input here (issue #170).*

### DESIGN-32: A design check yields the engine to requests

- **Given** a design check whose posts the engine verifies
- **When** the tool checks a route
- **Then** every engine post of the check runs as background work, so a page's render or a pushed text queued meanwhile runs before the check's next post, as the startup warm-up's do (ENGINE-280).

*Precedent: React's scheduler, whose transitions yield to user input; the startup warm-up already runs as background work (issue #170).*

## Design requests

### DESIGN-09: A design request fixes the theme

- **Given** an app in development with a development token, and a `theme=light` cookie
- **When** a request carries `X-Aioros-Design: token=<token>; theme=dark` from loopback
- **Then** the page is answered in the dark theme, whatever the cookie or the system hint; the header is ignored without the right token, from another address, or on an app that has none, and the cookie's theme applies.

### DESIGN-10: A design request fixes the culture

- **Given** an app in development that localizes into `en` and `fr`, with a development token
- **When** a request carries `X-Aioros-Design: token=<token>; culture=fr` from loopback
- **Then** the page is answered in `fr`, whatever its `Accept-Language`; a culture the app does not support falls back as any request's would, and the header is ignored without the right token.

### DESIGN-20: A design request is answered by the engine's design render

- **Given** an app in development with a development token, whose page's plan is kept and whose page cache keeps the page
- **When** a request carries `X-Aioros-Design: token=<token>` from loopback
- **Then**
  - the page is answered by the engine's design render (`IPageEngine.DesignAsync`), never from the kept plan or the page cache, and the answer is not kept;
  - a request without the header, with a wrong token, or to an app outside development is answered from the kept plan, and the design render is never asked for.

### DESIGN-21: The design render marks each element's place in the XAML

- **Given** a page whose XAML holds a border with a text, a button, a text box and two lists of strings
- **When** the engine renders it for a design request
- **Then**
  - for each control that has its own position in the app's XAML, the first element opened while it is written, its outermost, carries `data-aioros-src="<file>(<line>,<column>)"`, that position as `SourcePosition` writes it (the format `CompiledPage.FailureAt` and `xaml_push`'s problems use), even when a part of its template opens it (a list's items presenter);
  - no other element carries that position, and the elements of controls without a position of their own (the items a list generates) carry none;
  - the page's plan and its answer outside a design session carry no `data-aioros-src`, and the design render with its `data-aioros-src` attributes removed is byte for byte the answer outside a design session.

## Sources fed by a tool

### DESIGN-11: The web app's source watcher is off when a tool feeds it

- **Given** an app in development started with `Aioros:WatchSources=false`
- **When** it starts
- **Then** no `XamlWatcher` runs, so a save on disk does not replace what the tool showed; without the setting, or with `true`, the watcher runs as before.

### DESIGN-12: The desktop app watches no files when a tool feeds it

- **Given** a desktop app in development whose hot reload is created without file watching
- **When** a source is saved on disk
- **Then** nothing is reloaded, while a C# edit still rebuilds the window's views; created with file watching, a save reloads as before.

### DESIGN-13: Guarded pages are checked and captured as a design user, and a refusal is never a parse failure

- **Given** a page whose loader refuses a request without a signed-in user, the way a guarded loader or server function does
- **When** the tool checks its route at `/_aioros/design/check` and captures it at `/_aioros/capture`, first without a user, then with `X-Aioros-Design-User: ada; admin, editor`
- **Then**
  - without a user, the check answers `{ "refused": { "code": "sign-in-required", "message" } }` and never `"parses": false`, and the capture answers `401` with `{ "code": "sign-in-required" }` instead of failing; a signed-in user the rules refuse gives `forbidden` and `403`;
  - with the header, the loader runs as a signed-in user named `ada` with the roles `admin` and `editor` (the request's user and `HttpContext.User`, which server functions called in process check), so the plan is checked and the page captured;
  - the header counts only on a request from the tool that started the app (DESIGN-05); anywhere else it is ignored.

*Precedent: Next.js draft mode, a bypass the dev tooling sets for one request; Storybook's mocked providers, which render a guarded screen with a chosen user; ASP.NET Core's test authentication handler in `WebApplicationFactory`.*

## The design user on page requests

### DESIGN-22: A design request signs its page request in as the design user

- **Given** a web app in development with a tool's development token, and a page guarded by `[Authorize(Roles = "editor")]`
- **When** the page is requested from the loopback address with `X-Aioros-Design: token=<token>` and `X-Aioros-Design-User: ada; editor`
- **Then** it is answered `200`, and its loader sees a signed-in user named `ada` in the role `editor`. The same design headers on the page's plan request and on its live and data requests count as well, since they go through the same middleware.

*Precedent: ASP.NET Core's test authentication handler, which `WebApplicationFactory` tests use to sign in a chosen user with no credentials; Next.js draft mode, which sets a bypass for the dev tooling's requests only.*

### DESIGN-23: A design request without a user, or with too few roles, is refused as for anyone

- **Given** the app and page of DESIGN-22
- **When** the page is requested with a valid design header but no `X-Aioros-Design-User`, then with `X-Aioros-Design-User: bob; reader`
- **Then** the first is challenged as a signed-out visitor (the sign-in redirect), and the second is forbidden (the access-denied redirect); neither loader runs.

### DESIGN-24: The design user counts only with the tool's token

- **Given** the app and page of DESIGN-22
- **When** the page is requested from the loopback address with `X-Aioros-Design-User: ada; editor` and either no design header or a design header with another token
- **Then** both are challenged as signed-out visitors.

### DESIGN-25: The design user counts only from the loopback address

- **Given** the app and page of DESIGN-22
- **When** the page is requested with the valid design header and `X-Aioros-Design-User: ada; editor` from `203.0.113.20`
- **Then** it is challenged as a signed-out visitor.

### DESIGN-26: The design user counts only in development

- **Given** the app and page of DESIGN-22 outside development, even with a development token configured
- **When** the page is requested from the loopback address with the valid design header and `X-Aioros-Design-User: ada; editor`
- **Then** it is challenged as a signed-out visitor.

### DESIGN-33: Tool requests are honoured only under a loopback host name

- **Given** the app in development with a development token, and a page with a design user's rules (DESIGN-22)
- **When** a design request with the valid token and a capture with it (whose check the design endpoints and the build post share) come from the loopback address with `Host: rebind.attacker.example`, then with `localhost`, `app.localhost`, `127.0.0.1` and `[::1]`
- **Then** the first two are answered as requests without the token (the design user ignored, the capture `403`), and the others are honoured; a page another site rebinds to the loopback address never reaches the tool's surfaces, whoever learned the token (finding L4 of the 2026-12-12 full security audit).

*Precedent: Vite after CVE-2025-24010 and webpack-dev-server's `allowedHosts`, which accept a development request only when its `Host` is `localhost`, a `.localhost` name or an IP address.*

## Controls from referenced projects

A `UserControl` with an `x:Class` that lives in a class library the app references is a source a tool pushes too. It is named as every source is, by its path relative to the app's project folder (`../Library/Panel.axaml`), and it is live when that path lies inside the folder of a project the app references, directly or through another reference.

*Precedent: React Fast Refresh and Vite's HMR update a component imported from a workspace package as one in the app, and `dotnet watch` maps a changed file to the project that compiles it through the project graph. HotAvalonia re-populates the live instances of a control whose XAML changed, through Avalonia's runtime loader, with the control itself as the root.*

### DESIGN-27: A pushed library control is shown wherever it is placed

- **Given** an app whose page places a library `UserControl` twice, whose other page places it once, and the control's file on disk
- **When** the tool posts `{ "source": "../Library/Panel.axaml", "xaml": … }` with a changed text
- **Then**
  - it answers `{ "applied": true }` and publishes `XamlReloaded` for that source;
  - both instances on the first page and the one on the other page render the pushed text, and a control created after the push takes it too;
  - the control keeps its code-behind: its named elements are the pushed ones;
  - the file on disk is unchanged.

### DESIGN-28: A pushed library control that fails says where and keeps its last text

- **Given** a library control already showing a pushed text
- **When** the tool posts a text that does not parse, or a well-formed one that fails when the control is populated with it (a property its element does not have)
- **Then** it answers `{ "applied": false, "error": { "message", "line", "column" } }` with the position in the control's text, publishes `XamlReloadFailed` with it, and the pages keep showing the last text that worked.

### DESIGN-29: Only controls of referenced projects are pushed

- **Given** the app of DESIGN-27
- **When** the tool posts a source in the folder of a project the app does not reference, or a file of a referenced project that declares no control class (a resource dictionary, a style)
- **Then** it answers `422` with `{ "code": "outside-project" }` or `{ "code": "not-live-yet" }`, and nothing is shown.

### DESIGN-30: Reverting a library control shows its file on disk

- **Given** a library control showing a pushed text, and its file on disk
- **When** the tool posts `{ "source": "../Library/Panel.axaml" }` to `/_aioros/design/revert`
- **Then** the pages show the file's current text and it answers as a push does.

### DESIGN-34: A canvas's shapes carry their place in a design render

*Precedent: every control's element carries its place (`DesignMarks`), which the canvas's single drawing skipped for the shapes it holds, so a tool could not find a line, path or polygon on a canvas.*

- **Given** a line on a canvas whose case is bound, and a polygon on a canvas at 390 px
- **When** the page is rendered for design and laid out in Chromium beside Avalonia's render
- **Then** each shape's element carries its place in the XAML and its box is the desktop's, within 2 px.

