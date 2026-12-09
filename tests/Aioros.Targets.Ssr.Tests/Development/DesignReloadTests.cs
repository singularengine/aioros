using Aioros.Development;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Development;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Tests.Pages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Aioros.Targets.Ssr.Tests.Development;

public sealed class DesignReloadTests
{
    private static readonly XamlReloaded Edit = new("Pages/inbox/Page.axaml");

    [Fact(Timeout = 30_000)]
    [Trait("AC", "SSR-459")]
    public async Task AReloadedPageIsAnsweredBeforeItsPlanIsVerifiedAsync()
    {
        var site = new Site(new SsrOptions { Development = true });
        var page = Site.Page(() => new Model(), () => new Model());
        await site.Handler.GetAsync(Site.Http(), page);
        var unedited = (site.Engine.Verifications, site.Engine.Answers);

        DevelopmentChannel.Apply(Edit, site.Cache);
        var hold = site.Engine.Hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await site.Handler.GetAsync(Site.Http(), page);
        var answered = (site.Engine.Verifications, site.Engine.Answers);
        await site.Engine.Holding.Task.WaitAsync(TestContext.Current.CancellationToken);
        site.Engine.Hold = null;
        hold.SetResult();
        await site.Handler.Verifications.SettledAsync(page.Route, "light").WaitAsync(TestContext.Current.CancellationToken);
        await site.Handler.GetAsync(Site.Http(), page);
        var planned = (site.Engine.Verifications, site.Engine.Answers);

        DevelopmentChannel.Apply(Edit, site.Cache);
        (site.Engine.Reusable, site.Engine.Failure) = (false, "the plan does not reproduce the render");
        await site.Handler.GetAsync(Site.Http(), page);
        await site.Handler.Verifications.SettledAsync(page.Route, "light").WaitAsync(TestContext.Current.CancellationToken);
        await site.Handler.GetAsync(Site.Http(), page);

        Assert.Equal((1, 0), unedited);
        Assert.Equal((1, 1), answered);
        Assert.Equal((2, 1), planned);
        Assert.Equal((3, 3), (site.Engine.Verifications, site.Engine.Answers));
        Assert.True(site.Cache.Unplanned(page.Route, "light", out var failure));
        Assert.Equal("the plan does not reproduce the render", failure);
    }

    [Fact(Timeout = 30_000)]
    [Trait("AC", "SSR-460")]
    public async Task APagesVerificationsAfterReloadsAreCoalescedAsync()
    {
        var site = new Site(new SsrOptions { Development = true });
        var page = Site.Page(() => new Model(), () => new Model());
        await site.Handler.GetAsync(Site.Http(), page);

        DevelopmentChannel.Apply(Edit, site.Cache);
        var hold = site.Engine.Hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await site.Handler.GetAsync(Site.Http(), page);
        await site.Engine.Holding.Task.WaitAsync(TestContext.Current.CancellationToken);
        await site.Handler.GetAsync(Site.Http(), page);
        await site.Handler.GetAsync(Site.Http(), page);
        site.Engine.Hold = null;
        hold.SetResult();
        await site.Handler.Verifications.SettledAsync(page.Route, "light").WaitAsync(TestContext.Current.CancellationToken);
        var coalesced = (site.Engine.Verifications, site.Engine.Answers);

        DevelopmentChannel.Apply(Edit, site.Cache);
        site.Engine.Holding = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stale = site.Engine.Hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await site.Handler.GetAsync(Site.Http(), page);
        await site.Engine.Holding.Task.WaitAsync(TestContext.Current.CancellationToken);
        DevelopmentChannel.Apply(Edit, site.Cache);
        site.Engine.Hold = null;
        stale.SetResult();
        await site.Handler.Verifications.SettledAsync(page.Route, "light").WaitAsync(TestContext.Current.CancellationToken);
        var kept = site.Cache.TryGet(page.Route, "light", out _);
        await site.Handler.GetAsync(Site.Http(), page);

        Assert.Equal((3, 3), coalesced);
        Assert.False(kept);
        Assert.Equal(5, site.Engine.Answers);
    }

    [Fact(Timeout = 30_000)]
    [Trait("AC", "SSR-465")]
    public async Task AReloadedPageWhoseModelReadsARequestsServiceAfterTheRequestStillVerifiesAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var site = new Site(new SsrOptions { Development = true });
        var page = new Aioros.Pages.PageDefinition("/inbox", "Pages/inbox/Page.axaml", services => new Ledgered(services.GetRequiredService<Ledger>()), []);
        var root = new ServiceCollection().AddScoped<Ledger>().BuildServiceProvider();
        await RequestAsync(site, page, root);

        DevelopmentChannel.Apply(Edit, site.Cache);
        var hold = site.Engine.Hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await RequestAsync(site, page, root);
        await site.Engine.Holding.Task.WaitAsync(cancellationToken);
        site.Engine.Hold = null;
        hold.SetResult();
        await site.Handler.Verifications.SettledAsync(page.Route, "light").WaitAsync(cancellationToken);

