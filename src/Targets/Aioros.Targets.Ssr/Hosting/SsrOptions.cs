namespace Aioros.Targets.Ssr.Hosting;

public sealed class SsrOptions
{
    public string Language { get; set; } = "en";

    public bool Development { get; set; }

    /// <summary>The token <c>aioros dev</c> gave the app (<c>Aioros:DevelopmentToken</c>), with which it posts the build's errors; none refuses them.</summary>
    public string? DevelopmentToken { get; set; }

    /// <summary>The app's project folder in development, where design requests read a page's scenarios; none in production.</summary>
    public string? ProjectDirectory { get; set; }

    /// <summary>The mock of every view contract the build knows, by the contract's full name, which a design request's mock source takes for a page whose shown text binds one; none in production.</summary>
    public System.Collections.Immutable.ImmutableDictionary<string, Aioros.Pages.PageDesign> Contracts { get; set; } = System.Collections.Immutable.ImmutableDictionary<string, Aioros.Pages.PageDesign>.Empty;

    /// <summary>The process id of the tool that started the app (<c>Aioros:DevelopmentTool</c>), so the app stops when it is gone; none in production.</summary>
    public int? DevelopmentTool { get; set; }

    /// <summary>The installed app's URL scheme; each page then names it in <c>&lt;meta name="aioros-app"&gt;</c> for "open in the desktop app" links.</summary>
    public string? AppScheme { get; set; }

    /// <summary>The app's icon linked from every page's head (<see cref="Search.AppIcon"/>), or none.</summary>
    public string? Icon { get; set; }

    /// <summary>
    /// The theme a visitor who has chosen none gets (<c>Aioros:Theme</c>): <c>light</c>, the default, <c>dark</c>, or
    /// <c>system</c> to follow the device's color scheme (<see cref="Themes.ThemeSwitch"/>).
    /// </summary>
    public string Theme { get; set; } = Themes.ThemeSwitch.Light;

    /// <summary>
    /// Whether the app's XAML uses Avalonia's <c>OnFormFactor</c>, so each page is rendered and cached for the visitor's form
    /// factor (<see cref="Themes.VisitorFormFactors"/>) as well as its theme.
    /// </summary>
    public bool FormFactors { get; set; }

    public bool ExternalCss { get; set; }

    /// <summary>
    /// A file to append one tab-separated line to for each page request (<c>AIOROS_OFFPLAN_LOG</c> by default): path,
    /// method, <c>plan</c> or <c>engine</c>, the reason it left the plan (<see cref="Pages.PlanMisses"/>), milliseconds and
    /// status; none writes nothing.
    /// </summary>
    public string? OffPlanLog { get; set; } = Environment.GetEnvironmentVariable(OffPlanLogVariable);

    /// <summary>The environment variable <see cref="OffPlanLog"/> is read from.</summary>
    public const string OffPlanLogVariable = "AIOROS_OFFPLAN_LOG";

    /// <summary>The Content Security Policy written on HTML documents outside development (<see cref="Hosting.ContentSecurity"/>); empty turns it off.</summary>
    public string ContentSecurityPolicy { get; set; } = Hosting.ContentSecurity.DefaultPolicy;

    /// <summary>
    /// Whether forms carry ASP.NET Core's antiforgery token and posts must return it, on top of the cross-origin check;
    /// off by default (<see cref="PageServices.AddAntiforgeryTokens"/>).
    /// </summary>
    public bool Antiforgery { get; set; }

    public string HeadCss { get; set; } = string.Empty;

    /// <summary>How long a page's kept state opens after the answer that wrote it, 8 hours unless set.</summary>
    public static readonly TimeSpan DefaultKeptStateLifetime = TimeSpan.FromHours(8);

