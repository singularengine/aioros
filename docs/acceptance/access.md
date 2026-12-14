# Page access

Pages and whole route segments that only signed-in users may open. The rule is written once, as ASP.NET Core's `[Authorize]` on the page's or a layout's loader, or as a folder convention in the composition (`app.MapAioros(pages => pages.AuthorizeFolder("/account"))`), and is enforced by ASP.NET Core's authorization on the page's endpoints, so the app's authentication scheme decides what an anonymous visitor gets (the cookie scheme of ASP.NET Core Identity redirects to its login path with `ReturnUrl`). View models stay free of it (principle 15); `[Authorize]` on a view model is still read, deprecated, until step 1.9. Precedents: Razor Pages (`[Authorize]` on a `PageModel`, `AuthorizeFolder`, `AuthorizePage`, `AllowAnonymousToPage` conventions), Next.js and React Router (a check in a parent layout or loader protects every child route).

19 criteria. Each has an identifier and exactly one test.

## Open model

### ACCESS-01: Access rules come from the layout and page models

- **Given** a page whose view model or one of whose layout models has `[Authorize]` (with an optional policy and roles)
- **When** the project is built
- **Then**
  - Its page definition lists one access rule per attribute, from the outermost layout to the page; a page with `[AllowAnonymous]` on its view model lists none; a page without either lists none.
  - (Deprecated fallback until step 1.9.)

### ACCESS-04: Access rules come from the loaders

- **Given** `[Authorize]` (with an optional policy and roles) on a layout's loader (`Layout.Loader.cs`) and on a page's loader (`Page.Loader.cs`), whose view models carry no attribute
- **When** the project is built
- **Then** the page's definition lists one access rule per attribute, the layout's first, so ACCESS-02 challenges an anonymous visitor and forbids a user without the policy; within one segment the loader's rules come before its view model's; a page whose loader has `[AllowAnonymous]` is marked as allowing anonymous visitors and lists no rule, also under a protected layout.

### ACCESS-10: Inherited and derived access rules are read as ASP.NET Core reads them

- **Given** page loaders, a layout's loader and a view's loader whose rule comes from
  - a base class, `[Authorize(Roles = "staff")] abstract class StaffOnly`;
  - an attribute deriving from `AuthorizeAttribute` that sets `Roles = "staff"` in its constructor (`[StaffOnly]`);
  - an attribute `Auditors(string role) : AuthorizeAttribute("audit")` that assigns its argument to `Roles`, applied as `[Auditors("lead")]`;
  - an attribute deriving from `AllowAnonymousAttribute` (`[OpenToAll]`) on the loader of a page under a protected layout;
  - a base class carrying an authorization attribute whose `AttributeUsage` has `Inherited = false`
- **When** the project is built
- **Then**
  - The pages list `PageAccess(null, "staff")` for the first two, `PageAccess("audit", "lead")` for the third, the layout's rule on every page under it, and the view's rule on the view, as if the attribute were `[Authorize]` on the loader itself.
  - The page of `[OpenToAll]` allows anonymous visitors and lists no rule.
  - The attribute that is not inherited is not read, as .NET does not inherit it.

*Precedent: ASP.NET Core's authorization middleware reads the endpoint metadata implementing `IAuthorizeData` and `IAllowAnonymous`, and MVC and Razor Pages build that metadata from the controller's, the page model's and the action's attributes taken with `GetCustomAttributes(inherit: true)` (`DefaultApplicationModelProvider`, `AuthorizationApplicationModelProvider`, `AuthorizationPageApplicationModelProvider`).*

### ACCESS-11: An access rule the build cannot read stops the build

- **Given** authorization attributes whose policy and roles the generator cannot know, on a page's loader, a view's model and a server function's implementation:
  - one deriving from `AuthorizeAttribute`, compiled into another assembly;
  - one whose constructor computes its roles;
  - one implementing `IAuthorizeData` itself, without deriving from `AuthorizeAttribute`
- **When** the project is built
- **Then**
  - Each is error `AIOROS058` at the attribute, once: `'Computed' on 'App.Loaders.ReportLoader' is an access rule the build cannot read, because the constructor of 'App.ComputedAttribute' does more than assign constants to Policy, Roles and AuthenticationSchemes, and a rule the build cannot read is never taken for no rule; set its policy and roles with constants, in its constructor or where it is applied, or use [Authorize] itself`, so the app does not build with the page or the function open; the one from another assembly says how to apply it so it is read (`name Policy, Roles and AuthenticationSchemes where it is applied, null for those it does not use, and they are read`).
  - The rule is still written into the registry, marked `Unreadable` with that reason, so suppressing the error never weakens it (ACCESS-16).
- **When** the attribute from another assembly is applied with `Policy`, `Roles` and `AuthenticationSchemes` named
- **Then** nothing is reported, and the rule holds what they name, since the named arguments are set after its constructor runs.

