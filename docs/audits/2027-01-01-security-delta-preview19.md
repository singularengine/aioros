# Security audit, delta before 0.1.0-preview.19 (2027-01-01)

Scope: everything merged since `v0.1.0-preview.18`, `main` at `204a557c` (#295 to #345), request-facing surfaces first. The full audit of 2026-10-28 is the baseline; the open items of [the warm-ups delta item](2027-01-01-instant-warm-ups-delta-item.md) are answered here.

Method:
- The `src/` diffs of #333, #336, #338, #340, #343 and #345 were read end to end with the files they touch: `WarmUpGate.cs`, `InstantAnswers.cs`, `PostVisitors.cs`, `PageHandler.cs` (post path), `LiveConnection.cs`, `LiveStates.cs`, `DataVersions.cs`, `LiveStamps.cs`, `PageAnswerWriter.cs`, `PlanCache.cs`, `Warmup.cs`, `ThemeSwitch.cs`, `VisitorFormFactors.cs`, `PageCultures.cs`, `LiveDeltas.cs`, `LiveData.cs`, `LiveKeys.cs`, `RemoteLiveKeys.cs`, `RemoteLoaderResults.cs`, `PageDataEndpoints.cs`, `PageReadiness.cs`, `DeferredPageEngine.cs`, and the script's stream reopening in `app/index.js`.
- The writer changes (#339, #341, #342, #344 and the control batches) were searched for every place a value reaches HTML, CSS or an attribute: every new `Raw` value node and its formatter, every interpolated literal of the adapter's writers, the new slot formatters (`image-width`, `image-height`, `image`, `clip-path`, `inlines`, the geometry and gradient ones), the image slot's `--iw`/`--ih`, the data grid's tracks and group headers.
- Each finding was confirmed by a test that fails on `main`'s behavior and passes with the fix, and each fix was broken on purpose to watch its test fail.

**Verdict: GO** once this change merges. One Medium finding (M1) and four Low ones (L1, L2, L3, L4) are fixed here, L3 with a change to the installed app's protocol (listed as breaking); the rest is Info.

## Findings

| Id | Area | Severity | Finding | Status |
| --- | --- | --- | --- | --- |
| M1 | `/_live` text deltas (#340, #345) | Medium | Every stream kept up to 256 KiB per view as a delta base, and `_at=` of any value made it load and keep every view at once: memory grows by views × 256 KiB per stream a client opens | fixed (SSR-1011) |
| L1 | Warm-up gate (#333) | Low | Made-up visitor cookies fill the gate's 4,096 places in a second and refuse every other visitor's warm-ups | fixed (SSR-1010) |
| L2 | `/_live` catch-up (#345) | Low | A clock the client chooses tells it whether, and when, any key it names was invalidated since the process started | fixed (SSR-1012) |
| L4 | View-only proof (#333) | Low | A partial member another source generator implements was taken as empty, so a command calling it was proven view-only and ran on a hover | fixed (GENERATOR-741) |
| L3 | `/_live` keys (since preview.2) | Low | Any client may watch any key and learn when it is invalidated from then on | fixed (SSR-1013, SSR-1014, SSR-1015, DESKTOP-175, DESKTOP-176) |
| I1 | Warm-up gate | Info | The per-visitor bound is not an abuse bound: the visitor cookie is not a seal | documented |
| I2 | Warm-ups on a live connection | Info | A cancelled warm-up still waits for its read on the visitor's own connection queue | checked |
| I3 | Readiness check (#343) | Info | `aioros-pages` names the engine's start error in its description and exception | checked |
| I4 | Epoch and clock (#336, #340) | Info | The epoch tells a client when the process restarted and which instance answered; the clock, how many invalidations happened | checked |
| I5 | Plan compiles (#338) | Info | Compiles and their waits are keyed by route template, theme key and culture, all bounded | checked |
| I6 | Writers | Info | No new place writes a view-model string unencoded | checked |
| I7 | Client delta parsing (#340) | Info | JSON Pointers, offsets and tags from the server are bounds-checked | checked |
| I8 | Dependencies | Info | `eng/check-dependencies.py`: no advisory, SDK and runtime current | checked |
| I9 | View-only proof (#333) | Info | What else the proof could miss | checked |
| I10 | Warm-up requests (#333) | Info | Cross-site posts, forged buttons, another visitor's connection, loaders on a hover | checked |

### M1: every live stream kept its views' answers, without a bound across streams

Area: `LiveData` (#340), `LiveKeys` (#345). Severity: Medium.

Finding: to send only the text appended to a view, a stream keeps the last answer of each view it names (`LiveData._read`), up to `LiveDeltas.MaxHeldBytes` (256 KiB) each, for as long as it is open (`LiveData.cs`, `Event`). Nothing bounded the total: each stream a client opened could hold views × 256 KiB of the server's memory, parsed and cloned as a `JsonElement`. Before #345 a base was kept only once an invalidation reached the view; since #345 a stream that names any `_at=` value the server cannot read (`_at=x`) is sent every watched key at once (`LiveKeys.cs:105`), so its views load and are kept as the stream opens.

Exploit: an anonymous client finds a public live page whose view answers are large (a feed, a chat, a board), and opens `/_live?keys=k&page=/board&view=…&_at=x` with the page's contract header, over and over, on HTTP/2 up to 100 streams per connection. Each open runs the view's loader once, as `/_data` does, but each keeps its answer, about 256 KiB for a large view, until the client closes it: a thousand streams hold a quarter of a GiB per view, and the host runs out of memory long before Kestrel's connection limits, which are unset by default.

Fix: one budget for every stream's bases (`HeldAnswers`, `Aioros:LiveHeldBytes`, `SsrOptions.LiveHeldBytes`, 32 MiB by default), taken and given back with `Interlocked` in one step, so a base replaced by the next answer never counts twice, and given back when the stream ends (`LiveData.Dispose`, run by the stream's `using`). A stream the budget leaves out keeps no base and sends its views' answers whole, as before #340, or keys only past `Aioros:LiveDataBytes`. Precedent: ASP.NET Core's output cache bounds what it keeps with `SizeLimit`, and SignalR bounds each connection's buffers. Criterion SSR-1011; breaking the budget's comparison makes its test fail on the second stream's `data` event.

### L1: made-up visitor cookies keep everyone's warm-ups out

Area: `WarmUpGate` (#333). Severity: Low.

Finding: the gate keys a warm-up by the signed-in user, else the `aioros-visitor` cookie, else the address (`InstantAnswers.cs:128`, `PostVisitors.cs:37`). The cookie is any 32 lowercase hex digits the browser sends, not a seal. When the gate keeps 4,096 visitors it drops only those whose second passed and that run nothing (`WarmUpGate.cs:33` before this change), so every other new visitor is refused while 4,096 made-up visitors are within their second, even when none of them runs anything.

Exploit: a client posts one warm-up with a new cookie value 4,096 times a second, each answered at once (a `204`, or the patch). Every real visitor the gate does not already keep is answered `429` for every hover and press, so no warm-up runs for them and every tap waits for its round trip. The click still posts and is answered, so nothing is lost but the instant feedback.

Fix: when the gate is full and no kept visitor's second has passed, it drops the idle visitor that started first; a visitor the gate keeps is never dropped to make room for itself, so its own count is never reset that way (`WarmUpGate.Room`). Only 4,096 warm-ups running at once still refuse a new visitor, as SSR-989 states. Criterion SSR-1010; with the old eviction the newcomer is refused.

### L2: a chosen clock told when any key was invalidated

Area: `/_live` `_at=` catch-up (#345), `DataVersions.Current(string, …)` (#336). Severity: Low.

Finding: `/_live` watched the keys its `keys=` named, whatever they were (until the fix of L3), and since #345 sends at once those invalidated after the clock of `_at`, when its epoch is the process's. The epoch is public (the `open` event's data), and the clock was any number the client wrote. `DataVersions` remembers for each invalidated key the clock it was last invalidated at, up to 4,096 keys.

Exploit: a client that wants to know whether another tenant's issue 1234 changed opens `/_live?keys=issue:1234&_at={epoch}.0`; a `keys` event says it was invalidated since the process started. Halving the clock over a dozen requests gives the clock of its last change, which, set against the clock the client reads at known times (`X-Aioros-Live-At` on its own pages), dates it. The keys are the app's (`[Invalidates("issue:{changes.Id}")]` in the Lumen sample), so they name records and users.

Fix: a stamp carries a seal of its epoch and clock, `{epoch}.{clock}.{seal}`, 64 bits of HMAC-SHA-256 under 32 random bytes each `DataVersions` draws (`DataVersions.Stamp`, `Current(string, …)`, compared in fixed time). A stamp whose seal is not the process's is read as one the server cannot read, so the stream catches up with every watched key and the answer says nothing about any of them. A client can only replay stamps the server gave it, which tells it no more than a stream it had opened at that moment would have told it (L3). The installed app reads the epoch and clock of the sealed stamp (`RemoteLoaderResults.Stamp`), and no released app reads the stamp: both #340 and #345 came after preview.18. Precedent: ASP.NET Core's antiforgery tokens and Data Protection refuse a value they did not issue. Criterion SSR-1012; without the seal check the forged earlier clock gets `sales` alone.

### L4: code another generator writes was taken as empty

Area: the view-only proof (`ViewCode.Method`, `ViewSymbols.Accessor`, #333). Severity: Low.

Finding: a source generator sees the app's code but never what other generators add. The proof followed every call into the app's code and, for a partial method without a body it could see, answered that it changes nothing (`ViewCode.cs:76-78`, `return original.IsPartialDefinition`); a partial property accessor without a body was taken as an auto property's. That is right for a C# 3 partial method nobody implements, whose calls the compiler drops, and for CommunityToolkit's `[ObservableProperty]`, whose setter the proof models (its hooks, its type's handlers). It is wrong for every other partial member, whose body another generator writes: `[LibraryImport]` (a native call), `[LoggerMessage]` (a log write), or the app's own generator (a settings property that writes a file, a generated client).

Exploit: a model has `[RelayCommand] void Archive() { Save(); Tab = 2; }` where `Save` is `private partial void Save()` implemented by the app's persistence generator. The proof listed `ArchiveCommand` as view-only, so the script warms it on pointerdown and on a 65 ms hover, and the server runs `Save` on a copy of the models for every hover, a write the visitor never clicked, up to 8 times a second per visitor cookie (I1). No data leaks; the harm is an effect run without the click, the one thing the proof exists to rule out.

Fix: a partial method without a visible body is view-only only when C# allows it to have none (no access modifier, `void`, no `out` parameter, not virtual, override or extern); a partial property without a visible implementation only when it carries `[ObservableProperty]` (`ViewSymbols.Unimplemented`, `ViewSymbols.Accessor`). Anything else fails closed: the command is not listed, is never warmed, and its click posts as before. Criterion GENERATOR-741; with the old rule its test lists all three commands.

### L3 (predates preview.2): any client may watch any key

Area: `LiveKeys.MapLiveKeys`, `PageDataJson`, `RemoteLiveKeys`, `RemoteLoaderResults`. Severity: Low.

Finding: `/_live` is mapped without an access rule and watched the up to 256 keys a client named. A stream that names a page and views runs their loaders under the page's access rules (the 2026-12-10 audit), but the `keys` events were sent for any key, so a client learned, from the moment it connected, when any key it could guess was invalidated: that another tenant's `issue:1234` changed, or that a user's `activity:{id}` moved. No data was sent, only the timing of changes of names it guessed. L2 was the retrospective half of this; this half has been there since `/_live` was added in the initial public preview.

Exploit: a client opens `/_live?keys=issue:1234,issue:1235,…` for records it cannot read and gets a `keys` event each time one of them changes.

Fix: the server seals each key its loaders read for the request's user. A live page's `/_data` answer (the whole page, a view alone, and the `data` events of the stream) gives each `keys` array a `seals` array in the same order: 64 bits of HMAC-SHA-256 of the key and the user (the signed-in user's name identifier or name, one value for every visitor who is not signed in, who may read the same data) under the key each `DataVersions` draws at random (`DataVersions.Seal`, `KeySeals`). The installed app keeps the seal each answer gives (`RemoteLoaderResults`, at most 4,096) and names each key with its seal as the stream opens (`/_live?keys=…&seals=…`). `/_live` watches only the keys whose seal it opens, compared in fixed time, ignores the others, reads a view again only for keys it watches (`LiveData.For`), and answers `409` when it names none. The seals need no state on the server and die with the process: after a restart, the reopened stream is answered `409`, the app reports everything invalidated, reads its data again, and opens the stream with the new seals once an answer gave them, after the usual backoff, so it never stays without live updates (DESKTOP-176, with a server that restarts at the same address). A user who signs out or in gets `409` the same way, since the seals name the user. `ILiveKeys.WatchAsync(keys)` from the server watches only keys the app's data answers sealed. An app and a server of different versions do not interoperate on `/_live` (an older app is answered `409`, an older server sends no seals); the change is listed as breaking. Precedent: Phoenix Channels authorize a topic in `join/3` and SignalR groups are joined only by the server; ASP.NET Core's antiforgery and Data Protection refuse a value they did not issue. Criteria SSR-1013, SSR-1014, SSR-1015, DESKTOP-175, DESKTOP-176; each fails with its guard broken on purpose: no seals written, every named key watched, views read for unwatched keys (the view's answer is sent), no `409`, the reopen not waiting for new seals, and a `409` ending the watch (the page stays without its updates).

### I1: the warm-up gate bounds a visitor's hovers, not abuse

The cookie being unsigned, a client gets a fresh bound per cookie, up to 4,096 at once. That is not a new exposure: a warm-up runs what the click's post runs (the page's loaders, one view-only command, two dynamics writes), and posts have no framework rate limit either. The architecture now says so and points hosts at ASP.NET Core's rate limiting, as for posts. The address fallback applies only without a cookie. The framework applies the forwarded headers of proxies on the loopback address (SSR-171), so behind such a proxy the address is the visitor's; behind a proxy on another address that the app does not name in `ForwardedHeadersOptions.KnownProxies`, anonymous visitors without a cookie share one bound of 8 a second, which costs them the instant feedback and nothing else.

### I2: a cancelled warm-up on a live connection

`LiveConnection.ReadAsync` queues a read on the visitor's own connection (the connection is looked up by `X-Aioros-Live` and checked against the visitor, `LiveStates.cs:53`) and awaits it without the lease's token, so a warm-up a newer one cancelled still waits until the connection's queue reaches its read, which only copies the models. Reads are bounded by the gate's 8 a second per visitor, while the posts the same visitor may queue on that connection are not bounded at all, so this adds nothing.

### I3: the readiness check's text

`PageReadiness` describes a failed start as "The page engine failed to start: " and the exception's message, with the exception. ASP.NET Core's default health response writer (`HealthCheckResponseWriters.WriteMinimalPlainText`) writes only the overall status, so `MapHealthChecks("/health")` answers `Unhealthy` and nothing else; the samples use it. Only an app that maps a detailed writer (`AspNetCore.HealthChecks.UI.Client`'s `UIResponseWriter`, a custom JSON writer) shows the message, and that writer already shows every check's exception, so it is the app's choice to keep such an endpoint private. No other path of the delta writes an exception's text into a response: the restore failure of `SnapshotRestore` and the plan failures go to `PageHandler.Stale`'s and `PlanMisses`' logs, and the answer is a `409`/`303` without them.

### I4: what the epoch and the clock tell

The epoch (8 random bytes) is in every live page's meta, every `/_live` `open` event and every delta: it tells a client which process answered and that the process restarted, as a server header or a sticky-session cookie does. The clock, in the meta and `X-Aioros-Live-At` (the latter only after the page's access rules), counts the process's invalidations since it started, a measure of write activity that the meta has shown since the live stamps (SSR-602). Neither is a secret; the stamp's seal (L2) is what stops a client from using them to ask about keys.

### I5: compiles a visitor can start

`PlanCache.Compiles` keys one in-flight compile by route template, theme key and culture key, and removes it in a `finally`. The theme key is one of six (`ThemeSwitch.Rendered`: light and dark, each again for a phone and a TV when the app uses `OnFormFactor`), derived from a cookie and two headers but never taken from them; the culture is the one request localization or the view models chose, among the app's. `Warmup.Announce` notes the app's route templates once, at startup. A visitor can start at most the compiles the warm-up would have run, a cancelled request's compile is taken over by the next waiter, and `_unplanned` and `_warmed` are bounded the same way.

### I6: writers

Every value a plan writes goes through `HtmlOutput.WriteText`, which escapes `&<>"`, except the `Raw` value nodes. The new `Raw` ones write `BoundInlines` (each run's text through `CssValues.Encode`, tags and classes learned at compile time), a data grid's reset mark (a count) and the Fluent calendar's parts (dates and the compile's markup). The image slot's `--iw` and `--ih` are numbers (`MediaWriters.Width`/`Height`, `CssValues.Num`), the data grid's tracks and column widths are numbers or fixed keywords, the group header writes its key through `CssValues.Encode` and `ChoiceNode.WriteHeader`'s `WriteText`, and the clip paths, gradients and shapes are serialized from Avalonia's geometry and brushes, never from a string. Remote images still write their address as an escaped `src` value, as before.

### I7: the installed app's delta parsing

`LiveDeltas.Apply` reads the server's edits: a pointer that does not start with `/`, names a missing member, an index with a sign or past the array, an offset below 0 or past the string is refused, and the held answer is dropped so the app refetches `/_data`. The answer it makes is kept only when its SHA-256 tag is the one the delta names. The server is the app's own over the app's `HttpClient`, so this guards against a bug, not an attacker.

### I8: dependency advisories

`python3 -I eng/check-dependencies.py` after a restore of the solution, as CI's advisories job runs it: "SDK 11.0.101, runtime 10.0.16 carry the latest security release of their .NET channel; no package has a known advisory". The delta adds no package.

### I9: the rest of the view-only proof

Beside L4, the delta item asked what else the proof could miss. `dynamic` in every form, `await`, `lock`, event assignment and raising, function pointers and `&` are refused outright (`ViewCode.Refused`); reflection, `Activator`, `Type.InvokeMember` and every library member outside `ViewLibrary`'s closed list are refused as library calls; interfaces are refused as calls and as setters; a call deeper than 24 frames is refused. An indexer of the app's own collection is an app method and is followed. A static constructor can run the first time a command reads a static member, once per process and not per hover, and static writes are refused. A finalizer runs on the collector's thread for objects the copy dropped, whatever the command, as it would for the post. `[ModuleInitializer]` runs at load, never on a command's path. An interceptor replaces a library call the proof already refuses. Nothing else was found that is assumed rather than read.

### I10: what a warm-up request can do

A warm-up is a post: `PageHandler.AnswerPostAsync` checks cross-origin protection, the form content type, the upload limit, antiforgery and the sealed state before it looks at `X-Aioros-Instant`, and the page's access rules are the endpoint's (`RequireAuthorization`), so a cross-site page can neither make a visitor's browser run one nor read its answer, which is `no-store`. A `_btn` naming a button whose command is not in `ViewCommands` answers `204` (`AheadPresses.RunAsync`'s filter), a page without view commands, one whose models use Avalonia or one without a kept plan answers `204`, and an `X-Aioros-Plan` other than the kept plan's fingerprint answers `204`. `X-Aioros-Live` naming another visitor's connection is not found (`LiveStates.Of` compares the visitor), so the copy takes the post's sealed `_k` instead, which opens only for its visitor and path. A warm-up runs the page's loaders, which a GET of the page also runs on every load and reload, so a loader with an effect was already run without a click; the warm-up adds nothing of that kind that a GET does not.

## Verification

All of it ran on workers, in throwaway containers built from CI's image, which were removed at the end:
- The full suite (`dotnet test --solution Aioros.slnx`, no `CONFIGURATION` set) on the final tree, on worker-3: 2,806 tests, 2,805 passed, 1 skipped, none failed. Earlier runs on worker-2, before the GENERATOR-741 and L3 fixes, failed only on Chromium's "Unable to capture screenshot" on a loaded worker (LAYOUT-114, ENGINE-961, MEDIA-280), which passed when run again, and on SSR-1006, whose test counted the plan template's fetch that follows a navigation and now counts only page navigations.
- The new criteria SSR-1010 to SSR-1015, DESKTOP-175, DESKTOP-176 and GENERATOR-741 each fail with their guard broken on purpose, and pass with it in place.
- `bench/compat/run.sh gallery --check` (80 variants) and `controlcatalog --check` (32 variants) both exit 0.
- `eng/check-dependencies.py` is clean (I8).
- The lab (`eng/verify-remote.sh pr`, 151 apps): plans the same as `baseline-2027-01-01.txt` (462 of 485 pages in 151 of 151 apps), and demos OK for all 127 apps. No lab app declares a partial member that another generator implements, other than `[ObservableProperty]` properties (916), so L4 changes no lab command.
