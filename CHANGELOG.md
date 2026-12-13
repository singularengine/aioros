# Changelog

Every notable change to Aioros, its packages and its templates. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [Semantic Versioning](https://semver.org/). While Aioros is in preview, a version can break the public API; such changes are listed under **Breaking**.

## [Unreleased]

### Added

- A design build lists the mock of every view contract, bound by a page or not, in `AiorosApp.Contracts`, and a design request's `mock:<scenario>` source reads a page's contract from the text it shows now (`IDesignFeed.ShownText`, a tool's draft included), so a drafted page bound to a contract its file does not yet bind renders on that contract's mock without a rebuild (CONTRACT-20, CONTRACT-21).
- The engine's capture (`/_aioros/capture`) takes the design source a page request takes: `X-Aioros-Design`'s `source`, or `source` in the query, with the same refusals; it still needs the development token (CONTRACT-23).
- A desktop app names its window class: `builder.DesktopWindowClass("shop")`, or the setting `Aioros:WindowClass`, sets the window's X11 `WM_CLASS` and Wayland `app_id`, so a tiling window manager's rules (Hyprland, sway, i3) match the app; unset, it is the app's assembly name, as before. `Aioros.Platform` adds `AppBuilder.UseWindowClass(string)` for any Avalonia app (DESKTOP-111, PLATFORM-04).
- `aioros mcp --project <path>` chooses the app in a folder with several, and a hub started through `AIOROS_HUB` finds the full path of the app's project in `AIOROS_PROJECT`, unset when the folder has no app (MCP-60, MCP-62).

### Changed

- In a folder with several apps and no `--project`, `aioros mcp` no longer starts a hub or serves tools that answer `not-running`: when no hub answers, its only tool is `app_ambiguous`, answering `app-ambiguous` with the candidate projects and how to choose one, and it writes the same to standard error (MCP-61).
- A `mock:<scenario>` source that a slot it names cannot take, because the slot has no contract mock and no loader that reads data, or its shown text binds a type the running build has no mock for, is refused with `400` and `{ "code": "no-mock", "source", "scenario", "slots", "dataType"? }` (`DesignSources.NoMock`, `DesignOutcome.Slots` and `DataType`), and the native renderer refuses it with `no-mock`, where both silently rendered the real model before (CONTRACT-22, CONTRACT-24).

### Fixed

- A soft navigation or a post answer that replaced the whole page while a flag's sheet (`dialog[data-aioros-sheet]`, as Aioros.Cosmo's mobile sidebar) was open removed the dialog's `open` attribute without closing it, which hid it but left it in the top layer and the page inert, with no `close` event and a stale `aria-expanded` on its trigger. The morph now keeps a sheet's `open`, so leaving the page closes it and a post answer leaves it open (SSR-509, SSR-510, #215).

### Security

- `aioros mcp` refuses an agent's request whose id is still in flight with an invalid request error (`-32600`), never relaying it: an agent that reused one id for two calls could have the person allow the first and the bridge send the second. A hub should bind a grant to the permission request it answered and its route, never to the capability alone (MCP-57).
- A `tools/call` the agent sends as a notification is dropped instead of relayed, so neither `permission_answer` nor a guarded tool reaches the hub outside a request the bridge can ask about (MCP-58).
- A hub's request carrying the id of the agent's pending `tools/list` no longer lets the list that follows through with `permission_answer`: only the hub's reply counts as that list (MCP-59).
- A popup, iframe, shared or service worker that a restricted DevTools target starts is resumed only once `Fetch` is enabled on its session; when enabling it fails, the target is closed instead of running unrestricted. A dedicated worker, whose requests Chromium pauses on its frame's session, is resumed as before (DEVTOOLS-23). A browser-wide auto-attach that failed is sent again by the next call instead of being taken as done (DEVTOOLS-24).

### Fixed

- A precompilation (`--precompile`) exports the plans only once every hosted service of the app has started, as production serves requests only then: it ran beside services still starting, checked an app they had not seeded yet, and its stop cancelled their start, ending with an unhandled `TaskCanceledException` (PRODUCTION-42).
- A design host no longer ends with `SIGSEGV` after about 33 XAML pushes of a page with a template (an `ItemsControl`'s `DataTemplate`, a control template). The run-time loader is replaced after every 32 compiles to bound memory, and a template it built calls its module's code through a function pointer, which keeps no module alive, so a page the engine kept between design answers could build its template from freed code. Every object a compile builds now keeps the module that built it alive, and the older module is still freed once nothing built from it is (ENGINE-522).

## [0.1.0-preview.16] - 2026-12-13

### Security

Hardening of the permission prompts and the allowed origins added in this release, found in review:

- An agent can no longer answer a hub's permission request itself: `aioros mcp` removes `permission_answer` from the hub's `tools/list` answer to the agent and refuses an agent's own call to it with an invalid params error, never relaying it, so the decision a hub receives through a bridged session is the person's. Hubs must take `permission_answer` only through the bridge (MCP-54).
- A reply to the bridge's own requests counts only from the side it asked: the hub can no longer answer the person's prompt, nor the agent the bridge's `permission_answer` call, and the bridge's request ids are random instead of a counter (MCP-55).
- The person's prompt shows, besides the hub's message, the capability, session and route asked for, written by the bridge (MCP-52).
- A call the agent cancelled while the person was asked is neither reported nor sent again (MCP-56).
- The popups (`window.open`, `target=_blank`), out-of-process iframes, dedicated, shared and service workers that a restricted DevTools target starts keep its allowed origins from their first request, their refusals reported on the opening page's `Blocked`; before, only the page's own requests were checked. WebSocket connections stay outside the guard, and so do the popups and service and shared workers of a page connected through its own endpoint (DEVTOOLS-22).

### Added

- A host emulates a mobile device in a DevTools target: `TargetOptions` gains `Mobile` and `UserAgent`, and `DevToolsPage.EmulateAsync(DeviceEmulation)` switches a page between a phone and a desktop at any time, setting its size, device scale, mobile viewport (the page's `meta viewport` is honored), touch (`(pointer: coarse)`, `navigator.maxTouchPoints`) and user agent, the browser's own again when none is given. A size or scale of zero or less is refused before anything is sent.
- `aioros mcp` asks a hub's permission requests of the agent: a hub answers a call it needs the person's leave for with `HubPermissions.Required(request, capability, session, route, message)` (`permission-required`), and when the agent's client declared elicitation the bridge sends it `elicitation/create` with Allow once, Always this session and Deny, reports the decision with the hub's `permission_answer { request, decision }`, and sends the call again when it was allowed. A client without elicitation, a decline or a cancel gets the permission request unchanged.
- A host confines a DevTools target to allowed origins: `TargetOptions.AllowedOrigins` (the target's first page's origin is always allowed), or `DevToolsPage.AllowOriginsAsync` and `AllowEveryOriginAsync` at any time. Every `http` or `https` request to another origin, a navigation or a subresource, fails with `net::ERR_BLOCKED_BY_CLIENT` and is reported on `DevToolsPage.Blocked` as a `BlockedRequest` (URL, origin, resource type). Without a list nothing is restricted, as before.

### Changed

- `aioros init-agents` also writes a "Web patterns in an Aioros app" section into the app's `AGENTS.md`: page state kept with `a:Web.Keep` rather than by hand through `a:Web.State`, list items identified by `a:Web.ItemKey` or an `Id`, framework-agnostic view models, shareable state in the URL, `INotifyDataErrorInfo`, `INavigator`, `search_docs` before inventing a pattern, and reading each `AIOROS` diagnostic's fix. Each section is appended on its own when its heading is missing, so an `AGENTS.md` written by an earlier version gains the new section on the next run (MCP-21, MCP-51).

### Fixed

- A command that invokes a delegate it does not create (a delegate property or field, an event other than a change event, `ShowDialog?.Invoke()` to open a view's dialog), hands such a delegate to another assembly's method, sends a message through CommunityToolkit's messenger (`IMessenger.Send`, `WeakReferenceMessenger`, `StrongReferenceMessenger`, `ObservableRecipient.Broadcast`), calls a ReactiveUI `Interaction<TInput, TOutput>.Handle` or `MessageBus.SendMessage`, or uses `dynamic` is now answered by the engine: the build-time proof judged a call by its target, which for these is a delegate type or a library without Avalonia, so it put on the plan a command whose handlers, registered elsewhere, can touch Avalonia. A delegate the command creates in its own body (a local lambda, local function or method group), a lambda handed to a private helper, or a helper of the app, that invokes it, and raising the model's own `PropertyChanged` stay on the plan (GENERATOR-430, GENERATOR-431, GENERATOR-432).
- A command that publishes to code registered elsewhere through System.Reactive (`Subject<T>.OnNext`, `OnError`, `OnCompleted`, any `IObserver<T>`), Prism (`PubSubEvent<T>.Publish`), MediatR (`IMediator`, `ISender.Send`, `IPublisher.Publish`), MvvmLight (`Messenger.Send`, `ViewModelBase.Broadcast`) or the legacy Microsoft.Toolkit.Mvvm messenger, or that completes a `TaskCompletionSource`, cancels a `CancellationTokenSource`, reports to an `IProgress<T>`, writes to or completes a channel, or posts to a `SynchronizationContext`, is now answered by the engine: these libraries reference no Avalonia, so the build-time proof put such a command on the plan though the subscriber, handler or continuation it runs, often the view's, can touch Avalonia. A library type that overrides or implements one of these members is matched as the member it implements; getting an event, creating a subject, a source or a channel and reading its state stay on the plan (GENERATOR-435, GENERATOR-436).
- The commands of a view model in a referenced project that does not reference Avalonia, a view-model library with no UI dependency, are now judged by their code like those of a project that does: the build-time proof judged such a project's assembly as a whole, so `ShowDialog?.Invoke()`, a messenger's `Send`, an `Interaction.Handle` or a call to an interface the app implements with a dialog went on the plan. A referenced project whose sources do not bind is answered by the engine; an assembly whose sources the build does not pass (a NuGet package, an assembly referenced by its path) is still judged as a whole (GENERATOR-433, GENERATOR-434).

### Security

Hardening of the permission prompts and the allowed origins added in this release, found in review:

- An agent can no longer answer a hub's permission request itself: `aioros mcp` removes `permission_answer` from the hub's `tools/list` answer to the agent and refuses an agent's own call to it with an invalid params error, never relaying it, so the decision a hub receives through a bridged session is the person's. Hubs must take `permission_answer` only through the bridge (MCP-54).
- A reply to the bridge's own requests counts only from the side it asked: the hub can no longer answer the person's prompt, nor the agent the bridge's `permission_answer` call, and the bridge's request ids are random instead of a counter (MCP-55).
- The person's prompt shows, besides the hub's message, the capability, session and route asked for, written by the bridge (MCP-52).
- A call the agent cancelled while the person was asked is neither reported nor sent again (MCP-56).
- The popups (`window.open`, `target=_blank`), out-of-process iframes, dedicated, shared and service workers that a restricted DevTools target starts keep its allowed origins from their first request, their refusals reported on the opening page's `Blocked`; before, only the page's own requests were checked. WebSocket connections stay outside the guard, and so do the popups and service and shared workers of a page connected through its own endpoint (DEVTOOLS-22).

## [0.1.0-preview.15] - 2026-12-13

### Breaking

- **Upgrading can fail the build with `AIOROS040`.** `a:Web.State` in an app's own XAML is now that error when it names an attached property the app registers or a property the element, or a style's setters, bind to its view model, with any binding (`Binding`, `CompiledBinding`, `ReflectionBinding`, in attribute or property-element syntax) and in any mode: a view model's state serialized by hand, which `a:Web.Keep` now keeps. A control's own property it does not bind, such as `a:Web.State="CaretIndex"` on a `TextBox`, stays valid, and libraries keep using `a:Web.State` in their themes. **Migration:** list the view model's properties on the page's root (or the element whose data context holds them) in `a:Web.Keep`, for example `a:Web.Keep="Category, Page, SelectedSku"`, then delete the hand-written state property (`WebState`), the attached property that carried it and their round-trip tests. Kept state travels in a hidden `_k` field instead of `_s{n}`.

### Added

- `a:Web.Keep` keeps a page's view model state across web posts: the members it lists, resolved against the element's `x:DataType` at build time (strings, numbers, bools, enums, `DateOnly`, `DateTime`, `DateTimeOffset`, `TimeOnly`, `TimeSpan`, `Guid`, their nullables, and arrays, `List<T>`, `HashSet<T>` and `ImmutableArray<T>` of them), travel sealed with the app's Data Protection when they differ from the loaders' values, are restored before the post's fields and command and reach a view model created again after it. A kept state opens only on the path and for the visitor (the signed-in user, or the anonymous `aioros-visitor` cookie) it was written for, and only for `SsrOptions.KeptStateLifetime` (8 hours by default); any other, one the model's setter throws for, and any on a host without a seal, is answered as stale. A member over 1,024 items, or one that would take the state past 64 KiB, is left out of the answer with a warning. Kept values are UI state, restored through the members' setters before the command: a command checks a kept id against the current user and data as it checks a posted field. An unknown, read-only or unsupported member is a build error (`AIOROS041`–`AIOROS043`), a command that sets state its page shows without keeping it is the warning `AIOROS044`, and the native targets ignore the list (GENERATOR-412 to GENERATOR-417, SSR-501 to SSR-508, ENGINE-520, ENGINE-521, PRODUCTION-38, DESKTOP-110). On a fixture app with the UI state of a real ~73k-line app, the six pages' hand-written state code went from 396 lines to none.

### Fixed

- A post pressing a command of a view model kept in a project the app references is answered by the page's plan when its code touches no Avalonia, instead of always by the engine (`command-not-proven`): the build passes each referenced project's C# sources and compiler arguments to the generator, which binds them in a compilation of their own, as the project's compiler did, instead of judging the project's assembly as a whole because it references Avalonia. On a two-project fixture app with CommunityToolkit `[RelayCommand]` methods over `[ObservableProperty]` partial properties, five of its six command posts are now answered by the plan instead of none, and only the command that posts to Avalonia's dispatcher goes to the engine; a fixture app with the UI state of a real ~73k-line app keeps all 124 of its posts on the plan at about 1.8 ms, and the seven samples answer 718 of their 728 posts on the plan. `AiorosReferencedSources` set to `false` turns it off; static graph builds and builds without their references leave it out (GENERATOR-420, GENERATOR-421, GENERATOR-423, GENERATOR-425, PRODUCTION-40, PRODUCTION-41).
- A command that sets a property is proven with the property's setter, with the `On<Name>Changing` and `On<Name>Changed` methods CommunityToolkit's generated setter calls, and with the model's change notification (the overrides of `OnPropertyChanged` and `OnPropertyChanging`); code that does not bind in the generator, other than the members CommunityToolkit generates, a change broadcast to recipients, a validation attribute or a model's own change handler that touches Avalonia or cannot be followed, and an assembly that reaches Avalonia through another reference now send the command to the engine, where the plan ran it before (GENERATOR-422, GENERATOR-424, GENERATOR-426); a validated change whose attributes are `System.ComponentModel.DataAnnotations`' or code that touches no Avalonia (a custom `ValidationAttribute`, a `[CustomValidation]` method), and a model whose `PropertyChanged` or `CollectionChanged` handlers touch no Avalonia, stay on the plan (GENERATOR-428, GENERATOR-429); a read of a property CommunityToolkit generates is bound again with its field, so it stays on the plan (GENERATOR-427).

### Fixed

- The native targets count an `a:Web.CountUp` text on the app's `TimeProvider`, one step every 16 ms, instead of on an Avalonia animation over the renderer's wall clock, which tests could not drive and which let the count's test fail under CPU load. The count still eases out from zero and ends on exactly its text; the web is unchanged (DESKTOP-102).

## [0.1.0-preview.14] - 2026-12-12

### Fixed

- `aioros mcp` relays an agent's `initialize` to a hub with the `MCP-Protocol-Version` its own body declares. An agent whose `server/discover` probe timed out before the hub's answer came back, and which then started the handshake with `initialize`, had that request sent with the probe's version (`2026-07-28`) against its body's (`2025-11-25`), which the hub refused with `400`; it happened on slow machines only (MCP-49). Fixes [#187](https://github.com/singularengine/aioros/issues/187).
- `aioros mcp` sets the `MCP-Protocol-Version` of a relayed `initialize` only from a version of the form `YYYY-MM-DD`, through the validating header API, and otherwise relays it without the header. A version holding a line break was written into the hub request as it was, so an agent could add header lines to it (MCP-50).

## [0.1.0-preview.13] - 2026-12-12

### Added

- The packages target .NET 11 as well as .NET 10: every library carries `net11.0` and `net10.0`, and its generators and analyzers still load in a .NET 10 SDK. `dotnet new aioros` creates a .NET 11 app, and `--framework net10.0` creates one on .NET 10 (CLI-48).

### Changed

- The repository builds with the .NET 11 SDK (11.0.101) and tests on .NET 11; CI also builds everything on .NET 10 and runs its core suites there, and the dependency check covers the .NET 10 runtime (10.0.16) as well as the SDK.
- The packages' .NET dependencies follow the runtime they are built for: `Microsoft.Extensions.*`, `System.IO.Hashing` and `System.Security.Cryptography.ProtectedData` are 11.0.1 for `net11.0` and stay 10.0.16 for `net10.0`, so a .NET 10 app keeps the versions of its own shared framework.
- Every other dependency is on its latest stable version: Microsoft.Playwright 1.66.0, Microsoft.Extensions.TimeProvider.Testing 11.1.0, Npgsql 11.0.0 (bench), and the CI's actions (`actions/checkout` 7.0.1, `actions/upload-artifact` 7.0.2), Node 22.24.0 and Playwright's Chromium 1.66.0.
- The native renderer builds a pushed page once, in the views that show it, instead of first in a window of its own to check it: a text that loads but fails there (a missing resource, a control that throws while measured) still answers its error with line and column and puts the views back on the last text that loaded. A torn-down page takes the styles off the controls it drew outside its logical tree (a `Viewbox`'s container), whose selectors otherwise kept listening to a layout's classes and kept the page alive, and a capture's PNG is compressed for speed ([#154](https://github.com/singularengine/aioros/issues/154)).
- In development, the first answer of a page after its XAML is reloaded keeps the entrance of a control that enters through a transition (`@starting-style`): the reload checks the text on a control of its own instead of handing that control, already attached and past its entrance, to the page's next render (ENGINE-508, [#134](https://github.com/singularengine/aioros/issues/134)).
- A design check (`/_aioros/design/check`, the MCP's `check_xaml`) of a route whose plans have not changed since its last check answers that verdict at once, without verifying its posts through the engine again: 5–7 s to 1 ms on the Gallery sample's `/controls/items`, 0.4 s to 1 ms on `/controls/text` (DESIGN-31). The check's engine posts run as background work, so a page's render or a pushed text queued meanwhile is taken before the check's next post (DESIGN-32). A pushed page's text is compiled once: its renders and posts build it from the type Avalonia's runtime loader emitted, where each compiled it again, about 50 ms of each engine post on `/controls/items` (ENGINE-512). The first verified check after a push there dropped from a median of 8.2 s to 3.7 s ([#170](https://github.com/singularengine/aioros/issues/170)).
- A post to a page whose bound tables number their fields in write order (a table's header and cells) names its fields from the page's controls instead of writing the whole page, when the walk proves the same fields and the same lists' mark as the write; read-only grids of texts and list boxes no longer stop the lookup. The first verified check after a push on the Gallery's `/controls/items` dropped from a median of 2.95 s to 2.39 s (ENGINE-515, ENGINE-516). Tests that check each lookup against the write also compare the lists' mark and which fields are in a list (ENGINE-514).

### Fixed

- A forged post no longer changes a disabled `ComboBox`, `ListBox`, `Slider`, date picker, time picker, `ColorPicker` or radio bound two way: the engine keeps a disabled input bound to write back as it is, the plan records such a field locked in the variant written disabled (and leaves one whose enabled state follows another input of the page to the engine), and a radio group takes only an enabled radio; a disabled `ListBox` writes its options `disabled` (ENGINE-518, SSR-497, ITEMS-148; finding M1 of the 2026-12-12 full security audit).
- A post whose uploaded file cannot be copied no longer leaves the files it carried on the server's disk, and an uploaded name longer than 120 bytes is cut with its extension kept instead of failing the post with `PathTooLongException` (SSR-498; finding M2).
- `a:Web.TransitionName`, `a:Web.InputType` and `a:Web.Toggles` no longer write a bound text into the page as it is: a transition name or a popover target that is not a CSS name is left out, and an input type the HTML specification does not define is written `text` (MOTION-37, TEXT-61, BUTTONS-131; finding M3).
- A live stream writes a carriage return in a view's text as a line of its data, so a lone `\r` can no longer end the event early or name another event type (SSR-499; finding L1).
- A post reaches a live page's connection only from the visitor who opened it: the signed-in user, or for an anonymous visitor the browser's `aioros-visitor` cookie, which the stream now gives; anonymous visitors no longer share connections by name alone (SSR-500; finding L2).
- `/sitemap.xml` leaves out pages behind access rules, their own or a folder convention's (ACCESS-09; finding L3).
- The development token is honoured only from the loopback address under a loopback host name (`localhost`, a `.localhost` name or an IP address), so a page another site rebinds to the loopback address cannot use a token it learned, such as the one the MCP's preview sends with every request of its browser (DESIGN-33; finding L4).
- The release workflow no longer writes a library repository's tag into its shell scripts: the tag and the repository reach them through environment variables, only tags of the form `v1.2.3` or `v1.2.3-preview.4` are listed, and the publishing job refuses any other tag or repository before it checks it out (finding L5).
- A post to a page whose bound table sits in a container its `IsVisible` binding hides no longer binds the table's fields: the field lookup numbered a table's header and cell fields after checking their visibility only up to the cell, so a forged post carrying the names and the lists' mark of a render that showed the table checked its rows' boxes. A table field must now be shown up to the window, as any other field the lookup names, and the page's write answers the post otherwise (ENGINE-517).
- `GET /_aioros/plan/{fingerprint}` answers the templates of the special pages (the not-found page, the error page and the native-only stand-in `Pages/NativeOnly.axaml`) under their own access rules, instead of `404`, so a page they render no longer fails its script's plan request (ACCESS-08, [#139](https://github.com/singularengine/aioros/issues/139)).
- A control inside a `ToggleButton` or a `ToggleSplitButton` (a `TextBlock`, a `TableViewCell`) takes the toggle's checked color as Avalonia's inherited foreground gives it: its texts are written without a color of their own, as an item's content is, so the plan and Avalonia write the same page when the toggle is checked (BUTTONS-130, [#158](https://github.com/singularengine/aioros/issues/158)).
- A bound `Fill` on an `Ellipse` or a `Rectangle` drawn as a CSS box is written as the box's inline background, as a bound `Border.Background` is, so the page stays reusable instead of failing with AIOROS010; a bound fill on a shape drawn as SVG (in a `Canvas`, or sized with a gradient or dashes) still refuses the plan, and its message now names the form that is followed (ENGINE-509, [#117](https://github.com/singularengine/aioros/issues/117)).
- A design host no longer grows with every XAML push: Avalonia's run-time XAML loader kept every compile's types in one dynamic module for the life of the process, so each push added memory that was never freed. The loader's state is now replaced after every 32 compiles, and the older module and its types are freed once nothing shows them. Over 300 pushes of a 450-control page, the host's resident memory stays at about 370 MB instead of growing from 334 to 644 MB (ENGINE-507; [#175](https://github.com/singularengine/aioros/issues/175)).
- The web starts in the theme the app's `App.axaml` asks for with `RequestedThemeVariant` (`Dark` or `Light`) when `Aioros:Theme` is not set, as the desktop does; a configured `Aioros:Theme` and a visitor's own choice still win. The generated entry point hands the host `AiorosApp.RequestedTheme`, read from the XAML at build time (GENERATOR-411, SSR-496; [#122](https://github.com/singularengine/aioros/issues/122)).
- A dialog whose library header (Aioros.Cosmo's `c:DialogHeader`) sits under a data context of its own, as in Aioros.Cosmo's Gallery `dashboard-01` drawer, is planned again instead of failing with "the data context is not the current scope" (ENGINE-511; singularengine/aioros-cosmo#7).
- `DevToolsPage.SetRateAsync` moves a running screencast between `Live` and `Throttled`: it stops the screencast before starting it at the new rate, instead of sending `Page.startScreencast` again, which Chromium refused with "Screencast is already active" (DEVTOOLS-08, [#129](https://github.com/singularengine/aioros/issues/129)).
- A check box holding a tab control renders the same from the plan as from Avalonia after a post: the selected tab's line is placed as Avalonia lays the tab out since ENGINE-484, and ENGINE-324 now walks that page ([#101](https://github.com/singularengine/aioros/issues/101)).
- A pushed page whose table has a check box in a column header (the Gallery's `/controls/items`) renders and checks right after its push. The page the push laid out to validate it was shown as the page's first load, its header's presenter still holding the check box, and it failed with "The control CheckBox already has a visual parent" (ENGINE-513).
- A post the engine binds without writing the page sets a multiple-selection list box written in the XAML to the posted items only: an item its panel had not realized kept its own `IsSelected` and selected itself again when the answer was written, so the Gallery's `/controls/items` answered a post that cleared "Share" with "Share" still checked, and its plan was refused and its posts left to the engine (ENGINE-519).

## [0.1.0-preview.12] - 2026-12-12

### Added

- Every request the engine answers instead of the page's plan is counted with the reason it left the plan: the `aioros.page.plan_miss` counter carries an `aioros.reason` tag (`no-plan`, `command-not-proven`, `undescribed-field`, `file-post`, `left-to-engine`, `plan-miss` and the rest of `PlanMisses`' reasons; SSR-480). `SsrOptions.OffPlanLog`, read from `AIOROS_OFFPLAN_LOG` by default, names a file that receives one tab-separated line per page request: the page's route template, method, `plan` or `engine`, reason, milliseconds and status (SSR-481). A post the plan refuses is logged at debug level (`LeftThePlan`) with the refusal, which names its fields (SSR-480).

### Changed

- A menu item's command is described as a button's, so the plan runs its posts; a post pressing a button the plan holds no command of is recorded as `undescribed-button`, naming the button, instead of `declined` (ENGINE-486).
- An answer the engine writes after a post no longer shows rows a control's template realized meanwhile (a `DataGrid`'s) as open prompts: a prompt is a control the post added to a panel the app wrote (ENGINE-485).
- A selected tab's line is placed as Avalonia lays the tab out (inset by its padding) also when the page is compiled before its tabs are arranged, so the plan and the engine's render after a post write the same tab (ENGINE-484).
- A multiple-selection `ListBox` none of whose selection properties is bound is planned over the page's own state (a `choice-indexes` field, outside the guarantee, proved per page), so its posts are answered by the plan instead of the engine (ENGINE-482).
- A sub-menu's items are written with the columns their widest item sets (a gesture, a chevron) in the plan and in Avalonia's render alike, so a page with such a menu keeps its plan (ENGINE-481).
- A production app whose plans run the app's converters starts its engine in the background as the host starts, so the first visitor of such a page no longer pays the engine's cold start (about 650 ms) waiting for the converters the plan holds; an app whose plans run none still never loads Avalonia (ENGINE-487). Once started, the engine renders the first such page in the background, so the app's first post that leaves the plan no longer pays the first render of a page in Avalonia either (ENGINE-488).
- The plan holds the app's converters until the engine has started: a converter that creates an Avalonia object (a brush) on a request's thread no longer takes Avalonia's dispatcher before the engine, which then refused to start and answered 500 (ENGINE-483).
- A page answer no longer cancels its writes when the visitor leaves: a flush cancelled midway wrote its segments again, past the declared `Content-Length` (SSR-482).
- A command that calls a navigation interface registered with `AddNavigation<T>()`, or a `[ServerFunctions]` interface, is proven to run off Avalonia's thread, so its posts stay on the page's plan: Aioros implements the first on the page's `INavigator`, and the second answers remote callers on the server's threads (GENERATOR-410). Showcase's CRM commands were the case.
- A post pressing a button whose command the generator proved runs on any thread goes through the plan also on a page whose models use Avalonia, where every button post went to the engine before (SSR-265).
- A template whose data context is content written in the XAML (a `Notification` in a `NotificationCard`) is planned as a constant, so such a page gets a plan instead of being rendered by the engine on every request (ENGINE-480).
- A menu item whose enabled state follows the model (a bound `IsEnabled`, or a command whose `CanExecute` changes) is planned in both states, as any other control is, instead of keeping the state of the render that planned it (SSR-491).
- `SsrOptions.FillPostScope` fills the service scope of its own a post loads its models from with live prompts on (`Aioros:LivePrompts`): an app copies there what a middleware put in the request's scoped services, such as a tenant or the current user. The host logs a warning (`LivePromptsScope`) when it starts with live prompts on and no such callback, since those services are empty in every button post's loaders and commands otherwise (SSR-495; finding L5 of the 2026-12-12 security delta audit).

### Security

- A post no longer runs the command of a disabled button or menu item. The page writes them `disabled`, but a forged post pressing one ran its command whenever the command could execute, on the plan's path and on the engine's, so a menu item an app enabled only for administrators (`IsEnabled="{Binding IsAdmin}"`) ran for anyone. Such a press is now answered `409` and runs nothing; a button whose enabled state follows a posted input is judged once the post is bound, as on the desktop (ENGINE-505, SSR-491; finding M1 of the 2026-12-12 security delta audit).
- The off-plan log writes the page's route template instead of the request's decoded path, so a visitor can no longer add lines to it with `%0A` or `%09` and route parameters that are capabilities (`/reset/{token}`) stay out of it, and its file is created readable by its owner only on Unix. A log whose file cannot be opened or written logs one warning (`OffPlanLogFailed`) and takes no more lines, and its queue is bounded at 4096 lines, so a wrong path no longer grows the process's memory with every request (SSR-492, SSR-493; findings L1 and L2).
- A page mounted ahead (`Aioros:Premount`) and the live prompts' expiry are started outside the flow of the request that triggered them, in the invariant culture, so a page another visitor takes no longer carries the first visitor's culture, `HttpContext`, user or post scope into code that runs when it is attached (ENGINE-506; finding L3).
- A live prompt's `_live` name is bound to the visitor who opened it: the signed-in user, or a random browser id in an `HttpOnly`, `SameSite=Strict` cookie (`aioros-visitor`) set by the first button post with live prompts on. Another visitor's post carrying it is replayed on a page of its own instead of continuing the first visitor's command in their models (ENGINE-501, SSR-494; finding L4).

## [0.1.0-preview.11] - 2026-12-11

### Breaking

- `PlatformRules.DispatcherClock` is removed, with the workaround it applied on Wayland. Avalonia 12.2 reads the platform's clock in its dispatcher itself (Avalonia issue 22064), so timers and animations run on time without it (PLATFORM-03).

### Changed

- Aioros builds on Avalonia 12.2.1, and its packages depend on it. Every other dependency is on its latest version, among them OpenIddict 7.10.1 (`Aioros.SignIn`), ReactiveUI 28.1.0 and ReactiveUI.Avalonia 14.7.1 (`Aioros.ReactiveUI`). Packages of .NET itself stay on the 10.0 line the framework targets. The source generators keep their reference to Roslyn 4.14, so they still load in older .NET 10 SDKs.
- Plans follow Avalonia 12.2's compiled bindings. A simple compiled binding is now a typed binding expression, and the indexes of the lists a compiled binding reads are kept in function pointers to the getters Avalonia's XAML compiler generates; the plan reads both, so bound values and indexed paths are planned as before.

### Added

- `FlexPanel`, new in Avalonia 12.2, is written as a CSS flexbox: the panel's direction, wrapping, alignments and gaps, and each child's `Flex.Order`, `Flex.Grow`, `Flex.Shrink`, `Flex.Basis` and `Flex.AlignSelf` (LAYOUT-103). `InputPaneAwareDecorator` writes its child as a `Decorator` does (LAYOUT-06).

## [0.1.0-preview.10] - 2026-12-11

### Fixed

- A field keeps its name when a control written before it is hidden or shown. Fields and buttons were numbered in the order a render wrote them, so a control that `IsVisible`, a tab or a template hid or showed moved the names of every field after it, the layout's among them: a post from the page the browser showed could bind a text box's value into another control, such as the check box that opens a layout's `c:Sheet`, or press another button ([#152](https://github.com/singularengine/aioros/issues/152)). A field's id now comes from its control's place in its region (the type, name and index of each ancestor), as Blazor's sequence numbers come from the source and React's `useId` from the tree, so no other control's name moves; the plan carries each id, so it writes the names the engine writes. The fields of a bound list's items keep their keyed names.

### Security

- A post no longer changes a read-only or disabled text, masked text, auto-complete or number box. The page writes such inputs `readonly` or `disabled`, so the browser never sends an edit, but a forged post did, and a two-way binding carried it into the model, on the plan's path and on the engine's. Both now keep the value whatever the post carries. A box whose read-only flag is bound to the model is locked while the flag holds, and a box whose enabled state follows another input is left to the engine (SSR-473, ENGINE-468; finding H1 of the 2026-12-11 security delta audit).
- A post that uploads a file is answered by the engine again. Since fields a post may leave out were planned optional, the plan could answer a multipart post carrying a file and drop the file (SSR-474; finding H2).
- `Aioros.DevTools` drives the Chromium it launches over its pipe (`--remote-debugging-pipe`, as Playwright and Puppeteer launch it) instead of a DevTools port on the loopback address. Any other process of the same user could find that port in the profile's `DevToolsActivePort` and drive the browser without a credential, including opening a `file://` address to read a local file. Another process now reaches a target only through the tool's own loopback endpoint, with a random token, and is relayed to that target alone: `Target.*` and `Browser.*` commands, local files handed to the page, downloads and navigations other than `http`, `https` or `about:blank` are refused with a protocol error, a connection without the token, with a wrong one or from a web page (an `Origin` header) is refused with `token-refused`, and a handshake longer than 8 KiB or slower than 10 seconds is dropped.

### Breaking

- Field and button names outside bound lists are `f` followed by a structural id from 2^30 up (`f1273451303`, a `_btn` value `1415248501|…`) instead of `f0`, `f1`, …: code or tests that wrote `f0` or `_btn=0|` read the names from the page instead. A plans file written by an earlier version (`aioros.plans.json`) must be written again with `aioros build`.
- `DevToolsTarget.Endpoint` is the tool's endpoint for the target, `ws://127.0.0.1:<port>/devtools/page/<id>?token=<token>`, instead of Chromium's own page endpoint; `DevToolsPage.ConnectAsync` opens it as before, and an endpoint without its token fails with the new code `token-refused`. `DevToolsBrowser.Endpoint` is removed, since the browser has no DevTools port.

### Changed

- A post leaves its page's plan only for the undescribed fields it carries. The plan declined every post to a page that held one field it could not describe, so one `ButtonSpinner`, `FilePicker` or disabled `ColorPicker` sent all the page's posts to the engine, about 4000 times slower than the plan. Those controls' fields are planned optional, since a post that leaves them out (a submit button not pressed, no file chosen, an input the browser does not send) leaves them as the engine finds them: the plan answers a post without them and the engine one that carries them, as a kept field already did (SSR-267). A plans file written before keeps declining such posts until it is written again.

- The plan binds a posted `MaskedTextBox` without the engine, formatting the posted text through its mask as Avalonia's box does: the model receives the formatted text when the mask accepts the post, and nothing changes when it refuses it. A page with a masked box sent every post to the engine; a box with a `PasswordChar` still does, since its displayed text is not its value.

### Added

- A design tool pushes a `UserControl` that lives in a class library the app references (`xaml_push`, `xaml_patch`, `xaml_commit`, `xaml_revert` and `POST /_aioros/design/xaml`), named by its path from the app's folder (`../Library/Panel.axaml`), instead of being refused with `outside-project`. The referenced projects are read from the app's project file and theirs, transitively; every instance of the control on every page, web and native, shows the pushed text, its code-behind keeps working with the new named elements, an error answers its line and column in the control's text, and `xaml_commit` writes the library's file. A path outside the app that no referenced project holds is still refused with `outside-project`, and a library file that is not a control (a dictionary, a style) with `not-live-yet` ([#153](https://github.com/singularengine/aioros/issues/153)).

## [0.1.0-preview.9] - 2026-12-10

### Changed

- The native renderer serves several tools: it stays up while any admitted tool is connected and exits when the last one leaves, or when a tool sends `{"op":"shutdown"}`, instead of exiting when any one tool disconnects. A tool's `open` takes the same design data source as the web target's `X-Aioros-Design` (`source=real|mock:<scenario>|fake:<Type>`), refused with `unknown-fake`, `unknown-scenario` and `unknown-source`; `scenario` keeps working ([#133](https://github.com/singularengine/aioros/issues/133), [#143](https://github.com/singularengine/aioros/issues/143)).
- A desktop app run as a design tool's renderer redraws every open view when the runtime applies a C# edit to it, as its own window already does under `dotnet watch`: the views keep their windows and their models, so a method edited in a view model shows at once with the page's state intact. Until now the renderer only followed XAML.
- The native renderer answers an open, a push, a navigation or an input once the view settles, or after six frames while the page keeps changing, as an endless animation does, instead of at the end of its wake: on a page with spinners an open took 17.9 s and a push about 30 s, now 1.5 s and 0.55 s. `aioros mcp --native` starts the renderer with the workstation collector (`DOTNET_gcServer=0`), so its memory no longer grows with the machine's processors (352 MB instead of 571 MB on 28 processors), and a test guards that a push releases the page it replaced ([#140](https://github.com/singularengine/aioros/issues/140)).
- In development, a kept page answered with new models whose lists are new instances holding equal items (each item's own equality, a record's by value) writes only the swapped element, or nothing, as it does for models of the same values: the list control's containers made again from those items are not a change either. A list that really changed still writes the whole page, or is swapped with its element when it is inside the swapped one ([#136](https://github.com/singularengine/aioros/issues/136)).
- In development, once XAML was reloaded, the engine keeps each page's realized window between answers and, after an edit of the page's own XAML, swaps only the smallest element holding every change instead of composing, styling, realizing and laying out the whole page, its layouts and their modals again, and, when nothing else on the page changed, writes only that element into the last answer; the answer is the same, byte for byte, as a full render. At most `Aioros:KeptPages` pages are kept (4 by default, 0 keeps none), the one answered longest ago closed first. An edit of a layout, of a style or of `App.axaml`, of the page's root or resources, of a named element or of a binding that reads one, a page with views, and the first edit of a page compiled with the app render the whole page as before ([#131](https://github.com/singularengine/aioros/issues/131)).
- In development, a XAML save refetches only the open pages composed from the saved file, its page or one of its layouts, instead of every open page; a file no page is composed from (`App.axaml`, a style, a resource dictionary, a component), a code edit and a server that names no scoped source still refetch every page. A page names its sources in `<meta name="aioros-sources">` and its plan answers, and the `reload` event carries `{"source":…,"scoped":…}`. With six pages open, the edited page waited behind the five others ([#105](https://github.com/singularengine/aioros/issues/105)).
- In development, a page whose XAML was reloaded is answered by the engine without compiling its plan, and the plan is compiled and verified afterwards with models loaded in a scope of its own, one verification at a time per page; the engine's headless windows no longer draw frames nobody reads (their render timer ticks once a second, a capture forcing its frame), a page is checked for objects of another thread once per window instead of at every layout, and assembly names are read once ([#107](https://github.com/singularengine/aioros/issues/107)).
- A development reload keeps the open popovers, and the check boxes, radio buttons and selects the person changed unless the server's value changed too ([#107](https://github.com/singularengine/aioros/issues/107)).

### Added

- In bridge mode, `aioros mcp --user <name> --roles <role,role>` opens its hub session as that design user: `session_open` carries `user` and `roles` (`designer` with `--roles` alone), when the session opens and when it is opened again. A hub whose `session_open` does not take them ignores them ([#137](https://github.com/singularengine/aioros/issues/137)).
- View contracts: a page whose `x:DataType` is an interface marked `[ViewContract]` takes the app's one hand-written implementation as its model, built from its loader's data when it has one; no implementation (`AIOROS035`) or several (`AIOROS036`) is a warning, and classes marked `[DesignData]` or `[GeneratedMock]` are not counted. In design builds (`AiorosDesign`, true in Debug and false in Release) the generator writes a mock of each contract, filled from the `default` scenario of the page's `Page.scenarios.json` without reflection, with commands that do nothing, and lists the contract's `[DesignData]` fakes on `PageDefinition.Design`; an invalid `default` scenario is a warning at its line and column (`AIOROS037`), and a contract page with neither an implementation nor a `default` scenario is a warning too (`AIOROS038`). A design request picks the page's data with `source=real`, `mock:<scenario>` or `fake:<Type>` in `X-Aioros-Design`, refusing an unknown fake, scenario or source with `400` and its code, and the native renderer fills contract slots from the mock. In a design build, a contract page with no implementation runs on its `default` scenario's mock for every request, so it shows before its view model exists. A `[DesignData]` fake lives in a file named `*.Design.cs`, which a build without `AiorosDesign` leaves out of `Compile`, and one declared anywhere else is an error (`AIOROS039`), so no fake reaches a Release build. Release builds have no mock and name no fake, and `*.scenarios.json` is never content ([#128](https://github.com/singularengine/aioros/issues/128)).
- `aioros mcp` keeps its hub session alive when it bridges to a hub that supports `session_alive`: it calls `session_alive { every: 30 }` when the session opens and every 30 seconds while the agent's stream is open; a hub that does not list the tool gets no keep-alive. A request the hub refuses with `401` (a session the hub no longer admits) is sent again once with a session opened again under the same name, and a hub that refuses that new session (`session-limit`) ends the bridge with its code and message on standard error, as a refused first session does ([#127](https://github.com/singularengine/aioros/pull/127)).
- A native renderer for design tools: a desktop app started headless with `AIOROS_RENDERER_TOKEN` opens no window of its own and serves a loopback control channel (one JSON command per line, the tool's token first) on which a tool opens views, each with its own window, navigator, size, theme and scenario, navigates, sends input, pushes and reverts sources, and captures PNGs. Each view writes its frames, only while they change, to a ring file of its own (`FrameRingWriter`, `FrameRingReader` in `Aioros.Runtime.Design`) that a reader in another process reads without tearing and without allocating; the channel announces the frames and never carries them. A page's `Page.scenarios.json` gives design data per scenario, read instead of running the loaders; an unknown scenario is refused. `aioros mcp --native` runs the app's renderer beside its web preview, and `xaml_push` and `xaml_revert` then answer a `native` target with its error and frame ([#124](https://github.com/singularengine/aioros/issues/124)).
- `Aioros.DevTools`, a small DevTools protocol client with no dependency beyond .NET: it starts a headless Chromium (`CHROMIUM` or the path) with a fresh profile and background throttling off, opens a target per view in a browser context of its own at a size, device scale, color scheme and extra headers (`window.aiorosDesign` set before the page's scripts), streams a JPEG screencast acknowledged after the consumer took each frame, at a rate per view state (live, every sixth frame, parked) and without allocating per frame, takes PNG captures, and sends pointer, wheel, touch, key and text input. A target's own endpoint lets another process attach to it. Failures are `browser-unavailable`, `browser-gone`, `target-gone` (including commands pending when a session detaches) or `protocol-error`, and a consumer that throws drops only its frame. `aioros mcp` answers a push's web frame from it when a Chromium is found (`"by": "browser"`) and from the engine's capture otherwise (`"by": "engine"`). A page's layout tree (`DevToolsPage.LayoutAsync`, from `DOMSnapshot.captureSnapshot`) lists every element with its tag, parent, border box and `data-aioros-src`. A design request in development is answered by the engine's design render, which marks each control's outermost element with its place in the XAML (`data-aioros-src="<file>(<line>,<column>)"`). Other answers are unchanged, and design answers are never kept ([#115](https://github.com/singularengine/aioros/issues/115)).
- `aioros mcp`, an MCP server for agents over stdio (official C# SDK 2.4.1, MCP 2026-07-28), with its tools in the new `Aioros.Mcp` package: `xaml_push` and `xaml_patch` show a source's text in the running app without saving it and answer its version, errors and frame; `xaml_get`, `xaml_commit` (refused with `disk-changed` when the file moved since the draft started) and `xaml_revert`; `app_info`, `preview_start`, `preview_stop`, `preview_navigate`, `list_routes`, `list_engine_pages`, `check_xaml` and `render_route`; `catalog_controls`, `search_docs` and `scaffold`. When `.aioros/hub.json` names a hub that answers, or `AIOROS_HUB` names the command that starts one, `aioros mcp --name <name>` relays to it instead. `aioros init-agents` writes how agents use it into the app's `AGENTS.md` ([#111](https://github.com/singularengine/aioros/issues/111)).
- Design endpoints in development, answered only to the tool that started the app (loopback and its development token): `POST /_aioros/design/xaml` shows a source's text without saving it, `/revert` shows its file again, `GET /routes`, `POST /check` (one route's plan with its posts verified, or whether a text parses) and `GET /engine-pages` (the pages and posts the engine answers and the requests whose plan missed). The `X-Aioros-Design` header fixes a request's theme and culture, and `Aioros:WatchSources=false` turns the web and desktop file watchers off when a tool feeds the sources ([#111](https://github.com/singularengine/aioros/issues/111)).
- The installed app's live stream (`/_live`) can gather invalidations over a window the server sets (`Aioros:LiveWindow`, in milliseconds, up to one second, off by default) and send them as one event, and it carries a small view's new answer with its invalidation (`data`, in `/_data`'s shape, up to `Aioros:LiveDataBytes`, 4 KiB by default, at most 32 KiB), so the app shows it without refetching the view. The stream names its page, its data contract and its views with the keys each read; the server runs the view's loader once under the page's access rules and with the stream's user. An answer over the limit, a refused one, or a page, view or contract the server does not know is sent as keys only, as before ([#112](https://github.com/singularengine/aioros/issues/112)).
- A XAML reload failure names its line and column: `XamlSources.Reload` and `AvaloniaPageEngine.ReloadAsync` return a `XamlError`, `XamlReloadFailed` and the development channel's `failure` event carry `line` and `column`, and the desktop's error reads `Page.axaml:3:6: …`. A page opened by a design tool that sets `window.aiorosDesign` sends its failures to the tool as `aioros:failure` events (and to the parent window when framed) instead of drawing the overlay ([#107](https://github.com/singularengine/aioros/issues/107)).

### Fixed

- The .NET 10 packages (`Microsoft.*`, `System.IO.Hashing`, `System.Security.Cryptography.ProtectedData`) move together to 10.0.16, and `Microsoft.Bcl.Cryptography`, which reaches `Aioros.SignIn` and the apps through other packages, is pinned to 10.0.16 with central transitive pinning: 10.0.12 had a denial of service in `Microsoft.Bcl.Cryptography` ([GHSA-jhxf-6qff-p2jg](https://github.com/advisories/GHSA-jhxf-6qff-p2jg), CVE-2026-128145) and in ASP.NET Core Identity ([GHSA-47j5-f64q-w7xc](https://github.com/advisories/GHSA-47j5-f64q-w7xc), CVE-2026-136581). The SDK already carries the 10.0.16 runtime.
- A reload whose XAML loads but fails once laid out (a control that throws while measured) keeps the last valid text instead of breaking the page's next render, and a save read while an editor is still writing it no longer reports a failure that is gone a moment later ([#107](https://github.com/singularengine/aioros/issues/107)).

- A not-found page keeps its layouts' access rules: an unknown URL under a guarded layout challenges or forbids before any loader runs, as a known page behind the same layouts does, instead of running the layout's loader for anyone and answering `500` ([#116](https://github.com/singularengine/aioros/issues/116)).
- A page reloaded at run time (an edit pushed by `xaml_push`, or saved) resolves each `using:` namespace against the assembly that defines the types it uses there, the app's own first and then the assemblies beside it that it references, as the build does, so a page whose view model and view live in class libraries loads ([#118](https://github.com/singularengine/aioros/issues/118)).
- `check_xaml` and `render_route` check and render a guarded page as a design user, `aioros mcp --user <name> --roles <role,role>`, whose header the design endpoints and the capture count only from the tool that started the app; without one, a loader's refusal is answered as `sign-in-required` or `forbidden`, never as a parse failure or a `500` ([#119](https://github.com/singularengine/aioros/issues/119)).
- The design user of `aioros mcp --user <name> --roles <role,role>` now counts on page requests too, so the browser's frames and layout tree and the native renderer's views show a guarded page as that user instead of its sign-in page: a page request that carries the tool's design header (development, loopback, the development token) and `X-Aioros-Design-User` is signed in as that user before the app authenticates it, the browser contexts send the header, and the renderer's `open` command takes a `user` for the view's page requests ([#126](https://github.com/singularengine/aioros/issues/126)).
- `aioros mcp` no longer falls back to its own tools when the repository's hub refuses the session (its session limit, for example): it serves only `hub_refused`, which answers the hub's code and message, and writes them to standard error ([#120](https://github.com/singularengine/aioros/issues/120)).

### Breaking

- `HubSession.OpenAsync` answers a `HubOpening` (the session, or the hub's `HubRefusal`) instead of the session or none ([#120](https://github.com/singularengine/aioros/issues/120)).
- `XamlSources.Reload` and `AvaloniaPageEngine.ReloadAsync` return a `XamlError` (message, line, column) instead of the message alone.
- The installed app's loader results come from the named client `Aioros.Data` of `IHttpClientFactory`, so a handler added with `ConfigureHttpClientDefaults` covers `/_data` and `/_live` as it covers the server functions; `AddInstalledAppSignIn` no longer registers `ILoaderResults` itself. `Aioros.Runtime` now depends on `Microsoft.Extensions.Http`, and `ILiveKeys` has a watch of a page's views, implemented by default from its keys ([#112](https://github.com/singularengine/aioros/issues/112)).

### Security

- A live stream reads each view it names once: a stream naming the same view many times in its query ran the view's loader once per name on every invalidation.
- The desktop renderer's control channel reads a client's first line, its token, up to 4,096 characters and for at most 10 seconds, then disconnects it. Any local process could make the renderer buffer an endless first line or hold a connection open before presenting a token.
- `aioros mcp` bridges only to a hub whose endpoint is on the loopback address. A repository's `.aioros/hub.json` naming another address, or an absolute `mcp` path, sent the agent's session, the file's token and every tool call there.

## [0.1.0-preview.8] - 2026-12-09

### Fixed

- The answer to a post on a live page no longer takes the page back when it lands after newer pushes of the page's stream (Aioros.Cosmo's Replay on a streaming code block ended on an early frame): the answer carries the number of pushes its stream had sent when the post ran (`X-Aioros-Live-Kept`), and the script leaves an answer older than the pushes it has shown ([#95](https://github.com/singularengine/aioros/issues/95)).
- A field inside a dialog or a flagged panel whose state is bound two way (Aioros.Cosmo's `c:Dialog` or `c:Sheet` with `IsOpen="{Binding …}"`) no longer posts a change when it loses the focus: a container marked to post the change of its own hidden check box speaks for that check box only, as an expander already did, and a field inside it posts on its own only when it is marked to ([#99](https://github.com/singularengine/aioros/issues/99)).
- An input written after one a local input hides or shows (a switch hiding a slider before a numeric box, or a text box before a second switch it enables) takes the value the browser posted for it in the plan's answer, as in the engine's, instead of losing it when the names after the hidden input shift ([#83](https://github.com/singularengine/aioros/issues/83), [#84](https://github.com/singularengine/aioros/issues/84), found by the page generators).
- A library control's template presenter that shows its bound text (Aioros.Cosmo's `c:Badge`) is written for a text and for a null, so a text that was null when the plan was compiled is written instead of an empty presenter, and a null no longer leaves an empty text where Avalonia writes none ([#81](https://github.com/singularengine/aioros/issues/81)).
- A link followed while a post of the page is waiting for its answer leaves the page for good: the post's late answer is no longer applied over the link's page, and a press on the new page is posted at once instead of being ignored until that answer lands ([#80](https://github.com/singularengine/aioros/issues/80)).
- A marked dialog that shows itself in the window's overlay layer (Aioros.Cosmo's `c:Drawer` with a bound `IsOpen`), opened by a post the engine answers, is written once, in the page's `<dialog>`, instead of a second time after the page as a notice above the modal ([#79](https://github.com/singularengine/aioros/issues/79)).
- A layout's outlet is not wrapped in a second `<main>` when the page's main region comes from its landmark (`AutomationProperties.LandmarkType="Main"`, as Aioros.Cosmo's `SidebarInset` around a nested layout's outlet), so the page writes one `<main>` and the sidebar stays outside it ([#82](https://github.com/singularengine/aioros/issues/82)).

### Added

- `a:Web.ExactQuery` marks a link current only when the request's query holds exactly the link's parameters, none more, on the server, in the plans file, on the desktop and after a navigation that keeps the layout, so a filter bar's «All» link is not current beside the chosen value; `a:Web.Exact` and unmarked links keep their rule ([#78](https://github.com/singularengine/aioros/issues/78)).
- A post carrying the open state of an overlay the browser alone opens (Aioros.Cosmo's `c:Drawer` with a `Trigger`, its `IsOpen` not bound) as the page wrote it, closed, is answered by the plan instead of the engine, and the precompile no longer leaves the page's fields to the engine for it; a post whose command navigates is no longer rendered by the engine only to be redirected ([#77](https://github.com/singularengine/aioros/issues/77)).

### Security

- In development, `/_aioros/capture` answers only the tool that started the app: a request from the loopback address with its development token (`X-Aioros-Development-Token`, as `/_aioros/dev/build` already required), and `403` otherwise. It ran a page's loaders without the page's access rules for any caller that could reach the development server. The compatibility bench gives the app a token and sends it.
- An app served under a sub-path writes the base percent-encoded in front of the URLs it rewrites. A base a request can set (`X-Forwarded-Prefix` through `UseForwardedHeaders` with `ForwardedHeaders.XForwardedPrefix`) was written as it was, so a quote in it could close the attribute and write markup into the page.
- A post answered from the plan restores a travelling state only under its own kind of name: a library control's state from `_s{n}`, which the server seals, and an overlay's open state from `_m{n}`, as the engine reads them. A library's state posted as `_m{n}` was restored by the plan without its seal.

## [0.1.0-preview.7] - 2026-12-06

### Fixed

- A library content control's bound `Content` (Aioros.Cosmo's `c:Alert`) is a slot of its binding, as its bound `Title` is, instead of being learned by value, so a request with another text is answered by the plan ([#71](https://github.com/singularengine/aioros/issues/71)).
- A dialog the browser opened (Aioros.Cosmo's `c:Drawer`) whose link navigates within a layout is gone at once on the new page, as on a full load, instead of playing its exit transition there ([#72](https://github.com/singularengine/aioros/issues/72)).
- A bound list empty at compile inside a panel with a breakpoint flag (Aioros.Cosmo's `SidebarProvider`) precompiles again, with no item for the empty list, as on 0.1.0-preview.4 ([#69](https://github.com/singularengine/aioros/issues/69)).
- A bound `TableView` empty at compile learns its rows from a stand-in of the list's item type and is reusable, as an `ItemsControl` is (ENGINE-19), so a later request whose table has rows is answered by the plan ([#65](https://github.com/singularengine/aioros/issues/65)).

## [0.1.0-preview.6] - 2026-12-05

### Added

- A request the engine answers because its page's plan cannot write its models is logged as a warning (`PlanMissed`, category `Aioros.Pages.PlanMisses`) and counted on the `aioros.page.plan_miss` counter of the `Aioros.Pages` meter, tagged with the route and the answer (`PlanMisses`), so a test or a dashboard sees a variant of a route the precompile did not prove ([#62](https://github.com/singularengine/aioros/issues/62)).

### Fixed

- A control in a bound `TableView`'s cell under a flag with a breakpoint (Aioros.Cosmo's `c|SidebarProvider[IsMobile=True]`) keeps its narrow look, in the plan and in the engine's render, instead of taking its plain one ([#64](https://github.com/singularengine/aioros/issues/64)).

## [0.1.0-preview.5] - 2026-12-05

### Fixed

- A list item whose look a `:nth-child` or `:nth-last-child` style changes (the first item bold, say) keeps its look under a flag, a breakpoint or a container query in the plan, instead of failing the precompile with `the compiled plan does not reproduce the Avalonia render` ([#60](https://github.com/singularengine/aioros/issues/60)).

## [0.1.0-preview.4] - 2026-12-05

### Fixed

- A page post whose body is not a form (a scanner's `text/xml` probe, or no content type) is answered 415 instead of throwing `Incorrect Content-Type` out of the page handler and answering 500 ([#52](https://github.com/singularengine/aioros/issues/52)).
- A library control's bound `Content` that reads a member of a member of the item (`c:Badge Content="{Binding Outcome.Label}"`) in a list empty at compile is a slot of the plan, as a one-member path is since #46, instead of failing the precompile with `Badge.Content is bound, and the plan does not follow it` ([#54](https://github.com/singularengine/aioros/issues/54)).
- A list's items styled under a flag with a breakpoint (`c|SidebarProvider[IsMobile=True] :is(Button).touch` in Aioros.Cosmo) keep their narrow look in the plan when a `:nth-child` or `:nth-last-child` style is in scope, as one of Aioros.Cosmo's theme's always is, instead of failing the precompile with `the compiled plan does not reproduce the Avalonia render` ([#56](https://github.com/singularengine/aioros/issues/56)).

## [0.1.0-preview.3] - 2026-12-05

### Added

- A page's or layout's head takes `{x:Static}` (`a:Page.Title="{x:Static r:Strings.Summary}"`), read on each request under its culture, so a page without a loader has a translated title and description; `PageDefinition.HeadReader` and `LayoutDefinition.HeadReader` carry it ([#35](https://github.com/singularengine/aioros/issues/35)).

### Fixed

- A check box, switch or toggle bound two way to a member another control of the page reads (a field shown with `IsVisible="{Binding KeepAsRule}"`) posts as it changes, so the field appears in the browser as it does on the desktop; a box nothing follows still waits for the form's post ([#39](https://github.com/singularengine/aioros/issues/39)).
- Warning `AIOROS017` also points at a view model whose held view models (a list's items, a panel) have commands and state but which cannot `Receive` its loader data, since such state is lost when the loaders run again after a command; the guide says so ([#38](https://github.com/singularengine/aioros/issues/38)).
- A local input whose field name another took after a hidden input shifted the names (a check box hiding a tab control before a toggle button) no longer binds the value the browser posted for that other input, so the plan renders the toggle as Avalonia does; found by the page generators ([#43](https://github.com/singularengine/aioros/issues/43)).
- A control whose class is bound under a container query (`Classes.older="{Binding IsOlder}"` with a `ContainerQuery` that hides `.older`) takes each class's look, instead of the other's, and an item of a list that was empty when the plan was compiled takes the query's looks, so such a page verifies on every run ([#42](https://github.com/singularengine/aioros/issues/42)).
- A flagged panel's sheet (`a:Web.Sheet`, Aioros.Cosmo's mobile sidebar) opened in the browser closes when a link inside it navigates to another page, also when the sheet sits in a layout the navigation keeps ([#48](https://github.com/singularengine/aioros/issues/48)).
- A path stroked with a library line's foreground (`$parent[c:TraceLine].Foreground`) in a list item compiles to a plan when the line's other bindings (`IsVisible`, `Content`) do not move its foreground, instead of failing with `Path.Stroke is bound` ([#47](https://github.com/singularengine/aioros/issues/47)).
- A library control's bound `Content` (`c:Badge`, `c:Avatar`) in the template of a list that is empty at compile is a slot, as it is when the list has items, instead of failing with `… is bound, and the plan does not follow it` ([#46](https://github.com/singularengine/aioros/issues/46)).
- A head attribute written as another markup extension (`{Binding}`) is reported by warning `AIOROS034` and left out, instead of being written as its text ([#35](https://github.com/singularengine/aioros/issues/35)).

## [0.1.0-preview.2] - 2026-12-04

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
- A stale press in a keyed list item whose buttons changed (`Save` while the item now asks `Confirm delete`) is answered as stale and runs nothing, instead of running whatever button now stands at its position ([#28](https://github.com/singularengine/aioros/issues/28), [#30](https://github.com/singularengine/aioros/pull/30)).
- `a:Web.HideAbove`, `HideBelow`, `StackBelow` and `CollapseBelow` put their boundary on the wide side, as documented: at exactly the width the wide layout shows, and a `DrawerPage`'s menu button shows exactly when its drawer is an overlay ([#22](https://github.com/singularengine/aioros/issues/22), [#30](https://github.com/singularengine/aioros/pull/30)).
- A link's and an invoker button's `MinHeight` is written on the web, as their `MinWidth` was, so a link can be a 44 px touch target ([#23](https://github.com/singularengine/aioros/issues/23), [#30](https://github.com/singularengine/aioros/pull/30)).
- Below a sheet panel's breakpoint its trigger says `aria-expanded="false"` from the load, after each answer and on resize, while the sheet is closed ([#24](https://github.com/singularengine/aioros/issues/24), [#30](https://github.com/singularengine/aioros/pull/30)).
- A drawer, sheet or dialog opened in the browser closes when a link inside it navigates to another address, as a full load of that address shows it ([#25](https://github.com/singularengine/aioros/issues/25), [#30](https://github.com/singularengine/aioros/pull/30)).
- A `:current` style applies to a templated control with `a:Web.Href` (a `Button`, a `HyperlinkButton`, Aioros.Cosmo's `SidebarMenuButton`), selected by its class or its type, its `FontWeight` included ([#21](https://github.com/singularengine/aioros/issues/21), [#30](https://github.com/singularengine/aioros/pull/30)).
- A library value bound in a flyout of a list item is no longer learned from the first item: the page is served by the engine with a failure naming the property, and a verification render that misses no longer escapes the compile ([#27](https://github.com/singularengine/aioros/issues/27), [#30](https://github.com/singularengine/aioros/pull/30)).
- A library value bound in the template of a list that is empty at precompile no longer runs the item's getters on a stand-in: the page fails with a reason naming the property instead of a bare `NullReferenceException` ([#26](https://github.com/singularengine/aioros/issues/26), [#30](https://github.com/singularengine/aioros/pull/30)).
- A browser modal (`a:Web.Modal`, Aioros.Cosmo's `Dialog` and `AlertDialog`) in a list item makes the plan fail with a reason naming it, so the engine writes one dialog per item, instead of a plan that drops the dialogs or repeats the first item's ids ([#29](https://github.com/singularengine/aioros/issues/29), [#30](https://github.com/singularengine/aioros/pull/30)).
- Several web hosts in one process share the engine instead of failing to start the second ([#7](https://github.com/singularengine/aioros/issues/7), [#15](https://github.com/singularengine/aioros/pull/15)).

### Security

- The repository builds with SDK 10.0.404 (runtime 10.0.15, a .NET security release), and the Showcase sample's Aspire packages move to 13.6.5 (GHSA-4g86-54fm-h9h8, GHSA-f7vh-h5g3-7jrh) ([#18](https://github.com/singularengine/aioros/pull/18)).

## [0.1.0-preview.1] - 2026-11-09

The first public preview.

[Unreleased]: https://github.com/singularengine/aioros/compare/v0.1.0-preview.16...HEAD
[0.1.0-preview.16]: https://www.nuget.org/packages/Aioros/0.1.0-preview.16
[0.1.0-preview.15]: https://www.nuget.org/packages/Aioros/0.1.0-preview.15
[0.1.0-preview.14]: https://www.nuget.org/packages/Aioros/0.1.0-preview.14
[0.1.0-preview.13]: https://www.nuget.org/packages/Aioros/0.1.0-preview.13
[0.1.0-preview.12]: https://www.nuget.org/packages/Aioros/0.1.0-preview.12
[0.1.0-preview.11]: https://www.nuget.org/packages/Aioros/0.1.0-preview.11
[0.1.0-preview.10]: https://www.nuget.org/packages/Aioros/0.1.0-preview.10
[0.1.0-preview.9]: https://www.nuget.org/packages/Aioros/0.1.0-preview.9
[0.1.0-preview.8]: https://www.nuget.org/packages/Aioros/0.1.0-preview.8
[0.1.0-preview.7]: https://www.nuget.org/packages/Aioros/0.1.0-preview.7
[0.1.0-preview.6]: https://www.nuget.org/packages/Aioros/0.1.0-preview.6
[0.1.0-preview.5]: https://www.nuget.org/packages/Aioros/0.1.0-preview.5
[0.1.0-preview.4]: https://www.nuget.org/packages/Aioros/0.1.0-preview.4
[0.1.0-preview.3]: https://www.nuget.org/packages/Aioros/0.1.0-preview.3
[0.1.0-preview.2]: https://www.nuget.org/packages/Aioros/0.1.0-preview.2
[0.1.0-preview.1]: https://www.nuget.org/packages/Aioros/0.1.0-preview.1
