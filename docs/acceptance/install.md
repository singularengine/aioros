# Installed app handoff

The website opens the installed desktop app on the same page through a deep link, and the installed app keeps itself up to date. An app becomes installable by naming its URL scheme, the MSBuild property `AiorosScheme`. A deep link carries only a navigation path, checked against the app's routes, never a token (`<scheme>://open?path=/orders/42`, RFC 8252 section 8.1: any app can invoke or claim a scheme). Windows and Linux start a new process with the URL, so the app is single-instance and forwards its arguments to the running instance over a named pipe, as VS Code and Tauri's single-instance plugin do; macOS delivers the URL to the running app through Avalonia's `IActivatableLifetime`. The scheme is registered at run time on Windows (`HKCU\Software\Classes`, as Tauri's deep-link plugin does) and Linux (a `.desktop` file with `x-scheme-handler`, as Tauri does), and at build time on macOS (`CFBundleURLTypes`). Installers and updates come from Velopack.

28 criteria. Each has an identifier and exactly one test.

## Deep link

### INSTALL-01: A deep link carries only a known path

- **Given** the scheme `shop` and an app with the pages `/`, `/orders` and `/orders/[id:int]`
- **When** a deep link is read
- **Then** `shop://open?path=%2Forders%2F42`, `SHOP://open/?path=/orders/42` and `shop://open?path=%2Forders%3Fq%3Dlate` give the paths `/orders/42`, `/orders/42` and `/orders?q=late`; and it is rejected (no path) when its scheme is another one, its host is not `open`, it has user information, a port, a path other than `/` or a fragment, its query has anything but one `path` (a second `path`, a `token` or a `code` beside it), or the path is empty, relative, protocol-relative (`//evil.example`), holds a backslash or a control character, is an absolute URL, or matches no page (`/orders/abc`, `/admin`).

### INSTALL-02: The first accepted deep link chooses the first path

- **Given** the arguments the desktop app starts with
- **When** its first path is chosen
- **Then** it is the path of the first deep link in the arguments that is accepted (INSTALL-01), and otherwise the start path (`--path=` or `/`); a rejected deep link is ignored and named in the returned reason.

## Single instance

### INSTALL-03: A second instance forwards its arguments to the running one

- **Given** a pipe name no instance holds
- **When** a first instance claims it
- **Then** it becomes the running instance
- **When** a second instance claims the same name with the arguments `["shop://open?path=/orders/42"]`
- **Then** the claim answers that it forwarded them and the running instance reads exactly those arguments from its channel; a third claim with no arguments is read as an empty list; and once the running instance is disposed, the next claim becomes the running instance.

### INSTALL-04: A stale socket is replaced

Given, on Linux or macOS, the socket file a killed instance left behind (bound, never unlinked, nobody listening), when an instance claims that name, then it removes the stale socket and becomes the running instance, as VS Code does after `ECONNREFUSED`.

## Desktop handoff

### INSTALL-05: A forwarded deep link opens its page

- **Given** the desktop navigator on `/` of an app with the scheme `shop` and its running instance
- **When** a second instance forwards `shop://open?path=%2Fitems%2F7`
- **Then** the window shows `/items/7`
- **When** it forwards a deep link that is rejected, or arguments without one
- **Then** the window stays on its page.

### INSTALL-11: Open in app links are hidden on the desktop

- **Given** a page with a link marked `a:Web.OpenInApp="True"`
- **When** the desktop navigator shows it
- **Then** that link is hidden, since the window already is the installed app.

### INSTALL-12: An outdated client updates and restarts on the path

- **Given** the navigator composed with an update handler
- **When** a navigation fails with `ClientOutdatedException` (the server answered `426`)
- **Then** the handler is asked to update and restart on that path (the restarted app gets the arguments it started with, its `--path=` and deep links replaced by `--path={path}`), and when it restarts, neither `Failed` nor the error page follows
- **When** it finds no update
- **Then** the navigation fails as before (`Failed` and the error page, DESKTOP-29); without a handler, a `426` fails as before.

### INSTALL-14: A deep link to a protected page signs in and lands there

- **Given** the installed app against a server with a protected page `/mine` and no stored session
- **When** a second instance forwards `shop://open?path=%2Fmine`
- **Then** the app signs in through the browser (SIGNIN-08) and lands on `/mine` showing the signed-in user's data.

