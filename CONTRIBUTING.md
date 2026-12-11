# Contributing

Thanks for your interest in Aioros. This page covers how to build it, how to run the tests and what a change needs. The complete rules are in [AGENTS.md](AGENTS.md).

> [!NOTE]
> Aioros is in public preview, and its APIs are still moving. For anything larger than a small fix, please open an issue first so we can agree on the approach.

## Build and test

The repository pins its SDK in `global.json`. If you do not have that version, `eng/install-sdk.sh` installs it into `.dotnet/`. The browser scripts are minified with esbuild, which `eng/install-scripts.sh` installs and which needs Node 22 or later.

```bash
eng/install-sdk.sh
eng/install-scripts.sh
dotnet build Aioros.slnx
dotnet test --solution Aioros.slnx
```

Browser tests expect Chromium at `/usr/bin/chromium`, or at the path in `AIOROS_CHROMIUM`.

## What a change needs

**Acceptance criteria first.** Each behavior is described in the area's file in [docs/acceptance](docs/acceptance), in Given, When and Then form, with an identifier that is never reused.

**One test per criterion, written before the code.** The test carries its criterion with `[Trait("AC", "ROUTING-01")]`, and you should watch it fail before making it pass. The architecture tests fail the build if a criterion has no test, or two.

**No sleeps in tests.** Await the event that says the thing happened, and use a fake `TimeProvider` for behavior that is about time.

**The architecture rules.** Every class is `sealed` or `static`, there are no locks or comments, and warnings are errors. The tests explain themselves when a rule is broken: fix the cause rather than working around it.

**A change people notice goes in the changelog.** Add a line under `[Unreleased]` in [CHANGELOG.md](CHANGELOG.md), with its issue and pull request; a change that breaks the public API goes under **Breaking**.

**Writer changes need the compatibility bench.** A change to what a control writes can shift themes that only `bench/compat/run.sh` covers.

## Releasing

Maintainers publish to nuget.org from a tag, through `.github/workflows/release.yml` with nuget.org's Trusted Publishing, so no API key is stored:

1. Measure the release against the previous tag, on a quiet host, and record it: run `bench/regression.sh v<previous>` and `bench/offplan/compare.sh v<previous> HEAD previous unreleased`, then turn the history's `Unreleased` entry into the new version with these numbers in `bench/history.json` and in the version table of [docs/benchmarks.md](docs/benchmarks.md#version-history), and regenerate the chart with `python3 -I bench/history-chart.py`.
2. On `main`, rename the changelog's `[Unreleased]` section to the new version and its date (`## [0.1.0-preview.2] - 2026-12-10`), open a new empty `[Unreleased]` above it and update the links at the bottom; set the new version in `src/Directory.Build.props` and `templates/Aioros.Templates.csproj` (`VersionPrefix`, `VersionSuffix`), in the template's `AiorosVersion` default (`templates/content/aioros-app/.template.config/template.json`) and in the install line of `docs/getting-started.md`, and merge the change.
3. Tag that commit `v<version>`, for example `v0.1.0-preview.2`, and push the tag.

The workflow refuses a tag that is not on `main` or that does not name the version the repository declares, or that has no section in the changelog, then builds, packs every package and the templates with a link to the changelog as their release notes, and pushes them; a version already on nuget.org is skipped. It then creates the GitHub release, its notes being the version's section of the changelog, marked as a prerelease when the version has a suffix.

## Reporting bugs

Please include the smallest XAML that shows the problem, what you expected and what you got. For security issues, follow the [security policy](SECURITY.md) instead of opening an issue.
