# Page access

Pages and whole route segments that only signed-in users may open. The rule is written once, as ASP.NET Core's `[Authorize]` on the page's or a layout's loader, or as a folder convention in the composition (`app.MapAioros(pages => pages.AuthorizeFolder("/account"))`), and is enforced by ASP.NET Core's authorization on the page's endpoints, so the app's authentication scheme decides what an anonymous visitor gets (the cookie scheme of ASP.NET Core Identity redirects to its login path with `ReturnUrl`). View models stay free of it (principle 15); `[Authorize]` on a view model is still read, deprecated, until step 1.9. Precedents: Razor Pages (`[Authorize]` on a `PageModel`, `AuthorizeFolder`, `AuthorizePage`, `AllowAnonymousToPage` conventions), Next.js and React Router (a check in a parent layout or loader protects every child route).

12 criteria. Each has an identifier and exactly one test.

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
- **Then** each is error `AIOROS058` at the attribute, once: `'Computed' on 'App.Pages.ReportLoader' is an access rule the build cannot read, because the constructor of 'App.ComputedAttribute' does more than assign constants to Policy and Roles, and a rule the build cannot read is never taken for no rule; set its policy and roles with constants, in its constructor or where it is applied, or use [Authorize] itself`, so the app does not build with the page or the function open.

*Precedent: Rust's `#[server]` and Leptos refuse at compile time what they cannot generate rather than generating it open; ASP.NET Core reads such an attribute at run time, which a build-time registry cannot.*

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
