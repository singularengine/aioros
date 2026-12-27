# Source generator

The page registry generator (`src/Aioros.Generators/Pages`): it reads the project's `.axaml` files and emits, at build time, every route with its page, layouts and view-model factories, so the app discovers nothing at runtime.

132 criteria. Each has an identifier and exactly one test.

## Shell model

### GENERATOR-01: Pages are registered with their route source and model

- **Given** `Pages/issues/[id]/Page.axaml` whose root declares `x:DataType` for a view model
- **When** the project is built
- **Then** the registry holds the route `/issues/{id}`, the source `Pages/issues/[id]/Page.axaml` and a factory that builds that view model.

### GENERATOR-02: Models take their services from the provider

- **Given** a view model whose constructor takes services
- **When** its factory runs
- **Then** each argument comes from the service provider, and a view model registered in the provider is returned as is.

### GENERATOR-03: Layouts are listed outermost first

- **Given** `Layout.axaml` files around a page
- **When** the project is built
- **Then** the page's layouts are listed outermost first, each with its own view-model factory, or none when the layout declares no `x:DataType`.

### GENERATOR-04: Live pages are marked

- **Given** a page whose root sets `a:Web.Live="True"`
- **When** the project is built
- **Then** the page is registered as live.

### GENERATOR-05: Unknown models are build errors

- **Given** a page whose `x:DataType` names a type that does not exist
- **When** the project is built
- **Then** the build reports error `AIOROS001` at that file.

### GENERATOR-06: Conflicting routes are build errors

- **Given** two pages that resolve to the same route
- **When** the project is built
- **Then** the build reports error `AIOROS002` naming both files.

### GENERATOR-07: The application type is found

- **Given** a project with a class deriving from `Avalonia.Application`
- **When** the project is built
- **Then** the registry names it as the application type
- **When** none
- **Then** the registry names no application type.

### GENERATOR-68: Members reactive UI generates are named by its rules

- **Given** a view model reached from the XAML with fields marked ReactiveUI.SourceGenerators' `[Reactive]` (`_first`, `m_second`, `__third`, `fourth`, one with `SetModifier = AccessModifier.Protected`) and methods marked `[ReactiveCommand]` (`Save`, `OnSubmit`, `LoadAsync` returning `Task`, `PingAsync` returning `ValueTask`)
- **When** the app is built
- **Then**
  - `AiorosAccessors.All` holds getters for the properties that generator writes, named by its rules (`First`, `Second`, `Third`, `Fourth`, a setter for each except the protected one; `SaveCommand`, `OnSubmitCommand`, `LoadCommand`, `PingAsyncCommand`: the method's name, with `Async` dropped only from a method returning a `Task`, and `Command` appended), since one generator cannot see another's output
  - ReactiveUI.Fody's `[Reactive]` marks a public auto-property, which is read as written.

*Precedent: ReactiveUI.SourceGenerators 4.2.0's README ("Usage Reactive property", "Usage ReactiveCommand ... Note: the Async suffix is removed"), confirmed against its output.*

### GENERATOR-118: Read only lists indexed in XAML get index accessors

- **Given** an app type that is an `IReadOnlyList<T>` but not an `IList` (a ranking of its own) and XAML that indexes it (`{Binding Ranking[0].Name}`)
- **When** the app is built
- **Then** `AiorosAccessors.All` holds a getter named `[0]` on that type that reads its element without reflection and reads null when the index is out of range.

## Main app

### GENERATOR-08: The host entry point is generated when the host is referenced

- **Given** a project that references the Aioros host
- **When** it is built
- **Then** it gets `AiorosApplication.CreateBuilder(args)`, which passes the host the registry's pages, application type, assembly and project directory, and `builder.AddAioros(args)`, which passes the host the same app and the app's arguments to add Aioros to a builder the app created itself (SSR-441)
- **When** no host
- **Then** nothing is added.

## Aioros host

### GENERATOR-09: Duplicated files are listed once

- **Given** the same XAML file passed twice, as `dotnet watch` does
- **When** the project is built
- **Then** the registry lists its page once and the build reports nothing.

### GENERATOR-10: The not found page is registered

- **Given** `Pages/NotFound.axaml`
- **When** the project is built
- **Then** the registry exposes it as the not-found page with its layouts and view-model factory, and the entry point passes it to the host
- **When** none
- **Then** the registry has no not-found page.

### GENERATOR-11: The error page is registered

- **Given** `Pages/Error.axaml`
- **When** the project is built
- **Then** the registry exposes it as the error page and the entry point passes it to the host
- **When** none
- **Then** the registry has no error page.

### GENERATOR-12: Typed routes build URLs

- **Given** the routes `/`, `/issues`, `/issues/{id}`, `/issues/{id:int}/edit` and `/docs/{*slug}`
- **When** the project is built
- **Then** `Routes` has `Home`, `Issues`, `IssuesById(string id)`, `IssuesEditById(int id)` and `DocsBySlug(string slug)`, which build the URLs with each value escaped and the catch-all escaped per segment.

### GENERATOR-13: Sources are embedded on request

- **Given** a project with `AiorosEmbedSources` set to `true`
- **When** it is built
- **Then** `AiorosSources.Text(path)` returns the XAML of each page and layout by its project-relative path (quotes and line breaks kept) and `null` for an unknown path; without the property no sources class is generated.

### GENERATOR-55: The baked server origin is passed to the host

- **Given** a project that references the Aioros host and sets the MSBuild property `AiorosServer` to an origin
- **When** it is built
- **Then**
  - `AiorosApplication.CreateBuilder(args)` passes the host that origin as `AiorosApp.Server`; without the property, then `AiorosApp.Server` is not set.
  - The same holds for the installed app's URL scheme, `AiorosScheme`, passed as `AiorosApp.Scheme` (INSTALL-01).

## Plain model

### GENERATOR-14: Page loaders feed the view models constructor

- **Given** `Pages/issues/[id]/Page.axaml` and, beside it, `Page.Loader.cs` declaring a class that implements `ILoader<IssueData>`
- **When** the project is built
- **Then** the page's definition carries a loader that builds the loader class (from the provider when it is registered there, otherwise with its constructor's services from the provider), calls its `LoadAsync` with the request and returns its data, and a factory that passes that data to the view model's constructor parameter of type `IssueData` and every other parameter from the provider; the view model is never taken from the provider, which cannot know the data.

*Precedent: SvelteKit's `+page.server.ts` beside `+page.svelte`, Uno.Extensions `DataViewMap<TView, TViewModel, TData>`.*

### GENERATOR-15: Page and layout loaders are told apart by file name

- **Given** a folder with both `Page.axaml` and `Layout.axaml`, and beside them `Page.Loader.cs` and `Layout.Loader.cs`
- **When** the project is built
- **Then** each loader goes to the file it is named after: the page gets the page loader, the layout (for this page and every page below the folder) gets the layout loader, and a layout without a loader file has none.

*Precedent: SvelteKit tells `+page.server.ts` from `+layout.server.ts` by file name; Remix gives each route module, layout or page, its own `loader`.*

### GENERATOR-24: Ambiguous or wrong receive methods are build errors

- **Given** a view model whose method named `Receive` takes the loader's data type but cannot take new data (it is not public, is static, returns a value, or takes more parameters), or that has two candidates (a public `Receive(TData)` and an explicit `IRecipient<TData>.Receive`)
- **When** the project is built
- **Then** the build reports error `AIOROS008` at the XAML file, naming the view model, the data type and the reason, so new data is never pushed into the wrong method or silently dropped.

## Home model

### GENERATOR-16: Pages without loaders are built as before

