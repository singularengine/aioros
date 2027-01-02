# Server rendering

The SSR target (`src/Targets/Aioros.Targets.Ssr`): it turns a request into the page's models, asks the page engine for a plan once, and writes every later response from the cached plan. Tests run the handlers on an in-memory `HttpContext` with a fake engine.

368 criteria. Each has an identifier and exactly one test.

## Page handler

### SSR-01: Pages are written as complete documents

- **Given** a page
- **When** it is requested
- **Then** the response is `text/html; charset=utf-8` with the doctype, the page's title (from its loaders, SSR-47, or its page model as a fallback), the page's style sheet, the document colors, the body from the plan inside a form marked `novalidate` (the server validates: a browser bubble on an `email` input would otherwise block the post and the model's own errors; Django admin's forms and Conform's enhanced forms, Cosmo's need 22), and the navigation script's element (SSR-190).

### SSR-02: Reusable plans are compiled once

- **Given** a reusable compiled page
- **When** it is requested twice
- **Then** the engine compiles it once and the second response comes from the cached plan with the new model's values.

### SSR-03: Pages that are not reusable render every time

- **Given** a compiled page that is not reusable
- **When** it is requested twice
- **Then** the engine renders it both times, trying to compile its plan only the first time: the second request is rendered only to answer it, with the first failure as its reason, until the plans are cleared (a XAML reload), as a JIT stops recompiling a method whose optimized code keeps failing (V8's and HotSpot's deoptimization limits).

### SSR-04: Missing models answer not found

- **Given** a page model that reports not found after loading
- **When** the page is requested
- **Then** the status is 404.

### SSR-05: Route values and queries reach the loader

- **Given** route values and a query string
- **When** the page is requested
- **Then** the page model's `LoadAsync` receives both.

### SSR-06: Themes have their own plans

- **Given** the theme cookie set to `dark`
- **When** the page is requested
- **Then** the engine compiles it for the dark theme and that plan is cached apart from the light one.

### SSR-07: The theme switch toggles and goes back

- **Given** `/theme/toggle` requested from a page in the light theme
- **When** it is handled
- **Then** the theme cookie becomes `dark` and the response redirects to the referring page's path, or to `/` when the referrer is another site.

### SSR-08: Posts redirect conflict or render

- **Given** a form post
- **When** the engine applies it
- **Then** the fields reach the engine; the response redirects (303) when the page model sets `RedirectTo`, is 409 on a conflict, 400 on a bad request, and otherwise the rendered page.

### SSR-09: Reloads drop plans and notify the browser

- **Given** a cached plan
- **When** a XAML source of the page is reloaded
- **Then** the cache drops the plan and the development channel sends a `reload` event
- **When** a reload fails
- **Then** it sends an `error` event with the message.

### SSR-10: Live pages stream their changes

- **Given** a live page
- **When** its model raises `PropertyChanged`
- **Then** the live stream sends the body re-rendered with the new values as a server-sent event.

### SSR-11: Layout models come first

- **Given** a page with layouts
- **When** it is requested
- **Then** every layout's model and the page's model are created and loaded, and they reach the engine in layout order with the page's model last.

### SSR-12: Loaders redirect without rendering

- **Given** a page model that sets `RedirectTo` while loading
- **When** the page is requested
- **Then** the response redirects (302) there without rendering, as `redirect` does in Next.js.

### SSR-13: Changes in one UI job are sent once

- **Given** a live page whose model changes several times in one job of the UI thread
- **When** the stream renders
- **Then** it waits for that job to finish and sends one event with the final values.

### SSR-14: Pages are captured by path

- **Given** development mode, with the development token the tool gave the app (SSR-448)
- **When** `/_aioros/capture?path=/issues/7&theme=dark&width=800&height=600` is requested with that token
- **Then** the response is the engine's PNG of the page matching that path, with its route values loaded into its models, the theme and the size; a path that matches no page answers 404.

### SSR-448: A capture needs the development token

- **Given** the app in development with a development token (`Aioros:DevelopmentToken`, which `aioros dev` and the compatibility bench give it)
- **When** `/_aioros/capture` is requested from the loopback address with that token in `X-Aioros-Development-Token`
- **Then** the page is captured (SSR-14)
- **When** it is requested without the token, with another one, from another address, or the app has no token
- **Then** it is refused with `403`, no page is matched, no loader runs and nothing is captured, as the build's errors are refused (SSR-289): a capture runs the page's loaders without the page's access rules, so only the tool that started the app may ask for one (the security audit of 2026-12-09).

*Precedent: Vite's dev server refusing requests whose host it does not know (`server.allowedHosts`, after CVE-2025-24010); Next.js's `allowedDevOrigins`.*

### SSR-15: Forms carry antiforgery tokens when turned on

- **Given** an app that turns ASP.NET Core antiforgery tokens on (`AddAntiforgeryTokens`, off by default, SSR-99)
- **When** a page with form fields is rendered
- **Then** its form carries the request verification token, and a page without fields carries none
- **When** a post arrives without a valid token
- **Then** it is rejected with 400 before the engine sees it.

### SSR-16: Not found pages are rendered with 404

- **Given** a not-found page
- **When** a path matches no route or a page model reports not found
- **Then** the not-found page is rendered with its layouts and status 404; without one, then the response is an empty 404.

### SSR-17: Error pages are rendered with 500

- **Given** an error page
- **When** it is rendered for a failed request
- **Then** it has status 500 and shows the page, never the exception; without one, then the response is an empty 500.

### SSR-439: The error page answers only the app's own requests

- **Given** an app outside development that maps `/api/boom`, an endpoint of its own, and catches exceptions in a middleware of its own before `MapAioros`
- **When** `/api/boom` throws, and a middleware after `MapAioros` throws on `/sitemap.xml`, an endpoint of Aioros
- **Then** the app's own middleware answers `/api/boom`, never the Aioros error page, while `/sitemap.xml` is answered by the Aioros error page with 500: the error page wraps only requests whose endpoint is the framework's or that matched none, so a host's API keeps its own conventions (ProblemDetails, its own `UseExceptionHandler`).

*Precedent: ASP.NET Core's `UseWhen` to branch the pipeline for part of an app, and Razor Pages and Blazor, which leave the exception handler to the host.*

### SSR-440: A host may keep its own fallback

- **Given** an app that maps its own `MapFallback` (an SPA's) and calls `MapAioros(notFound: false)`
- **When** a path that matches no endpoint is requested
- **Then** the app's fallback answers it, never the not-found page and never an ambiguous match
- **Given** `MapAioros()` without the option
- **Then** such a path is still answered by the not-found page with 404 (SSR-16).

*Precedent: Blazor's and Razor Pages' `MapFallbackToPage` and `MapFallbackToFile`, which the host adds only when it wants them.*

### SSR-533: The app's images are served under their fingerprint

*Precedent: Next.js serves a static import from `/_next/static/media/{name}.{hash}.{ext}` with `Cache-Control: public, max-age=31536000, immutable`, and Blazor's `MapStaticAssets` serves each fingerprinted file with an `ETag` and an immutable cache; an address names one content for good, so a fingerprint the app no longer has is not found rather than answered with another file.*

- **Given** an app whose assembly holds an image among its Avalonia resources (`Assets/halves.png`) and a text file
- **When** the image is requested at `/_aioros/images/{fingerprint}/{assembly}/{path}` with the first eight bytes of its SHA-256 in hexadecimal as the fingerprint, then again with that fingerprint in `If-None-Match`, then with another fingerprint, then the text file and an assembly that does not exist under the same form
- **Then** the first is 200 with the file's bytes, `image/png`, `Cache-Control: public, max-age=31536000, immutable` and the fingerprint as its `ETag`; the second is 304; the others are 404.

### SSR-536: An image's address answers HEAD

*Precedent: ASP.NET Core's static file middleware and `MapStaticAssets` answer `HEAD` with the headers of `GET` and no body (RFC 9110, 9.3.2), as caches and link checkers ask for them.*

- **Given** an app image served at its fingerprinted address (SSR-533)
- **When** it is requested with `HEAD`, then with `HEAD` at another fingerprint
- **Then** the first is 200 with `image/png`, the file's length as `Content-Length`, the immutable `Cache-Control` and the fingerprint as its `ETag`, and no body; the second is 404.

### SSR-537: An image's address serves the variant its query names

- **Given** an app image served at its fingerprinted address (SSR-533)
- **When** it is requested with `?o=0.5`, with `?f=x`, with `?o=0.25&f=xy`, then with a query that is not one variant's canonical form (`?o=0.50`, `?o=1`, `?f=z`, `?f=x&o=0.5`, `?o=0.5&w=10`)
- **Then** the first three are 200 PNGs with the immutable `Cache-Control` and tags of their own (`"{fingerprint}-o0.5"`, `"{fingerprint}-fx"`, `"{fingerprint}-o0.25-fxy"`): the file's pixels at half their alpha, the file beside its mirror at twice its width, and at a quarter of their alpha mirrored into twice its width and height; the others are 404.

### SSR-441: Aioros is added to a builder the app created

- **Given** an app that creates its own `WebApplicationBuilder` and adds a configuration source of its own, which sets `Aioros:Theme=dark`
- **When** it adds Aioros with `builder.AddAioros(args)` (`AiorosHost.AddAioros`) and maps it with `MapAioros`
- **Then** Aioros reads the app's own source (the theme is `dark`), the host is the website (`builder.Role` is `Server`) and the framework's endpoints answer (`/robots.txt` with 200), as with `AiorosApplication.CreateBuilder(args)`, which now creates the builder and adds Aioros to it
- **When** a builder without Aioros is mapped with `MapAioros`
- **Then** it fails with `InvalidOperationException` naming both `AiorosApplication.CreateBuilder` and `builder.AddAioros(args)`.

*Precedent: ASP.NET Core's `builder.Services.AddRazorPages()` and `AddRazorComponents()` on the app's own builder, and Orleans' `builder.UseOrleans()`.*

### SSR-531: The host gives the system clock unless the app gives its own

- **Given** an app whose hosted service takes a `TimeProvider` in its constructor and registers none, as a `dotnet new aioros` app does, on the website, in the desktop app running in process and in the installed client
- **When** the app is built and started
- **Then** it starts and the service receives the framework's clock over `TimeProvider.System` (a `PostClock` reading the system clock, so a post's answer can wait for the short timers it started, SSR-654), which the host registers with `TryAddSingleton`, so time-based code waits through an injected clock as the framework's rules ask without the app registering one
- **When** the app registers a clock of its own (a `FakeTimeProvider`), after `AiorosApplication.CreateBuilder` or before `builder.AddAioros(args)`
- **Then** its own clock is the one resolved.

*Precedent: the libraries of ASP.NET Core and .NET that take a clock register the system one only when the app has none, `services.TryAddSingleton(TimeProvider.System)`: `AddAuthentication`, `AddHttpLogging`, YARP's `AddReverseProxy`, `AddHybridCache`, Orleans' durable hosting; Aioros.SignIn does the same.*

### SSR-442: An app served under a sub-path writes its URLs under it

- **Given** an app that calls `app.UsePathBase("/sample")` before `MapAioros`
- **When** a page is requested at `/sample/inbox`
- **Then** every root-absolute URL in its answer is under `/sample`: the framework's script (`/sample/_aioros/app/…`), its style sheets and fonts, and the app's own links, forms and `url(/…)` (`/about` becomes `/sample/about`), in documents, in the HTML of navigation and live answers and in the plans' templates (`href=\"/about\"` in JSON); a protocol-relative (`//cdn.example`) or absolute (`https://…`) URL is left as it is
- **And** a loader's redirect to `/login` answers `Location: /sample/login`, and the sitemap's and canonical URLs are under the base (`http://localhost/sample/inbox`)
- **And** the framework's script loads its modules relative to itself (`../morph/…`) and fetches the plans' templates from beside itself, so it works under any base
- **When** the same app is requested without the base (`/inbox`)
- **Then** nothing is rewritten.

*Precedent: ASP.NET Core's `UsePathBase` and `Request.PathBase`, which its own redirects (the cookie handler's login path) and `~/` URLs follow; Next.js's `basePath`, which prefixes the framework's assets and `Link`s.*

### SSR-450: A sub-path is written escaped

- **Given** an app served under a base whose text a request can set (`UseForwardedHeaders` with `ForwardedHeaders.XForwardedPrefix`, the base taken from `X-Forwarded-Prefix`)
- **When** a page is requested with a base holding characters a URL does not carry as they are (`/x"><script>alert(1)</script>`, `/a b`, `/x)`)
- **Then** each segment of the base is written percent-encoded in front of every root-absolute URL (`/x%22%3E%3Cscript%3Ealert%281%29%3C/script%3E`, `/a%20b`, `/x%29`), so it never closes the attribute, the JSON string or the `url(…)` it is written in, and a base of plain segments (`/sample`) is written as it is (SSR-442) (the security audit of 2026-12-09).

*Precedent: ASP.NET Core's `PathString.ToUriComponent`, which escapes a base when it writes it in a URL; Next.js's `basePath`, a constant of the build.*

### SSR-18: Inter is served as avalonias static woff 2

- **Given** the web fonts
- **When** their style sheet is written
- **Then** Inter is declared as the static woff2 files of the Inter Avalonia embeds (`Avalonia.Fonts.Inter`, Inter 3.019, whose advances and vertical metrics differ from Inter 4's), one per weight Avalonia ships (Thin 100, Light 300, Regular 400, Medium 500, SemiBold 600, Bold 700) for the Latin and Latin Extended ranges with `font-display:swap`, so the browser lays text out with Avalonia's glyph widths
- **When** a font file is requested by name
- **Then** its bytes are returned with a long cache, and an unknown name returns nothing.

### SSR-960: The arrows and symbols Inter draws on the desktop are served from Inter

*Precedent: the Latin and Latin Extended subsets of SSR-18 leave out the arrows (`U+2190` ←, `U+2192` →), the check mark and the other symbols Avalonia's Inter 3.019 draws, so the browser took them from a fallback font, smaller and lighter than the desktop's. Google Fonts splits Inter the same way and serves its symbols in a further subset with its own `unicode-range`. Found in the lab's Stargazer ("Plan this object →") and Ferry.*

- **Given** the web fonts
- **When** their style sheet is written
- **Then** each of the six weights also has a symbols face (`Inter-<weight>-symbols.woff2`) cut from Avalonia's Inter, whose `unicode-range` lists every code point of that font outside the other two ranges, `U+2190` and `U+2192` among them
- **When** a symbols file is requested by name
- **Then** its woff2 bytes are returned.

### SSR-19: Static pages are compiled at startup

- **Given** pages without route parameters
- **When** the app warms up
- **Then**
  - Each is compiled for the light and the dark theme and its reusable plans are cached, so the first visit is served from a plan; a page with parameters is compiled with the values of the first URL that matches it from the app's precompile sources or its sitemap, and is left for its first visit when there is none; a page that fails to load does not stop the others.
  - Every route is reported with its cached entries or the reason it has none (route parameters without a sample URL, the location its model redirects to or that it is not found, a plan that is not reusable with the compiler's reason, an error).

### SSR-20: Live streams are compressed per connection

- **Given** a client that accepts gzip
- **When** a live page streams
- **Then** the stream is gzip-compressed with one window for the whole connection and every event is flushed whole, so each update arrives at once and nearly identical bodies cost a fraction of their size; a connection cancelled in the middle of a flush still ends with a valid stream, with no event sent twice.

### SSR-499: A carriage return in a live event's data stays data

- **Given** an event's data holding a lone carriage return, a carriage return and line feed, and text after them that reads as an SSE field (`event: connection`)
- **When** a live stream writes it (`LiveUpdates.Event`)
- **Then** a parser of the HTML specification's event stream reads one event of the given type whose data is the text with each line ending as a line feed, as the specification ends a line at a carriage return as well as at a line feed (finding L1 of the 2026-12-12 full security audit).

*Precedent: .NET's `SseFormatter`, which writes each line of an item's data, split at `\r\n`, `\r` and `\n`, as a `data:` line of its own.*

### SSR-21: Reusable pages link hashed stylesheets

- **Given** external stylesheets enabled (production)
- **When** a reusable page is written
- **Then** its base and page CSS are `<link>`s to `/_aioros/css/{content hash}.css`, served as `text/css` with `Cache-Control: public, max-age=31536000, immutable` and the same text, and an unknown name is 404; a page that is not reusable keeps its CSS inline.

### SSR-22: Navigation requests get only the page

- **Given** a request from the navigation script (`X-Aioros-Navigation: 1`)
- **When** a page is written
- **Then** the response holds only what navigation uses: the title, the live marker, the plan's fingerprint, the stylesheets, the body style and the form with the page, without scripts or search metadata, and it varies on that header and on `X-Aioros-Layout` (and on `Cookie`, as every answer that may depend on the visitor, SSR-231); a normal request gets the complete document.

### SSR-23: Layouts can redirect

- **Given** a layout model that sets `RedirectTo` (when it loads, or in a command it runs)
- **When** its page is requested or posted to
- **Then** the answer is a redirect to that location (`302` for a request, `303` after a post); when the page model also sets one, the page's wins.

*Precedent: Next.js `redirect` in a layout.*

### SSR-24: Live updates carry the CSS of plans that are not reusable

- **Given** a live page whose plan is not reusable (for example a list that was empty when it was compiled)
- **When** it streams an update rendered with CSS the document did not have
- **Then** that event and every later one start with the page CSS in a `<style data-live-css>` element inside the body, so the new markup is styled; a reusable page whose CSS the document already has streams only its body.

### SSR-26: Pages the browser knows answer with their dynamics

- **Given** a reusable page
- **When** it is written
- **Then** its head names its plan's fingerprint in `<meta name="aioros-plan">` (a page that is not reusable names none), and `/_aioros/plan/{fingerprint}` answers the plan's template as JSON that browsers may cache for good (`404` for an unknown fingerprint), written from the plan when asked for, since a plan keeps only its template's fingerprint and length
- **When** a request (a navigation, a post rendered in place, or the page after a post's redirect) carries `X-Aioros-Plan` with that fingerprint
- **Then** the answer is JSON with the title (`t`) and the body's dynamics (`d`) instead of HTML; with another fingerprint, the HTML page.

### SSR-29: Pages are rendered for their path

- **Given** a page with links
- **When** it is written as a document, as dynamics or as a live update
- **Then** it is rendered for the request's path (for a live stream, the page's path, not `/live`), so the link to the current page is marked.

### SSR-30: Navigations that keep the layout get the page alone

- **Given** a page inside layouts
- **When** it is written
- **Then** its head carries `<meta name="aioros-layout">` with a signature of everything outside the page (statics and values, not the marks of the current link), the same for two pages whose layouts render the same, wherever their current link's mark falls
- **When** a navigation request sends that signature in `X-Aioros-Layout`
- **Then** the answer is marked `X-Aioros-Partial: 1` and its body holds only the page, without the layouts; with another signature, the whole body.

*Precedent: Next.js keeps layouts across navigations; React Router reruns parent loaders, so a layout that changes is sent again.*

### SSR-107: Captures answer JSON in a state

- **Given** development mode, with the development token the tool gave the app (SSR-448)
- **When** `/_aioros/capture?path=/issues/7&state=pointerover&format=json` is requested with that token
- **Then** the response is JSON with the engine's PNG in base64 (`png`) and its laid-out texts (`texts`: `text`, `x`, `y`, `width`, `height`), captured in that state; without `state` the state is `normal`, and an unknown state answers 400.

### SSR-166: Post path is warmed without binding or running anything

- **Given** pages warmed at startup (SSR-19)
- **When** the server warms up
- **Then**
  - The post handling runs once, on the page (not a special page such as not-found) with the smallest plan whose fields that plan binds without the engine, with a post whose button names no field of the page (`_btn=2147483647|`): it answers `409`, binds no field, runs no command and never asks the engine to post, and the warm-up reports that status for that page and none for the others; pages warmed for `--precompile` are not posted.
  - The post path is the framework's and the same for every page, so one post compiles it for the first real post after a start (ASP.NET Core's warm-up practice: exercise the request path before traffic arrives, here in process and without side effects), and the smallest plan renders the least of the app's data (a page whose models hold Avalonia types would load Avalonia at start).

### SSR-170: The system theme follows the color scheme hint

- **Given** `/theme/system` requested
- **When** it is handled
- **Then** the theme cookie becomes `system` and the redirect asks for the `Sec-CH-Prefers-Color-Scheme` client hint (`Accept-CH`)
- **When** a visitor whose cookie is `system`, when a page is requested with the hint `"dark"`
- **Then**
  - It is rendered with the dark plan, and with the hint `"light"` or without the hint (a browser that sends none) with the light plan, the plan per theme staying light or dark; the page's answer to that visitor carries `Accept-CH` and `Critical-CH` naming the hint (so a first request without it is retried with it) and `Vary` including it, while an answer to a visitor who chose a theme carries neither
  - `/theme/toggle` from `system` resolved dark sets `light`.

*Precedent: Chromium's user-preference media-feature client hints (`Sec-CH-Prefers-Color-Scheme`, with `Critical-CH` for the first navigation), as web.dev's "User preference media features client hints headers" describes.*

### SSR-171: The theme cookie is secure only over HTTPS

- **Given** `/theme/dark` requested over plain HTTP (a LAN address, where a browser drops a `Secure` cookie)
- **When** it is handled
- **Then** the theme cookie is not marked `secure`, and the next request carrying it is rendered with the dark plan; over HTTPS the cookie is marked `secure`.

*Precedent: ASP.NET Core's `CookieSecurePolicy.SameAsRequest`, the default of its antiforgery and session cookies.*

### SSR-176: The system theme falls back to the scripts cookie

- **Given** a visitor whose theme cookie is `system` and whose `theme-system` cookie is `dark`
- **When** a page is requested without the `Sec-CH-Prefers-Color-Scheme` hint (Firefox and Safari send none)
- **Then**
  - It is rendered with the dark plan; with the hint `"light"` as well, the hint wins and the light plan renders; with neither the hint nor the cookie, the light plan; a visitor who chose `light` with `theme-system=dark` gets the light plan.
  - The theme cookie is written without `HttpOnly`, so the framework's script can tell a visitor who follows the system.

*Precedent: next-themes and Remix's theme examples, which keep the theme where the page's script reads it and resolve `system` from `prefers-color-scheme` in the browser.*

### SSR-183: The theme switch goes back only to a local path

- **Given** `/theme/dark` requested with a same-host `Referer` whose path starts with `//` (`http://app.test//evil.example/x`) or with `/\` (`http://app.test/\evil.example/x`, which `Uri` normalizes to `//`)
- **When** it is handled
- **Then** the switch redirects to `/`, never to a protocol-relative location that leaves the site; a same-host `Referer` with a local path (`/issues?x=1`) still redirects back to it.

*Precedent: ASP.NET Core's `IUrlHelper.IsLocalUrl` and `LocalRedirect`, which refuse `//` and `/\`; the installed app's return path, checked the same way (`InstalledAppReturnPath`).*

### SSR-187: Button posts go through the engine while it runs Avalonia

- **Given** a page whose plan binds and runs its posts
- **When** a post presses its command button while the engine runs Avalonia in the process (`IPageEngine.OwnsCommands`: the engine has started)
- **Then** the post is run by the engine, on Avalonia's thread, never by the plan off it: a command that opens an overlay message box (UrsaDemo's `/messagebox`) shows it as a prompt instead of failing with Avalonia's thread check; a post that only changes a field still goes through the plan, and while no engine runs (a precompiled app that never started Avalonia) the plan runs the command; the warm-up then posts nothing through the plan.

*Precedent: WPF's and Avalonia's dispatcher, where what a command creates or touches belongs to the UI thread (`Dispatcher.VerifyAccess`).*

### SSR-190: The frameworks script is an immutable file

- **Given** a page
- **When** its document is requested
- **Then** its head references the framework's script as `<script src="/_aioros/app/{hash}.js" defer>` (the hash naming its content) and the document carries no inline copy of it
- **When** that path is requested
- **Then** the script is answered as `text/javascript` with `Cache-Control: public, max-age=31536000, immutable`, and a path with another hash answers `404`, so a browser downloads it once per version and every later document is smaller by the script.

*Precedent: Next.js, Blazor and Turbo, which serve their runtimes as hashed, cacheable files.*

### SSR-233: Refused posts still answer the page

