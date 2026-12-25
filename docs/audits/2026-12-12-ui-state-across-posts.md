# UI state across posts: design audit

Date: 2026-12-12. Status: decided and implemented on 2026-12-13. Option A was chosen, with the precise form of the break (see [Outcome](#outcome)).

## The problem

On the desktop a view model lives in memory, so a sheet the visitor opened, the filter they chose, the page of a list they moved to and the rows they checked stay as they are between clicks. On the web every click is a post that builds the page again: the loaders run, the view model is created anew from their data, the posted fields are bound and the command runs. Whatever the visitor changed that is neither a posted field nor in the loaders' data is lost, so the web behaves differently from the desktop.

Aioros has one mechanism that carries state across posts, `a:Web.State`, meant for a library control's own properties (a questionnaire's current step). A real app of about 73,000 lines, written mostly by coding agents, needed page state across posts and found the only door: in every view model a hand-written `string WebState` property serializes 10 to 25 properties into `k=v&...` and parses them back, bound two way to an attached property the app defines, which `a:Web.State` names on the page's root panel; every module then has a round-trip test of that string. That is about 800 lines of serialization code, an attached property and ten tests that exist only to work around the framework, and it is the first thing a developer opening those view models sees.

The bar for the fix, set by the user: a developer reading the page and the view model sees nothing surprising and needs no Aioros-specific concept to understand why state survives a click.

## The reproduction

`tests/Apps/Dispatch` reproduces it at the same scale, the old way:

| | |
| --- | --- |
| App | `Dispatch` (web app: layout, six pages, loaders) and `Dispatch.Modules` (data-source interfaces, in-memory fakes, view models), 2,286 lines |
| Pages | overview, inventory, orders, an order (`/orders/{id}`), technicians, reports, under one layout |
| State per page | inventory: category and stock filters, search, grouping, the page of three paged lists (parts, suppliers, restocks), the selected part, a set of checked parts, an inspector tab, a rename sheet, a photo lightbox; orders: status and priority filters, a `DateOnly?` filter, search, page, selected order, detail dialog, confirm dialog, a set of marked orders; technicians: skill, search, off-duty toggle, a `TimeOnly?` filter, page, selected `Guid?`, availability tab, assign sheet, pinned `Guid` set; reports: an enum period, grouping, weekends, a `DateOnly?` day, page, export dialog, an enum format; overview: region, period, an announcement dialog, expanded activity |
| Data | interfaces (`IInventorySource`, `IOrderSource`, ...) with in-memory fakes, used by the app, its precompilation and the tests |
| Workaround | `*WebState.cs` in each module (332 lines), the app's `ViewState` attached property and a `WebStateText` helper (64 lines): 396 hand-written lines, plus `s:ViewState.State="{Binding WebState, Mode=TwoWay}" a:Web.State="ViewState.State"` on each page |

What the tests show (ENGINE-520, ENGINE-521, PRODUCTION-38):

- The workaround does work: on each of the six pages a sequence of presses keeps every earlier choice, through the engine and through the plan, each post on a view model created anew.
- In production (published, precompiled, 6 of 6 pages planned), the state travels in one hidden input `_s0` sealed with Data Protection: 134 bytes when the string is empty, 155 to 283 bytes with the walks' state. A tampered or plain-text `_s0` is refused (`303` back to the page, the command not run).
- Breaking it on purpose (removing `a:Web.State` from a page) makes both the in-process and the production tests fail.

A finding outside this audit's scope: with the production off-plan log on, every post of the fixture (36 of 36) was answered by the engine with `command-not-proven`, although every page is planned and no command touches Avalonia. The commands are CommunityToolkit `[RelayCommand]` methods on `[ObservableProperty]` partial properties. The same likely holds for the real app. It costs about 20 to 60 ms per post instead of about 1 ms and is worth its own issue.

## What the options must answer

1. What does the developer write, and what does a reader see?
2. What can go wrong, silently or loudly?
3. Payload, security and speed.
4. Parity with the desktop.
5. Whether a coding agent gets it right the first time.
6. The constraints: no attribute or base class on view models, enforced at build time, no reflection on the request path.

## Option A: `a:Web.Keep` declared in the XAML

```xml
<StackPanel a:Web.Keep="Category, Level, Search, IsGrouped, Page, SelectedSku, CheckedSkus, Tab, IsEditorOpen, IsPhotoOpen, SupplierSearch, SupplierPage, RestockPage">
```

The generator resolves each path against the element's `x:DataType` at build time, as compiled bindings do, and writes typed readers and writers. An unknown member, a read-only one or a type outside the supported set is a build error at the attribute's line and column.

- **Reader's view.** One line on the page says what survives a click. The view model is an ordinary MVVM view model with no `WebState`. The concept is one sentence: on the web each click builds the page again from its loaders, and `Keep` lists what the visitor changed that the loaders do not know.
- **What can go wrong.** A member left out of the list is lost on the web but kept on the desktop, the very divergence this fixes, and nothing reports it. A build-time warning can catch most of it where the view model's source is in the app's compilation ("`OpenEditor` sets `IsEditorOpen`, which the page shows, and it is not kept"), but not when view models live in another project, as in the real app and in the fixture, because a source generator sees only its own project's syntax.
- **Payload.** Only the listed members, defaults left out: an empty list writes nothing, and the fixture's walks would write about the same 150 to 280 bytes as today.
- **Security.** Only what the page names travels, so no property that holds the loaders' data or an authorization flag is replayed unless the developer listed it.
- **Agents.** An agent has to know to write it. Once it is in the docs and in the breaking diagnostic's message, the pattern is short and local; a forgotten member shows up on the first web test, not at build time.

## Option B: keep by default, opt out in XAML

Every public read-write property of the page's `x:DataType` with a supported type survives posts, as Livewire persists every public property of a component ([properties](https://livewire.laravel.com/docs/properties), [locked](https://livewire.laravel.com/docs/locked)); the XAML opts out what must not travel (`a:Web.Forget="Token"`).

- **Reader's view.** Nothing to see: the web behaves as the desktop does. This is the only option that meets the bar literally.
- **What "state" means.** The generator cannot tell UI state from data. "The members the page binds" misses most of the state (`Page`, `SelectedSku` and `CheckedSkus` are read only through computed properties such as `PageLabel` and `SelectedTitle`). "The members the commands assign" needs the commands' bodies, which the generator cannot see when the view models are in another project. That leaves "every settable public property of a supported type".
- **What can go wrong.** In the real app, more than twenty settable view-model properties hold data the loaders supply (branch names, a schedule, labels, lists), as `[ObservableProperty]` makes every property settable. Under B each scalar one travels to the browser and back, and a post restores the old value over the one the loaders just produced, before the command runs. A property such as `IsAdmin { get; set; }` filled from the user's claims would be replayed from a sealed snapshot after the right was revoked: sealing stops forgery, not replay, which is why Livewire tells developers to treat every public property as untrusted input ([security](https://livewire.laravel.com/docs/security)). List properties of records are not supported types, so they are either skipped silently, which is surprising, or errors on most view models, which is noise.
- **Payload.** Every settable scalar, with defaults left out. Unbounded in principle; in the fixture about the same as A plus the transient texts (`Feedback`, `DraftName`).
- **Agents.** Nothing to remember, except when to opt out, which is exactly the case an agent does not recognize (a secret, a large text, a flag from the user's claims).

B is what ASP.NET Web Forms did with view state: everything travels unless a control opts out with `EnableViewState="false"`. The lessons were payloads nobody controlled and a security model that had to be hardened afterwards: in 2014 Microsoft forbade turning the view state's MAC off in every ASP.NET version, because an attacker could use it to run code on the server ([Farewell, EnableViewStateMac](https://devblogs.microsoft.com/dotnet/farewell-enableviewstatemac/)).

## Option C: state on the server

A session or circuit per visitor holds the view model between clicks, as Blazor Server and Phoenix LiveView do. Aioros measured per-visitor engine sessions and dropped them: an order of magnitude more memory per page than in those frameworks, no gain on the engine's one thread, and the loss of "stateless by default", which lets a server restart or scale out without losing visitors (architecture, decisions). A narrower variant would keep only the listed values server-side under a token, as ASP.NET's `SessionPageStatePersister` kept view state in the session. It saves about 200 bytes per page and costs a distributed store, expiry, and a back button that lands on state already gone. Not worth it at these sizes.

## Other precedents

- **Blazor .NET 10 `[PersistentState]`** persists a component's public properties from prerendering to the interactive render, serialized with System.Text.Json into the prerendered HTML, protected with Data Protection for interactive server ([prerendered state persistence](https://learn.microsoft.com/en-us/aspnet/core/blazor/state-management/prerendered-state-persistence?view=aspnetcore-10.0)). It is explicit and per member, like A, but declared with an attribute on the component, which our view models must not carry: A moves the same declaration into the XAML.
- **State in the URL.** React Router lists search params as a home for UI state and advises reading and setting it in the URL instead of synchronizing it ([state management](https://reactrouter.com/explanation/state-management)); Livewire's `#[Url]` syncs a property to the query string, leaving it out at its initial value ([url](https://livewire.laravel.com/docs/url)); Blazor's `[SupplyParameterFromQuery]` binds query parameters of scalar types and their arrays; LiveView keeps navigational state in the URL through `push_patch` and `handle_params` ([live navigation](https://phoenix-live-view.hexdocs.pm/live-navigation.html)); htmx pushes a URL with `hx-push-url`.
- **Hidden inputs.** htmx's `hx-vals` and Remix's forms send extra values with a request. This is what `a:Web.State` and the old workaround already do, by hand.

## URL-visible state

Filters, search, sort and the page number of a list are what a visitor expects in a link they share or bookmark, and what the back button should restore. Aioros already supports it: a loader takes query parameters (`Load(string? q, string? sort, int page = 1)`, as the Showcase CRM page does) and the page links to them. That is data loading, not post state, and it works the same on the desktop through the router. It should stay the documented answer for shareable state, and the docs should say which state goes where:

| State | Where it goes |
| --- | --- |
| Shareable: filters, search, sort, page | Query parameters read by the loader |
| Per visit, not shareable: open sheet, dialog, lightbox, selection, checked rows, inspector tab | `a:Web.Keep` |
| What the visitor types | Bound fields, which every post already carries |

A later `a:Web.Url="Search, Page"` that writes kept members to the query string with `history.replaceState`, as Livewire's `#[Url]` does, would join the two without a loader parameter. It is a follow-up, and A's syntax leaves room for it.

## Recommendation: A, with B's parity where the generator can prove it

1. **`a:Web.Keep="..."`** on any element, paths relative to its `x:DataType` (dotted paths allowed), resolved at build time into generated readers and writers; unknown, read-only and unsupported members are build errors at the attribute. Supported: `string`, numeric types, `bool`, enums, their nullables, `DateOnly`, `DateTime`, `DateTimeOffset`, `TimeOnly`, `Guid`, and arrays, lists and sets of those.
2. **The kept values survive the whole post**: restored after the view model is created from the loaders' data and before the fields are bound and the command runs, and carried onto the view model created again after the command when it has no `Receive`, so a page needs no `Receive` just to keep its UI state.
3. **One sealed field per page** (`_k`): the values in the declared order, defaults left out (the member's constant initializer, or the type's default), sealed with Data Protection under a purpose naming the route and the element's place, so a snapshot cannot be forged or moved to another page; still parsed as untrusted input with limits on lengths and counts, and refused as a whole when it does not open. Nothing is written when every member is at its default.
4. **Native targets ignore it.**
5. **The parity warning** where the view model's source is in the app's compilation: a command that assigns a settable property the page reads, directly or through a computed property, and that is not kept, is reported with the line to add. It does not cover view models compiled in another project, and says so in the docs.
6. **The break.** `a:Web.State` in an app's own XAML is a build error, since app state lives in the view model and is kept with `a:Web.Keep`. Libraries' themes and templates are compiled in their own assemblies, which the app's generator never reads, so Aioros.Cosmo and other libraries keep working. The message:

   > AIOROS040: `a:Web.State` on StackPanel names `ViewState.State`, a property of this app. `a:Web.State` is for a library control's own properties. To keep this page's state across web posts, list the view model's properties in `a:Web.Keep` (for example `a:Web.Keep="Category, Page, SelectedSku"`), then delete the `WebState` property, the attached property and their round-trip tests.

   A looser rule, an error only when `a:Web.State` names an attached property the app registers or a property bound to the model, would also catch the workaround but would leave other app uses legal, such as `a:Web.State="CaretIndex"` on a `TextBox` in the ModelThreads test app. The strict rule is easier to state and to remember; the looser one breaks less. The strict rule is recommended.

Why not B: in a real app, B's "every settable property" includes the data the loaders produce and anything taken from the user's claims, and the generator cannot tell them apart when the view models are in another project. Restoring that data over the loaders' answer and replaying it from a sealed snapshot is a source of stale pages and security bugs that no developer would expect from a framework that promised to behave like the desktop. A keeps the desktop's behavior for what the page lists, costs one line per page, and fails loudly at build time for everything it can check.

## Trade-offs at a glance

| | A: `a:Web.Keep` | B: keep by default | C: server state |
| --- | --- | --- | --- |
| Developer writes | One line per page | Nothing; opt-outs for secrets and data | Nothing |
| Reader sees | What survives a click | Nothing | Nothing |
| Silent failure | A member left out (warned where the source is visible) | Loaders' data and claims replayed over fresh values | State gone after expiry or on another server |
| Payload | Listed members, defaults omitted (about 0 to 300 bytes here) | Every settable scalar | A token |
| Security | Only listed members travel; sealed, bound to route | Everything settable travels; sealed, replayable | Server-side; needs session affinity or a store |
| Speed | Generated readers and writers, one seal per post | Same, more members | A store lookup per post |
| Desktop parity | For the listed members | By default | By default |
| Agent gets it right first time | After reading the docs or the diagnostic | Yes, except opt-outs | Yes |
| Constraints | Met | Met, but cannot separate data from state | Breaks "stateless by default" |

## Measuring the migration

Once a direction is chosen, the fixture is migrated and the same walks prove it: each page's state through the engine and the plan, defaults not written, a tampered snapshot refused, unknown, read-only and unsupported members failing the build, the old workaround failing the build with the message above, the desktop ignoring the attribute, and the hand-written lines removed (396 today).

## Outcome

Option A is implemented as recommended, with these differences:

- **The break follows the precise rule.** `AIOROS040` is reported only when `a:Web.State` in the app's own XAML names an attached property the app registers or a property the element, or the style whose setters set `a:Web.State`, binds to its view model, with any binding kind and mode, in attribute or property-element syntax. `a:Web.State="CaretIndex"` on a `TextBox` stays valid. A binding set in code-behind is out of the generator's sight.
- **Defaults are the loaders' values.** A member's default is its value on a view model the loaders just created for the same request, read before the post's kept values are restored. This works whatever assembly the view model is in, and it holds for values computed from the loaders' data.
- **The seal's purpose names the request's path, the visitor and the kept members** (`Aioros.Keep <path> <visitor> <slot>:<path>,...`), and the seal is Data Protection's time-limited protector, for `SsrOptions.KeptStateLifetime` (8 hours by default). A snapshot from another instance of the route, another user or visitor, an older one, or one from a build that keeps other members, does not open, and without a seal no `_k` is written or taken. A post's `_k` is limited to 65,536 characters and a collection to 1,024 items, and an answer leaves out, with a warning, a member that would break either limit. A setter that throws while a kept value is restored answers the post as stale, not as a server error.
- **Kept values are documented as replayable UI state.** A sealed value is one the server wrote, but possibly an old one, restored over the loaders' values through the member's setter and hooks before the command, so a command checks a kept id against the current user and data as it checks a posted field, and nothing that grants anything is kept.
- **The parity warning (`AIOROS044`) is narrower than proposed.** It covers commands its buttons bind (methods with `[RelayCommand]` and plain methods) that assign or step a property the page binds one way. It leaves out strings, which a command mostly sets as a message for its own answer, properties bound to an input, which travel as fields, and live pages. On the repository's samples it found two real losses, both fixed with `a:Web.Keep`: the Gallery's repeat-button counter and the Showcase's bought flag.

Migrating the fixture removed the 396 hand-written lines. Each page's state is now one `a:Web.Keep` attribute on its root, which replaces the `s:ViewState.State` and `a:Web.State` attributes there. The walks pass through the engine and through the plan in process (ENGINE-520, ENGINE-521) and in production (PRODUCTION-38): 6 of 6 pages precompiled, no `_k` on a first answer, and a tampered or plain-text `_k` answered `303`. Before the migration, the old pages failed the build with `AIOROS040` at the attribute.

## Outcome revised on 2026-12-26: the framework carries the state

Two weeks of real apps reversed the recommendation. Seven of the lab's apps (Relay, Tally, Kinship, Docket, Wavelength, Lexicon, Hearth) lost state on the web that the desktop kept, each because a member was missing from `a:Web.Keep`, and `AIOROS044` had stayed silent: the state was set in a helper, read only through computed properties, a list changed in place, or a string. Option A's cost, remembering to list, fell exactly on the case its warning could not see. The user decided that the framework keeps all view-model state automatically, and that per-visitor server sessions (option C) stay out. Option B's two objections were answered rather than accepted:

- **What "state" means** is now read from the model's sources, the referenced projects' included (GENERATOR-423 reads them already): a member is state when something can write it after the instance is built, not only a public setter. Data only the constructor, an initializer or the loader's `Receive(data)` gives is not, so the loaders' lists and labels do not count, and a member still at the loaders' value never travels.
- **Replay and trust** stay as they were: the snapshot is sealed under the path and the visitor and expires; a flag that grants anything is named in `a:Web.Forget`, which is now the one thing to remember, and the documentation says so where a developer meets it (the attached properties, the agents' file).
- **Payload** is the members that differ from the loaders', as before, with a limit the app sets (`KeptStateMaxLength`); measured on the lab's apps in the pull request.
- **Restores are quiet.** The desktop never sets a property again between clicks, so a restore writes each member's storage and runs no setter or change hook (Livewire's hydration likewise skips `updated` hooks); the culture a hook set travels with the state instead.

`a:Web.Keep` stays valid as an addition, and `AIOROS044` now names state of a type the web cannot carry at its declaration. See the architecture's decision "The framework carries a page's view-model state" and the [delta audit item](2026-12-26-carried-state-delta-item.md).