*Precedent: Rust's `#[server]` and Leptos refuse at compile time what they cannot generate rather than generating it open; ASP.NET Core reads such an attribute at run time, which a build-time registry cannot.*

### ACCESS-13: A loader's load method carries rules, and an access attribute anywhere else is an error

- **Given**
  - `[Authorize(Roles = "m")]` on a page loader's `Load` method, on a layout loader's `LoadAsync` implementing `ILoader<T>`, and on a view loader's `Load`, under loader classes with or without their own `[Authorize]`;
  - `[AllowAnonymous]` on the `Load` of a page under a protected layout;
  - access attributes on a loader's other method and property, on a page model's method and property, on a server function implementation's method that implements no function and its property, on a property of a function's interface, and on a local function or a lambda inside a loader's `Load` or a function's implementation
- **When** the project is built
- **Then**
  - The page, every page under the layout, and the view list the method's rule after the class's, as ASP.NET Core combines a controller's and an action's attributes; the page under `[AllowAnonymous]` allows anonymous visitors.
  - Each attribute that nothing reads is error `AIOROS059` at the attribute: `'Authorize' on 'App.Loaders.ReportLoader.Helper' is never applied, so it protects nothing: access rules are read on a loader's class and its load method, a page model's class, and a server function's implementation, its interface and their methods; move it to one of those`.

*Precedent: MVC's `AuthorizationApplicationModelProvider` combines a controller's and an action's authorization attributes into the action's endpoint metadata; Razor Pages never applies attributes on page handler methods, and ASP.NET Core's analyzer MVC1001 reports filters placed there.*

### ACCESS-14: Authentication schemes are carried with each rule

- **Given** `[Authorize(AuthenticationSchemes = "Bearer")]` on a page loader and a server function's implementation, and an attribute deriving from `AuthorizeAttribute` that sets `AuthenticationSchemes = "Bearer"` and `Roles = "api"` in its constructor
- **When** the project is built
- **Then** the page lists `PageAccess(null, null) { AuthenticationSchemes = "Bearer" }`, the derived attribute's page `PageAccess(null, "api") { AuthenticationSchemes = "Bearer" }`, and the function's route `ServerFunctionAccess(null, null) { AuthenticationSchemes = "Bearer" }`.

*Precedent: `AuthorizeAttribute.AuthenticationSchemes`, which ASP.NET Core's policy evaluator authenticates with before it judges the policy.*

### ACCESS-15: A rule's authentication schemes decide who is authenticated for it

- **Given** an app with a cookie scheme by default and a `Bearer` scheme, a page whose rule names `Bearer`, and a server function whose rule names `Bearer`
- **When** a user signed in with the cookie asks for the page, its `/_data` and the function, then a caller authenticated by the `Bearer` scheme does
- **Then** the cookie user is refused: the page answers the `Bearer` scheme's challenge (`401`), `/_data` and the function `401`; the bearer caller gets the page, its data and the function's result, as ASP.NET Core's policy evaluator authenticates with the rule's schemes alone.

### ACCESS-16: A rule the build could not read never admits anyone

- **Given** a page, a view, a server function, and each special page (the not-found page, the error page, the native-only stand-in) whose rule is marked `Unreadable` (`AIOROS058` suppressed)
- **When** the website maps its pages and its functions
- **Then** it refuses to start with `InvalidOperationException`: `The website cannot serve '/reports': one of its access rules could not be read when the app was built, because … (AIOROS058). Serving it would admit callers that rule may refuse, so set the rule's policy, roles and authentication schemes with constants, or use [Authorize] itself, and build again.`, naming the function's route for a function and the special page's route (`/_not-found`, `/_error`, `/_native-only`) for a special page.
- **When** such a rule is checked for a request anyway (a host that maps pages its own way)
- **Then** it is refused with `403`, signed in or not.

*Precedent: CLIENT-32, the website refusing to start rather than run what a suppressed error reports.*

### ACCESS-17: The not-found page's data is answered only under its rules

