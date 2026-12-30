# Concepts

The handful of ideas you need to build an app with Aioros. It assumes you know some XAML and C#, and it does not assume you know the web.

## Contents

- [Pages and routes](#pages-and-routes)
- [Layouts](#layouts)
- [View models](#view-models)
- [Loaders](#loaders)
- [Commands and fields](#commands-and-fields)
- [Events on the web](#events-on-the-web)
- [Lists](#lists)
- [Navigation](#navigation)
- [Styles and themes](#styles-and-themes)
- [Hints for the web](#hints-for-the-web)
- [Services and server functions](#services-and-server-functions)
- [Live pages](#live-pages)
- [The desktop](#the-desktop)
- [Client and server code](#client-and-server-code)
- [What the build checks](#what-the-build-checks)

## Pages and routes

A page is a `Page.axaml` file, and its folder under `Pages` is its route. The rules follow the Next.js App Router:

| Path | Route |
| --- | --- |
| `Pages/Page.axaml` | `/` |
| `Pages/about/Page.axaml` | `/about` |
| `Pages/issues/[id]/Page.axaml` | `/issues/{id}` |
| `Pages/docs/[...path]/Page.axaml` | `/docs/{*path}` |
| `Pages/(marketing)/pricing/Page.axaml` | `/pricing`; a `(group)` folder does not change the URL |
| `Pages/_shared/Card.axaml` | No route; a `_private` folder is never routed |

`Pages/NotFound.axaml` is shown for a route that does not exist, and `Pages/Error.axaml` for an unhandled error.

The error page answers only the requests that reach Aioros, so endpoints the app maps itself, such as an API, keep their own error handling. An app with a fallback of its own, such as an SPA's, calls `app.MapAioros(notFound: false)`.

A page sets its title and description in XAML with `a:Page.Title` and `a:Page.Description`. A layout can set `a:Page.TitleTemplate`, such as `%s · My App`.

## Layouts

A `Layout.axaml` wraps every page in its folder and below it. It says where the page goes with `<a:Outlet />`:

```xml
<UserControl xmlns="https://github.com/avaloniaui" xmlns:a="https://aioros.dev"
             a:Page.Title="MyApp" a:Page.TitleTemplate="%s · MyApp">
  <StackPanel>
    <Border Padding="24,14">
      <Border a:Web.Href="/about"><TextBlock Text="About" /></Border>
    </Border>
    <Border Padding="32" MaxWidth="900">
      <a:Outlet />
    </Border>
  </StackPanel>
</UserControl>
```

Layouts nest. Moving between two pages that share a layout replaces only what changed.

A layout's outlet can animate its pages as they change, with any Avalonia page transition:

```xml
<a:Outlet>
  <a:Outlet.PageTransition>
    <PageSlide Duration="0:0:0.3" />
  </a:Outlet.PageTransition>
</a:Outlet>
```

The desktop slides from the page it leaves to the new one, and back the other way. The browser plays the same slide through the View Transitions API on a navigation, but not for an answer that stays on the page or for a visitor who prefers reduced motion. An outlet without a `PageTransition` shows the new page at once.

## View models

A page names its view model with `x:DataType`. A source generator builds it, with its services from dependency injection. The view model is ordinary MVVM and has no web code in it, which is what lets the same class run on the desktop.

### ReactiveUI

An app on ReactiveUI references `Aioros.ReactiveUI` next to `ReactiveUI.Avalonia`. An Aioros app has no `AppBuilder`, so `UseReactiveUI()` has nowhere to go: set ReactiveUI up in the application's `Initialize`, before its XAML loads, and declare where each routable view model is shown in `Program.cs`:

```csharp
public override void Initialize()
{
    RxAppBuilder.CreateReactiveUIBuilder().WithAvalonia().BuildApp();
    AvaloniaXamlLoader.Load(this);
}
```

```csharp
builder.Services.AddReactiveRoutes(routes => routes
    .Map<SeasonViewModel>("/")
    .Map<PieceViewModel>(piece => $"/pieces/{piece.Id}"));
```

`Router.Navigate` then goes to the mapped path, on the web as on the desktop. A layout can show its page in a `RoutedViewHost` bound to the screen's `Router` instead of an `a:Outlet`, and pages can be `ReactiveUserControl<T>`.

## Loaders

When a page needs data, add a loader beside it: `Page.Loader.cs` next to `Page.axaml`. It runs on the server; a page only the desktop shows can read the user's machine instead, through `Page.Client.Loader.cs` (see [desktop-only pages](#desktop-only-pages)). A loader is a class whose services come through its constructor. Its route parameters arrive as arguments:

```csharp
using Aioros.Pages;

public sealed class IssueLoader(IIssueFunctions issues)
{
    public async Task<LoaderResult<IssueData>> LoadAsync(string id) =>
        await issues.FindAsync(id) is { } issue
            ? LoaderResult.With(new IssueData(issue), issue.Title)
            : LoaderResult.NotFound();
}
```

The view model takes the loader's data in its constructor:

```csharp
public sealed partial class IssueViewModel(IssueData data, IIssueFunctions issues) : ObservableObject
{
    // ...
}
```

A loader can also answer with `LoaderResult.Redirect("/login")`. A loader that only redirects, and so has no data, returns `LoaderOutcome` (or `Task<LoaderOutcome>`), and its page needs no `x:DataType`:

```csharp
public sealed class AccountsLoader
{
    public LoaderOutcome Load() => LoaderResult.Redirect("/accounts/everyday");
}
```

`LoaderResult<object>` does not work there: the build reports that the page declares no view model to take an `object`. The loaders of a page and its layouts run in parallel. Marking a loader `[Cached(60)]` declares that its data is the same for every visitor for 60 seconds, so the page can be served from the cache.

## Commands and fields

On the web, a button with a `Command` is a real form submission. The framework's small script sends it with `fetch` and applies the answer in place, keeping the scroll and the focus. Without the script, the page still works as a plain form.

```mermaid
sequenceDiagram
    participant B as Browser
    participant S as Server
    participant V as View model
    B->>S: POST the form's fields and the pressed button
    S->>V: Bind the fields, then run the command
    S->>S: Run the loaders again and render
    S-->>B: Only what changed
```

A few things follow from this model:

- **Each request gets a fresh view model, with the state it had.** After a command succeeds, the loaders run again and the page is rendered from the new data, in view models created again from it; what the command set in the state the page keeps (see the next point) is carried onto the new ones, on the web and on the desktop alike, so a view model needs nothing of Aioros to keep it. A view model with a public `void Receive(TData data)` is kept instead, with its items, and receives the new data. State that should be shareable can live in the URL instead.
- **A page keeps its view model's state.** State the page's view model holds between posts, such as an open sheet, a selected row, a page number, a list a command filled or a game's score, survives every post as it does on the desktop, without the page naming it: the build describes the graph of objects the page's and its layouts' view models reach (every field of the app's own types, private ones included, and the lists, dictionaries, records, tuples and structs they hold), and each answer carries what differs from the graph the loaders built in one sealed, compressed hidden field; the next post restores it into its new view models, without running their setters or `On…Changed` hooks, before its fields are bound and its command runs, so an item a command added, moved or shared comes back as the same object. Commands, handlers, services and other framework objects are not state: they come back from the view model built anew. A member whose `On…Changed` builds something that cannot travel (a large result list, an Avalonia object) is set through its setter instead, after the others, so the hook builds it again. Name on the page's root, in `a:Web.Forget="Cache, Token"`, what each post may build again or must not travel: a cache, a large list the loaders give again, a flag that grants anything. `a:Web.Keep="Account.Draft"` keeps an object the model was given (a constructor parameter or a static instance), which is otherwise left as the new model receives it. The view model needs no attribute and no base class, and the desktop ignores both. Warning `AIOROS044` points at state the snapshot cannot hold (a generic type of the app, a type it cannot name), at its declaration. A carried value comes back from the visitor's browser: sealed, so it is a value the server wrote, for that path, that visitor and that build and within `KeptStateLifetime` (8 hours by default), but possibly an old one, restored over what the loaders just produced. Check a carried id against the current user and data in the command, as you check a posted field.
- **Two-way fields post as they change.** A `TextBox` bound two way posts its text once the user pauses typing for 300 ms, as the desktop updates the model as the text changes, and with the next button press. A selection bound two way, such as a `ComboBox`, a `ListBox` or a `TabControl`, posts as soon as it changes, and so does a toggle whose `IsChecked` is bound two way (a `CheckBox`, `ToggleSwitch`, `RadioButton`, `ToggleButton` or `ToggleSplitButton`), so whatever the model computes from it shows at once, as on the desktop. To wait longer before a text box posts, set `Delay` on its binding, or `a:Web.Delay` to do that only on the web; `a:Web.Delay="0"` posts it only with the next button press.
- **Validation is `INotifyDataErrorInfo`.** A command that leaves errors on the model is treated as failed: the loaders do not run again, and the fields show their messages.
- **A command navigates through `INavigator`.** See [Navigation](#navigation).

## Events on the web

A page's code-behind runs on the server too. When a page or a control of the app's handles an input event in its `.axaml.cs`, or names a handler in a XAML event attribute, the browser sends that event to the server, which raises it on the page it renders, so the same handler runs as on the desktop, and the page is answered in place as after a command:

- **Sent:** `Tapped`, `DoubleTapped`, `ContextRequested` (a right click), `KeyUp`, `PointerEntered` and `PointerExited`, each with Avalonia's arguments (`GetPosition`, `KeyModifiers`, `Pointer.Type`, `Key`). A tap, a context request and a key are raised on the element under the pointer (or the focused one, for a key), which is their `e.Source`, and bubble up to the parents' handlers, as on the desktop. `EffectiveViewportChanged` is raised with what the browser shows, when the element first shows and as it scrolls into or out of view, a tenth of it at a time; the server's own layout never raises it. Drag and drop: `DragDrop.DoDragDropAsync` started from a `PointerPressed` handler and dropped on an element with `DragDrop.AllowDrop` posts once, on the drop, with the data the handler gave the drag; `DragEnter`, `DragOver` and `DragLeave` handlers run as the pointer moves onto another target and off it, one post per change of target. Gestures: `Holding` is posted as Avalonia's gesture recognizes it, a press held 300 ms without leaving 4 px (a mouse's only where `IsHoldWithMouseEnabled`), its release raising `Completed` and `RightTapped` instead of a tap; a `RefreshContainer`'s `RefreshRequested` is posted when a finger pulls its content past 80 px from the edge, the browser's own pull to reload kept off it; a `SwipeGestureRecognizer`'s swipe is posted once as it is let go, its `SwipeGesture` steps raised before `SwipeGestureEnded`, so what a swipe removes is removed, but what the steps move does not follow the pointer during the swipe, warning `AIOROS105`. A `RepeatButton` held down is pressed again after its `Delay` and every `Interval`, one post at a time.
- **Not sent:** continuous events, such as `PointerMoved` and `PointerWheelChanged`, which would cost one round trip per move: show such effects with styles (`:pointerover`, transitions) or `a:Web` motion, which run in the browser. `KeyDown` is not sent either: bind keys with `KeyBinding`s, which the web runs, or handle `KeyUp`. Neither are focus changes, `PointerReleased` and a `PointerPressed` that starts no drag: handle `Tapped`, or give a button a `Command`.

The build finds the controls a handler is subscribed on: an element of the page's XAML (an event attribute, or a C# subscription on its `x:Name`), the page or control itself (`this`, `AddHandler`), or the elements a `foreach` over `this.GetLogicalDescendants()` picks with `OfType<T>()` and `Classes.Contains("name")`. A handler subscribed on a control it cannot name, such as one the code creates, does not run on the web, and warning `AIOROS067` says so at the subscription. Warning `AIOROS066` points at every handler of an event the web does not send, with the reason; a handler that is desktop-only on purpose (a shortcut that moves the focus, which the browser keeps for its own find) acknowledges it with `#pragma warning disable AIOROS066` around the subscription. What a handler changes on its controls, such as a class it adds or a `Canvas.Left` it sets, is kept across the next posts, sealed in the page, so a section revealed once stays revealed. A page whose code handles none of these events loads nothing more.

Two calls of a page's code that move the focus or the scroll are followed as HTML and CSS state them: a named control (or the page itself) focused as the page loads, in a `Loaded` or `AttachedToVisualTree` handler or their overrides (`Composer.Loaded += (_, _) => Composer.Focus()`), is written with `autofocus`, which the browser honors on a page it loads and the navigation script on a page it shows anew; and `ScrollToEnd()` on a named `ScrollViewer`, wherever the code calls it, makes the viewer follow its end as `a:Web.FollowsEnd` does, so a chat opens at its newest message and stays there as messages arrive. What the code brings into view, `BringIntoView` on an element or `ScrollIntoView` on a list, wherever it calls it, is brought into the browser's own view by Avalonia's least scroll, and a list scrolls its selected item into view as Avalonia's `AutoScrollToSelectedItem` does. Any other such call, a focus a handler gives once the page is shown, `ScrollToHome`, or a call on a control the build cannot name, does not run in the browser, and warning `AIOROS069` says so at the call.

A `MenuItem` whose `Click` the page's code handles posts its press as a button does, and the server raises its `Click`, so `File › Open` with `Click="OnOpen"` runs `OnOpen` on the web as well. What only the desktop has is reported by warning `AIOROS071` at the call or the element: the storage provider's file dialogs (a `FilePicker` lets the visitor choose a file the post sends; there is no save dialog), `Animation.RunAsync` (declare the motion in XAML, which the browser plays), a second `Window`, the desktop lifetime's `Shutdown`, a `TrayIcon`, a `DispatcherTimer` in a page's code (keep what changes in the model of a page marked `a:Web.Live`) and a read of the clipboard; a `NativeMenuItem`'s `Click` is warning `AIOROS066`. Text the page's code copies (`TopLevel.Clipboard.SetTextAsync`) is copied to the visitor's clipboard. A stream binding (`{Binding Feed^}`) is written once with the value the stream holds, warning `AIOROS093`, unless the page is marked `a:Web.Live`, whose connection pushes each value the stream gives, and Avalonia's `OnFormFactor` is answered for each visitor's device, read from the browser, with a plan per form factor (information `AIOROS092`); Avalonia's `OnPlatform` is chosen by the server's operating system, warning `AIOROS030` at each use: use `a:OnPlatform`'s `Web` value. A scroll viewer's `Offset` set in code is `AIOROS069`: bind it to the model, which the web follows. A handler of a field's change (`IsCheckedChanged`, `ValueChanged`, `SelectionChanged`, `TextChanged`) runs on the server as the field posts, and a theme it sets on the application becomes the visitor's. An input method a control of the app's overrides (`OnPointerPressed`, `OnKeyDown`) is `AIOROS072`, since the browser sends input to handlers only; a page transition of the app's own is `AIOROS073`, played as a cross-fade: compose Avalonia's transitions instead.

## Lists

Bind an `ItemsControl`, `ListBox`, `TabControl` or data grid to a collection as usual. Fields and buttons inside a list item are tied to that item by a key: `a:Web.ItemKey` on the list if you set one, otherwise the item's `Id`, otherwise the item itself when it is a text or a number.

If the list changed since the page was written, for example because someone else deleted a row, the post is refused instead of acting on the wrong item. The page reloads and offers back what the visitor typed.

Items without any identity can only be counted. The build warns about those lists, and setting `a:Web.ItemKey` fixes it.

## Navigation

Links are written with `HyperlinkButton` and its `NavigateUri`, or with `a:Web.Href` on any control. The script fetches the new page and swaps in what changed. A link written with `a:Web.Href` is marked when it points to the current page, so a `:current` style can highlight it.

From a view model, take `INavigator` (namespace `Aioros.Navigation`) through the constructor and go to a path with `GoToAsync`:

```csharp
using Aioros.Navigation;

public sealed partial class NewIssueViewModel(INavigator navigator) : ObservableObject
{
    [RelayCommand]
    private async Task SaveAsync() => await navigator.GoToAsync("/issues");
}
```

A relative path (`edit`, `?page=2`) resolves against the current page. `GoToAsync` is shorthand for `NavigateAsync(new NavigationRequest(path), cancellationToken)`.

## Styles and themes

Styles are Avalonia styles: selectors, classes, control themes, `:pointerover`, transitions and animations. You write them once in XAML, and the framework writes the equivalent CSS for the web.

```xml
<Style Selector="Border.nav:pointerover">
  <Setter Property="Background" Value="#14808080" />
</Style>
```

Light and dark themes come from your theme's resources. A link to `/theme/toggle` switches them. The setting `Aioros:Theme` chooses the default: `light`, `dark` or `system`. Without it, the web starts in the theme `App.axaml` asks for with `RequestedThemeVariant` (`Dark` or `Light`), as the desktop does, and in `light` when it asks for none.

For a full design system, [Aioros.Cosmo](https://github.com/singularengine/aioros-cosmo) provides components and themes, and [Aioros.Pictor](https://github.com/singularengine/aioros-pictor) provides charts.

## Hints for the web

The XAML namespace `https://aioros.dev` adds hints that apply on the web and are ignored on the desktop. These are the ones you will use first:

| Hint | What it does |
| --- | --- |
| `a:Web.Href` | Makes any control a link |
| `a:Web.StackBelow` | Stacks a grid's columns below a width in pixels |
| `a:Web.HideBelow`, `a:Web.HideAbove` | Hides a control by viewport width |
| `a:Web.Delay` | Posts a text box a moment after the user stops typing |
| `a:Web.Live` | Keeps the page up to date as data changes |
| `a:Web.ItemKey` | Names what identifies a list's items |

When the behavior must differ by platform, `OnPlatform` accepts a `Web` value.

## Services and server functions

Services are registered on `builder.Services`, as in any ASP.NET Core app. A page's view models live in one scope per request on the web and one per page on the desktop.

A service that must always run on the server, because it touches the database or holds a secret, is a server function: an interface the view models take in their constructor, and an implementation registered with `builder.AddServerFunction<IOrderFunctions, OrderFunctions>("orders")`. On the website and in the desktop app with its server in process, the interface calls the implementation directly. In the installed client, a generated HTTP client implements the same interface, so the view models do not change. Where the interface, the implementation and its registration go is the subject of [client and server code](#client-and-server-code).

Every server function is a public HTTP endpoint (`POST /_sf/{group}/{function}`): the installed app needs it, so anyone who finds the route can call it. Who may call each function is `[Authorize]` on its implementation, as on a controller action, or `[AllowAnonymous]` when anyone may, signed in or not:

```csharp
[Authorize]
public sealed class IssueFunctions(Store store) : IIssueFunctions
{
    [AllowAnonymous]
    public Task<IssueRow[]> ListAsync() => store.ListAsync();

    public Task SaveAsync(IssueChanges changes) => store.SaveAsync(changes);
}
```

The attribute can sit on the method, its class or its interface. A function with neither is open to anyone, and the build reports it (`AIOROS046`, whose code fix adds `[Authorize]`): an error in every app ([what the build checks](#what-the-build-checks-on-the-boundary)), since every route is public HTTP and an installed client shows every route. An app-wide `FallbackPolicy` (`AddAuthorization(options => options.FallbackPolicy = ...)`) also guards a function without a rule, answering `401` or `403`, as it guards an ASP.NET Core endpoint without one, and never a function with `[AllowAnonymous]`; the build cannot see the policy, so the warning stays until the function says which it is. The rule holds on every path: a call from a page's command on the website is checked against the request's user exactly as a call from the installed app, and is refused with the same exceptions. A page loader is reached over HTTP too (`/_data`), so one without `[Authorize]`, on it, its page or a layout, or a folder convention, serves its data to anyone: every loader is a public HTTP endpoint, a desktop-only page's included (`AIOROS057`), since the installed client reads its data there. A page with `[AllowAnonymous]` under a layout whose loader requires a user still runs that layout's loader and shows its data to anonymous visitors, so keep data only signed-in users may see out of a layout that public pages share. The not-found page, the error page and the desktop-only stand-in follow their own rules and their layouts' wherever an answer falls back on them: refused, `/_data` for an unknown path answers `401` or `403` as the HTML route does, and elsewhere the answer keeps its status without that page, its loaders never run. To the folder conventions of `MapAioros(pages => ...)` they are pages at `/`: with `AuthorizeFolder("/")`, an anonymous visitor to an unknown address gets the sign-in redirect, as on a protected page, so the address reveals nothing and no layout data leaks, and `AllowAnonymousToFolder("/")` opens them; `AuthorizePage("/")` names the home page only. A convention that opens a page to anonymous visitors lifts the page's own rules too, as in Razor Pages, so each page whose own `[Authorize]` an `AllowAnonymousToFolder` or `AllowAnonymousToPage` lifts is reported once at startup, a warning in the `Aioros.Pages.Access` category naming the convention, the page and the rules: the conventions are code run in `MapAioros`, so only the composed app knows which pages they cover. Any `[AllowAnonymous]` opens a function, as in ASP.NET Core, so an `[Authorize]` it cancels from farther away (the class over the method, the interface over the implementation) or beside it is reported (`AIOROS056`). Access attributes are read as ASP.NET Core reads them: an `[Authorize]` inherited from a base class or an overridden method counts, and so does an attribute deriving from `AuthorizeAttribute` or `AllowAnonymousAttribute` (any `IAuthorizeData` or `IAllowAnonymous`). The build writes each rule's roles and policy into the app, so a rule whose roles or policy it cannot read, an attribute compiled into another assembly or whose constructor computes them, stops the build (`AIOROS058`) rather than leaving the page or the function open; an attribute from another assembly is read when `Policy`, `Roles` and `AuthenticationSchemes` are all named where it is applied. A loader's rule can also sit on its load method, combined with its class's as ASP.NET Core combines a controller's and an action's; an access attribute anywhere the build never reads one (a loader's other members, a page model's members, a function class's members that implement no function) is an error (`AIOROS059`), so none is silently ignored. A rule's `AuthenticationSchemes` are kept: a page, its `/_data` and a function whose rule names `Bearer` authenticate the caller with that scheme alone, as ASP.NET Core's policy evaluator does, so a cookie sign-in does not satisfy it.

## Live pages

Set `a:Web.Live="True"` on a page, and the server pushes changes over Server-Sent Events as its data changes. Only the loaders that read the changed data run again, and only what changed is sent.

A view model kept through `Receive` is changed on the thread its page is rendered on, the engine's when the engine renders it, as on the desktop's one UI thread, so the same code is safe for any number of visitors. Do not invalidate data from a loader or from `Receive` (a server function without `[Invalidates]`, or one that invalidates what the page reads): the refresh it would wake would load the page and invalidate again, without end. Such an invalidation still marks the data stale, wakes no live page, and is logged once as `LoadInvalidated`, naming the page; call the function from a command instead, or give it an empty `[Invalidates]` when it changes nothing the pages read.

To know who has a live page open, as for presence in a chat, subscribe to `LivePageOpened` and `LivePageClosed` (namespace `Aioros.Pages`) on `IEventBus`: each carries the page's path, the view model that visitor's page holds (the same instance in both) and the request's `User`, so a hosted service can track `room.Me` while the page is open and drop it when it closes. A browser announces its page when its live stream connects and closes it when the stream ends (the tab closed, the visitor gone elsewhere). An installed app announces it on the server as its live stream opens and closes, with the signed-in user and no model: that view model lives in the app's process. The desktop window announces the live page it shows, in its own process and with no user, and closes it when it leaves for another page or the window closes.

## The desktop

`dotnet run -- --desktop` opens the same app in a native window. The XAML runs natively, with no browser and no translation, and the pages, view models and services are the ones the web uses. `--path=` opens it at a page other than `/`, with its parameters and query as the address bar would carry them: `dotnet run -- --desktop --path=/place/saltglass-lagoon` runs that route's loader with `id` = `saltglass-lagoon`, as a visit to that address does on the web.

`aioros build --installer` builds an installer for it in one of two shapes. Without `--server`, the desktop app runs your server in process, as `dotnet run -- --desktop` does, and ships your configuration. With `--server=https://your.site`, it builds the installed client, which works against your website and is compiled without your server code: see [client and server code](#client-and-server-code).

Every installed app takes its own folder (`AppContext.BaseDirectory`) as its content root, whatever directory it was started from, so a desktop launcher, a terminal in another folder or an AppImage finds the settings files beside it.

Where the right behavior depends on the platform and on your app, such as a real file path or a very large file, the framework does not guess. It gives you `OnPlatform` to branch.

## Client and server code

One project holds your app, and the same view models run on the website and on the desktop. The installed client, though, runs on every user's machine, where anyone can read and decompile its files, so it is built without your server code. The build tells the two apart by file names and project references, never by code inside a file, and every Aioros app is written this way, a website alone included: the server's code lives in server files from the first one, so any app can ship a client installer, and the build fails where client code reaches the server's.

### What runs where

| | Website | Desktop with its server in process | Installed client |
| --- | --- | --- | --- |
| Started by | `dotnet run`, `aioros start` | `dotnet run -- --desktop`, `aioros build --installer` | `aioros build --installer --server=https://your.site` |
| Role (`AiorosRole`) | `Server` | `InProcess` | `Client` |
| Server code | Compiled, runs | Compiled, runs | Not compiled |
| `Page.Loader.cs` | Runs on the server | Runs in the app | Runs on the server, through `/_data` |
| Server functions | Called in process | Called in process | Called on the server, through `/_sf` |
| `Page.Client.Loader.cs` | Never runs | Runs in the app | Runs in the app, on the user's machine |
| Settings it ships | Every `appsettings*.json` | Every `appsettings*.json` | `appsettings.Client.json` only |

The website and the desktop with its server in process compile every file, but the conventions hold in every build: a server function's implementation in client code, a server registration in `Program.Server.cs`'s place, or a server-only library in a view model fails the website's build as it would the installer's. A client build refuses to start in process or as the website, since it holds no server code: to run it in `Development`, set `Aioros:Server` to your website's address.

### Three kinds of code

- **Contracts** are the public API between the two: each server function's interface and the records it takes and returns, and each loader's data record. They compile into both, and every `/_sf` route they describe is public HTTP. Keep them beside the model, or in a contracts project that both the app and the backend reference without the server mark.
- **Client code** is every file that is not a server file: pages, view models, `Program.cs`, client loaders. It runs on the user's machine and reaches the server only through a server function or a loader's data. It never names a `DbContext`, an entity or another backend type.
- **Server code** is the server files and the server references, which the client build leaves out. Every server function's implementation lives there (`AIOROS060`):
  - every `*.Loader.cs` except `*.Client.Loader.cs`;
  - every `*.Server.cs`, and everything under the project's `Server/` folder, C# or not: JSON, keys, seed data and `.resx` resources with their satellites stay out too, and the publish fails if any of their content reaches the client under another name;
  - these names match in any case (`server/`, `*.server.cs`), so a file system that ignores case cannot hide one;
  - `Program.Server.cs`, which implements the generated server entry point;
  - every `ProjectReference` or `PackageReference` marked `Aioros="Server"`, with every package it brings, its transitive ones included, unless client code references the same package itself.

What only the server registers goes in the generated server entry point, and `AIOROS048` reports it anywhere else: `AddServerFunction`, `builder.Server(...)`, `AddDbContext` and its pool and factory forms, `AddAuthentication`, `AddAuthorization`, Identity (`AddIdentity`, `AddIdentityCore`, `AddDefaultIdentity`, `AddIdentityApiEndpoints`, `AddEntityFrameworkStores`), `AddDataProtection`, and the endpoints that answer requests (`Map`, `MapGet`, `MapPost`, `MapPut`, `MapDelete`, `MapPatch`, `MapMethods`, `MapFallback`, `MapControllers` and its routes, `MapHub`, `MapIdentityApi`), with the request pipeline's branches and terminal middleware (`app.Map`, `MapWhen`, `Run`, and an `app.Use` lambda that never calls its `next`), and a method of a package or project the app references that takes an `IEndpointRouteBuilder` or returns an endpoint convention builder, as a library's `MapReports(this IEndpointRouteBuilder endpoints)` does. The build reads calls, so two shapes stay out of its sight: an `app.Use` given a method or a delegate rather than a lambda, whose body the call does not show, and a library method that takes a `WebApplication` or an `IApplicationBuilder` and maps endpoints inside, since an analyzer cannot read a referenced method's body; put those in `Program.Server.cs` too, or reference such a library `Aioros="Server"`, so that `AIOROS049` reports any call from client code. It goes in the partial methods `AiorosApplication.Server(WebApplicationBuilder builder)` and `Server(WebApplication app)`, which you implement in `Program.Server.cs`. A server function's interface is registered with `AddServerFunction` and nothing else: registering it again, with `AddScoped<IOrders, ClientOrders>()`, an instance or a factory whose class or body is client code, is `AIOROS060` at that registration, since the endpoint and the in-process callers resolve the interface and so run the last registration's body. A factory written in a server file whose result is typed only as the interface is not followed. The host calls `Server(builder)` at the end of `CreateBuilder` and `Server(app)` in `MapAioros`, on the website and in the desktop app with its server in process, never in the installed client, which registers each function's HTTP client itself. `Program.cs` keeps only what every host runs.

Mark the backend project and let it bring its own packages: marking only the backend is enough, and Entity Framework, a database driver and its native libraries stay out of the client with it. A package or a project the app references that brings one of the server-only libraries below, a direct `PackageReference` to Entity Framework Core or a helper project that wraps it included, is `AIOROS063` unless it is marked: the build walks the package graph and names the path, `HelperLib > Microsoft.EntityFrameworkCore.InMemory`, even when client code names only the helper's own types. Mark the first reference of that path `Aioros="Server"` when only the server uses it.

The well-known server-only libraries are server-only by name too, however the app references them: Entity Framework Core, `Microsoft.Data.SqlClient`, `Microsoft.Data.Sqlite`, Npgsql, MySqlConnector, Dapper, ASP.NET Core Identity's stores and managers, and Data Protection. Client code that uses one is `AIOROS061`, which names the library and says to move the code into a server file. A desktop client that really keeps a local database, such as SQLite for offline data, marks that package for the client, and the packages it brings may then be used in client code too:

```xml
<PackageReference Include="Microsoft.EntityFrameworkCore.Sqlite" Aioros="Client" />
```

As Next.js's `server-only` package and Remix's `.server` modules make a server-only module a build error in client code, the list makes these libraries server-only without a mark; the `Aioros="Client"` mark is the explicit exception, one package at a time.

### An example

A shop whose orders live in a database. Its solution has three projects:

```
Shop.Contracts/Orders.cs                  IOrderFunctions, OrderRow: the public API
Shop.Data/ShopDb.cs                       the DbContext and its entities (EF Core)
Shop/Shop.csproj                          references both
Shop/Program.cs                           what every host runs
Shop/Program.Server.cs                    what only the server registers
Shop/Server/OrderFunctions.cs             the functions' implementation
Shop/Server/MigrateOnStart.cs             asynchronous startup work
Shop/Models/OrdersModel.cs                the view model
Shop/Pages/orders/Page.axaml              a page the web and the desktop show
Shop/Pages/orders/Page.Loader.cs          its loader, on the server
Shop/Pages/workstation/Page.axaml         a page only the desktop shows
Shop/Pages/workstation/Page.Client.Loader.cs  its loader, on the user's machine
```

The app references the contracts plainly and the backend with the server mark. `<AiorosServer>` names the server the installed client calls; an app can also pass it only through `aioros build --installer --server=`:

```xml
<PropertyGroup>
  <AiorosServer>https://shop.example</AiorosServer>
</PropertyGroup>
<ItemGroup>
  <ProjectReference Include="../Shop.Contracts/Shop.Contracts.csproj" Aioros="Contract" />
  <ProjectReference Include="../Shop.Data/Shop.Data.csproj" Aioros="Server" />
</ItemGroup>
```

`Aioros="Contract"` is optional: it requires every server function's interface to live in that project. The contracts are plain C#, with records holding only what the client needs:

```csharp
namespace Shop.Contracts;

public sealed record OrderRow(int Id, string Customer, decimal Total);

public interface IOrderFunctions
{
    Task<OrderRow[]> ListAsync();

    Task CancelAsync(int id);
}
```

The implementation is server code, so it may use the `DbContext`. It maps each entity to the record and states who may call it:

```csharp
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Shop.Contracts;
using Shop.Data;

namespace Shop.Server;

[Authorize]
public sealed class OrderFunctions(ShopDb db) : IOrderFunctions
{
    public Task<OrderRow[]> ListAsync() =>
        db.Orders.Select(order => new OrderRow(order.Id, order.Customer.Name, order.Total)).ToArrayAsync();

    [Authorize(Roles = "admin")]
    public async Task CancelAsync(int id) => await db.Orders.Where(order => order.Id == id).ExecuteDeleteAsync();
}
```

`Program.Server.cs` registers the server's side:

```csharp
using Microsoft.EntityFrameworkCore;
using Shop.Contracts;
using Shop.Data;
using Shop.Server;

static partial class AiorosApplication
{
    static partial void Server(WebApplicationBuilder builder)
    {
        builder.Services.AddDbContext<ShopDb>(options => options.UseNpgsql(builder.Configuration.GetConnectionString("Shop")));
        builder.Services.AddHostedService<MigrateOnStart>();
        builder.AddServerFunction<IOrderFunctions, OrderFunctions>("orders");
    }

    static partial void Server(WebApplication app) => app.MapGet("/health/db", (ShopDb db) => db.Database.CanConnectAsync());
}
```

A partial method that may be left out must return `void`, so `Server(app)` cannot be awaited. Asynchronous startup work, such as migrating or seeding a database, goes in a hosted service registered in `Server(builder)`, whose `StartAsync` the host awaits before the server takes requests:

```csharp
using Microsoft.EntityFrameworkCore;
using Shop.Data;

namespace Shop.Server;

public sealed class MigrateOnStart(IServiceScopeFactory scopes) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ShopDb>().Database.MigrateAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
```

The loader is server code too. Its data record is a contract, so it lives beside the model, where the client can compile it:

```csharp
using Aioros.Pages;
using Microsoft.AspNetCore.Authorization;
using Shop.Contracts;
using Shop.Models;

namespace Shop.Pages.Orders;

[Authorize]
public sealed class OrdersLoader(IOrderFunctions orders)
{
    public async Task<LoaderResult<OrdersData>> LoadAsync() => LoaderResult.With(new OrdersData(await orders.ListAsync()), "Orders");
}
```

The view model is client code. It knows only the contracts, so it runs unchanged on the website, where the call stays in process, and in the installed client, where it goes over `/_sf`:

```csharp
using CommunityToolkit.Mvvm.Input;
using Shop.Contracts;

namespace Shop.Models;

public sealed record OrdersData(OrderRow[] Rows);

public sealed partial class OrdersModel(OrdersData data, IOrderFunctions orders)
{
    public OrderRow[] Rows { get; } = data.Rows;

    [RelayCommand]
    private Task CancelAsync(int id) => orders.CancelAsync(id);
}
```

### Desktop-only pages

A page that only the desktop shows (`a:Page.Platforms="Desktop"`) often reads the user's own machine: a keychain, local repositories, a local CLI. The server cannot see any of that, so name its loader `Page.Client.Loader.cs` instead of `Page.Loader.cs`. A client loader is client code: it compiles into the installed client and runs in the app's own process in every desktop role, so the installed client never asks `/_data` for it and the server never runs it. It may use whatever the machine offers, but not server code; for what the server holds, it calls a server function.

```csharp
using Aioros.Pages;
using Shop.Models;

namespace Shop.Pages.Workstation;

public sealed class WorkstationLoader
{
    public LoaderResult<Workstation> Load() => LoaderResult.With(new Workstation(Environment.MachineName, Environment.UserName), "This computer");
}
```

Every other loader stays on the server, so the secure choice is the default. A client loader sits only beside a page the web never renders: not beside a page the web also renders, nor a layout or a view, which web pages share (`AIOROS054`). And a desktop-only page has one loader, a client or a server one, not both (`AIOROS055`). `aioros mcp`'s `scaffold` writes one with `desktop: true` and `loader: true`.

### The client's settings and files

The installed client ships one settings file, `appsettings.Client.json`, read from the app's folder, with the environment's variables and the command line above it. Every user can read it, so it holds only what is safe to publish, such as a feature flag or a public endpoint. Your other `appsettings*.json` files and `secrets.json` stay out of the installer, and the symbols (`.pdb`) are kept in `.aioros/installer/symbols`, to read crash reports. Connection strings, keys and passwords stay on the server, reached through a server function.

A relative path resolves against the process's working directory, not against the content root, and the working directory of an installed app is wherever it was started from. A relative SQLite `Data Source=app.db` therefore opens a different file from a launcher than from a terminal. Build file paths from `builder.Environment.ContentRootPath`, or, for data the app writes, from a per-user folder such as `Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)`, since the install folder may be read-only.

### What the build checks on the boundary

The analyzers report where client code crosses the line in every build, so the editor shows it while the code is written, not only when the installer is built. A client installer's build then checks what it published.

| Diagnostic | What it means | What to do |
| --- | --- | --- |
| `AIOROS045` | A page the precompilation could not compile, because its model redirected or was not found at build time: its first request compiles it, and the engine renders every request if its plan cannot be kept. A warning, or an error with `<AiorosPlanFallback>error</AiorosPlanFallback>` | Make its model build without a signed-in user or a missing record, or accept the first-request compile |
| `AIOROS046` | A server function with neither `[Authorize]` nor `[AllowAnonymous]`, which anyone can call over HTTP. An error in every app; a warning under the transitional `<AiorosClient>false</AiorosClient>` | Add `[Authorize]` (the code fix), or `[AllowAnonymous]` when anyone may call it |
| `AIOROS047` | A client installer's output holds a server settings file, `secrets.json` or a `.pdb`; `appsettings.Client.json` names a secret at any depth; or any published text file, told from a binary by its content whatever its name (JSON, `.js`, Markdown, CSV, PEM, YAML, `.env`, a backup or a file without an extension, in UTF-8 or UTF-16), holds a value in a known secret format as a whole token, JSON escapes decoded, plain or in a base64 run of any length, a `NAME=value` or `name: value` line assigning a password, secret or token, or a URL with a password; or an `AiorosSecretScanAllow` entry names no key, pattern or hash, or a pattern that matches the empty value or needs backtracking. An error; an entry that allows nothing is a warning | Move the secret to the server's settings and reach it through a server function; remove what adds the file back to the output; for a value that is not a secret, `<AiorosSecretScanAllow Include="published/path" Key="Config:Path" />` for a name, `Pattern="..."` matching a password's or a name's whole value, or `Sha256="..."` (the hash the error gives) for a provider's key, one finding per entry (an entry that matches two fails); a private key is never allowed |
| `AIOROS048` | A server registration in client code, which the installed client would carry: `AddServerFunction`, `builder.Server(...)`, a `DbContext`, authentication and authorization, Identity, Data Protection, or an endpoint (`MapGet`, `MapPost`, controllers, hubs; see [the list](#three-kinds-of-code)). An error in every app; a warning under the transitional `<AiorosClient>false</AiorosClient>` | Move it into `AiorosApplication.Server(builder)` or `Server(app)` in `Program.Server.cs` |
| `AIOROS049` | Client code uses a type or member declared only in a server file, or a type of an assembly only a server reference brings: it does not exist in the installed client. An error in every app; a warning under the transitional `<AiorosClient>false</AiorosClient>` | Call it through a server function, or move the code into a server file |
| `AIOROS050` | A client reference depends on a reference marked `Aioros="Server"`, so the installed client would still carry it. An error in every app; a warning under the transitional `<AiorosClient>false</AiorosClient>` | Mark that reference `Aioros="Server"` too, or remove its dependency on the server project |
| `AIOROS051` | A client installer's publish holds a library only the server references bring, a type compiled from a server file, a file of the `Server/` folder, a file with the content of one under another name (a link, a renaming copy), or a resource built from one, satellites included; or it is published as a single file, which the check cannot read; or an `AiorosServerContentAllow` entry names no `Source`. An error; an entry that allows nothing is a warning | Read the reference or the file it names, and remove what brings the server's code into the client; for a client file that is legitimately the same as a server file, `<AiorosServerContentAllow Include="published/path" Source="Server/file" />`, one file at a time |
| `AIOROS052` | A server function whose interface is declared in server code, or which takes or returns a server-only type, a type of a known server-only library, or an entity a server `DbContext` maps (itself or inside a record). An error in every app; a warning under the transitional `<AiorosClient>false</AiorosClient>` | Move the interface to client code or the contracts project, and return a record with only what the client needs |
| `AIOROS053` | A server function's interface outside the project marked `Aioros="Contract"`. An error | Move the interface into the contracts project |
| `AIOROS054` | A client loader beside a page the web also renders, a layout or a view. An error | Mark the page `a:Page.Platforms="Desktop"`, or rename the file `Page.Loader.cs` (`Layout.Loader.cs` for a layout) to load on the server |
| `AIOROS055` | A page the web never renders with both a client loader and a server loader. An error | Keep `Page.Client.Loader.cs` and call a server function for what the server holds, or keep `Page.Loader.cs` alone |
| `AIOROS056` | A server function's `[Authorize]` that an `[AllowAnonymous]` farther away or on the same member cancels (the class over the method, the interface or its method over the implementation, a base class over its derived class), so anyone can call it. A warning | Remove that `[AllowAnonymous]` and put it on the methods anyone may call, or remove the `[Authorize]` |
| `AIOROS057` | The server loader of a page the web never renders without an access rule, its own, inherited or derived: `/_data` still serves it to anyone. The build cannot see a folder convention in `MapAioros`, so a loader one protects is reported too. A warning | Add `[Authorize]` to the loader, or `[AllowAnonymous]` if anyone may read its data |
| `AIOROS058` | An access attribute whose roles or policy the build cannot read: one deriving from `AuthorizeAttribute` compiled into another assembly without `Policy`, `Roles` and `AuthenticationSchemes` all named where it is applied, one whose constructor does more than assign constants or its arguments to them, or one implementing `IAuthorizeData` itself. An error, so the page or function is never built open; with it suppressed, the website refuses to start rather than serve under a weaker rule | Set the roles and policy with constants, in the attribute's constructor or where it is applied, or use `[Authorize]` itself |
| `AIOROS059` | An access attribute where the build never reads one: on a loader's member other than its load method, on a page, layout or view model's member, on a server function class's member that implements no function, or on an interface member that is no function, and on a local function or a lambda in their bodies. An error, so no rule is silently ignored | Move it to the loader's class or load method, the model's class, or the function's implementation, class or interface |
| `AIOROS060` | A server function whose implementation is client code, so the installed client would carry its body: declared outside `Server/` and `*.Server.cs`, or in a reference not marked `Aioros="Server"`, whether `AddServerFunction` names it or another registration of the interface does. An error in every app; a warning under the transitional `<AiorosClient>false</AiorosClient>` | Move the class under `Server/` or into a `*.Server.cs` file, or into a project referenced with `Aioros="Server"` |
| `AIOROS061` | Client code uses a known server-only library: Entity Framework Core, `Microsoft.Data.SqlClient`, `Microsoft.Data.Sqlite`, Npgsql, MySqlConnector, Dapper, ASP.NET Core Identity's stores and managers, or Data Protection. An error in every app; a warning under the transitional `<AiorosClient>false</AiorosClient>` | Move the code into a server file and reach it through a server function; for a database the installed client really keeps locally, mark the package `Aioros="Client"` |
| `AIOROS062` | The project sets `<AiorosClient>false</AiorosClient>`, which lowers the boundary's errors to warnings while an app moves and will be removed at the beta. A warning | Fix the warnings it lowers, then remove the property |
| `AIOROS063` | A package or project the app references, directly or through another, brings a known server-only library into the installed client; it names the library and the path of references. An error in every app; a warning under the transitional `<AiorosClient>false</AiorosClient>` | Mark the first reference of the path `Aioros="Server"` when only the server uses it, or `Aioros="Client"` when the installed client really keeps a local database |

`AIOROS046`, `AIOROS048`, `AIOROS049`, `AIOROS050`, `AIOROS052`, `AIOROS060`, `AIOROS061` and `AIOROS063` are errors in every app, a website alone included, in every build, the editor's included. `<AiorosClient>false</AiorosClient>` lowers them to warnings for the time of a migration; it is transitional, the build reports it (`AIOROS062`), and it will be removed at the beta. `AIOROS051` and `AIOROS058` stay errors whatever it says. To move an existing app, follow [Moving an app to the client and server split](client-server-migration.md).

## What the build checks

The compiler catches what would otherwise show up in production. Each diagnostic has an `AIOROS` code, and the message says what to change. For example:

| Diagnostic | What it reports |
| --- | --- |
| `AIOROS010` | A page that cannot become a render plan: one error for each reason, each with its XAML element, so every miss of a page shows at once. Reported when `aioros build` precompiles the pages, and in development by the warm-up's log as the app starts (the same text, under `PlanMisses`), not by `dotnet build`: a miss is only known once Avalonia writes the page from the model its loader returns, and `dotnet build` compiles the app without running its startup and loaders, which the editor's and `dotnet watch`'s builds must not do |
| `AIOROS012` | A page view model registered as a singleton, which would be shared between users |
| `AIOROS013` | Static mutable state in a view model |
| `AIOROS014` | A process-wide messenger or service locator |
| `AIOROS024` | `[Cached]` on a loader that reads the user or the cookies |
| `AIOROS033` | A list with fields in its items and no identity, warned at build from the page's XAML and again by the warm-up |
| `AIOROS108` | A container query that changes what CSS cannot vary under `@container` (an attribute, a text, the elements a control writes), at the element's XAML place with the query: the web keeps what the page writes at the compile width. Reported by `aioros build` and the warm-up's log, as `AIOROS010` is |
| `AIOROS040` | Page state serialized by hand through `a:Web.State`, which `a:Web.Keep` keeps: a named property the element or its style binds, in any binding, or an attached property of the app (a binding set in code-behind is out of the build's sight) |
| `AIOROS041`, `AIOROS043` | A member in `a:Web.Keep` (or, for `AIOROS041`, in `a:Web.Forget`) that does not exist, or has a type the snapshot cannot hold |
| `AIOROS044` | State of a page's view-model graph the snapshot cannot hold across posts, at its declaration, unless every page that reaches it names it in `a:Web.Forget` |
| `AIOROS106` | Delegates a page's view model stores after it is built (a `Stack<Action>` of undo steps), at their declaration: a closure is not kept across posts, so keep a history of records the model applies, or name the member in `a:Web.Forget` |
| `AIOROS107` | An event handler a page's view model subscribes after it is built (a command's `item.PropertyChanged += ...`), at the `+=`: the web rebuilds the model for every post and does not keep the handler, so subscribe in the constructor, in a handler the constructor attaches to the list's `CollectionChanged`, or let the item call its owner from its own change hook |
| `AIOROS045`–`AIOROS063` | Plan fallbacks, access rules and the client and server boundary: see [their table](#what-the-build-checks-on-the-boundary) |

For how all of this works underneath, read the [architecture](architecture.md).