- **Given** a page and a layout without a loader file
- **When** the project is built
- **Then** their definitions carry no loader and their factories build the view models as before (the provider's instance first, else the public constructor with the most parameters, each from the provider).

### GENERATOR-17: View models asking for data no loader provides are build errors

- **Given** a page or layout whose view model's constructor takes a type that a loader of the project returns, but whose own loader does not return it (or that has no loader)
- **When** the project is built
- **Then** the build reports error `AIOROS004` at its XAML file, naming the view model and the data type.

## Other model

### GENERATOR-18: Loader data the view model does not take is a build error

- **Given** a loader whose data type the view model of its page or layout does not take in its constructor (or whose page declares no view model)
- **When** the project is built
- **Then** the build reports error `AIOROS005` at the XAML file, naming the loader and its data type.

### GENERATOR-19: Loaders away from their page are build errors

- **Given** a class implementing `ILoader<T>` in a file that is not named after a page or layout beside it (`Page.Loader.cs` next to `Page.axaml`, `Layout.Loader.cs` next to `Layout.axaml`), a class with a public `LoadAsync` method in a `.Loader.cs` file that is not named after one, or a second loader for the same file
- **When** the project is built
- **Then** the build reports error `AIOROS006` at the class, so a loader is never silently ignored.

### GENERATOR-38: Loaders without data need no view model

- **Given** a class implementing the non-generic `ILoader` in `Page.Loader.cs` beside a page with no `x:DataType`, and another beside a page whose view model takes no loader data
- **When** the app is built
- **Then** neither `AIOROS004` nor `AIOROS005` is reported, each page's definition has a loader that runs the class and answers its result with no data, and the view model is created as without a loader (from DI, else its constructor); its data is written for the installed app (`/_data`, SSR-56) as `null` and read back as no data, and the page's data contract is the same as without the loader.

*Precedent: a Remix loader that only returns `redirect`.*

## Helpers

### GENERATOR-20: Loader results reach the runtime unchanged

- **Given** a loader that returns `LoaderResult.NotFound`, `LoaderResult.Redirect(path)`, or its data with a title and metadata
- **When** the generated definition runs it
- **Then** the result it hands the runtime carries the not found, the redirect, the title and the metadata unchanged with the data, with no reflection.

## Issue loader

### GENERATOR-21: Deferred loader data is a build error

- **Given** a loader whose data type is `IQueryable`, `IQueryable<T>` or `IAsyncEnumerable<T>` (or implements one of them, as `DbSet<T>` does), or is a type with a public property or field, a record's parameters included, of such a type (one level deep)
- **When** the project is built
- **Then** the build reports error `AIOROS007` at the loader class, naming the loader, its data type and the property, and saying that the data must be materialized (a list or array) because the loader's scope is disposed when it returns and because the data is sent to the installed app.

### GENERATOR-22: Materialized loader data builds cleanly

- **Given** loaders whose data is a `List<T>`, an array, or a record whose properties are lists, arrays, strings and numbers
- **When** the project is built
- **Then** no `AIOROS007` is reported.

### GENERATOR-29: Loader data the installed app cannot read is a build error

- **Given** a loader whose data is or holds, at any depth, an `object`, an interface or abstract class other than the supported collections without System.Text.Json's `[JsonDerivedType]` attributes (the message names `[JsonPolymorphic]` and `[JsonDerivedType]`), a delegate, a framework type that is not data (`Stream`, `Uri`), a dictionary whose keys are not strings, a type without a public constructor whose parameters all match its public properties, or a type the generated code cannot reach (a private nested type)
- **When** the project is built
- **Then** the build reports error `AIOROS011` at the loader class, naming the loader, its data type, the member's path and the reason; data already reported by `AIOROS007` is not reported again.

## Page receive generator

### GENERATOR-23: View models that receive data get it pushed

- **Given** a loader whose page's view model has a public instance method `Receive(TData)` returning `void`, taking exactly the loader's data type (written by hand, or implementing CommunityToolkit's `IRecipient<TData>`, also explicitly)
- **When** the project is built
- **Then** the loader's definition carries a `Receive` that calls that method on a view model with new data, directly, with no reflection; a view model without such a method gets none, so it is created again from new data.

*Precedent: CommunityToolkit.Mvvm `IRecipient<TMessage>.Receive`, the idiom view models already use to take pushed values; SvelteKit's `data` prop updated in place.*

## Setup

### GENERATOR-25: Registrations of unusable types are reported

- **Given** `AddServerFunction<TService, TImplementation>` naming a class, a generic interface, or an interface with a generic method
- **When** the project is built
- **Then** the build reports error `AIOROS009` at the call, naming the type and the reason, and generates no client or group for it.

### GENERATOR-26: Groups that are not constant or collide are reported

- **Given** a registration whose group is not a constant string, two registrations giving the same interface different groups, or two interfaces with the same group
- **When** the project is built
- **Then** the build reports error `AIOROS009` at the call, naming the interface and the reason, so a route never changes or collides silently.

### GENERATOR-31: Static mutable state in view models is reported

- **Given** a page's or layout's view model (or a base class of it declared in the app) with a static field that is not `readonly`, a static property with a setter, or a `static readonly` field whose type is a mutable collection (a `List<T>`, a dictionary, a set, an `ObservableCollection<T>`, a concurrent collection, or a mutable collection interface)
- **When** the project is built
- **Then** the analyzer reports warning `AIOROS013` at the member, naming the view model and the member and saying that static state is shared by every user on a server; constants, `static readonly` fields of other types, arrays, immutable, frozen and read-only collections, and instance members are not reported.

### GENERATOR-45: Keys that cannot be written are reported

- **Given** a server implementation whose `[Reads]` or `[Invalidates]` key names a placeholder that is no parameter of the method (`issue:{nope}`), a member that the parameter's type does not have (`{changes.Nope}`), a placeholder left open (`issue:{id`) or an empty key
- **When** the app is built
- **Then** `AIOROS019` reports it at the attribute with the key and the reason, and no code is generated for the group; valid keys produce no diagnostic.

### GENERATOR-50: Memoized functions run through the loads memo

- **Given** a server implementation whose method is marked `[Memo]`
- **When** the app is built
- **Then**
  - Its in-process caller runs the call through the memo of the loader's load, keyed by the group, the method and the arguments, so equal calls share one run and one result, and outside a load (a command) it calls the implementation directly
  - `[Memo]` on a method without a result, or whose result is an array, a mutable collection or a type with a public setter or a public writable field, is warning `AIOROS023` at the attribute naming the type and why, since a memoized result is handed to every loader that asked.

*Precedent: React `cache` (opt-in per function, one memo per server request).*

### GENERATOR-53: Cached functions call through the data cache

- **Given** a server implementation whose methods declare `[Cached(30)]` (with `[Reads]`) and `[Cached(30, Shared = true)]`
- **When** the app is built
- **Then**
  - Its in-process caller calls through the data cache with the function's name, its arguments, its lifetime, whether it is shared and its read keys written from the arguments
  - `AIOROS023` warns about `[Cached]` on a function whose result could be changed, as for `[Memo]`; and `[Cached(Shared = true)]` on a function whose implementation takes the request (`IHttpContextAccessor`, `HttpContext`, `ClaimsPrincipal`, `IPrincipal` or `IServiceProvider` in its constructor) is the error `AIOROS024`, and its caller does not cache.

### GENERATOR-54: Cached loaders carry their lifetime

- **Given** loaders marked `[Cached(60)]`
- **When** the app is built
- **Then** each loader's definition carries a 60 s lifetime; a `[Cached]` loader that reads `PageRequest.User` or `PageRequest.Cookies` (its data depends on the visitor, as Next.js's `cookies` makes a route dynamic), takes the request in its constructor or takes the user (a `ClaimsPrincipal` parameter of its `LoadAsync`, GENERATOR-56) is the error `AIOROS024` and its definition carries no lifetime, so its page is never cached.

### GENERATOR-122: Singleton view models are fixed to scoped

- **Given** the warning `AIOROS012` on a view model registered as a singleton (`AddSingleton`, `TryAddSingleton`, `AddKeyedSingleton` or `TryAddKeyedSingleton`, by a type argument or by `typeof`)
- **When** its code fix is applied
- **Then** the call registers it as scoped instead (`AddScoped`, `TryAddScoped`, `AddKeyedScoped`, `TryAddKeyedScoped`), keeping its type arguments, its arguments and the rest of the file as they were, and the warning is gone.

*Precedent: the .NET analyzers' code fixes (`CA1822` makes a member static), offered at the diagnostic in the IDE and by `dotnet format`.*

## Everything model

### GENERATOR-27: Loader data is written and read by emitted code

- **Given** loaders whose data are records and classes with constructor parameters, `init` and settable properties, nested records, arrays, `List<T>`, `IReadOnlyList<T>`, `ImmutableArray<T>`, `Dictionary<string, T>`, enums, nullable values, strings, numbers, `bool`, `char`, `Guid`, `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly`, `TimeSpan` and nulls
- **When** the project is built
- **Then** each loader's definition carries a `Write` and a `Read` emitted as direct `Utf8JsonWriter` and `JsonElement` calls (no reflection and no `JsonSerializer`), with camel-case names, and reading what was written gives equal data; a computed property (neither a constructor parameter nor settable) is not written.

*Precedent: the configuration binding source generator emits per-type code instead of reflection, as System.Text.Json source generation emits per-type metadata.*

### GENERATOR-28: The data contract hashes the pages data shapes

- **Given** a page with a layout loader and a page loader
- **When** the project is built
- **Then** its definition's `DataContract` is a hash of its layouts' and its own data shapes in order (member names and types, nested types, enum values): the same in another compilation of the same shapes, and another when a nested member is renamed or retyped or the layout's data changes; a page without loaders gets the hash of no data.

*Precedent: the server function contract hash (FUNCTIONS-02).*

## Shared state analyzer

### GENERATOR-30: Singleton view models are reported

- **Given** a type named as a page's or layout's `x:DataType`
- **When** the app registers it as a singleton (`AddSingleton`, `TryAddSingleton`, `AddKeyedSingleton` or `TryAddKeyedSingleton`, by a type argument or by `typeof`)
- **Then**
  - The analyzer reports warning `AIOROS012` at the call, naming the view model and its XAML file and saying that one instance would serve every user and request on a server, so it should be scoped or transient with shared data in a singleton service it takes
  - `AddScoped` and `AddTransient` of the same type, and singletons that are not page or layout view models, are not reported.

*Precedent: Microsoft's DI guidelines (learn.microsoft.com/dotnet/core/extensions/dependency-injection-guidelines: a singleton must be thread-safe and must not hold per-user state; captive dependencies).*

## Helper

### GENERATOR-32: Process wide messengers in view models are reported

Given a page's or layout's view model that reads `WeakReferenceMessenger.Default` or `StrongReferenceMessenger.Default` (CommunityToolkit.Mvvm) or Splat's `Locator.Current` or `AppLocator.Current`; the same members used outside view models are not reported.

*Precedent: the CommunityToolkit.Mvvm messenger documentation (learn.microsoft.com/dotnet/communitytoolkit/mvvm/messenger: inject an `IMessenger` instance, e.g. one per scope, instead of the static `Default`).*

## Board model

### GENERATOR-33: Polymorphic data is written and read as system text JSON does

- **Given** loader data holding an abstract record, an interface or a concrete class marked with System.Text.Json's `[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]` (or without it, so the property is `$type`) and `[JsonDerivedType(typeof(X), "x")]` or `[JsonDerivedType(typeof(Y), 7)]` for its concrete types, with members, lists and nulls of the base type
- **When** the project is built
- **Then**
  - The emitted code writes each value as System.Text.Json writes it: the discriminator property first, then the members of the value's runtime type; a value of a concrete base type without a discriminator; a value of an unlisted derived type as its nearest listed ancestor under `UnknownDerivedTypeHandling = FallBackToNearestAncestor`, or a `NotSupportedException` by default.
  - What System.Text.Json writes is read back as the type the discriminator names, in any property order, and what the code writes System.Text.Json reads; a discriminator that names no listed type, or a missing one on an abstract type, is a `JsonException`; the data contract describes every listed type.
  - A type listed without a discriminator is reported as `AIOROS011`.
  - The attributes are the BCL's, so the data's types reference no Aioros.

*Precedent: System.Text.Json polymorphic serialization (learn.microsoft.com/dotnet/standard/serialization/system-text-json/polymorphism).*

### GENERATOR-34: Generated code for nullable members compiles without warnings

- **Given** loader data with nullable reference members (a nullable record, list, dictionary, array and polymorphic member, and a list of nullable strings)
- **When** the project is built with nullable reference types enabled and warnings as errors
- **Then** the generated code compiles without any warning.

### GENERATOR-51: Types named in XAML and reached from them get typed accessors

- **Given** XAML files that name types in `x:DataType` (on the root, on a `DataTemplate` in an item template or in `DataTemplates`, also as `{x:Type}`) or in a `DataTemplate`'s `DataType`, those types' public instance properties and fields holding other app types, lists, arrays and nullable values, and a property typed as an interface or abstract class the app implements
- **When** the app is built
- **Then**
  - `AiorosAccessors.All` lists, for every concrete type reached from them (through public instance members, the element type of a list or array, and the app's implementations of an interface or abstract type), a typed getter for each public instance property and field, inherited ones included, and a setter with its value type for each property of a class with a public `set` (not `init`); each getter returns what the member holds and each setter assigns it, with no reflection, and the generated entry point hands the list to the host.
  - Framework types reached this way (a `List<T>`, a `string`, a `DateTime`) get their own members but are not followed further.

*Precedent: EF Core's compiled model (`dotnet ef dbcontext optimize` emits a typed getter and setter per property instead of building them at run time) and the configuration binding generator, which walks the type graph from each `Bind<T>`.*

### GENERATOR-52: Members a typed accessor cannot serve keep the runtime delegate

- **Given** a type the generated code cannot reach (a private nested type), and members that cannot be read or written the way a typed accessor would (static members, indexers, by-ref-like values such as `Span<T>`, write-only and `init` properties, a non-public getter or setter, members marked `[Obsolete]`, the elements of a value tuple (whose names exist only at compile time, as in a drop command's `(string Item, string Target, int Index)`), a name declared twice in the type's hierarchy, a setter on a struct)
- **When** the app is built
- **Then** no getter or setter is generated for them, so they keep the runtime delegate, and the generated code compiles without any warning with nullable reference types enabled and warnings as errors.

### GENERATOR-120: Commands that touch no Avalonia are listed

- **Given** pages whose `Command` bindings, from an `x:DataType` or a `DataTemplate`'s `DataType`, name commands that touch no Avalonia: a `[RelayCommand]` method, a method command, an `ICommand` property created with a lambda or a method group whose body sets the model's properties and calls the app's own methods (through an interface or an abstract member too, a service the model is given, judged by every implementation the app declares: Lumen's settings save through its profiles service; a record or primary constructor judged by its type's initializers), the base library or an assembly that does not reference Avalonia (an async `[RelayCommand]` that only asks the page's `INavigator` for another page, as a search does), and a command of a referenced type that carries `[AnyThread]` (`Aioros.Markup`) read through a property of the model
- **When** the page registry is generated
- **Then** each page's definition lists those binding paths, as written, in `AnywhereCommands`.

### GENERATOR-121: Commands that may touch Avalonia are not listed

- **Given** pages whose `Command` bindings name a command that creates an Avalonia object (`new SolidColorBrush`), posts to Avalonia's dispatcher (`Dispatcher.UIThread.Post`), calls into a referenced assembly that references Avalonia on a type without `[AnyThread]` (a library's static message box), calls an interface member one of whose implementations in the app touches Avalonia, or one with no implementation in the app (other than the interfaces Aioros implements, GENERATOR-410), awaits a task it does not start (a `TaskCompletionSource`'s task, or a task held in a field or property: a command that waits on the visitor's answer, which only the engine answers while it waits, "Posts that wait on the user".Cosmo's dialog fixtures, whose posts hung once the plan ran them), or is read through a property of such a type, and bindings the generator cannot follow (an `ElementName`, a `$parent[…]` or `RelativeSource` source, no data type in scope, a member that does not exist)
- **When** the page registry is generated
- **Then** none of those paths is listed in `AnywhereCommands`, and a page without any command lists none.

### GENERATOR-410: Commands calling interfaces Aioros implements are listed

- **Given** a page whose `Command` bindings name a method that calls a navigation interface the app registers with `AddNavigation<T>()` (Showcase's `IAppNavigator`, which Aioros implements on the page's `INavigator`, so the app holds no implementation), a method that awaits a `[ServerFunctions]` interface's member with no implementation in the app and then that navigation interface, and a method that calls an interface with no implementation that is not registered
- **When** the page registry is generated
- **Then** the page lists the first two in `AnywhereCommands` (`Find()`, `Save()`) and not the third: a registered navigation interface is the page's navigator, and a server function's implementation answers remote callers on the server's threads, so neither needs Avalonia's thread, while any other interface without an implementation in the app is still not proven (GENERATOR-121).

### GENERATOR-124: Page commands reached from templates are listed with their depth

- **Given** a page whose templates bind commands of the page's own model the way Avalonia writes it, `$parent[UserControl].((vm:BoardModel)DataContext).Clear` (the root element's type in brackets, the page's `x:DataType` in the cast), one inside one template and one inside two nested templates
- **When** the page registry is generated
- **Then** those whose commands touch no Avalonia (GENERATOR-120's rules) are listed in `AnywhereCommands` with the depth of the outer scope the plan reads them, `^1.Clear` and `^2.MoveCommand`; one whose command touches Avalonia, one naming another element in brackets (`$parent[StackPanel]`) and one casting to another type are not listed.

### GENERATOR-420: Commands of a referenced project's models are read from its sources

- **Given** pages whose `x:DataType` is a view model of a project the app references, an assembly that references Avalonia (an attached property of its own), whose C# sources and compiler arguments the build passes to the generator (`AdditionalFiles` marked `AiorosReferencedSource` and `AiorosReferencedProject`, PRODUCTION-40), with CommunityToolkit commands over `[ObservableProperty]` partial properties: a `[RelayCommand]` that sets them and raises `OnPropertyChanged`, an async one that awaits the project's service interface (judged by the project's implementation) and calls a static helper of the project, one with a command parameter, one with a `CanExecute` method, and one reached from a template through `$parent[UserControl]`
- **When** the page registry is generated
- **Then** the page lists those commands in `AnywhereCommands` as it lists the app's own (`SaveCommand`, `^1.OpenCommand`), so their posts are the plan's: the generator reads the project's code, bound in a compilation of its own with the compiler arguments the build passes for the project (GENERATOR-423), instead of judging the project's assembly as a whole because it references Avalonia.

*Precedent: `dotnet watch` maps a referenced project's files through the project graph (the "control from a referenced library" decision in the architecture); Visual Studio's design-time build reads a project's compiler arguments from `CoreCompile` with `SkipCompilerExecution` and `ProvideCommandLineArgs`, and Roslyn's `DocumentationCommentId` carries a symbol from one compilation to another.*

### GENERATOR-421: Commands of a referenced project that may touch Avalonia are not listed

- **Given** a referenced project's view model whose sources reach the generator, with a `[RelayCommand]` that creates an Avalonia object and one that calls the project's service whose implementation posts to Avalonia's dispatcher; the same project's harmless commands when its sources do not reach the generator (a package, or a build that leaves them out); and its harmless commands when its declarations do not bind in the generator's compilation of the project (a type the generator cannot find), with an error other than a member another generator writes (GENERATOR-424)
- **When** the page registry is generated
- **Then** none of those commands is listed in `AnywhereCommands`: a project whose code the generator cannot read as its compiler did is judged as a whole again (GENERATOR-121), so the engine runs its commands.

### GENERATOR-422: A command that sets a property runs the property's setter

- **Given** commands that set a property whose setter the app writes and creates an Avalonia object, an `[ObservableProperty]` partial property whose `OnTitleChanged` partial method creates one, an `[ObservableProperty]` field (`_title`, its property generated as `Title`) whose `OnTitleChanging` creates one, and an `[ObservableProperty]` partial property whose hooks only set the model's own state
- **When** the page registry is generated
- **Then** only the last command is listed: setting a property runs its setter, and the setter CommunityToolkit generates calls the `On<Name>Changing` and `On<Name>Changed` methods the app implements, which the generator reads as part of the command.

### GENERATOR-423: A referenced project's sources bind as its compiler bound them

- **Given** a referenced project whose compiler arguments define a symbol of its own (`NATIVE`), with a `[RelayCommand]` whose dispatcher post sits under `#if NATIVE` and one whose `SolidColorBrush` sits under `#if WEB`, which the project does not define; an app type `App.Window` in a namespace that encloses the project's, while the project's command creates `new Window()` under `using Avalonia.Controls`; and an app view model whose command creates `new Window()` under `using Avalonia.Controls` while the project's global usings alias `Window` to a type of its own
- **When** the page registry is generated
- **Then** only the `#if WEB` command is listed: the project's sources are parsed with its own preprocessor symbols and language version and bound with its own global usings, against the references its arguments name, in a compilation apart from the app's, so neither the app's names nor the project's global usings rebind the other's code.

*Precedent: Roslyn's `CSharpCommandLineParser`, which turns a project's `CoreCompile` arguments into its parse and compilation options.*

### GENERATOR-424: Code that does not bind is not followed

- **Given** commands of a referenced project's view model that run another generated command whose method creates an Avalonia object (`TintCommand.Execute(null)`), that set an `[ObservableProperty]` field's generated property through `this.` or through another model (`other.Caption`) whose `OnCaptionChanged` creates one, that call a member another generator writes, and whose `CanExecute` method creates one; an app view model's command that calls a member no code declares; a command that runs a harmless generated command (`SaveCommand.Execute(null)`); and an app view model's command that reads a route from the `Routes` class Aioros generates
- **When** the page registry is generated
- **Then** only the last two commands are listed: code that does not bind touches unless it is a member Aioros's own generators write (`Routes`, `AiorosSources`) or a member CommunityToolkit generates, which the generator follows from its declaration (a `<Name>Command` runs its `[RelayCommand]` method and its `CanExecute` member, an `[ObservableProperty]` field's property runs its setter's change methods), in the app's code as in a referenced project's.

### GENERATOR-425: A referenced project's access the app cannot see is followed or refused

- **Given** a referenced project that reaches Avalonia only through another assembly it references, which grants it `InternalsVisibleTo`, with a command that calls that assembly's internal dispatcher helper, a command that only sets the model's own state, and a command that calls the same assembly through an `extern alias`
- **When** the page registry is generated
- **Then** only the command that sets the model's own state is listed: an assembly that references Avalonia through another reference is judged as one that references it, so the project is read from its sources; its compilation keeps its assembly name, so the internal call binds and is judged by the assembly it calls; and code under an alias the generator does not apply does not bind, so it is not followed.

### GENERATOR-426: A model's change notification is part of the command

- **Given** a referenced project's base view model whose `OnPropertyChanged(PropertyChangedEventArgs)` override posts to Avalonia's dispatcher, with a derived model whose command sets an `[ObservableProperty]` partial property and one that calls `OnPropertyChanged` itself; a model whose command sets a property marked `[NotifyPropertyChangedRecipients]`; a model that subscribes to a collection's `CollectionChanged` with a handler that only counts (`Count++`); and a model of the same shape whose base overrides nothing
- **When** the page registry is generated
- **Then** only the commands of the counting model and of the last model are listed: raising a change runs the overrides of `OnPropertyChanged` and `OnPropertyChanging` in the model's chain and in the types derived from it, a call to a virtual member on the model itself runs its overrides, a change broadcast to recipients runs code the generator does not follow, and a change observed by the model's own handlers runs those handlers, judged as the command's own code (GENERATOR-428).

### GENERATOR-427: Reading a property CommunityToolkit generates reads its field

- **Given** an app view model with `[ObservableProperty]` fields whose properties the generator cannot see (CommunityToolkit writes them), one of them marked `[NotifyDataErrorInfo]` with a validation attribute of the app whose `IsValid` posts to Avalonia's dispatcher, one holding Avalonia's `Dispatcher`, and one whose property has the name of a type the app declares (`Status`), with a `[RelayCommand]` that reads them (`new Profile(Name.Trim() + Options.First(option => option == Status), this.Name.Length + Saved.Length)`) and sets an unmarked one, one that sets the `[NotifyDataErrorInfo]` property, one that calls `Ui.Post`, and one that calls a method no code the generator sees declares (`Saved.Missing()`)
- **When** the page registry is generated
- **Then** only the first command is listed: a read of a generated property runs its getter, which returns the field, so an expression that does not bind only because of such reads, a name the generator binds to a type included (the model's member hides the type where the property exists), is bound again with the fields in their place and the member it reaches (`string.Trim`, `Dispatcher.Post`, the record's constructor) is judged as bound code is; only an assignment, an increment, a deconstruction or a reference runs the setter (GENERATOR-422, GENERATOR-426, GENERATOR-429), and an expression that still does not bind is not followed (GENERATOR-424).

*Precedent: CommunityToolkit.Mvvm's generated getter for an `[ObservableProperty]` field (`get => _name;`); Roslyn's `SemanticModel.GetSpeculativeSymbolInfo`, which the IDE's refactorings use to bind an edited expression at its position without changing the compilation.*

### GENERATOR-428: A model's own change handlers are part of its commands

- **Given** referenced project view models, each with a `[RelayCommand]` that sets an `[ObservableProperty]` partial property, that subscribe in their constructors to their own `PropertyChanged` or to an item's: one with a lambda that posts to Avalonia's dispatcher, one with a method group whose method creates an Avalonia object, one with a local function that posts to the dispatcher, one with a handler held in a field, and two whose handlers, a method group and a local function, only raise the model's own changes (`OnPropertyChanged(nameof(Picked))`)
- **When** the page registry is generated
- **Then** only the commands of the last two models are listed: a handler subscribed to a change event (`PropertyChanged`, `PropertyChanging`, `CollectionChanged`, `ErrorsChanged`) in the model's chain runs on any change, so its body, a lambda's, a method's or a local function's, is judged as the command's own code, and a handler that cannot be resolved to one (a delegate held in a field) or that touches Avalonia sends the model's commands to the engine.

*Precedent: Roslyn's `IEventAssignmentOperation`, whose `HandlerValue` is the delegate creation of a lambda, a method group or a local function.*

### GENERATOR-429: A validated change runs its validation attributes

- **Given** a referenced project's `ObservableValidator` models whose commands set `[NotifyDataErrorInfo]` partial properties: one marked `[Required]` and `[Range(0, 100)]`, one with a custom `ValidationAttribute` of the project whose `IsValid` only compares, one with `[CustomValidation]` naming a static method of the project that only compares, one with a custom attribute whose `IsValid` posts to Avalonia's dispatcher, one with `[CustomValidation]` naming a method that creates an Avalonia object, one with `[CustomValidation]` naming a method no type declares, one whose model is marked `[NotifyDataErrorInfo]` as a whole and whose property carries the posting attribute, and a command that calls `ValidateAllProperties()` on a model whose unmarked property carries the posting attribute
- **When** the page registry is generated
- **Then** only the first three commands are listed: a validated set runs every `ValidationAttribute` on the property, so each is judged: an attribute of an assembly that references no Avalonia (`System.ComponentModel.DataAnnotations`) runs nothing of it, a custom attribute in the code runs its constructor, the setters of its named arguments and its overrides of `ValidationAttribute`'s members, which are followed as the command's own code, and `[CustomValidation]` runs the static methods it names, which must exist and are followed the same way; `ValidateAllProperties`, `ValidateProperty`, `TrySetProperty` and a validating `SetProperty` run the attributes of every property of the model.

*Precedent: CommunityToolkit.Mvvm's generated setter for a `[NotifyDataErrorInfo]` property (`ValidateProperty(value)`), and `System.ComponentModel.DataAnnotations.Validator.TryValidateProperty`, which runs each `ValidationAttribute.IsValid` of the property, `CustomValidationAttribute` calling its named static method.*

### GENERATOR-430: A command that invokes a delegate it does not create is not listed

- **Given** a referenced project's view model that implements `INotifyPropertyChanged` itself, with method commands that invoke a delegate property (`ShowDialog?.Invoke()`), call a delegate field (`_close()`), raise an event of their own other than a change event (`Closed?.Invoke(this, EventArgs.Empty)`), invoke a local copied from the delegate property (`var show = ShowDialog; show?.Invoke()`), call `DynamicInvoke` on it or invoke a local holding its `DynamicInvoke` method group, hand it to another assembly's method (`Task.Run(ShowDialog!)`, `Task.Run(ShowDialog!.Invoke)`) or to a private helper that invokes it, call a public helper of the project that invokes its delegate parameter, call a private helper with a lambda while the same helper is also handed as a method group to `List<Action>.ForEach`, and invoke a local lambda that is also written another way (an `out` argument, `out var` with a lambda assigned on one branch only, an assignment of the delegate property, a deconstruction); commands that invoke a local lambda that only sets the model's own property (`Action reset = () => Page = 0; reset();`), invoke a local holding a method group of the model whose method only sets its state (`reset.Invoke()`), pass such a lambda to a private helper that hands it on to another private helper that invokes it, create a `RelayCommand` from a method group with its optional `canExecute` left out, and raise the model's own `PropertyChanged` by hand; a second model whose own `PropertyChanged` handler, a lambda, invokes a local lambda of its constructor that posts to Avalonia's dispatcher; and an app view model whose commands call a public method of an app class that invokes its delegate parameter, one with a lambda that only computes (`_counter.Update(value => value + 1)`), and, with the same kind of lambda, a method that implements an interface and a virtual method, besides one given a delegate held in a field, while another class of the app declares a method of the same name (`Ledger.Update(int)`) that the model also calls
- **When** the page registry is generated
- **Then** only the five commands of the first model that create what they invoke are listed (`Applied()`, `Group()`, `Lambda()`, `Raised()`, `Relayed()`), none of the second model, and only `Bump()` of the app's: a delegate's `Invoke` belongs to the delegate type, not to the code it holds, so a delegate the command does not create (a property, a field, an event other than a change event, whose handlers GENERATOR-428 judges, a local given anything else) runs code registered elsewhere that the generator does not follow, and so does one handed to another assembly's method; a lambda, local function or method group the body creates and holds in a local is followed as the command's own code, wherever the local is invoked, and a method's delegate parameter is followed through every call of the method when all of them are in sight (a private method, or a method of the app itself, which no other assembly calls, that cannot be overridden or called through an interface, and is only ever invoked by its name) and each gives it such a delegate.

*Precedent: Roslyn's `MethodKind.DelegateInvoke`, which marks the `Invoke` the compiler emits for a delegate call (`handler()` as `handler.Invoke()`), and its `IDelegateCreationOperation`, whose target is the lambda or method group a delegate is created from.*

### GENERATOR-431: A command that hands off to a messenger or an interaction is not listed

- **Given** a referenced project's view model, an `ObservableRecipient` given an `IMessenger`, with method commands that send a message through `WeakReferenceMessenger.Default.Send(message, token)`, `StrongReferenceMessenger.Default.Send(message, token)`, the injected `IMessenger`'s `Send` member and its `Send(message)` extension method, that broadcast a change (`Broadcast(old, new, name)`), that call a ReactiveUI `Interaction<TInput, TOutput>`'s `Handle` (directly and through `IInteraction<TInput, TOutput>`) and `SendMessage` (through `MessageBus.Current` and on a `MessageBus`), and one that only registers a recipient whose handler, a lambda, sets the model's own property; and an app view model whose `[RelayCommand]` sends a message through a messenger held in an `[ObservableProperty]` field (`Channel.Send(new Note(Text))`, whose generated properties the generator cannot see), beside one that only creates that message
- **When** the page registry is generated
- **Then** only the registering command and the one that creates the message are listed (`Listen()`, `KeepCommand`): CommunityToolkit.Mvvm and ReactiveUI reference no Avalonia, yet sending a message, broadcasting a change or handling an interaction runs the handlers other code registers (a view's dialog, a recipient elsewhere in the app), which the generator does not follow, as it does not follow `[NotifyPropertyChangedRecipients]` (GENERATOR-426), also where it binds the call again with the generated property's field in its place (GENERATOR-427); registering runs nothing until a message arrives, and the handler it registers is judged as the command's own code.

*Precedent: CommunityToolkit.Mvvm's `IMessenger` (`Send` runs every registered recipient's handler synchronously on the sender's thread) and ReactiveUI's `Interaction<TInput, TOutput>.Handle`, which runs the handlers views register with `RegisterHandler`.*

### GENERATOR-688: A command that handles an interaction of ReactiveUI's binding package is not listed

- **Given** an app view model whose method commands call `Handle` on an `Interaction<TInput, TOutput>` of `ReactiveUI.Binding` (the package ReactiveUI 12 moved its interactions to), directly and through its `IInteraction<TInput, TOutput>`, beside one that only sets the model's own property
- **When** the page registry is generated
- **Then** only the last command is listed (`Rename()`): handling the interaction runs the handler a view registered (a page's code-behind in `WhenActivated`), which only the engine builds, so a post pressing the others is answered by the engine.

*Precedent: GENERATOR-431, which lists ReactiveUI's `Interaction<TInput, TOutput>.Handle` in its `ReactiveUI` namespace; ReactiveUI 12 declares the type in `ReactiveUI.Binding` (`ReactiveUI.Binding.Interaction`2`, whose `Handle` throws `UnhandledInteractionException` with no handler registered). Found in the lab's Chorus, whose "Clear the plan" awaits `ConfirmClear.Handle`, handled by its page's code-behind: once its pages kept their plans, the plan ran the command without the page's view and the post answered `500`.*

### GENERATOR-432: A command with a dynamic operation is not listed

- **Given** an app view model with method commands that call a method on a `dynamic` value (`((dynamic)Target).Show()`), invoke a `dynamic` value (`((dynamic)Target)()`), read a member of one, create an object with a `dynamic` argument, index one, and one that reads the same member through a cast to its type (`((Row)Target).Size`)
- **When** the page registry is generated
- **Then** only the last command is listed (`Typed()`): what a dynamic operation binds to is decided at run time, so the generator cannot follow it.

*Precedent: Roslyn's `IDynamicInvocationOperation`, `IDynamicMemberReferenceOperation`, `IDynamicObjectCreationOperation` and `IDynamicIndexerAccessOperation`, which carry no target symbol.*

### GENERATOR-433: Commands of a referenced project without Avalonia are judged by their code

- **Given** a referenced project whose assembly references no Avalonia (a view-model library with no UI dependency), its sources reaching the generator, whose view model has method commands that invoke a delegate property (`ShowDialog?.Invoke()`), send through `WeakReferenceMessenger.Default.Send`, call a ReactiveUI `Interaction<TInput, TOutput>`'s `Handle`, and call the project's `IDialogs.Confirm()` interface member, which the app implements by creating an Avalonia object; and commands that only set the model's own property (`Page++`) and that call the project's own service, whose method only computes (`Page = _pager.Next(Page)`)
- **When** the page registry is generated
- **Then** only the last two commands are listed (`Next()`, `Turn()`): a referenced project's code is read from its sources whether or not its assembly references Avalonia, so its delegate invokes, hand-offs (GENERATOR-430, GENERATOR-431) and interface calls are judged as they are in a project that references Avalonia, instead of the whole assembly being judged free because Avalonia is not among its references, though the delegate a view registers, the recipient of a message or the interface's implementation in the app may open an Avalonia dialog.

*Precedent: Android Lint's `checkDependencies`, which analyzes an app's library modules from their sources while a library it receives as an AAR or a JAR is seen only compiled; Roslyn's workspace, which binds a project reference from the project's own compilation and a package as metadata.*

### GENERATOR-434: A referenced assembly without Avalonia whose code cannot be read

- **Given** an app that references two assemblies without Avalonia, each with a view model whose commands invoke a delegate property (`ShowDialog?.Invoke()`) and only set the model's own property (`Page++`): a project whose sources reach the generator but whose declarations do not bind in the generator's compilation of it (a type the generator cannot find), and an assembly whose sources do not reach the generator (a package, an assembly referenced by its path, or a build that leaves the sources out)
- **When** the page registry is generated
- **Then** none of the project's commands is listed, since its code is not read as its compiler read it, while both of the other assembly's commands are listed: an assembly without Avalonia whose sources the build does not pass is judged as a whole, as a package is, and the generator does not read compiled code, so a delegate invoke or a hand-off inside it is not seen.

### GENERATOR-435: A command that publishes to an event aggregator, a mediator or an observer is not listed

- **Given** a referenced project's view model with method commands that push a value into a System.Reactive `Subject<T>`, a `BehaviorSubject<T>` and a `ReplaySubject<T>` (`OnNext`), end an `AsyncSubject<T>` (`OnCompleted`), fail a subject held as `ISubject<T>` (`OnError`), push into an `IObserver<T>` it is given, publish a Prism `PubSubEvent<T>` (`aggregator.GetEvent<Saved>().Publish(saved)`), send a request and publish a notification through MediatR's `IMediator`, `ISender`, `IPublisher` and a `Mediator` instance, send through MvvmLight's `Messenger.Default` and its `IMessenger`, broadcast from an MvvmLight `ViewModelBase`, and send through the legacy Microsoft.Toolkit.Mvvm `WeakReferenceMessenger`; and commands that only get the Prism event (`_saved = aggregator.GetEvent<Saved>()`), create a subject (`new Subject<int>()`), create a MediatR request, and call `OnNext` on an observer class of the project itself whose method only sets its state
- **When** the page registry is generated
- **Then** only the last four commands are listed (`Fetch()`, `Open()`, `Request()`, `Tally()`): these libraries reference no Avalonia, yet publishing runs the subscriptions, handlers and recipients other code registers (a view's `Subscribe`, a Prism subscription with `ThreadOption.UIThread`, a handler the container resolves), which the generator does not follow; a library member that overrides or implements a listed member (`Subject<T>.OnNext`, which implements `IObserver<T>.OnNext`, `Mediator.Send`, which implements `ISender.Send`) hands off as the member it implements, while a member of the code itself is followed as the command's own code whatever interface it implements, and getting an event, creating a subject or a request runs nothing registered elsewhere.

*Precedent: System.Reactive's `Subject<T>.OnNext`, which calls every subscribed observer synchronously; Prism's `PubSubEvent<T>.Publish`, which runs each subscription's action, on the UI thread for `ThreadOption.UIThread`; MediatR's `Mediator.Send` and `Publish`, which resolve and run the handlers registered in the container; MvvmLight's `Messenger.Send`, which runs every registered action; Roslyn's `ITypeSymbol.FindImplementationForInterfaceMember` and `IMethodSymbol.OverriddenMethod`.*

### GENERATOR-436: A command that completes, cancels or reports to a waiter registered elsewhere is not listed

- **Given** an app view model with method commands that complete a `TaskCompletionSource<bool>` field (`SetResult`, `TrySetResult`, `TrySetException`, `TrySetCanceled`) and a non-generic `TaskCompletionSource` (`SetResult`), cancel a `CancellationTokenSource` field (`Cancel`, `CancelAsync`, `CancelAfter`), report to an `IProgress<int>` it is given and to a `Progress<int>` field through `IProgress<int>`, write to a `Channel<int>`'s writer (`TryWrite`, `WriteAsync`) and complete it (`Complete`), and post and send to `SynchronizationContext.Current` a lambda that only sets the model's own property; and commands that create a `CancellationTokenSource` into its field, read whether its token is cancelled, read whether the completion source's task is done, and create a channel into its field
- **When** the page registry is generated
- **Then** only the last four commands are listed (`Arm()`, `Check()`, `Done()`, `Open()`): the framework references no Avalonia, yet completing a task runs the continuations the code awaiting it registered (a dialog's answer returned to the view that waits on it), cancelling runs the callbacks registered on the token and resumes the work it stops, `Progress<T>` runs its handler on the synchronization context it captured, the UI's when the view created it, a channel's readers resume when it is written or completed, and a synchronization context runs what it is given where the app installed it (Avalonia's dispatcher in the engine), so the generator does not follow them; creating a source or a channel and reading its state runs nothing registered elsewhere.

*Precedent: .NET's `TaskCompletionSource<TResult>.SetResult`, whose continuations run synchronously unless `TaskCreationOptions.RunContinuationsAsynchronously` is set; `CancellationTokenSource.Cancel`, which runs the registered callbacks synchronously; `Progress<T>`, which posts its handler to the `SynchronizationContext` current at its construction; `System.Threading.Channels`, whose `ChannelWriter<T>.TryWrite` completes a waiting reader's `WaitToReadAsync`.*

## Aioros navigation registration

### GENERATOR-35: Registered interfaces navigate through the navigator

- **Given** an interface the app declares and registers with `builder.AddNavigation<TInterface>` (or `services.AddNavigation<TInterface>(generated)`), whose methods each take the path as a `string`, optionally followed by a `CancellationToken`, and return `Task`, `ValueTask` or `void`
- **When** the app is built
- **Then** the generator emits a sealed implementation over `INavigator`, listed in `AiorosNavigators.All` with its interface, in which every method asks the navigator for that path with its token (`CancellationToken.None` without one), the methods of the interfaces it extends included; an interface registered twice gets one implementation and an interface never registered gets none.

*Precedent: Refit and our own server function clients implement an app-declared interface by generated code; ASP.NET Core's Request Delegate Generator finds the registration call at build time.*

## Program

### GENERATOR-36: Interfaces that cannot navigate are reported

- **Given** `AddNavigation<TInterface>` with a type that is not an interface, a generic interface, an interface the generated code cannot see, or an interface with a property or an event, a generic method, a method that does not take exactly a `string` path (optionally followed by a `CancellationToken`), or a method that returns anything but `Task`, `ValueTask` or `void` (a `Task<T>` included)
- **When** the app is built
- **Then**
  - Error `AIOROS016` is reported at the registration for each problem, naming the interface and the member and saying what a navigation method looks like, and no implementation is emitted for it.
  - There is no "back": `INavigator` has none, and on the web going back is the browser's own.

## Page head generator

### GENERATOR-37: Static titles and metadata are read from the XAML

- **Given** a page and a layout whose root elements set `a:Page.Title`, `a:Page.TitleTemplate`, `a:Page.AbsoluteTitle`, `a:Page.Description`, `a:Page.Canonical`, `a:Page.Image`, `a:Page.Type` or `a:Page.Indexable`
- **When** the app is built
- **Then** each definition carries them as its `Head`, read from the XAML text whether or not the file has a view model (the metadata typed `website` and indexable unless it says otherwise, and none when no metadata attribute is set); and a page or layout that sets none of them has no `Head`.

### GENERATOR-401: Static members in the head are read per request

- **Given** a page whose root sets `a:Page.Title="{x:Static r:Strings.Summary}"` and `a:Page.Description="{x:Static r:Strings.About}"`, with `r` mapped to the namespace of a class whose static members return text by `CultureInfo.CurrentUICulture`
- **When** the app is built and the definition's `Head` is read under two cultures
- **Then** no diagnostic is reported and each read carries the members' values under the culture of that read (as `.resx` strings translate), so a page without a loader has a translated title; a literal head stays the same value.

*Precedent: Avalonia's `{x:Static}` compiles to the member access; Next.js `generateMetadata` runs per request, so its title follows the request's locale.*

### GENERATOR-402: Other markup extensions in the head are reported

- **Given** a page whose root sets `a:Page.Title="{Binding Title}"`, or a `{x:Static}` whose prefix maps no `using:` or `clr-namespace:` namespace
- **When** the app is built
- **Then** warning `AIOROS034` is reported at the file naming the attribute and saying that a head attribute takes text or `{x:Static}`, and that a title that depends on data comes from the loader (`LoaderResult.With`); the attribute is left out of the head instead of being written as its text.

## Twice

### GENERATOR-39: View models with commands that take their loader's data need no Receive

*Precedent: a desktop Avalonia app keeps its one view model; both targets now carry a page's kept state onto the models created again after a command (the web across a post, `KeptStates.Carry`; the desktop across its revalidation, DESKTOP-158), as Livewire keeps a component's properties across its actions, so `AIOROS017`, which asked such a view model for an Aioros-only `Receive(TData)`, is retired. Found in the lab's Shelf and Parcel, whose plain view models were warned while their commands worked.*

- **Given** a page's and a layout's view models that take their loader's data in their constructors, expose a command (a public `ICommand` property) and state the command can change (a public property with a public setter), and have no `Receive`, beside ones with `Receive`, without commands or without loader data
- **When** the app is built
- **Then** no diagnostic is reported, and the state each command can change is among its page's kept members (`PageDefinition.Kept`: the page's `Note`, the layout's `Filter`), which the targets carry across the command.

## Recent loader

### GENERATOR-40: A view by its class brings its loader and view model

- **Given** a `UserControl` in `Views/Recent.axaml` with `x:Class` and `x:DataType`, a class implementing `ILoader<TData>` in `Views/Recent.Loader.cs` beside it, and a page that places `<v:Recent />` with `v` mapped to the class's namespace (`using:` or `clr-namespace:`)
- **When** the app is built
- **Then** no diagnostic is reported, the page's definition lists one view instance keyed by its host file and XAML position (`Pages/home/Page.axaml:0.1`, the element indexes from the root), in the page's segment (the number of layouts), whose view has the source `Views/Recent.axaml`, the class as its type, a loader that runs the class and a factory that passes the loader's data to the view model's constructor and the rest from DI, as a page's (GENERATOR-14).

### GENERATOR-41: Views are listed in document order with their segments and nesting

- **Given** a layout that places a view, a page that embeds another page with `<a:View Source="/Pages/inbox/Page.axaml" />` and a view whose own XAML places another view
- **When** the app is built
- **Then** the page's instances are listed in document order, outermost segment first, each with its segment, the nested one with its parent's index and a key that extends its parent's, the embedded page as a view of its own source while its route stays registered, and a view without a loader inside a list's item template is not an instance (its list supplies its model, GENERATOR-46).

### GENERATOR-42: A view without a loader gets its view model from dependency injection

- **Given** a view with no loader whose view model takes services
- **When** the app is built
- **Then** its view has no loader and its factory returns the view model registered in the provider, or builds it with its constructor's arguments from the provider, as a page's without a loader (GENERATOR-02).

### GENERATOR-43: Unresolvable views are build errors

- **Given** an `a:View` whose `Source` names no `.axaml` file of the project, or views that place each other in a cycle
- **When** the app is built
- **Then** the build reports error `AIOROS018` at the host file naming the missing source or the cycle, and no instance is listed for it.

### GENERATOR-44: Views carry their access and their data shapes in the pages contract

- **Given** a view's loader with `[Authorize(Roles = "admin")]`
- **When** the app is built
- **Then** the view carries that rule as its access and the page's own access is unchanged (a view the visitor may not see renders nothing, SSR-69); given a page with views whose loaders return data, its data contract changes when a view's data shape changes, and a page without views keeps the contract it had.

## Single view loader

### GENERATOR-46: A view in a lists item template repeats with its key and batch loader

- **Given** a page whose `ItemsControl` binds `ItemsSource="{Binding Cards}"` and whose `ItemTemplate`'s `DataTemplate` (`x:DataType` the item) places a view with a batch loader (`IBatchLoader<string, CardData>`) and `a:View.ItemKey="Id"` (a member path of the item)
- **When** the app is built
- **Then** the page lists one instance for it, keyed by the host file and the view element's XAML position as any instance, marked repeated with its list (the list's ordinal among the host's lists with an item template, a getter of the host model's `Cards`, a getter of the item's `Id` and a parser of a key from its text), and its view's loader loads many; without `a:View.ItemKey`, the instance has no key getter and the batch loader takes the items themselves; an item view without a loader is not an instance and the build reports nothing, since the parent supplies its model (the bound item).

*Precedent: React's `key` and LiveView's ids per stream item name each instance; Phoenix LiveComponent `update_many/1` and DataLoader batch the loads.*

### GENERATOR-47: A view with a loader for one instance in a list is a warning

- **Given** a view with a per-instance loader (`ILoader<T>`) placed in a list's item template
- **When** the app is built
- **Then** the build reports warning `AIOROS020` at the host file naming the view and the list, saying that its loader runs once per item (N+1 loads) and naming the two alternatives: let the parent supply the item (remove the loader; the bound item is the view's model) or load every item at once with `IBatchLoader<TKey, TData>`; the instance is still listed and its loader runs per item.

### GENERATOR-48: Views that cannot repeat are build errors

- **Given** a view with a batch loader placed outside any list's item template, a list whose `ItemsSource` is not a binding path of the host's view model, an `a:View.ItemKey` path the item type does not have, a batch loader whose key type is not the key's type (or, without `a:View.ItemKey`, the item type), or a view with a loader placed in a list nested inside another list's template
- **When** the app is built
- **Then** the build reports error `AIOROS021` at the host file with the reason, and no instance is listed for it.

### GENERATOR-49: Views chosen at run time are noted

- **Given** a view with a loader placed inside a template the generator cannot follow (a `DataTemplate` in `Resources` or `DataTemplates`, a `ContentTemplate`) and a project class implementing Avalonia's `IDataTemplate` (a `ViewLocator`)
- **When** the app is built
- **Then** the build reports info `AIOROS022` for each, naming the view and the template, or the locator, and saying that what they create is chosen at run time, so it is not composed with the page and its loader does not run with the page's; a view without a loader there (it takes the data it is given), and a view placed directly or in a list's item template, get no such note.

## Board

### GENERATOR-56: Converters are generated by their plans file reference

- **Given** an app that references Avalonia, with converters as public static members of its own types, converter classes with a public parameterless constructor and no settable property (one also a multi-value converter), and one class with a settable property
- **When** it is built
- **Then**
  - `AiorosConverters.Code` lists Avalonia's `BoolConverters`, `ObjectConverters` and `StringConverters` members and the app's by the reference the plans file names them with (`static:Namespace.Type:Member`, `type:Namespace.Type`), each with a typed `Convert` and `ConvertMany` that turn Avalonia's `UnsetValue`, `DoNothing` and binding notifications into no value, and a factory for a `MultiBinding`'s `StringFormat`; the class with a settable property is not listed; a plan's converter and multi-binding slots read from the plans file run through them without `Type.GetType` or `Activator`.
  - Without Avalonia nothing is emitted.

### GENERATOR-101: Static lists are generated by their plans file reference

- **Given** an app type with public static members that hold lists (an array of its own objects, a `List<string>`) beside a string and a number
- **When** the app is built
- **Then** the generated code lists each list by the reference a plans file names it with (`static:Namespace.Type:Member`) and the runtime's resolver reads it through a `static` slot from that code, without reflection; the string and the number are not listed, and a reference with no generated entry is read through the fallback.

*Precedent: GENERATOR-56, the converters named by `x:Static` and generated by the same reference.*

## Order

### GENERATOR-57: Types named in XAML are found by name without loading them

- **Given** XAML that names types in `x:DataType` and a `DataTemplate`'s `DataType`
- **When** the app is built
- **Then** `AiorosTypes.All` names each by its full name with a function that returns it, so a typed template's cases read from the plans file and a converter's target type are found without `Type.GetType`, and no type is loaded until it is asked for.

## Note

### GENERATOR-58: Command shapes are generated and awaited

- **Given** view models reached from the XAML with commands of several shapes (CommunityToolkit's `[RelayCommand]` on an async and a sync method, a property typed as a class with an awaitable `ExecuteAsync(object?)` returning `Task`, `ValueTask` or `ValueTask<T>`, one implementing it explicitly through an interface, one whose `Execute(TParam)` returns an `IObservable<T>`, and a plain `ICommand`)
- **When** the app is built
- **Then** `AiorosCommands.All` holds a runner per command type that awaits the command as `AwaitedCommands` does (the awaitable shape first, then the observable one, then plain `Execute`), matched by the exact type or, for an interface or base type, by being one; a post runs the command through it without expression trees.

*Precedent: the configuration binding generator replaces the reflection binder for the types it sees.*

### GENERATOR-59: Avalonia types are given as functions

- **Given** an app whose application class, view classes and a settable member's value type are Avalonia types
- **When** its generated entry point and registries are created
- **Then** none of those types is loaded: `AiorosApp.ApplicationType`, `ViewDefinition.Type` and `MemberAccessor.ValueType` are functions that return the type when it is asked for, and the accessors of an Avalonia type reached from the XAML (a `Point` a polyline draws) are listed apart in `AiorosAccessors.Deferred` by its full name and created the first time a plan reads a member of one.

## Badge

### GENERATOR-60: Validated view models keep their properties for the trimmer

- **Given** view models reached from the XAML, one of them validating through `INotifyDataErrorInfo` (CommunityToolkit's `ObservableValidator` reads its properties' validation attributes by reflection)
- **When** the app is built
- **Then** the generated accessors keep that type's public properties for the trimmer (`[DynamicDependency(PublicProperties)]` on `AiorosAccessors.All`), and only that type's, so its validation still finds its properties in a Native AOT publish.

*Precedent: the trimmer's `DynamicDependency`, which ASP.NET Core's generators emit for what they reach by reflection.*

## Old loader

### GENERATOR-61: Typed loader parameters are bound by name

- **Given** `Pages/shop/[id]/Page.Loader.cs` declaring a class (public or internal, sealed or static) that implements no loader interface and has one public method `LoadAsync` (or `Load`) taking `int id`, `string? q`, `int page = 1`, an enum `Sort sort = Sort.Top`, `Guid? owner`, a `ClaimsPrincipal`, the `PageRequest` and a `CancellationToken`, and returning `ValueTask<LoaderResult<TData>>`, `Task<TData>`, `TData` or `LoaderOutcome` (a loader without data)
- **When** the app is built and its definition runs for `/shop/7?q=red&page=3&sort=NEW&owner=…`
- **Then** the method gets 7, `red`, 3, `Sort.New`, the owner's `Guid`, the request's user, the request and the token, and without query values `null`, 1, `Sort.Top` and `null`: each parameter is bound by its name, from the route value of that name when the folder of the loader's file declares one and from the query otherwise, converted with the invariant culture (`string`, an enum by name ignoring case, any `IParsable<T>` such as numbers, `Guid` and dates, and their nullable forms); the loader's data type is the method's result, which its view model takes as with `ILoader<TData>`, and the generated code calls the method directly (an instance from the provider or its constructor, or the static method), with no reflection.

*Precedent: ASP.NET Core Minimal APIs bind a handler's parameters by name, route values first and the query otherwise, with the Request Delegate Generator emitting that code at build time.*

### GENERATOR-62: Unconvertible values answer not found or their default

- **Given** the loader of GENERATOR-61
- **When** its route value does not convert to the parameter's type (`/shop/abc` for `int id`, or a number out of range)
- **Then** the definition answers not found (`LoaderOutcome.NotFound`) without calling the method
- **When** a query value does not convert (`page=abc`, `page=`, `sort=nope`, `sort=3`, `owner=x`; a string takes any value, the empty one included)
- **Then** the parameter gets its default, or `null`, as when the value is absent.

*Precedent: SvelteKit's param matchers and Next.js `notFound` answer 404 for a path that names no page (Minimal APIs answer 400, an API's answer).*

### GENERATOR-63: Loader parameters that cannot be bound are build errors

- **Given** a loader method whose parameter is neither nullable nor has a default and names no route value of its file's folder (`int id` in `Pages/shop/Page.Loader.cs`), a parameter whose type cannot be converted from text (an object, a list, a `ref` parameter), a class with two public `Load` or `LoadAsync` methods, a generic one, or one returning no result (`Task`, `ValueTask` or `void`)
- **When** the app is built
- **Then** the build reports error `AIOROS025` at the parameter or the method, naming the loader and the reason (for the first, that query values are optional and the parameter needs `?` or a default), and no loader is emitted for it.

### GENERATOR-64: Loader results with a title are one call

- **Given** data, a title and metadata
- **When** a loader returns `LoaderResult.With(data, title, metadata)` (or `LoaderResult.With(data, title)`)
- **Then** the result carries the data, the title and the metadata, is neither a not found nor a redirect, and its type is `LoaderResult<TData>`, so a conditional with `LoaderResult.NotFound` needs no type argument.

## Secret

### GENERATOR-66: App types in a framework named namespace are walked

- **Given** view models declared in the app's own sources in a namespace that begins with a framework's name (`ReactiveUI.Samples.Suspension.ViewModels`, as ReactiveUI's own samples are written, or `Avalonia.Demo`), named in `x:DataType`
- **When** the app is built
- **Then** they are walked and get typed getters and setters like any other app type: whether a type is the app's is decided by where it is declared (the app's sources), not by its namespace, which only marks types from referenced assemblies as a framework's.

## Session

### GENERATOR-67: Referenced framework types the paths reach get typed accessors

- **Given** an app type whose property holds a type from a referenced assembly in a framework's namespace (ReactiveUI's `RoutingState`, outside `System`, the collections and `Avalonia`), XAML that reaches it through a property path (`{Binding Router.NavigateBack}`, also as `Path=` and on a `<Binding Path="...">` element) or names it in `x:DataType`, and another such type held by a property no path reads
- **When** the app is built
- **Then** `AiorosAccessors.All` holds a typed getter for each public instance property and field of the reached type (and a setter for each settable one), which returns what the member holds, while the type no path reads gets none and the reached type's own members are not followed further; the generated code names those members, so the trimmer keeps them in a Native AOT publish.

*Precedent: the configuration binding generator emits binding code for the referenced types its `Bind<T>` calls reach, from their metadata symbols.*

## Rx model

### GENERATOR-69: Methods bound as commands get method command accessors

- **Given** a view model with a method bound as a command in the XAML (`Command="{Binding SayHello}"`, Avalonia's binding to a method), its `CanSayHello(object)` guard, an asynchronous `ArchiveAsync(int)` and an overloaded `Twice` also bound
- **When** the app is generated
- **Then** its accessors include `SayHello` and `ArchiveAsync` (not the overloaded method, which Avalonia cannot bind either), each reading a `MethodCommand` that calls the method without reflection, awaited when it returns a task and with the parameter converted to its type (`"30"` to `30`), and whose `CanExecute` asks `CanSayHello`.

## View locator

### GENERATOR-80: A view with its own data context is no instance

- **Given** a page that places one view with a `DataContext` of its own (`<v:PlainItem DataContext="{Binding Cards[0]}" />`, as Ursa's layout places `PageMetadataView`) and another view without one
- **When** the app is built
- **Then** only the second is a view instance of the page (its key, its source); the first is no instance, gets no view model of its own and keeps the `DataContext` its binding gives it, as Avalonia does, and nothing is reported.

## Prefixed

### GENERATOR-111: Template selectors are rebuilt and run by generated code

- **Given** an app that references Avalonia, with a template selector class (`IDataTemplate`, a public parameterless constructor, a `Dictionary<string, IDataTemplate>` of templates, an enum-keyed one and an `IDataTemplate` property) and one with a constructor parameter
- **When** it is built
- **Then** `AiorosSelectors.All` lists the first by its full name with code that rebuilds it from a plans file's entries (member and key) with a stand-in template per entry and returns, for an item, the index of the entry its own `Build` picks, -1 when its `Match` refuses the item or `Build` uses none, without reflection and without starting Avalonia; the second is not listed, an entry naming an unknown member gives no chooser, and the runtime's resolver finds the chooser by the selector's name.

*Precedent: GENERATOR-56, converters rebuilt from their plans file reference by generated code.*

## Badge writer

### GENERATOR-112: Declared slot writers of the app and its libraries are registered by name

- **Given** an app that references a library assembly declaring two slot writers (`[assembly: SlotWriter<T>]` on types implementing `ISlotWriter`) and declares one itself
- **When** it is built
- **Then** the generated app hands the runtime one `SlotWriterEntry` per writer, named by the writer type's full name and creating it through the type's static `Create`, with no reflection.

### GENERATOR-113: Declared slot renderers are registered beside writers

- **Given** an app that references a library declaring a slot renderer (`[assembly: SlotRenderer<T>]` on a type implementing `ISlotRenderer`) beside a slot writer
- **When** it is built
- **Then** the generated app hands the runtime an entry for each, named by its type's full name: the renderer's created through its static `Create`, the writer's through its static `Create` adapted to a renderer that writes the value alone, with no reflection.

### GENERATOR-114: Renderer entries carry their decoders

- **Given** a library declaring a slot renderer that implements `ISlotRenderer.Decode` and one that does not, beside a slot writer
- **When** the app's generated registry is read
- **Then** each renderer's entry carries its decoder: the first decodes a composite post into its members' values, the second refuses every post (the interface's default), and the writer's entry has none.

*Precedent: C#'s static virtual interface members called through a constrained type parameter, which the generated entry uses instead of reflection.*

## Brand

### GENERATOR-115: Declared icon sets of the app and its libraries are registered

- **Given** a library that declares an icon set with `[assembly: IconSet<T>]` (`T` an `IIconSet` whose static `Icons` gives each kind's SVG markup) and an app that declares another
- **When** the app is compiled
- **Then** the generated `AiorosIcons.All` holds the icons of both, ordered by set name, and the app's `AiorosApp` carries them as `Icons` for the host to register at start, without reflection.

## Glyphs

### GENERATOR-116: Libraries without the runtime declare icon sets

- **Given** a control library compiled against the .NET framework and `Aioros.Abstractions` alone that declares `[assembly: IconSet<Lucide>]` with `Aioros.Icons.IIconSet`, and one compiled against the framework alone (as Aioros.Cosmo references only Avalonia) that declares its own internal `Aioros.Icons.IconSetAttribute<T>` and a public class with a static `Icons`
- **When** an app referencing both is generated
- **Then** `AiorosIcons.All` holds both libraries' icons, so the host registers them as it does any icon set: the attribute is matched by its full name, as the compiler matches polyfilled attributes, and `IIconSet` and `IconSetAttribute<T>` live in the abstractions (namespace `Aioros.Icons`), which reference nothing.

## Greeter

### GENERATOR-117: Framework types reached through an index get typed accessors

- **Given** an app type whose property holds a list of a type from a referenced framework (`IReadOnlyList<ReactiveUI.Frame>`) and XAML that reaches that type only through an integer index (`{Binding Router.Stack[1].Label}`, also as `Path=`)
- **When** the app is built
- **Then** the binding path is kept with its index and `AiorosAccessors.All` holds typed getters for the framework type's members.

## Picture loader

### GENERATOR-119: Pages whose models create Avalonia objects are marked

- **Given** pages whose page model, layout model, view model or loader creates an Avalonia object while it is constructed (a static or instance field or property initializer, a constructor or a static constructor, or a method or constructor of the app's own that one of them calls): a `Geometry` from `Geometry.Parse`, a `new SolidColorBrush`, an image (`Avalonia.Media.Imaging`), an asset (`Avalonia.Platform`) or a dispatcher or timer (`Avalonia.Threading`)
- **When** the page registry is generated
- **Then** their definitions carry `ModelsUseAvalonia = true`; a page whose models use only Avalonia's values (`Color.Parse`, `Thickness`, `KeyGesture.Parse`), create a converter whose lambda would build an image only when it converts, or use no Avalonia at all, does not.

### GENERATOR-685: Pages whose models' change hooks or setters create Avalonia objects are marked

*Precedent: GENERATOR-119 marks what a model's construction creates; a change hook and a setter run whenever a post sets their member (a field, a command, a restored state), as WPF's and Avalonia's property changes run on the thread that sets them, so what they create belongs to the thread that runs the post. Found in the lab's Strata, whose constructor sets the selected interval, whose `OnSelectedIntervalChanged` builds the contours as `StreamGeometry`: the page was not marked, its posts' models were created on the request's thread, and a post the engine ran answered 500 ("Path.Data holds a StreamGeometry created on another thread").*

- **Given** pages whose models: set, in their constructor, a property whose `OnLevelChanged` builds a geometry through a helper of the app; have an `OnTintChanged` that creates a brush, which the constructor never runs; have a hand-written setter that creates a brush; and have an `OnCountChanged` that only sets a number
- **When** the page registry is generated
- **Then** the first three pages carry `ModelsUseAvalonia = true` and the last does not.

## Item loader

### GENERATOR-123: Caches that could depend on the user are fixed

- **Given** the error `AIOROS024`
- **When** its code fix is applied
- **Then** on a server function's `[Cached(30, Shared = true)]` it drops `Shared` and keeps the lifetime (`[Cached(30)]`), so the results are kept per signed-in user; on a loader whose data depends on the user, it removes `[Cached]` (its attribute list too when it held nothing else); the rest of the file is kept as it was, and the error is gone.

## Aioros accessors

### GENERATOR-400: A project that only references an app generates none of its registries

- **Given** a project that references an assembly holding an Aioros app's generated `Aioros.Generated.AiorosPages` and has no page of its own (a test project that references the app, as ASP.NET Core's `WebApplicationFactory` tests do)
- **When** it is built
- **Then** the generators add none of the app's registries (`AiorosApplication`, `AiorosPages`, `AiorosFunctions`, `AiorosNavigators`, `AiorosAccessors`), so its code uses the app's own public `AiorosFunctions` and `AiorosNavigators` without `CS0436`
- **When** a project that references an app and has its own `Pages`, or a project that references no app
- **Then** they are generated as before.

### GENERATOR-411: The application's requested theme is handed to the host

- **Given** an app whose `App.axaml` is an `Application` with `RequestedThemeVariant="Dark"`
- **When** it is built
- **Then** the generated entry point hands the host the app with `RequestedTheme` `dark` (`light` for `Light`), so the web can start in the theme the desktop starts in
- **Given** an `Application` whose `RequestedThemeVariant` is `Default`, a binding or absent, or an app with no `App.axaml`
- **Then** `RequestedTheme` is null, and the web keeps its own default.

*Precedent: Avalonia's `Application.RequestedThemeVariant`, the app-wide default theme the desktop applies; read from the XAML at build time, as the registry already finds the application type, since the engine's `Application` starts after the first request's theme is decided (issue #122).*

## Carried page state

*Precedent: Laravel Livewire dehydrates a component's public properties into a snapshot on every request, checksums it, and hydrates them into a new instance on the next one without running its `updated` hooks, still treating the snapshot as untrusted input; ASP.NET Web Forms' view state carried every control's state in a hidden field signed with a mandatory MAC ("Farewell, EnableViewStateMac"); Phoenix LiveView keeps a socket's assigns on the server instead, which Aioros measured and set aside (per-visitor sessions). Compiled bindings resolve `x:DataType` paths at build time; CommunityToolkit.Mvvm's partial properties store their value in `field` (`<Name>k__BackingField`) and its field form in the field itself, which `[UnsafeAccessor]` reads and writes without reflection.*

### GENERATOR-460: A page's view model's state is carried without a:Web.Keep

*Found in the lab's Relay, Tally, Kinship, Docket, Wavelength, Lexicon and Hearth, which lost on the web an `int`, a `string`, a list and state set in a helper or read only through computed properties, with no `a:Web.Keep` and no warning.*

- **Given** a page whose XAML has no `a:Web.Keep` and whose model, in the app's sources, has a public settable `int`, a `string` set by a helper method its command calls, a CommunityToolkit `[ObservableProperty]` partial property of a `List<int>`, an `[ObservableProperty]` field, an auto-property with a private setter a command steps, a private field a handler created in its constructor assigns, a get-only list a command adds to, and, not state, a computed property, a get-only value the constructor sets, an `init` property, a read-only service field, a command and a private field only the constructor assigns; and the same page under a layout whose model has a public settable `bool`
- **When** the page registry is generated
- **Then** the page's definition lists, with the layout's slot first, the layout's `bool` and each of the model's state members by its name (the property's, the generated property's, the field's own for a plain field), and none of the others; each member's reader and writer round-trip its value through invariant text on models created anew.

### GENERATOR-461: Carried state is written through its storage, without its setter or change hooks

*Precedent: Livewire's hydration sets properties without calling `updated` hooks; Avalonia's and the desktop's view model is never set again between clicks; found in the lab's Lexicon, whose `OnDeckIndexChanged` resets the card index and the grades.*

- **Given** a model with an `[ObservableProperty]` partial property whose generated setter (written as CommunityToolkit.Mvvm 8.4 writes it, storing in `field`) calls an `On…Changed` hook that resets another member and counts its calls, an `[ObservableProperty]` field with the same hook, a property whose hand-written setter stores in a field and counts its calls, and a property with a setter whose storage the build cannot name
- **When** each member's writer restores a value read from another instance
- **Then** the first three take their values with no hook or setter call counted and the member the hook resets keeps its restored value; the last is written through its setter.

### GENERATOR-462: Records, classes, collections and dictionaries of carried values are carried

*Precedent: Blazor's `[PersistentState]` serializes a component's records and lists of them; Livewire carries arrays and wireable objects; found in the lab's Catalog, whose basket `ImmutableList<CartLine>` could not be kept.*

- **Given** a model with members of every supported type: `string`, the integer and floating-point types, `char`, `decimal`, `bool`, an enum and a `[Flags]` enum, `DateOnly`, `DateTime`, `DateTimeOffset`, `TimeOnly`, `TimeSpan`, `Guid`, their nullables, a positional record holding a nested record and a list, a record struct, a class with a public parameterless constructor and settable members, a mutable struct, and arrays, `List<T>`, `HashSet<T>`, `ObservableCollection<T>`, `ImmutableArray<T>`, `ImmutableList<T>`, `IReadOnlyList<T>`, `Dictionary<TKey, TValue>` and `ImmutableDictionary<TKey, TValue>` of those
- **When** the page registry is generated and each member's text is written and read back into a model created anew
- **Then** nothing is reported and every value round-trips, a null and an empty collection included, and the writer refuses a text that does not parse, a record of the wrong length, an enum value that is not defined or written as a number, a dictionary with a key twice and a collection longer than 1,024 items.

### GENERATOR-463: The view models a page's model creates for itself are carried by path

- **Given** a model with a get-only `Board { get; } = new()` whose own state is a settable `int` and a `string` its command sets, a nested `Board.Clock` it creates in its constructor, and a get-only `Shared` assigned from a constructor parameter whose type has state
- **When** the page registry is generated
- **Then** the definition lists `Board.Score`, `Board.Note` and `Board.Clock.Ticks`, whose writers restore into the instances the model created, and nothing under `Shared`, which the build cannot tell the model owns; listing `Shared.Count` in `a:Web.Keep` carries it.

### GENERATOR-464: A list of view models keeps its instances, and a selection refers to its item

*Precedent: Livewire and Blazor key a list's items (`wire:key`, `@key`) so a rerender keeps each item's state; `a:Web.ItemKey` already identifies a list's items for posts; Avalonia's `SelectedItem` is one of the list's instances.*

- **Given** a model with a get-only `ObservableCollection<Tab>` of view models with state shown by a list with `a:Web.ItemKey="Path"`, a get-only list of view models with no key, a settable `Tab? Current` bound to the first list's `SelectedItem`, a settable `Sort Order` bound to the `SelectedItem` of a combo box whose items are a static list (`ItemsSource="{x:Static vm:Sort.All}"`), and a settable `Brush? Tool` bound to the `SelectedItem` of a list of records the web cannot carry as values (each holds a `Stream`)
- **When** a model's text is written after a command reorders the tabs, closes one, opens a new one and selects it, and is read back into a model created anew whose constructor opened the first tabs
- **Then** each keyed tab is restored into the instance with its key, in the written order, the closed one is gone and the new one is created; the unkeyed list is restored by place; `Current` refers to the restored instance of the selected tab, not a copy, `Order` to the same instance of the static list, and `Tool` to the record the new model holds with its key, with no diagnostic (the lab's Patchwork, whose tools hold geometries).

### GENERATOR-686: A member that holds an item of a list inside a list's items refers to that item

*Precedent: GENERATOR-464 keeps a selection the item of its list; on the desktop `Current = Rows[r].Cells[c]` is that cell, never a copy, and a model created anew holds its own first cell there. Found in the lab's Gridlock, whose current cell, a view model of its rows' cells, was restored as a value into the cell the new model's constructor had made current (B2), so every post wrote the last current cell's value into B2 and saved it.*

- **Given** a model whose constructor builds a get-only `IReadOnlyList<Row>` of rows, each holding a get-only `Cell[]` of view models with a `Raw` state, and makes the first cell current through a settable `Cell? Current` no list's `SelectedItem` binds, and a model with two such lists of rows
- **When** the page registry is generated, and the first model's text is written after a command makes the third cell of the second row current and changes its `Raw`, and is read back into a model created anew; then a text whose reference names no cell of the model
- **Then** the first model carries `Rows` and `Current` with no diagnostic; the restored `Current` is the new model's third cell of the second row, holding the changed `Raw`, and the new model's first cell keeps its own `Raw`; the reference naming no cell is refused; the second model's current cell, which the build cannot tell which list holds, is carried as before.

### GENERATOR-465: State the web cannot carry is AIOROS044 at its declaration

- **Given** a model whose command sets a settable property of a class with no parameterless constructor and no state, a list of records holding a delegate that its command creates, an interface-typed member that is no list's item and whose only implementation cannot be carried, a tuple, and a private field of an app type; machinery it also holds after construction (a `CancellationTokenSource` a command replaces, an `Action` it sets, a command); a list of those records only its loader's `Receive(data)` assigns, and another its `Receive(data)` fills through a method its command calls too (the lab's Forge); the same model shown by a page that names one of them in `a:Web.Forget`; and a model compiled in another assembly with a settable tuple a list's `SelectedItem` binds
- **When** the page registry is generated
- **Then** each data member the command writes is `warning AIOROS044` once, at its declaration's line in the model's file, naming the member, its type and why, and the `a:Web.Forget` to add; the forgotten member, the machinery and the loader's data are not reported, and the member of the compiled model is reported at the page's `x:DataType`.

### GENERATOR-466: a:Web.Forget leaves a member out

- **Given** a page whose model carries `Token`, `Board.Note` and `Board.Score`, with `a:Web.Forget="Token, Board.Note"` on its root, and `a:Web.Forget="Score"` on an element whose data context is `Board`
- **When** the page registry is generated
- **Then** none of the three is listed, the other members are, and nothing is reported.

### GENERATOR-467: A view model in a referenced project is carried from its sources

- **Given** a page whose model is compiled in a referenced project whose sources the build reads, with an `[ObservableProperty]` field, a private field a command assigns and a property whose setter counts its calls
- **When** the page registry is generated
- **Then** the three are listed and their writers restore their values through their fields, counting no setter call.

### GENERATOR-468: The view models inside what a model builds keep their state in place

*Precedent: the desktop keeps every instance the model built, so a room's lamp stays off; Livewire and WebForms restore a component's children from its snapshot or view state into the tree the page builds again, by key or by place, never adding one.*

- **Given** a model whose constructor builds a get-only `IReadOnlyList<Room>` of positional records, each holding an `IReadOnlyList<Lamp>` of view models with an `Id` and toolkit state (`IsOn`, `Level`), and whose `Lamp` has `required` init members
- **When** a model's text is written after a command turns a lamp of the second room off and sets its level, and is read back into a model created anew, then once more into a model whose second room holds one lamp fewer
- **Then** the definition lists `Rooms`, the generated code compiles, the lamp's state is restored into the instance the new model built, its other lamps and rooms keep theirs, no list is rebuilt and no record created; the text naming a lamp the model does not hold is refused.

### GENERATOR-469: A member whose change hooks build what may not travel is replayed through its setter

*Precedent: Web Forms raised a control's change event (`TextChanged`, `SelectedIndexChanged`) on a postback, and a control with `EnableViewState="false"` was bound again on every one; the desktop ran the hook once, so the web runs it again only when what it built cannot travel. Found in the lab's Catalog, whose search results, too large to carry, came back as the loader's while the query was restored quietly.*

- **Given** a model whose `Query` hook calls a method that sets the carried `Results`, whose `Band` hook sets `Hint`, which the page names in `a:Web.Forget`, and a tuple the web cannot carry, a list of facets whose `PropertyChanged` the constructor subscribes to that method, a settable `Plain` with no hook, and a list of nodes whose `IsOpen` hook sets an `Action` the web cannot carry
- **When** the page registry is generated
- **Then** `Query` and the facets carry a replay writer and build `Results`, `Band` carries one it always uses, `Plain` carries none, and the tuple is not reported, the hook building it again; `Query`'s replay runs its hook and sets `Results` where its writer does not, and restoring a node's state runs its hook.

### GENERATOR-470: A value of an abstract class or an interface is carried by its concrete type

*Precedent: System.Text.Json's `[JsonDerivedType]` writes a type discriminator before a derived type's members and reads only the types it names; here the closed set of types comes from the compilation instead of from attributes, and a name outside it is refused, never resolved, unlike Json.NET's `TypeNameHandling`. Found in the lab's Forge, whose form holds a list of `FieldViewModel` subclasses.*

- **Given** a model holding a get-only list of an abstract `Field` view model, built from data through a factory into `Text` and `Rating` subclasses that take that data in their constructors, a selection among them, and a settable abstract `Shape` whose `Circle` and `Square` have public parameterless constructors; a second model with an abstract member whose only concrete type is generic, and an interface no type of the build implements, both written by its command; and a model whose settable member is a library's abstract `Tile`, whose `Stone` the build does not read and whose `Glass` the app declares
- **When** the page registry is generated, and a model's text is written after a command changes a rating's label and scale, the selection and the shape to a square, and read back into a model built anew from the same data, then into one whose field at that key is a text field
- **Then** the first model carries `Fields`, `Selected` and `Shape` with no diagnostic; the rating's state is restored into the instance the new model built, the selection refers to it, the shape is a new square with its side; the text naming a rating where the model holds a text field is refused; a tile written from a stone leaves the model's own stone, and one written from a glass is a new glass with its tint; the generic type and the stream are `warning AIOROS044`, naming the generic concrete type and the missing implementation.

### GENERATOR-471: A record holding a command keeps the command its model built

*Precedent: Web Forms keeps a control's data in view state and never its event handlers, which the page's code wires again on every request; React's server components send props across the wire and never functions. The desktop's `choice with { IsWhite = … }` keeps the command the constructor gave the record, so the web carries the record's data and takes the command from the record the model built anew. Found in the lab's Chess, whose promotion choices hold the command that promotes.*

- **Given** a model whose constructor builds a list of positional records holding an `Id`, a `Kind`, an `IsWhite` and the model's command, and whose method replaces them with copies (`choice with { IsWhite = false }`); a model whose command creates a record of that shape with another command, and one whose copy of such a record sets its command
- **When** the page registry is generated, and the first model's text is written after the method and read back into a model created anew, then into one holding fewer records
- **Then** the first model carries the list with no diagnostic; each restored record has the text's `IsWhite` and the command of the new model; the text naming more records than the model holds is refused; the other two lists are `warning AIOROS044`, naming the line that creates the record and the one whose copy sets its command.

### GENERATOR-655: A member a ReactiveUI pipeline of its model observes is replayed through its setter

*Precedent: ReactiveUI's `WhenAnyValue` (and `WhenAny`, `ObservableForProperty`) emits when the property raises `PropertyChanged`, and `ToProperty` keeps what the pipeline computed in an `ObservableAsPropertyHelper` the model builds in its constructor, as a `ReactiveCommand` keeps the can-execute it observes; on the desktop the model lives and its pipelines hold what they computed, while a model created anew for a post holds what they computed from its initial values, so a member restored quietly leaves them stale. Web Forms raised a control's change event on a postback for the same reason (GENERATOR-469). Found in the lab's Chorus, whose repertoire, filtered by `WhenAnyValue(x => x.Search)` into `ToProperty`, came back unfiltered once the carried search was restored, so "Add" on a filtered piece named an item the page did not write and did nothing.*

- **Given** a model whose constructor observes `Query` (`x => x.Query`) and `Band` (`x => x.Band.Length`) through ReactiveUI's `this.WhenAnyValue` and keeps the observables, observes `Hint` through an app's own method named `WhenAnyValue`, and has a settable `Plain` nothing observes
- **When** the page registry is generated
- **Then** `Query` and `Band` carry a replay writer they always use, and `Query`'s raises its `PropertyChanged` where its quiet writer does not; `Hint` and `Plain` carry none.

### GENERATOR-683: A member whose hooks build a list of view models it cannot create is always replayed

*Precedent: Web Forms requires a page to create its dynamic controls again (in `Page_Init`) before it loads their view state into them; a list of view models without a public parameterless constructor can only be restored into the items its builder makes, so the builder's hook runs first, as on the desktop it ran before the visitor changed them. Found in the lab's Tally, where holding a tile set `CustomizingId`, whose hook builds the tile's `Options`, and the next post was refused as stale, which closed the sheet.*

- **Given** a model whose `CustomizingId` hook fills an `ObservableCollection` of `OptionToggle` view models that take their name in their constructor and carry `IsOn`, and whose `Size` hook fills a list of `Pick` view models with a public parameterless constructor
- **When** the page registry is generated
- **Then** `CustomizingId` carries a replay writer it always uses and still names `Options` among the members it builds; `Size` carries one it uses only when a post leaves `Picks` out, naming it.

### GENERATOR-684: A view model's member its replayed hook writes is restored after the hook

*Precedent: SSR-942 restores the members a replayed member builds after it, into what its hooks built; Web Forms loaded a control's view state only after the page had created the control again. Found in the lab's Kinship, whose tree node loads its children in its `IsExpanded` hook, which returns at once when its private `_loaded` flag is set and otherwise sets it first: the next post restored the flag before it replayed `IsExpanded`, so the hook did nothing, the node held only its placeholder, and choosing one of its children was refused as stale (409), which reloaded the page.*

- **Given** a model holding a list of node view models whose `IsExpanded` hook returns when a private `_loaded` field is set and otherwise sets it and fills the node's `Children` with nodes, which the web does not carry
- **When** the page registry is generated, and the model's text is written after a node is expanded and read back into a model created anew
- **Then** nothing is reported; the restored node is expanded, its hook ran once, adding its two children, and its `_loaded` is set.

## Kept page state

*Precedent: compiled bindings resolve `x:DataType` paths at build time; Blazor's `[SupplyParameterFromQuery]` keeps scalar types, their nullables and arrays of them.*

### GENERATOR-412: Kept members are resolved against the data type

- **Given** a layout and a page whose XAML set `a:Web.Keep` on their roots and on an inner element whose data context is a member of the model (`DataContext="{Binding Filters}" x:DataType="vm:Filters"`), naming members of every supported type: `string`, the integer and floating-point types, `decimal`, `bool`, an enum, `DateOnly`, `DateTime`, `DateTimeOffset`, `TimeOnly`, `TimeSpan`, `Guid`, their nullables, and arrays, `List<T>`, `HashSet<T>` and get-only `HashSet<T>` of them
- **When** the page registry is generated
- **Then** the page's definition lists each member with the slot of the model it belongs to (the layout's, the page's) and its path from it, after the members the model carries on its own, and once: a listed member the model carries already, or one inside a class it carries whole (`Filters.Status` in `Filters`), is not listed again; each member's generated writer and reader round-trip its value through invariant text, a null and an empty collection included, and refuse a text that does not parse, an enum value that is not defined or written as a number, and a collection longer than 1,024 items; a page whose own XAML has no `a:Web.Keep` lists its layouts' members and its own model's.

### GENERATOR-413: An unknown kept member is a build error

- **Given** `a:Web.Keep` naming a member the data type does not have, a path through a member that does not exist, and an element whose data type is not known (in a template, or under a data context that is not a member path)
- **When** the page registry is generated
- **Then** each is `error AIOROS041` at the attribute's line and column, naming the member and the data type; a member of `a:Web.Forget` that is neither a property nor a field of the data type is the same error, naming `a:Web.Forget`.

### GENERATOR-414: A read-only kept member is a build error

- **Given** `a:Web.Keep` naming a property with no setter or an `init` one, whose type is not a collection the framework can refill
- **When** the page registry is generated
- **Then** it is `error AIOROS042` at the attribute's line and column, saying the member cannot be set.

### GENERATOR-415: A kept member of an unsupported type is a build error

- **Given** `a:Web.Keep` naming a property of a record type with a member that cannot be carried (a delegate), a list of such records, a property of a class with no public parameterless constructor and no state, and a delegate
- **When** the page registry is generated
- **Then** each is `error AIOROS043` at the attribute's line, naming its type, why (the record's field that cannot be carried, the missing constructor, a delegate), and the supported types.

### GENERATOR-451: A kept member may be a record of kept values, or a collection of records

*Precedent: Blazor's `[PersistentState]` serializes a component's records and lists of them across prerendering; LiveView keeps a socket's assigns of any term; found in the lab's Catalog, whose basket `ImmutableList<CartLine>` of `record CartLine(int Id, string Name, string Image, decimal Price, int Quantity)` could not be kept.*

- **Given** a model with a positional record whose parameters are a number, a string, a `decimal`, a nullable number and an enum (`record Line(int Id, string Name, decimal Price, int? Gift, Mode Mode)`), kept as a property, a nullable property, an `ImmutableList<Line>`, a `List<Line>` and an `ImmutableList<int>`
- **When** the page registry is generated
- **Then** nothing is reported, each member's writer and reader round-trip its value through invariant text (a record is the array of its fields' texts, a list the array of its records'), a null record and an empty list included, and the writer refuses a record of the wrong length or with a field that does not parse.

### GENERATOR-416: Page state carried through a:Web.State is a build error

- **Given** an app's XAML that names in `a:Web.State` a property the same element binds to its model, written in each way the workaround can take: `s:ViewState.State="{Binding WebState, Mode=TwoWay}"`, `{Binding Mode=TwoWay, Path=WebState}`, `{ReflectionBinding WebState, Mode=TwoWay}`, a property whose default binding mode is two way bound with no mode (`<TextBox Text="{Binding WebState}" a:Web.State="Text" />`), the binding in property-element syntax, and a style whose setters set `a:Web.State` and bind the named property; an attached property whose owner type is the app's own, set without a binding; and, valid, a control's own property it does not bind (`a:Web.State="CaretIndex"` on a `TextBox`)
- **When** the page registry is generated
- **Then** each but the last is `error AIOROS040` at the `a:Web.State` attribute's (or setter's) line and column, whose message names `a:Web.Keep`, gives an example and says to delete the hand-written state property, the attached property and their round-trip tests; the last reports nothing.

### GENERATOR-440: A kept member may be the property of an observable field

*Precedent: CommunityToolkit.Mvvm names the property of an `[ObservableProperty]` field by stripping a leading `_` or `m_` and upper-casing the first letter (`_selectedName` gives `SelectedName`), and ReactiveUI.SourceGenerators names a `[Reactive]` field's the same way; one source generator cannot see another's output, so the name is derived as the plan's accessors already derive it.*

- **Given** a model whose state is written in the field form of the toolkits, `[ObservableProperty] private string _selectedName = "Earth"`, `[ObservableProperty] private bool m_zoomed`, `[ObservableProperty] private int count` and a `[Reactive]` field with a private setter (`SetModifier = AccessModifier.Private`), and a page whose `a:Web.Keep` names `SelectedName, Zoomed, Count`, then the reactive one, the field itself (`_selectedName`) and an observable field of a record type with a member the web cannot carry (a delegate)
- **When** the page registry is generated, with the toolkit's generated properties compiled into the app
- **Then** the first three report nothing and are listed, with the reactive one the model carries on its own, by the generated property's name, and their generated readers and writers round-trip each value through the field; listing the reactive one, which the model carries already, adds nothing and reports nothing; the field's own name is `error AIOROS041` and the record `error AIOROS043`, each at the attribute.

## Key frames

### GENERATOR-437: A key frame Avalonia cannot animate is reported

- **Given** an app's XAML whose style animations' key frames set, on the type the style's selector ends with (`Border.spin`, `:is(Control).e1`), `RenderTransform` to a transform text (`rotate(360deg)`) and an enum property (`HorizontalAlignment`); and, valid, `Opacity` (a number), `RotateTransform.Angle` (a number on a transform), `Background` (a brush) and `Margin` (a thickness), a style's own `RenderTransform` setter outside any key frame, and a key frame in a style whose selector names a type the build does not know
- **When** the page registry is generated
- **Then** the first two are `warning AIOROS064` at each setter's `Property` attribute, naming the property and its type and saying that Avalonia throws "No animator registered for the property" when the style applies, so the desktop window never opens; the message for `RenderTransform` says to animate the members of a `TransformGroup` instead (`RotateTransform.Angle`, `ScaleTransform.ScaleX`, `TranslateTransform.X`); the rest report nothing.

*Precedent: Avalonia's `Animation` picks an animator by the property's type (numbers, and `Color`, `IBrush`, `Thickness`, `CornerRadius`, `Point`, `Size`, `Vector`, `Rect`, `RelativePoint`, `BoxShadow`, `BoxShadows`, `IEffect` and the other registered types) and throws for any other when it applies; Avalonia's own XAML compiler resolves a setter's property on the selector's target type the same way.*

### GENERATOR-438: The animated types follow the referenced Avalonia

- **Given** the value types the key frame check (`AIOROS064`) holds as animated, and the animators the `Animation` of the Avalonia the repository references registers
- **When** they are compared
- **Then** they are the same set of full type names: the value type of each registered animator (the `T` of its `Animator<T>`: the numbers, `double` for the transform members' animator, `IBrush` for the brushes' and the other registered types) is in the list and each type in the list is one an animator is registered for, so an Avalonia upgrade that adds, removes or changes an animator fails the build until the list follows; and no registered animator takes a property the list leaves out (`HorizontalAlignment`, `RenderTransform`).

*Precedent: Avalonia 12.2.1's `Animation` static constructor fills its private `Animators` registry and offers no public way to read it, so the test reads it by reflection, which the rules allow in tests only.*

### GENERATOR-439: A key frame animation of a transform that overrides other styles' transforms is reported

- **Given** an app's XAML with, in a page, a style `Border.spin` whose key frames set `RotateTransform.Angle` and a style `Border.slide` that sets `RenderTransform` and a transition easing it; in an app-wide styles file (its root `Styles`), a style `:is(Control).wobble` whose key frames set `SkewTransform.AngleX`, and in another page a style `TextBlock.tilt` that sets `RenderTransform`; and, valid, a style `Decorator.pulse` animating `ScaleTransform.ScaleX` (no style sets a decorator's transform), `Ellipse.blob` animating `TranslateTransform.X` beside `Rectangle.moved` setting `RenderTransform` (types that do not overlap), `Grid > Button.spin` animating `RotateTransform.Angle` beside `Button.pressed` setting `RenderTransform` (a selector of more than one step), `Border.fade` animating `Opacity`, and in the other page `Rectangle.turn` animating `RotateTransform.Angle` (the first page's `Rectangle.moved` does not reach it)
- **When** the page registry is generated
- **Then** `Border.spin` and `:is(Control).wobble` are `warning AIOROS065` at their first key frame setter's `Property` attribute, naming the style, the property, the type its selector matches and the style that sets `RenderTransform` (`Border.slide`), saying that Avalonia attaches a style's animations to every control its selector matches the type of, whether or not its classes match, and that its transform animator gives each of them a `TransformGroup` of its own as its `RenderTransform`, so the transform the other style sets, and any transition easing it, never shows; the message says to animate a dedicated element, such as a `Decorator` wrapping the content; the rest report nothing.

*Precedent: measured on Avalonia 12.2.1 with the headless platform: with `Border.spin` animating `RotateTransform.Angle` and `Border.slide` setting a `TranslateTransform`, in either order, the `slide` border, a plain border and a border whose class turns on a transform eased by a `TransformOperationsTransition` all end with a local `TransformGroup` as `RenderTransform` (priority `LocalValue`), and a `Decorator` keeps none. Avalonia's `StyleInstance` applies a style's animations to every control its selector can match, its activator only starting and stopping them, and `TransformAnimator.Apply` sets a new `TransformGroup` (scale, skew, rotate, translate, 3D rotate) as the visual's `RenderTransform` when it has none, before the setters apply; a selector with a combinator attaches only where its ancestors' steps match, so the rule leaves it out rather than guess the tree.*

## Lists without identity

### GENERATOR-443: A list with fields in its items and no identity is reported at build

- **Given** a page whose lists bind `ItemsSource`: one whose item template holds a button for items with no `Id`, a `ListBox` whose items hold a check box, one whose items hold only text, one with `a:Web.ItemKey`, and ones whose items have an `Id` of their own, an inherited `Id`, or are an enum
- **When** the page registry is generated
- **Then** the first two are `warning AIOROS033` at their `ItemsSource` attribute, naming the bound path and the item type and saying to give the type an `Id` or set `a:Web.ItemKey`; the others are not reported.

*Precedent: React's warning for a list without keys (`Each child in a list should have a unique "key" prop`), here raised at build as concepts.md lists AIOROS033; the warm-up still reports it from the compiled plan.*

## Items carried by identity

### GENERATOR-689: A list whose items the model's other lists hold travels as which items they are

*Precedent: a desktop app's lists hold the same instances, so a basket that holds some of a catalogue's items and a starting line that holds some of a squad's players change those very items; Livewire carries a model in a component's snapshot as its identifier and reads it back, never as a copy. Found in the lab's Harvest, whose box of items held by its catalogue lists could not be read back once it held an item the fresh box did not (a stale 409 after a spin), and Roster, whose captain moved to another player after the lists were reordered, as the starting line was restored by place onto other instances.*

- **Given** a view model whose constructor builds its catalogue (`All`) and a list of some of the same items (`Fruit`), and whose own code fills a get-only `Box` with items of those lists, and one whose `Squad` gives players to a get-only `Starting` its code fills in another order, the players without an `Id`
- **When** the page registry is generated, the box takes a leek (quantity 2) and a pear from `Fruit` and gives back its kale, the lineup drops a player and makes another captain, and each model's kept members are read and written into a new model
- **Then** no diagnostic is reported; `Box` travels as places in `All` and `Fruit` (`@source.index`), without the items' texts, and the new box holds the new catalogue's leek and pear, the very instances, with the leek's quantity 2 and the kale's 0; the new `Starting` holds the new squad's players in the order written and the captain stays the player who was made captain; an item no list holds (a gift the code creates) travels as its own text and is built again through its constructor (GENERATOR-691), and a place no list has (`@0.7`) is refused.

### GENERATOR-690: A selection among a tree's nodes travels as which node it is

*Precedent: Avalonia's `TreeView` selects any node of its item tree (`TreeDataTemplate.ItemsSource`), whose nodes, as on the desktop, are the very instances the view model built; a selection travels as its place in the depth-first walk of the tree's items and children, as a list's selection travels as its place (GENERATOR-443's identity, React's keys). Found in the lab's Rota, whose selected chore was reported as state the web cannot carry (`AIOROS044` at an abstract node type) and lost on every post, so "Mark done" acted on the first chore.*

- **Given** a view model with `Rooms`, each a node whose `Children` are chores (both derived from an abstract `Node`), and a `Node? Selected`, shown by a `TreeView` whose `ItemsSource` is `Rooms`, whose `TreeDataTemplate` takes `Children` and whose `SelectedItem` binds `Selected`
- **When** the page registry is generated, and the selection is the second room's first chore, then the second room, each read and written into a new model
- **Then** `AIOROS044` is not reported; the chore travels as `4` (its place in the walk: the first room, its two chores, the second room, its chore), and the new model's `Selected` is the new model's very chore, then its very room; a place the tree does not have (`9`) is refused.

### GENERATOR-691: An item a list does not hold is created through the constructor its state names

*Precedent: Livewire rebuilds a component's typed properties through synthesizers that know how to construct each type from what its snapshot carries, and Web Forms' view state recreates a dynamic control before loading its state; a view model whose public constructor takes data it keeps (a primary constructor's captured parameter, or a property of the parameter's name) can be built again from those values, which travel ahead of its state. Found in the lab's Birdsong, whose tile added for a kingfisher (`new Tally(species, 1)`, no parameterless constructor) made the next post a stale 409 ("the kept value of Shown does not parse"), which reloaded the page and lost every count.*

- **Given** a view model with a get-only `ObservableCollection<Tally>` its command adds to, `Tally` a class with a primary constructor `(Species species, int count)` whose `species` its members read (captured) and whose `count` only initializes `Count`, `Species` a positional record, the items keyed by `Id`
- **When** the page registry is generated, a command adds a tally the constructor never built and counts it up, and the model's kept members are read and written into a new model
- **Then** no diagnostic is reported; the new model's list holds the new tally, built through its constructor with the species and the count it had, its other items the new model's very instances; a text whose constructor values do not parse is refused.

### GENERATOR-692: A list whose items a list the model's code fills holds travels as which items they are

*Precedent: GENERATOR-689, where the lists that hold the items never change; on the desktop a filtered view (`Shown`) refilled from the list the code adds to and removes from (`_all`) holds that list's very instances, so a change to one shows in both. Found in the lab's Birdsong, whose shown tiles are refilled from its tallies on every filter change: carried apart, an added tally would come back as two instances, and a count on the tile would not reach the totals.*

- **Given** a view model whose private `List<Tally>` its code fills with tallies it creates and removes from, and whose get-only `ObservableCollection<Tally>` it refills from that list, declared before it
- **When** the page registry is generated, a command adds a new tally and the model's kept members are read and written into a new model
- **Then** the shown list travels as places in the private list (`@0.n`) and is restored after it, so the new model's shown tally is the very instance its private list holds; the private list, whose items no list it reads holds, travels with its items' texts.

### GENERATOR-693: A stack and a queue travel in the order they hold their items

*Precedent: `Stack<T>` enumerates from its top and `Queue<T>` from its front, and an undo history or a pending queue is the state the desktop's instance keeps between clicks, as Web Forms' view state keeps any serializable collection a page holds. Found in the lab's Birdsong, whose undo history, a `Stack<T>`, was neither carried nor reported, so Ctrl+Z after a post undid nothing.*

- **Given** a view model with a get-only `Stack<int>` and a get-only `Queue<string>` its commands push to, pop from, enqueue to and dequeue from
- **When** the page registry is generated, commands push 1, 2 and 3 and enqueue `a`, `b` and `c`, and the model's kept members are read and written into a new model
- **Then** no diagnostic is reported; the new model's stack pops 3, 2 and 1 and its queue dequeues `a`, `b` and `c`; a text that is not a list of the items is refused.

### GENERATOR-694: A tuple holding a view model another list holds travels as which item it is

*Precedent: GENERATOR-689 and GENERATOR-692 carry a list's items as their places in the lists that hold them; an undo history of `(Tally Tally, int Before)` holds the very tallies the page shows, so an undo on the desktop changes the tile and the totals at once. A value tuple's fields are read and built again by position (`Item1`, `Item2`), the names being the build's.*

- **Given** the view model of GENERATOR-692 with a get-only `Stack<(Tally Tally, int Before)>` its commands push to before they change a tally and pop from to undo, the tallies held by its private list
- **When** the page registry is generated, a command adds a tally, another counts a tally up, and the model's kept members are read and written into a new model whose undo then runs twice
- **Then** no diagnostic is reported; the history travels as each tally's place in the private list (`@0.n`) and its count before; the new model's undos set the very tallies its lists hold back, the counted one to its count before and the added one to 0, so the totals follow.

### GENERATOR-695: A collection the model's code changes that the web cannot refill is reported

*Precedent: GENERATOR-465 reports state the web cannot carry; a get-only collection of a kind the web does not refill, changed in place by a command, was left out with no word, so its state vanished on the next post. Found in the lab's Birdsong, whose `Stack<T>` undo history was dropped this way.*

- **Given** a view model with a get-only `PriorityQueue<string, int>` its command enqueues to, and a `ConcurrentQueue<string>` only its constructor fills
- **When** the page registry is generated
- **Then** the priority queue is `warning AIOROS044` at its declaration, naming the member and its type and that the web refills in place only the collections of `System.Collections.Generic` that are a list, a set, a dictionary, a stack, a queue or a linked list, and an `ObservableCollection<T>`; the concurrent queue, which no command changes, is not reported.

### GENERATOR-696: A dictionary, a sorted set and a linked list the model's code changes travel and are refilled in place

*Precedent: Web Forms' view state keeps any serializable collection a page holds, and the desktop's instance keeps its collections, comparers included, between clicks. Found in the Showcase's CRM, whose refused-field messages, a get-only `Dictionary<string, string>` its validation clears and fills, were reported as state the web cannot carry.*

- **Given** a view model with a get-only `Dictionary<string, string>` built with `StringComparer.OrdinalIgnoreCase`, a `SortedDictionary<string, int>`, a `SortedSet<string>` and a `LinkedList<string>`, which its commands clear, add to and remove from
- **When** the page registry is generated, the commands change each, and the model's kept members are read and written into a new model
- **Then** no diagnostic is reported; the new model's collections are the instances it built, refilled with the same entries and items in the same order, the dictionary still finding a key whatever its case; a text that is not one of their values is refused.

## Gradient key frames

### GENERATOR-445: A key frame animation between gradients over a style's brush is reported

- **Given** an app's XAML with, in a page, a style `TextBlock.shine` whose key frames set `Foreground` to linear gradients and a style `TextBlock.title` that sets a gradient `Foreground`, a style `Button.glow` animating `Background` between gradients and a style `Button.flat` that sets `Background` to `Red`; in an app-wide styles file (its root `Styles`), a style `:is(Control).aurora` animating `Foreground` between gradients; and, valid, `Grid.wash` animating `Background` between gradients beside `Grid.tint` setting a gradient `Background` (a gradient over no inherited value), `Decorator.fade` animating `Opacity` beside `Decorator.ink` setting it, and in another page `Button.wave` animating `Background` between gradients (the first page's `Button.flat` does not reach it)
- **When** the page registry is generated
- **Then** `TextBlock.shine`, `Button.glow` and `:is(Control).aurora` are `warning AIOROS068` at their first gradient key frame setter's `Property` attribute, naming the style, the property, the type its selector matches and the style that sets the property (`TextBlock.title`, `Button.flat`), saying that Avalonia's brush animator starts from the control's value cast to a gradient brush and throws `InvalidCastException` when it is a solid brush, so the desktop fails to show the page holding it, and to set the gradient on the element itself, not in a style; the rest report nothing.

*Precedent: measured on Avalonia 12.1.2 with the headless platform (a lab app's text shimmer): key frames animating `Foreground` between two `LinearGradientBrush`es throw `InvalidCastException` in `GradientBrushAnimator` when a style sets the text's `Foreground`, gradient or solid, or no style does (the inherited theme foreground is solid), and play when the element sets the gradient itself; for `Background`, a style's gradient plays and a style's solid color throws. Avalonia's `BaseBrushAnimator` turns gradient key frames into a `GradientBrushAnimator`, an `Animator<IGradientBrush>` whose neutral value is the property's value cast to `IGradientBrush`. A `Foreground` no style sets is left unreported: the element may set the gradient itself, which the build cannot see from the style.*

### GENERATOR-447: A gradient every animated element sets itself is not reported

- **Given** an app whose styles file (its root `Styles`) has a base style `TextBlock` setting a solid `Foreground` and styles `TextBlock.headline` and `TextBlock.banner` animating `Foreground` between gradients, and whose page, with no style of its own, has two `headline` texts that each set a gradient `Foreground` themselves (one with a second class), and two `banner` texts, one setting the gradient itself and one not
- **When** the page registry is generated
- **Then** only `TextBlock.banner` is `warning AIOROS068`, as one of its texts starts the animation from the solid brush, and the warning says the desktop fails to show the page holding it (its window opens, the page's render throws), not that the window never opens.

*Precedent: found in Neon, whose `TextBlock.headline` sets its own gradient `Foreground` in the page and was reported because its base `TextBlock` style sets `Foreground`; GENERATOR-445's measure on Avalonia 12.1.2 shows the animation plays when the element sets the gradient itself, its local value outranking every style's, and the lab's desktop run showed the window open with the page's error, not a window that never opens.*

## Events on the web

### GENERATOR-442: A handler of an input event the web does not send is reported

- **Given** an app page whose XAML names handlers of `PointerMoved`, `PointerPressed` (twice: one whose method starts `DragDrop.DoDragDropAsync`, one that does not), `DragDrop.Drop`, `Tapped` and `Click`, whose code-behind subscribes `PointerWheelChanged`, `KeyDown`, `EffectiveViewportChanged` and `PointerEntered` with `+=`, `AddHandler(DragDrop.DragOverEvent, …)` and `AddHandler(InputElement.GotFocusEvent, …)`, and a desktop window whose code-behind subscribes `PointerMoved`
- **When** the page registry is generated
- **Then** `PointerMoved`, the press that starts no drag, `PointerWheelChanged`, `KeyDown` and `GotFocus` are each one `warning AIOROS066` at the attribute or the subscription, naming the event and saying that its handler does not run on the web and Aioros does not translate it: the continuous ones because they would cost one round trip per pointer move or wheel step, with styles and `a:Web` motion as the alternative; the press because only a press starting a drag is sent; `KeyDown` pointing to a `KeyBinding` or `KeyUp`; each message lists the events Aioros sends; the drop, the tap, the click, the dragging press, the viewport, the entering pointer, the drag over and the window report nothing.

### GENERATOR-680: Handlers of a hold, a swipe and a pull to refresh are named at build time

*Precedent: the gestures the web recognizes and posts (POINTER-10 to POINTER-16), as the taps of GENERATOR-444. Found in the lab's Tally, whose hold, swipe and pull handlers built with a warning that they would never run.*

- **Given** an app page whose XAML names handlers of `Holding`, `SwipeGestureEnded` and `RefreshRequested` (on a `RefreshContainer`), and whose code-behind subscribes `SwipeGesture` with `+=` on a named border
- **When** the page registry is generated
- **Then** `AiorosHandlers.All` holds a site of kind `'n'` for the hold, `'s'` for each swipe handler and `'f'` for the refresh, each at its element's file, line and column, and none of them is `warning AIOROS066`, whose list of the events Aioros sends names them.

### GENERATOR-681: A swipe's step handler is reported as running once the swipe ends

- **Given** that page
- **When** the page registry is generated
- **Then** the `SwipeGesture` subscription, and no other, is one `warning AIOROS105` saying that on the web its handler runs when the swipe is let go, once for each step the browser saw, so what it moves does not follow the pointer while the swipe goes on.

### GENERATOR-444: The controls the app's code handles events of are named at build time

- **Given** an app page whose XAML names a `Tapped` handler on a border named `Hover` and a `PointerPressed` handler starting `DragDrop.DoDragDropAsync` on another border; whose code-behind subscribes `Hover.PointerEntered`, `AddHandler(DragDrop.DropEvent, …)` on the page itself, and `EffectiveViewportChanged` on each border a `foreach` over `this.GetLogicalDescendants().OfType<Border>().Where(b => b.Classes.Contains("reveal"))` picks; and a control of the app's, `Card : Border`, that subscribes its own `PointerExited`
- **When** the page registry is generated
- **Then** `Aioros.Generated.AiorosHandlers.All` holds one `HandlerSite` per control and event, and nothing else: `'t'` and `'e'` at the `Hover` border's file, line and column, `'g'` at the dragging border's, `'r'` for the page itself, `'v'` for the page's descendants of type `Border` with the class `reveal`, `'x'` for `Card` itself (the place being the line and column of the element's name, as Avalonia's XAML compiler records it in `XamlSourceInfo`); the app's `AiorosApp` carries them in `HandlerSites`, and the build has no warning.

### GENERATOR-446: A handler on a control the build cannot name is reported

- **Given** an app page whose code-behind subscribes `Tapped` on a border it creates (`var made = new Border(); made.Tapped += …`), `KeyUp` on a control a method returns, and `EffectiveViewportChanged` on each item of a `foreach` over a list it holds
- **When** the page registry is generated
- **Then** each is one `warning AIOROS067` at the subscription, naming the event and the expression it is subscribed on and saying that its handler does not run on the web, with the ways to subscribe it that the build can follow; none of them is a `HandlerSite`.

### GENERATOR-448: The focus and the scroll to the end a page's code gives named controls are named at build time

- **Given** an app page whose code-behind calls `Composer.Focus()` in a handler of `Composer.Loaded`, `Search.Focus()` in a method it subscribes to `AttachedToVisualTree`, `Scroller.ScrollToEnd()` in a handler of `Scroller.Loaded` and again in a `Dispatcher.UIThread.Post` lambda of a `CollectionChanged` handler, `Composer`, `Search` and `Scroller` being elements of its XAML by their `x:Name` (fields Avalonia's name generator declares, which the Aioros generator's compilation does not see), and `Focus()` on itself in its `OnAttachedToVisualTree` override
- **When** the page registry is generated
- **Then** `Aioros.Generated.AiorosHandlers.All` holds `'F'` at the `Composer` and the `Search` elements' file, line and column, one `'E'` at the `Scroller` element's and `'F'` for the page itself, and the build reports nothing for these calls.

### GENERATOR-449: A call of a page's code that moves the focus or the scroll the web cannot follow is reported

- **Given** an app page whose code-behind calls `Composer.Focus()` in a `Tapped` handler, `Scroller.ScrollToHome()` in a `Loaded` handler, `Focus()` on a border it creates in a `Loaded` handler, and sets `Scroller.Offset` in a `Tapped` handler, but not in a lambda it subscribes to `Scroller.Loaded` nor, on the `sender`, in a method its XAML subscribes (`Loaded="OnScrollerLoaded"`), which the web follows (LAYOUT-120); and a control of the app's that calls `Focus()` on itself in its `OnPointerPressed` override
- **When** the page registry is generated
- **Then** each is one `warning AIOROS069` at the call, naming the call and saying that it does not run in the browser: a focus is followed only when a named control is focused as the page loads (`Loaded`, `AttachedToVisualTree`), written as the element's `autofocus`; a scroll only as `ScrollToEnd` on a named `ScrollViewer`, which then follows its end as `a:Web.FollowsEnd` does, or as an `Offset` set as the page loads, the offset set later saying to bind the viewer's `Offset` to the model, which the web follows (LAYOUT-110); a control the build cannot name is said so; none of them is a `HandlerSite`. The control focusing itself as it is pressed reports nothing, since the browser focuses what is pressed.

### GENERATOR-687: A viewer a ScrollChanged handler keeps at another's offset is named with the viewer it follows

*Precedent: WPF and Avalonia have no linked scrolling of their own, so a line-number gutter, a frozen header or a minimap follows its text through the text viewer's `ScrollChanged`, setting its own offset from the text's; CSS has no linked scrolling either, and the browser keeps both scrolls, so the web follows the pair as it follows `ScrollToEnd` (GENERATOR-448), in the browser. Found in the lab's Helix, whose gutter stayed at line 1 while its strand opened at line 18, the build warning AIOROS066 and AIOROS069 for the plain handler.*

- **Given** an app page whose XAML names the scroll viewers `Gutter`, `Strand` and `Ruler`, `Strand` subscribing `ScrollChanged="OnStrandScrolled"`, a method whose block sets `Gutter.Offset = new Vector(0, Strand.Offset.Y)` and `Ruler.Offset = Ruler.Offset.WithX(Strand.Offset.X)`; a second page whose code subscribes `Strand.ScrollChanged += (_, _) => Gutter.Offset = Strand.Offset`; and a third page whose `ScrollChanged` handler also counts the scrolls in a field
- **When** the page registry is generated
- **Then** `Aioros.Generated.AiorosHandlers.All` holds, at the `Gutter` element's place, a site of kind `'V'` whose `Leader` is the `Strand` element's place, one of kind `'H'` at `Ruler`'s, and on the second page one of kind `'S'`; the first two pages report neither `AIOROS066` nor `AIOROS069`; the third reports `AIOROS066` at its `ScrollChanged` and `AIOROS069` at its assignment, and holds no such site.

### GENERATOR-450: A subscription on an element's name that Avalonia's generator declares is followed

- **Given** an app page whose code-behind subscribes `Pad.Tapped` and `Pad.PointerMoved` with `+=` and a drop with `Sheet.AddHandler(DragDrop.DropEvent, …)`, `Pad` and `Sheet` being borders of its XAML by their `x:Name` whose fields Avalonia's name generator declares, which the Aioros generator's compilation does not see
- **When** the page registry is generated
- **Then** `Aioros.Generated.AiorosHandlers.All` holds `'t'` at the `Pad` element's file, line and column and `'r'` at the `Sheet` element's (the lab's Forge, whose sheet took no drop), and `PointerMoved` is one `warning AIOROS066` at its subscription, as for a field the page declares itself (GENERATOR-442, GENERATOR-444).

*Precedent: found in the lab's Pulse, whose chat focuses its composer and keeps its feed at the newest message from code-behind, both lost on the web without a word. HTML's `autofocus` is the declarative form of a focus as a page loads, and LiveView's `phx-mounted` with `JS.focus()` and its `focus_wrap` move focus as an element mounts; CSS anchors a scroller at its end with `flex-direction: column-reverse`, as `a:Web.FollowsEnd` does.*

*Precedent: Blazor Server and Phoenix LiveView run a page's handlers on the server for the events the browser sends, and LiveView warns against binding high-frequency events (`phx-throttle`, `phx-debounce`); htmx's `revealed` and `intersect` triggers send an element entering the viewport.*

### GENERATOR-453: A call or an element of the app's that only the desktop has is reported

*Precedent: Avalonia's `IStorageProvider` dialogs, `Animation.RunAsync`, a second `Window`, `IClassicDesktopStyleApplicationLifetime.Shutdown` and `TrayIcon` act on the user's desktop; Blazor Server and Phoenix LiveView run such code on the server, where it reaches no visitor; the code-behind decision asks for a loud diagnostic instead of a silent no-op; found in the lab's Folio (a save dialog), Catalog (a fly-to-basket animation) and StudioShell (an open dialog, a new window, Exit and a tray icon).*

- **Given** an app page whose code calls `SaveFilePickerAsync` and `OpenFilePickerAsync` on a storage provider, `RunAsync` on an `Animation`, `Show()` on a new window of its own type and `Shutdown()` on the desktop lifetime, a window of the app's that opens another window, and an `App.axaml` declaring a `TrayIcon`
- **When** the page registry is generated
- **Then** each call in the page and the tray icon is one `warning AIOROS071`, naming it, saying it does nothing on the web and what the web offers: a `FilePicker` to open a file, no save dialog, the motion declared in XAML, a page or an overlay for the window, navigating away for the shutdown, a page for the tray icon's actions; the window's own code reports nothing.
- **When** a control's code asks the storage provider first whether it can open a file or pick a folder (`CanOpen`, `CanSave`, `CanPickFolder`), as Avalonia's documentation asks, and calls the dialog only if it can
- **Then** that call reports nothing: the server's provider answers that it cannot, so the code already takes the web's path.

### GENERATOR-454: A menu item's click is named at build time, and a native menu item's is reported

*Precedent: Avalonia raises `MenuItem.Click` as the item is pressed, as `Button.Click`, which the web posts and the server raises; `NativeMenuItem` belongs to the desktop's native menus; found in the lab's StudioShell, whose `Click` items were written as inert rows and whose tray menu was silent.*

- **Given** an app page whose XAML handles `Click` on a `MenuItem` and on a `Button`, and whose code subscribes to a `NativeMenuItem`'s `Click`
- **When** the page registry is generated
- **Then** `AiorosHandlers.All` holds one site of kind `'l'` at the menu item's place in the XAML and none for the button, whose press is posted already, and the native item's subscription is one `warning AIOROS066` saying that a native menu is the desktop's.

### GENERATOR-622: A routed handler added on an element's name that Avalonia's generator declares is followed

*Precedent: GENERATOR-450 follows a `+=` on such a name; `AddHandler(DragDrop.DropEvent, …)` on it does not bind either, since the receiver's type is unknown to the Aioros generator's compilation, though its first argument names Avalonia's routed event. Found in the lab's Forge, whose sheet's drop handlers (`Sheet.AddHandler(DragDrop.DragEnterEvent, …)`) left the sheet unmarked, so no tile was draggable and no warning was given.*

- **Given** an app page whose code-behind calls `Sheet.AddHandler(InputElement.TappedEvent, …)` and `Sheet.AddHandler(InputElement.KeyDownEvent, …)`, `Sheet` being a border of its XAML by its `x:Name` whose field the Aioros generator's compilation does not see
- **When** the page registry is generated
- **Then** `AiorosHandlers.All` holds `'t'` at the `Sheet` element's file, line and column, and the `KeyDown` handler is one `warning AIOROS066` at its call.

### GENERATOR-623: An event trigger behavior on an input event is named at build time

*Precedent: Avalonia's XAML behaviors run an `EventTriggerBehavior`'s actions (an `InvokeCommandAction`) when the element it is attached to raises the event it names, which the web raises on the server for a site as it does for a handler in the XAML (GENERATOR-444); one on another element (`SourceObject`) names no control the build can mark. Found in the lab's Helpdesk, whose macro chips (`EventName="Tapped"`) and ticket rows (`EventName="DoubleTapped"`) did nothing on the web without a word.*

- **Given** an app page whose XAML attaches an `EventTriggerBehavior` with `EventName="Tapped"` to a border, one with `EventName="PointerMoved"` to another, and one with `EventName="Tapped"` and a `SourceObject` to a third
- **When** the page registry is generated
- **Then** `AiorosHandlers.All` holds `'t'` at the first border's file, line and column; the second trigger is one `warning AIOROS066` and the third one `warning AIOROS067`, each at its `EventName`.

### GENERATOR-624: An input handler of an app's own behavior is reported

*Precedent: a `Behavior<T>` of Avalonia's XAML behaviors subscribes its handlers on its `AssociatedObject` in `OnAttached`, a control the build cannot name, so a handler the web would send runs only on the desktop, as GENERATOR-446 reports for a control's code. Found in the lab's Helpdesk, whose `SendOnCtrlEnterBehavior` (a `KeyDown` handler) never sent a reply on the web, the warm-up naming only its bound command.*

- **Given** an app's `Behavior<TextBox>` that adds a `KeyDown` handler and a `Tapped` handler on its `AssociatedObject` in `OnAttached`
- **When** the page registry is generated
- **Then** the `KeyDown` handler is one `warning AIOROS066` and the `Tapped` handler one `warning AIOROS067`, and `AiorosHandlers.All` holds no site for either.

### GENERATOR-455: A handler of a field's change is named at build time, so the field posts as it changes

*Precedent: Avalonia raises `IsCheckedChanged`, `ValueChanged`, `SelectionChanged` and `TextChanged` as the control's value changes, and the web sets that value on the server as the post binds the field, so the page's own handler runs there; Blazor Server sends `@onchange` the same way. Found in the lab's Ticker, whose `ToggleSwitch IsCheckedChanged="OnThemeToggled"` flipped in the browser and posted nothing.*

- **Given** an app page whose XAML handles `IsCheckedChanged` on a `ToggleSwitch`, `ValueChanged` on a `Slider` and `TextChanged` on a `TextBox`
- **When** the page registry is generated
- **Then** `AiorosHandlers.All` holds one site of kind `'C'` at each control's place in the XAML, and the build reports nothing for them: the web marks each control's field to post as it changes, and the post's binding raises the event on the server, where the handler runs.


### GENERATOR-456: An input method a control of the app's overrides, and a page transition of its own, are reported

*Precedent: the code-behind decision (architecture, "Code-behind on the web"): what the browser does not send the server is a loud build diagnostic, never a silent no-op. Found in the lab's Pulsar, whose `Knob : RangeBase` turned on `OnPointerMoved` and `OnKeyDown` overrides, and Arcade Hub, whose `SlideFade : IPageTransition` played a cross-fade on the web without a word.*

- **Given** an app whose `Knob : RangeBase` overrides `OnPointerMoved` and `OnKeyDown`, whose `Pad : TemplatedControl` overrides `OnPointerPressed` and `OnApplyTemplate`, whose window overrides `OnKeyDown`, and whose `SlideFade` implements `IPageTransition`
- **When** the page registry is generated
- **Then** each of the three input overrides of the controls is one `warning AIOROS072` at the method's name, the knob's saying the web writes it over a native range input that posts its `Value`, the pad's naming the events the web sends instead; `OnApplyTemplate` and the window's override report nothing; and `SlideFade` is one `warning AIOROS073` at its name saying the browser plays a cross-fade and to compose Avalonia's transitions instead.

### GENERATOR-457: A composition animation set up in the page's code is reported

*Precedent: found in the lab's Reef, whose species cards glide to their new places on the desktop when the list is sorted, through an implicit `Offset` animation its code sets on each container's composition visual (`ElementComposition.GetElementVisual(visual).ImplicitAnimations`), and jump on the web without a word. Avalonia's compositor animates the desktop's render thread, which the visitor's browser does not have; the web's answer is new HTML morphed into the page by position, with no identity of an item to move it from its old place (a FLIP, or a view transition per item, would need one), so the code-behind decision asks for a loud diagnostic rather than a silent no-op.*

- **Given** an app page whose code sets `ImplicitAnimations` on a composition visual and calls `StartAnimation` on one
- **When** the page registry is generated
- **Then** each is one `warning AIOROS071` naming it (`'CompositionObject.ImplicitAnimations'`, `'CompositionObject.StartAnimation()'`), saying it does nothing on the web because the compositor animates the desktop's render thread, and offering to declare the motion in XAML (`Transitions`, `Style.Animations`) or to animate a whole navigation with `a:Web.TransitionName`.

### GENERATOR-530: A data grid's current-cell and editing handlers are named at build time, and its sorting handlers are reported

*Precedent: GENERATOR-455; Avalonia's `DataGrid` raises `CurrentCellChanged` as its current cell moves and `BeginningEdit`, `PreparingCellForEdit`, `CellEditEnding`, `CellEditEnded`, `RowEditEnding` and `RowEditEnded` as it edits, and the post the grid module sends (ITEMS-200) moves the server's grid and edits it, so those handlers run there. Found in the lab's Gridlock, whose `CurrentCellChanged`, `PreparingCellForEdit` and `CellEditEnded` never ran on the web, with no word from the build.*

- **Given** an app page whose XAML handles `CurrentCellChanged`, `PreparingCellForEdit` and `CellEditEnded` on a `DataGrid`, and whose code subscribes to its `Sorting`
- **When** the page registry is generated
- **Then** `AiorosHandlers.All` holds one site of kind `'C'` at the grid's place in the XAML for each of the three, the build reports nothing for them, and the `Sorting` subscription is one `warning AIOROS066` saying the browser sorts the rows on its own, so the handler never runs.

### GENERATOR-531: A data grid's ScrollIntoView is followed, and its Focus in a handler is still reported

*Precedent: the code-behind decision (architecture, "Code-behind on the web"); the data grid writes the row its laid-out scroll shows at its top and its current cell (ITEMS-207), which the grid module scrolls to, as the desktop grid scrolls to the row its code names.*

- **Given** an app page whose code, in `Tapped` handlers, calls `ScrollIntoView` on a named `DataGrid` and `Focus` on the same grid
- **When** the page registry is generated
- **Then** the build reports nothing for the `ScrollIntoView` call, and the `Focus` call is one `warning AIOROS069`, since a focus given once the page is shown stays on the server.

### GENERATOR-500: A bring into view the page's code requests is followed, through a conditional access too

*Precedent: LAYOUT-130 follows `BringIntoView` and a list's `ScrollIntoView`, which raise Avalonia's request to bring an element into view, so they are no longer reported, and the page is a handler site of kind `B`; a call through a conditional access (`row?.BringIntoView()`, an `InvocationExpression` over a `MemberBinding`), which the lab's Docket makes, is one as well, and so is a `BringIntoView` on what the compilation cannot resolve: the container a named list gives (`Clauses.ContainerFromItem(row)`), whose field the XAML's own generator writes where this generator cannot see it, as the lab's Docket and Atrium call it. A data grid's `ScrollIntoView` scrolls the grid itself and is judged on its own.*

- **Given** an app page whose code-behind, in `Tapped` handlers, calls `Row.BringIntoView()`, `List.ContainerFromIndex(2)?.BringIntoView()`, `List.ScrollIntoView(0)` on a list box and `Composer.Focus()`; and a second page whose code-behind, with no field for its named `ItemsControl`, calls `Clauses.ContainerFromIndex(1)?.BringIntoView()` and `row.BringIntoView()` on a container it got from it
- **When** the page registry is generated
- **Then** the only `AIOROS069` is the focus, at its line, saying the focus a handler gives once the page is shown stays on the server; `AiorosHandlers.All` holds one site of kind `'B'` for each page, and none of kind `'F'`.


### GENERATOR-652: A dispatcher timer in a page's code and a read of the clipboard are reported

*Precedent: GENERATOR-453; a `DispatcherTimer` ticks on the server's copy of the page, which is written and let go, so what it changes reaches no visitor, while a live page pushes what its model raises as changed (SSR-10); the server cannot read the visitor's clipboard, which the browser lets a page read only on the visitor's paste. A control's own timer (a debounce) changes only that control's copy, so it is the control's business. Found in the lab's Waypoint, whose code-behind timer moves the vessels every 2 s on the desktop and nothing on the web.*

- **Given** an app page whose code creates a `DispatcherTimer`, calls `DispatcherTimer.Run`, writes the clipboard with `SetTextAsync` and reads it with `TryGetTextAsync`, and a control of the app's that creates a `DispatcherTimer` of its own
- **When** the page registry is generated
- **Then** the page's timer and its `Run` are each one `warning AIOROS071` saying they do nothing on the web and to keep what changes in the model of a page marked `a:Web.Live`; the read is one `warning AIOROS071` naming `ClipboardExtensions.TryGetTextAsync()`; the write, which the web follows (ENGINE-782), and the control's timer report nothing.

### GENERATOR-653: Avalonia's OnFormFactor is reported where the web renders it

*Precedent: NATIVE-06 reports Avalonia's `OnPlatform`; `OnFormFactor` reads the form factor of the process's runtime platform (`IRuntimePlatform.GetRuntimeInfo().FormFactor`) as the XAML loads, which the engine answers for the visitor (ENGINE-840, SSR-940); a `ContainerQuery`, which the web writes as a CSS container query, sizes for the visitor's width. Found in the lab's Lexicon, whose 68 px word stayed 68 px on a 390 px phone without a word from the build; amended once the web answered it per visitor.*

- **Given** pages using `{OnFormFactor Default=68, Mobile=44}` in an attribute, `<OnFormFactor>` as an element, the text `OnFormFactor` in a plain value, and a desktop-only page using the markup
- **When** the page registry is generated
- **Then** the attribute and the element are each one `info AIOROS092` at their place, saying the web renders the page for each visitor's form factor, read from the browser as Avalonia's browser target reads it, and naming `ContainerQuery` for the visitor's width; the plain text and the desktop-only page report nothing.

### GENERATOR-682: The app knows its XAML uses OnFormFactor

*Precedent: the generator already emits what the app's XAML asks of the host, such as its `RequestedTheme`; an app that never uses `OnFormFactor` keeps one plan per theme.*

- **Given** an app with an `Application` whose page uses `{OnFormFactor Default=68, Mobile=44}`, one whose only use is in a desktop-only page, and one with none
- **When** the application entry point is generated
- **Then** the first sets `FormFactors = true` on its `AiorosApp`; the others do not set it.

### GENERATOR-654: A stream binding is reported where the web renders it

*Precedent: Avalonia's stream operator (`{Binding Feed^}`) shows each value an observable gives and a task's result as it completes, through the binding's subscription for the control's life; the web writes a page once, with the value the stream holds then, and a live page pushes what its model raises as changed (SSR-10), not what a stream gives; the code-behind decision asks for a loud diagnostic rather than a silent difference. Found in the lab's Quorum, whose results feed (an `Observable.Interval`) stayed at 0% counted and whose exit poll (a `Task<string>`) showed its fallback forever, without a word from the build.*

- **Given** a page whose bindings read `Feed^.Counted` (with a `StringFormat` holding braces), `Path=ExitPoll^` (with a `FallbackValue`), a plain `Title` whose `StringFormat` holds a caret, and a `MultiBinding`'s `<Binding Path="Feed^.Declared" />`, a desktop-only page binding `Feed^`, and a page marked `a:Web.Live="True"` binding `Feed^`
- **When** the page registry is generated
- **Then** each of the three stream paths is one `warning AIOROS093` at its file, line and column naming the path, saying the web writes the value the stream holds as the page is written and that marking the page `a:Web.Live` pushes each value the stream gives; the plain binding, the desktop-only page and the live page report nothing, since a live page's stream follows the streams its plan reads (SSR-920).