- **Given** a not-found page under a root layout whose loader returns `DATA_rootlayout`, with its own loader returning `DATA_notfound`, and the rule role `admin` (its layout's or its own), and a page whose loader answers not found
- **When** an anonymous caller, then a signed-in user without the role, asks `/_data/nothing-here`, then `/_data/gone`
- **Then** `/_data/nothing-here` is refused as the not-found page's HTML fallback is, `401` then `403`, with no body; `/_data/gone` answers `404` with `{"type":"notFound"}` and no segments; and none of the not-found page's loaders runs.
- **When** a user with the role asks the same
- **Then** both answer `404` with the not-found page's segments, its layout's data included.

*Precedent: ACCESS-07, the not-found page under its layouts' rules on its HTML fallback; ASP.NET Core's `UseStatusCodePagesWithReExecute`, which re-executes the status page through the pipeline, so its endpoint's authorization applies.*

### ACCESS-18: A special page that an answer falls back on is shown only under its rules

- **Given** a not-found page, an error page and a native-only stand-in, each with the rule role `admin` and a model that records each creation; a page whose loader answers not found, a page whose model throws, and a desktop-only page
- **When** an anonymous visitor asks the first and the third, and a signed-in user without the role the second
- **Then** the answers are `404`, `500` and the built-in stand-in with `200`, none redirecting and none creating the special page's model, as the answer a request reaches is never the place to sign in.
- **When** a user with the role asks the same
- **Then** each special page is rendered, with the same statuses.

*Precedent: ACCESS-17 on the HTML side; ASP.NET Core's exception handler and status code pages, which run the error or status page as its own request under its own endpoint's metadata.*

### ACCESS-19: Folder conventions reach the special pages

- **Given** the conventions `AuthorizeFolder("/").AllowAnonymousToFolder("/pub")`, cookie authentication, a not-found page under a root layout whose loader returns `DATA_rootlayout`, with its own loader returning `DATA_notfound`, an error page and a native-only stand-in, none with a rule of its own, and the pages `/staff`, `/pub/info`, `/pub/boom` (whose model throws) and the desktop-only `/pub/files`, each special page's model recording its creation
- **When** an anonymous visitor asks `/nothing-here`, `/_data/nothing-here`, `/_data/_not-found`, `/pub/boom` and `/pub/files`
- **Then** `/nothing-here` answers the scheme's challenge (a redirect to the login path), as `/staff` does, so an unknown address tells an anonymous visitor nothing a known one does not; both `/_data` addresses answer `401` with no body, as `/_data/staff` does; `/pub/boom` answers `500` and `/pub/files` the built-in stand-in, open pages whose answer falls back on a special page; no special page's model is created and none of their loaders runs, and `/pub/info` is still served.
- **When** a signed-in user asks `/nothing-here`
- **Then** it answers `404` with the not-found page and its layout's data.
- **When** the conventions are `AuthorizePage("/")`, which names the home page only, or `AllowAnonymousToFolder("/")` over special pages with the rule role `admin` of their own
- **Then** with `AuthorizePage("/")` the special pages keep only their own rules, and with `AllowAnonymousToFolder("/")` an anonymous visitor gets the not-found page with `404`, its loaders run, as for any page under that folder.

*Precedent: Razor Pages, whose folder conventions apply to every page under the folder, the root included; ASP.NET Core's status code pages and exception handler, which run the status or error page through its own endpoint's authorization (ACCESS-17, ACCESS-18).*

### ACCESS-20: A convention that lifts a page's own rule is reported at startup

- **Given** the conventions `AuthorizeFolder("/").AllowAnonymousToFolder("/pub").AllowAnonymousToPage("/account/login")` and the pages `/pub/report` whose loader has `[Authorize(Roles = "admin")]`, `/account/login` whose loader has `[Authorize]` and `[Authorize(Policy = "staff")]`, `/pub/info` with no rule, `/pub/open` whose loader has `[AllowAnonymous]`, and `/staff` whose loader has `[Authorize(Roles = "staff")]`
- **When** `MapAioros` maps them
- **Then** the category `Aioros.Pages.Access` gets one warning for each page whose own rules a convention lifts, and none for the others, since a convention's rule lifted by another convention, a page with no rule and a page that opens itself lift nothing the page asked for:
  - `AllowAnonymousToFolder("/pub") opens /pub/report (Pages/pub/report/Page.axaml) to anonymous visitors, lifting its own [Authorize(Roles = "admin")]: remove that [Authorize] if the page is meant to be open, or narrow the convention so it no longer covers the page`
  - `AllowAnonymousToPage("/account/login") opens /account/login (Pages/account/login/Page.axaml) to anonymous visitors, lifting its own [Authorize], [Authorize(Policy = "staff")]: …` with the same advice.
- **When** the conventions are `AllowAnonymousToFolder("/")` and the not-found page has the rule role `admin` of its own
- **Then** one warning names it: `AllowAnonymousToFolder("/") opens /_not-found (Pages/NotFound.axaml) to anonymous visitors, lifting its own [Authorize(Roles = "admin")]: …`.

*Precedent: `AIOROS056` and ASP.NET Core's ASP0026, which report an `[Authorize]` that an `[AllowAnonymous]` cancels; ASP.NET Core's Data Protection, which warns once at startup when its configuration leaves keys unprotected. The conventions are code run in `MapAioros`, often computed, so the build cannot know which pages they cover; the composed pages are known at startup.*

### ACCESS-12: A website refuses anonymous callers whose rule is inherited or derived

- **Given** the app of CLIENT-01, with cookie authentication, a page whose loader in `Pages/staff/Page.Loader.cs` inherits `[Authorize]` with a role from a base class in `Server/`, a page whose loader has an attribute of `Server/` deriving from `AuthorizeAttribute`, and server functions whose implementation inherits `[Authorize]` with a role from its base class, taking Aioros from its NuGet package
- **When** the website runs and an anonymous visitor asks for each page, its `/_data`, and a function without a rule of its own
- **Then** each page answers the scheme's challenge (a redirect to the login path), its `/_data` and the function answer `401`, and a function with `[AllowAnonymous]` on its method still answers `200`.

## Access

### ACCESS-02: Pages with access rules challenge and forbid

- **Given** a page with an access rule (from a loader, a view model or a folder convention) and cookie authentication
- **When** an anonymous visitor requests it, posts to it or opens its live stream
- **Then** the answer is the scheme's challenge (a redirect to the login path with `ReturnUrl`); a signed-in user without the rule's policy is forbidden; a signed-in user with it gets the page; a page without rules is served to anonymous visitors.

### ACCESS-03: The signed in user reaches the loader

- **Given** a signed-in user
- **When** a page loads
- **Then** `PageRequest.User` is that user's principal; for an anonymous visitor it is an unauthenticated principal.

### ACCESS-05: Folder conventions protect pages without loaders

- **Given** pages without loaders and the conventions `AuthorizeFolder("/account", "owners")`, `AuthorizePage("/reports")` and `AllowAnonymousToPage("/account/login")` (folders and pages named by their folder under `Pages`, matched without case, a folder covering every page below it)
- **When** the endpoints are mapped and the pages are requested
- **Then** an anonymous visitor to `/account/settings` or `/reports` gets the challenge, a signed-in user without the `owners` policy is forbidden from `/account/settings`, one with it gets the page, `/account/login` and a page outside the folders are served to anonymous visitors, and a page whose definition allows anonymous visitors is served under a protected folder; the convention's rules come before the page's own.

*Precedent: Razor Pages `AuthorizeFolder`, `AuthorizePage` and `AllowAnonymousToPage`.*

### ACCESS-06: A protected pages template keeps its access rules

- **Given** a reusable page with access rules (signed in, role `owner`) and a public page, each with its plan cached under a fingerprint of its own
- **When** `/_aioros/plan/{fingerprint}` is asked for the protected page's template
- **Then** an anonymous visitor gets `401` and a signed-in visitor the rules refuse `403` (the codes `/_data` answers, never the scheme's redirect, since the script fetches it), and the owner gets the template with `Cache-Control: private, max-age=31536000, immutable`; the public page's template, and a template a public page shares with a protected one, is answered to anyone with `public, max-age=31536000, immutable`, as before.

*Precedent: `/_data`, which checks the page's access rules itself; Next.js, whose route's RSC payload passes the same middleware as its page.*

### ACCESS-07: The not-found page keeps its layouts' access rules

- **Given** a not-found page whose layouts carry access rules (signed in, role `owner`), with a layout loader that records each run
- **When** an unknown URL is requested by an anonymous visitor, a signed-in visitor the rules refuse, and the owner
- **Then** the anonymous visitor gets the challenge and the refused one is forbidden, as on a known page behind the same layouts, and the layout's loader never runs for either; the owner gets the not-found page with `404`.

*Precedent: Next.js, whose `not-found` renders inside its layouts after the middleware and the layout's own checks; known pages here, mapped with `RequireAuthorization`.*

### ACCESS-08: The special pages' templates are answered under their own access rules

- **Given** reusable special pages: a not-found page with access rules (signed in, role `owner`), a public error page and a public native-only stand-in (`Pages/NativeOnly.axaml`), each answered once (an unknown URL by the owner, a page whose model throws, a native-only page) so its plan is cached under a fingerprint of its own
- **When** `/_aioros/plan/{fingerprint}` is asked for each of their templates, as the page's script asks for the one its `aioros-plan` meta names
- **Then** the error page's and the stand-in's templates are answered to anyone with `public, max-age=31536000, immutable`, and the not-found page's template refuses an anonymous visitor with `401` and gives the owner the template with `private, max-age=31536000, immutable`, the rules its fallback route is protected by; a fingerprint no page holds is still `404`, instead of the `404` every special page's template got because only the routed pages' rules were known ([#139](https://github.com/singularengine/aioros/issues/139)).

*Precedent: ACCESS-06 and ACCESS-07, a template answered under the rules of the page it belongs to and the not-found page under its own.*

### ACCESS-09: The sitemap leaves out pages behind access rules

- **Given** a public page, a page with access rules of its own, and a page a folder convention protects (`AuthorizeFolder`)
- **When** `/sitemap.xml` is requested
- **Then** it lists the public page alone, so a crawler is never sent to a page it would be refused and the sitemap names no protected route (finding L3 of the 2026-12-12 full security audit).
