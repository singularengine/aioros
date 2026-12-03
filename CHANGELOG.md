# Changelog

Every notable change to Aioros, its packages and its templates. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [Semantic Versioning](https://semver.org/). While Aioros is in preview, a version can break the public API; such changes are listed under **Breaking**.

## [Unreleased]

### Breaking

- The installed app's sign-in is a package of its own, `Aioros.SignIn`: an app that calls `builder.AddInstalledAppSignIn(...)` references it next to `Aioros`, and its types move from `Aioros.Targets.Ssr.SignIn` to `Aioros.SignIn`. An app that does not sign an installed app in no longer restores OpenIddict, so it can pin its own version ([#6](https://github.com/singularengine/aioros/issues/6), [#17](https://github.com/singularengine/aioros/pull/17)).

### Added

- `builder.AddAioros(args)` adds Aioros to a `WebApplicationBuilder` the app created itself, keeping its own configuration sources ([#3](https://github.com/singularengine/aioros/issues/3), [#14](https://github.com/singularengine/aioros/pull/14)).
- An app served under a sub-path (`app.UsePathBase("/shop")`) writes its links, scripts, styles, fonts, redirects, sitemap and canonical URLs under it ([#2](https://github.com/singularengine/aioros/issues/2), [#16](https://github.com/singularengine/aioros/pull/16)).
- `MapAioros(notFound: false)` leaves unmatched paths to a fallback of the app's own, such as an SPA's ([#4](https://github.com/singularengine/aioros/issues/4), [#12](https://github.com/singularengine/aioros/pull/12)).
- Live streams send a keep-alive every 15 seconds while quiet (`Aioros:LiveHeartbeat`, in seconds), so proxies keep them open ([#1](https://github.com/singularengine/aioros/issues/1), [#11](https://github.com/singularengine/aioros/pull/11)).
- The build's precompilation takes `--environment=<name>` and runs in that environment ([#5](https://github.com/singularengine/aioros/issues/5), [#13](https://github.com/singularengine/aioros/pull/13)).

### Fixed

- A server function called in process, from a loader or a command, checks the request's user against its `[Authorize]` rules, as over HTTP ([#8](https://github.com/singularengine/aioros/issues/8), [#10](https://github.com/singularengine/aioros/pull/10)).
- The error page answers only the framework's own requests and no longer catches the exceptions of the host's endpoints ([#4](https://github.com/singularengine/aioros/issues/4), [#12](https://github.com/singularengine/aioros/pull/12)).
- Several web hosts in one process share the engine instead of failing to start the second ([#7](https://github.com/singularengine/aioros/issues/7), [#15](https://github.com/singularengine/aioros/pull/15)).

### Security

- The repository builds with SDK 10.0.404 (runtime 10.0.15, a .NET security release), and the Showcase sample's Aspire packages move to 13.6.5 (GHSA-4g86-54fm-h9h8, GHSA-f7vh-h5g3-7jrh) ([#18](https://github.com/singularengine/aioros/pull/18)).

## [0.1.0-preview.1] - 2026-11-09

The first public preview.

[Unreleased]: https://github.com/singularengine/aioros/compare/778abd1d...HEAD
[0.1.0-preview.1]: https://www.nuget.org/packages/Aioros/0.1.0-preview.1
