# MVVM adapters

Optional packages that map an MVVM toolkit's navigation and lifecycle onto Aioros, so a view model written for that toolkit runs on the web and the desktop with as few changes as possible (principle 15). The core gives them one hook, `IModelLifecycle` (`src/Aioros.Abstractions/Pages/IModelLifecycle.cs`): a scoped service that is told of every view model a page creates. Each adapter finds its toolkit's hooks by shape at build time with a small generator of its own, never by reflection, and reports at build time what exists only between native navigations.

`Aioros.ReactiveUI` (`src/Adapters/Aioros.ReactiveUI`, with its generator in `src/Adapters/Aioros.ReactiveUI.Generators`) maps ReactiveUI 26: `IScreen.Router` navigations go through the page's navigator to the route declared for the routable view model's type, the screens of a page hold its routable view model as their current one, and `WhenActivated` runs once per page (per request on the web, per page shown on the desktop). Prism, Uno.Extensions and MAUI Shell are mapped in [docs/architecture.md](../architecture.md#decisions) only (see "Thin layer over Avalonia").

12 criteria. Each has an identifier and exactly one test.

## Model lifecycle

### MVVM-01: Every created model is reported once before the render

- **Given** a page with a layout whose services hold an `IModelLifecycle`
- **When** the page is requested
- **Then** `CreatedAsync` is called once for each model the page creates, the layout's first, with the page's request, and every call has completed before the page renders
- **When** a command's revalidation creates the page's model again from fresh data while the layout's model receives its data
- **Then** only the new page model is reported; a page whose services hold no `IModelLifecycle` loads as before.

## Reactive command

### REACTIVE-01: Reactive commands are awaited until they end

- **Given** ReactiveUI's own `ReactiveCommand` (the real package), one made with `CreateFromTask` and one with `CreateFromObservable` over a routing state's `Navigate`
- **When** each is run for a post
- **Then** the run ends only when the task has ended or the navigation has been made, and a command whose task faults fails the run with that exception (ENGINE-42 and ENGINE-44 with the real package).

## Reactive navigation

### REACTIVE-02: Router navigations go to the mapped route

- **Given** `AddReactiveRoutes` mapping `SearchViewModel` to `/search` and `AlbumViewModel` to `album => $"/albums/{album.Id}"`, and a page whose view model received the page's `IScreen` from DI
- **When** a command executes `HostScreen.Router.Navigate` with an `AlbumViewModel` of id 7
- **Then** the page's navigator records `/albums/7` (a `303` after the post on the web), and when it executes `NavigateAndReset` with a `SearchViewModel`, then it records `/search`.

### REACTIVE-03: Unmapped view models stay on their router

*Precedent: ReactiveUI's own `RoutingState`, whose `Navigate` only pushes the view model for the `RoutedViewHost` over it to show; Angular's router keeps a component no route names as a child view of its host. Found in the lab's Chorus, whose `RoutedViewHost` in a page navigated to a view model with no route: the web answered `500` and the desktop aborted through ReactiveUI's unobserved exception handler, with no message (the exception was thrown inside the stack's change notification). AIOROSRX002 reports such a navigation at build time.*

- **Given** the same routes
- **When** a command navigates to a routable view model whose type is not mapped
- **Then** the command completes, no navigation is recorded, and the router's current view model is that view model, as ReactiveUI's `RoutedViewHost` shows it in the page (the web shows it in the answer to that post).

### REACTIVE-09: NavigateBack goes back to the page the visitor came from

*Precedent: ReactiveUI's `RoutingState.NavigateBack`, which can execute only with a view model under the current one and shows it; a browser's back button, and Rails's `redirect_back` and Laravel's `back()`, which go to the page the request came from (its `Referer`). Found in the lab's Chorus, whose piece page's Back button was disabled on both targets, since the page's routing state held the page's view model alone.*

- **Given** a page whose routable view model's screen is the page's, loaded by a request whose `Referrer` is `/store`
- **When** the page loads
- **Then** its router's `NavigateBack` can execute, its current view model is the page's, and no navigation is recorded
- **When** `NavigateBack` executes
- **Then** the page's navigator records `/store` as a navigation back (`RequestedBack`)
- **When** the same page loads by a request without a referrer
- **Then** `NavigateBack` cannot execute and the router holds the page's view model alone (REACTIVE-05).

### REACTIVE-05: Screens hold the page view model

- **Given** a layout view model that is an `IScreen` with its own `RoutingState` and a page view model that is routable
- **When** the page loads
- **Then** the layout's `Router.NavigationStack` holds the page's view model alone, so `CurrentViewModel` is the page's as `RoutedViewHost` would show it, and no navigation is recorded; when the layout's own `Router.Navigate` then executes with a mapped view model, the navigation is recorded as one from the page's `IScreen`.

## Reactive desktop

### REACTIVE-04: Commands move the desktop page stack

- **Given** the desktop target showing a page whose view model is routable and activatable, with a button bound to a `ReactiveCommand` that executes `HostScreen.Router.Navigate` with an `AlbumViewModel` of id 7
- **When** the button is clicked
- **Then** the desktop navigator moves its page stack to `/albums/7` and shows that page, and the view model of the page it left was activated once while shown and has been deactivated (activation per page shown on the desktop).

### REACTIVE-10: NavigateBack pops the desktop window's history

- **Given** the desktop target showing `/shelf`, whose button navigates to an `AlbumViewModel` of id 7 whose view model's Back is its screen's `Router.NavigateBack`
- **When** the button is clicked and then the album page's Back is clicked
- **Then** the window shows `/shelf` again, as its back navigation (its history is empty again, and the album page's request named `/shelf` as its referrer).

## Reactive activation

### REACTIVE-06: View models activate once per page

- **Given** a page view model that is an `IActivatableViewModel` with a `WhenActivated` block
- **When** the page loads
- **Then** the block runs once, before the page renders
- **When** the scope the page's models came from ends (after the response on the web, when the page is left on the desktop)
- **Then** what the block registered is disposed
- **When** the page loads again in a new scope
- **Then** the block runs again.

## Setup

### REACTIVE-07: View models are found by their shape

- **Given** an app's classes
- **When** the app is built with the adapter's generator
- **Then** it emits `Aioros.Generated.AiorosReactiveViewModels.All`, which handles by type, without reflection, every class that has an `Activator` of type `ViewModelActivator`, a `Router` of type `RoutingState`, or implements `IRoutableViewModel`, a derived class before its base, and handles no other class; and an `AddReactiveRoutes(Action<ReactiveRoutes>)` extension on `IServiceCollection` that registers the adapter with that table; a project that does not reference ReactiveUI gets nothing.

## Plain

### REACTIVE-08: Interactions no code of the app handles are reported

*Precedent: ReactiveUI's `UnhandledInteractionException`, thrown when an interaction has no handler; a page's code-behind runs on the web (its discrete events are posted to the engine), and ENGINE-800 answers a handler that reveals a part of the page and awaits its buttons. Found in the lab's Chorus, whose `ConfirmClear`, handled by its page's code-behind, was reported as handled by a native view only.*

- **Given** a class with `Interaction<TInput, TOutput>` properties and a field that are not private (a view can only handle what it can see), one of which a view's code-behind of the same project registers a handler on
- **When** it is built with the adapter's generator
- **Then** the warning `AIOROSRX001` is reported at each member no code of the project registers a handler on (`RegisterHandler`), naming it and its class and saying that only a view of another project would answer it; a member the class itself or the view registers a handler on is not reported, since that handler runs wherever the view model or the page runs.

### REACTIVE-11: Navigations to view models no route maps are reported

- **Given** a project with `AddReactiveRoutes(routes => routes.Map<AlbumViewModel>(...))` and a class that executes `Router.Navigate` with `new AlbumViewModel(...)` and with `new LostViewModel(...)`, and `NavigateAndReset` with `new LostViewModel(...)`
- **When** it is built with the adapter's generator
- **Then** the warning `AIOROSRX002` is reported at each `new LostViewModel(...)`, naming `LostViewModel` and saying that no address shows it (it stays on the router, which the web shows only in the answer to the post that navigated) and to map it with `Map<LostViewModel>(path)`; the navigation to `AlbumViewModel` reports nothing, and a project that maps no view model at all reports nothing.
