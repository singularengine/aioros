using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Pages;

internal static class Diagnostics
{
    public static readonly DiagnosticDescriptor UnknownModel = new(
        "AIOROS001",
        "Unknown view model",
        "{0}: {1}",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor RouteConflict = new(
        "AIOROS002",
        "Two pages resolve to the same route",
        "'{1}' and '{2}' both resolve to the route '{0}'",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor DataWithoutLoader = new(
        "AIOROS004",
        "The view model takes data no loader provides",
        "{0}: the view model '{1}' takes '{2}', which no loader of this page or layout returns; add a loader beside it that returns it",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor LoaderDataNotTaken = new(
        "AIOROS005",
        "The view model does not take its loader's data",
        "{0}: the loader '{1}' returns '{2}', which {3}",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor MisplacedLoader = new(
        "AIOROS006",
        "A loader is not beside its page or layout",
        "'{0}' is a loader, but {1}",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor ClientLoaderOnTheWeb = new(
        "AIOROS054",
        "A client loader is not beside a page the web never renders",
        "'{0}' is a client loader, but {1}, and a client loader runs on the user's machine only; {2}",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor OpenNativeLoader = new(
        "AIOROS057",
        "A desktop-only page's server loader has no access rule",
        "'{0}' loads the data of '{1}', a page the web never renders, yet it answers /_data to anyone who asks, signed in or not, because neither it, its page nor its layouts have an access rule; add [Authorize] to the loader, or [AllowAnonymous] if anyone may read its data (a folder convention in MapAioros protects it too, but the build cannot see one, so state the rule on the loader)",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnreadableAccessRule = new(
        "AIOROS058",
        "An access rule the build cannot read",
        "'{0}' on '{1}' is an access rule the build cannot read, because {2}, and a rule the build cannot read is never taken for no rule; set its policy and roles with constants, in its constructor or where it is applied, or use [Authorize] itself",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor StrayAccessRule = new(
        "AIOROS059",
        "An access rule where it is never applied",
        "'{0}' on '{1}' is never applied, so it protects nothing: access rules are read on a loader's class and its load method, a page model's class, and a server function's implementation, its interface and their methods; move it to one of those",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor ClientAndServerLoader = new(
        "AIOROS055",
        "A page has a client loader and a server loader",
        "'{0}' has the client loader '{1}' and the server loader '{2}'; a page the web never renders loads its data once, so keep Page.Client.Loader.cs and call a server function for what the server holds, or keep Page.Loader.cs alone",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor DeferredData = new(
        "AIOROS007",
        "Loader data is not materialized",
        "The loader '{0}' returns '{1}'{2}, which is evaluated lazily; the data must be materialized (a list or array) because the loader's scope is disposed when it returns, and because it is sent to the installed app",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor AmbiguousReceive = new(
        "AIOROS008",
        "The view model cannot take new data unambiguously",
        "{0}: the view model '{1}' cannot take new '{2}' through Receive: {3}",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnresolvedView = new(
        "AIOROS018",
        "A view cannot be placed",
        "{0}: {1}",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor PerItemLoader = new(
        "AIOROS020",
        "A view in a list loads each item on its own",
        "{0}: {1}",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor Unrepeatable = new(
        "AIOROS021",
        "A view cannot repeat in its list",
        "{0}: {1}",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor ChosenAtRunTime = new(
        "AIOROS022",
        "A view is chosen at run time",
        "{0}",
        "Aioros",
        DiagnosticSeverity.Info,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor CachedUserData = new(
        "AIOROS024",
        "Cached data could depend on the user",
        "{0}",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnboundLoader = new(
        "AIOROS025",
        "A loader's method cannot be called from the request",
        "The loader '{0}' cannot be called: {1}",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor ServerPlatform = new(
        "AIOROS030",
        "Avalonia's OnPlatform renders the server's value on the web",
        "Avalonia's OnPlatform is compiled to OperatingSystem.IsWindows() and its siblings, so its option is chosen by the server's operating system, never the visitor's, so every visitor gets the server's option or Default, as Avalonia's own browser target gives every visitor its Browser option; use a:OnPlatform, which has the same options and a Web value the web renders",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnknownPlatform = new(
        "AIOROS031",
        "Unknown platform",
        "{0}: a:Page.Platforms names '{1}', which is not a platform; the platforms are Web, Desktop, Mobile",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnidentifiedList = new(
        "AIOROS033",
        "A list with fields in its items and no identity",
        "The list bound to '{0}' has fields or buttons in its items and its items ('{1}') have no identity, so a post can only tell that its count changed and the engine answers every post that changes it; give '{1}' an Id property or set a:Web.ItemKey on the list",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor HeadMarkup = new(
        "AIOROS034",
        "A page head attribute takes text or {x:Static}",
        "{0}: {1} is a markup extension the page head cannot evaluate, so it is left out; a head attribute takes text or {{x:Static}}, and a title that depends on data comes from the loader (LoaderResult.With)",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnreadableData = new(
        "AIOROS011",
        "Loader data cannot be sent to the installed app",
        "The loader '{0}' returns '{1}', which cannot be sent to the installed app: {2}",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NoContractImplementation = new(
        "AIOROS035",
        "A view contract has no implementation",
        "{0}: no class implements the view contract '{1}', so the page has no model; write one class that implements it ([DesignData] fakes and generated mocks are not counted)",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor SeveralContractImplementations = new(
        "AIOROS036",
        "A view contract has several implementations",
        "{0}: the view contract '{1}' has several implementations ({2}), so none is chosen as the page's model; keep one, or mark the others [DesignData]",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor InvalidScenario = new(
        "AIOROS037",
        "A scenario does not match its view contract",
        "{0}",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NoDesignData = new(
        "AIOROS038",
        "A contract page has nothing to render on",
        "{0}: the page has no implementation of '{1}' and no 'default' scenario in '{2}', so it has neither a real model nor sample data",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor FakeOutsideDesignFile = new(
        "AIOROS039",
        "Design data lives in a design file",
        "'{0}' is marked [DesignData] in '{1}'; move it to a file named *.Design.cs, which builds without AiorosDesign leave out, so no fake reaches a Release build",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor StateForPageState = new(
        "AIOROS040",
        "Page state carried through a:Web.State",
        "'a:Web.State' on {0} names '{1}', {2}; 'a:Web.State' is for a library control's own properties. The page's view-model state already travels across web posts in its snapshot, so delete the hand-written state property, the attached property and their round-trip tests.",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnknownKeptMember = new(
        "AIOROS041",
        "A kept or forgotten member does not exist",
        "'{0}' names '{1}', {2}",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnsupportedKeptMember = new(
        "AIOROS043",
        "A kept member cannot be held in the snapshot",
        "'a:Web.Keep' names '{0}' of type '{1}', which the page's snapshot cannot hold: {2}",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UncarriedState = new(
        "AIOROS044",
        "A page's view model holds state the web cannot carry",
        "'{0}' ({1}) is state of a page's view-model graph that the snapshot cannot hold across posts: {2}. The web creates the view model again for every post and restores its graph from the snapshot, so this value is lost there while the desktop keeps it. Hold it in a field of one of the app's own types, a struct, a tuple, a record, an array, a list, a set, a stack, a queue, a dictionary or an immutable collection; or, if each post may build it again, name it in the page's a:Web.Forget (a:Web.Forget=\"{3}\").",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UncarriedClosures = new(
        "AIOROS106",
        "A page's view model keeps delegates the web cannot carry",
        "'{0}' ({1}) holds delegates the model's code stores after it is built: a lambda's or a method's closure is code and captured state, not data, so it is not kept across web posts, and the web's view model, created again for every post, holds what its constructor gave it while the desktop keeps every delegate stored. Keep the state they would act on instead, as data the model applies: an undo history as a stack of records (the move, the cell, the value it replaced) that Undo pops and reverses, a pending action as an enum or a record a method switches on; or, if each post may build it again, name it in the page's a:Web.Forget (a:Web.Forget=\"{2}\").",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor LateSubscription = new(
        "AIOROS107",
        "A page's view model subscribes to an event after it is built",
        "'{0}' is subscribed in '{1}' after the view model is built: the web creates the view model again for every post and restores its graph as data, so the handler, code with captured state, is not subscribed there while the desktop keeps it, and what it updates goes stale. Subscribe where every instance subscribes as it is built: in the constructor, or in a handler the constructor attaches to the list's CollectionChanged, which runs again as the web adds the list's items back; or let the item call its owner from its own change hook (partial void OnChosenChanged(bool value) => owner.Refresh()).",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnanimatedKeyFrame = new(
        "AIOROS064",
        "A key frame sets a property Avalonia cannot animate",
        "A key frame sets '{0}', of type '{1}', which Avalonia's animations cannot play: applying the style throws \"No animator registered for the property {0}\" during the window's first layout, so the desktop window never opens. {2}.",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor OverriddenTransform = new(
        "AIOROS065",
        "A key frame animation of a transform overrides the transform other styles set",
        "The style '{0}' animates '{1}' in its key frames: Avalonia attaches a style's animations to every {2} its selector matches the type of, whether or not its classes match, and its transform animator gives each of them a TransformGroup of its own as its RenderTransform, so the RenderTransform the style '{3}' sets, and any transition easing it, never shows on them. Animate a dedicated element instead, such as a Decorator wrapping the content, with a style of its own (Decorator.spin).",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor AnimatedGradientOverSetter = new(
        "AIOROS068",
        "A key frame animation between gradient brushes starts from a brush a style sets",
        "The style '{0}' animates '{1}' between gradient brushes in its key frames, and the style '{3}' sets '{1}' on the {2} it matches: Avalonia's brush animator starts the animation from the control's {1} cast to a gradient brush, and throws InvalidCastException when that is a solid brush (a solid setter, or for an inherited Foreground the theme's foreground the control has before any style's gradient applies), so the desktop fails to show the page holding it. Set the gradient {1} on the element itself (<TextBlock><TextBlock.{1}><LinearGradientBrush .../></TextBlock.{1}></TextBlock>), not in a style.",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor WebEvent = new(
        "AIOROS066",
        "A handler of an input event that does not run on the web",
        "'{0}' is handled here, but its handler does not run on the web and Aioros does not translate it: {1}",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnnamedHandlerTarget = new(
        "AIOROS067",
        "A handler of an input event on a control the build cannot name",
        "'{0}' is subscribed on {1}, which the build cannot find in the page: Aioros sends the event to the server only for a control it knows at build time, so this handler does not run on the web. Subscribe it in XAML, on an element with an x:Name, on the control itself (this), or on a foreach over this.GetLogicalDescendants() filtered by OfType<T>() and Classes.Contains(\"name\").",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor ViewCall = new(
        "AIOROS069",
        "A call that moves the focus or the scroll in the page's code does not run in the browser",
        "'{0}' does not run in the browser: {1}",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor DesktopCall = new(
        "AIOROS071",
        "A call or an element of the app's that only the desktop has",
        "'{0}' does nothing on the web: {1}",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor InputOverride = new(
        "AIOROS072",
        "An input method a control of the app's overrides does not run on the web",
        "'{0}' does not run on the web: {1}",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor OwnTransition = new(
        "AIOROS073",
        "A page transition of the app's own plays a cross-fade on the web",
        "'{0}' plays its own Start on the desktop, which animates the desktop's visuals; the browser plays Avalonia's default cross-fade instead; compose CrossFade, PageSlide and Rotate3DTransition in a CompositePageTransition, which the browser plays as declared",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor ServerFormFactor = new(
        "AIOROS092",
        "Avalonia's OnFormFactor is answered for each visitor on the web",
        "Avalonia's OnFormFactor: the web renders the page for each visitor's form factor, read from the browser's Sec-CH-UA-Mobile hint or its user agent as Avalonia's browser target reads it (Mobile for phones and tablets, TV for smart TVs, Desktop otherwise), with a plan for each; it does not follow the visitor's width, for which a ContainerQuery, written as a CSS container query, sizes the page",
        "Aioros",
        DiagnosticSeverity.Info,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor StreamBinding = new(
        "AIOROS093",
        "A stream binding renders once on the web",
        "'{0}' reads a stream: the web writes the value the stream holds as the page is written (an observable's latest value given as it is subscribed, a task's result once it has completed, the fallback otherwise), and nothing the stream gives later reaches the visitor of this page; the same page marked a:Web.Live pushes each value the stream gives to each open page, whose live connection follows the stream while it is open",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor SwipeSteps = new(
        "AIOROS105",
        "A swipe's steps run once the swipe ends on the web",
        "SwipeGesture is handled here: on the web its handler runs when the swipe is let go, once for each step the browser saw and before SwipeGestureEnded, so the page ends as on the desktop, but what the handler moves does not follow the pointer while the swipe goes on, as that would cost one round trip per pointer move",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);
}