    /// <summary>
    /// The longest sealed view-model state an answer writes and a post may carry (the <c>_k</c> field), 65,536 characters
    /// unless set: a member that would take it past this is left out of the answer with a warning naming it, and a post
    /// carrying a longer one is refused as stale. The state travels to the browser sealed (signed and encrypted), so the
    /// limit bounds what each answer and post adds, not what a visitor can read.
    /// </summary>
    public int KeptStateMaxLength
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1024);
            field = value;
        }
    } = Aioros.Runtime.Rendering.KeptStates.MaxLength;

    /// <summary>
    /// How long the kept state an answer writes (the view models' state, the <c>_k</c> field) opens, 8 hours by default: a post
    /// carrying an older one is stale and the page loads anew, as after a server restart without a shared key ring. A
    /// kept state also opens only on the path that wrote it and for the visitor it was written for.
    /// </summary>
    public TimeSpan KeptStateLifetime
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, TimeSpan.Zero);
            field = value;
        }
    } = DefaultKeptStateLifetime;

    /// <summary>The heartbeat of live streams when nothing else is sent, 15 seconds unless set.</summary>
    public static readonly TimeSpan DefaultLiveHeartbeat = TimeSpan.FromSeconds(15);

    /// <summary>
    /// How long a live page's stream and the installed app's stream stay silent before they send a heartbeat
    /// (<c>Aioros:LiveHeartbeat</c>, in seconds), so a proxy's idle timeout never cuts them; zero turns it off.
    /// </summary>
    public TimeSpan LiveHeartbeat { get; set; } = DefaultLiveHeartbeat;

    /// <summary>The longest live window, past which a live page would no longer look live.</summary>
    public static readonly TimeSpan MaxLiveWindow = TimeSpan.FromSeconds(1);

    /// <summary>The largest view answer a live stream carries, as Blazor Server's default 32 KB message limit.</summary>
    public const int MaxLiveDataBytes = 32 * 1024;

    /// <summary>
    /// How long the installed app's stream gathers invalidations before it sends them as one event (<c>Aioros:LiveWindow</c>,
    /// in milliseconds, at most <see cref="MaxLiveWindow"/>), as Ably conflates a channel's messages; zero, the default,
    /// sends each at once.
    /// </summary>
    public TimeSpan LiveWindow
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxLiveWindow);
            field = value;
        }
    }

    /// <summary>
    /// The largest answer of one view the installed app's stream sends with an invalidation, so the app does not refetch it
    /// (<c>Aioros:LiveDataBytes</c>, 4 KiB by default, at most <see cref="MaxLiveDataBytes"/>); zero sends keys only.
    /// </summary>
    public int LiveDataBytes
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxLiveDataBytes);
            field = value;
        }
    } = DefaultLiveDataBytes;

    /// <summary>
    /// Whether a post that presses a button or answers a prompt loads its models in a service scope of its own
    /// (<c>Aioros:LivePrompts</c>, off by default), which the engine keeps with the page when the command opens a prompt and
    /// waits on it, so the prompt's next post runs only its own step there instead of replaying the steps before it; only
    /// the visitor who opened the prompt (the signed-in user, or the browser's <c>aioros-visitor</c> cookie) reaches it.
    /// </summary>
    /// <remarks>
    /// That scope is not the request's: a scoped service a middleware filled for the request (a tenant or current-user
    /// holder that a query filter or an authorization check reads) is empty in it, in the loaders and commands of every
    /// button post. A check written to pass on an empty holder then lets the post through. Read the user from
    /// <c>PageRequest.User</c> or <c>IHttpContextAccessor</c>, or copy such holders with <see cref="FillPostScope"/>; the
    /// host logs a warning at startup while the option is on without it.
    /// </remarks>
    public bool LivePrompts { get; set; }

    /// <summary>
    /// Fills a post's own service scope (<see cref="LivePrompts"/>) from its request before its models are loaded: copy
    /// there what a middleware put in the request's scoped services, such as the tenant or the current user, given the
    /// request and the post's scope's services.
    /// </summary>
    public Action<Microsoft.AspNetCore.Http.HttpContext, IServiceProvider>? FillPostScope { get; set; }

    public const int DefaultLiveDataBytes = 4 * 1024;

    /// <summary>
    /// How many bytes of view answers the installed app's streams keep, all together, as the bases of their text deltas
    /// (32 MiB by default); a stream past it keeps none and sends its views' answers whole.
    /// </summary>
    public long LiveHeldBytes
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            field = value;
        }
    } = DefaultLiveHeldBytes;

    public const long DefaultLiveHeldBytes = 32 * 1024 * 1024;

    /// <summary>How many bytes of answers the page cache keeps (<c>Aioros:PageCacheBytes</c>); 0 turns it off.</summary>
    public long PageCacheBytes { get; set; } = Caching.PageCache.DefaultMaxBytes;

    /// <summary>The largest file a post may upload, in bytes (<c>Aioros:UploadLimit</c>, 10 MB by default); a larger one answers 413.</summary>
    public long UploadLimit { get; set; } = DefaultUploadLimit;

    public const long DefaultUploadLimit = 10 * 1024 * 1024;

    public global::Aioros.Pages.PageDefinition? NotFound { get; set; }

    public global::Aioros.Pages.PageDefinition? Error { get; set; }

    /// <summary>The app's stand-in for native-only pages (<c>Pages/NativeOnly.axaml</c>); without it the built-in one is written.</summary>
    public global::Aioros.Pages.PageDefinition? NativeOnly { get; set; }

    /// <summary>Where the stand-in's "Download" link points (<c>Aioros:Download</c>).</summary>
    public string Download { get; set; } = "/download";
}