### INSTALL-17: The first run signs in and lands on the page the user came from

- **Given** the installed app's first run after its install (Velopack's first run) with the installed-app sign-in
- **When** its first path is chosen
- **Then** it is the sign-in route with the start path as `ReturnUrl` and `FirstRun=true`, and otherwise the start path
- **When** the desktop navigator on that route against the server, where the browser holds the return path `/items/7`, when the browser sign-in completes
- **Then** the window shows `/items/7`
- **When** the server sends no return path, or one that matches no page
- **Then** it shows the `ReturnUrl`.

### INSTALL-19: The installed app downloads its update from the site

- **Given** the site serving a feed folder that holds release 1.0.1 of `Shop` on a local port
- **When** Velopack's update manager of `Shop` 1.0.0 installed (a test locator) checks `{site}/updates/`
- **Then** it finds 1.0.1 and downloads its full package, whose hash Velopack checks, into its packages folder.

## Scheme registration

### INSTALL-06: Linux registers the scheme in the given xdg directories

- **Given** a temporary `XDG_DATA_HOME` and `XDG_CONFIG_HOME` (never the user's), with a `mimeapps.list` that already holds another default
- **When** the scheme `shop` is registered on Linux for `/opt/Shop/Shop.AppImage`
- **Then** `applications/shop-handler.desktop` is written with `Exec="/opt/Shop/Shop.AppImage" %u`, `MimeType=x-scheme-handler/shop;` and `NoDisplay=true`, `mimeapps.list` gains `x-scheme-handler/shop=shop-handler.desktop` under `[Default Applications]` and keeps the other default, and `xdg-mime query default x-scheme-handler/shop` answers `shop-handler.desktop` with those directories; registering again changes no file and reports nothing changed, and registering after the app moved rewrites the `Exec` line.

### INSTALL-07: Windows registers the scheme under the current users classes

- **Given** the scheme `shop`, the title `Shop` and the executable `C:\Apps\Shop\Shop.exe`
- **When** the Windows registration is planned
- **Then** it is the key `Software\Classes\shop` under the current user with the default value `URL:Shop` and an empty `URL Protocol` value, and `Software\Classes\shop\shell\open\command` with the default value `"C:\Apps\Shop\Shop.exe" "%1"`, which the registrar writes only where a value differs.

## Mac bundle

### INSTALL-08: The mac bundle declares the scheme

- **Given** a project with `AiorosScheme` set to `shop`
- **When** its `AiorosMacBundle` target runs for `osx-arm64`
- **Then** the publish folder gets an `Info.plist` naming the executable, the bundle identifier, the version and `CFBundleURLTypes` with the scheme `shop`, with every value XML-escaped; without `AiorosScheme`, or for another runtime, no `Info.plist` is written.

## Open in app script

### INSTALL-09: Open in app tries the scheme and falls back to the link

- **Given** a page at `/orders/42` of an app with the scheme `shop`, then its document head carries `<meta name="aioros-app" content="shop">`, which an app without a scheme does not get; given on it a link to `/download` marked to open in the app (`data-open-app`)
- **When** it is clicked in Chromium
- **Then** the browser is asked to open `shop://open?path=%2Forders%2F42` and the page stays
- **When** 1.5 seconds pass with the page focused and visible (no handler took the link)
- **Then** the page navigates to `/download?return=%2Forders%2F42`, the link carrying the path it came from
- **When** a fake handler takes the link (the window loses focus, as when the operating system opens the app)
- **Then** no navigation follows; with JavaScript disabled, the link goes to `/download`
- **When** the built-in stand-in of a native-only page at `/files` (NATIVE-09), which carries the same meta and the same script, when its "Open in the app" is clicked and no handler takes it
- **Then** the browser is asked to open `shop://open?path=%2Ffiles` and, 1.5 seconds later, `/download?return=%2Ffiles`.

## Open in app

### INSTALL-10: Open in app links are marked for the script

- **Given** `a:Web.OpenInApp="True"` on a `HyperlinkButton` with a `NavigateUri` and on a panel with `a:Web.Href`
- **When** the page is compiled
- **Then** each `<a>` carries `data-open-app` beside its `href`, and a link without it carries none.

## Installed mode

### INSTALL-13: The installed app runs on the desktop and deep links are no settings

- **Given** the desktop app's mode
- **When** it is read from arguments with `--desktop` and a deep link
- **Then** the deep link is not given to the configuration as a setting
- **When** the app was published as an installer (the runtime switch `Aioros.Installed`)
- **Then** it runs on the desktop without `--desktop`.

### INSTALL-20: The update feed is the servers unless configured

- **Given** the installed app's configuration
- **When** its update feed is chosen
- **Then** it is `Aioros:Updates` when set, otherwise the server's `/updates/` (`https://shop.example/updates/` for `Aioros:Server` `https://shop.example`), and none without a server.

## Client build

An installer published for the Client role (`aioros build --installer --server=...`, which sets `AiorosInstalled` and `AiorosServer`) runs on every user's machine, so everything in its folder is readable by anyone who has it.

### INSTALL-23: A client installer ships no server configuration and no symbols

- **Given** a project on the Web SDK with `appsettings.json`, `appsettings.Development.json`, `appsettings.Production.json` and `appsettings.Client.json`
- **When** it is published with `AiorosInstalled=true` and `AiorosServer` set (a client installer)
- **Then**
  - The publish folder holds `appsettings.Client.json` and no other `appsettings*.json`, and no `.pdb` file.
  - The app's and its references' symbols are in the `symbols` folder beside the publish folder (`.aioros/installer/symbols` beside `.aioros/installer/releases`), with the same relative paths, to symbolicate a crash report.
- **When** it is published as an installer without `AiorosServer` (the app with its server in process) or as the website
- **Then** every `appsettings*.json` and the app's `.pdb` are published, as before.

*Precedent: Blazor WebAssembly publishes its `wwwroot/appsettings.json` to the browser and documents that it must hold no secret, and .NET's user secrets keep development secrets outside the project so they never reach a build; Apple's dSYM files, Android's mapping files and Sentry's symbol uploads keep symbols beside a release instead of inside it.*

### INSTALL-24: A client publish fails on server configuration or a secret in its output

- **Given** a client installer's publish folder
- **When** `appsettings.Client.json` names, at any depth and in any case, with a non-empty string or a section as its value (never a number, a boolean or null), a key with a configuration path segment (a nested key or a `:`-separated one, its JSON escapes decoded, split into words at `-`, `_`, `.` and capitals) that
  - is `Token`, `Pwd`, `Pw`, `Pass`, `Credential` or `Credentials`;
  - or is or ends in `ConnectionString`, `ConnectionStrings`, `ConnStr`, `Secret`, `Secrets`, `Password`, `Passwd`, `Passphrase`, `ApiKey`, `AccessKey`, `SecretKey`, `PrivateKey`, `SigningKey`, `EncryptionKey`, `MasterKey`, `AccessToken`, `RefreshToken`, `BearerToken`, `AuthToken` or `ApiToken`;
  - or ends in the word `Pass`, `Pw`, `Pwd`, `Passwd` or `Password` (`Smtp:Pass`, `DbPw`);
  - or, as its last segment, ends in the word `Key` (`Key`, `Jwt_Key`, `HmacKey`, `ClientKey`), but not `PublicKey`, holding a value that is not a plain setting: plain is three characters or fewer, a key chord (`Ctrl+S`), or a name of letters and separators, optionally ending in a version (`products-v2`), that is not as random as a key (a Shannon entropy of 4.2 bits per character or more over 16 characters or more), so `letmeinletmein123` counts;
- **When** any published text file holds a line `NAME=value` or `name: value` (an `.env`, `.ini`, `.properties` or YAML line, after any `export ` and indentation) whose name ends in the word `Password`, `Passwd`, `Pwd`, `Pw`, `Pass`, `Secret` or `Token`, or in one of the endings above, or in the word `Key` (not `PublicKey`) with a value as random as a key (sixteen characters or more, not a plain setting, a Shannon entropy of 3.5 bits per character or more: `SENDGRID_KEY`, `MAPBOX_KEY`, YAML `key:`), with a value of three characters or more, without spaces unless it is quoted after an `=` (`DB_PASSWORD='correct horse battery staple'`), that is not a placeholder (`${...}`, `$(...)`, `$NAME`, `<...>`, `{{...}}`, `%...%`, one character repeated three times or more, a word such as `null`, `true`, `required` or `example`, or, after a `:` only, a single word capitalized as a label, such as `Contraseña` in a translation, so `ADMIN_PW=Winter` counts); the first character of a later chunk of a long line never counts as the start of a line
- **When** any published text file holds a URL whose user information has a password (`postgres://app:SuperSecretPw1@db.internal/app`) that is not a placeholder
- **When** any published text file (a file that a UTF-8, UTF-16 or UTF-32 byte order mark or UTF-16's NUL pattern says how to decode; a file whose name says it is text, `.txt`, `.json`, `.env`, `.pem`, `.key`, `.yaml` and the like, whatever its bytes; or any other file whose first 8 KB are not an assembly, an archive, an image, a font or media and hold NUL bytes in no more than 1% of them; but neither the SDK's `deps.json` and `runtimeconfig.json` nor an assembly's XML documentation) holds, its JSON escapes decoded, or in a run of base64 characters of any length, decoded window by window (64 KB each, overlapping) where a window decodes to printable text, a value in a known secret format (a connection string's `Password=` or `Pwd=` beside another of its keys, a private key block, a GitHub token, a Stripe live or test secret or restricted key or webhook secret, a Slack token, an AWS access key, a Google API key, a JSON Web Token whose header decodes to a JSON object with `alg`), each a whole token; or it holds another `appsettings*.json`, a `secrets.json` or a `.pdb` (left there by an earlier publish)
- **Then** the publish fails with `error AIOROS047` led by the file, and by the line for a key or a value, naming the key's configuration path or the kind of value and the key holding it (never the value) and saying where the setting belongs: on the server, in its configuration, user secrets or environment, reached through a server function.
- **When** `appsettings.Client.json` holds only client settings, or is absent
- **Then** the publish succeeds.

*Precedent: .NET configuration flattens JSON into `:`-separated paths and reads its escapes; the value formats are the prefixes GitHub's secret scanning and the providers document (`sk_test_`, `rk_live_`, `whsec_`); gitleaks' generic rules look for a secret-like name assigned a value, skip stopwords checked against the extracted secret, decide a generic key by its entropy, and decode base64 runs of printable text (`--max-decode-depth`); RFC 3986 (section 3.2.1) deprecates `user:password` in a URL's user information because it exposes the password.*

### INSTALL-25: A client installer is not published as a single file

- **Given** a project published as a client installer
- **When** it sets `PublishSingleFile`
- **Then** the publish fails before it starts with `error AIOROS051` saying a client installer is not published as a single file, since its leak check reads every published assembly, and to publish it without `PublishSingleFile`, as `aioros build --installer` does.

### INSTALL-26: The secret check passes what only looks like a secret

- **Given** a client installer's publish folder
- **When** `appsettings.Client.json` names `Shortcuts:Save:Key` (`Ctrl+S`), `Grid:Sort:Key` (`Name`), `Hotkeys:Find:Key` (`F3`), `Cache:primary_key` (`id`), `Cache:Key` (`products-v2`), `Oidc:TokenEndpoint`, `Assistant:MaxTokens` (a number), `Proxy:UseDefaultCredentials` (a boolean), `Login:RememberPassword` (a boolean), `PasswordPolicy`, `Keyboard`, `Monkey`, `Compass`, `KeyVault:Uri`, `Smtp:Password` (empty) or `PublicKey`; or a published file holds jwt.io's public sample token, the sentence `Set Password= in the server configuration`, the hint `password = at least 12 characters`, the lines `MAX_TOKENS=4096`, `PASSWORD_POLICY=strict`, `DB_PASSWORD=${DB_PASSWORD}`, `SMTP_PASS=`, `API_TOKEN=$API_TOKEN`, `CLIENT_SECRET=********`, `password: required`, `CACHE_KEY=user-profile-v2`, `SORT_KEY=createdAt`, `PRIMARY_KEY=id`, `PUBLIC_KEY=MIIBIjAN…`, `ADMIN_PW=`, YAML `key: Ctrl+S`, `key: F3` and `key: products-v2`, a translation's `password: Contraseña` and `confirm_password: "Confirm your password"`, the Markdown line `Password: see the server's configuration`, the URLs `https://user@example.com/` and `https://example.com:8080/`, `AIza` followed by 35 key characters inside a longer run of letters and digits or of base64, a base64 image, or a `.js` bundle whose identifiers are long runs of letters
- **Then** the publish succeeds.

*Precedent: gitleaks anchors its rules on whole tokens, keeps an allowlist of documented example values and stopwords, and asks a generic key for a minimum entropy; GitHub's secret scanning tells provider patterns, precise by their prefixes, from generic patterns such as passwords and connection strings.*

### INSTALL-27: A client publish allows one secret-looking finding at a time

- **Given** a client installer's publish folder whose `appsettings.Client.json` holds `Analytics:Key` with a random value and `Stripe:Key` with a Stripe live key, whose `docs/sample.txt` holds the connection string `Server=demo;User Id=sa;Password=demo-only`, a GitHub token and an AWS access key, and whose `keys/demo.pem` holds a private key
- **When** the project lists `<AiorosSecretScanAllow Include="appsettings.Client.json" Key="analytics:key" />`, `<AiorosSecretScanAllow Include="appsettings.Client.json" Key="Stripe:Key" />`, `<AiorosSecretScanAllow Include="docs/sample.txt" Pattern="demo-.*" />`, `<AiorosSecretScanAllow Include="docs/sample.txt" Sha256="..." />` with the SHA-256 of the GitHub token, `<AiorosSecretScanAllow Include="docs/sample.txt" Pattern="AKIA.*" />` and `<AiorosSecretScanAllow Include="keys/demo.pem" Pattern=".+" />`
- **Then** the publish fails with `AIOROS047` on the Stripe live key at `Stripe:Key`, on `docs/sample.txt`'s AWS access key and on `keys/demo.pem`'s private key, and allows the rest: an entry names its file (relative to the publish folder, in any case) and allows only
  - with `Key`, the finding that names that key (a configuration path or a line's name, in any case), never a value format found at it;
  - with `Pattern`, a password in a connection string, a URL or a `NAME=value` line, or a key's value, that the pattern matches whole, never a provider's format;
  - with `Sha256`, the value whose SHA-256 (hexadecimal, in any case) it gives, wherever in the file it appears, as one finding, the only way to allow a provider's format (a GitHub, Stripe, Slack, AWS or Google key, a JSON Web Token), each finding naming the SHA-256 to allow it with;
  - and never a private key, which no entry allows.
- **When** an entry matches two findings with different values (`Pattern="demo-.*"` over the passwords `demo-only` and `demo-two`)
- **Then** the publish fails with `AIOROS047` naming the entry by its file and what it gives (`'docs/two.txt' with Pattern="demo-.*"`), saying it matches more than one finding and each needs its own entry: an entry allows exactly one finding; the warning for an entry that allows nothing names it the same way.
- **When** the same GitHub token stands under `Twice:A` and `Twice:B` in `appsettings.Client.json`, and one entry gives its `Sha256`
- **Then** both are allowed, the one value being one finding.
- **When** an entry names none of `Key`, `Pattern` and `Sha256`, its pattern is not a regular expression that runs in linear time (a backreference or a lookaround), or it matches the empty value
- **Then** the publish fails with `AIOROS047` saying what the entry must name.
- **When** an entry allows nothing
- **Then** the publish warns with `AIOROS047` that the entry allows nothing, so a stale allowance is seen and removed.

*Precedent: gitleaks' `.gitleaksignore` allows one finding by its fingerprint, and its allowlists name a path with a regular expression on the secret; GitHub's push protection lets a developer bypass one detected secret at a time, never a pattern of them.*

### INSTALL-28: The secret check reads each file in bounded chunks, in linear time

- **Given** a client installer's publish folder with a 3 MB text file holding a GitHub token across the boundary of the scan's chunks, on line 40,001, and 2 MB lines made to make a backtracking scan crawl: `;password=x` repeated, `-----BEGIN ` followed by capitals, `ghp_` prefixes, `eyJ` segments, `AKIA` prefixes, `://user:` without an `@`, `name=value` assignments and a base64 run
- **When** it is published as a client installer, and each adversarial line is scanned alone at 2 MB and at 4 MB with the scan's work counted
- **Then** the token is found at its line, the scan holding a bounded window of each file in memory, never the whole file, the `;password=x` line reporting nothing, since a chunk's first character is never taken for the start of a line; a connection string on one long line whose keys stand just before a chunk boundary and whose `Password=` comes just after it is found, each chunk read with the 512 characters before it; no line goes unchecked; every pattern of the check, its formats and the patterns its types hold, runs on .NET's non-backtracking engine; and the characters the scan hands its patterns are at most twice the formats' count per character of the line, and at most double, plus one chunk's worth, when the line doubles. The scan's time is bounded by that count, as each pattern runs in time linear in what it is handed and every check after a match reads a bounded window around it, so the check is proven linear without a clock: a wall-clock bound failed on a loaded worker, and a scan that reread the file from its start at every chunk fails the count.

*Precedent: RE2, Go's `regexp` (which gitleaks uses) and .NET's `RegexOptions.NonBacktracking` match in time linear in the input; GitHub's secret scanning runs its patterns on Hyperscan, which offers no lookarounds, as these patterns use none. The work is counted rather than timed because a test may not wait on time (AGENTS.md): what the scan hands its engine is a deterministic measure, where a wall-clock bound depends on the machine's load.*

### INSTALL-15: The download link keeps the return path in a short lived cookie

- **Given** an app with the installed-app sign-in and the pages `/orders/[id:int]` and `/download`
- **When** the browser asks `/download?return=%2Forders%2F42%3Fq%3Dlate` (the link INSTALL-09 follows)
- **Then** the answer sets a short-lived cookie that holds the path `/orders/42?q=late` and never a token: `HttpOnly`, `SameSite=Lax`, scoped to the authorization endpoint's path and expiring after `ReturnPathLifetime` (an hour by default); a `return` that is not a local path matching one of the app's pages (`//evil.example`, `https://evil.example/`, `/admin`, `/orders/abc`), or a `return` on another page, sets no cookie.

### INSTALL-16: The authorization response carries the return path when asked

- **Given** a browser holding the return path cookie for `/orders/42` and signed in with the website's cookie
- **When** the installed app's authorization request asks for the return path (`return_path=request`)
- **Then** the redirect to the loopback carries `return_path=/orders/42` beside the code and the cookie is deleted
- **When** the request does not ask for it
- **Then** no `return_path` is sent and the cookie is kept; a cookie whose path matches no page sends nothing.

### INSTALL-21: The return path cookie is secure only over HTTPS

- **Given** the download page's return path kept in its cookie (INSTALL-15)
- **When** the download page is asked for over HTTPS
- **Then** the cookie is marked `secure`
- **When** it is asked for over plain HTTP (a LAN address, where a browser drops a `Secure` cookie)
- **Then** the cookie is not marked `secure`, so the browser keeps it.

*Precedent: ASP.NET Core's `CookieSecurePolicy.SameAsRequest`, the default of its antiforgery and session cookies.*

### INSTALL-22: The return path cookie is secure behind a tls proxy

- **Given** the download page's return path kept in its cookie (INSTALL-15)
- **When** the download page is asked for over plain HTTP carrying `X-Forwarded-Proto: https` (behind a TLS-terminating proxy, trusted or not)
- **Then** the cookie is marked `secure`, so it never travels over plain HTTP once the visitor's scheme is HTTPS.

## Update feed

### INSTALL-18: The site serves the feed with its types and caching

- **Given** a feed folder holding `releases.linux.json`, `assets.linux.json`, `RELEASES`, `Shop-1.0.1-linux-full.nupkg`, `Shop-1.0.1-linux-delta.nupkg`, `Shop.AppImage`, `Shop-win-Setup.exe`, `Shop-win-Portable.zip` and `notes.txt`, configured as `Aioros:UpdatesFolder`
- **When** the site is asked for them under `/updates/`
- **Then**
  - The release index files answer `application/json` (or `text/plain` for `RELEASES`) with `Cache-Control: no-cache`, the packages `application/octet-stream` with `public, max-age=31536000, immutable`, the AppImage `application/vnd.appimage`, the installer `application/vnd.microsoft.portable-executable` and the portable zip `application/zip`, each with `no-cache`; a range request is answered `206`
  - `notes.txt`, `/updates/` itself and a missing file answer `404`; without the setting `/updates/` answers `404`.