- **Given** a form post the engine refuses, as a conflict (a button the page no longer shows, a control's state that no longer applies) or as a bad request
- **When** it is answered
- **Then** the answer keeps its status (409 or 400) and carries the page rendered afresh for the page's models, so the browser shows the page rather than its own error page.

### SSR-244: The warmup reports when it finishes

- **Given** the startup warm-up's outcomes (a page compiled, a page whose loader throws)
- **When** the warm-up is reported
- **Then** each page that failed is logged as a warning naming its route, and one information entry `WarmupFinished` says the warm-up finished with how many of the pages compiled and how long it took, the signal a host, a startup probe or a test waits for before sending traffic, instead of racing the warm-up's own compilations.

*Precedent: Kubernetes startup probes and ASP.NET Core's readiness health checks, which gate traffic on the app's own signal; IIS Application Initialization, which ends its warm-up with a logged event.*

### SSR-272: Another site cannot switch the theme

- **Given** `GET /theme/{name}` asked by another site (`Sec-Fetch-Site` `cross-site` or `same-site`: an image or a link on another page)
- **When** it is answered
- **Then** it sets no cookie and redirects to `/`, while one from the app's own page (`same-origin`), typed by the visitor (`none`) or from a browser that sends no fetch metadata switches the theme as before: a safe method should not change state at another site's request (the security audit's F7; precedent: Go's `CrossOriginProtection`, applied by "Cross-site requests" to unsafe methods).

### SSR-281: The warmup names the pages it could not plan

- **Given** the startup warm-up's outcomes with a page it compiled but could not keep a plan for (not reusable, with its reason), a page skipped for redirecting and a page whose route has no sample URL
- **When** the warm-up is reported
- **Then**
  - One warning `WarmupPageUnplanned` names the page that could not be planned and its reason (`/dashboard is answered by the engine: …`), led by the place in its XAML that kept the plan when it is known (`/app/Pages/dashboard/Page.axaml(12,6): /dashboard is answered by the engine: …`, ENGINE-306), the skipped and the unsampled pages log none, and `WarmupFinished` still counts the compiled pages.
  - A page the warm-up cannot plan loads Avalonia on every request, which the count alone (Cosmo's CI bench: `349 of 350`) does not say.

*Precedent: Next.js's build output listing each route as static or dynamic and why it opted out of prerendering.*

### SSR-291: An app can follow the device theme by default

- **Given** an app whose default theme is `system` (`Aioros:Theme`, `SsrOptions.Theme`) and a visitor with no theme cookie
- **When** a page is requested with the color-scheme hint `"dark"`
- **Then** it is rendered with the dark plan, and without the hint with the light plan; the answer asks for the hint (`Accept-CH`, `Critical-CH`, `Vary`, as SSR-170) and keeps `system` in the visitor's theme cookie, so the framework's script follows the device from then; a visitor who chose `light` keeps it and gets no hint headers; an app with no default renders a visitor without a cookie light with no hint headers and no cookie, as before.

*Precedent: next-themes' `defaultTheme="system"`, the common default of a site that follows the device until the visitor chooses.*

### SSR-496: The web starts in the theme the application asks for

- **Given** an app whose `App.axaml` asks for `RequestedThemeVariant="Dark"` (`AiorosApp.RequestedTheme` `dark`, GENERATOR-411) and no `Aioros:Theme` setting
- **When** the host is built and a visitor with no theme cookie requests a page
- **Then** the default theme (`SsrOptions.Theme`) is `dark` and the page is rendered with the dark plan, as the desktop renders it; a visitor whose cookie chose `light` keeps light
- **Given** the same app with `Aioros:Theme` set to `light`
- **Then** the configured theme wins (`light`); an unknown setting value falls back to the application's theme, and an app that asks for none still defaults to `light`.

*Precedent: Avalonia's `Application.RequestedThemeVariant`, which the desktop applies; next-themes' `defaultTheme`, which a visitor's own choice overrides (issue #122).*

## Form submit

### SSR-25: Forms are posted without reloading the page

- **Given** a page whose form is submitted (a button with a command)
- **When** the navigation script handles it
- **Then** it posts the form's fields and the button with `fetch` and the page does not reload: an answer rendered in place is morphed into the form, keeping the URL and the scroll position; an answer after a redirect (`303`) shows the new page and pushes its URL; an answer that is not an HTML page (a `400`) falls back to the browser's own submit.

*Precedent: Turbo Drive form submissions and Turbo 8 morphing.*

### SSR-27: Commands answered in place arrive as dynamics

- **Given** a page whose plan template the navigation script has loaded
- **When** a command is answered in place
- **Then** the script asks with `X-Aioros-Plan`, receives the dynamics as JSON instead of HTML, joins them with the template and morphs the result into the page, which then equals the server's HTML for the same state (values, conditions and lists), without a reload.

### SSR-28: Live updates arrive as dynamics

- **Given** a live page whose plan template the navigation script has loaded
- **When** its model changes
- **Then** the script's stream asks with the fingerprint (`/live?plan=…`), each event carries the title and the dynamics as JSON instead of the body's HTML, and the page ends equal to the server's HTML for that state; a stream without a matching fingerprint keeps sending the body's HTML.

### SSR-31: Navigations in the same layout replace only the page

- **Given** two pages in the same layout
- **When** the navigation script goes from one to the other
- **Then** it sends its layout signature, receives the page alone, replaces only the page inside the layout (the layout's elements stay untouched), updates the title, the URL and the page's metadata, and marks the link to the new page as current.

### SSR-446: Links exact on their query are marked again after a navigation

- **Given** a layout with RENDERING-32's filter links marked `a:Web.ExactQuery` and the page under it
- **When** the navigation script goes from `/items?q=abc` to `/items?plan=Trial&q=abc` by the `Trial` link, keeping the layout
- **Then** `Trial` is marked `aria-current="page"` and `All plans` no longer is, as the server marks them on a full load.

### SSR-33: Commands navigate without reloading the page

- **Given** a page whose command navigates with `INavigator`
- **When** the navigation script submits it
- **Then** it follows the `303` with `fetch` and the page does not reload: to another page, it shows that page and pushes its URL; to the same page with another query (`?saved=1`), it receives the dynamics as JSON, morphs them in and pushes the new URL.

### SSR-65: Commands that leave the site run once

- **Given** a page whose command navigates to another site (`RedirectTo` or `INavigator` with an absolute URL of another origin, SSR-37)
- **When** the navigation script submits it
- **Then**
  - The server answers the script's request (`X-Aioros-Navigation`) with `200`, no `Location` and the URL in `X-Aioros-Redirect`, the script goes there with `location.href`, and the command has run exactly once; a request without the header still gets `303` (SSR-37).
  - A `fetch` that fails is never submitted again natively, since its command may already have run.

*Precedent: Turbo's `FetchRequest.perform` reports a failed fetch to `FormSubmission.requestErrored`, and the navigator only logs it (`formSubmissionErrored`), never resubmitting.*

### SSR-76: A view command morphs only its region

- **Given** a page with a heading and a view whose button counts, in a browser
- **When** the button is clicked
- **Then** the navigation script posts the form, receives the region alone and morphs only `[data-aioros-view="key"]`: the page is not reloaded, an attribute set on the heading outside the region stays, and the region then equals the server's HTML for the same state.

### SSR-82: A command morphs every region its keys refreshed

- **Given** a page with a heading and two views, a list that reads `items` and a form whose button adds an item through a function invalidating `items`, in a browser
- **When** the button is clicked
- **Then** the navigation script receives both regions in one answer and morphs each `[data-aioros-view]` in place: the list shows the new item, an attribute set on the heading outside the regions stays, the page is not reloaded, and both regions then equal the server's HTML for the same state.

### SSR-118: Invalidated views arrive as regions in place

- **Given** a live page in the browser whose view reads `sales`
- **When** `sales` is invalidated on the server
- **Then** the script's stream receives the view's region and morphs it in place: the view shows the fresh value, the rest of the page and its state (a value set by script) are untouched.

### SSR-298: A press while a post is pending is ignored

- **Given** a page in the browser whose post is still waiting for its answer
- **When** the visitor presses a button of the form again (the same one or another)
- **Then** the press is ignored: no second request is sent, the browser does not submit the form natively (the page stays, with no prompt to leave it), and the first post's answer is applied when it arrives

*Precedent: Phoenix LiveView disabling a form's submit buttons until its submit is acknowledged; Turbo ignoring a form's submits while one is in flight.*

## Navigator

### SSR-32: Commands navigate with see other

- **Given** a page whose command asks the injected `INavigator` (scoped to the request) to go to a path
- **When** the page is posted to
- **Then** the answer is `303` with that path in `Location` and nothing is rendered, also when the post comes from the navigation script with `X-Aioros-Plan` (it never answers with dynamics instead).

*Precedent: Remix and React Router `redirect` from an action; Uno.Extensions `INavigator.NavigateAsync(NavigationRequest)`.*

### SSR-34: Navigations while loading redirect

- **Given** a page or layout model that asks `INavigator` to navigate while it is created or loaded (its constructor or `LoadAsync`)
- **When** the page is requested
- **Then** the answer is `302` to that path without rendering, as with `RedirectTo` (SSR-12)
- **When** it is posted to
- **Then** the answer is `303`.

### SSR-35: Relative paths resolve against the page

- **Given** a navigation to a relative path
- **When** it is answered
- **Then** the path is resolved against the page's URL as a browser resolves a relative link on it (RFC 3986, section 5): from `/crm/list`, `edit` is `/crm/edit`, `../about` is `/about` and `?page=2` is `/crm/list?page=2`.

*Precedent: a relative `Location` header; MAUI Shell's relative routes.*

### SSR-36: The navigator wins over redirect to

- **Given** a model that sets `RedirectTo` (the page's or a layout's) and a navigation asked of `INavigator` in the same request
- **When** the request is answered
- **Then** the navigator's path wins, because `RedirectTo` is the deprecated fallback and a state that can be left over, while a navigation is an explicit request; of several navigations, the last one wins; without a navigation, `RedirectTo` still redirects (SSR-08, SSR-12, SSR-23).

### SSR-37: Other sites are allowed and other schemes refused

- **Given** a navigation to an absolute `http` or `https` URL of another site
- **When** it is answered
- **Then** `Location` is that URL as given, as a `RedirectTo` to another site is and as Next.js `redirect` allows
- **When** a URL with another scheme (`javascript:`, `data:`)
- **Then** `NavigateAsync` throws `ArgumentException` and nothing is recorded, so the request fails instead of redirecting.

### SSR-532: A view model navigates by path

- **Given** the page's `INavigator` on the page `/crm/list`, and a navigator of the app's own
- **When** a view model calls `navigator.GoToAsync("/issues")`, then `GoToAsync("edit", cancellationToken)`
- **Then** the page asks to go to `/issues`, then to `/crm/edit`, each as `NavigateAsync` with a `NavigationRequest` of that path (SSR-35), and the navigator receives the request and the cancellation token as given
- **When** the navigator or the path is null
- **Then** `GoToAsync` throws `ArgumentNullException`.

*Precedent: the routers take a path as a string: Next.js `router.push("/issues")`, React Router `navigate("/issues")`, Blazor `NavigationManager.NavigateTo("/issues")`, MAUI Shell `Shell.Current.GoToAsync("//issues")`; `INavigator.NavigateAsync(NavigationRequest)` stays the interface an app implements, as Uno.Extensions' `NavigateRouteAsync` extends its `INavigator`.*

### SSR-66: The apps own navigation interface redirects

- **Given** a page whose view model takes the app's own navigation interface registered with `AddNavigation` (GENERATOR-35) and whose layout's view model takes `INavigator`
- **When** a command navigates through the app's interface
- **Then** the answer is `303` to that path (as SSR-32)
- **When** the view model navigates through it while it is created
- **Then** the answer is `302` (as SSR-34); and when the layout's view model also navigates through `INavigator` in the same request, both go through the same scoped navigator, so `INavigator` keeps working and the last navigation asked for wins.

## Loader

### SSR-38: Loaders receive the request and feed the view model

- **Given** a page with a loader
- **When** it is requested with route values, a query string, a signed-in user and cookies (`sidebar_state=false`)
- **Then** the loader receives the path, the route values, the query, the user and the cookies by their exact name (`PageRequest.Cookies`, empty on the native targets), and the page's view model is created with the loader's data and rendered from it.

*Precedent: Remix and React Router `loader({ request, params })`, SvelteKit `load({ params, url, locals, cookies })`, Next.js's `cookies` in a layout (shadcn/ui's sidebar reads `sidebar_state` there for its `defaultOpen`).*

### SSR-39: Page and layout loaders run in parallel

- **Given** a page and its layout, each with a loader
- **When** the page is requested
- **Then** both loaders are started before either completes (the layout's still pending when the page's starts), and the models are created, outermost first, only once both have completed.

*Precedent: Remix and SvelteKit run the loaders of every matched route in parallel; a loader cannot read its parent's data (SvelteKit's `await parent` makes waterfalls).*

### SSR-40: Pages without loaders allocate only their models array

- **Given** a page and a layout without loaders whose factories return existing models
- **When** their models load
- **Then** the only allocation is the array that holds the models, so a page without loaders pays nothing for them; and revalidating that page after a command (SSR-52) allocates nothing, since it has no loader to run again.

### SSR-41: Loaders that throw reach the error page

- **Given** a page whose loader throws
- **When** it is requested from an app with the exception handler
- **Then** the loader's own exception (not an aggregate) reaches the handler, the answer is 500 with the app's error page and the page's view model is never created.

### SSR-42: Loaders that navigate redirect without models

- **Given** a page whose loader asks the injected `INavigator` to go to a path
- **When** the page is requested
- **Then** the answer is `302` to that path without rendering and no view model of the page or its layouts is created, as Remix's `redirect` from a loader skips the route's component.

### SSR-43: Posts reload through the loader before binding

- **Given** a page with a loader
- **When** a form is posted to it
- **Then** the loader runs again before binding and the form's fields are bound into the view model created with that fresh data, as the post reloads every model (SSR-08).

### SSR-84: Key bookkeeping costs nothing without keys

- **Given** a page with a loader that reads no keys
- **When** it is loaded in an app whose in-process callers and `IDataKeys` are registered and the loader takes `IDataKeys` without reading
- **Then** loading allocates exactly what it allocates without any key registration: key bookkeeping costs nothing on a page without keys.

## Loader result

### SSR-44: Loaders that find nothing answer the not found page

- **Given** a page whose loader, or the loader of one of its layouts, returns `LoaderResult.NotFound`
- **When** the page is requested or posted to
- **Then** the answer is 404 with the app's not-found page and its layouts (SSR-16), no view model of the page or its layouts is created and nothing is bound.

*Precedent: React Router and Remix `throw data(null, { status: 404 })` from a loader, SvelteKit `error(404)` in `load`.*

### SSR-45: Loaders that redirect answer without models

- **Given** a page whose loader, or a layout's, returns `LoaderResult.Redirect(path)`
- **When** the page is requested
- **Then** the answer is `302` to that path, resolved against the page's URL as SSR-35 resolves a navigation, without rendering and without creating any view model
- **When** it is posted to
- **Then** the answer is `303` before anything is bound; a scheme other than `http` or `https` fails the request as SSR-37.

*Precedent: React Router and Remix `redirect` from a loader, SvelteKit `redirect` in `load`.*

### SSR-46: Redirects win and the outermost loader first

- **Given** loaders that disagree
- **When** the page is requested
- **Then** a redirect wins over a not found, the outermost loader's redirect wins over a deeper one's (the layout's over the page's), a loader's redirect wins over a navigation asked of `INavigator` while the page loads, and that navigation wins over a loader's not found; a page model's `NotFound` and `RedirectTo` (SSR-04, SSR-12) are read only when no loader stopped the page and nothing navigated.

*Precedent: React Router's `findRedirect` takes the first redirect in match order (root first) before any error is processed; SvelteKit awaits the nodes' server loads in order, so the outermost failure answers.*

### SSR-47: Loaders give the title and metadata

- **Given** a page whose loader returns its data with a title and metadata (`new LoaderResult<T>(data) { Title = …, Metadata = … }`)
- **When** the page is requested
- **Then** the document's `<title>`, meta description, canonical link and Open Graph tags come from the loader; a navigation request (SSR-22) carries that title, the dynamics answer (SSR-26) carries it in `t`, and so does every event of its live stream (SSR-28).

*Precedent: SvelteKit returns the title in the data of `load`; Remix's `meta({ data })` and Next.js `generateMetadata` derive it from the loaded data.*

### SSR-48: Page models still give what loaders leave out

- **Given** a page whose loader returns only its data and whose view model still implements `IPageModel` with a title, metadata or `NotFound`
- **When** the page is requested
- **Then** the view model's values are used as before
- **When** the loader also returns a title or metadata
- **Then** the loader's win, field by field (title and metadata apart).

## Loader scope

### SSR-49: Each loader has its own scope

- **Given** a page and its layout whose loaders each take the same scoped service, one that refuses a second operation while one is in progress (as an EF Core `DbContext` does)
- **When** the page is requested and both loaders are inside that service at once
- **Then** each loader has its own instance, created in a DI scope of its own from the request's `IServiceScopeFactory`, and the page renders with both loaders' data.

*Precedent: Blazor's `OwningComponentBase` gives each component its own scope for exactly this `DbContext` problem (learn.microsoft.com/aspnet/core/blazor/fundamentals/dependency-injection, "Utility base component classes to manage a DI scope".*

### SSR-50: Each loader scope is disposed when its loader completes

- **Given** a page and its layout with loaders
- **When** each loader completes
- **Then** its scope is disposed as soon as it completes, its async-disposable services through `DisposeAsync`
- **When** one loader throws
- **Then** its scope is disposed too, the other's is disposed when it completes, and the request fails with the loader's exception (SSR-41).

### SSR-51: View models keep the request scope

- **Given** a page whose loader and view model both take a scoped service
- **When** the page is requested
- **Then** the view model gets the request scope's instance (`HttpContext.RequestServices`), never the loader's, and the loader still reaches the request: the user through `PageRequest.User`, the current `HttpContext` through `IHttpContextAccessor`, and the page's `INavigator` (SSR-42), which is the request scope's.

### SSR-490: With live prompts on, a post's models live in a scope of its own

- **Given** a page whose view model takes a scoped service, and the site's `LivePrompts` option on, then off
- **When** a post presses a button
- **Then** with the option on the view model gets an instance of a scope opened for the post, not the request's, the engine runs the post with that scope as `PostScope.Current`, and the scope is disposed once the response completes, unless the engine kept it with a live prompt (ENGINE-500); with the option off the view model gets the request scope's instance and the engine sees no post scope (SSR-51).

### SSR-494: A post's own scope names its visitor

- **Given** live prompts on
- **When** a signed-in user's post presses a button, then an anonymous post without cookies, then one carrying the `aioros-visitor` cookie the previous answer set, then one carrying a cookie that is not one the site issues
- **Then** the user's scope names `user:<authentication type>:<name identifier>` and sets no cookie; the first anonymous answer sets `aioros-visitor` to 32 lowercase hexadecimal digits, `HttpOnly` and `SameSite=Strict`, and its scope names `browser:<that value>`; the post carrying it names the same visitor and sets no cookie; the forged cookie is replaced by a new one, so a page the engine keeps live takes the next step only from the visitor who opened it (ENGINE-501; finding L4 of the 2026-12-12 security delta audit).

### SSR-495: A post's own scope is filled by the app, and the host warns without it

- **Given** live prompts on and a scoped tenant holder a middleware fills for the request
- **When** a post presses a button without `SsrOptions.FillPostScope`, then with one that copies the holder, and a host starts with the option on without it, then with it
- **Then** the command sees an empty holder in the post's own scope without the callback and the request's tenant with it; the host without it logs one warning `LivePromptsScope` (category `Aioros.Pages.LivePrompts`) naming the risk and the ways out, and the host with it logs none (finding L5 of the 2026-12-12 security delta audit).

## Revalidation

### SSR-52: Successful commands run the loaders again

- **Given** a page and its layout, each with a loader, whose button runs a command that completes without an exception and after which no model reports `INotifyDataErrorInfo.HasErrors`
- **When** the form is posted
- **Then** both loaders run a second time after the command, each in a new DI scope of its own (SSR-49), and the answer is rendered from the models holding that fresh data: the HTML page, and the JSON dynamics when the post carries the plan's fingerprint (SSR-27); a post without a command (no button) runs no loader again.

*Precedent: React Router revalidates every active loader after an action (`shouldRevalidate`'s default), SvelteKit reruns `load` after a form action.*

### SSR-53: View models that take data are kept and others created again

- **Given** a page whose view model takes new data through a public `Receive(TData)` method (GENERATOR-23) and whose command sets a property (a "Saved" message)
- **When** the post's command succeeds
- **Then** the same view model instance receives the loader's fresh data and the answer shows both the message and the fresh data
- **When** a layout or page whose view model does not take new data
- **Then** a new view model is created from the fresh data (the view model the command ran on is dropped, as the post's state does not outlive the request).

*Precedent: SvelteKit keeps the component and updates its `data` prop; Prism `IsNavigationTarget` keeps a view model that accepts the navigation.*

### SSR-54: Failed commands revalidate nothing

- **Given** a page with a loader
- **When** a posted command throws
- **Then** no loader runs again and the exception reaches the app's exception handler (500, SSR-41)
- **When** the command completes but a model reports `HasErrors` (field errors through `INotifyDataErrorInfo`)
- **Then** no loader runs again and the page is rendered from the view model the form was bound into, so its field errors follow their fields (NAVIGATION-13).

*Precedent: React Router skips revalidation when an action returns or throws a 4xx or 5xx response; field errors map to 422 and an exception to 500.*

### SSR-55: Navigating commands skip revalidation and fresh results answer

- **Given** a page with a loader whose command navigates (with `INavigator` or the deprecated `RedirectTo`)
- **When** it is posted to
- **Then** the answer is `303` to that path and no loader runs again, since the next page loads its own data
- **When** a successful command after which the revalidating loader answers `LoaderResult.NotFound` or `LoaderResult.Redirect(path)` (the record was deleted or moved)
- **Then** the answer is 404 with the not-found page or `303` to that path (SSR-44, SSR-45).

### SSR-153: Posts that show what they left are answered as rendered

- **Given** a page with a loader whose post outcome reports that the answer shows what the post left for the user (a prompt or a notice)
- **When** a page's or a view's button is posted
- **Then** the answer is the post's own render as a whole page and the loaders do not run again, while the same post without that report revalidates; a post holding a `_prompt` field goes to the engine even when the page's plan is cached.

## Page data

### SSR-56: Data requests answer every segments loader results

- **Given** a page and its layout whose loaders return data with a title and metadata
- **When** `GET /_data{route}` is requested with the page's data contract hash in `X-Aioros-Contract`
- **Then** the answer is `200` `application/json` with `Cache-Control: no-store` and `{"type":"data","segments":[…]}`: one entry per segment, layouts first and the page last, each with its loader's data written by the generated writer (GENERATOR-27), its `title` and its `metadata` when it set them, and `null` for a segment without a loader; the loaders run as for the page (in parallel, each in a scope of its own, SSR-49) and no view model is created.

*Precedent: Remix single fetch (`/route.data`) and SvelteKit's `__data.json` answer one request with the data of every matched route, layouts first.*

### SSR-57: Data requests carry the route query and user to the loader

- **Given** a page `/issues/{id}` whose loader reads its request
- **When** `/_data/issues/7?tab=open` is requested by a signed-in user
- **Then** the loader receives the page's path `/issues/7` (without `/_data`), the route value `id` `7`, the query value `tab` `open` and the user.

### SSR-58: Not found and redirects are answered for the client

- **Given** a page whose loader, or a layout's, answers `LoaderResult.NotFound`
- **When** its data is requested
- **Then** the answer is `404` with `{"type":"notFound"}`, and so is a path under `/_data` that matches no page
- **When** the app has a not-found page, the answer also carries its `contract` and its `segments` loaded for that path as in SSR-56, so the installed app renders it without another request (DESKTOP-34); given a loader's `LoaderResult.Redirect(path)` or a navigation asked of `INavigator` while the loaders run
- **Then** the answer is `200` with `{"type":"redirect","location":…}`, the location resolved against the page's path as SSR-45 and chosen in SSR-46's order, never a `3xx`, which `HttpClient` and `fetch` would follow and lose.

*Precedent: SvelteKit's `__data.json` answers `{"type":"redirect","location"}` with `200`; Remix single fetch encodes a loader's redirect in the payload for the same reason.*

### SSR-59: Data requests follow the pages access rules

- **Given** a page whose access rules (a loader's `[Authorize]` or a folder convention, ACCESS-02, 05) require a signed-in user and a policy
- **When** its data is requested anonymously
- **Then** the answer is `401` without a `Location`, even when the cookie scheme sends pages to its login path; signed in without the policy, `403`; satisfying it, `200`; a page with `[AllowAnonymous]` or `AllowAnonymousToPage` answers `200` anonymously; no loader runs on a `401` or `403`.

*Precedent: ASP.NET Core 10's cookie authentication answers `401` and `403` instead of redirecting for API endpoints; server functions answer the same (FUNCTIONS-04).*

### SSR-60: Another data contract is answered with upgrade required

- **Given** a data request whose `X-Aioros-Contract` is missing or differs from the page's data contract hash (GENERATOR-28)
- **When** it is requested
- **Then** the answer is `426` with the server's hash in `X-Aioros-Contract`, before any access check and without running a loader, as server functions answer (FUNCTIONS-03).

### SSR-61: Loader failures answer problem details without their details

- **Given** a page whose loader throws
- **When** its data is requested
- **Then** the answer is `500` `application/problem+json` with a generic title and the status, never the exception's message or stack trace, and the exception is logged.

### SSR-72: Data requests carry each view by its key

- **Given** a page with view instances
- **When** the installed app asks `/_data{route}`
- **Then** the answer carries a `views` object keyed by instance key with each loaded view's `data`, `{"state":"failed"}` for a view whose loader threw and `{"state":"hidden"}` for one the visitor may not see, and reading the answer back fills the view slots with the data or the markers.

### SSR-77: Data requests for one view run only its loader

- **Given** a page with view instances
- **When** the installed app asks `/_data{route}` with `X-Aioros-View: {key}`
- **Then** only that view's loader runs and the answer carries `segments` empty and `views` with that instance alone (its `data`, or `{"state":"hidden"}` or `{"state":"failed"}`); a key that names no instance with a loader answers `404`, and the page's access rules and data contract are checked as for the whole page (SSR-72).

### SSR-83: Data answers carry the keys each loader read

- **Given** a page whose page loader and a view read keys
- **When** `/_data{route}` is requested
- **Then** each segment and each view carries `keys` with the keys its loader read, and a loader that read none carries no `keys` member; a request for one view (`X-Aioros-View`, SSR-77) carries that view's keys too.

## Container

### SSR-62: Another container serves pages posts and functions

- **Given** a web app built with `UseServiceProviderFactory` and another container (Autofac), with the framework's page services added through `AddAiorosPages` and a server function through `AddServerFunction`
- **When** a page with a loader is requested, the page is posted to with a successful command and the server function is called
- **Then** the app's services are that container's, the page answers `200` with its loader's data, the post runs the loader again in a new scope of that container and answers with the revalidated data, and the server function answers its result; nothing needs Microsoft's container.

### SSR-63: A scoped messenger is shared within a request only

- **Given** an `IMessenger` registered as scoped and a page and its layout whose view models both take it
- **When** the page is requested twice
- **Then** within one request both view models get the same messenger, so a message one sends reaches the other, and the second request gets another messenger, so no message crosses requests.

*Precedent: the CommunityToolkit.Mvvm messenger documentation (one messenger instance per scope instead of `WeakReferenceMessenger.Default`).*

### SSR-64: Development rejects a singleton view model that captures the navigator

- **Given** the web host's builder in the `Development` environment with the framework's page services and a page view model registered as a singleton that takes `INavigator`
- **When** the app is built
- **Then** building fails because the singleton would capture the request's scoped navigator (`ValidateOnBuild`), and resolving `INavigator` from the root fails (`ValidateScopes`); in `Production` the same app builds.

*Precedent: ASP.NET Core turns both validations on in Development.*

## View loader

### SSR-67: View loaders run in parallel with the pages in their own scopes

- **Given** a page and its layout with loaders and two view instances with loaders
- **When** the page is requested
- **Then** all four loaders have started before any completes, each in its own scope, each view model is created from its own loader's data in the slots after the page's model in instance order, and the page's and layout's models are those they would be without the views.

*Precedent: Relay combines the fragments of a page into one request; Phoenix LiveComponents load per component id.*

### SSR-68: Only the page and its layouts name the page

- **Given** an embedded view whose loader sets a title and metadata, and another whose loader answers not found or a redirect
- **When** the page is requested
- **Then** the page answers `200` with the title and metadata of the page and its layouts only, the view that stopped renders nothing, and the page's own not found and redirect still answer `404` and `302`.

### SSR-69: Views the visitor may not see render nothing

- **Given** an embedded view whose loader has `[Authorize(Roles = "admin")]`
- **When** an anonymous visitor or a signed-in visitor without the role requests the page
- **Then** its loader never runs, its slot holds the hidden marker and the page answers `200` without the view
- **When** an admin requests it
- **Then** the view is loaded and rendered.

### SSR-70: A failing view renders its error while the page answers

- **Given** an embedded view whose loader throws
- **When** the page is requested
- **Then** the page answers `200`, the view's region renders as its error (RENDERING-15) and the exception is logged, while a page or layout loader that throws still fails the page (SSR-41).

*Precedent: Next.js `error.js` per route segment and React error boundaries.*

### SSR-71: Views without loaders get their view model from dependency injection

- **Given** a view without a loader whose view model is registered in DI
- **When** the page is requested twice
- **Then** each request's view slot holds the view model the request's provider returns.

## View command

### SSR-73: A view command revalidates only that view

- **Given** a page and its layout with loaders and two instances of the same view with loaders, each loader counting its runs
- **When** the second instance's button is posted and its command succeeds
- **Then** only that instance's loader runs again, once, in a new DI scope, its view model receives the fresh data (`Receive`) or is created from it, and the page's, the layout's and the first instance's loaders ran only to load the request
- **When** the command throws, leaves a model with `HasErrors` or navigates (`303`)
- **Then** no loader runs again; a page button still runs every loader again (SSR-52).

*Precedent: LiveView `phx-target={@myself}`, where only the component handles its event.*

### SSR-74: A view command from the script answers only its region

- **Given** a reusable page with a view
- **When** the navigation script posts a command of that view (`X-Aioros-Navigation: 1`, with or without `X-Aioros-Plan`)
- **Then** the answer is `text/html` marked `X-Aioros-View: {key}` whose body is only that view's region, the same bytes as that region in the page rendered from the same models, without the page's statics or other regions
- **When** the same form is posted without the script
- **Then** the whole page is answered; a page command answers as before (SSR-27), and a view whose region is not on the page is answered with the whole page.

*Precedent: Turbo Frames (a form inside a frame replaces only that frame), LiveView diffs per component.*

### SSR-75: The antiforgery token stays valid across region answers

- **Given** antiforgery tokens turned on (SSR-15) and a page with a view
- **When** the navigation script posts a command of the view with the form's token
- **Then** it is accepted, the region answer issues no new token (the form's token stays in place outside the region), and a second post with the same token is accepted; a post of the view's command without a token answers `400` and runs nothing.

### SSR-109: A changed selection answers its views region

- **Given** a page with views
- **When** the navigation script posts a changed selection (a post without a button whose `_chg` names a field of the second view)
- **Then** that view's fields are bound, no command and no loader runs again, and the answer is that view's region alone (`X-Aioros-View` with its key, rendered from what the post bound); the same post without the script gets the whole document, and a changed field of the page itself is answered with the whole page (its dynamics for the script).

## View key

### SSR-78: Each loader keeps the keys it read

- **Given** a page whose layout, page and three view loaders run in parallel
- **When** the first view's loader calls a server function declared `[Reads("issues")]` (through the in-process caller it takes) and the second calls `IDataKeys.Read("issue:7")`
- **Then** the loaded page holds, per slot, the keys each loader read in its own scope (`issues` for the first view, `issue:7` for the second, none for the others), and no loader sees another's keys.

### SSR-79: A command reruns the views whose keys it invalidated

- **Given** a page and layout with loaders and four views (A reads `issues`, B reads `other`, D reads `issue:7`, E reads `issue:8`), each loader counting its runs
- **When** a command in a fifth view C succeeds after a server function invalidated `issues` and `issue:7`
- **Then** only C's, A's and D's loaders run again (once each, after the request's own load) and B's, E's, the page's and the layout's do not; when the page itself reads `issues`, the page's and its layout's loaders run again with them, the others' views do not, and the answer is the whole page.

### SSR-80: Unknown keys refresh the whole page and no call only its view

- **Given** the page of SSR-79
- **When** the command in C called a server function without key information
- **Then** every loader of the page runs again and the whole page is answered, the safe default
- **When** it called no server function
- **Then** only C's loader runs again (SSR-73)
- **When** it failed, left `HasErrors` or navigated
- **Then** no loader runs again, whatever it invalidated.

### SSR-81: The script gets every refreshed region in one answer

- **Given** the page of SSR-79 posted by the navigation script
- **When** C's command invalidates `issues`
- **Then** the answer is `text/html` marked `X-Aioros-View` with the keys of A and C in document order, separated by commas, and its body is A's region followed by C's, each the same bytes as in the page rendered from the same models; without the script the whole page is answered.

## Repeated view

### SSR-85: A batch loader loads every item of the list once

- **Given** a page whose loader returns three items and whose list's item template places a view with a batch loader keyed by the item's id
- **When** the page is requested
- **Then** the batch loader runs once, after the page's loader, in its own scope, with the distinct keys in list order, and each item's view model is created from the data the loader returned for its key; a key the loader returns nothing for hides that item; a batch loader that throws marks every item failed, logged, while the page answers `200`; a batch loader the visitor's rules refuse never runs and the items render nothing.

*Precedent: DataLoader (one batch per tick with the distinct keys), Phoenix LiveComponent `update_many/1`.*

### SSR-86: A loader for one instance runs once per item

- **Given** a view with a per-instance loader placed in a list of three items (the N+1 shape, GENERATOR-47)
- **When** the page is requested
- **Then** its loader runs once per item, each in its own scope, and each item's view model is created from its own run.

### SSR-87: An items command refreshes that item through its batch loader

- **Given** that page with a button in each item's view
- **When** the navigation script posts the third item's button and its command succeeds
- **Then** the batch loader runs again with the third item's key alone, only that item's view model receives the data or is created again, the others are the same instances, and the answer is that item's region alone marked `X-Aioros-View: {key}[{item}]`
- **When** the command invalidated a key the batch loader read
- **Then** it runs again with every key and the answer carries every item's region in list order.

### SSR-88: Data requests carry each item of a repeated view

- **Given** that page
- **When** the installed app asks `/_data{route}`
- **Then** the instance carries `items`, an array of `{"key": …, "data": …}` in list order (or `"state"` for a hidden or failed item), with its loader's `keys`
- **When** it asks with `X-Aioros-View: {key}[{item}]`
- **Then** the batch loader runs with that item's key alone, parsed from its text, and the answer carries that item alone.

## Memo

### SSR-89: Loaders of one load share a memoized call

- **Given** a page loader and a view loader that each call a `[Memo]` server function with equal arguments in one load
- **When** the page is requested
- **Then** the implementation runs once and both loaders get the same result, while each loader keeps its own scope; with other arguments it runs once per argument set; the next load (another request, or the revalidation after a command) runs it again; a failing call is shared by the loaders of that load only and the next load calls it again; a command's call is never memoized.

*Precedent: React `cache`, one memo per server request whose entries, failures included, end with it.*

## Loader limit

### SSR-90: Loaders run at most the limit at once

- **Given** a page with twelve view loaders that each signal when they start and wait to be released
- **When** the page is requested with the default limit
- **Then** eight have started and the ninth starts only when one of them completes, and every loader runs to the end; with the limit set to two, two at a time; with a global limit of three shared by two requests, three at a time across both; a page with no more loaders than the limit allocates what it allocated without a limit.

*Precedent: .NET's `ConcurrencyLimiter`, sized as a connection pool.*

## Document write

### SSR-91: Large pages grow no array and allocate nothing per row

- **Given** a page whose body renders to more than 85 KB (the large object heap's threshold) from a list of 3,000 rows
- **When** it is requested again once its plan is cached
- **Then** the request allocates less than a quarter of the body's size: the body and the document's start are written into pooled buffers, the response is started with its length and gets the body copied once, and a list's rows share the scopes around them, so a large page grows no array and allocates nothing per row.

*Precedent: Kestrel and System.Text.Json write through pooled buffers (`ArrayPool<byte>.Shared`); a response with its `Content-Length` known is sent without being buffered again.*

### SSR-189: Firefox scrollbars follow the color scheme

- **Given** a page rendered in the dark theme (its root's `color-scheme` is `dark`)
- **When** Firefox draws a scroll container's classic scrollbar (a sidebar's)
- **Then** the document's base styles give Firefox `scrollbar-color` from the scheme (`light-dark`, a translucent thumb on a transparent track) inside `@supports (-moz-appearance:none)`, so the track is not a light strip beside dark content, while Chromium keeps its own scrollbars.

*Precedent: CSS Scrollbars Styling (`scrollbar-color`) and `light-dark`, Firefox's way to theme classic scrollbars, which its non-native scrollbars otherwise draw light in a dark page.*

## Cross site

### SSR-92: Same origin posts run their command

- **Given** a page with a form
- **When** a post arrives with `Sec-Fetch-Site: same-origin`, or `none` (typed in the address bar, a bookmark)
- **Then** the command runs and the page is answered as usual (`200`), as Go's `net/http.CrossOriginProtection` allows them.

### SSR-93: Cross site posts are refused

- **Given** a page with a form
- **When** a post arrives with `Sec-Fetch-Site: cross-site`, whatever its `Origin`
- **Then** it is answered `403` before the form is read, and no command runs.

### SSR-94: Same site posts from a sibling subdomain are refused

- **Given** a page served on `app.test`
- **When** a post arrives from a sibling subdomain with `Sec-Fetch-Site: same-site` and `Origin: http://evil.app.test`
- **Then** it is answered `403` and no command runs: a sibling subdomain is another origin, as Go rejects every value other than `same-origin` and `none`.

### SSR-95: Without fetch metadata the origin must name the host

- **Given** a page served on `app.test`
- **When** a post arrives without `Sec-Fetch-Site` (an older browser, or a plain HTTP origin where browsers send no fetch metadata)
- **Then** it is accepted when its `Origin` names the request's host and port (`http://app.test`), and answered `403` with no command run when the `Origin` names another host (`http://evil.test`), another port (`http://app.test:8080`) or is `null`.

### SSR-96: Posts without fetch metadata or origin run their command

- **Given** a page with a form
- **When** a post arrives with neither `Sec-Fetch-Site` nor `Origin` (a non-browser client such as the installed app, `curl` or a load generator)
- **Then** the command runs: a request a browser did not send cross-site cannot carry a visitor's cookies against their will, as Go allows it.

### SSR-97: Trusted origins and bypassed routes are accepted

- **Given** a `CrossOriginProtection` registered with `TrustedOrigins = ["https://admin.test"]` and `InsecureBypassPatterns = ["/hooks"]` (Go's `AddTrustedOrigin` and `AddInsecureBypassPattern`)
- **When** a post to a page arrives with `Sec-Fetch-Site: cross-site` and `Origin: https://admin.test`
- **Then** the command runs; a cross-site post from another origin to that page is `403`; a cross-site post to the `/hooks` page runs its command; and a trusted origin with a path, a query or no scheme is refused with `ArgumentException` when it is set.

### SSR-98: Safe methods are never checked

- **Given** a page with a loader
- **When** it is requested with `GET` and `Sec-Fetch-Site: cross-site` and `Origin: http://evil.test`, or its data with `GET /_data{route}` from the same cross-site request
- **Then** both are answered `200`: safe methods are never checked, since they change nothing (`HEAD` and `OPTIONS` likewise).

### SSR-99: Pages carry no antiforgery token by default

- **Given** a page with form fields and ASP.NET Core antiforgery registered by something else (MVC, Razor components)
- **When** it is rendered and then posted from the same origin without a token
- **Then** the page carries no `__RequestVerificationToken` field, no antiforgery cookie is set, and the post's command runs: the fetch metadata check replaces the token, which an app turns on with `AddAntiforgeryTokens` (SSR-15).

## Page cache

### SSR-100: Pages that do not depend on the user are served from the cache

- **Given** a page whose layout and page loaders are `[Cached]` (a lifetime on each `LoaderDefinition`), with no access rules and not live
- **When** it is requested twice with the same host, path, query and theme
- **Then** the second answer is the same bytes and its loaders do not run again; another query or theme is a separate entry; the navigation script's partial answer and its plan dynamics are kept and served the same way; and each answer carries `Cache-Control: public, no-cache` with `Cookie` in `Vary`.

### SSR-101: Cached pages are evicted by key lifetime and plan

- **Given** a cached page whose page loader read the key `issues`
- **When** a post's command invalidates `issues`
- **Then** the next request runs the loaders again and shows the fresh data; invalidating another key keeps the entry; when the shortest lifetime of its loaders passes on a fake `TimeProvider`, the loaders run again; and when its plan is replaced (a hot reload clears the plan cache), the entry is not served.

### SSR-102: Pages without a declared lifetime are never kept

- **Given** pages where one slot's loader has no lifetime, a layout has no loader, the page is live, or a loader answers not found
- **When** each is requested twice
- **Then** its loaders run both times, nothing is kept, and a page that renders answers `Cache-Control: private, no-cache`.

### SSR-103: User pages are never cached for a cookie bearing request

- **Given** a page whose loaders all have a lifetime but which has access rules (its loader's `[Authorize]` or a folder convention)
- **When** a signed-in user requests it twice with an authentication cookie
- **Then** the loaders run both times, nothing is kept or served from the page cache, and the answer is `Cache-Control: private, no-cache` with no `public`.

### SSR-104: Every page answer carries a strong tag and revalidates

- **Given** a page that is not cached
- **When** it is requested
- **Then** the answer carries a strong `ETag` (a quoted hash of the bytes written and the request's `Accept-Encoding`), equal for equal bytes and different when they differ
- **When** it is requested again with that tag in `If-None-Match` (alone, in a list, weak-prefixed `W/`, or `*`)
- **Then** it is answered `304` with the tag, `Cache-Control` and no body; a post's answer carries no tag and `Cache-Control: no-store`.

### SSR-105: Cached pages revalidate without loading or rendering

- **Given** a cached page
- **When** it is requested with its tag in `If-None-Match`
- **Then** it is answered `304` without its loaders running or the page rendering; the document, the navigation script's answer, its partial answer and the plan dynamics each have their own tag.

### SSR-106: A page cache of no bytes keeps nothing

- **Given** a page cache limited to 0 bytes (`Aioros:PageCacheBytes=0` in the app's configuration)
- **When** a page whose loaders all declare a lifetime is requested twice
- **Then** its loaders run both times, nothing is kept, and the answers still carry their tag and `Cache-Control: public, no-cache`.

### SSR-218: Kept answers are per culture

- **Given** a page of the app of SSR-214 whose loader keeps its answer for a lifetime (the page cache)
- **When** it is answered in `fr-FR` and then requested in `en-US`
- **Then** the `en-US` request is rendered, not served the kept `fr-FR` answer, and a second `fr-FR` request is served from the cache.

### SSR-231: Pages reading cookies are never shared

- **Given** an app that keeps pages and a page whose loader reads `PageRequest.Cookies` (so it declares no lifetime)
- **When** it is requested with `sidebar_state=false` and then with `sidebar_state=true`
- **Then** each answer is written by the loader from its own cookie, neither is kept nor served from a kept answer, and each carries `Cache-Control: private, no-cache` (no shared cache stores it) and `Vary: Cookie` (no cache reuses it for other cookies); a page whose loaders all declare a lifetime keeps `public, no-cache` with `Vary: Cookie`.

*Precedent: Next.js's `cookies` making a route dynamic (`private, no-cache, no-store`), RFC 9111 §4.1 (`Vary`).*

## Page head

### SSR-108: Form controls inherit the font but not the line height

- **Given** a page
- **When** its document is written
- **Then** the base styles give buttons, inputs, text areas and selects their parent's font family, size, weight and style one property at a time and never through the `font` shorthand, which would also reset their `line-height` and undo the line height the page sets on every element (TEXT-16); they set no `line-height` of their own.

## Change script

### SSR-110: A changed selection is posted and its answer shown

- **Given** a page with a selection group marked `data-change` and a `<select>` that is not
- **When** a visitor changes the select and then picks another radio in the group in a browser
- **Then** the framework's script posts the form once, for the group, with `_chg` naming the changed field's token and every field's value (the select's included), and shows the answer in place without reloading (the text bound to the selection reads the new value); the unmarked select posts nothing, and without JavaScript picking a radio posts nothing either.

## Page code

### SSR-111: An async void handler that throws fails only its own request

- **Given** the development engine and a page whose code-behind has an `async void` handler that throws on Avalonia's thread while the page renders (an `OnApplyTemplate` awaiting `Dispatcher.UIThread.InvokeAsync`, as Semi.Avalonia's `/palette` does)
- **When** it is requested
- **Then**
  - That request is answered 500 with the error page, the exception logged for it names the route and carries the handler's exception, and the next request, to another page, is answered 200 by the same server.
  - Avalonia's dispatcher reports the exception (`Dispatcher.UIThread.UnhandledException`), the engine marks it handled and fails only the render it was raised in.

*Precedent: WPF's `Dispatcher.UnhandledException` with `Handled = true`, Blazor Server, which tears down only the failing circuit, and ASP.NET Core, which answers 500 per request.*

### SSR-112: Page code that throws after the answer is logged and contained

- **Given** the development engine and a page whose code-behind starts an `async void` that throws after the page was answered (fire-and-forget)
- **When** it throws
- **Then**
  - The server logs it as the page's code failing after its answer, naming the route, and keeps serving: the next request is answered 200.
  - Without the engine's handler the exception leaves Avalonia's main loop and ends the process.
  - An exception on a thread the app starts itself, or in an `async void` started where there is no synchronization context, reaches the thread pool and ends the process in .NET; it cannot be contained and is not.

### SSR-113: Models the engine renders are created on avalonias thread

- **Given** the development engine and a page with no plan yet whose view model builds an Avalonia brush in its constructor (as Semi.Avalonia's `/highcontrasttheme` does)
- **When** it is requested
- **Then** its view model is created on Avalonia's UI thread, where the engine renders it (the brush's `CheckAccess` is true there), and the page is answered 200
- **When** it is requested again with its reusable plan cached
- **Then** the model is created on the request's thread and the engine is not involved.

### SSR-760: A plan writes the models the engine created on the engine's thread

*Precedent: Avalonia 12 ties every `AvaloniaObject` to the dispatcher of the thread that created it (`AvaloniaObject.Dispatcher`) and its property getters call `VerifyAccess`, so a geometry the view model builds can only be read where it was built (`Geometry.Transform` is a styled property, read by `Geometry.PlatformImpl`), Avalonia 12.2.1; Blazor Server likewise runs a component's renders on its circuit's synchronization context. Found in the lab's Helix, whose first request after start answered 500 (`InvalidOperationException` in `Geometry.get_Transform` under `BoundGeometry.Svg`): the models were created on Avalonia's thread while no plan was cached (SSR-113), the request then waited for the compile, and the plan the compile cached wrote them on a request thread.*

- **Given** a page with no plan yet whose view model builds a `CombinedGeometry` that a `Path.Data` binds
- **When** it is requested for the first time, so its models are created on Avalonia's thread and the plan its compile caches writes them
- **Then** the answer is 200 and draws the geometry's path, the plan writing those models on the thread they were created on; the next request, created and written on its own thread, draws the same path.

*Precedent: Avalonia's thread affinity (`AvaloniaObject.Dispatcher` is the creating thread's, and `VerifyAccess` throws on any other), and the desktop target, which creates its models on the UI thread.*

### SSR-114: Async void model code on a planned page fails only its request

- **Given** a page served from its cached plan without the engine (production)
- **When** its view model's constructor starts an `async void` that throws before its first `await`
- **Then** the request is answered 500 with the exception logged and the next request is answered 200
- **When** such an `async void` throws after the answer
- **Then**
  - It is logged as the page's code failing after its answer and the server keeps serving.
  - Model creation on a request thread runs under a synchronization context of the page's code, so an `async void` reports to it instead of the thread pool; the engine is never called and code-behind never runs.

*Precedent: ASP.NET's `AspNetSynchronizationContext` and Blazor's `RendererSynchronizationContext`.*

## Live key

### SSR-115: Invalidated keys rerun the loaders that read them

- **Given** a live page with a layout loader, a page loader that reads `sales` and views that read `issues`, `other` and `issue:7`, streamed with a reusable plan
- **When** `issue:7` is invalidated outside any command (a background service calling `IDataKeys.Invalidate`)
- **Then** only that view's loader runs again, in a new scope, its model receives the data, and one `views` event carries that view's region alone (the HTML of an `X-Aioros-View` answer)
- **When** `issues` is invalidated
- **Then** only the view that read it runs again
- **When** a key no loader read is invalidated
- **Then** no loader runs and nothing is sent, and the next event is the next view's that an invalidation reached
- **When** `sales` is invalidated
- **Then** the layout's and the page's loaders run again (they answer together) and the event carries the page's body.

*Precedent: Turbo 8 page refreshes (`broadcasts_refreshes`, `turbo_stream_from`), SvelteKit's `invalidate(key)` rerunning the loads that depend on it, LiveView's diff per component.*

### SSR-116: Each connection reruns its loaders with its own user

- **Given** a live page whose loader reads `sales` and returns the name of the request's user, streamed to Ada and to Grace
- **When** `sales` is invalidated
- **Then** each stream reruns the loader with its own user and sends its own name, never the other's.

*Precedent: Phoenix LiveView renders per connection; Turbo's broadcasts render outside any request, where `current_user` is undefined, which signal-then-rerun avoids.*

### SSR-117: The installed apps stream carries only its invalidated keys

- **Given** the installed app's stream `GET /_live?keys=sales,issue%3A7`, each key named with its seal (SSR-1014)
- **When** it opens
- **Then** it answers `text/event-stream` (.NET 10 `TypedResults.ServerSentEvents`) with an `open` event
- **When** `other`
- **Then** `sales`, then `issue:7`, then everything are invalidated, then it sends `keys` events carrying `sales`, then `issue%3A7`, then `issue%3A7,sales` (each key escaped as a URI component, sorted, comma separated, as `X-Aioros-Revalidate`), never a key it was not asked for and never data; a request without keys or with more than 256 answers 400.

*Precedent: React Router's `useRevalidator` on a socket message, htmx `hx-trigger="sse:…"`, Turbo 8's refresh signal.*

### SSR-1013: A live page's data answer seals each key for its user

*The installed app's stream watched any key a client named, so a client learned when any key it could guess was invalidated: that another tenant's `issue:1234` changed (delta audit of 2027-01-01, L3). The server seals each key its loaders read for the request's user, as Phoenix Channels authorize a topic in `join/3` and SignalR groups are joined only by the server.*

- **Given** a live page whose page loader reads `sales` and whose view reads `other` and `issue:7`, and a page that is not live whose loader reads `sales`
- **When** a visitor who is not signed in reads the live page's data (`GET /_data{route}`), and then its view's data alone (`X-Aioros-View`), Ada does the same, and the visitor reads the other page's data
- **Then** each `keys` array of the live page's answers comes with a `seals` array in the same order, each the key's seal for that user (`DataVersions.Seal`, 64 bits of HMAC-SHA-256 under a key each process draws at random, as 16 lowercase hex digits). The view's answer alone carries the same seals as the whole answer's view, Ada's seal of `sales` differs from the visitor's, and the other page's answer names its keys with no seals.

### SSR-1014: The installed app's stream watches only the keys named with their seals

- **Given** the page of SSR-1013, a server whose live window is 100 ms, and the installed app's stream `GET /_live?keys=sales,other,issue%3A7&seals={sales},,{made up}` opened by a visitor who is not signed in, where `{sales}` is the seal the visitor's data answer gave `sales`, naming the page, its view with the keys it reads (`view={key}:other,issue%3A7`) and an unreadable stamp (`_at=x`)
- **When** it opens, and then `other`, `issue:7` and `sales` are invalidated in one window
- **Then** it catches up with `sales` alone, and the window sends `sales` alone, without the view's answer: a key named without its seal, or with a seal the server did not give it, is never watched, and a view is read again only for keys the stream watches.

### SSR-1015: A stream that names no key with its seal is refused

- **Given** the installed app's stream for `sales` opened by a visitor who is not signed in
- **When** it names no seal, the seal another process's data versions give `sales`, the seal Ada's answer gave it, or a made-up one
- **Then** each answers `409 Conflict`, and the server's data versions gain no watcher; the installed app then reads its data again (DESKTOP-175).

### SSR-192: An invalidation during the settle of a refresh is still pushed

- **Given** a live page whose loader reads `sales`, streamed with Avalonia's thread in the process
- **When** a key the page does not read is invalidated (the stream wakes, reruns no loader and waits for the UI thread to settle) and `sales` is invalidated while it waits
- **Then** the stream still reruns the loader and sends one event with the new data once the UI thread has run: a wake-up from an invalidation is never discarded as the refresh's own model change, so the invalidated keys never stay pending until a later invalidation.

*Precedent: LiveView and Turbo 8 refresh on every broadcast they receive; a model's change and a data key's invalidation are separate signals, as SvelteKit keeps `invalidate(key)` apart from a component's own state.*

## Heartbeat

### SSR-437: A quiet live page's stream sends a heartbeat

- **Given** a live page's stream (`{route}/live`) with `SsrOptions.LiveHeartbeat` at its default of 15 seconds (`Aioros:LiveHeartbeat`, in seconds)
- **When** the stream has opened and nothing changes for 15 seconds
- **Then** it sends the comment `: keep-alive` (which EventSource ignores), and again after each further 15 quiet seconds
- **When** a key the page reads is invalidated 14 seconds after a heartbeat
- **Then** the refresh is sent and the next heartbeat comes 15 seconds after it, never 1 second later: only a silent stream beats, so a proxy's idle timeout (often 60 to 100 seconds) never cuts it
- **Given** `LiveHeartbeat` set to zero
- **Then** the stream never beats.

*Precedent: SignalR's `KeepAliveInterval` (15 seconds by default), the HTML specification's advice to send a comment line every 15 seconds or so through proxies, Mercure's heartbeat.*

### SSR-438: A quiet installed app's stream sends a heartbeat

- **Given** the installed app's stream `GET /_live?keys=sales`
- **When** it has opened and no key it watches is invalidated for 15 seconds, even if keys it does not watch are
- **Then** it sends a `ping` event with no data, which the installed app ignores, and again after each further 15 quiet seconds, while a watched key's invalidation still arrives as its `keys` event.

*Precedent: as SSR-437.*

## Live data

### SSR-466: The installed app's stream merges the invalidations of the server's window

- **Given** a server whose live window is 100 ms (`SsrOptions.LiveWindow`) and the installed app's stream `GET /_live?keys=a,b,c`
- **When** `a` is invalidated, then `b` 40 ms later, then the window elapses, then `c` is invalidated and the window elapses again
- **Then** the stream sends nothing until 100 ms after `a`, then one `keys` event carrying `a,b`, then one carrying `c`; with no window, the default, each invalidation is sent at once (SSR-117).

*Precedent: Ably's server-side message conflation, Phoenix LiveView's `phx-throttle`.*

### SSR-467: The live window and the live data limit are bounded

- **Given** the server's options
- **When** the live window is set below zero or above one second, or the live data limit (`SsrOptions.LiveDataBytes`) below zero or above 32 KiB
- **Then** setting it throws `ArgumentOutOfRangeException` and the value stays as it was; the limit is 4 KiB by default, and `Aioros:LiveWindow` (milliseconds) and `Aioros:LiveDataBytes` in the app's configuration set them.

*Precedent: Blazor Server's 32 KB `MaximumReceiveMessageSize`.*

### SSR-468: A data event carries a small view's results

- **Given** a live page `/live` with a view that reads `sales`, and the installed app's stream `GET /_live?keys=sales&page=%2Flive&view={key}:sales` with the page's data contract in `X-Aioros-Contract`
- **When** `sales` is invalidated
- **Then** the stream sends a `data` event whose data is `{"views":{"{key}":…}}`, the view's answer exactly as `/_data` with `X-Aioros-View` gives it (its data and the keys it read), its loader having run once, in a scope of its own, with the stream's user; then the `keys` event carrying `sales`.

*Precedent: Phoenix LiveView renders per connection on a PubSub message; the website's live page stream (SSR-115, SSR-116); TanStack Query's `setQueryData` from a WebSocket message.*

### SSR-469: A result over the limit or refused goes as keys only

- **Given** the stream of SSR-468
- **When** the view's answer is larger than the live data limit, the limit is zero, or the page's access rules refuse the stream's user
- **Then** the stream sends only the `keys` event, so the app refetches over `/_data`, which answers as for any request.

### SSR-470: A stream naming what the server does not know gets keys only

- **Given** streams naming a path no page matches, a view the page does not have, or a contract other than the page's, or none
- **When** `sales` is invalidated
- **Then** no loader runs and each stream sends only its `keys` event.

### SSR-471: A stream naming a view several times reads it once

- **Given** the stream of SSR-468 naming the same view five times (`view={key}:sales` repeated in its query)
- **When** `sales` is invalidated
- **Then** the view's loader runs once and the stream sends one `data` event for it, then the `keys` event, so a stream cannot make the server read a view more often than the page has it.

*Precedent: Phoenix LiveView keys a connection's subscriptions by topic, so subscribing twice delivers once; ASP.NET Core's query limits bound the stream's request, not the work each name asks for.*

### SSR-997: A view whose text grew gets only the appended part

- **Given** the stream of SSR-468, whose `open` event carries the server's epoch (`DataVersions.Epoch`), on a view whose data is `{"text":"Hello","count":1}`, then `{"text":"Hello, world","count":1}`, then the same again
- **When** `sales` is invalidated three times
- **Then** the first invalidation sends the `data` event of SSR-468; the second a `delta` event `{"epoch":"{epoch}","clock":2,"view":"{key}","base":"{tag of the first answer}","at":"{tag of the second}","edits":[{"p":"/data/text","o":5,"t":", world"}]}`, where `clock` is the data clock (`DataVersions.Clock`) noted before the view's loader ran, a tag is `LiveDeltas.Tag` of the view's answer and `p` a JSON Pointer; the third, whose answer did not change, a `delta` with no edits; each is followed by its `keys` event.

*Precedent: the Vercel AI SDK's `text-delta` parts, OpenAI's `response.output_text.delta` and Anthropic's `content_block_delta` carry only the new text, tied to the part it extends; RFC 3229 names the instance a delta applies to by its entity tag; Phoenix LiveView sends a connection only the dynamics that changed since its last render.*

### SSR-998: A change that is not an append sends the full value

- **Given** the stream of SSR-997 on a view whose data goes `{"text":"Hello","count":1}`, `{"text":"Hello!","count":1}`, `{"text":"Hello!","count":2}`, then `{"text":"Help","count":2}`
- **When** `sales` is invalidated four times
- **Then** the stream sends a `data` event, a `delta` appending `!` at 5, then a `data` event for the changed number and one for the text that no longer starts with the one before, each with the view's whole answer as SSR-468.

*Precedent: RFC 3229's server answers the full instance when it cannot express the change as a delta against the base; a JSON Patch (RFC 6902) `replace` carries the whole new value.*

### SSR-999: A delta starts at a whole character

- **Given** the stream of SSR-997 on a view whose text goes `cafe`, `café` with a combining accent (`e` and U+0301), `café 👍`, `café 👍🏽` (the thumb and a skin tone modifier), `café 👍🏽 ` and the high half of a surrogate pair, then `café 👍🏽 👋`
- **When** `sales` is invalidated after each
- **Then** the deltas are `{"o":3,"t":"é"}` (the `e` sent again with its accent), `{"o":5,"t":" 👍"}`, `{"o":6,"t":"👍🏽"}` (the thumb sent again with its modifier) and `{"o":10,"t":" �"}`, since a half pair is written as U+FFFD; the text that completes the pair no longer starts with the one before, so it goes as a full `data` event. A delta's text is always whole grapheme clusters, never half a pair.

*Precedent: Unicode's extended grapheme clusters (UAX #29), which .NET's `StringInfo` follows; System.Text.Json writes a lone surrogate as U+FFFD; editors and terminals that stream model output cut on grapheme boundaries so a combining mark or a modifier is not drawn alone.*

### SSR-1000: A new stream starts from a full value

- **Given** a stream of SSR-997 that sent the view's `data` event and then closed, and another server (another epoch) that never streamed it
- **When** a new stream for the same page and view opens on each, the view's text has grown, and `sales` is invalidated
- **Then** each new stream sends a full `data` event for the view, never a `delta`, since a stream diffs only against the answers it sent itself, and its `open` event carries its own server's epoch.

*Precedent: Phoenix LiveView renders a socket that joins again in full, its diffs counting from that render; SignalR's streams end with their connection and start over.*

### SSR-1001: A view over the limit still streams its appends

- **Given** the stream of SSR-997 with a live data limit of 200 bytes, on a view whose text is 200 characters long and grows by 20 characters at each invalidation
- **When** `sales` is invalidated three times, then a fourth after 300 characters were appended at once
- **Then** the first invalidation sends only its `keys` event (SSR-469), so the app refetches the view, and the next two a `delta` each, whose base is the answer the stream read before, since each delta fits the limit; the fourth, whose delta is larger than the limit, sends only its `keys` event.

### SSR-1002: A live page's data answer names the data clock it was read at

- **Given** the live page of SSR-468 and a page that is not live, served by `/_data` (`MapPageData`), after `sales` was invalidated twice
- **When** the installed app asks `/_data/live`, `/_data/live` for the view alone (`X-Aioros-View`) and the other page's data
- **Then** both answers of the live page carry `X-Aioros-Live-At: {epoch}.2.{seal}`, the stamp (`DataVersions.Stamp`) noted before their loaders ran, as a delta carries its clock (SSR-997), and the other page's answer carries none.

*Precedent: SSR-990's stamp, which a live page's HTML carries for its stream; HTTP's `Last-Modified` names when the representation was read; Kafka's and Mercure's event ids let a reader skip what it has already seen.*

### SSR-1011: The bases every stream keeps are bounded together

*Each stream keeps the last answer of each view it names, up to 256 KiB, so that it can send only what was appended; a client that opens many streams, or many on one HTTP/2 connection, would otherwise grow the server's memory by that much per view and stream (delta audit of 2027-01-01, M1). ASP.NET Core's output cache bounds what it keeps by `SizeLimit`; SignalR bounds each connection's buffers.*

- **Given** the stream of SSR-997 on a server whose live held bytes (`SsrOptions.LiveHeldBytes`, `Aioros:LiveHeldBytes`, 32 MiB by default) fit one answer of the view and not two, and a first stream that keeps the view's answer
- **When** a second stream opens and the view's text grows by one character, then the first stream ends and the text grows twice more
- **Then** the first stream sends a `delta`, replacing its base without counting it twice, and the second sends the whole answer in a `data` event, since the budget left it no base; once the first stream ended, its bytes are given back, so the second keeps the next answer and sends the last growth as a `delta`.

## Upload

### SSR-139: Pages with uploads post as multipart

- **Given** a compiled page that takes uploads
- **When** its document is written
- **Then** its form is `<form method="post" enctype="multipart/form-data" ...>`, so a post without the script carries the files (Rails' `form_with` turns multipart on for a file field); a page without uploads keeps a form without `enctype`; the plans file keeps the mark.

### SSR-140: Multipart posts hand their files to the engine

- **Given** a page post sent as `multipart/form-data` with a text field and a file
- **When** it is handled
- **Then** the engine receives the text field among the form's values and the file as a posted file with its field name, file name, content type, length and readable content; a file part whose file name is empty (an input with no file chosen) is not passed.

### SSR-141: Files over the limit are refused

- **Given** `SsrOptions.UploadLimit` (`Aioros:UploadLimit`, 10 MB by default)
- **When** a multipart post carries a file larger than the limit
- **Then** it is answered 413 and the engine is not called, while a file at the limit is passed (Blazor's `OpenReadStream(maxAllowedSize)`, ASP.NET Core's `MultipartBodyLengthLimit` per section); a cross-site multipart post is answered 403 before its body is read.

### SSR-498: An upload is kept under a name the file system takes, and a failed copy leaves nothing behind

- **Given** a page
- **When** a multipart post carries a file whose name is 300 characters long, and another post carries a readable file followed by one whose content cannot be read
- **Then** the first is answered as any upload, the engine receiving the file under its name cut to 120 bytes of UTF-8 with its extension kept, and the second fails without keeping the first file's copy: the post's temporary folder is removed whatever stops the copy, so a post that fails can never leave the visitor's files on the server's disk (finding M2 of the 2026-12-12 full security audit).

*Precedent: ASP.NET Core's form reader deletes the temporary files of a request when it ends, whether it succeeded or not (`FileBufferingReadStream`, `RegisterForDispose`).*

### SSR-444: A post that is not a form is refused

- **Given** a page
- **When** a post carries a body that is not a form (`text/xml`, as a scanner's XML-RPC probe, or no content type at all)
- **Then** it is answered 415 and the engine is not called, instead of throwing `Incorrect Content-Type` out of the page handler and answering 500; a form post (`application/x-www-form-urlencoded` or `multipart/form-data`) is handled as before.

*Precedent: ASP.NET Core's `[Consumes]` and minimal APIs' form binding answer 415 for a body of another media type.*

## Upload script

### SSR-142: Chosen files are posted as multipart

- **Given** a page in the browser with a file input in a label and a button
- **When** a file is chosen
- **Then** the label shows the chosen file's name (`data-chosen`)
- **When** the button is pressed
- **Then** the framework's script posts the form as `multipart/form-data` carrying the file and the button, and shows the answer; a form without a file input is still posted URL-encoded.

### SSR-251: A chosen file name is written in its name text

- **Given** a page holding a file input in a label whose name text is marked `data-aioros-file-name` (a themed file picker, BUTTONS-117; another label before it naming the input with `for`, as a form's `Label` does) and a second file input in a plain label
- **When** the visitor chooses `photo.png` in the first and `a.pdf` and `b.pdf` in the second
- **Then** the first's name text reads `photo.png` and its label shows no `::after` copy, and the second's label shows `a.pdf, b.pdf` after its text as before (`data-chosen`), with no request.

*Precedent: the browser's own file input showing the chosen file's name beside its button.*

## Prompt script


### SSR-655: A file input the answer marks empty forgets the visitor's choice

*Precedent: Avalonia's file picker shows its bound `File`, so a view model that sets it back to null after an import shows an empty picker; a browser keeps an input's files until `value` is set to an empty string (HTML's file upload state); found in the lab's StudioShell, whose picker kept showing the imported file's name.*

- **Given** a page holding a file input in a label whose name text is marked `data-aioros-file-name`, and a submit button whose first answer writes the input as it was and whose second marks it `data-empty`
- **When** the visitor chooses `notes.txt`, posts, and posts again
- **Then** after the first answer the input still holds `notes.txt` and the label names it; after the second the input holds no file, the label has no `data-chosen` and its name text reads the answer's `No file chosen`.

### SSR-656: A check box with a command presses its button as it changes

*Precedent: Avalonia's `CheckBox` runs its `Command` on a click (BUTTONS-144); HTML's `requestSubmit(submitter)` submits a form as that submitter would.*

- **Given** a check box followed by a hidden submit button marked `data-aioros-presses` whose value is `3|s1`
- **When** the visitor clicks the check box
- **Then** one post is sent, carrying `_btn=3|s1` and the check box's field checked.

### SSR-657: The focused field keeps the focus when an answer rewrites it

*Precedent: Avalonia keeps the focus on a control an update leaves in the window; morphdom and Phoenix LiveView restore the focused input and its selection after a patch replaces it; found in the lab's Folio, whose editor lost the focus when focus mode hid the side panels, so the next Ctrl+Shift+F went nowhere.*

- **Given** a page whose text field `q` sits in a `section` holding `hello world`, and a button whose answer writes the same field in a `div` instead
- **When** the visitor selects `world` in the field and the button is pressed while the focus stays in the field, as a key binding presses it
- **Then** after the answer the field the answer wrote has the focus and `world` selected.

### SSR-658: A focused field takes the value its answer wrote unless typed in since

*Precedent: Avalonia shows a text box's bound text as the view model sets it, focused or not; React's controlled inputs show their state after an update; Phoenix LiveView writes a focused input the server changed once its submit is acknowledged, and keeps what the user typed after the event was sent. Found in the lab's Folio, whose undo (a key binding run in the focused editor) set the text back on the server but not in the browser, and in Moontide, whose message box, sent with Enter and so still focused, kept the words it had sent, so a second Enter sent them again.*

- **Given** a focused text area written with `draft`, in which the visitor types ` x`, and a key binding's button whose first two answers write the text area with `draft` and whose third with `plain`
- **When** the button is pressed three times, the focus staying in the text area, the visitor typing ` y` while the second answer is held back
- **Then** after the first answer the text area reads `draft`: it still held exactly what its post sent, so it takes the value the answer wrote; after the second it reads `draft y`, since what the visitor typed after the post was sent is newer than the answer (SSR-318); after the third, which sent `draft y` and changed nothing since, it reads `plain`, still focused.

### SSR-154: A prompt is shown modal and its buttons answer it

- **Given** a page in the browser whose post answer holds a `<dialog open class="prompt">`
- **When** the answer is applied
- **Then**
  - The framework's script shows it as a modal dialog (`:modal`, the page behind it inert), and a button inside it posts the form with the `_prompt` field; the next answer, without the dialog, removes it.
  - Without JavaScript, the open dialog shows in place and its buttons post the same form.

### SSR-155: Notices are shown as popovers above a prompt

- **Given** a page in the browser whose post answer holds `<div popover="manual" class="notice">` elements
- **When** the answer is applied
- **Then** the framework's script shows each one (`:popover-open`, in the top layer, above an open prompt); a button inside a notice that carries the step that showed it (`data-replay`) posts the form with that step in `_prompt`, and a button inside a notice without it hides the notice without posting.

### SSR-197: A prompts escape and mask post its dismissal

- **Given** a page in the browser showing a prompt with a mask (`.pm`)
- **When** Escape is pressed
- **Then** the dialog stays open and the script posts the form with `_dismiss=escape` and the prompt's `_prompt`; when the mask is clicked, it posts `_dismiss=outside`; a click on the dialog's surface posts nothing; the answer replaces the page, removing the dialog when the engine closed it.

### SSR-236: An answer loaded before the script shows its overlays when the script starts

- **Given** a page whose answer to a post holds a `<dialog open class="prompt">` and `<div popover="manual" class="notice">` elements
- **When** the button is clicked before the framework's script has run (the script still loading, so the form posts natively) and the answer arrives as a whole document
- **Then** once the script starts it shows the prompt as a modal dialog and each notice as an open popover, as when it applies a post answer (SSR-154, SSR-155); a page that holds neither is unchanged.

*Precedent: Hotwire Turbo and htmx process the elements of a page loaded by a full navigation as they process a fetched one (Turbo's `connect` on every page load).*

### SSR-238: A notices button carries its step without the script

- **Given** a page whose notice holds an action button and the hidden `_notice` field naming that button's token and the step that showed the notice, in a browser with JavaScript disabled
- **When** the notice's button is pressed
- **Then** the native post reaches the engine with `_prompt` set to that step and the button's own `_btn`, and without `_notice`; when a button of the page is pressed instead, the post carries no `_prompt`.

*Precedent: HTML submits only the pressed button's name and value, so the fields a press needs beyond it travel as hidden inputs, as ASP.NET Web Forms' `__EVENTTARGET` and `__EVENTARGUMENT` do.*

### SSR-239: A page button pressed while a prompt is open carries no steps without the script

- **Given** a page with an open prompt whose hidden `_answers` field names the prompt's button tokens and field tokens beside its `_prompt` field, in a browser with JavaScript disabled
- **When** a button of the page outside the prompt is pressed
- **Then** the native post reaches the engine without `_prompt` and without `_answers`, so it runs only that button's command on a fresh page; when the prompt's own button is pressed, the post carries `_prompt`.

*Precedent: HTML's `<dialog>` shown without `showModal` leaves the page interactive and is not part of a submission from outside it in intent, and Web Forms scopes a postback's arguments to the control that raised it.*

### SSR-240: A page button pressed while a library dialog is open carries no steps without the script

- **Given** a page with a library dialog written open (`<dialog open data-aioros-modal>`, its state input and a `Save` button) whose answer carries the waiting command's `_prompt` replay and an `_answers` field naming `Save`'s token, in a browser with JavaScript disabled
- **When** a button of the page outside the dialog is pressed
- **Then** the native post reaches the engine without `_prompt` and `_answers`; when `Save` is pressed, it carries `_prompt`.

*Precedent: as SSR-239.*

### SSR-242: A popover written open stays open across answers

- **Given** a page whose popover is written open (`data-aioros-open`) holding a submit button
- **When** the button is clicked twice, each click posting and each answer writing the popover open again
- **Then** the popover is open after each answer: the script, which hides every popover before it reopens those written open, forgets what it opened of those still open, so an answer that writes one open as the last one did opens it again, while one the visitor closed stays closed (SSR-198).

## Plan miss

### SSR-152: Pages their plan cannot write are rendered by the engine

- **Given** a page whose cached plan throws a `PlanMissException` for a request's models (data unlike any the compiled page held)
- **When** the page is requested as a document, as the navigation script's dynamics (`X-Aioros-Plan` naming the plan's fingerprint) or by a post whose form the plan describes
- **Then** the answer is `200` with the document the engine renders for those models only to answer them, without compiling a plan (HTML, also for the dynamics request), the post's fields are bound and its command run by the engine, and the cached plan stays and still answers the next request it can write without the engine, as Next.js answers a static page that meets a dynamic API by rendering it dynamically.

### SSR-445: A request the engine answers because its plan missed is observable

- **Given** a page whose cached plan throws a `PlanMissException` for a request's models (SSR-152), and a host with logging and metrics
- **When** the page is requested with models its plan writes, then with models it cannot write, then with models it writes again
- **Then** only the request the engine answers because the plan missed is recorded as a miss: a warning `PlanMissed` (category `Aioros.Pages.PlanMisses`) names the route and the plan's reason, led by the place in the XAML of the slot that missed when the plan knows it (`Pages/inbox/Page.axaml(4,8): /inbox is answered by the engine (page): an unknown title`, ENGINE-881), and the `aioros.page.plan_miss` counter of the `Aioros.Pages` meter (`PlanMisses.MeterName`, `PlanMisses.CounterName`) is incremented once with the reason `plan-miss` (`aioros.reason`), tagged with the route (`aioros.route`) and the answer (`aioros.answer`: `page`, `post` or `live`), so a test reads it with a `MeterListener` and a dashboard follows it, as Next.js names a page that bails out of static rendering.

### SSR-480: Every request the engine answers records why it left the plan

- **Given** a page whose plan the engine compiles on its first request, with a described text field, an optional undescribed field and a button whose command the generator did not prove runs off Avalonia's thread, Avalonia owning commands; and a page whose compile fails
- **When** the first page is requested twice, then posted pressing the button, posted pressing it on a page whose models use Avalonia, posted carrying the undescribed field and posted carrying a file; and the second page is requested twice
- **Then** the `aioros.page.plan_miss` counter is incremented once per engine answer, tagged `aioros.reason` with `not-precompiled`, `command-not-proven`, `command-not-proven`, `undescribed-field`, `file-post`, `not-precompiled` and `no-plan` in that order (the reasons are `PlanMisses`' constants, `left-to-engine`, `notices`, `prompt`, `unproven-locals`, `unrestored-state`, `unbound-field`, `engine-shown-field`, `design` and `reloaded` among them), and the request the plan answers records nothing, so production shows which cause sends a route to the engine without a private build; a post the plan refuses is also logged at debug level (`LeftThePlan`, category `Aioros.Pages.PlanMisses`) with the plan's refusal, which names the fields (`undescribed-field`: `fields it holds no description of: f1`).

### SSR-481: The off-plan log writes a line per page request

- **Given** an app whose `SsrOptions.OffPlanLog` names a file (by default the `AIOROS_OFFPLAN_LOG` environment variable), on a fake `TimeProvider`
- **When** a page is requested twice, its plan compiled by the first, then posted with a field the plan does not describe, and the app stops
- **Then** the file holds one tab-separated line per request, in order: the page's route template, method, `engine` or `plan`, the reason (`-` for the plan), elapsed milliseconds (`0.0`) and status: `/inbox GET engine not-precompiled`, `/inbox GET plan -`, `/inbox POST engine undescribed-field f1` (the field SSR-1017 names); the lines are written by one reader of a bounded channel (4096 lines, the newest dropped when full), never by the requests, and an app with no file writes none.

### SSR-492: An off-plan log that cannot be written warns once and writes nothing

- **Given** an app whose `SsrOptions.OffPlanLog` names a file in a directory that does not exist
- **When** a page is requested three times and the app stops
- **Then** one warning `OffPlanLogFailed` (category `Aioros.Pages.PlanMisses`) names the path, the log takes no more lines from then on, so a path that cannot be written never grows the process's memory, nothing throws when the app stops, and no file or directory is created (finding L1 of the 2026-12-12 security delta audit).

### SSR-493: The off-plan log writes the route template to a file only its owner reads

- **Given** an app with an off-plan log and a page whose route is `/posts/{slug}`
- **When** the page is requested at a path whose decoded value holds a newline and tabs (`/posts/x%0A/admin%09POST%09engine`)
- **Then** the file holds exactly one line, whose first column is the route template `/posts/{slug}`, so neither a visitor's characters nor a route parameter that is a capability (`/reset/{token}`) reach the file; where the system has Unix file modes the file is created readable and writable by its owner only (`0600`) (finding L2).

### SSR-1017: The off-plan log names what of a request left the plan

*Precedent: Next.js names the page and the dynamic API that made it leave static rendering, and the plan's own miss warning names the XAML place (SSR-445); the off-plan crawl of the 0.1.0-preview.19 release counted 415 posts answered by the engine by reason alone, and finding which field of which page each reason stood for took a bisection per page. As SSR-493 keeps a visitor's characters out of the file, the names are made of field ids, button numbers and XAML places only.*

- **Given** an app with an off-plan log, a page whose plan misses for one model at `Pages/inbox/Page.axaml(4,8)` and describes its first field but not its second (`f1`)
- **When** the page is requested for the model it learned, then for the other model, then posted with the second field, then posted with it named as the field that changed (`_chg=1`), a made-up field whose name holds a tab, a newline and `<b>`, and the press of a button posted as `3|go`
- **Then** each engine line carries a seventh column naming what left the plan: `Page.axaml(4,8)` for the miss, `f1` for the undescribed field, and `f1 3|` for the last post, the refused field and the pressed button's number and no character of the made-up name; the names are only field ids, button numbers and XAML places, at most eight; the plan's line and a line with nothing to name keep their six columns.

### SSR-482: A visitor who leaves mid-answer gets no byte past its length

- **Given** a page answered by its plan, written to a connection whose visitor leaves (`RequestAborted` cancelled) during the first write
- **When** the handler finishes the answer and the response completes
- **Then** nothing throws and the connection is given exactly the declared `Content-Length`: the answer's writes and flush do not take `RequestAborted`, since a flush cancelled midway leaves its segments to be written again when the response completes (Kestrel's "Response Content-Length mismatch: too many bytes written").

## Static file

### SSR-165: Static files win over parameterized pages

- **Given** a web root holding `ports/semi.png` and a page route `/ports/{app}` mapped after the static files
- **When** `/ports/semi.png` is requested
- **Then** the file is answered (`200`, `image/png`, its bytes) and the page is not rendered
- **When** `/ports/semi` or `/ports/v1.2` (a dotted value with no file behind it) is requested
- **Then**
  - The page answers `200`.
  - A parameterized page never shadows an existing file of the web root, as in Next.js, which checks `public` files before dynamic routes; the file test runs only for a path whose last segment holds a dot, as ASP.NET Core's `nonfile` constraint on `MapFallback`, so an ordinary page request costs no file system lookup.

## Layout post script

### SSR-172: An engine post answer keeps the layout

- **Given** a page inside a layout (the page region marked inside the layout's markup) whose field marked `data-change` is not described by the plan, so its posts go through the engine
- **When** a visitor changes the field in a browser
- **Then** the framework's script posts it with the layout's signature and shows the answer, the page alone inside the kept layout (`X-Aioros-Partial`), in place: the layout's navigation is still there, the page shows what the post changed, and the document was not reloaded.

*Precedent: Turbo Drive and React Router, which swap the outlet and keep the layout for a form's answer as for a navigation.*

### SSR-173: A planned post answer keeps the layout

- **Given** the page of SSR-172 with its field described by the plan, so its posts are bound through the plan
- **When** a visitor changes the field in a browser
- **Then** the answer (the page's dynamics, or the page alone inside its layout) is shown in place with the layout kept, the change shown and no reload.

### SSR-971: A navigation after a post that changed the layout brings the layout as the server renders it

*Precedent: SSR-172 keeps a layout only while it renders the same; the desktop builds the layout's view model anew on each navigation (`DesktopNavigator`), so a layout a post changed is shown as its new model draws it on the next page. Found in the lab's Bib, whose layout turned dark on a runner's page by a post answered with the page's dynamics kept its dark look and its pressed toggle after "← All results", with the results drawn light inside it, while the desktop showed the whole window light.*

- **Given** two pages inside one layout whose element shows the model's `Dark`, both planned, and a field that posts it
- **When** a visitor posts `Dark` on, answered with the page's dynamics, then follows the link to the second page, whose fresh model is not dark
- **Then** the dynamics answer names the layouts' new signature (`X-Aioros-Layout`), the navigation is answered with the whole body rather than the page alone (no `X-Aioros-Partial`), and the layout shows `Dark` off, as the server renders it.

### SSR-180: A page answer keeps the pages own elements

- **Given** a page inside a layout
- **When** a post is answered with the page alone inside the kept layout (`X-Aioros-Partial`)
- **Then** the script morphs the page region keeping its own markers (`<!--p-->`, `<!--/p-->`), so the page's elements both renders share are the same nodes as before (a mark set on the page's title before the post is still on it after), where they used to be replaced, losing their state and replaying their CSS animations.

### SSR-538: An answer that adds or removes items keeps the items it had

*Precedent: React's and Vue's keyed reconciliation and morphdom's and idiomorph's matching, which keep the elements a new list shares with the old one and insert or remove only the others, so a row added at the top of a feed is the one that enters (Mission Control's flight events, an `ObservableCollection.Insert(0, item)` whose rows play an entrance animation).*

- **Given** a page in Chromium holding a list of three rows (`B`, `C`, `D`) whose class plays a CSS animation when a row is created, each row marked by a script property
- **When** an answer gives the list a new first row (`A`, `B`, `C`, `D`), then one inserted in the middle (`A`, `B`, `X`, `C`, `D`), then one fewer (`A`, `X`, `C`, `D`)
- **Then** after the first answer the first row is a new element showing `A`, the only row playing the animation, and the three others are the marked elements still showing `B`, `C` and `D`; after the second the new element is the third, showing `X`, between the kept `B` and `C`; after the third the element of `B` is gone and the others are kept; an answer that changes a row's content as it adds one still morphs every row by its place, as before.

## Slot answer

### SSR-167: A post that changed only its slot is answered with the region

- **Given** a reusable page whose plan writes a slot region (a slot renderer's range field and command button between the region's marks) beside content outside it
- **When** the document is answered
- **Then** its head carries `aioros-slots` with each region's hash of the body outside it, and a dynamics answer carries the same hashes in `X-Aioros-Slots`
- **When** the navigation script posts, with the hashes it holds, a change of the region's field or a press of its button, and the post changed nothing outside the region
- **Then** the answer is `text/html` marked `X-Aioros-Slot: 0` with the hashes of the new body, whose body is only the region's content, the same bytes as between the region's marks in the page rendered from the same models, and less than a tenth of the whole page's answer.

*Precedent: Turbo Frames (a form inside a frame replaces that frame alone); LiveView's diff of one component; HTTP's entity tags, which tell whether what a client holds is still current.*

### SSR-168: A post that reached beyond its slot is answered whole

- **Given** the page of SSR-167
- **When** the posted command also changed content outside the region, or the post carries stale hashes, or comes without the script, or its changed field is outside every region
- **Then** the whole page is answered (the document, or the dynamics with the new body's hashes for a client holding the template), never the region alone.

### SSR-196: A dynamics answer to a post names its regions with the nonce its hashes carry

- **Given** a page with slot regions whose script holds its plan
- **When** a post carries no slot hashes (a live `views` push dropped them, SSR-182) and is answered with the page's dynamics
- **Then** the regions' marks in the dynamics carry the same nonce as the hashes the answer sends (`X-Aioros-Slots: {nonce}:…`), so the script finds the regions by that nonce and answers the next post with its region instead of reloading the page, which lost what the posts had set.

*Precedent: the hydration markers a framework tracks itself (React's, Leptos'), which a render and its patches must name alike.*

## Slot script

### SSR-169: The script shows a slots region in place

- **Given** a page with a slot region in a browser
- **When** the visitor changes the region's range field
- **Then** the framework's script posts the page's slot hashes, shows the region's answer in place (an element outside the region keeps a mark set on it, the region shows the new value, and the region's own elements are the same nodes from its first answer, with marks set on them kept and the focused range field still focused, as the answer is morphed between the region's own markers `<!--s-->` and `<!--/s-->`, which the answer itself does not carry) and keeps the answer's hashes, so a second change is answered with the region again
- **When** the visitor presses a submit button that carries a field's name and `data-change` (a choice's option)
- **Then** the script posts the form with `_chg` naming that field and the button's value.

### SSR-182: The script drops its slot hashes when it patches the page without new ones

- **Given** a page with a slot region whose hashes the framework's script holds (`aioros-slots`)
- **When** the script changes the page from an answer that carries no hashes (a live push of the page's body, a live `views` event, or a view region answer to a post)
- **Then** it drops the hashes it holds, so the next post of the region's field carries no `X-Aioros-Slots` and is answered with the whole page, never with the region alone proven against a page the browser no longer shows.

### SSR-185: Content cannot imitate a slot region

- **Given** a page whose body holds, beside a slot region, markup from a raw value that imitates one (an element carrying `data-aioros-slot` before the region, and the region's comment marks `<!--s-->`/`<!--/s-->` after it)
- **When** the visitor changes the region's range field in a browser
- **Then** the post is answered with the framework's region alone (`X-Aioros-Slot: 0`) and the script shows it in the framework's region element, the imitation untouched and the document not reloaded: the server takes the regions from where its region nodes wrote them during the render (never by scanning the body), and the region's element carries the render's nonce (`data-aioros-slot="{nonce}"`, also the first part of `aioros-slots`, `{nonce}:{hashes}`), which the script finds the region by and content cannot know.

*Precedent: React's and Leptos' hydration markers, which the framework writes and tracks itself rather than finding in content; a CSP nonce, which marks the page's own scripts.*

## Theme script

### SSR-174: A theme link switches in place

- **Given** a page rendered in the light theme with a link to `/theme/dark`
- **When** a visitor clicks the link in a browser running the framework's script
- **Then** the script fetches the link as a navigation without the plan and layout signatures, so the whole document is answered in the new theme through the switch's redirect, and morphs it in place: the theme cookie is `dark`, the root's `color-scheme` is `dark`, the document was not reloaded, an element present in both renders is the same node (so a library's kept elements replay no enter animation), and the address stays the page's; hovering the link never fetches it ahead (a prefetch would switch the theme).

*Precedent: Turbo Drive, which follows a link's redirect inside its fetch and renders the final page in place; Turbo 8's morphing page refresh, which keeps the elements both renders share.*

### SSR-175: Without JavaScript a theme link reloads the page

- **Given** the page of SSR-174 in a browser with JavaScript disabled
- **When** the visitor clicks the link to `/theme/dark`
- **Then** the browser follows the switch's redirect natively and shows the page reloaded in the dark theme.

### SSR-177: The script fixes the system theme without a hint

- **Given** a visitor whose theme cookie is `system` in a browser whose color scheme is dark and that sends no color-scheme hint
- **When** a page rendered with the light plan loads
- **Then** the framework's script stores `theme-system=dark` (path `/`, a year, `SameSite=Lax`) and fetches the page once more as a navigation without the plan and layout signatures, which shows it with the dark plan in place, without reloading the document
- **When** the device's scheme then changes to light while the page is open
- **Then** the cookie becomes `theme-system=light` and the page is fetched once more and shown with the light plan.

### SSR-178: The script leaves a matching theme alone

- **Given** a visitor whose theme cookie is `system` and a page already rendered in the variant the device's color scheme asks for
- **When** it loads
- **Then** the script makes no extra request
- **When** a visitor who chose `light` on a dark device, when the page loads
- **Then** the script makes no extra request either and only keeps `theme-system` current (`dark`).

## Live query script

### SSR-179: A navigation answered with dynamics reopens the live stream with its query

- **Given** a live page whose loader reads a query parameter (`/inbox?app=a`)
- **When** the script navigates to the same page with another value (`/inbox?app=b`) and the answer is the page's dynamics (the plan unchanged)
- **Then** the live stream is opened again with the new query (`/inbox/live?app=b&plan=…`) and the old one closed, so the next push shows the region of `app=b`, not of `app=a`; a post answered with dynamics after a redirect to the same page with a new query does the same, and an answer that leaves the address as it was keeps the stream open.

## Stand in navigation script

### SSR-181: A navigation to a document without the form loads it whole

- **Given** a page in a browser running the framework's script and a link to a page whose answer is a document without the framework's form (a native-only page's stand-in)
- **When** the visitor clicks the link
- **Then** the script loads the link's address as a whole document: the address, the title and the content are the stand-in's, the old page's script state is gone, and no script error is raised (the title is never changed on a page the script then leaves as it was).

*Precedent: Turbo Drive, which reloads the whole page when an answer is not one it can render in place (a missing or different tracked `<head>`, `turbo-visit-control: reload`); React Router's `reloadDocument`.*

## Proxied request

### SSR-184: A proxys forwarded scheme keeps the theme cookie secure

- **Given** an app behind a TLS-terminating reverse proxy, which reaches it over plain HTTP with `X-Forwarded-Proto: https`
- **When** `/theme/dark` is requested through a proxy on the loopback address (the proxies the framework trusts by default, ASP.NET Core's `KnownProxies`)
- **Then** the request is handled as HTTPS (its scheme is `https`, from the forwarded headers the framework applies) and the theme cookie is marked `secure`
- **When** it comes from a proxy the app does not trust
- **Then** the scheme stays `http` but the cookie is still marked `secure`, as the forwarded scheme can only make a cookie stricter; a plain HTTP request without the header (a LAN address) still gets a cookie without `secure` (SSR-171).

*Precedent: ASP.NET Core's forwarded headers middleware (`UseForwardedHeaders`, trusting loopback proxies unless configured otherwise, and every proxy under its `ASPNETCORE_FORWARDEDHEADERS_ENABLED` switch).*

## Live value script

### SSR-186: An answer sets the live values of the inputs it changes

- **Given** a page with two range fields marked `data-change` and a text field, in a browser
- **When** the visitor moves the second range (the input becomes dirty, so its `value` property no longer follows its attribute) and the post's answer writes it
- **Then** moves the first range past what the server accepts while typing a draft in the text field, focused, and the answer writes the first range clamped and the second one moved by the server, then the script sets each input's live value from the answer (`value`, and `checked` and `selected` for boxes, radios and options), so the ranges show and post the server's values (`4` and `2`), while the focused text field, which the answer writes with the draft its post sent, keeps the draft; text fields are synced only from a post's answer, never from a live push or a navigation in place over unsaved typing they did not post.

*Precedent: morphdom's and Idiomorph's special handling of form elements (`value`, `checked`, `selected` set as properties, the focused input left alone unless told otherwise).*

## Stream cache script

### SSR-188: Streams close when the page goes into the back forward cache

- **Given** a live page in development (the framework's live stream and the development stream open) in Chromium with its back/forward cache on
- **When** the visitor loads another page as a whole document
- **Then** both streams of the page left are closed (the server sees each request end), so a page kept in the back/forward cache holds none of the browser's connections to the host (HTTP/1.1 allows six), and when the visitor goes back the live stream is opened again.

*Precedent: web.dev's back/forward cache guidance (close connections on `pagehide`, reopen on `pageshow` when `persisted`); Turbo's and Vite's dev clients, which close their sockets on `pagehide`.*

## Queued change script

### SSR-191: Changes made while a post is in flight are kept and posted once after its answer

- **Given** a page with a range field marked `data-change` at `20` whose post the server is still answering, in a browser
- **When** the visitor presses ArrowLeft five times in a row (the first press posts `19`, the four others change the input while that post is in flight)
- **Then** no change is lost and none overwritten: the answer to the first post leaves the input the visitor changed since that post was sent at its live value (`15`, not the server's `19`), and the script then sends one more post with the form's latest values naming that field in `_chg`, so the server ends at `15` after at most two posts and the input shows `15`; only one post is in flight at a time, the fields changed meanwhile are posted in the order they first changed, each naming its own field, and a field the visitor did not change again is still set from each answer.

*Precedent: LiveView, which ignores the server's value for an input changed since the event was pushed and sends the next change once the previous one is acknowledged (`phx-change` with its pending-ack refs).*

### SSR-902: A choice a page's script gives a value while a post is in flight is posted with that value

*Precedent: a radio's or a check box's value is its `value` attribute, so a morph that writes the answer's attributes overwrites what the page's script gave it, where Idiomorph's `ignoreActiveValue` and LiveView's pending-ack refs leave a field the visitor changed since the event was sent as it is (SSR-191 keeps the checked state). Found in the lab's Gridlock, whose grid posts the current cell as its row radio's value (`row,column`): a Down pressed while the click's post was answered was posted as the bare row the answer wrote, so the name box stayed on C2.*

- **Given** a page with a radio group marked `data-change` whose values the server writes as `a`, `b` and `c`, whose post the server is still answering, in a browser
- **When** the page's script checks the second radio with the value `b,1` and raises its change, then, while that post is in flight, checks the third with the value `c,2` and raises its change
- **Then** the posts carry `b,1` and then `c,2`, and once no post is pending the radios hold the values the last answer wrote.

## Page style

### SSR-193: Keyed styles are written once in the head

- **Given** the page of RENDERING-28
- **When** it is answered as a document, a navigation answer, the page inside its kept layout, or dynamics for a script that holds its template
- **Then** the keyed rule sets are written once each in the document's head as `<style data-css data-aioros-style="{key}:{hash}">` (the hash naming the rule set's content; `</` written `<\/` so a rule set cannot close the element), or, for dynamics, in the answer's `s` member, and never in the body, so three charts sharing `sync-a` carry its rules once.

*Precedent: styled-components' server-side style collection (`ServerStyleSheet`) written into the head; Next.js, which hoists the styles a page's components need into its head.*

### SSR-195: A live stream sends a keyed style only in a version it has not sent

- **Given** the page of RENDERING-28 streamed live
- **When** its model changes three times, the second change contributing a new version of `sync-a`
- **Then** the first push carries every keyed rule set, the second only the new `sync-a`, and the third none (a body or `views` push preceded by the style elements, dynamics in their `s` member): each connection remembers the version of each key it last sent, as it remembers the page's style sheet.

*Precedent: LiveView, whose diffs carry only the parts the client does not hold; Turbo 8's morphing refreshes.*

### SSR-257: A live stream sends a keyed style again in the version it replaced

- **Given** the page of SSR-195 streamed live
- **When** its model changes so that `sync-a` goes from its first version to a second and back to the first (Aioros.Cosmo's streamed code block, whose lines' rule set changes with the lines shown)
- **Then** the push that brings the first version back carries it again: the browser's script holds one version of a key and replaced the first by the second, so a connection remembers the version of each key it last sent, not every version it has sent.

## Page style script

### SSR-194: A region answer carries a keyed style only when the page lacks it

- **Given** the page of RENDERING-28 in Chromium, whose charts also write a range field
- **When** the visitor moves one chart's range and the post is answered with that chart's region
- **Then** the script's post names the rule sets the page holds (`X-Aioros-Styles: {key}:{hash} …`), and the region answer carries a keyed rule set only when the page does not hold it in that version: moving the range so that the renderer contributes the same `sync-a` answers the region alone without it, while a move that changes `sync-a` (or contributes a new key) answers the region preceded by the new `<style data-aioros-style>`, which the script moves into the head in place of the one with the same key, so the rules apply and the region holds no style element.

*Precedent: Turbo Streams and LiveView, whose partial answers carry only what changed; styled-components' client registry, which inserts a rule set only when its hash is new.*

## Open popover script

### SSR-198: Marked popovers follow their open state

- **Given** a page in Chromium whose flyout popover carries `data-aioros-open` (a flyout open when the page was written, ENGINE-221)
- **When** the page loads
- **Then** the popover is open; when the visitor closes it and a post's answer keeps the attribute, it stays closed; when an answer drops the attribute and a later one brings it back, it is closed and then open again, as the bound open state changed on the server.

### SSR-268: A planned answer resets the open popovers

- **Given** a page whose post is answered from its plan with dynamics (JSON, the plan's fingerprint matching), while a popover the visitor opened in the browser is open and a manual one the page marks open (`data-aioros-open`) is shown
- **When** the answer is applied
- **Then** the visitor's popover is closed and the marked one open, as SSR-198 does for an answer in HTML.Cosmo's navigation menu, whose link closed its menu while the engine answered and stayed open once step A answered it from the plan.

### SSR-975: A kept popover whose anchor the answer hid stays where it was

- **Given** a page in Chromium whose open popover is anchored to a button (`position-anchor`, the button's `anchor-name`)
- **When** a post's answer keeps the popover open (`data-aioros-open`) but no longer shows its anchor, as a flyout a command kept open while hiding its opener (NAVIGATION-98)
- **Then** the popover stays open at the place it had before the post, as Avalonia's popup keeps its position while its target is hidden; an answer that still shows the anchor leaves the popover to the anchor.

### SSR-976: A tool tip a press hid stays hidden through the post's answer

- **Given** a page in Chromium with the overlay module whose submit button carries a tool tip (`.tip`, `data-aioros-overlay`), shown while the pointer rests on it
- **When** the button is clicked, which hides the tip (OVERLAY-08), and the post's answer writes the same button and tip again while the pointer stays
- **Then** the tip is still hidden, as Avalonia's `ToolTipService` reopens a tip only when the pointer comes to another control (Avalonia 12.2.1 `src/Avalonia.Controls/ToolTipService.cs:96-102`, `Update` at `:114`); once the pointer leaves and comes back, it shows again.

## Instant answer script

A press of a button whose command only changes the view (GENERATOR-736) is warmed up while the pointer is down or over it, and shown on the frame after the click; the post still decides. Precedents: Next.js `<Link>` and Turbo prefetch what a press will show before it commits, and only for requests with no effect (`GET`); InstantClick starts on `mousedown`/`touchstart` and commits nothing before the release; Phoenix LiveView's JS commands change the page before the server answers; React's `useOptimistic` and TanStack Query keep an optimistic state over the updates that arrive under it and drop it for the server's answer; Avalonia's `Button` activates on release (`ClickMode.Release`).

### SSR-977: A warm-up answers what a view-only command changes and changes nothing kept

- **Given** a live page in Chromium whose plan has a list of 30 chat rows, each a button whose command (`OpenCommand`, listed in `ViewCommands`) opens that chat, after its stream pushed the page's dynamics once
- **When** the pointer goes down on a row's button and stays down
- **Then** one post marked `X-Aioros-Instant: 1` is sent and answered `200` with `application/json` holding `p`, the paths and values that change in the page's dynamics, among them the open chat's title; the model the live connection holds still has no chat open, its command ran on a copy alone, the page shows no change and the stream pushes nothing for it.

### SSR-978: A warm-up of anything else is answered with no content

- **Given** the page of SSR-977
- **When** the script posts a warm-up for a button whose command is not listed in `ViewCommands` (a data command), for a view-only button whose command cannot execute, and for a button the page does not hold
- **Then** each is answered `204` with nothing run on any model, so the click is posted and shown as before.

### SSR-979: A click on a warmed view-only button shows its answer before the post's answer

- **Given** the page of SSR-977, a row's warm-up answered, and the click's post held on its way to the server
- **When** the row is clicked
- **Then** before the post is answered the page shows the chat open with its title, as the warm-up's patch applied over the dynamics last shown; once the post is answered with the same page, nothing in the body changes again (no mutation), and the post carried the snapshot the page had before the click.

### SSR-980: A prediction a live update or the server overrides is replaced once, with no step back

- **Given** the page of SSR-979 with the row's prediction shown and its post held, its frames recorded one by one (`requestAnimationFrame`)
- **When** a live update renames that chat and is pushed before the post is answered, then the post is answered
- **Then** every frame from the click on shows the chat open: the push keeps the prediction over its dynamics, the title changes once, from the predicted to the server's, and no frame shows the chat closed again or the list as it was before the click.

### SSR-981: A second press while a post is in flight waits for its answer

- **Given** the page of SSR-979 with the row's prediction shown and its post held
- **When** the back button, also view-only, is clicked before the answer
- **Then** no second post is sent until the first is answered; then the back press is posted and the chat closes, and the recorded frames go from closed to open to closed, never back to open.

### SSR-982: A swipe across the rows runs no command

- **Given** the page of SSR-977 on a touch screen
- **When** a finger goes down on a row at the bottom of the screen and moves up across the rows to the top, scrolling the list, before it lifts
- **Then** no post presses a button (at most one warm-up is sent, for the row the finger went down on), the page opens no chat and its address does not change, as a native button activates only on a release without travel.

### SSR-983: A data command is shown when its post is answered

- **Given** the page of SSR-977
- **When** the pointer goes down on the save button, whose command is not view-only, and it is clicked while its post is held
- **Then** no warm-up is sent and the page does not change until the post is answered, which shows the saved count.

### SSR-984: An open popover whose anchor the prediction hides stays where it was

*Found in the lab's Claim: its confirmation flyout stays open after "Yes, hand it over" (NAVIGATION-98), whose view-only command hides the panel holding the flyout's button. The prediction hid the button before the post noted where open popovers were, so the flyout fell back to the page's corner, where the post's answer (SSR-975) keeps it where it was.*

- **Given** the page of SSR-977 with an open popover anchored to a button shown only while no chat is open
- **When** a warmed chat row is clicked while its post is held, and the post is then answered
- **Then** the popover is open where it was before the click on the frame the prediction is shown, and still there once the post is answered.

### SSR-985: A hover warms a button only once the pointer rests on it

*A warm-up runs the app's code on the server for a hover, so a pointer passing over buttons must not run it. instant.page, InstantClick's successor, preloads a link once the mouse has rested on it for 65 ms (`_delayOnHover = 65`, `data-instant-intensity`) and drops the timer on `mouseout`; Turbo's handbook waits 100 ms after the hover before prefetching. A pointer going down still warms at once, as both preload on `mousedown` and `touchstart`.*

- **Given** the page of SSR-977, its timers run by the test
- **When** the mouse rests 64 ms on a chat row and leaves it for a paragraph, rests 64 ms on a second row and moves to a third, where it rests 65 ms
- **Then** one warm-up is sent, for the third row, and it is answered with its patch; the server saw no other.

### SSR-986: A hover sweep across the rows runs at most one warm-up

- **Given** the page of SSR-977 tall enough to show its 30 rows, its timers run by the test
- **When** the mouse sweeps down across the 30 rows, 20 ms on each, and rests on the last
- **Then** the server sees a single warm-up, for the last row, instead of one per row.

### SSR-987: A newer warm-up cancels the one still in flight

- **Given** the page of SSR-977, its timers run by the test, with the warm-up of one row held on its way to the server
- **When** the mouse rests on that row, then on a second row
- **Then** the first warm-up's request is aborted by the browser and the second is sent and answered, so a visitor's browser has at most one warm-up in flight, as Turbo cancels the prefetch of a link the pointer left.

### SSR-988: A visitor's newer warm-up cancels the one the server still runs

- **Given** the server's warm-up gate (`WarmUpGate`), which keys a warm-up by its visitor: the signed-in user, the browser's visitor cookie, or else its address
- **When** a visitor's warm-up runs, another visitor's starts, and the first visitor starts a second
- **Then** the first visitor's first warm-up is cancelled (it is answered `204`), the second runs, and the other visitor's is not cancelled, so a visitor runs at most one warm-up at a time.

### SSR-989: A visitor starts a bounded number of warm-ups each second

- **Given** the server's warm-up gate, timed by a fake `TimeProvider`
- **When** a visitor starts 9 warm-ups in the same second, another visitor starts one, 4,096 visitors are warming up at once, and the second passes
- **Then** the first 8 are let run and the ninth is refused (answered `429`, and the click posts as before), the other visitor's runs, no new visitor is let in while 4,096 are kept, the visitor is let in again once the second has passed, and the visitors whose second passed and that run nothing are dropped to make room.

### SSR-1010: Made-up visitors that run nothing keep no visitor out

*The visitor cookie is a random value the browser sends back, not a seal, so a client can make up a new one for every request; a flood of them must not fill the gate and refuse every other visitor's warm-ups while none of them runs anything (delta audit of 2027-01-01, L1).*

- **Given** the server's warm-up gate, timed by a fake `TimeProvider`, where a visitor started 8 warm-ups and 4,095 other visitors each started one that ended, all in the same second
- **When** the first visitor starts a ninth, a visitor the gate does not keep starts one, and one of the 4,095 starts a second, all in that second
- **Then** the ninth is refused as before, and the new visitor's and the second one run: while the gate is full and no kept visitor's second has passed, the idle visitor that started first is dropped to make room, and a kept visitor's own count is never reset that way.

## Delayed change script

### SSR-199: A text field with a delay is posted once the visitor pauses

- **Given** a page with a text field marked `data-change data-delay="300"` (a text box with `a:Web.Delay="300"` or a binding `Delay` of 300 ms, TEXT-41) in Chromium, its timers driven by Playwright's clock
- **When** the visitor types `a`, `b` and `c` 100 ms apart
- **Then** nothing is posted until 300 ms after the last keystroke, then one post with `_chg` naming the field and its value `abc`
- **When** the visitor types `d` while that post is in flight
- **Then** the answer leaves the focused field at `abcd`, and one more post is sent 300 ms after that keystroke; leaving the field posts nothing more.

*Precedent: LiveView's `phx-debounce`, which leaves an input the visitor is typing in alone and sends its value once the visitor pauses.*

## Flag script

### SSR-211: Flags switch in the browser and survive an answer

- **Given** a page holding a panel marked `data-aioros-flag="IsOpen" data-aioros-on` whose side's rules give it 240 px under the mark and 48 px without (as ENGINE-238 writes them), with a button `data-aioros-flips="IsOpen" aria-expanded="true"` inside it, and a second panel with the same flag off and its own button
- **When** the first button is clicked
- **Then** the flag module (loaded because the page holds a flipping button) removes the first panel's mark with no request, its side measures 48 px and its button says `aria-expanded="false"`, while the second panel keeps its state; clicked again, the side measures 240 px; and when a post's answer morphs the page with the panel marked, a panel switched off in the browser stays off.

*Precedent: shadcn/ui's `SidebarProvider` (`toggleSidebar` switching `data-state` on the client), the WAI-ARIA disclosure pattern.*

### SSR-227: Bound flags are posted when switched

- **Given** a page in Chromium holding a library panel marked `data-aioros-flag="IsOpen" data-aioros-on data-change` with its hidden check box checked and a flipping button
- **When** the visitor clicks the button
- **Then** the check box follows the mark (unchecked) and the change is posted (`_chg` naming the check box, which the post leaves out); a second click checks it and posts it again; a flagged panel without `data-change` posts nothing (SSR-211).

### SSR-228: Flags keep their state in their cookie

- **Given** a library panel whose flag names a cookie (`data-aioros-cookie="sidebar_state"`)
- **When** its flipping button switches it in the browser
- **Then** the flag module writes the cookie with the panel's new state, `sidebar_state=false` then `sidebar_state=true`, for the whole site (`path=/`) and seven days (`max-age=604800`), as shadcn/ui's sidebar writes it; a panel without the mark writes none.

### SSR-229: Flags open their sheet below their breakpoint

- **Given** a flagged panel with `data-aioros-breakpoint="600"` holding a `<dialog data-aioros-sheet>` with a mask that flips the panel, and its trigger outside the sheet
- **When** the viewport is 390 px wide and the trigger is clicked
- **Then**
  - The sheet opens as a modal dialog (`showModal`: the page behind it inert, the focus inside it) without switching the panel's mark, writing its cookie or posting, and the trigger says `aria-expanded="true"`
  - Escape closes it, and so does a click on the mask; when the viewport is wide, the trigger switches the panel's mark as before and the sheet stays closed; and a sheet open when the viewport widens past the breakpoint is closed.

### SSR-443: A flag's trigger says its sheet is closed below its breakpoint

- **Given** the flagged panel of SSR-229, on (`data-aioros-on`), its trigger written with `aria-expanded="true"` from the panel's flag
- **When** the page loads in a viewport 390 px wide, and again when a post answers it with the same markup
- **Then** the trigger says `aria-expanded="false"`, since below the breakpoint it controls the sheet, which is closed; when the viewport widens past the breakpoint it says `"true"` again, following the panel's mark, and when it narrows again `"false"`.

### SSR-509: A flag's sheet leaves the top layer when an answer replaces the whole page

- **Given** the flagged panel of SSR-229 in a page without a layout, in a viewport 390 px wide, its sheet opened by the trigger (`showModal`) and holding a link to the same page at another address (`?f=a`)
- **When** the link is clicked and the answer replaces the whole form, its markup writing the sheet without `open`
- **Then** the sheet is closed and out of the top layer (`open` false and not `:modal`), the page behind it is no longer inert (the trigger is the element at its own center), the sheet's `close` event fires once and the trigger says `aria-expanded="false"`; a click on the trigger opens the sheet again.

*Precedent: the HTML specification, where removing a modal dialog's `open` attribute hides it but leaves it in the top layer and the document blocked, while `close()` removes it from the top layer and fires `close`; shadcn's sidebar closes its mobile sheet when a menu link is followed (`setOpenMobile(false)`). Issue #215.*

### SSR-510: A flag's sheet stays open when a post answers its page

- **Given** the flagged panel of SSR-229 in a page without a layout, in a viewport 390 px wide, its sheet opened by the trigger (`showModal`) and holding a button that posts
- **When** the button is clicked and the answer, at the same address, replaces the whole form, its markup writing the sheet without `open`
- **Then** the sheet stays open and modal (`open` true and `:modal`), no `close` event fires and the trigger still says `aria-expanded="true"`; Escape then closes it, takes it out of the top layer and the trigger says `aria-expanded="false"`.

*Precedent: OVERLAY-20, where an answer at the same address leaves a dialog the browser opened open; the HTML specification's `close()`, the only way out of the top layer. Issue #215.*

### SSR-514: A link to the current address closes the flag's sheet it is in

- **Given** the flagged panel of SSR-229 in a viewport 390 px wide, its sheet opened by the trigger (`showModal`) and holding a link to the address shown (`/flags`)
- **When** the link is clicked
- **Then** the sheet is closed and out of the top layer (`open` false and not `:modal`), the page behind it is no longer inert (the trigger is the element at its own center), the sheet's `close` event fires once, the trigger says `aria-expanded="false"` and the address stays the same without a request; before, the click stopped at the address shown and left the sheet open over the page.

*Precedent: shadcn/ui's sidebar, whose mobile sheet is closed by every menu link it holds (`setOpenMobile(false)`), the current page's included; the HTML specification's `close()`. Issue #215.*

### SSR-515: A flag's sheet in a layout closes on a link to a page with tabs

- **Given** a layout holding the flagged panel of SSR-229, its sheet holding links to two pages, and a header writing the page's title, so a navigation between them replaces the whole form; the second page holds a tab control (`data-aioros-tabs`); a viewport 390 px wide
- **When** the first page is loaded directly, the trigger opens the sheet, its link to the tab page is followed, then the second tab and the trigger are tapped
- **Then** after the navigation nothing is `:modal`, the sheet is closed and the trigger and the second tab are each the element at their own center; the tap selects the second tab (`aria-selected="true"`) with still nothing `:modal`, and the trigger's tap opens the sheet again as a modal dialog. With the morph removing a sheet's `open` (preview.16), the sheet stayed in the top layer and the tab page was inert.

*Precedent: the Playwright probe of Aioros.Cosmo's mobile sidebar that reproduced #215 in preview.16, fixed by #216; shadcn/ui's sidebar, which closes its mobile sheet when a menu link is followed (`setOpenMobile(false)`).*

### SSR-253: Expanders follow their flag

- **Given** a flagged panel, off, holding a `<details>` marked `data-aioros-follows="IsOpen"` and `data-aioros-open-on="true"` and a button flipping the flag
- **When** the visitor clicks the button and then the details' summary
- **Then** with no request the button opens the details along with the flag (`data-aioros-on`, `aria-expanded="true"`), and closing the details from its summary turns the flag off again (`aria-expanded="false"`).

*Precedent: Radix's controlled `Collapsible` (`open` and `onOpenChange`), the HTML `toggle` event of `<details>`.*

### SSR-256: An answer changing a flags value switches it

- **Given** a page in Chromium holding a panel marked `data-aioros-flag="IsOpen" data-aioros-cookie="sidebar_state"` served, with a flipping button, whose value each answer serves from the model
- **When** the visitor switches it off in the browser and a post's answer serves it off
- **Then** it stays off
- **When** the next answer serves it on (the server's value changing from the one it last served, as Aioros.Cosmo's sidebar-09 opens its sidebar when a folder is chosen)
- **Then** the panel takes the mark, its button says `aria-expanded="true"` and the cookie reads `true`
- **When** the visitor switches it off again and an answer serves it on once more (the value the server last served)
- **Then** it stays off, as SSR-211 keeps a flag switched in the browser.

*Precedent: the morph's `<details>` (an answer's `open` applied only when it differs from the one last served), shadcn/ui's sidebar (`setOpen` writing its cookie).*

### SSR-271: A flags cookie is secure in a secure context

- **Given** a library flag that keeps its state in a cookie (`data-aioros-cookie`) on a page in a secure context (HTTPS, or a loopback address as browsers treat it)
- **When** the visitor flips it
- **Then** the cookie the framework's script writes is `Secure` as well as `SameSite=Lax`, as the server's own cookies are over HTTPS (SSR-184); on a page that is not a secure context (plain HTTP from a LAN address) it is written without `Secure`, which the browser would drop there (SSR-171; the security audit's F6).

## Keyboard script

### SSR-212: Calendar arrows move the focus over the shown days

- **Given** a page holding a calendar marked `data-aioros-calendar` (as RANGES-17 writes it, a hidden week and a day `aria-hidden` among its days) in Chromium
- **When** the page loads
- **Then** the keyboard module (`/_aioros/keys/{hash}.js`) is loaded
- **When** the visitor focuses a day and presses the arrows
- **Then** ArrowRight and ArrowLeft move the focus to the next and previous day, ArrowDown and ArrowUp a week, Home and End to the ends of the week, skipping hidden and `aria-hidden` days and staying put at the edges, the focused day taking the roving tab stop (`tabindex="0"`), without posting.

*Precedent: the WAI-ARIA date picker dialog's grid keys; react-day-picker's `useFocus` (arrows by day and week, Home and End to the week's ends).*

### SSR-213: Control clicks on calendar days are posted

- **Given** the calendar of SSR-212
- **When** the visitor clicks a day with Ctrl (or Meta) held
- **Then** the calendar's hidden field ends in `c` as the post leaves; a click without modifiers leaves it ending in nothing.

### SSR-226: Enter in a date pickers field posts its change

- **Given** a page in Chromium holding a date picker's text field (`[data-aioros-picker] input[data-change]`) and, before it in the form, a submit button
- **When** the visitor types in the field and presses Enter
- **Then** the form posts the field as the change (`_chg`) and no button, rather than the browser's implicit submission pressing the form's first button; as Avalonia's picker parses its text on Enter.

*Precedent: HTML's implicit submission (the form's default button), which the keyboard module prevents for the field.*

## Culture

### SSR-214: The visitors request chooses the culture

- **Given** an app whose services configure ASP.NET Core's request localization (`AddRequestLocalization` with the supported cultures and UI cultures `en-US` and `fr-FR`, `en-US` by default)
- **When** a page is requested with `?culture=fr-FR`, with the `.AspNetCore.Culture` cookie `c=fr-FR|uic=fr-FR`, with `Accept-Language: fr-FR,fr;q=0.9`, with `Accept-Language: de-DE` and with nothing
- **Then** the engine renders it with `fr-FR` as the current culture and UI culture for the first three and `en-US` for the last two, the query before the cookie before the header.

*Precedent: ASP.NET Core's `RequestLocalizationMiddleware` and its default providers (query string, cookie, `Accept-Language`); Blazor Server's culture cookie.*

### SSR-215: Answers name their language and what chose it

- **Given** the app of SSR-214
- **When** its pages are answered
- **Then** each answer carries `Content-Language` and `<html lang>` naming the culture it was rendered in (`fr-FR`, `en-US`), and `Vary` names `Accept-Language` when the header or the default chose it, `Cookie` when the cookie did (which a page answer that may depend on the visitor names anyway, SSR-231) and not `Accept-Language` when the query did, beside the headers it varied by before.

*Precedent: ASP.NET Core's `ApplyCurrentCultureToResponseHeaders`; RFC 9110's `Content-Language` and `Vary`.*

### SSR-216: Apps that do not localize answer as before

- **Given** an app that configures no request localization
- **When** its pages are answered
- **Then** they render in the process's culture as before, `<html lang>` is `SsrOptions.Language` (`en`), and no answer carries `Content-Language` or varies by `Accept-Language`.

### SSR-217: Plans are kept per culture

- **Given** the app of SSR-214 with reusable plans
- **When** a page is requested in `fr-FR`
- **Then** in `en-US`, then in `fr-FR` again, then its plan is compiled once per culture and the third answer is written from the `fr-FR` plan without the engine.

*Precedent: the plans kept per theme (SSR-19); ASP.NET Core's `ResourceManager` cache per UI culture.*

### SSR-219: Warmup compiles every culture and theme

- **Given** the app of SSR-214 warming its pages at startup
- **When** the warmup runs
- **Then** each page is loaded and compiled for every supported culture and both themes (`en-US` and `fr-FR`, light and dark), each render under its culture, and the outcome names the culture of every entry.

### SSR-220: Precompiled plans are served per culture

- **Given** plans precompiled for `en-US` and `fr-FR` loaded at startup
- **When** a page is requested in each culture
- **Then** each answer is written from that culture's plan and the engine renders nothing.

### SSR-221: Posts and live refreshes run in the visitors culture

- **Given** the app of SSR-214
- **When** a visitor in `fr-FR` posts a page's form and when a live page of theirs refreshes
- **Then** the engine runs the post and the refresh renders under `fr-FR`.

### SSR-223: Weeks start on the day of the rendered culture

- **Given** a page with a themed calendar that does not set `FirstDayOfWeek` and one that sets it to Wednesday
- **When** the engine renders it from an `fr-FR` caller and then from an `en-US` caller
- **Then** the first calendar's weeks start on Monday in `fr-FR` and on Sunday in `en-US`, as each culture says, and the second's on Wednesday in both: Avalonia reads a calendar's default first day of the week once, from the culture of the first render, so a calendar the app and its theme leave unset is given the current culture's.

*Precedent: `DateTimeFormatInfo.FirstDayOfWeek`; react-day-picker's `weekStartsOn` taken from its `locale`.*

### SSR-224: Nothing of a culture is kept for the next

- **Given** a page with a date and a number bound with `StringFormat`, a themed calendar and a `CalendarDatePicker`
- **When** the engine renders it from an `en-US` caller
- **Then** from an `fr-FR` caller, then from an `en-US` caller again, then the two `en-US` renders are the same bytes and the `fr-FR` one is French (`jeudi 12 juin 2025`, `1 234,50`), so nothing of one culture is kept for the next.

### SSR-651: A post renders in the culture its view model chose

*Precedent: Avalonia's and WPF's UI thread, whose `CultureInfo.CurrentCulture` a view model sets the moment its language changes and every binding formatted afterwards follows; ASP.NET Core's request localization, which sets the culture for the rest of one request only. .NET restores an `ExecutionContext` when an awaited method returns, so a culture set in the binding of a post would otherwise be undone before its render.*

- **Given** a page whose view model sets `CultureInfo.CurrentCulture` and `CurrentUICulture` when its `LanguageIndex` changes, keeps `LanguageIndex` (`a:Web.Keep`), and binds a rating with `StringFormat={}{0:0.00}` and a date with `StringFormat={}{0:D}`, served once with its command run by the plan and once by the engine
- **When** a visitor picks Spanish, then Japanese, then Spanish again
- **Then** each answer is formatted in the culture that post picked (`4,92` and `jueves, 12 de junio de 2025`, then `4.92` and `2025年6月12日木曜日`, then Spanish again), not the culture of the post before, on both paths.

### SSR-652: A culture a visitor chose never reaches another visitor

- **Given** the page of SSR-651
- **When** two visitors post at the same time, twenty rounds each, one picking Spanish and the other Japanese, while a third visitor reads the page
- **Then** every answer of the first is Spanish, every answer of the second Japanese, and every page the third reads is in the process's culture (`4.92`, `Thursday, June 12, 2025`).

### SSR-653: The document's language follows the culture a view model chose

*Precedent: HTML's `lang` attribute, which screen readers and the browser's choice of CJK glyphs follow; ASP.NET Core's `Content-Language` for a localized answer (SSR-215).*

- **Given** the page of SSR-651 open in Chromium, in an app that does not localize (`<html lang="en">`)
- **When** the visitor picks Spanish, then Japanese
- **Then** each post's answer carries `Content-Language` naming the culture picked (`es-ES`, `ja-JP`), the script sets `<html lang>` to it as it applies the answer in place, and the rating reads `4,92`, then `4.92`.

## Work a post started

*Precedent: Avalonia updates the source as the text changes and the view model's debounced search lands a moment later on the same window; Next.js and Remix answer an action once the promise it returned settles, and React's `act()` flushes the timers and effects an update started before it asserts; found in the lab's Catalog, whose debounced search never reached the page.*

### SSR-654: A post's answer waits for the short timers its binding started

- **Given** a view model whose `Query` change starts a search that waits 250 ms on the app's clock (`Task.Delay(…, TimeProvider, token)`) and then sets `Found`, its clock the framework's (`PostClock`) over a fake one, on a page answered by the plan and on one answered by the engine
- **When** a post types `lamp` into the query, and the fake clock moves 250 ms once the search waits
- **Then** each answer is sent only after the search ran and shows `found lamp`; a timer due later than one second, or one the view model cancels, is not waited for.

## Culture setting

### SSR-222: The cultures setting localizes the website and not the desktop app

- **Given** an app that sets `Aioros:Cultures` to `en-US,fr-FR` in its configuration (`Aioros__Cultures` in the environment)
- **When** it is composed as a website
- **Then** its request localization supports those cultures with the first as the default, as SSR-214 picks them
- **When** it is composed as the desktop app
- **Then** no request localization is configured and its windows keep the operating system's culture.

## Scroll script

### SSR-230: Viewers follow their end and buttons scroll there

- **Given** a `data-aioros-follow` viewer at its end and a `data-aioros-scrolls` button naming it
- **When** the page loads
- **Then** the button is hidden (`data-aioros-at-end`)
- **When** the visitor scrolls the viewer up
- **Then** the button shows
- **When** the viewer's content grows meanwhile
- **Then** the viewer keeps the visitor's place
- **When** the button is clicked
- **Then** the viewer scrolls to its end with no request and the button hides
- **When** the content grows while the viewer is at its end
- **Then** it stays at its end.

*Precedent: `@shadcn/react` 0.3.1's `MessageScroller` (`following-bottom` and `free-scrolling`, the button active while the viewport is not at its end).*

### SSR-241: A following viewer returns to its end when its content grows

- **Given** a `data-aioros-follow` viewer at its end, within the 1 px the module counts as its end but not at the scroll origin (an offset of -1 px, as a smooth scroll can leave it)
- **When** its content grows and the browser's scroll anchoring keeps the old content in place (-61 px; SSR-230 hit it about once in forty runs)
- **Then** the module brings the viewer back to its end, so the newest content stays in view; and a viewer the visitor scrolled away from its end keeps its place when its content grows (no jump to the end).

*Precedent: `use-stick-to-bottom` (StackBlitz), which `@shadcn/react`'s `MessageScroller` follows, re-pinning the end in a `ResizeObserver` while the viewer was at its end.*

### SSR-650: A viewer's overlaid thumb drags and pages it as Fluent's scroll bar does

*Precedent: Avalonia's Fluent `ScrollBar`, whose `Track` moves the content as its `Thumb` is dragged, in proportion to the content's extent over the track's free length, and pages by the viewport (`LargeChange`) when its track is pressed above or below the thumb; the web's own scroll bars behave alike. The thumb a shell's viewer draws over its content (`vo`, LAYOUT-113) is a pseudo-element no pointer reaches, so the scroll module reads presses on the viewer's right edge (the 10 px strip its 6 px thumb sits in, 2 px from the edge) and leaves touch to the browser, which scrolls the viewer natively, as it does the wheel and the keyboard.*

- **Given** a viewer with the class `vo`, 200 px tall over 1000 px of content, and the scroll module
- **When** the mouse presses its right edge on the thumb and drags it down 39 px, then presses the track below the thumb, then above it, and a press 20 px inside the edge
- **Then**
  - The drag scrolls the viewer by 39 px times 800 over the track's 156 free pixels (200 px), keeping the thumb shown (`data-aioros-dragging`) until the button is released.
  - The press below the thumb scrolls the viewer down by its 200 px height, the press above it back up by 200 px, and the press inside the edge does not scroll it.
- **Given** beside it a viewer that also follows its end (`data-aioros-follow`, a reversed column whose `scrollTop` runs from -800 to 0), named by a scroll-to-end button
- **When** the mouse presses above its thumb, which sits at its bottom while it is at its end, then drags the thumb down 39 px
- **Then** the press scrolls it up by 200 px (`scrollTop` -200) and the button loses `data-aioros-at-end`; the drag brings it back to its end (`scrollTop` 0) and the button is marked at its end again, as the follow module reads it.

## Copy script

### SSR-232: Buttons copy their text in the browser

- **Given** a page holding a button with `data-aioros-copies="npm install"`
- **When** it is clicked
- **Then** with no post and no navigation the visitor's clipboard holds `npm install` and the button carries `data-copied`
- **When** it is clicked again 1.5 s later
- **Then** the mark stays until 2 s after that second click and then goes (the browser's clock driven by the test); and the copy module is loaded only by pages holding such a button.

## Choice script

### SSR-234: Lists choose in the browser

- **Given** a page holding a list marked `data-aioros-choice data-aioros-toggle` with its hidden field, its shown part (`data-aioros-shows`), a `<template data-aioros-value>` for each index and its options (`data-aioros-chooses`, submit buttons) in a popover
- **When** an option is clicked
- **Then**
  - With no request the shown part is the template's for its index, the option alone is `aria-checked="true"`, the popover closes and the field holds the index and is enabled; clicking the chosen option again shows the template of `-1` and writes `-1`
  - Enter in the list's filter chooses the selected option as a click does; with `data-change` on the field a choice posts the page at once as that field's change; after a page's answer changes a template's content, a choice shows the new content; and the choice module is loaded only by pages holding `data-aioros-chooses`.

*Precedent: cmdk's `onSelect` closing the Radix popover in shadcn/ui's combobox, and the native `<select>`, whose choice is a field of its form posted with it.*

## Details script

### SSR-235: Bound details are posted and follow their model

- **Given** a page with a `<details data-change>` holding its hidden check box, closed, and a plain `<details>`, closed
- **When** the visitor opens the first
- **Then** its check box is checked and posted as a change
- **When** the answer writes it closed again (its model's state changed back)
- **Then** the morph closes it and posts nothing more
- **When** the visitor opens the plain one and an answer writes it closed as before
- **Then** it stays open (the visitor's state kept)
- **When** an answer writes the first open while the previous answer wrote it closed
- **Then** it opens, as the model changed it.

*Precedent: Phoenix LiveView and React keep a client's state unless the server's value changes.*

### SSR-534: Escape closes the open pane around the focus

*Precedent: Avalonia's `SplitView.OnKeyDown` (NAVIGATION-116), which closes the innermost open overlay pane around the focus and marks the key handled.*

- **Given** a pane state marked `data-aioros-dismiss` (a hidden check box in a label) inside another marked one, both checked, the inner one posted when it changes (`data-change`, `name="f0"`), and a third marked state checked outside them
- **When** Escape is pressed with the focus inside the inner pane
- **Then** the inner state is unchecked and posted as a change (`_chg=0`), the outer and the third stay checked
- **When** Escape is pressed again, there
- **Then** the outer state is unchecked, as the inner one is no longer open; and an Escape a script already handled (`preventDefault`), or pressed with the focus outside every marked pane, closes nothing.

## Dialog post

### SSR-237: A notice is shown without JavaScript

- **Given** a page whose answer to a native post holds a notice, in a browser with JavaScript disabled
- **When** the answer is shown
- **Then** the notice is displayed at its corner above the page (`@media (scripting:none)`), while with JavaScript a notice is still shown only by the script's `showPopover`, so the script's closing and expiry keep working.

*Precedent: Rails' and Phoenix's flash messages, rendered visible in the HTML of the answer to a form post; Media Queries Level 5's `scripting` feature (Chromium 120, Firefox 113, Safari 17).*

### ENGINE-309: A post the plan answers is not written unless it left a prompt

- **Given** a page the engine posts to with `planAnswers`
- **When** the post's command leaves no prompt open
- **Then** the engine returns its status with no page (it does not write the page a second time; the plan answers), and when the command opens a prompt, it writes the page with the prompt as before, since only its render shows the prompt.

### ENGINE-446: A post whose command navigates is not written by the engine

- **Given** a page the engine posts to, with or without `planAnswers`, told how to see that a post leaves the page (its command asked for another page)
- **When** the engine runs a post whose command asks for another page
- **Then** the command runs and the engine returns its status with no page, even when its command left a prompt open, since the answer is a redirect; a post whose command does not ask for another page is written as before (ENGINE-309).

### SSR-447: A post the engine answers is not rendered once its command navigated

- **Given** a page whose posts the engine answers (here a state its plan does not record) and a command, run by the engine, that asks the page's navigator for another page
- **When** the post is answered
- **Then** the engine is told that the post leaves once its command asked for another page, and the answer is `303 See Other` to that address with no page rendered for it, by the engine or by the plan: a search that only navigates no longer pays for the whole page's render on the engine's thread ([#77](https://github.com/singularengine/aioros/issues/77)).

## Form busy script

### SSR-243: A form stays busy until its queued changes are answered

- **Given** a form whose fields post when they change (`data-change`), a server holding the answer to the first change, and a page that has not received its plan's template, so each answer is the whole page morphed into the form
- **When** a second field changes while that post is in flight and the answer is then released
- **Then**
  - The form carries `aria-busy` from the first post until the answer to the queued second change is applied and loses it once, with both fields as the last answer wrote them; and a post that fails for the network leaves the form not busy.
  - `aria-busy` says the form still has work in flight, so a page's script, an assistive technology or a test can await it.

*Precedent: WAI-ARIA's `aria-busy` ("an element is being modified and assistive technologies may want to wait until the modifications are complete").*

## Deck script

### SSR-245: A deck expands under the pointer and stops its expiry

- **Given** a deck of three notice cards (`data-aioros-deck="14 3 0.05"`, anchored at the bottom, written collapsed, each expiring after a minute) on a page in Chromium
- **When** the pointer moves over the deck
- **Then** the cards stand 14 px apart at their own heights as the browser lays them out (the middle one's `data-h`, 40, written shorter than its 50 px, is not trusted), none `data-behind`, at scale 1, the deck as tall as the cards and their gaps, and their expiry stops (their animations paused); when the pointer leaves, they collapse back (the second 14 px up at scale 0.95 and as tall as the newest, `data-behind`) and their expiry runs again; a press on the deck also stops it until released; and a deck marked `data-aioros-expanded` stands expanded with its expiry stopped while the pointer is away.

*Precedent: sonner 2.0.7 (`expanded`, `interacting`, `isDocumentHidden` pausing its timers).*

### SSR-246: A deck takes out the cards that leave and closes up

- **Given** a deck of three notice cards in Chromium, the newest expiring in 50 ms and holding a close button (`data-aioros-closes`) and a submit button
- **When** the newest expires
- **Then** it is taken out once its exit animation has ended and the stack closes up (the next card at the front: `translate:0 0px`, scale 1, no `data-behind`, its own height); when the new front card's close button is clicked, it leaves at once with its exit, without a request, and is taken out; when the last card's submit button is clicked, the form posts and the card leaves; and when the deck has no card left it is closed and removed.

*Precedent: sonner's `deleteToast` on its close button and after an action.*

### SSR-247: A later answers cards join the deck in front

- **Given** a page whose deck shows a card from a first answer (its `data-replay` naming its step)
- **When** a second post's answer brings a deck with another card (and another replay)
- **Then** the first card stays the same element, still counting its expiry, and moves behind; the second joins in front, carrying its own replay, so its button posts its own step (`_prompt`); and an answer with no notices leaves the deck as it is.

*Precedent: sonner's toaster keeping its toasts across renders until each leaves.*

### SSR-248: A card swiped past its distance leaves the way it went

- **Given** a deck card marked `data-aioros-swipe="down right"` in Chromium
- **When** the mouse drags it 60 px right with a threshold of 45 px and a velocity it cannot reach
- **Then** it follows the pointer and, let go, leaves to the right (`data-out="right"`) and is taken out once its exit has ended; dragged 20 px right and let go, it moves back (no transform); dragged left, against its directions, it follows dampened (sonner's `1 / (1.5 + d / 20)`: 30 px of the pointer move it less than 30 px) and moves back; and with a velocity it always reaches, a 30 px drag lets it leave; a drag that started on a button inside the card does not move it.

*Precedent: sonner 2.0.7's `onPointerDown`, `onPointerMove` (`getDampening`) and `onPointerUp` (`SWIPE_THRESHOLD`, velocity over the drag).*

### SSR-250: A decks cards keep the sheet they came with

- **Given** a page whose deck shows a card from an answer that brought its own page sheet (`<style data-aioros-style="g:1">` holding the card's look)
- **When** a later answer brings no notice and a sheet of the same key (`g:2`)
- **Then** the card keeps its look (the first sheet stays in the head, marked `data-aioros-kept`, beside the new one, as a page's head sheets, `data-css`, stay while a card that came with them is in the deck); and once the card is closed and taken out, the kept sheet is removed and only `g:2` remains.

*Precedent: sonner's toasts keep their styles while they stay mounted across renders; Turbo keeps a permanent element's content across visits (`data-turbo-permanent`).*

## Swipe script

### SSR-249: A dialogs surface dragged down closes it

- **Given** an open marked dialog (`data-aioros-modal`) whose surface is marked `data-aioros-swipe="down"` with `data-aioros-swipe-by="0.25 1000"`, and its mask (`.pm`), in Chromium
- **When** the mouse drags the surface down by a fifth of its height
- **Then** the surface follows (its `translate`) with no transition and the mask fades to 0.8 opacity, and let go it moves back and the mask returns; dragged down by a third of its height and let go, the dialog closes from where the surface stands (its state input `False`); dragged up, the surface moves only by vaul's dampened distance (`8 · (ln(d + 1) − 2)`, none under 6.4 px) and moves back; opened again, it stands at rest; and with a velocity it always reaches, a short drag down closes it.

*Precedent: vaul 1.1.2's `onDrag` (`dampenValue`) and `onRelease` (`CLOSE_THRESHOLD`, `VELOCITY_THRESHOLD`).*

## Code slots script

### SSR-252: Code slots show the inputs characters and its caret

- **Given** a slot list marked `data-aioros-slots` of six slots (each with a `data-aioros-slot-text` and a `data-aioros-slot-box`) and its input marked `data-aioros-slots-input` beside it
- **When** the visitor focuses the input, types `12`
- **Then** `3456` and then leaves it, then on focus the first slot is active (`data-aioros-active`), after `12` the slots read `1`, `2` and the third is active, after `3456` they read `1` to `6` and the last is active, and once the input loses the focus no slot is active, with no request.

## Answer script

### SSR-254: A button waits for an answer in the browser

- **Given** a region marked `data-aioros-answers` holding two radio choices and a text input that are shown, a checked choice that is hidden, and a disabled button marked `data-aioros-needs-answer`
- **When** the visitor checks a choice, unchecks it and then types in the input
- **Then** with no request the button is enabled while a shown choice is checked, disabled again once none is, and enabled again while the input holds text; the hidden checked choice never counts.

*Precedent: shadcn/ui's `QuestionnaireNavigationState` example (`QuestionnaireNext` `disabled` while its item's status is `unanswered`), HTML's `checkVisibility`.*

## Key scope script

### SSR-255: A key scopes buttons answer their keys in the browser

- **Given** a region marked `data-aioros-keyscope` holding a radio choice, a check box, a text input, a hidden button and a shown one both listing `ctrl+Enter ArrowRight` in `data-aioros-keys`, a shown button listing `Enter`, an inner region with its own button listing `ctrl+Enter`, and a text input outside every region
- **When** the visitor presses keys
- **Then**
  - With no request: Ctrl+Enter in the text input clicks the shown button only, and inside the inner region its own button only
  - ArrowRight is ignored in the text input and on the radio choice and clicks the shown button from the check box
  - Enter on the unchecked check box and in the empty text input clicks nothing and leaves the page (the browser's implicit submission prevented), and on the check box checked clicks the `Enter` button, as from the text input once it holds text; and no key clicks anything from the input outside.

*Precedent: shadcn/ui's questionnaire (`@shadcn/react` 0.3.1's root `onKeyDown`: Ctrl or Meta and Enter moving, ArrowLeft and ArrowRight outside text fields and radio buttons, Enter from an answered answer), HTML's `checkVisibility` and radio groups' own arrow keys.*

## Engine answer CSS

### SSR-258: An engine answer keeps the plans CSS

- **Given** a page whose plan is cached (its CSS covering every state the plan writes)
- **When** a post the engine answers (one carrying a control's state, `_s0`) renders it again
- **Then** the answered document's stylesheet holds the plan's CSS and then each rule of the engine render's that the plan's does not hold, every rule once (a block of several lines, a container query, kept whole), so the browser, which takes the answer's stylesheet in place of the page's, keeps the rules the plan's later updates (slot answers, live updates) use; a post answered for a page with no cached plan carries the engine render's CSS alone.

## Stream

### SSR-259: A post naming its connection runs on that connections models

- **Given** a live page streamed to two connections, each with models of its own
- **When** a post naming the first connection (`X-Aioros-Live`, as the first stream's opening `event: connection` named it) presses a button whose command changes the page model's title
- **Then** the command runs on the first connection's model: the first stream pushes the new title, the second pushes nothing, and the answer carries `X-Aioros-Live-Kept` with the number of pushes the first stream had sent before the post ran (`0`).

*Precedent: Phoenix LiveView's events reaching the socket's own process; Blazor Server's circuit.*

### SSR-500: A post reaches a live connection only from the visitor who opened it

- **Given** a live page streamed to an anonymous browser, which the stream gives an `aioros-visitor` cookie, and to a signed-in user
- **When** posts name the anonymous connection without a cookie, with another browser's cookie and with that browser's own cookie, and name the signed-in one's from another user of the same name signed in by another scheme
- **Then** only the post with the opening browser's cookie runs on its connection; the others load models of their own (SSR-260), as live prompts do (SSR-494) (finding L2 of the 2026-12-12 full security audit).

### SSR-260: A post naming no connection of its own loads its models anew

- **Given** the same live page streamed to one connection
- **When** a post names no connection, a name no stream holds, the connection after its stream ended, or names it from another page or for another user
- **Then** the post loads models of its own as before: its command leaves the connection's model as it was, the stream pushes nothing, and the answer carries no `X-Aioros-Live-Kept`.

### SSR-282: Posts naming one connection run one at a time

- **Given** the live page of SSR-259 streamed to one connection
- **When** two posts name that connection and the first one's command is still running when the second arrives
- **Then** the second post's command runs only once the first post has been answered, never beside it: the connection's models have one owner, its stream, which runs the posts naming it one at a time between its pushes; a post that reaches a connection whose stream has ended loads models of its own (SSR-260).

*Precedent: Phoenix LiveView, whose socket's process handles one event at a time from its mailbox; Blazor Server, whose circuit runs its events one at a time on its synchronization context.*

### SSR-283: A posts reloaded page becomes its connections

- **Given** a live page whose loader creates its model from its data (no `Receive`), streamed to one connection
- **When** a post naming that connection presses a page command, so the page's loader runs again and creates a new model
- **Then** the connection holds the post's page from then on: a later change of the new model is pushed by its stream, which no longer follows the model it opened with.

### SSR-290: A post on a connection follows the navigation its command asks

- **Given** the live page of SSR-259 streamed to one connection, its model holding the page's `INavigator` from the connection's scope
- **When** a post naming that connection presses a command that navigates (`NavigateAsync("?range=7d")`, as Aioros.Pictor's dashboard does when its brush moves)
- **Then** the post is answered with `303` to the address resolved against the post's page (`/inbox?range=7d`), as a post that loads its own models is, so the browser goes there and reopens the stream; a later post naming the connection whose command does not navigate is answered on the page, not sent to the earlier address again.

## Live state script

### SSR-261: Each tabs live page keeps its own state

- **Given** a live page open in two Chromium tabs
- **When** a button is pressed in the first
- **Then** the first tab shows the change its own stream pushes, its stream left open (no second `/live` request; the page is marked `data-aioros-live` once its stream named it), and the second tab still shows its own state, as each visitor's page keeps its own (React's component state).

### SSR-451: A post's answer older than the pushes shown leaves them

- **Given** a live page in Chromium, its stream open, whose button's first press changes the model's title and later presses change a note no push follows
- **When** the first press's answer (`X-Aioros-Live-Kept: 0`) is held by the server until the stream has pushed a newer title, set on the connection's model after the post (the post's own change is not pushed, SSR-607)
- **Then** the page keeps the newer title once the answer lands, since the answer holds the state before the stream's first push and the script has shown one; a second press, answered when no push followed its post (`X-Aioros-Live-Kept: 1`), shows its note from the answer; and a post on a page without a live stream, its answer held the same way, shows its answer as before.

*Precedent: Blazor Server, whose render batches carry a sequence number and whose client acknowledges a batch older than the one it applied without applying it again (`RenderQueue.processBatch`); Phoenix LiveView, whose replies and diffs travel in order on the socket, an order the answer on its own HTTP response loses and the count of pushes restores.*

## Send boxes and transcripts script

### SSR-1020: A send box is emptied after every send

- **Given** a page in Chromium answered through its plan, live or not, whose `UserControl` marked `a:Web.KeyScope` holds a text box accepting returns bound two way to the model's `Text` and a send button with `a:Web.Keys="Enter"` whose command, after an await, adds the text to a list and empties `Text` (Moontide's message box)
- **When** the visitor clicks the box, types a word and sends it, six times in a row on the same view model: three times with Enter, then three times by clicking the button
- **Then** each send posts once, the model's list holds the six words in order, each alone, and after each answer the box is empty (focused after an Enter): the field still held exactly what its post sent, so it takes the value the server holds even when the answer writes it with the same empty text as the answer before and so leaves it out of the region it replaces (SSR-658).

*Precedent: Phoenix LiveView, which resets a form's inputs on the submit's acknowledgement and writes a focused input the server changed; React's controlled inputs, whose value is the state whatever it was before. Found in Moontide, whose box kept its words from the second send on, by Enter or by click, so the third sent `dostres`: the region answer left out the box, whose empty text had not changed on the server, and the script only wrote fields an answer wrote.*

### SSR-1021: A post's answer older than a push still gives the fields it sent their values

- **Given** a live page in Chromium with a view showing a note its loader reads under the data key `notes`, a text area outside it written from the page model's `Text`, first `Write here`, and a send button whose command adds the posted text to a log and empties `Text`
- **When** the visitor replaces the text with `hello` and presses the button, and the answer (`X-Aioros-Live-Kept: 0`) is held until `notes` is invalidated and the stream has pushed the view's region with the newer note, which leaves the text area out; then replaces the text with `again`, presses the button, and types ` more` while that answer is held behind another such push
- **Then** once the first answer lands the text area is empty and the note stays the pushed one: the answer still gives the fields its post sent, and the visitor left as they were, the value it wrote (never the `Write here` the page was written with), or the value of a newer push where one wrote them, and only what the newer push covers is kept from it (SSR-451); once the second lands the text area keeps `again more`, which the visitor typed after the post; the log holds `hello;again;`.

*Precedent: Blazor Server's render batches, applied by their sequence number; Phoenix LiveView, which applies a reply's diff to the inputs of its own form after the diffs before it, in order. Found in Moontide, where 4 of 25 messages sent while other live changes arrived left their words in the box, since the script set the whole answer aside when a newer push had been shown.*

### SSR-1022: A followed viewer scrolls to its end when its own post adds to it

- **Given** a live page in Chromium with a viewer following its end (`data-aioros-follow`, from its end) holding six 40 px rows in 100 px, a button whose command adds a row, one whose command adds nothing, and a send button marked `data-aioros-scrolls-after` naming the viewer whose command adds nothing either
- **When** the page opens; the visitor scrolls up and presses the first button; scrolls up and a push adds a row; presses the second button; scrolls to the end and a push adds a row; scrolls up and presses the send button
- **Then** the viewer is at its end when the page opens, after the answer that added a row (wherever the visitor had scrolled), not after the push that added one while the visitor was away, not after the answer that added nothing, still at its end after the push that added a row while it was there, and at its end after the send button's answer, which was posted (not held back) and whose button stayed shown.

*Precedent: the common chat rule of Slack, Discord and WhatsApp's web clients: the transcript sticks to its end only while it is there, and jumps to the end when you send; shadcn/ui's `MessageScroller`. Found in Moontide, whose sent messages stayed below the fold.*

## Planned post

### SSR-262: A posted state is restored through the plan before its fields

- **Given** a page whose cached plan records a state node at index 0 bound to the model's `State`, while the engine runs Avalonia in the process
- **When** a post carries `_s0` and a field
- **Then** the plan writes the posted state into the model through its path before it binds the field (the field's binding sees the restored state), answers `200` and the engine is not called.

*Precedent: ASP.NET Web Forms, which loads the view state before the posted data; Remix's multi-step forms, whose step is a hidden input bound like any field.*

### SSR-263: A state the plan does not record goes to the engine

- **Given** a page whose cached plan records no state node for a posted index (a travelling property set locally, an overlay's open state not bound and posted otherwise than the page wrote it, ENGINE-445), or records one the resolver cannot bind
- **When** a post carries that `_s{n}`
- **Then** the plan binds nothing and the engine answers the post, as before.

### SSR-265: A button whose command runs anywhere runs through the plan

- **Given** a page whose definition lists a button's command path among the commands that run on any thread (`AnywhereCommands`, from the generator), while the engine runs Avalonia in the process
- **When** a post presses that button
- **Then** the plan binds the post and runs the command without the engine, also on a page whose models use Avalonia (`ModelsUseAvalonia`: the proof refuses any command that touches an Avalonia object, so its models' brushes stay on their own); when the pressed button's command path is not listed, the engine runs the post as SSR-187 says.


### SSR-516: A command on a page that can show notices runs on the engine

- **Given** a page whose cached plan is marked as able to show notices (ENGINE-525), its button's command listed among the commands that run on any thread (`AnywhereCommands`), while the engine runs Avalonia in the process
- **When** a post presses that button
- **Then** the engine runs the post, so a notice a control shows from the models the command changed is written (its off-plan reason is `notices`, PRODUCTION-44); on the same page without the mark, the plan runs the command as SSR-265 says.

*Precedent: SSR-187, the engine running a command the generator did not prove; issue #243, a Cosmo toast lost when its command was run by the plan.*

### SSR-266: An undescribed button only matters when pressed

- **Given** a page whose cached plan records a button without a description (a menu item that toggles a bound flag the plan cannot follow)
- **When** a post presses another button or none
- **Then** the plan binds and answers it as if the undescribed button were not there; when a post presses the undescribed button, the engine answers it, never a `409`.

### SSR-267: A kept field leaves the post to the plan until it is posted

- **Given** a page whose cached plan records a kept field (a value input whose binding writes nothing)
- **When** a post does not carry it (the browser leaves out the fields of a closed dialog, which sit in a disabled fieldset)
- **Then** the plan binds and answers the post; when a post carries it, the engine answers the post, since the engine shows the posted value where the plan would show the model's.

### SSR-472: An undescribed field a post may leave out only matters when posted

- **Given** a page whose cached plan records a field without a description that is optional (its control keeps its value when a post leaves the field out: a spinner's buttons, a file input, a disabled input), and a page whose cached plan records one that is not
- **When** a post does not carry the optional field
- **Then** the plan binds and answers it as if the field were not there; when a post carries it, or the page holds an undescribed field that is not optional, the engine answers the post.

### SSR-473: The plan keeps read-only and disabled inputs as they are

- **Given** a page whose plan records a two-way bound text box written read-only, one whose read-only flag is bound to the model, a disabled text box, a read-only masked text box and a read-only number box
- **When** a forged post carries a value for each
- **Then** the plan answers it and the model keeps every value, the browser never sending an edit for an input it cannot change; the box whose flag is bound takes the posted value when the model leaves it editable; a bound box whose enabled state follows another input is left to the engine (ENGINE-468).

### SSR-491: The plan refuses the press of a disabled button or menu item

- **Given** the page of ENGINE-505, planned for `CanEdit` false and true, which records each button's field written disabled under a kind that runs nothing (`disabled-command`)
- **When** the same posts are applied through the plan
- **Then** the plan gives the engine's answers: `409` for the three disabled presses with no command run, and the button and the menu item run once the posted check box enables them, the plan binding the post and looking at its render again before it refuses; a disabled button whose command cannot execute is left to the engine.

### SSR-497: The plan keeps disabled choice, range, date and color inputs as they are

- **Given** the page of ENGINE-518 planned for `CanEdit` false, whose fields the plan records locked, and the same controls with `IsEnabled` bound to a check box of the page
- **When** the same forged posts are applied through the plan
- **Then** the plan answers them and the model keeps every value, a post of the group's enabled radio still binding; the controls whose enabled state follows another input are left to the engine, which locks them as the post leaves them (SSR-473).

### SSR-474: A post carrying a file is answered by the engine

- **Given** a page whose cached plan records a described text field and an optional file field
- **When** a multipart post carries a file for the file field
- **Then** the engine answers it and binds the file; a post without a file is answered by the plan (SSR-472).

### SSR-269: An unlisted command starts the engine

- **Given** a production app whose engine starts on demand and has not started (every page served from the plans file)
- **When** a post presses a button whose command the page does not list in `AnywhereCommands`
- **Then** the engine starts and runs the post (a command waiting on the visitor, as Aioros.Cosmo's dialog-open fixture's, answers instead of hanging); a press of a listed command runs through the plan and starts nothing; an engine that cannot run commands (no Avalonia in the process, a Native AOT build) leaves every press to the plan, as before.

### SSR-275: A posted state must be sealed by the server

- **Given** a page whose plan writes a library's travelling state (`_s0`) and an overlay's open state (`_m1`)
- **When** the web target answers it
- **Then** `_s0` is sealed with ASP.NET Core Data Protection (purpose `Aioros.ControlState`) in the document and in its dynamics, and `_m1` is not; when a post carries `_s0` sealed as written, the plan (and the engine) receive the value itself; when a post carries `_s0` forged, unsealed or sealed for another purpose (as every open page's state is once the keys that sealed it are lost: a restart with keys kept nowhere, another instance without the same keys), it binds and runs nothing and sends the page anew: the framework's script gets `409` with `X-Aioros-Redirect` naming the page's own address, a form posted without the script `303 See Other` to it; while `_m1` is taken as posted (the security audit's F4; decisions "Sealed control state" and "A state the server cannot open").

*Precedent: Phoenix LiveView reloading the page when its session token is stale; Turbo's `turbo-visit-control: reload`.*

### SSR-945: A stale post logs why it was sent back

*Precedent: a 409 that reloads the visitor's page loses what it showed (a tab, a share), and its cause is the server's to tell: Phoenix LiveView logs why it rejected a stale session before it reloads; ASP.NET Core logs a refused antiforgery token at Information. Found in the lab's Harvest, whose 409 after a spin logged nothing.*

- **Given** a planned page whose plan writes a library's travelling state (`_s0`), and an app logging at Information
- **When** a post carries `_s0` that this server did not seal
- **Then** the answer is the stale `409` of SSR-275, and one entry is logged at Information in category `Aioros.Pages.StalePosts` naming the post's path and the reason: a travelling state it carries was not sealed by this server, or has expired.

### SSR-946: A range input's arrow and page keys take the steps it carries

*Precedent: Avalonia's `Slider` steps by `SmallChange` and `LargeChange` on its keys (RANGES-174), which a range input's `step` cannot give without also snapping a drag; the browser's own key step is otherwise kept, as `step` gives it.*

- **Given** a page holding a range input from 0 to 100 at 35 carrying `data-aioros-small="5"` and `data-aioros-large="20"`, and one at 35 carrying neither
- **When** the first is focused and the right arrow pressed three times, then Page Down once, and the second is focused and the right arrow pressed once
- **Then** the first holds 40, 45, 50, then 30, each change raising `input` and `change` as the browser's own key does, and the second holds 36.

### SSR-400: A post of a list item no longer there sends the page anew

- **Given** a planned page whose list's item is gone when a post from the page arrives
- **When** the post names that item's field and button
- **Then** the web target answers as for a state it cannot open (SSR-275): the framework's script gets `409` with `X-Aioros-Redirect` naming the page's own address, a form posted without the script `303 See Other` to it, nothing is bound and no command runs, so the script shows the page anew in place keeping what the visitor typed (SSR-280).

### SSR-401: A list without identity is a warning of the precompilation

- **Given** the warm-up of a page with a bound list whose items hold posted controls and have no identity
- **When** the precompilation reports
- **Then** the report lists the warning `AIOROS033` with the page's route and does not fail, and the warm-up logs it as `WarmupListWithoutIdentity`.

### SSR-431: A sealed state opens only under its own name

- **Given** a page whose travelling states are sealed (SSR-275), one at `_s1` and one per item of a keyed list at `_s0~{key}`
- **When** a post carries a state sealed for another item of the list, or for another name
- **Then** it is answered as a state the server cannot open (`409` with the page's address) and nothing is bound; a post carrying each state under its own name is answered as before.

*Precedent: ASP.NET Web Forms' ViewState MAC, which covers what it protects together with a `ViewStateUserKey`; ASP.NET Core Data Protection's purposes.*

### SSR-449: A posted state is restored only under its own kind of name

- **Given** a planned page whose travelling states are sealed (SSR-275), with a library's state at `_s0` and an overlay's open state bound two way at `_m1`, one numbering for both (ENGINE-299)
- **When** a post carries a library's state under the overlay's prefix (`_m0`, which the server does not seal), or an overlay's open state under the library's prefix (`_s1`, sealed by this server for that name)
- **Then** the plan restores neither: it leaves the post to the engine, which reads a library's state only from `_s{n}` and an overlay's only from `_m{n}`, so neither value reaches the model; a post carrying `_s0` sealed as written and `_m1` as the browser set it is restored by the plan as before (the security audit of 2026-12-09, which found `_m0` restoring the library's state unsealed).

*Precedent: ASP.NET Web Forms' ViewState MAC, which covers what it protects together with the key it is stored under; ASP.NET Core Data Protection's purposes.*

### SSR-432: A field with an empty name is ignored

- **Given** a page answered from its plan
- **When** a post carries a field with an empty name (`=x`) or a malformed list mark, key or state name
- **Then** the post is answered as without that field or as a stale page, never as a server error.

### SSR-434: A stale post is never sent to another host

- **Given** a page reached at a path a browser reads as another host (`//evil.example/x`, through a catch-all route)
- **When** a post is answered as stale (`409` with `X-Aioros-Redirect`, or `303`)
- **Then** the address sent back is the site's root and not that path, as every other redirect of the framework already refuses a location that is not local.

*Precedent: ASP.NET Core's `IsLocalUrl`.*

## State

### SSR-264: A state that does not parse is left out by the plan

- **Given** a page whose cached plan records an `int` state node
- **When** a post carries text for it that does not parse (`_s0=many`)
- **Then** the plan leaves the model's value as it was, binds the post's fields and answers it, as the engine leaves out a state that does not parse.

## Engine capacity

### SSR-270: A full engine answers service unavailable

- **Given** a request whose page or post the engine refuses because its queue is full (`EngineBusyException`)
- **When** it is answered
- **Then** it answers `503 Service Unavailable` with `Retry-After: 1`, as ASP.NET Core's concurrency limiter answers a full queue, instead of a `500`.

## Content security

### SSR-273: HTML documents carry a content security policy

- **Given** an app outside development
- **When** it answers an HTML document (a page, a not found, the native-only stand-in)
- **Then** the answer carries `Content-Security-Policy: default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: https:; media-src 'self' data: https:; font-src 'self' data:; connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'self'`, which `SsrOptions.ContentSecurityPolicy` replaces and an empty value turns off; a policy the app set itself is kept, a non-HTML answer carries none, and development carries none (its reload channel is an inline script).

## Offline form script

### SSR-276: A change posted offline is posted again online

- **Given** a page whose field posts its changes (`data-change`)
- **When** its change is posted while the connection is down
- **Then** the change stays queued, the form is marked `data-aioros-sync="offline"`, and the change is posted again with the form's values at that moment (a change made meanwhile included) as soon as the browser is back online, or after a backoff of 1, 2, 4 seconds up to 30, the mark removed once it is answered: a change is a binding, posting it twice changes nothing more).

### SSR-277: A button posted offline is not posted again

- **Given** a page whose button posts a command
- **When** it is pressed while the connection is down
- **Then** the post is not sent again on its own and the form is marked `data-aioros-sync="unsaved"` until a later post is answered: a command whose request reached the server but whose answer was lost would otherwise run twice, as browsers never resend a post.

### SSR-278: Leaving with unanswered edits asks first

- **Given** a page's form
- **When** the visitor leaves it (closing or reloading the tab, or following a link the framework's script navigates) while a field's value differs from the one the server last answered, or a post is queued or unsaved
- **Then** the browser asks first (`beforeunload`, and a confirmation before a client navigation, which stays on the page when refused); a field typed back to its value, or a page whose fields all hold the server's values, leaves without asking).

### SSR-279: Edits kept in the browser are offered back

- **Given** a page with fields the visitor edits
- **When** the page is opened again before the edits are answered (a closed tab reopened, the address visited again; a reload whose fields the browser restores itself needs nothing)
- **Then** the framework's script, which kept them in the browser (IndexedDB, per page address), shows a notice (`.aioros-draft`, `role="status"`) offering to restore them or discard them, and applies them only when asked; a draft whose values the page already holds is not offered, and an answered post removes the page's draft; the document is marked `data-aioros-draft="saved"` or `"none"` as the page's draft is kept or removed).

### SSR-280: A stale page is shown anew keeping its edits

- **Given** a page in Chromium whose form carries a travelling state the server cannot open (`_s0`) and a field the visitor has edited
- **When** a post's answer says the page is stale (`409` with `X-Aioros-Redirect` naming the page's own address, SSR-275)
- **Then** the script fetches the page anew and shows it in place, without a reload and without asking to leave: the field keeps the visitor's edit, which travels with the next post; the server bound and ran nothing. A page whose stale answer names another address is loaded there.

*Precedent: Phoenix LiveView's form recovery when a view mounts again on a stale session; Gmail and Google Docs keeping unsaved edits across a forced refresh.*

### SSR-293: Fields whose values go nowhere are not the visitors edits

- **Given** a page in the browser with a field marked `data-aioros-local` (a radio group whose first radio carries the mark counts as marked), a text field without the mark and a link
- **When** the visitor changes only the marked fields and follows the link or leaves
- **Then** the browser asks nothing and no draft is kept for them; when the visitor edits the unmarked field, leaving asks first, as SSR-278 says.

### SSR-302: A post on its way is not an unsaved change

- **Given** a page in the browser with no field edited whose post is still waiting for its answer (a button with no command answered by the engine)
- **When** the visitor follows a link of the page to another page, and that post's answer lands later
- **Then** the page is left without asking: a post on its way is not an unsaved change (it reached the server); a field edited and not yet posted, or a post kept for when the network is back, still asks (SSR-293, SSR-277). The post is left behind: its answer, when it lands, is not applied, so the link's page stays shown at its address, and a press on that page is posted at once rather than ignored as if the post left behind were still pending (SSR-298; found in [#80](https://github.com/singularengine/aioros/issues/80)).

### SSR-303: Links to their own page fragment are the browsers

- **Given** a link to a fragment of its own page (`href="#"`, `href="#pricing"`)
- **When** the visitor follows it
- **Then** the script lets the browser follow it (the address takes the fragment, the page scrolls to its target) and fetches nothing, asks nothing and leaves the page as it is.

*Precedent: Turbo, which does not visit same-page anchors; the browser's own fragment navigation.*

### SSR-1006: Enter on a focused link follows it in place, Space does not

- **Given** a page in Chromium with a link to another page of the app (`<a href="/files">`) that has the focus
- **When** the visitor presses Space, then Enter
- **Then** Space follows nothing, and Enter follows the link once, in place: the address becomes `/files` and the page's window keeps its state (no document is loaded), the only request being the one for `/files`.

*Precedent: HTML's activation behavior of the `a` element, which a `keydown` of Enter fires as a `click` and Space does not; the desktop follows the same links on Enter (DESKTOP-172, DESKTOP-174).*

### SSR-1016: The page's script tells when the modules it asked for have loaded, and which did not

*Precedent: `document.fonts.ready` and the `ready` promise of the Web Animations API (`Animation.ready`), which resolve once what the page asked for is usable; the script loads each module only for the elements that need it (`importWhenPresent`), so only the page knows which it asked for.*

- **Given** a page in Chromium holding an element that needs a module (a copy button, `data-aioros-copies`)
- **When** a test awaits `aioros.modules()`
- **Then** it resolves with an empty list, once the module has loaded (its request has completed).
- **Given** the same page, the module's request answered with HTTP 500
- **When** a test awaits `aioros.modules()`
- **Then** it resolves with a list holding only the module's path (`../copy/...js`), as a module that failed to load is counted and not thrown.

### SSR-315: A sent draft is not offered back on the same page

- **Given** a page in Chromium with a text field the visitor types into (kept as a draft, SSR-279) and a button whose answer clears the field (a chat's Send)
- **When** the visitor presses the button and the answer comes back
- **Then** no notice of unsaved changes (`.aioros-draft`) appears: the notice offers the edits of an earlier visit and is shown once, when an address is opened, never after an answer on the same page; the sent draft is removed (`data-aioros-draft="none"`) and the page opened again offers nothing.

### SSR-430: A password is never kept in a draft

- **Given** a page in Chromium with a password field and a text field the visitor edits
- **When** the edits are kept as a draft (SSR-279)
- **Then** the draft holds the text field and never the password, and a page opened again offers only what the draft holds.

*Precedent: browsers, which exclude password fields from form restoration; OWASP's guidance not to keep credentials in browser storage.*

## Code updates

### SSR-284: Code edits drop plans and notify the browser

- **Given** a running app in development
- **When** the runtime applies a C# edit (`dotnet watch` calls the `MetadataUpdateHandler`'s `UpdateApplication` with the updated types)
- **Then** `CodeUpdates` yields a `CodeReloaded` naming those types (none when the runtime names none), the cache drops every plan and the development channel sends a `reload` event, so the open tab refreshes in place with its state as it does after a XAML edit (SSR-09) and no manual reload is needed.

*Precedent: Blazor's and .NET MAUI's `MetadataUpdateHandler`, which re-render the components after a hot reload; React Fast Refresh, which re-renders on a code edit and keeps the state.*

### SSR-530: Stopping a development host logs no error

- **Given** an app started in development with `BackgroundServiceExceptionBehavior.StopHost`, a development tool's process to watch and a recorded log
- **When** the host is stopped and disposed, or disposed without being stopped, as a test's `await using` does
- **Then** every background service of the framework (the code edits' forwarding, the plans' invalidation, the warm-up and the tool's watch) ends as completed, not cancelled or faulted, and neither the host nor the framework logs anything at warning or above
- **When** the event bus the plans' invalidation reads fails with an error of its own
- **Then** that error still faults the invalidation, so a real failure is never taken for a stop.

*Precedent: .NET's `Host`, which does not log a background service's cancellation as an error once it has been asked to stop ("This isn't an error condition"), and the worker service template of the .NET documentation, whose `ExecuteAsync` catches `OperationCanceledException` when its stopping token is cancelled and exits normally.*

## Development script

### SSR-285: A page refreshes in place when its development channel comes back

- **Given** a page open in development
- **When** its development channel ends (the app restarted, because `dotnet watch` restarts it for an edit hot reload cannot apply) and the browser reconnects to it
- **Then** the page refreshes in place with its state as after a `reload` event (SSR-09), so the edit shows without a manual reload; the channel starts with `retry: 250`, so the browser reconnects within a quarter of a second of the app being back rather than after its default of about three seconds; the first connection of a page does not refresh it.

*Precedent: Vite's client, which pings the dev server after its socket closes and reloads the page once the server answers again; Next.js, which reloads after `next dev` restarts.*

### SSR-286: Open streams end when the app stops

- **Given** a development channel and a live page's stream open
- **When** the app stops (`dotnet watch` restarting it, a deploy, `SIGTERM`)
- **Then**
  - Both streams end at once and the app exits without waiting for its shutdown timeout (30 s by default), so a restart for an edit hot reload cannot apply takes the time of the build and the start, and the browser reconnects to the new app (SSR-285).
  - Measured on the starter: an open development channel held a `SIGTERM` for 30,047 ms, against 51 ms without it.

*Precedent: the installed app's `/_live` stream, which ends on `ApplicationStopping`; SignalR, which closes its connections when the host stops.*

### SSR-288: Faults show over the page and clear once fixed

- **Given** a page open in development
- **When** a navigation, an in-place refresh or a post is answered with a fault (SSR-287)
- **Then** the page stays as it is and the fault is shown over it, with its type and message, `file:line`, the source lines with the failing one marked and the stack, instead of the browser leaving for the developer exception page (where no script reconnects, so the tab stayed on the error after the fix)
- **When** the code is fixed and the development channel sends `reload`
- **Then**
  - The fault is cleared and the page refreshes in place; a document answered with a fault shows it and reloads itself on the next `reload`.
  - A `build` event with errors (SSR-289) is shown the same way, `Build failed` with each error's code, message, `file:line:column` and source lines, until a `build` event with none clears it.

*Precedent: Next.js's dev overlay, which dismisses itself once the error is fixed and Fast Refresh applies the fix.*

### SSR-454: A page in development names the sources it is composed from

- **Given** a page composed from a layout and its own XAML, in an app running in development
- **When** the page is answered, as a document or to an in-place navigation
- **Then** its head carries `<meta name="aioros-sources">` whose content is the JSON array of its sources, outermost layout first (`["Pages/Layout.axaml","Pages/inbox/Page.axaml"]`), and a navigation to another page replaces it with that page's own, from the new document or from the plan answer, which carries the sources as `"o"`
- **When** the same app runs in production
- **Then** no page carries it.

*Precedent: Vite's module graph, where each module knows the files it imports, so an update reaches only the modules whose graph contains the changed file ([Vite HMR API](https://vite.dev/guide/api-hmr)).*

### SSR-455: A reload says whether its source composes pages

- **Given** an app whose pages are composed from `Pages/Layout.axaml`, `Pages/inbox/Page.axaml` and `Pages/outbox/Page.axaml`
- **When** `Pages/inbox/Page.axaml` is reloaded
- **Then** the development channel sends `event: reload` with `{"source":"Pages/inbox/Page.axaml","scoped":true}`
- **When** a source no page is composed from is reloaded (`App.axaml`, a style, a resource dictionary, a component)
- **Then** it sends `{"source":"App.axaml","scoped":false}`.

### SSR-456: Only the open pages composed from the changed source refetch

- **Given** a page open in development
- **When** a `reload` names a scoped source the page is not composed from
- **Then** the page does not refetch
- **When** a `reload` names one of its sources, or after an in-place navigation, one of the new page's sources
- **Then** it refetches in place as after any reload (SSR-09).
- Measured before the change: with six pages open, every edit refetched all six, and the edited page's frame took 3.6 times as long as with one page open.

*Precedent: Vite's HMR, which updates only the modules whose import graph contains the changed file, and reloads the page only when no module accepts the update ([Vite HMR API](https://vite.dev/guide/api-hmr)).*

### SSR-457: A change to an application source refetches every page

- **Given** a page open in development
- **When** a `reload` names a source that is not scoped (SSR-455), such as `App.axaml` or a style
- **Then** the page refetches, since such a source can change any page.

### SSR-458: A reload that names no scoped source refetches as before

- **Given** a page open in development
- **When** a `reload` carries plain text instead of a scoped source (a code edit's `code`, or a server older than SSR-455 that sends the bare source)
- **Then** the page refetches, as every page did before SSR-456.

## Design reload

### SSR-459: A reloaded page is answered before its plan is verified

- **Given** an app in development, a page whose plan was cached, and one of the app's XAML sources reloaded since
- **When** the page is requested
- **Then** the engine answers it without compiling a plan (`IPageEngine.AnswerAsync`), so the answer does not wait for the plan's second compile and its verification
- **When** that answer is written
- **Then** the page's plan is compiled and verified afterwards (`IPageEngine.RenderAsync`) and kept, so the next request is answered from it; a plan that fails is not kept and the page is answered by the engine with its failure, as before.
- Without a reload since the app started, a page is rendered and verified before it is answered, as before.

*Precedent: Vite, which only transpiles a module to serve it and leaves type checking to a separate process (`tsc --noEmit --watch`), so the edit shows before it is checked ([Vite features](https://vite.dev/guide/features#transpile-only)).*

### SSR-460: A page's verifications after reloads are coalesced

- **Given** a reloaded page whose plan is being verified
- **When** it is requested again while the verification runs
- **Then** no second verification starts alongside it: once it ends, one more runs for the latest request, and none after
- **When** a source is reloaded again while the verification runs
- **Then** the plan it compiled is not kept, since it was compiled from the XAML before the reload, and the next request answers first and verifies again.

### SSR-465: A reloaded page whose model reads a request's service after the request still verifies

- **Given** an app in development, a reloaded page whose model reads a scoped service lazily (as a query on an EF `DbContext` does), answered first (SSR-459)
- **When** its request has ended and its scope is disposed before the plan is verified
- **Then** the plan is verified with models loaded for the page in a scope of its own, from the request's address, route values, query, cookies and user, as a request loads them; it is kept, and the request's models are not read after the request.

*Precedent: ASP.NET Core's guidance for background work after a request, which creates its own scope (`IServiceScopeFactory.CreateAsyncScope`) instead of using the request's services ([Use scoped services within a BackgroundService](https://learn.microsoft.com/aspnet/core/fundamentals/host/hosted-services#consuming-a-scoped-service-in-a-background-task)).*

### SSR-461: A reload failure carries its line and column

- **Given** a page open in development
- **When** a saved source does not load (ENGINE-447)
- **Then** the development channel sends `event: failure` with `{"source":"Pages/inbox/Page.axaml","message":…,"line":3,"column":6}`, the line and column omitted when the loader names none.

### SSR-462: A page in a design tool reports failures to the tool

- **Given** a page in development opened by a design tool, which sets `window.aiorosDesign` before the page's scripts run (as a browser's DevTools protocol does with `Page.addScriptToEvaluateOnNewDocument`)
- **When** the development channel sends a `failure`, a refresh is answered with a fault, or a build fails
- **Then** the page shows no fault over itself and stays as it is; the failure is dispatched on `window` as an `aioros:failure` event whose `detail` holds it (`{"source","message","line","column"}` for a reload, the fault for a fault, `{"build":[…]}` for a build), and posted to the parent window when the page is framed
- **When** the same page is opened without the tool
- **Then** the faults show over it as before (SSR-288).

*Precedent: React DevTools, whose hook (`__REACT_DEVTOOLS_GLOBAL_HOOK__`) is installed before the page's scripts run and is how the page talks to the tool; Storybook's preview, which reports its errors to the manager over `postMessage` instead of showing them in the story.*

### SSR-463: A development reload keeps open popovers

- **Given** a page in development with a popover open (a menu, a flyout)
- **When** a `reload` refetches it in place
- **Then** the popover is still open after the morph, where a navigation or a post's answer closes it (`resetPopovers`).

*Precedent: React Fast Refresh, which keeps the components' local state across an edit.*

### SSR-464: A development reload keeps the checks and selections the person changed

- **Given** a page in development whose check box, radio button and select the person changed without posting
- **When** a `reload` refetches it in place and the server's render has the same values it had in the page's last answer
- **Then** the check box, the radio button and the selected option keep the person's values
- **When** the server's value of one of them changed since the page's last answer
- **Then** that one takes the server's value
- **When** the page is answered for a navigation or a post
- **Then** every field takes the server's value, as before.

*Precedent: Firefox, which restores the state of the form controls the person changed when the page is reloaded; React Fast Refresh, which keeps the components' local state across an edit.*

## Development faults

### SSR-287: Page errors are answered with their fault

- **Given** the app in development and a page request that throws (its model, a loader, a command)
- **When** the error reaches ASP.NET Core's developer exception page
- **Then**
  - Aioros answers it: a request of the navigation script (`X-Aioros-Navigation: 1`) gets `500` with `X-Aioros-Fault: 1` and a JSON fault naming the innermost exception's type and message, the first stack frame in the app's own sources (a file under the content root, outside `obj` and `bin`) as its path relative to the content root, its line and column, the source lines around it (two before and two after) and the whole stack; a document request (`Accept: text/html`) gets a `500` HTML document showing the same fault with the development script, so it reloads itself once the code is fixed; any other request (an API's) gets the developer exception page as before; without an app frame the fault has no file; when the app's frames have no line (a method .NET Hot Reload replaced carries none), the fault names the first frame of the app's own code (a method of a type in the app's namespace, `IHostEnvironment.ApplicationName`) as `at Starter.Models.HomeModel.get_Message` instead.
  - `AddAiorosPages` registers it in development only.

*Precedent: Next.js's dev overlay (the error, the source frame with its code, the call stack); ASP.NET Core's `IDeveloperPageExceptionFilter`, the hook the developer exception page calls.*

## Development build

### SSR-289: The builds errors reach the page

- **Given** the app in development started by `aioros dev` with a development token (`Aioros:DevelopmentToken`)
- **When** the tool posts the build's errors to `/_aioros/dev/build` from the loopback address with that token
- **Then** the development channel sends a `build` event naming each error's file relative to the content root, its line, column, code and message, with the source lines around it (SSR-288 shows them)
- **When** it posts an empty list
- **Then** the channel sends a `build` event with no errors; a post without the token, with another one, from another address, or when the app has no token, is refused with `403` and nothing is sent.

*Precedent: Next.js's and Vite's overlays showing a compile error with its code frame and clearing once it is fixed.*

## Local field

### SSR-292: Fields whose values go nowhere are marked local

- **Given** a page with fields whose values go nowhere, as a showcase's are (a text box, a check box, a toggle switch and a radio group not bound to write back), and fields that do (a text box bound two way, a check box bound two way, and a text box named `x:Name` that another control may read by `#name`)
- **When** the page is written
- **Then** each of the first carries `data-aioros-local` right after its `name`, and none of the second does.

## Data table

### SSR-299: A planned post binds the changed field after the others

- **Given** Aioros.Cosmo's data table with its second row selected, answered from its plan
- **When** a post names the header's check box in `_chg`, checked, with the rows' check boxes as the page wrote them (the second checked, the others absent)
- **Then** the plan binds the changed field after the others, as the engine does (ITEMS-117): every row is selected
- **When** a post names the fourth row's check box, checked
- **Then** the second and fourth rows are selected and no other.

## Plan parity

### SSR-300: Every field of every input kind agrees with the engine

- **Given** a page with a field of each input kind (a text box, a check box, a select, a radio group bound to an enum through a converter, a check box bound to an enum through a converter, and a check menu item bound through a list's index) in a precompiled view
- **When** its plan is verified against the engine (decision "Deterministic plan coverage")
- **Then** every sample of every field agrees: posted as the browser posts it, the whole form with that field changed and named in `_chg`, through the plan into one load of the models and through the engine into another, both leave the same page, compared through the plan's render.

### SSR-301: A field the plan binds otherwise is named

- **Given** the same page and a field resolver whose binding of the text box writes nothing
- **When** the plan is verified against the engine
- **Then** the text box's samples are named as not agreeing, with where the two pages differ, and every other field's agree.

### SSR-304: A field that diverges is named and left to the engine

- **Given** the page of SSR-300 with a field resolver whose binding of the text box writes nothing
- **When** the app warms up with its posts verified (`aioros build`'s warm-up; the host that serves the app does not verify, since a verification's posts would change models or services the app shares)
- **Then** the warm-up's report names the text box (`WarmupFieldDiverges`, with the page's route and the field) and leaves it to the engine: a post that changes the text box (named in `_chg`) is answered by the engine, whose model takes the posted text, while a post that changes the check box is still answered from the plan; a page whose loads give the same model instance (one the app shares) is not verified.

### SSR-306: A page that renders differently on each load is not verified

- **Given** the page of SSR-300 whose model's title differs on every load (live data, a clock)
- **When** its posts are verified
- **Then** it is not verified: two loads with no post render differently, so the result says so (`Volatile`) and holds no verdict, and `aioros build`'s report names it (`posts not verified: its render changes from one load to the next`) instead of leaving its fields to the engine.

### SSR-307: A post the plan leaves to the engine says why

- **Given** the page of SSR-300 and a field resolver that cannot bind the text box (no binding for its kind)
- **When** its posts are verified
- **Then** each sample the plan leaves to the engine says why, as `PlanForms.Refusal` tells it without binding anything: `the plan does not bind it: fields it cannot bind: f0 (text)`; the reasons it tells are travelling states the plan cannot restore, fields it holds no description of, fields it cannot bind and kept fields the post carries, whose values only the engine shows.

### SSR-309: A posts local inputs show their posted values

- **Given** a page whose plan holds local inputs (ENGINE-310)
- **When** a post changing them is answered
- **Then** the page in the answer shows the posted values: through the plan when it binds the post, and when the engine answers a post the plan renders (`planAnswers`), its local values taken from the post as the engine's controls took them; the next request with no post renders the values the trace saw.

### SSR-310: A post carrying a field the plan cannot show is rendered by the engine

- **Given** a page whose plan holds an input it has no description of (a three-state check box a style of the page moves when checked, ENGINE-320) beside a text box bound two way
- **When** a post changing both is answered
- **Then** the engine answers it with its own render, in which the check box is checked and the model takes the text: a post carrying a field the plan cannot show (one it holds no description of, or a kept field) is never rendered through the plan (`planAnswers`).

## Engine plan answer

### SSR-305: The engine runs the press and the plan answers

- **Given** a page with a reusable plan whose post presses a button only the engine runs (Avalonia runs in the process and the command is not listed as running anywhere)
- **When** the post is answered
- **Then**
  - The engine binds and runs it without writing its answer (`planAnswers`), and the answer is the plan's render of the models the command left (the pressed title); when the page has no cached plan yet, the engine writes the answer as before.
  - A post carrying a travelling state the plan has no node for, a file, or one that left a prompt open keeps the engine's answer (ENGINE-309).

## Precompile report

### SSR-308: Fields a disabled fieldset holds are not posted

- **Given** a page whose closed dialog holds fields inside its disabled fieldset (as the modal script disables it), nested fieldsets included
- **When** its posts are verified
- **Then** those fields are not part of the form the verification posts, as the browser's form model leaves out every field a disabled fieldset holds; the fields outside it are.

## Local proof

### SSR-311: An input outside the guarantee no verification proved is answered by the engine

- **Given** a page whose plan holds an input outside the guarantee (a text box a style of the page bolds by its text, `TextBox[Text=x]` setting its `FontWeight`, a selector by a value no state stands for, which the plan does not follow) that no verification has proven
- **When** a post typing `x` in it is answered
- **Then** the engine answers it with its own render (the text box's weight as Avalonia gives it), never the plan, not even to render the engine's answer: an input outside the guarantee is the page's own state on the web only once its domain was walked.

### SSR-312: Verification proves the inputs outside the guarantee whose domains agree

- **Given** a page with two inputs outside the guarantee, a toggle button of the page's own control theme whose checked look the theme sets (`^:checked /template/ Border`) and the text box of SSR-311, and a page holding only that toggle button
- **When** both pages are verified as `--precompile` verifies them
- **Then** each sampled value of each input's domain (the values `LocalDomains` walks, ENGINE-322) is posted through the plan and through the engine in the light and the dark theme: on the first page the toggle button, whose every value agrees, is proven and the text box, whose value `x` disagrees, is not, the report naming it with the value, the theme and where the two renders part; the second page's toggle button is proven, recorded in the plans file under its page (`proven`) and read back from it, and a post checking it is answered by the plan, without the engine.

### SSR-313: A value the plan never learned fails its field not the page

- **Given** a page whose plan learned the values it shows (a path icon whose data a converter gives from a text box's two-way bound text, learned for the text the page was compiled with)
- **When** the page is verified as `--precompile` verifies it and a sample posts a text the plan never learned
- **Then** the verification does not fail the page: the field's verdict does not agree and says the plan does not hold the value, the engine answers that field's posts, and the page is precompiled.

### SSR-314: Locals are not bound for models the plan cannot write

- **Given** a page whose plan learned the values it shows and holds a local input
- **When** the engine has answered a post the plan was to render (`planAnswers`) and its command left a value the plan never learned in the models
- **Then** the plan's local inputs are not bound (`PlanForms.BindLocals` writes nothing and says so, since the plan cannot describe the page for those models), no error is raised, and the answer is the engine's render of the models with the plan's stylesheet joined before its own, as any answer the engine renders is (the browser keeps the plan's stylesheet; a render the plan cannot write lost the classes only the engine's holds, a code block its preserved whitespace).

## Model

### SSR-316: An expander posts its own toggle only

- **Given** a page in Chromium with a two-way `Expander` (`<details data-change>` and its hidden check box) holding a plain text field with no `data-change` of its own and a check box marked `data-change`, and a button after it
- **When** the visitor types in the field and clicks the button
- **Then** one post is sent, naming the button (`_btn`) and no `_chg`: the field's `change` on blur posts nothing, as a plain text box posts nothing on change (TEXT-41)
- **When** the visitor ticks the check box
- **Then** its own change is posted (`_chg` names it)
- **When** the visitor closes the expander
- **Then**
  - The expander's own check box is posted (`_chg` names it).
  - A `<details>` marked `data-change` speaks for its own toggle, unlike a list's box, which speaks for the fields inside it (ITEMS-116).

*Precedent: Radix's controlled `Collapsible`, whose `onOpenChange` fires only for its own toggle.*

### SSR-452: A bound dialog posts its own state only

- **Given** a page in Chromium with an open marked dialog bound two way (`<dialog data-aioros-modal data-change>` and its hidden check box) holding a plain text field with no `data-change` of its own, a check box marked `data-change`, a button and a closing button
- **When** the visitor types in the field and clicks the button
- **Then** one post is sent, naming the button (`_btn`) and no `_chg`: the field's `change` on blur posts nothing, as in an expander (SSR-316)
- **When** the visitor ticks the check box
- **Then** its own change is posted (`_chg` names it)
- **When** the visitor closes the dialog
- **Then**
  - The dialog's own check box, which the modal script unchecks, is posted (`_chg` names it).
  - Any container marked `data-change` that holds its own hidden check box (`<details>`, a marked dialog, a flagged panel) speaks for that check box only; a container without one, as a table's box (ITEMS-116), speaks for the fields inside it.

*Precedent: Radix's controlled `Dialog`, whose `onOpenChange` fires only for its own open state; found in [#99](https://github.com/singularengine/aioros/issues/99).*

### SSR-453: A bound flag posts its own state only

- **Given** a page in Chromium with a library panel whose flag is bound two way (`data-aioros-flag="IsOpen" data-aioros-on data-change` and its hidden check box) holding a plain text field with no `data-change` of its own, a check box marked `data-change`, a button and the flag's flipping button
- **When** the visitor types in the field and clicks the button
- **Then** one post is sent, naming the button (`_btn`) and no `_chg`
- **When** the visitor ticks the check box
- **Then** its own change is posted (`_chg` names it)
- **When** the visitor clicks the flipping button
- **Then** the panel's own check box is posted (`_chg` names it), as SSR-227 says.

*Precedent: Radix's controlled `Collapsible`, as SSR-316; found in [#99](https://github.com/singularengine/aioros/issues/99).*

### SSR-317: A press during a change post is sent after it

- **Given** a page in Chromium with a field marked `data-change` and a button
- **When** the visitor changes the field and presses the button while the change's post is still waiting for its answer
- **Then** the press is kept, not ignored: no second request is sent until that answer has been applied, and then one post is sent that names the button (`_btn`) and no `_chg`
- **When** the change's answer no longer writes that button
- **Then**
  - The press is dropped and nothing is posted for it.
  - A press during a post that was itself a press stays ignored (SSR-298).

*Precedent: htmx's `hx-sync="queue"` and LiveView's channel, which keep a form's events in order rather than dropping them.*

### SSR-318: Text typed during a change post is kept

Given a page in Chromium with a field marked `data-change`, a text field the server writes with a value and a second text field, when the visitor changes the first field and, while its post is still waiting for its answer, types in the text field, then, whether the visitor stays in it or moves on to the second, the answer that lands leaves the typed text and the focus where the visitor left them, as the page's other content takes the answer; a text field the visitor did not touch during that post takes the answer's value.

*Precedent: LiveView, which never overwrites a focused input and tracks `phx-feedback` for fields used since the render; React's controlled inputs in a transition, which keep what was typed during it.*

### SSR-433: A press held during a change is dropped when the list changed

- **Given** a page in Chromium with a field marked `data-change`, a list whose shape mark (`_shape`) the answer changes, and a button of the list with no key of its own
- **When** the visitor presses the button while the change's post waits (SSR-317) and the answer changes the mark
- **Then** the press is dropped and nothing is posted for it, as the button may now stand for another item; when the mark does not change, the press is sent as SSR-317 says.

### SSR-435: A draft is offered only to the user who wrote it

- **Given** a page in Chromium whose visitor is signed in (`HttpContext.User`)
- **When** the visitor edits a field (a draft, SSR-279)
- **Then** the draft is kept under a scope the server writes in the `aioros-draft-scope` cookie, sealed with ASP.NET Core Data Protection, so it names nobody; the same user is offered the draft again; when another user signs in on that browser the cookie is replaced and that user is not offered it; when no one is signed in the cookie is removed and the draft is not offered.

*Precedent: Next.js and Remix sessions keyed per user; ASP.NET Core's claims-bound antiforgery tokens.*

### SSR-436: A draft without a scope stays with the visitors not signed in

- **Given** a page in Chromium whose visitor is not signed in
- **When** the visitor edits a field
- **Then** the draft is kept per browser as SSR-279 says and offered to a visitor not signed in; when a user signs in on that browser, that older draft, which has no scope, is not offered to them.

## Kept page state

*Precedents: Livewire persists a component's public properties between requests in a snapshot it checksums and still treats as untrusted input; Blazor's `[PersistentState]` persists the members a component names, protected with Data Protection; ASP.NET Web Forms' view state travelled in a hidden field signed with a MAC, written on every page. The build describes a page's view-model graph (`PageDefinition.Snapshot`, GENERATOR-697), and a post's `_k` carries what differs from the graph its loaders built (design audit `docs/audits/2026-12-12-ui-state-across-posts.md`, decision "The framework snapshots a page's view-model graph"). These criteria drive the transport with a hand-written graph of one model's text members.*

*Retired: SSR-942, whose list restored after the member that builds it is GENERATOR-708.*

### SSR-501: Only the members a post changed travel

- **Given** a page whose definition describes its model's graph, served with the host's Data Protection seal
- **When** the page is requested, then a button changing one member is pressed
- **Then** the first answer writes an empty `_k` input, and the post's answer writes one `_k` input, sealed under a purpose naming the request's path, its visitor and the graph's digest, which only the host's seal for that purpose opens, to `Aioros.Keep` and a digest of that purpose (not the members' names), a line break, the format (`J`, plain JSON, under 512 bytes) and one entry holding the changed member alone (`{"g":[["0","",{"0":"1"}]]}`): the members still at the values the loaders gave a model created anew are left out.

### SSR-502: A kept state the server did not write is refused

- **Given** a page with kept members and a post's sealed `_k` from an earlier answer
- **When** the post presses a button with its `_k` tampered, as plain text, sealed by the host for another path, sealed under this page's purpose with another path written before its values, sealed for this page with a value that does not parse as its member's type, a member index the page's type does not have, a JSON array, a culture that does not exist or a compressed body that does not decompress, or longer than 65,536 characters
- **Then** each is answered `303` back to the page, and the command does not run.

### SSR-503: Kept state reaches a model created again after the command

- **Given** a page whose model takes its loader's data and has no `Receive`, so the loaders run again after a command and the model is created again
- **When** a post restores kept members and its command changes another one
- **Then** the answer shows every kept member as the post left it, carried onto the model created again, while a member that is not kept shows the new model's value.

### SSR-504: Kept state is restored before the fields and the command

- **Given** a page whose kept member is read by its command and whose bound field writes another kept member
- **When** a post carries both the sealed `_k` and the field
- **Then** the command sees the kept value restored, and the field's posted value wins over the kept value of the member it is bound to.

### SSR-505: A kept state opens only for the page and the visitor it was written for

*Precedent: ASP.NET Web Forms' ViewState MAC with `ViewStateUserKey`, which binds a page's state to its user; Data Protection's purposes.*

- **Given** a page `/kept/{id}` with kept members, a `_k` written for visitor A on `/kept/1`, and a `_k` written for the signed-in user Ada on `/kept/1`
- **When** A posts its `_k` to `/kept/2`, visitor B (another `aioros-visitor` cookie) posts A's `_k` to `/kept/1`, and the signed-in user Bob posts Ada's `_k` to `/kept/1`
- **Then** each is answered `303` back to its page and the command does not run, while A posting its own `_k` to `/kept/1` and Ada posting hers answer `200` with the kept values restored.

### SSR-506: A kept state expires

- **Given** a page with kept members, the option `KeptStateLifetime` at its default of 8 hours, and the server's clock a `FakeTimeProvider`
- **When** a `_k` is posted 7 hours after it was written, and another one 8 hours and 1 second after it was written
- **Then** the first is restored, and the second is answered `303` back to the page without running the command.

### SSR-507: Without a seal nothing is kept

- **Given** a web host whose `IStateSeal` registration was removed
- **When** a page with kept members answers a post that changed one, and a post carries a plain `_k` naming a kept member
- **Then** the answer writes no `_k`, and the post carrying one is answered `303` back to the page without running the command.

### SSR-508: A kept state the app cannot take back is never a server error

- **Given** a page whose member's setter throws for a value it was given before (an index into a list that shrank)
- **When** a post's `_k` restores the value the setter now refuses
- **Then** the post is answered `303` back to the page instead of `500`, a warning names the page and the exception, and the page loaded anew answers its next post `200`.

### SSR-970: A page answered inside its kept layout carries its own kept state

*Precedent: the desktop builds a page's view models anew on each navigation (`DesktopNavigator`), so nothing a visit changed is back after the visitor leaves and returns; a region answer carries its kept state in `X-Aioros-Keep` (SSR-682), since the page's `_k` field is written after the page, in the part of the body a partial answer leaves out. Found in the lab's Catch, whose logbook, left after a catch was logged and opened again by its link, showed the earlier visit's "Logged a tench on the lake." on its next post.*

- **Given** a page inside a layout, its model's `From` kept in `_k` under a seal, whose field posts a new `From` answered with the region it sits in, and a second page in the same layout linked from it and linking back
- **When** a visitor posts `5`, opens the second page, comes back to the first by its link (both answered as the page alone inside the kept layout, `X-Aioros-Partial`), and posts again
- **Then** each partial answer carries `X-Aioros-Keep` (empty for a navigation), the form's `_k` is empty after the navigations, and the last post restores the fresh model (`From` 10) rather than the first visit's `5`.

### SSR-974: A website whose page model is a singleton does not start

*The root of a page's graph is the one object a restore always writes into, since the request builds it. A model the container holds for every request (`AddSingleton`) would take every visitor's post, so each visitor would be shown the last one's state; ASP.NET Core's guidance keeps per-request state out of singletons, and Blazor scopes a circuit's state to its circuit. The desktop has one window, where a singleton model is one model.*

- **Given** a page that keeps its visitors' state, whose model type the app registers with `AddSingleton`, beside the same page with its model registered with `AddScoped` and with no registration
- **When** the website maps its pages
- **Then** the singleton refuses to start with `InvalidOperationException` naming the route and the model, saying every visitor would be shown the state the last one posted and offering `AddScoped`, `AddTransient` or no registration, and the other two start.

### SSR-963: A snapshot holding nested groups opens

*Found in the lab's Apiary on the snapshot's first pack: its graph holds structs and tuples inside entries, and the `_k` wrapper was parsed four levels deep, so its second post was refused as stale.*

- **Given** a page whose graph writes its note inside six nested groups (structs within tuples), under the host's Data Protection seal
- **When** a button changes the note, then another button reads it
- **Then** both posts answer `200` and the second command sees the note the first wrote.

### SSR-964: A member whose loaded objects moved keeps its list as built and what the post changed on its objects

*Precedent: React Router and Remix revalidate the loaders' data after an action; React reconciles a keyed list, keeping each item's state where its key went.*

- **Given** a board whose cards are loaded from a store (Apples, Bread, Cheese), with no key field, written as the build would describe it, under a seal
- **When** a post ticks Bread, picks Cheese and adds a Dates card, the store then gets Zest inserted first, and the next post restores that post's kept state
- **Then** it is taken back; the board's cards are Zest, Apples, Bread, Cheese as the loaders built them (the Dates card the post added stays out, the list being the loaders'), Bread is ticked, and the picked card is the loaders' Cheese, found by its identity rather than at the place it had.

### SSR-965: What a post changed is kept under a member whose loaded values change on every post

*Precedent: the desktop loads once and keeps what the visitor changed; a loader that stamps its data with the time or a seed must not make the web forget it.*

- **Given** the board whose loader stamps every card with the number of the post that loaded it
- **When** one post ticks Bread, the next restores it, adds a Dates card, ticks Cheese and picks Apples, and a third post restores that
- **Then** the third post's cards are Apples, Bread ticked, Cheese ticked and Dates, its picked card is its own Apples, and the stamps are the third load's.

### SSR-966: What a post changed follows an object the loaders swapped with another of its type

- **Given** the board, once with no key field and once with its first field named `Id`
- **When** a post ticks Apples and picks Bread, the store then swaps Apples and Bread (and, with a key, relabels Apples "Green apples"), and the next post restores that post's kept state
- **Then** the tick is on Apples (or Green apples), now second, not on Bread, now first, and the picked card is Bread: each object is found by its key, or by its type and its values when it has none.

### SSR-968: An object whose identity another shared when the snapshot was taken is found only at its place

*Found in the lab's Cellar on this branch's pack: a wine row has no key field, only the record it wraps and its bottle count, so Barolo and Cuvée Aurore, both at two bottles, had the same identity; opening a Barolo bottle saved one bottle to the stock, and the next post found Barolo's old identity on Cuvée Aurore and took a bottle from it.*

- **Given** the board with no key field whose store holds two identical Apples cards and a Cheese card
- **When** a post ticks the first Apples card, the store then relabels that card "Apples, sliced", and the next post restores that post's kept state
- **Then** the tick is on "Apples, sliced", the card at its place, not on the other Apples card: an identity another object under the member shared when the snapshot was taken is not written (`i`), so that object is found only at its place, and an object's identity includes the identities of the objects it references.

### SSR-967: A baseline that does not parse is refused, one that does not match restores nothing it names

- **Given** the board and a kept state, sealed for it, whose entries tick Bread
- **When** its `b` is an array, holds a digest of another length or a member that is not a place, or its `i` holds a number, a digest of another length, a place under a member its `b` does not name, or is an array; then when its `b` and `i` are well formed but match nothing the loaders built; then when it carries no `b`
- **Then** each malformed one is refused as not parsing (the post is answered as stale, never an error), the one that matches nothing is taken back without ticking Bread, and the one without digests ticks Bread.

## Carried page state

*Precedent: the desktop keeps the view model, and the culture its code set, between clicks; Web Forms carried its view state on every answer, and Turbo Frames and LiveView's per-component diffs answer a part of the page without the rest.*

### SSR-680: The culture a view model chose stays for the posts after it

*Found in the lab's Babel, whose language, restored quietly, would leave the culture its change hook set behind.*

- **Given** the page of SSR-651, its `LanguageIndex` carried into its storage without its setter or change hook, as the build carries it, with a button whose command changes nothing, served once with its command run by the plan and once by the engine
- **When** a visitor picks Spanish, then presses the button twice, then loads the page anew
- **Then** both answers to the button are formatted in Spanish (`4,92`, `jueves, 12 de junio de 2025`) and carry `Content-Language: es-ES`, on both paths, and the page loaded anew is in the process's culture.

### SSR-681: The longest carried state is the app's to set

- **Given** a page whose carried note a command fills with 12,800 characters that do not compress below 4,096, in a host whose `SsrOptions.KeptStateMaxLength` is 4,096
- **When** the command runs, and a post carries a `_k` of 4,097 characters
- **Then** the command's answer writes a `_k` without the note, naming its place as left out (`"o":["0.2"]`), and logs a warning naming the member, the page and `SsrOptions.KeptStateMaxLength`, and the next post from it answers `200`; the long `_k` is answered `303` back to the page; and setting the option below 1,024 throws `ArgumentOutOfRangeException`.

### SSR-682: A region answer carries the page's new state

*Precedent: Turbo Streams update several parts of a page in one answer; Web Forms' partial postbacks (`UpdatePanel`) sent the new view state with the panel.*

- **Given** a page in Chromium with a slot region holding a field and a button, whose model, created anew for each post, carries `From` (10 from its loader), under the host's Data Protection seal
- **When** the field is changed to 5, then, with the hashes and the `_k` of that answer, to 6
- **Then** the page holds an empty `_k`; both answers are the region alone (`X-Aioros-Slot: 0`), the `_k` value being left out of what the hashes cover, and each carries its own sealed state in `X-Aioros-Keep`; the form's `_k` holds the second one once the answer is applied, and a post from the region's button, which sets nothing, finds 6 restored.

### SSR-683: A member whose hooks build what a post left out is restored through its setter

*Found in the lab's Catalog: its results, too large to carry, came back as the loader's while the query that builds them was restored quietly, so its items' posts no longer matched.*

- **Given** the page of SSR-681, whose carried `Count` names `Note` among the members its hooks build and has a replay writer that records it ran
- **When** a visitor presses Add, then has the note filled past 4,096 characters, then presses Add again
- **Then** the second answer's sealed state holds the count (2, the command adds one too) and names the note's place as left out (`"o":["0.2"]`), the third post restores the count through the replay writer, once, on Avalonia's thread, where the page's models are created (a hook may build an Avalonia object), and shows `Count 3`; the first two posts, whose states left nothing out, never replay it.

### SSR-943: A replayed member's hooks build on the thread that runs the post

*Precedent: Avalonia 12 ties every `AvaloniaObject` to the dispatcher of the thread that created it (`AvaloniaObject.Dispatcher`), and a geometry's `Bounds` reads its `Transform` through `VerifyAccess` (SSR-760). Found in the lab's Strata, whose section's `SectionY` hook builds the profile's `StreamGeometry`: every post after the first answered `500` ("The calling thread cannot access this object") from `BoundGeometry.Bounds`, because the post's models were created on the request's thread for the cached plan while the kept `SectionY` was replayed on Avalonia's.*

- **Given** a page whose plan is cached, whose model carries `Offset`, always restored through its setter, whose hook builds the `StreamGeometry` a `Path.Data` binds, and a button whose command adds one to it and that the plan runs
- **When** a visitor presses the button twice, so the second post restores `Offset` through its setter before the plan writes the page
- **Then** both posts are answered `200`, the second shows `Offset 2` and draws the line at that offset (`M0 2L40 2`): the plan applies the post to models created on the request's thread, so the setter replays there, while a post the engine runs still replays on Avalonia's thread (SSR-683).

### SSR-944: A post on a page whose models use Avalonia runs on Avalonia's thread

*Precedent: Avalonia 12's thread affinity (SSR-760), and the desktop, where a view model and what it builds live on the UI thread that runs every click; Blazor Server runs a circuit's events on its synchronization context. Found in the lab's Strata, whose page is planned and whose `Nudge` command, which builds a `StreamGeometry`, runs on the engine: the post's models were created on the request's thread for the cached plan, and the engine refused them, answering 500 ("Path.Data holds a StreamGeometry created on another thread").*

- **Given** a page whose plan is cached, marked `ModelsUseAvalonia`, whose model's constructor builds the `StreamGeometry` a `Path.Data` binds and whose `Offset` hook builds it again, carried and always restored through its setter, a button whose command adds one to it and that only the engine runs, and a button whose command the plan runs
- **When** a visitor presses the engine's button, then the plan's, then the engine's again
- **Then** each post is answered `200` and the last shows `Offset 3` and draws `M0 3L40 3`: the post's models are created on Avalonia's thread, the plan binds and runs its post there, and the engine runs its own on the same models.

## Prefetch

### SSR-511: A prefetch of a page without a plan is not rendered by the engine

- **Given** a page whose plan cannot be kept, so the engine answers its requests, a page never compiled yet, and a page whose plan is cached
- **When** the script prefetches each, as it does when a link is pointed at (`X-Aioros-Prefetch: 1`), three times, and then navigates to the first
- **Then**
  - Each prefetch of the first two is answered `204 No Content` with `Cache-Control: no-store`, before any loader runs, and the engine renders nothing for them; the navigation is answered `200` by one engine render, so pointing at links on the way to a click no longer queues an engine render per link on the engine's one thread ahead of the click.
  - The prefetch of the planned page is answered in full from its plan, `200`, with no render.

*Precedent: Next.js's `<Link>` prefetches a dynamic route only down to its first loading boundary, never its dynamic render (`prefetch={null}`), and marks the request (`Next-Router-Prefetch: 1`); found in [#219](https://github.com/singularengine/aioros/issues/219), where every route was answered by the engine.*

### SSR-512: The script fetches on click a page whose prefetch was left

- **Given** a page linking to a page without a plan
- **When** the link is pointed at, then clicked
- **Then** the pointing sends one fetch marked `X-Aioros-Prefetch: 1`, answered `204`, and the click sends an unmarked navigation fetch whose answer is shown in place (the document is not reloaded and the address is the linked page's), instead of the script taking the empty prefetch for the answer and reloading the document.

*Precedent: SSR-511; Next.js's router falls back to a fetch on navigation when a prefetch holds no page.*

### SSR-969: A post forgets the pages fetched ahead

*Precedent: React Router revalidates every loader on the page after an action, and Next.js's Server Actions invalidate the client's Router Cache, so a page prefetched before a mutation is never shown after it. Found in the lab's Bib, whose runner page, prefetched as the pointer passed over its link, showed "4 of 8" after a finisher was added, where the desktop and a fresh load show "4 of 9".*

- **Given** a page whose link to a second page, planned, shows the model's title, and a field that posts the title
- **When** the link is pointed at, so the second page is fetched ahead with the title it had, then the field posts a new title, then the link is clicked
- **Then** the click sends a navigation fetch of its own, not marked as a prefetch, and the second page shows the posted title, where it showed the title fetched ahead.

### SSR-513: A page that cannot keep its plan is a warning in the log, once

- **Given** a page not precompiled whose compile cannot keep its plan, with the place in the XAML that kept it known, and a page whose plan is kept
- **When** each is requested three times
- **Then** the first request of the first page logs one warning (`PlanUnkept`, category `Aioros.Pages.PlanMisses`) with its place, its route and the reason (`Pages/lab/Page.axaml(12,6): /lab cannot keep a plan, so the engine renders every request of it: …`), and the later requests log no other; the second page logs none.

*Precedent: Next.js names a page that opts out of static rendering and why (`Dynamic server usage` with its cause); the warm-up's own `WarmupPageUnplanned` warning, which a page compiled on its first request never met; found in [#219](https://github.com/singularengine/aioros/issues/219).*

### SSR-994: A request that meets its page's compile in flight shares it

- **Given** a page whose compile cannot keep its plan, the engine holding compiles, and the warm-up's compile of the page held
- **When** a request for the page arrives, then the compile is released
- **Then** the engine compiles the page once, and answers the request with a render of the request's own models (one answer); the warm-up reports the page as answered by the engine with the compile's place and reason; the log holds no `PlanUnkept`.

*Precedent: ASP.NET Core's runtime Razor compiler keeps a view's compile as a task in its cache, so every concurrent first request of the view awaits the same one (`RuntimeViewCompiler.OnCacheMiss`); Next.js's on-demand entries build a page once for every request that asks while it is `ADDED` or `BUILDING` (`on-demand-entry-handler.ts`, `addEntry`). Found in the lab: on a loaded worker, Docket's and Patchwork's first request compiled `/` beside the warm-up and logged it a second time, a plan miss.*

### SSR-995: A request that compiles its page before the warm-up leaves the report to the warm-up

- **Given** the page of SSR-994, its route announced by the host's warm-up (`Warmup.Announce`) as the host starts, before its server takes requests
- **When** a request for the page arrives and its compile is held, the warm-up then reaches the page, and the compile is released
- **Then** the engine compiles the page once; the warm-up's outcome for the page is unplanned with the compile's reason and place, as when it compiles the page itself; the log holds no `PlanUnkept`, which a page no warm-up announces still logs (SSR-513).

*Precedent: SSR-994. ASP.NET Core starts the server after the app's hosted services (`WebApplicationBuilder`, which appends `GenericWebHostService` after them), and since .NET 10 `BackgroundService` runs `ExecuteAsync` on the pool, so a request can reach a page before the warm-up's first compile; Next.js reports a page's build once, whichever request started it.*

### SSR-996: A request for a route with parameters leaves its report to the warm-up that finds no URL for it

- **Given** a page at `/book/{id}` whose compile cannot keep its plan, announced by the host's warm-up as its template, no link, precompile source or sitemap giving a URL for it, and a page at `/tags/{tag}` the warm-up also finds no URL for
- **When** a request for `/book/1` compiles the page before the warm-up runs, then the warm-up runs
- **Then** the request logs no `PlanUnkept`; the warm-up's outcome for `/book/{id}` is unplanned with the compile's reason and place, not deferred; `/tags/{tag}`, which no request compiled, stays deferred; and a request for `/tags/1` after the warm-up, whose page cannot keep its plan either, logs `PlanUnkept` itself, since the warm-up no longer reports the route.

*Precedent: SSR-995; the warm-up announces a route as the template the request matched, as Next.js keys an on-demand entry by the page, not by the URL that asked for it.*

## Live threads

### SSR-600: A live page the engine renders changes its models on the engine's thread

- **Given** a live page the engine renders, whose kept view model refreshes an `ObservableCollection` two `ItemsControl`s bind to in its `Receive`, open for two visitors
- **When** the data key its loader reads is invalidated five times, each time once both streams pushed the last refresh
- **Then** every `Receive` runs on the engine's UI thread (`Dispatcher.UIThread.CheckAccess()`), never on a request's or a stream's thread, and each stream pushes each refresh.

*Precedent: Blazor Server runs each circuit's work on its renderer's synchronization context, and Avalonia's weak events, which the bound collection's subscribers go through, keep shared state that belongs to its one UI thread; found in the lab's Pulse, where two visitors' refreshes raised `CollectionChanged` on two threads at once and one stream died with a `NullReferenceException` in `WeakEvent.Subscription.OnEvent`.*

### SSR-601: Many visitors refreshing at once all keep their streams

- **Given** the page of SSR-600 open for eight visitors
- **When** its key is invalidated twenty times, each time once every stream pushed the last refresh
- **Then** every stream pushes all twenty refreshes and none ends, and the log holds no error.

*Precedent: SSR-600, as a stress of the case Pulse met four times in fifteen minutes of a two-person chat.*

### SSR-602: A live stream opened after its page's data changed brings the page up to date

- **Given** a live page whose loader reads `sales`, answered once
- **When** `sales` is invalidated after the answer and before its stream opens, the stream opens with the clock the answer wrote, and a second stream opens with the clock read after the invalidation
- **Then** the answer carries `<meta name="aioros-live-at" content="…">` with the stamp read before its loaders ran, the process's epoch and the data clock separated by a dot; the first stream pushes the page with its fresh data at once, before any other invalidation; the second pushes nothing until `sales` is invalidated again.

*Precedent: Phoenix LiveView renders again when its socket connects after the static render; found in the lab's Ledger, whose statement stayed on its skeleton in a fresh browser window because it was assembled between the page's answer and its stream's opening.*

### SSR-990: A live stream opened on another server, or after a restart, brings the page up to date

- **Given** the page of SSR-602, answered by one server
- **When** its stream opens on a second server with data versions of their own (another process behind the same address, or the same app after a restart, whose clock counts from zero again), with the stamp the answer wrote and before any invalidation, and a second stream opens on the first server with the same stamp
- **Then** the stream on the second server pushes the page with its fresh data at once; the stream on the first server pushes nothing until `sales` is invalidated.

*Precedent: Phoenix LiveView calls `mount` again on every reconnect, so a reconnected page always renders the server's current state, and a join whose session is `stale` or `unauthorized` falls back to a page request (`phoenix_live_view` `assets/js/phoenix_live_view/view.ts`, the join error handler); a Mercure hub that does not know a subscriber's `Last-Event-ID` (lost after a restart) answers `Mercure-Last-Event-ID: earliest`, and the subscriber "SHOULD re-fetch the original topic" (Mercure specification, "Reconnection, State Reconciliation, and Event Sourcing"). Found in review: a stamp was a bare clock of the process, so a page answered before a restart or by another server compared its clock with a fresh counter and missed what changed while it was away.*

### SSR-991: A live stream whose stamp has no epoch or cannot be read brings the page up to date

- **Given** the page of SSR-602
- **When** streams open with a stamp of no epoch (`_at=0`, as earlier versions wrote it), an empty epoch (`_at=.0`), the epoch and no clock (`_at=<epoch>.`), a clock that is not a number (`_at=<epoch>.x`), and with no stamp at all
- **Then** each stream with a stamp pushes the page with its fresh data at once, before any invalidation, and none fails; the stream with no stamp pushes nothing until `sales` is invalidated, since its page asked for no catch-up.

*Precedent: SSR-990: LiveView falls back to a page request for a session it cannot verify, and Mercure sends a subscriber whose `Last-Event-ID` it does not know back to the full state; a stamp the server cannot read is one it did not issue.*

### SSR-1005: The installed app's stream opened after its keys changed sends them at once

- **Given** the installed app's stream `GET /_live?keys=sales,other` and the stamp `s` the server's data versions give before `sales` is invalidated
- **When** it opens with `_at=s`; with a stamp of another epoch, or one it cannot read; with the stamp read after the invalidation; and with no stamp
- **Then** the stream sent `s` answers its `open` event and then, before any other invalidation, a `keys` event carrying `sales` alone; the stream of another epoch or an unreadable stamp sends `other,sales`, every key it watches; the stream with the later stamp and the stream with none send nothing until a watched key is invalidated again.

*Precedent: SSR-602 and SSR-990 for a browser's stream: Phoenix LiveView renders again when its socket connects after the static render, and falls back to the full state for a session it does not know.*

### SSR-1012: A stamp the server did not write catches up with every key

*The stream's keys are any the client names, so a catch-up from a clock the client chooses would tell it whether, and by halving the clock when, a key it cannot read (another tenant's `issue:{id}`) was invalidated since the process started (delta audit of 2027-01-01, L2). A stamp carries a seal of its epoch and clock, 64 bits of HMAC-SHA-256 under a key each process draws at random, as ASP.NET Core's antiforgery and Data Protection refuse a token they did not issue.*

- **Given** the stream and the stamp `s` of SSR-1005, with `sales` invalidated after `s` was read
- **When** it opens with `s`, with `s` without its seal, with `s`'s seal changed, and with an earlier clock of the same epoch carrying `s`'s seal
- **Then** the stream sent `s` sends `sales` alone, as in SSR-1005, and each of the others sends `other,sales`, every key it watches, as for a stamp it cannot read, so a stamp the client made up tells it nothing about any key.

### SSR-992: A page reopens a live stream the server refused, after a growing random wait

- **Given** a live page in the browser whose loader reads `sales`, the browser's clock held and its random draw at one half, and a server (as a proxy during a deploy) that answers the page's stream `503` twice and then lets it through
- **When** `sales` is invalidated while the stream is refused, and the clock runs
- **Then** the browser gives the refused stream up (an `EventSource` that is not answered `200` with `text/event-stream` is closed for good) and the script opens it again after half of a bound that starts at 1 s, doubles each attempt and stops at 30 s: no stream before 500 ms, the second at 500 ms, none before 1 s more, the third then; once it is accepted it pushes the page with its fresh data, by SSR-602's stamp.

*Precedent: the installed app's `LiveReconnection` (AWS's "full jitter", from 1 s to 30 s); htmx's SSE extension reopens an `EventSource` whose `readyState` is `CLOSED` after a doubling wait. The `EventSource` API exposes no status and no headers of a refused answer, and the SSE `retry:` field arrives only on an accepted stream, so a proxy's `Retry-After` cannot reach the script; Phoenix's and SignalR's browser clients reconnect on their own schedule without it, and a probe request would add load to a server that is refusing it.*

### SSR-993: A page reopens a refused live stream when it is shown again or the network comes back

- **Given** the page of SSR-992 with its stream refused once
- **When** the page is hidden and the wait passes, then it is shown again; and, with the stream refused again, the browser goes `online` before the wait passes
- **Then** no stream opens while the page is hidden and one opens as soon as it is shown; the `online` event opens one at once, before the wait passes.

*Precedent: the installed app's `LiveReconnection.Wake`, as React Query's `refetchOnReconnect` and `refetchOnWindowFocus`; TanStack Query pauses refetching in the background (`refetchIntervalInBackground: false`), and a hidden tab has no visitor to show a refresh to.*

## Dragged ranges

### SSR-603: A dragged range posts at most every throttle and its final value on release

- **Given** a range input bound two way (`data-change data-throttle="100"`) and the browser's clock held
- **When** its value moves to 10, 20 and 30 within 100 ms, the clock runs 100 ms, it moves to 35, and it is released at 40 (`change`) before the clock runs again
- **Then** the script posts twice, `30` then `40`, each naming the range as the changed field (`_chg`), and nothing between the moves.

*Precedent: LiveView's `phx-throttle` sends the first and then the latest value of a range at most every interval; the browser fires `change` once the thumb is released.*

### SSR-604: An answer does not move a range the pointer holds

- **Given** a range input bound two way and a text field posted as it changes, whose command sets the range's value to 99
- **When** the pointer holds the range's thumb, the text field's change is answered, and then the pointer releases the range and it changes
- **Then** while held the range keeps the value the visitor gave it, and once released its own post sends that value and its answer shows it.

*Precedent: the script already leaves a focused text field the visitor is typing in (SSR-186); found in the lab's Atelier and Prism, whose sliders snapped back at the next live push.*

## Live pushes

### SSR-605: A live push leaves the notices the visitor sees

- **Given** a live page whose post answer shows a notice (`<div popover="manual" class="notice">`, a `WindowNotificationManager` card), which the page's own render does not write
- **When** the visitor posts, the answer shows the notice, and then the stream pushes the page twice: for the post's own change and for a change made outside it
- **Then** the page shows the pushed change and the notice is still there, open; a push only ever leaves out notices, which only a post's answer writes.

*Precedent: Phoenix LiveView keeps its flash across a LiveView's own renders until it is cleared; found in the lab's Ledger, whose "Transfer sent" toast disappeared 64 ms after the answer, at the push that followed it.*

### SSR-606: A live push identical to the last one is not sent

- **Given** a live page whose stream pushed the page's body for a change of its model
- **When** the model changes again and back before the stream renders, and then changes to a new value
- **Then** the stream sends nothing for the render that writes what it last pushed, and sends the new value's body once.

*Precedent: React and Blazor skip a render whose output did not change (React's bail-out on an equal state, Blazor's diff of render trees that sends no batch for an empty diff); found in the lab's Pulse and Ledger, whose pushes repeated the page.*


### SSR-947: A live stream whose visitor leaves during a refresh ends quietly

*Precedent: ASP.NET Core treats a cancelled `RequestAborted` as the visitor leaving, not as a failure, and its server-sent events result ends without an error when it is cancelled; .NET runs a linked token's cancellation as a callback, so the request's token can read cancelled before the stream's own linked token does. Found by #304's CI, where `ALivePushIdenticalToTheLastOneIsNotSentAsync` failed with the refresh's `OperationCanceledException`.*

- **Given** a live page whose loader reads a data key, streamed to a connection
- **When** the key is invalidated and the visitor leaves while its loader reruns (`RequestAborted` cancelled), before the stream's own end has heard it
- **Then** the stream ends without an exception, as it does when the visitor leaves between two pushes.
### SSR-607: A post answered with the whole page is not pushed back to its connection

- **Given** a live page streamed to a browser, whose post on that connection changes its model and is answered with the whole page
- **When** the post is answered, the stream's keep-alive comes due, and then the model changes outside any post
- **Then** the answer shows the post's change, the stream writes its keep-alive and then the outside change: nothing is pushed for the post's own change, which the answer showed.

*Precedent: LiveView replies to an event with the render it caused, and nothing more; found in the lab's Ledger, where each post's ~12 KB answer was followed ~100 ms later by a ~67 KB push of the same page.*

### SSR-608: A live page's stream announces when it opens and when it closes

- **Given** a live page, and an app subscribed on its `IEventBus` to `LivePageOpened` and `LivePageClosed`
- **When** a browser opens the page's stream, and the stream then ends as the browser leaves
- **Then** the app receives `LivePageOpened` with the page's address (`/inbox`), the view model that connection holds and its user, then `LivePageClosed` with the same address, model and user.

*Precedent: SignalR's `OnConnectedAsync` and `OnDisconnectedAsync`, Phoenix Presence tracking a LiveView from its `mount` until its process ends; found in the lab's Pulse, which could only guess who is online from activity.*

### SSR-610: The installed app's stream announces the live page it watches, with its user

- **Given** a server app with a live page at `/live`, an app subscribed on its `IEventBus` to `LivePageOpened` and `LivePageClosed`, and an installed app signed in as Ada
- **When** the installed app opens its stream for `/live` (`/_live?keys=sales&page=%2Flive`) and later goes away; and streams naming a page the app does not have or naming none open and close
- **Then** the app receives `LivePageOpened` for `/live` with Ada as its `User` and no `Model`, since the installed app's view model lives in the app's own process, then `LivePageClosed` the same; the other streams announce nothing; a browser's stream announces its connection's user too (SSR-608).

*Precedent: SignalR's `OnConnectedAsync` and `OnDisconnectedAsync`, which give the hub the connection's `User` and nothing of the client's state; Phoenix Presence, whose tracked metadata is what the server knows of the socket.*

### SSR-609: A live stream renders once for the changes made before the engine's requests drain

- **Given** a live page streamed to a browser, on an app whose page engine queues requests' jobs on its thread
- **When** the page's model changes, a second change follows while the engine still has requests' jobs waiting, and the queue then drains; and later a third change, after the queue drained again
- **Then** the stream waits for the engine's queue to drain before it renders, so it pushes the second change alone, once, then the third: the changes other visitors' posts make within the same pass of the engine reach a connection in one push, with no time window to wait out.

*Precedent: React 18's automatic batching, which renders once for every update queued within the same task, and its lanes, which run a passive update after input; Blazor Server's renderer, which processes its render queue once the work in progress on the circuit's synchronization context has run; found in the lab's Pulse, where messages sent together by several visitors reached each other visitor as one push each.*

### SSR-920: A live page pushes each value its stream bindings give

- **Given** a live page whose plan writes `Feed^` (an observable that gives "polls open" as it is subscribed and nothing more until it is told) and `ExitPoll^` (a task still running, whose silence the plan writes as its fallback "waiting")
- **When** the browser opens the page's stream, the observable gives "4 of 12 counted", the task completes with "Harbour ahead", and the browser then leaves
- **Then** the stream pushes the body with "4 of 12 counted" and "waiting", then the body with "4 of 12 counted" and "Harbour ahead", one push each; the observable is subscribed once for the connection, nothing is pushed for the value it gave as it was subscribed, and its subscription is disposed once the stream ends.

*Precedent: Avalonia's binding holds its stream's subscription for the control's life and shows each value; a Phoenix LiveView process subscribes to its topics in `mount` for its socket's life and a Blazor Server circuit's component holds its subscription until the circuit disposes it, so a stream's values reach the one connection that follows them without an engine session per visitor. Found in the lab's Quorum, whose results feed (an `Observable.Interval`) stayed at its first snapshot and whose exit poll (a `Task<string>`) at its fallback on the web.*

### SSR-921: A post on a live connection writes the values the connection's streams gave

- **Given** a live page streamed to a browser, whose `Feed^` observable has given "4 of 12 counted" since it was subscribed for the connection, and a fresh subscription would give "polls open" first
- **When** the visitor posts on that connection
- **Then** the answer writes "4 of 12 counted", the value the connection's subscription holds, and the stream subscribed to the observable only once.

*Precedent: a LiveView's event is answered by its socket's own process with the assigns it holds; found in the lab's Quorum, whose district filter's answers would have shown the feed's first snapshot.*

### SSR-611: Navigating plays the outlet's page transition through the View Transitions API

- **Given** a page in a layout whose outlet asks for a horizontal slide of 400 ms (`data-aioros-outlet="slide-x 400 linear linear 1"`, ENGINE-573), in a browser with the View Transitions API
- **When** the visitor follows a link to a second page, goes back, goes forward again, and then posts on the page it shows, and a visitor who prefers reduced motion follows the same link
- **Then** the link's navigation swaps the page inside `document.startViewTransition`, the new page sliding in from the right (`::view-transition-new(aioros-outlet-0)` from `translateX(100%)`) and the old one out to the left over 400 ms; going back slides the other way (from `translateX(-100%)`), the history's own index telling back from forward; going forward slides as the link did; the post's answer, which stays on the page, and the visitor who prefers reduced motion swap without a transition.

*Precedent: React Router's `<Link viewTransition>` and Next.js's view transitions, which wrap the navigation's update in `document.startViewTransition`; Astro's `ClientRouter`, which plays the transition backwards on a back navigation and none under `prefers-reduced-motion`.*

## Navigated fields

### SSR-659: A field the visitor touched takes the value of the page a link opens

- **Given** two pages that each write an autofocused text area at the same place, holding their own text (Folio's documents), the visitor having edited the first page's area and undone the edit, so its text is the page's again
- **When** a link opens the second page and then a link opens the first again
- **Then** the area shows the second page's text, then the first's, instead of keeping the first page's text over the second's, and neither link asks to leave the page, since the visitor changed nothing the page did not write; a refresh of the same page (a theme switch) still keeps what the visitor typed.

### SSR-661: A field a command rewrote is not a change the visitor made

- **Given** a page whose autofocused text area holds `One text`, with a command that writes `One **text**` in it (Folio's Ctrl+B), one that writes `One text` back (Folio's Undo key binding) and a link to another page
- **When** the visitor selects a word, runs the first command, then the second, and follows the link
- **Then** the area shows each command's text as its answer writes it, the link opens the other page in place without asking to leave the page, and that page's area shows its own text: a value the server wrote, by a post or a command, never counts as unsaved; only what the visitor typed and the server has not seen does.

*Precedent: the browser's own guard (`beforeunload`) is the page's to raise for unsaved input, and a field's `defaultValue` is the value the page last wrote (HTML's dirty value flag); Phoenix LiveView's form recovery and React Router's `useBlocker` likewise count only what the user entered.*

### SSR-662: A post the page no longer matches keeps what the visitor typed

- **Given** a page whose search box posts as it changes and answers with its results, and a button whose post the server refuses as stale (the lists it names are no longer the ones the page wrote: Catalog's second Add, its cart not kept)
- **When** the visitor types `lamp`, sees its results, and presses the button
- **Then** the page is shown again in place, without a reload, the box still holds `lamp`, and it is posted again as a change, so the answer shows the results for `lamp`: the posts are the change, the press and the change again; a stale answer naming another page still loads that page.

*Precedent: Phoenix LiveView's form recovery, which, when a view mounts again, sends the form's fields as a change event so what the user typed survives; Avalonia keeps the text box's text, as nothing reloads on the desktop.*

## Themes a post chose

### SSR-660: A theme the page's code chose in a post is kept as the visitor's and the whole page answers in it

*Precedent: `/theme/{name}` (SSR-31) keeps the visitor's theme in the `theme` cookie and answers with the page in it; a post whose code set the application's theme (ENGINE-581) is the same choice made from the page.*

- **Given** a page in the light theme whose post the engine answers naming the `dark` theme
- **When** the browser posts it as a navigation in the page's layout
- **Then** the answer sets the `theme=dark` cookie and is the whole document, not the page's region alone, so the browser takes the dark stylesheets with it; a post that names no theme sets no theme cookie.

### SSR-730: Verifying the plans reports a page whose body is oversized

*Precedent: Lighthouse's "Avoid an excessive DOM size" and "Avoid enormous network payloads" audits. Found in the lab's Gridlock, whose 27-column grid wrote a 1.6 MB page in 6 to 8 s, held about 4.7 GB on the server, and the build and the warm-up said nothing.*

- **Given** an app with a page whose `ItemsControl` writes 1,100 lines of a thousand characters, and the same page with 10 lines
- **When** its plans are verified, as the precompile step and the design check verify them (a host's own warm-up renders no page, so a precompiled app loads nothing a page it is not asked for reads)
- **Then** the first page's outcome carries one warning, logged with its route, that it writes more than 1 MB of HTML for one request ("the page writes 1… KB of HTML"), naming a list that writes all its items as the usual cause and virtualizing or paging as the way out; the second page has none.

### SSR-881: The text a post's code copied reaches the visitor's clipboard

*Precedent: ENGINE-782; the browser writes the clipboard for a page the visitor is using, during the user activation of the click that posted (the HTML standard's transient activation), so the script writes it as soon as the answer's headers arrive, before its body is read; a header keeps the text apart from every kind of answer's body (a region, the page's dynamics, the whole page), as `X-Aioros-Redirect` is kept.*

- **Given** a page whose engine answers a post on its first button with `Copied` set to `relay-7@mail.test, «Ops» & co` and a post on its second with none, in a browser that lets the page read and write its clipboard, whose clipboard holds `before`
- **When** the visitor clicks the second button, then the first
- **Then** after the second click the clipboard still holds `before`; the first click's answer carries the escaped text in `X-Aioros-Copy`, and the clipboard then holds `relay-7@mail.test, «Ops» & co`.

## Going back

### SSR-900: A page request names the page the visitor came from

*Precedent: the HTTP `Referer` header (RFC 9110 §10.1.3), which Rails's `redirect_back` and Laravel's `back()` read to send a visitor back; a post's own `Referer` is the page posting, so the framework's script names its history entry's origin instead, as it records it with `history.pushState`.*

- **Given** a page at `/inbox` on `https://example.com`
- **When** it is requested with `X-Aioros-From: https://example.com/store`, with only `Referer: https://example.com/store?tab=2`, with `Referer: https://elsewhere.example/store`, with `X-Aioros-From: /inbox`, and with nothing
- **Then** the page's `PageRequest.Referrer` is `/store`, `/store?tab=2`, `null`, `null` (the page itself) and `null`.

### SSR-901: A command that goes back answers the page to go back to

*Precedent: a browser's back button, which returns to the entry the page was opened from instead of adding one; Rails's `redirect_back(fallback_location:)`, a `303` to the `Referer` for a client without script. Found in the lab's Chorus, whose piece page's Back (ReactiveUI's `NavigateBack`) was disabled on the web.*

- **Given** a page `/home` that links to `/place`, whose command navigates back (`NavigationRequest.Back`) to its request's referrer
- **When** the command is posted by a browser without the framework's script, with `Referer: http://host/home`
- **Then** the answer is a `303` to `/home`
- **When** the visitor follows the link in a browser and clicks the command's button
- **Then** the browser shows `/home` by going back in its history (its length stays what it was on `/place` and the entry is `/home`'s), as its back button would, instead of adding a third entry.

## Form factor

An app whose XAML uses Avalonia's `OnFormFactor` gets each page rendered for the visitor's device, as Avalonia's own browser target answers it, so a phone gets the page's `Mobile` values.

*Precedent: Avalonia.Browser's `BrowserRuntimePlatform.GetRuntimeInfo()`, which reads `navigator.userAgentData.mobile`, else the user agent, and `SmartTV` for a TV; Next.js's `userAgent()` and its `device.type`; ASP.NET MVC's display modes, which choose a view per device; HTTP's `Vary`, which keeps a shared cache from mixing them. Found in the lab's Lexicon, whose 68 px word stayed 68 px on a 390 px phone.*

### SSR-940: A page is rendered for the visitor's form factor

- **Given** an app whose XAML uses `OnFormFactor` (`SsrOptions.FormFactors`)
- **When** a page is requested with `Sec-CH-UA-Mobile: ?1`; with `?0` from a desktop browser; without the hint from an iPhone's Safari and from an Android tablet; from a smart TV's user agent; and, in an app whose XAML does not use it, with `?1`
- **Then** the phone and the tablets are rendered with the mobile plan (`light.mobile`), the TV with its own (`light.tv`) and the desktop with the light plan, each cached apart; their answers vary by `Sec-CH-UA-Mobile` and `User-Agent`; the other app renders the phone with the light plan and varies by neither.

### SSR-941: The warm-up compiles a plan for each form factor

- **Given** an app whose XAML uses `OnFormFactor`, and one whose XAML does not
- **When** the warm-up runs
- **Then** each page of the first has plans for the light and the dark theme on a desktop, a phone and a TV, six in all; each page of the second has the light and the dark plan only.

### SSR-948: A post whose state the plan cannot restore is a warning naming the control

*Precedent: a code-behind handler that changes a control's travelling state sends every such post to the engine (the lab's Harvest), which was logged only at debug level; SSR-513 names the place that keeps a plan from being kept.*

- **Given** a page whose plan writes a travelling state `_s0` for a control at `Pages/inbox/Page.axaml(35,8)`, and a host with logging
- **When** a post carries a value of `_s0` the plan cannot restore
- **Then** one warning `PlanUnrestored` (category `Aioros.Pages.PlanMisses`) says `/inbox is answered by the engine (post, unrestored-state): travelling states it cannot restore: _s0 (Pages/inbox/Page.axaml(35,8))`.

### SSR-949: The warm-up does not count a page its plan cannot write

*Precedent: the warm-up's count is what a host, a probe or a bench reads (SSR-244); a page whose plan misses on the warm-up's own request is answered by the engine on every request, as the lab's Cellar was while the count called it compiled.*

- **Given** a page whose compiled plan throws a `PlanMissException` at `Pages/cellar/Page.axaml(9,4)` when it writes the warm-up's request
- **When** the warm-up runs and is reported
- **Then** the page's outcome is unplanned, a warning says `Pages/cellar/Page.axaml(9,4): /cellar is answered by the engine: its plan cannot write a request of it: a value the compiled page did not hold: White`, and `Warm-up finished: 0 of 1 pages compiled in 7 ms`.

### SSR-950: The warm-up samples a route with parameters from the links of its pages

*Precedent: Next.js prerenders the dynamic routes `generateStaticParams` names and renders the others on their first request; a crawler finds a route's URLs in the links of the pages it reached. Found in the lab's Shelf (`/book/[id]`) and Parcel (`/parcel/[id]`), which the warm-up skipped and counted as not compiled.*

- **Given** an app whose `/` links `/book/bread` and `/about`, a page `/book/{id}` listed before it, and a page `/tags/{tag}` no link, precompile source or sitemap names
- **When** the warm-up runs and is reported
- **Then** the outcomes keep the pages' order, `/book/{id}` is compiled for `/book/bread` (`id` is `bread`), `/tags/{tag}` is deferred with the information `/tags/{tag} is skipped, a route with parameters: no link of the app's pages, precompile source or sitemap gives a URL for it, so its first request compiles its plan`, and the warm-up finishes with `Warm-up finished: 2 of 3 pages compiled in 3 ms, 1 with route parameters left to their first request`.

## Lab interactions, control batch 3

### SSR-961: A check box with a command inside a changing list posts its press alone

*Precedent: Avalonia's `ToggleButton.OnClick` toggles the box and runs its command once (`ToggleButton.cs`, Avalonia 12.2.1); the box's press already posts its state (SSR-656). Found in the lab's Boxlot, whose packing check box, inside a list whose fields post as they change, posted its press and then its field, so the box showed ticked and nothing was packed.*

- **Given** a page whose check box with a command (its hidden press button after it) sits inside an element marked `data-change`, followed by another posting button
- **When** the visitor clicks the box, then, once its post is answered, the other button
- **Then** two posts are sent, the first the box's press, and neither carries a `_chg` field.

### SSR-962: Two planned pages whose templates match but whose style sheets differ never answer with each other's dynamics

*Precedent: Phoenix LiveView sends a template's statics once and then only its dynamics, keyed by the template, and a page whose assets changed is reloaded whole (`phx-track-static`); a page's style sheet is part of what its dynamics need, as its classes name its rules. Found in the lab's Marquee: once its screening page kept a plan, its body, like the week page's, was all slots, so both templates had the same fingerprint, and a click from the week to a screening rebuilt the screening from its dynamics under the week's style sheet, unstyled.*

- **Given** two planned pages, `/a` and `/b`, whose plans have the same template and whose style sheets differ
- **When** a browser holding `/a` asks for `/a` and for `/b`, naming the plan `/a` was written with
- **Then** `/a` answers with its dynamics (`application/json`) and `/b` with its document (`text/html`), and the plan each document names differs.

## Lab interactions, control batch 4

### SSR-972: A label focuses its target when pressed or by its access key

*Precedent: Avalonia's `Label.LabelActivated` focuses its `Target` on a left press or its access key (Avalonia 12.2.1 `src/Avalonia.Controls/Label.cs:44-72`); a `<label>` without `for` labels nothing, and its access key clicks it (HTML, 6.7.2, the access key's "activation behavior" of an element with no other is a synthetic click), so the page's script does the focusing (TEXT-231). Found in the lab's Ladder.*

- **Given** a page with a `<label data-aioros-for="volume" accesskey="v">` before a range input `volume`, and a `<label data-aioros-for="wrap">` whose text is in a span, naming a `<div id="wrap">` that holds a check box
- **When** the first label is clicked, then the second's span, then another button is focused and the first label is clicked by its access key (a synthetic `click()`)
- **Then** the focus is on `volume`, then on the check box inside `wrap`, then on `volume` again, and the check box stays unchecked.

### SSR-973: An Enter while an auto complete box's suggestions show does not press the default button

*Precedent: Avalonia's `AutoCompleteBox.OnKeyDown` closes its open drop-down on Enter and marks the key handled (Avalonia 12.2.1 `src/Avalonia.Controls/AutoCompleteBox/AutoCompleteBox.cs:739-744`), so the window's default button does not run; an `<input list>`'s suggestions are the browser's, which no script can read the state of, and an Enter with none of them highlighted submits the form (HTML, 4.10.21.2, implicit submission). The page's script follows when Avalonia's box would show its drop-down: its text typed at least `MinimumPrefixLength` long with a suggestion its filter keeps (`data-aioros-suggest`), until Escape, a picked suggestion or the focus leaving. Found in the lab's Catch, whose Enter in the species box logged the catch at once on the web.*

- **Given** a text box with suggestions `Tench` and `Perch` (`data-aioros-suggest="1 s"`) beside a default button `Log`
- **When** `Te` is typed and Enter pressed, then `Log` is clicked, then the box is emptied, `Zz` typed and Enter pressed
- **Then** the first Enter posts nothing, so only the click has posted (one post), and the Enter with no suggestion kept posts (two posts).

## Readiness

### SSR-1003: Readiness fails while the server cannot render

*Precedent: ASP.NET Core's health checks separate readiness from liveness by tags (`MapHealthChecks` with a `Predicate`), and .NET Aspire's service defaults map `/health` to every check and `/alive` to those tagged `live`; Kubernetes stops sending traffic to a pod whose readiness probe fails and restarts one whose liveness probe fails, so a readiness check reports what traffic needs and a liveness check stays cheap. Found in Moontide, whose `/health` answered `200` while every page answered `500`.*

- **Given** an app that maps `MapHealthChecks("/health")` and `MapHealthChecks("/alive")` for the checks tagged `live`
- **When** its page engine failed to start (no default font family)
- **Then** `/health` answers `503` (`Unhealthy`), the check `aioros-pages`, tagged `ready`, naming the engine's failure, and `/alive` answers `200`.
- **When** its page engine is still starting
- **Then** `/health` answers `503`, the check saying the engine is starting, and `/alive` answers `200`.
- **And** the check reads the engine's start as it stands, once: it never starts the engine nor renders a page for a probe.

### SSR-1004: Readiness passes once the server can render

- **Given** the same app
- **When** its page engine has started, or the app is precompiled and no page has needed the engine yet
- **Then** `/health` answers `200` (`Healthy`), and a precompiled app's check leaves the engine unstarted, so probing a precompiled app never loads Avalonia.
