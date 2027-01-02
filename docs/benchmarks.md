# Benchmarks

How Aioros is measured against other stacks, and the latest results. The goal is a comparison that another person could reproduce and disagree with.

## What is measured

The same app is built with each stack: Lumen, a Linear-style issue tracker with the same pages, markup, CSS, data and behavior everywhere. Its data lives in memory, so the comparison measures the frameworks rather than a database. The implementations are in `samples/Lumen` and `bench/`.

Each stack runs in its best official configuration: a production build, in production mode, set up the way its own documentation recommends, following the rules of the [TechEmpower benchmarks](https://github.com/TechEmpower/FrameworkBenchmarks/wiki/Project-Information-Framework-Tests-Overview).

| Variant | Configuration |
| --- | --- |
| `aioros` | Precompiled plans |
| `blazor` | Blazor Web App with global Interactive Server |
| `blazor-ssr` | Static SSR with enhanced navigation |
| `nextjs` | App Router, every request rendered |
| `nextjs-cache` | App Router with Cache Components |
| `go` | Go with templ and htmx |
| `leptos` | Rust with Leptos |

## Method

- The server and the load generator run on separate, pinned CPU cores.
- Each page is warmed up before it is measured.
- Runs are interleaved, so drift on the machine spreads across all variants.
- Latency is measured open loop at fixed rates as well, to avoid coordinated omission.
- First-load numbers come from a real browser.

## Latest results

Measured on 2026-10-19, on a machine shared with other work. These are one run of the quick profile, so read them as trends. Compare ratios within the table and not against other runs.

Requests per second, closed loop:

| Page | Aioros | Blazor | Blazor SSR | Next.js | Next.js cached | Go | Leptos |
| --- | --- | --- | --- | --- | --- | --- | --- |
| `/issues` | 31,917 | 1,852 | 2,030 | 378 | 2,254 | 9,570 | 5,370 |
| `/issues/LUM-105` | 85,620 | 5,677 | 5,898 | 814 | 4,898 | 38,347 | 14,522 |
| `/projects` | 16,378 | 5,397 | 6,030 | 521 | 3,097 | 11,904 | 6,126 |
| `/inbox` | 53,943 | 7,150 | 8,550 | 785 | 5,303 | 19,296 | 8,456 |
| `/settings` | 57,961 | 7,298 | 8,015 | 966 | 7,090 | 38,673 | 22,873 |

The rest of the picture, including where Aioros is not the best:

| Metric | Aioros | Blazor | Blazor SSR | Next.js | Next.js cached | Go | Leptos |
| --- | --- | --- | --- | --- | --- | --- | --- |
| First load, total | 99.4 KB | 140.4 KB | 55.5 KB | 171.5 KB | 242.6 KB | 28.7 KB | 365.1 KB |
| First load, JavaScript | 9.7 KB | 46.8 KB | 46.8 KB | 150.3 KB | 160.3 KB | 20.3 KB | 7.3 KB |
| First contentful paint | 64 ms | 44 ms | 56 ms | 64 ms | 60 ms | 60 ms | 52 ms |
| `/issues` p99 at 90% load | 4.46 ms | 5.22 ms | 5.66 ms | 156.17 ms | 71.78 ms | 29.04 ms | 7.92 ms |
| Save, click to confirmation | 51 ms | 13 ms | 39 ms | 43 ms | 78 ms | 34 ms | 19 ms |
| Memory idle | 98 MB | 103 MB | 102 MB | 506 MB | 456 MB | 9 MB | 10 MB |
| Memory after load | 134 MB | 160 MB | 172 MB | 1,175 MB | 881 MB | 15 MB | 23 MB |
| Cold start | 461 ms | 594 ms | 540 ms | 686 ms | 597 ms | 19 ms | 25 ms |

Go and Rust use far less memory and start far faster. A save in Aioros is slower than in most stacks.

## Version history

How Aioros's own numbers moved from one version to the next. Three methods measure different things on different runs, so each keeps its own column and its own panel of the chart, and no number from one is compared with another's:

- **Against other stacks**: the quick profile above (closed-loop requests per second on Lumen, every stack in the same run), measured once, on 2026-10-19, before the first public preview (0.1.0-preview.1, 2026-11-09). The other stacks stay as fixed references, shown as their ratio to Aioros in that run.
- **Lumen throughput**: `bench/regression.sh <previous tag>`, Lumen in Aioros alone on the quick profile's SSR measurement, three runs interleaved with the previous version published beside it. The column is the geometric mean of the five pages' change in requests per second: positive is more requests per second than the version before, negative fewer. The bench fails a version past −15% on the geometric mean, and run-to-run noise on a loaded host reaches about ±5%, so its panel shades both bands on a fixed 80 to 110 axis and draws a run that judged no change under load as a hollow point.
- **Off-plan crawl**: `bench/offplan`, described [below](#off-plan-posts). Plan share and server times come from the off-plan log, which versions before 0.1.0-preview.11 do not have; client times are taken by the crawler for every version.

![Aioros performance by version: one panel per method](benchmarks/history.svg)

| Version | Posts on the plan | Mean post, server | p95 post, server | Mean engine post, server | Mean post, client | p95 post, client | 500s seen by the client | Lumen throughput vs previous | Peak RSS, heaviest sample |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| pre-preview (2026-10-19) | not measured | not measured | not measured | not measured | not measured | not measured | not measured | not measured (other-stacks run only) | not measured |
| 0.1.0-preview.9 | not logged | not logged | not logged | not logged | 33.1 ms | 218.0 ms | 19 | not measured | 460 MB (Showcase) |
| 0.1.0-preview.10 | not logged | not logged | not logged | not logged | 27.2 ms | 175.4 ms | 19 | −1.3% | 462 MB (Showcase) |
| 0.1.0-preview.11 | 84.9% | 26.4 ms | 201.3 ms | 170.6 ms | 27.4 ms | 203.1 ms | 19 | −0.2% | 466 MB (Showcase) |
| 0.1.0-preview.12 | 98.6% | 13.2 ms | 146.3 ms | 105.4 ms | 14.7 ms | 163.2 ms | 0 | +3.4% | 366 MB (Showcase) |
| 0.1.0-preview.13 | 98.6% | 11.0 ms | 125.3 ms | 95.1 ms | 12.2 ms | 137.9 ms | 0 | −8.0% | 401 MB (Showcase) |
| 0.1.0-preview.14 | 98.6% | 10.6 ms | 129.0 ms | 100.7 ms | 11.8 ms | 143.8 ms | 0 | +1.4% | 362 MB (Showcase) |
| 0.1.0-preview.15 | 98.6% | 18.8 ms | 211.0 ms | 173.2 ms | 20.6 ms | 231.0 ms | 0 | −7.7% | 354 MB (Showcase) |
| 0.1.0-preview.16 | 98.6% | 26.9 ms | 287.1 ms | 241.4 ms | 29.4 ms | 316.3 ms | 0 | −0.5% | 576 MB (Showcase) |
| 0.1.0-preview.17 | 98.6% | 15.4 ms | 163.3 ms | 146.0 ms | 16.8 ms | 174.9 ms | 0 | −1.0% | 351 MB (Showcase) |
| 0.1.0-preview.18 | 98.6% | 16.0 ms | 171.5 ms | 146.6 ms | 17.7 ms | 188.2 ms | 0 | +0.6% | 366 MB (Showcase) |
| 0.1.0-preview.19 | 98.7% | 17.9 ms | 194.6 ms | 240.8 ms | 20.1 ms | 225.9 ms | 0 | −6.3% | 382 MB (Showcase) |

The off-plan columns are one crawl of each version, run on 2026-12-11 one app at a time with the versions back to back (host load 3.6 to 16 from other work), so read small differences as noise. 0.1.0-preview.11 is measured as its tag plus the commit that adds the off-plan log (`ca9d804`), which changes no answer. The crawler posts 727 times per version; the server logs a few more (the warm-up's post) and a few fewer (lines not flushed when the server is stopped). The 19 500s are AdvancedToDoList's: its plan ran an app converter on a request thread, which took Avalonia's dispatcher, so the engine could not start; the plan now holds converters until the engine has started. The mean engine post rests on 110 posts for 0.1.0-preview.11 and on 10 for 0.1.0-preview.12, so it is not a like-for-like comparison of the engine's speed. 0.1.0-preview.12 was measured at its release, on 2026-12-12, against 0.1.0-preview.11 with `bench/offplan/compare.sh` and `bench/regression.sh`, on `f0cabfc` (before the security fixes of #173, which change no answer the crawl makes); the host's load rose from 2 to 15 during the runs, so its Lumen +3.4% (no page past its margin, −2.7% to +12.3%) reads as no change. The Lumen column of 0.1.0-preview.10 and 0.1.0-preview.11 comes from their release pull requests (#162, #164), each against the version before on a quiet host; before the release, the same changes measured +3.2% (host load 13 to 19, −5.3% to +10.6%) and −1.2% for the plan changes alone (load 11 to 12), both no change. 0.1.0-preview.13 was measured at its release, on 2026-12-12, against 0.1.0-preview.12, whose samples run on .NET 10 while this version's run on .NET 11: the crawl on `1e4106d` (host load 3.5 to 7.8) and the Lumen column on `2b7b070` (load 3 rising to 16), which differs from it only in how a post binds a list box. The Lumen bench passes its rules (−8.0%, no page past its margin); /issues reaches a lower peak on .NET 11 (−23%, while the same tree built for `net10.0` measures +1.8% and −0.1% overall) with much lower latency below it (p50/p99 1.0/7.4 ms against 120/185 ms at 90% of each version's maximum), to be investigated. 0.1.0-preview.14 was measured at its release, on 2026-12-12, against 0.1.0-preview.13 on `8da5b44`, both on .NET 11: the crawl at host load 3.9 to 6.0, and the Lumen column at load 5 rising to 18, where it passes its rules (+1.4%, every page within its margin, −2.0% to +7.4%). 0.1.0-preview.15 was measured at its release, on 2026-12-13, against 0.1.0-preview.14 on `978706d`, on a shared host: the crawl at host load 5.1 to 9.1, which raises both versions' means alike (back to back, 0.1.0-preview.14 measured 18.3 ms, 192.4 ms p95 and 181.8 ms per engine post, 20.1 and 210.7 ms on the client), so its absolute columns are not comparable with the rows above, and the Lumen column at load 4.6 to 8.8, where it passes its rules (−7.7%, every page within its margin, −10.1% to −6.2%); five runs repeated at load 6 to 14 measured −2.7% (−13.6% to +5.4% by page), so read it as no change. Showcase's first precompile on a fresh publish folder failed on both versions (its seeder had not created `games.db` yet) and was run again. 0.1.0-preview.16 was measured at its release, on 2026-12-13, against 0.1.0-preview.15 on `ae7a346`, on a shared host: the crawl at host load 6.3 to 19.6, which raises both versions' means alike (back to back, 0.1.0-preview.15 measured 27.9 ms, 275.9 ms p95 and 259.6 ms per engine post, 30.5 and 306.3 ms on the client, and 495 MB for Showcase against 576 MB), so its absolute columns are not comparable with the rows above, and the Lumen column at load 5.4 to 19, where it passes its rules (−0.5%, every page within its margin, −20.0% to +15.9%). 0.1.0-preview.17 was measured at its release, on 2026-12-14, against 0.1.0-preview.16 on `dce2f46`, on a quieter host: the crawl at host load 3.6 to 9.3, where back to back 0.1.0-preview.16 measured 16.4 ms, 167.7 ms p95 and 147.8 ms per engine post, 17.9 and 185.1 ms on the client, and 353 MB for Showcase against 351 MB, so its absolute columns are lower than the row above mostly because the host was quieter, and the Lumen column at load 4.1 to 9.8, where it passes its rules (−1.0%, every page within its margin, −4.5% to +4.1%). Showcase's first precompile of 0.1.0-preview.16 on a fresh publish folder failed again (its sign-in seeder had not created its tables yet; this version exports the plans once the app has started) and its crawl was run again, with the version after it back to back. The client leak check and the secret scan this version adds run only in a client installer's publish, so no measured sample runs them. 0.1.0-preview.18 was measured at its release, on 2026-12-14, against 0.1.0-preview.17 on `ac583b9`, on a quiet worker given to the bench alone: the crawl at host load 3.3 to 8.4, where back to back 0.1.0-preview.17 measured 15.7 ms, 167.7 ms p95 and 146.0 ms per engine post, 17.4 and 186.6 ms on the client, and 371 MB for Showcase against 366 MB, so the version changes no crawl figure past noise, and the Lumen column at load 5.5 rising to 12.3 under the bench's own load, where it passes its rules (+0.6%, every page within its margin, −3.1% to +3.8%). The samples' new structure (the mandatory conventions; Showcase's and AdvancedToDoList's database code moved into server files) changes no answer the crawl makes: the same 727 posts, the same 10 engine posts for the same reasons, and every page planned. No crawled post went to the engine for the new `notices` reason (a command on a page whose window holds a notification manager), so that change adds no engine post here. The Gallery's link to `/controls`, a 404 in 0.1.0-preview.17's crawl, now links to `/`. 0.1.0-preview.19 was measured at its release, on 2027-01-02, against 0.1.0-preview.18 on `e7552eb`, on a worker shared with another agent's conformance work: the crawl at host load 7.5 to 13.5, where back to back 0.1.0-preview.18 measured 98.6% on the plan, 22.4 ms, 274.3 ms p95 and 178.7 ms per engine post, 24.8 and 301.8 ms on the client, and 352 MB for Showcase, and the Lumen column at load 13.6 to 15.8, where it passes its rules (−6.3%, every page within its margin, −11.3% to −3.0%). A first crawl of the release candidate, on `1fe2732`, found 44.7% of the posts on the plan (415 engine posts, 368 of them Showcase's `/crm/{id}`), traced to four changes since 0.1.0-preview.18 and fixed before the release (#351, #353); the suite now runs the same crawl on the Gallery and Showcase and fails below the floor in `bench/offplan/floor.json` (PRODUCTION-46). The Gallery posts 89 times where it posted 67, from its range page; AdvancedToDoList's undescribed button is gone, and the Gallery's range page has one. The mean engine post rests on 10 posts, so its rise is not a measure of the engine's speed.

Notes on earlier and finer measurements:

- The engine's own post, phase by phase, on the Gallery: [engine posts](#engine-posts). The field lookup took the median engine post from 53.1 to 41.1 ms, a page mounted ahead (off by default) to 30.5 ms, and a 40-step prompt kept live (off by default) from 1641 to 66 ms; answers from traced fragments were measured and not built. The crawl runs with both off, and its 10 engine posts include each app's first, which pays the first render of a page.
- On 0.1.0-preview.10, an instrumented build crawled the same samples (711 posts): 83.7% on the plan. Of the rest, a command not proven to run off Avalonia's thread 7.2%, undescribed fields 5.1%, a page without a plan 2.8%, models that use Avalonia 0.8%, fields left to the engine 0.4%. A plan post took about 2 ms. A Gallery post off the plan took a median 129.3 ms over 53 posts: mount 3.5, settle 10.1, the page written to find the posted fields 63.1, bind and command 3.7, the answer written 34.5.
- A first run of this crawl on 2026-12-11 (host load 4 to 6), which polled `/` for readiness instead of waiting for the warm-up, measured the PoC of these changes against 0.1.0-preview.11 with the off-plan log, 730 posts each: posts the engine answered 110 (15.1%) to 10 (1.4%); mean post 30.2 to 13.4 ms; p95 212.3 to 145.6 ms; mean engine post 196.0 to 123.4 ms; 500s seen by the client 19 to 0. Peak RSS: Gallery 329 to 202 MB, Showcase 507 to 364 MB, AdvancedToDoList 152 to 249 MB, since its engine now starts instead of failing.

## Off-plan posts

A precompiled page answers a post from its plan when it can, and the engine answers when the plan cannot: a page without a plan, a command not proven to run off Avalonia's thread, a field or button the plan does not describe, fields left to the engine. `AIOROS_OFFPLAN_LOG=<file>` writes one line per page request (path, method, `plan` or `engine`, the reason, milliseconds, status, and for an engine line what left the plan where it is known: the fields and buttons a refusal names, the field a post changed and the button it pressed, or the XAML place of the slot that missed, SSR-1017), and production counts the same reasons on the `aioros.page.plan_miss` metric.

The crawl publishes seven samples (Gallery, Lumen, AdvancedToDoList, Showcase, ControlCatalog, Kartova, ReactiveRouting) in Release from a commit, precompiles their plans and serves each in Production with the log on. Once the warm-up has finished it visits up to 60 pages per app from `/`, following links, and posts each form once per input (a changed text, a toggled box, the next option or radio, a stepped number) and once per enabled button, timing every request.

```bash
bench/offplan/run.sh v0.1.0-preview.11 previous     # one commit, under artifacts/offplan/previous
bench/offplan/compare.sh v0.1.0-preview.11 HEAD     # two commits, app by app, then the summary
python3 -I bench/offplan/summary.py artifacts/offplan/base artifacts/offplan/head
python3 -I bench/offplan/summary.py --json artifacts/offplan/head   # the figures bench/history.json keeps
```

The suite runs the same crawl on the Gallery and Showcase (PRODUCTION-46, in `Aioros.Cli.Tests`, about a minute and a half), its crawler a port of `drive.py`, and fails when a sample's page requests, its share answered by the plans or the engine's answers fall past the floor in `bench/offplan/floor.json`, or when its server's peak resident memory rises past the floor's `peakMB`, naming every request the engine answered by route, method, reason and what left the plan. A change that moves a request onto the plans tightens the floor in the same change; one that moves a request off them loosens it only with the reason in its pull request. The floor came from the 0.1.0-preview.19 release, whose crawl the suite did not run and which found 415 of 749 requests answered by the engine where 0.1.0-preview.18's plans answered all but 10. Its `peakMB` is the server's peak resident memory on the suite's runner at the change that set it, plus 10%, as runs of one commit vary by up to 6% (the server collector's peak follows what is allocated between its collections): 398 MB for the Showcase and 261 MB for the Gallery when it was set, after the Showcase's peak was found 20% above 0.1.0-preview.18's. A change that raises a sample's peak past it raises it only with the reason and the measure in its pull request.

`APPS`, `PORT`, `PAGES` and `OUT` change the samples, the first port, the page limit and the output folder; extra `NAME=value` arguments go to every server's environment. Each app leaves its `offplan.tsv`, the crawler's `drive.json`, `mem.txt` (peak and final RSS) and the server's log. A version's figures go into `bench/history.json`, and `python3 -I bench/history-chart.py` draws the chart above from it.

Why the engine answered the posts of the crawl, by sample:

| Version | Reasons |
| --- | --- |
| 0.1.0-preview.11 | Showcase: command not proven 53. Gallery: no plan (`/controls/navigation`) 20, undescribed field 11, models use Avalonia 6, left to the engine 1. AdvancedToDoList: declined 16, command not proven 3. |
| 0.1.0-preview.12 | Gallery: command not proven 3, undescribed button 1, left to the engine 1. AdvancedToDoList: command not proven 2, undescribed button 1. Showcase (`/uploads`): command not proven 2. |
| 0.1.0-preview.13 | Gallery: command not proven 3, undescribed button 1, left to the engine 1. AdvancedToDoList: command not proven 2, undescribed button 1. Showcase (`/uploads`): command not proven 2. |
| 0.1.0-preview.14 | Gallery: command not proven 3, undescribed button 1, left to the engine 1. AdvancedToDoList: command not proven 2, undescribed button 1. Showcase (`/uploads`): command not proven 2. |
| 0.1.0-preview.15 | Gallery: command not proven 3, undescribed button 1, left to the engine 1. AdvancedToDoList: command not proven 2, undescribed button 1. Showcase (`/uploads`): command not proven 2. |
| 0.1.0-preview.16 | Gallery: command not proven 3, undescribed button 1, left to the engine 1. AdvancedToDoList: command not proven 2, undescribed button 1. Showcase (`/uploads`): command not proven 2. |
| 0.1.0-preview.17 | Gallery: command not proven 3, undescribed button 1, left to the engine 1. AdvancedToDoList: command not proven 2, undescribed button 1. Showcase (`/uploads`): command not proven 2. |
| 0.1.0-preview.18 | Gallery: command not proven 3, undescribed button 1, left to the engine 1. AdvancedToDoList: command not proven 2, undescribed button 1. Showcase (`/uploads`): command not proven 2. |
| 0.1.0-preview.19 | Gallery: command not proven 3, undescribed button 2, left to the engine 1. AdvancedToDoList: command not proven 2. Showcase (`/uploads`): command not proven 2. |

Since the plan holds the app's converters until the engine has started, the engine's cold start moved to the first GET of a page with a converter: AdvancedToDoList `/` took 827.3 ms and Showcase `/kanban` 662.8 ms, answered by the engine, on the branch before the host started the engine. With the engine started as the host starts when the plans run a converter, every GET of the crawl is answered by the plan (AdvancedToDoList `/` 51.9 ms). The engine's first post on such an app then paid the first render of a page in Avalonia, which the engine's answer to that GET used to pay: AdvancedToDoList's first engine post took 760.0 ms against 194.0 ms, and Showcase's first `/uploads` post 333.3 against 105.0 ms. So once the engine has started, the host renders the first page whose plan runs a converter (AdvancedToDoList `/`, Showcase `/kanban`) in the background, which takes 460 to 690 ms after the engine started, and the crawl waits for that render as it waits for the warm-up. Crawled back to back (host load 2 to 3), the first engine post fell from 677.3 to 194.0 ms on AdvancedToDoList and the first `/uploads` post from 330.8 to 98.1 ms on Showcase, the costs they had when a GET rendered the page first (193.8 and 99.7 ms with the engine's faster posts below); the first visitor who opens AdvancedToDoList and posts off its plan now waits 222.3 ms of server time in all. A post that arrives while that render runs waits for it, since the engine renders one page at a time. The render costs memory at idle on an app whose plans run a converter, even if no post ever leaves its plan: resident memory 15 seconds after the render, two starts each, rose from 161 and 163 MB to 202 and 203 MB on AdvancedToDoList and from 283 and 293 MB to 354 and 352 MB on Showcase, the engine started in both; Lumen, whose plans run none, starts no engine and stays at 103 MB.

## Startup

| Metric | JIT | ReadyToRun | Native AOT |
| --- | --- | --- | --- |
| Cold start | 463 ms | 399 ms | 121 ms |
| Memory idle | 98 MB | 97 MB | 54 MB |
| Memory after load | 142 MB | 145 MB | 77 MB |
| First save | 57 ms | 42 ms | 32 ms |

## Engine posts

A post the precompiled plan cannot answer runs on the Avalonia engine: the page is mounted in a headless window and settled, written once to find the fields the post names, bound, its command run, and written again for the answer unless the plan writes it. `bench/engineposts.sh` publishes the Gallery with a phase timer, precompiles it, and posts every form variant of its pages three times.

Measured on 2026-12-11 at `6c6fe7e`, 114 engine posts (`/controls/navigation` has no plan, 60; `/controls/items` posts undescribed fields, 36; `/controls/buttons` runs an unproven command and the plan writes the answer, 18). Medians in milliseconds:

| Mount | Settle | Fields write | Bind and command | Answer write | Total |
| --- | --- | --- | --- | --- | --- |
| 2.3 | 8.5 | 19.9 | 1.4 | 13.7 | 53.1 |

Every post wrote the page once to find its fields; none took the second or third write. A sampled profile of the fields write (`dotnet-trace`, `engine-posts/samples.py`) puts 53% of it in Avalonia applying control templates, 15% in other Avalonia property and class changes, 10% in layout and 6% in styling, all of it the writer opening and tracing controls (flyouts, menus, item containers, overlays, states) to see what they show. The HTML and CSS the write emits are 15%; building the style sheet and the plan measured 0.0 ms. A fields-only pass that skips emission would therefore save about a sixth of the write; skipping the write saves it all.

With the field lookup (the posted names looked up by their place in the realized tree, the page written only when that cannot answer), 45 of the 114 posts skip the fields write: their lookup takes a median 1.8 ms on `/controls/navigation` and 3.7 ms on `/controls/buttons`. The median engine post went from 53.1 to 41.1 ms and the fields phase from 19.9 to 13.5 ms. The other posts name list items, a view or fields numbered in write order (`/controls/items` and part of `/controls/navigation`) and still write the page. The second and third writes, after a post rebinds fields before its lists, never ran on this corpus.

A page kept mounted after its post (`KEEP=1`, `HEAP=1`) holds 6.6 MiB of managed heap on these pages (38 pages, 250 MiB): property values, bindings and dynamic resources 28%, the composition tree Avalonia's renderer built when the window was shown 23%, controls and their trees 16%, event handlers and weak references 14%, collections and strings 8%, styling 6%, text 3%.

Pages mounted ahead (`Aioros__Premount__PerPage=1`, one page kept mounted and settled per route, the request's models given by data context at checkout) take the median engine post from 40.7 to 30.5 ms on the same corpus (engine answers 55.8 to 41.8 ms, plan answers 14.3 to 11.3 ms): mount 2.2 to 1.2 ms and settle 7.5 to 0.3 ms, the templates applied during a post falling from a median 247 to 157 (`TemplatedControl.TemplateApplied`), so a new data context does not expand the templates again. 111 of the 114 posts took a page mounted ahead. The three kept pages raised the median managed heap from 41 to 61 MiB, about 6.7 MiB a page as the kept-page dump measured, the resident set at the end from 353.6 to 364.4 MB and its peak from 372.7 to 445.6 MB. Keeping the page out of its window while it waits, so that what it does when attached runs with the post's models, costs more than it saves: putting it back applies 124 templates again (mount 6.2 ms, median post 42.3 ms) and Avalonia's `TableView` throws when its header controls are attached a second time, which failed 33 of the 36 `/controls/items` posts.

Live prompts (`Aioros:LivePrompts`) were measured on the engine alone, on the test prompt of ENGINE-145 (a text box, a prompt host and a button whose command waits on a dialog with a text box and Nudge and OK buttons), with 40 Nudge steps posted one after the other in a Release build: replayed, the 40 posts took 1641 ms (median 40.7 ms, step 40 45.1 ms); live, 66 ms (median 1.5 ms); a first, cold pair of runs took 4014 and 243 ms. Twenty pages kept live added 25.4 MiB of managed heap after a forced collection, 1.27 MiB each on this small page; a Gallery page kept mounted holds about 6.6 MiB.

Answer fragments traced from the page (mounted twice with different marker values to find the holes, as the plan's value nodes are) were measured for whether they could answer the posts that leave the plan, before building them (`engine-posts/shapes.py` over one round of `drive.py` answers saved with a third argument). A fragment can only answer a post whose answer keeps the page's shape. On `/controls/items` none of the 12 answers has the shape of the page it was posted from and all 12 differ from each other (853 to 922 tags); with boolean and `aria-` attributes treated as holes too, 4 shapes remain and still none is the page's. On `/controls/navigation` 15 of 20 answers keep the page's shape (16 with those attributes as holes). So at most half of the engine's posts on this corpus could be answered from a fragment, and such a post would still mount, settle, bind and run its command; only its answer write (a median 13.6 ms) would be saved. Two marker mounts also cannot show that no other value changes the shape (a converter, a trigger or a text length that hides a part), so each fragment answer would need the page's write to check it, which is the cost it removes. They were not built.

## Running it

The benchmarks run on Linux and need the toolchains of the stacks they compare.

```bash
bench/quick.sh                     # everything at reduced length, about 10 minutes
bench/app.sh                       # one run of every variant, about 12 minutes
RUNS=5 bench/app.sh                # 5 interleaved runs, for publishing
bench/startup.sh                   # JIT, ReadyToRun and Native AOT
bench/regression.sh main           # your branch against main
bench/offplan/compare.sh v0.1.0-preview.11 HEAD   # posts on and off the plan
bench/engineposts.sh <label>       # a post off the plan, phase by phase, about 6 minutes
bench/engineposts.sh pool Aioros__Premount__PerPage=1   # the same with a page mounted ahead per route
```

Results are written to `bench/results/`, and the off-plan crawl's to `artifacts/offplan/`.