        Assert.False(site.Cache.Unplanned(page.Route, "light", out var failure), failure);
        Assert.True(site.Cache.TryGet(page.Route, "light", out _));
    }

    /// <summary>Answers the page in a request scope disposed once the request ends, as ASP.NET Core's.</summary>
    private static async Task RequestAsync(Site site, Aioros.Pages.PageDefinition page, ServiceProvider root)
    {
        await using var scope = root.CreateAsyncScope();
        var http = Site.Http();
        http.RequestServices = scope.ServiceProvider;
        await site.Handler.GetAsync(http, page);
    }

    /// <summary>A request-scoped service that cannot be read once its scope is disposed, as an EF <c>DbContext</c>.</summary>
    private sealed class Ledger : IDisposable
    {
        private bool _disposed;

        public string Title => _disposed ? throw new ObjectDisposedException(nameof(Ledger)) : "Ledger";

        public void Dispose() => _disposed = true;
    }

    private sealed class Ledgered(Ledger ledger) : Aioros.Pages.IPageModel
    {
        public string Title => ledger.Title;
    }

    [Fact]
    [Trait("AC", "SSR-461")]
    public void AReloadFailureCarriesItsLineAndColumn()
    {
        Assert.Equal(
            "event: failure\ndata: {\"source\":\"Pages/inbox/Page.axaml\",\"message\":\"Unable to resolve type Nope\",\"line\":3,\"column\":6}\n\n",
            DevelopmentChannel.Format(new XamlReloadFailed("Pages/inbox/Page.axaml", "Unable to resolve type Nope", 3, 6)));
        Assert.Equal(
            "event: failure\ndata: {\"source\":\"App.axaml\",\"message\":\"The name is already registered.\"}\n\n",
            DevelopmentChannel.Format(new XamlReloadFailed("App.axaml", "The name is already registered.")));
    }

    private const string InDesignTool = "window.aiorosDesign = {}; window.failures = []; addEventListener('aioros:failure', e => window.failures.push(e.detail));";

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-462")]
    public async Task APageInADesignToolReportsFailuresToTheToolAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var tool = await OpenAsync(Html("<p>Mail</p>"), cancellationToken, InDesignTool);
        var page = tool.Page;

        await page.EvaluateAsync("data => window.channel.on.failure({ data })", "{\"source\":\"Pages/inbox/Page.axaml\",\"message\":\"Unable to resolve type Nope\",\"line\":3,\"column\":6}");
        await page.EvaluateAsync("() => aiorosFault({ type: 'InvalidOperationException', message: 'no inbox', stack: 'at Inbox' })");
        await page.EvaluateAsync("data => window.channel.on.build({ data })", "{\"errors\":[{\"code\":\"CS1002\",\"message\":\"; expected\",\"file\":\"Inbox.cs\",\"line\":4,\"column\":9,\"source\":[]}]}");
        var reported = await page.EvaluateAsync<string>("() => JSON.stringify(window.failures)");
        var overlays = await page.Locator("[data-aioros-fault]").CountAsync();

        await page.EvaluateAsync("() => { window.posted = []; addEventListener('message', e => e.data && e.data.type === 'aioros:failure' && window.posted.push(e.data.detail)); const f = document.createElement('iframe'); f.src = '/outbox'; document.body.append(f); }");
        var framed = (await (await page.QuerySelectorAsync("iframe"))!.ContentFrameAsync())!;
        await framed.WaitForFunctionAsync("() => window.channel && window.channel.on.failure");
        await framed.EvaluateAsync("data => window.channel.on.failure({ data })", "{\"source\":\"Pages/outbox/Page.axaml\",\"message\":\"Root element is missing.\",\"line\":1,\"column\":1}");
        await page.WaitForFunctionAsync("() => window.posted.length === 1");
        var posted = await page.EvaluateAsync<string>("() => JSON.stringify(window.posted)");

        await using var browser = await OpenAsync(Html("<p>Mail</p>"), cancellationToken);
        await browser.Page.EvaluateAsync("data => window.channel.on.failure({ data })", "{\"source\":\"Pages/inbox/Page.axaml\",\"message\":\"Unable to resolve type Nope\"}");

        Assert.Equal(
            "[{\"source\":\"Pages/inbox/Page.axaml\",\"message\":\"Unable to resolve type Nope\",\"line\":3,\"column\":6},"
            + "{\"type\":\"InvalidOperationException\",\"message\":\"no inbox\",\"stack\":\"at Inbox\"},"
            + "{\"build\":[{\"code\":\"CS1002\",\"message\":\"; expected\",\"file\":\"Inbox.cs\",\"line\":4,\"column\":9,\"source\":[]}]}]",
            reported);
        Assert.Equal(0, overlays);
        Assert.Equal("[{\"source\":\"Pages/outbox/Page.axaml\",\"message\":\"Root element is missing.\",\"line\":1,\"column\":1}]", posted);
        Assert.Equal("Unable to resolve type Nope", await browser.Page.Locator("[data-aioros-fault]").TextContentAsync());
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-463")]
    public async Task ADevelopmentReloadKeepsOpenPopoversAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var html = Html("<button type=\"button\" popovertarget=\"menu\">Menu</button><div id=\"menu\" popover>Archive</div><p id=\"v\">1</p>");
        await using var open = await OpenAsync(html, cancellationToken);
        var page = open.Page;
        await page.EvaluateAsync("() => document.getElementById('menu').showPopover()");

        html.Value = html.Value.Replace("<p id=\"v\">1</p>", "<p id=\"v\">2</p>", StringComparison.Ordinal);
        await ReloadAsync(open, "2");
        var kept = await page.EvaluateAsync<bool>("() => document.getElementById('menu').matches(':popover-open')");
        html.Value = html.Value.Replace("<p id=\"v\">2</p>", "<p id=\"v\">3</p>", StringComparison.Ordinal);
        await NavigateAsync(open, "3");

        Assert.True(kept);
        Assert.False(await page.EvaluateAsync<bool>("() => document.getElementById('menu').matches(':popover-open')"));
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-464")]
    public async Task ADevelopmentReloadKeepsTheChecksAndSelectionsThePersonChangedAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var html = Html(Fields(server: "1", changedByServer: false));
        await using var open = await OpenAsync(html, cancellationToken);
        var page = open.Page;
        await page.EvaluateAsync("() => { const q = s => document.querySelector(s); q('[name=kept]').checked = false; q('[name=pick][value=b]').checked = true; q('[name=size]').value = 'm'; q('[name=plan]').value = 'pro'; }");

        html.Value = Fields(server: "2", changedByServer: true);
        await ReloadAsync(open, "2");
        var reloaded = await StateAsync(page);
        html.Value = Fields(server: "3", changedByServer: true);
        await NavigateAsync(open, "3");

        Assert.Equal("kept=false pick=b size=m plan=team ticked=true", reloaded);
        Assert.Equal("kept=true pick=a size=s plan=team ticked=true", await StateAsync(page));
    }

    private static string Fields(string server, bool changedByServer) =>
        "<input type=\"checkbox\" name=\"kept\" checked>"
        + "<input type=\"radio\" name=\"pick\" value=\"a\" checked><input type=\"radio\" name=\"pick\" value=\"b\">"
        + "<select name=\"size\"><option value=\"s\" selected>S</option><option value=\"m\">M</option></select>"
        + "<select name=\"plan\"><option value=\"free\"" + (changedByServer ? string.Empty : " selected") + ">Free</option><option value=\"pro\">Pro</option><option value=\"team\"" + (changedByServer ? " selected" : string.Empty) + ">Team</option></select>"
        + "<input type=\"checkbox\" name=\"ticked\"" + (changedByServer ? " checked" : string.Empty) + ">"
        + "<p id=\"v\">" + server + "</p>";

    private static Task<string> StateAsync(IPage page) =>
        page.EvaluateAsync<string>("() => { const q = s => document.querySelector(s); return `kept=${q('[name=kept]').checked} pick=${q('[name=pick]:checked').value} size=${q('[name=size]').value} plan=${q('[name=plan]').value} ticked=${q('[name=ticked]').checked}`; }");

    private static async Task ReloadAsync(DevelopmentBrowser open, string version)
    {
        await open.Page.EvaluateAsync("data => window.channel.on.reload({ data })", "{\"source\":\"Pages/inbox/Page.axaml\",\"scoped\":true}");
        await open.Page.WaitForFunctionAsync("v => document.getElementById('v').textContent === v", version);
    }

    private static async Task NavigateAsync(DevelopmentBrowser open, string version)
    {
        await open.Page.EvaluateAsync("() => aioros.go(location.href, false, true)");
        await open.Page.WaitForFunctionAsync("v => document.getElementById('v').textContent === v", version);
    }

    private static Markup Html(string value) => new(value);

    /// <summary>The page's HTML, which the test changes between answers.</summary>
    private sealed class Markup(string value)
    {
        public string Value { get; set; } = value;
    }

    private static async Task<DevelopmentBrowser> OpenAsync(Markup html, CancellationToken cancellationToken, string? before = null)
    {
        var site = new Site(new SsrOptions { Development = true });
        site.Engine.PlanFor = _ => new RenderPlan([], [new LiteralNode(html.Value)], []);
        site.Engine.Reusable = false;
        return await DevelopmentBrowser.OpenAsync(site, "/inbox", cancellationToken, before);
    }
}
