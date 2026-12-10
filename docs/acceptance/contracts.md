# View contracts

A page can bind to a **contract**: an interface marked `[ViewContract]`, named in its `x:DataType`. In production the page's model is the app's one hand-written class that implements it. In design builds (`AiorosDesign`, true in Debug and false in Release), the generator also writes a mock of the contract, filled from the `default` scenario in the page's `Page.scenarios.json`, and lists the app's `[DesignData]` fakes for it. A design request picks the data per request with `source=mock:<scenario>`, `real` or `fake:<Type>` in `X-Aioros-Design`.

Design files: a fake lives in a file named `*.Design.cs`, which a build leaves out of `Compile` unless `AiorosDesign` is true, as .NET MAUI's single project leaves `*.Android.cs` or `Platforms/iOS/**` out of the targets they do not belong to; the generator refuses a `[DesignData]` class anywhere else, so none can reach a Release build.

Precedents:
- Avalonia's `d:DataContext` and `Design.DataContext`, and WPF's `d:DesignInstance`: design-time data that never ships, beside the type the XAML binds to. Both keep it out of the running app by markup (`mc:Ignorable="d"`, and Avalonia's XAML compiler dropping `Design.*` properties outside the previewer), not by leaving the design classes out of the assembly; the classes a `d:DesignInstance` names still compile into Release, which is why fakes here also need a file convention.
- .NET MAUI's multi-targeting by file name and folder (`*.Android.cs`, `Platforms/Android/**`): an MSBuild item rule keeps code out of builds it does not belong to.
- Storybook's args and mocked modules: named data for a component, chosen per story.
- MSW's request handlers: one app answered by real or mocked data per request, with no change to its code.

19 criteria. Each has an identifier and exactly one test.

## The page's model

### CONTRACT-01: A contract page's model is its one hand-written implementation

- **Given** an interface `IInboxModel` marked `[ViewContract]`, one class `InboxModel` implementing it, and a page whose `x:DataType` is `IInboxModel`
- **When** the app is generated
- **Then**
  - the page's `CreateModel` returns an `InboxModel` built from the services;
  - no diagnostic is reported.

### CONTRACT-02: A contract page with a loader builds its implementation from the loader's data

- **Given** a contract page whose loader returns `InboxData`, and one implementation whose constructor takes `InboxData`
- **When** the app is generated and the page's loader runs
- **Then**
  - the loader's `CreateModel` builds the implementation from the loader's data;
  - no diagnostic is reported.

### CONTRACT-03: A contract with no hand-written implementation is a warning

- **Given** a contract page whose contract is implemented only by a class marked `[DesignData]`
- **When** the app is generated
- **Then**
  - `AIOROS035` is reported as a warning naming the page and the contract;
  - the page's `CreateModel` returns `null`.

### CONTRACT-04: A contract with several hand-written implementations is a warning naming them

- **Given** a contract page whose contract two classes implement, neither of them a fake
- **When** the app is generated
- **Then**
  - `AIOROS036` is reported as a warning naming the page and both classes;
  - the page's `CreateModel` returns `null`, so neither is chosen silently.

### CONTRACT-05: Accessors of a contract page read the members its contract declares

- **Given** a contract page whose XAML binds members the contract declares, and one implementation
- **When** the app is generated
- **Then**
  - the typed accessors include the implementation's members that the contract declares;
  - they read the values of an implementation instance.

## Design builds

### CONTRACT-06: A design build writes a mock of the contract filled from scenario data

- **Given** a contract page in a build with `AiorosDesign` set to `true`, whose contract has a string, a number, a list of records and an `ICommand`
- **When** the app is generated and the page's design mock is built from `{ "workspace": "Acme", "unread": 2, "messages": [{ "id": "1", "subject": "Hi" }] }`
- **Then**
  - the mock implements the contract;
  - the mock is marked `[GeneratedMock]` and lives in `Aioros.Generated.Design`;
  - its members hold the JSON's values, and a member the JSON leaves out keeps its type's default;
  - its command can execute and does nothing;
  - the generated code uses neither `JsonSerializer` nor `System.Reflection`.

### CONTRACT-07: A design build lists the contract's fakes, built from the services

- **Given** a contract page in a design build, and a class `InboxFake` marked `[DesignData]` that implements the contract and takes a service in its constructor
- **When** the app is generated
- **Then**
  - the page's design lists the fake under `InboxFake`;
  - the fake is built from the services.

### CONTRACT-08: A Release build has no mock and no fake

- **Given** the same app, with `AiorosDesign` unset or `false`
- **When** the app is generated
- **Then**
  - the page has no design (`Design` is `null`);
  - no type is generated in `Aioros.Generated.Design`;
  - the generated code names no `[DesignData]` class.

### CONTRACT-09: An invalid default scenario is reported with its position

- **Given** a contract page in a design build
- **When** its `Page.scenarios.json` holds any of these:
  - JSON that does not parse;
  - a `default.page` member the contract does not declare;
  - a value of the wrong kind (a string for a number, an object for a list);
- **Then** `AIOROS037` is reported as a warning for each problem, located in the scenarios file at the problem's line and column, naming the member and the kind expected.

### CONTRACT-10: A contract page with nothing to render on is reported

- **Given** a contract page in a design build with no hand-written implementation
- **When** its `Page.scenarios.json` is missing, or has no `default` scenario
- **Then** `AIOROS038` is reported as a warning naming the page: it has neither a real model nor sample data.

### CONTRACT-17: In a design build, a contract page with no implementation runs on its default scenario

- **Given** a contract page in a design build with no hand-written implementation, a loader, and a `default` scenario whose `page` data is `{ "workspace": "Acme" }`
- **When** the page's model is created for an ordinary request, with no design header
- **Then**
  - the model is the contract's mock built from the `default` scenario's `page` data;
  - the page has no loader, so the loader never runs;
  - in a Release build the same page's model is `null` and it keeps its loader, as before.

### CONTRACT-18: A Release build leaves out the app's design files

- **Given** an app importing Aioros's build targets, with a fake in `Models/InboxFake.Design.cs` and a class in `Models/Inbox.cs`
- **When** it is built in Debug and in Release
- **Then**
  - the Debug assembly contains both types;
  - the Release assembly contains `Inbox` and not `InboxFake`;
  - a Release build with `AiorosDesign` set to `true` contains both, so the switch is the property and not the configuration.

### CONTRACT-19: A fake outside a design file is refused

- **Given** a class marked `[DesignData]` declared in `Models/InboxFake.cs`
- **When** the app is generated, in a design build or not
- **Then**
  - `AIOROS039` is reported as an error at the class, naming it and saying it belongs in a file named `*.Design.cs`;
  - the same class in `Models/InboxFake.Design.cs` reports nothing.

## Choosing the data per design request

### CONTRACT-11: A design request with a mock source renders the page on the scenario's data

- **Given** an app in development with a contract page whose design has a mock, and the page's `Page.scenarios.json` with a `default` and an `empty` scenario
- **When** the tool requests the page with `X-Aioros-Design: token=…; source=mock:empty`
- **Then**
  - the page is rendered on the mock built from `empty`'s `page` data;
  - the page's loader and its real model are not used;
  - the same request without `source`, or with `source=real`, renders the real model.

### CONTRACT-12: A design request with a fake source renders the page on the fake

- **Given** the same app, whose page's design lists the fake `InboxFake`
- **When** the tool requests the page with `source=fake:InboxFake`
- **Then** the page is rendered on an `InboxFake` built from the request's services.

### CONTRACT-13: An unknown fake or source is refused

- **Given** the same app
- **When** the tool requests the page with `source=fake:Missing`, or with a source that is none of `real`, `mock:<scenario>` and `fake:<Type>` (`source=live`)
- **Then**
  - it answers `400` with `{ "code": "unknown-fake", "fakes": ["InboxFake"] }` and `{ "code": "unknown-source" }` respectively;
  - nothing is rendered.

### CONTRACT-14: A scenario the page does not have is refused

- **Given** the same app
- **When** the tool requests the page with `source=mock:crowded`, a scenario its file does not have, or requests a contract page that has no scenarios file with `source=mock:default`
- **Then**
  - each answers `400` with `{ "code": "unknown-scenario", "source": …, "scenario": … }`, naming the page's source and the scenario;
  - nothing is rendered.

### CONTRACT-15: The data source counts only in development, with the tool's token

- **Given** the same app outside development, and the same app in development
- **When** the tool requests the page with `source=fake:InboxFake`:
  - in production, with the token;
  - in development, with another token;
- **Then** each request renders the real model, and no fake is built.

### CONTRACT-16: The native renderer fills a contract page from its scenario's mock

- **Given** a contract page whose design has a mock, and its `Page.scenarios.json` with a `default` scenario
- **When** the page is opened in the native renderer under the scenario `default`
- **Then**
  - the view's model is the mock built from `default`'s `page` data;
  - the page's loader does not run.
