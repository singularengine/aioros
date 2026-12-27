using System.Collections.Immutable;
using System.Globalization;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Aioros.Tests.Snapshots;

namespace Aioros.Targets.Ssr.Tests.Pages;

public sealed class SlotScriptTests
{
    private static readonly RenderPlan Plan = new([], [
        new LiteralNode("<p id=\"outside\">Around</p><div"), SlotRegionNode.Mark, new LiteralNode(">"), SlotRegionNode.Open, new LiteralNode("<svg id=\"chart\" data-from=\""), new ValueNode(static model => ((Dial)model!).From),
        new LiteralNode("\"></svg><input id=\"from\" type=\"range\" min=\"0\" max=\"100\" name=\"f"), IdNode.Instance, new LiteralNode("\" data-change value=\""), new ValueNode(static model => ((Dial)model!).From),
        new LiteralNode("\"><button id=\"area\" type=\"submit\" name=\"f"), IdNode.Instance, new LiteralNode("\" value=\"area\" data-change>Area</button>"), SlotRegionNode.Close, new LiteralNode("</div>"),
    ], []);

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-169")]
    public async Task TheScriptShowsASlotsRegionInPlaceAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var dial = new Dial();
        var site = new Site();
        var posted = new List<string>();
        site.Engine.Plan = Plan;
        site.Engine.Fields = true;
        site.Engine.Command = _ =>
        {
            var form = site.Engine.Posted!;
            posted.Add(string.Join("&", form.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Key + "=" + pair.Value)));
            dial.From = form.TryGetValue("f0", out var from) ? int.Parse(from, CultureInfo.InvariantCulture) : dial.From;
            return ValueTask.CompletedTask;
        };
        await using var app = await StartAsync(site, dial, cancellationToken);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync();
        var slots = new List<string?>();

        await page.GotoAsync(Address(app) + "/inbox");
        await page.EvaluateAsync("() => { window.marker = 1; document.querySelector('#outside').dataset.mark = 'kept'; document.querySelector('#chart').kept = 'kept'; const input = document.querySelector('#from'); input.kept = 'kept'; input.focus(); }");
        var kept = new List<string>();
        foreach (var value in (string[])["42", "7", "3"])
        {
            var answered = page.WaitForResponseAsync(response => response.Request.Method == "POST");
            await page.EvalOnSelectorAsync("#from", "(input, value) => { input.value = value; input.dispatchEvent(new Event('change', { bubbles: true })); }", value);
            slots.Add(await (await answered.WaitAsync(cancellationToken)).HeaderValueAsync("x-aioros-slot"));
            await page.WaitForFunctionAsync($"() => document.querySelector('#chart').dataset.from === '{value}' && !document.querySelector('form').hasAttribute('aria-busy')").WaitAsync(cancellationToken);
            kept.Add(await page.EvaluateAsync<string>("() => [document.querySelector('#chart').kept, document.querySelector('#from').kept, document.activeElement && document.activeElement.id].join(',')"));
        }

        var shown = (await page.EvaluateAsync<string>("() => document.querySelector('#outside').dataset.mark"), await page.EvaluateAsync<int?>("() => window.marker"));
        var chosen = page.WaitForResponseAsync(response => response.Request.Method == "POST");
        await page.ClickAsync("#area");
        await chosen.WaitAsync(cancellationToken);

        Assert.Equal(["0", "0", "0"], slots);
        Assert.Equal(("kept", 1), shown);
        Assert.Equal(["kept,kept,from", "kept,kept,from", "kept,kept,from"], kept);
        Assert.Equal("_chg=1&f0=3&f1=area", posted[^1]);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-182")]
    public async Task TheScriptDropsItsSlotHashesWhenItPatchesThePageWithoutNewOnesAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var site = new Site();
        site.Engine.Plan = new RenderPlan([], [new LiteralNode("<div data-aioros-view=\"0\">View</div>"), .. Plan.Body], []);
        site.Engine.Fields = true;
        await using var app = await StartAsync(site, new Dial(), cancellationToken, live: true);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        using var http = new HttpClient();
        var document = await http.GetStringAsync(new Uri(Address(app) + "/inbox"), cancellationToken);
        const string Open = "<div class=\"aioros-body\" style=\"display:contents\">";
        var start = document.IndexOf(Open, StringComparison.Ordinal) + Open.Length;
        var body = document[start..document.IndexOf("</div></form>", start, StringComparison.Ordinal)].Replace("Around", "Pushed", StringComparison.Ordinal);
        var held = new List<bool>();
        foreach (var events in (string[])[$"data: {body}\n\n", "event: views\ndata: <div data-aioros-view=\"0\">Pushed</div>\n\n", string.Empty])
        {
            var page = await browser.NewPageAsync();
            var posts = new List<string?>();
            await page.RouteAsync("**/inbox/live**", route => events.Length == 0 ? route.AbortAsync() : route.FulfillAsync(new() { Status = 200, ContentType = "text/event-stream", Body = events }));
            await page.RouteAsync("**/inbox", route => PostAsync(route, posts, answersView: events.Length == 0));
            await page.GotoAsync(Address(app) + "/inbox");
            if (events.Length == 0)
            {
                await ChangeAsync(page, "42", cancellationToken);
            }

            await page.WaitForFunctionAsync("() => document.body.textContent.includes('Pushed')").WaitAsync(cancellationToken);
            await ChangeAsync(page, "7", cancellationToken);
            held.Add(posts[^1] is not null);
            await page.CloseAsync();
        }

        Assert.Equal([false, false, false], held);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-185")]
    public async Task ContentCannotImitateASlotRegionAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var dial = new Dial();
        var site = new Site();
        site.Engine.Plan = new RenderPlan([], [
            new ValueNode(static _ => "<div data-aioros-slot=\"\"><b id=\"fake\">Fake</b></div>", Raw: true),
            .. Plan.Body,
            new ValueNode(static _ => "<!--s--><i>Imitation</i><!--/s-->", Raw: true),
        ], []);
        site.Engine.Fields = true;
        site.Engine.Command = _ =>
        {
            dial.From = int.Parse(site.Engine.Posted!["f0"], CultureInfo.InvariantCulture);
            return ValueTask.CompletedTask;
        };
        await using var app = await StartAsync(site, dial, cancellationToken);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync();

        await page.GotoAsync(Address(app) + "/inbox");
        await page.EvaluateAsync("() => { window.marker = 1; }");
        var answered = page.WaitForResponseAsync(response => response.Request.Method == "POST");
        await page.EvalOnSelectorAsync("#from", "input => { input.value = '42'; input.dispatchEvent(new Event('change', { bubbles: true })); }");
        var slot = await (await answered.WaitAsync(cancellationToken)).HeaderValueAsync("x-aioros-slot");
        await page.WaitForFunctionAsync("() => !document.querySelector('form').hasAttribute('aria-busy')").WaitAsync(cancellationToken);

        Assert.Equal("0", slot);
        Assert.Equal(("42", "Fake", 1), (await page.GetAttributeAsync("#chart", "data-from"), await page.TextContentAsync("#fake"), await page.EvaluateAsync<int?>("() => window.marker")));
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-682")]
    public async Task ARegionAnswerCarriesThePagesNewStateAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var site = new Site();
        var restored = new List<int>();
        site.Engine.Plan = new RenderPlan([], [.. Plan.Body, KeepNode.Instance], []);
        site.Engine.Fields = true;
        site.Engine.Command = models =>
        {
            var dial = (Dial)models[0]!;
            var form = site.Engine.Posted!;
            restored.Add(dial.From);
            dial.From = form.GetValueOrDefault("_chg") == "0" ? int.Parse(form["f0"], CultureInfo.InvariantCulture) : dial.From;
            return ValueTask.CompletedTask;
        };
        var from = FlatSnapshots.Of(0, 1, new FlatMember<Dial>("From", static model => KeptValues.Format(model.From), static (model, text) => KeptValues.TryValue<int>(text, out var value) && Set(model, value)));
        await using var app = await StartAsync(site, null, cancellationToken, kept: from);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync();
        var answers = new List<(string? Slot, string? Keep)>();

        await page.GotoAsync(Address(app) + "/inbox");
        var empty = await page.EvaluateAsync<string>("() => document.querySelector('form').elements._k.value");
        foreach (var value in (string[])["5", "6"])
        {
            var answered = page.WaitForResponseAsync(response => response.Request.Method == "POST");
            await page.EvalOnSelectorAsync("#from", "(input, value) => { input.value = value; input.dispatchEvent(new Event('change', { bubbles: true })); }", value);
            var response = await answered.WaitAsync(cancellationToken);
            answers.Add((await response.HeaderValueAsync("x-aioros-slot"), await response.HeaderValueAsync("x-aioros-keep")));
            await page.WaitForFunctionAsync($"() => document.querySelector('#chart').dataset.from === '{value}' && !document.querySelector('form').hasAttribute('aria-busy')").WaitAsync(cancellationToken);
        }

        var held = await page.EvaluateAsync<string>("() => document.querySelector('form').elements._k.value");
        var chosen = page.WaitForResponseAsync(response => response.Request.Method == "POST");
        await page.ClickAsync("#area");
        await chosen.WaitAsync(cancellationToken);
        await page.WaitForFunctionAsync("() => !document.querySelector('form').hasAttribute('aria-busy')").WaitAsync(cancellationToken);

        Assert.Equal(string.Empty, empty);
        Assert.Equal(["0", "0"], answers.Select(static answer => answer.Slot));
        Assert.All(answers, static answer => Assert.False(string.IsNullOrEmpty(answer.Keep)));
        Assert.NotEqual(answers[0].Keep, answers[1].Keep);
        Assert.Equal(answers[1].Keep, held);
        Assert.Equal([10, 5, 6], restored);
        Assert.Equal("6", await page.GetAttributeAsync("#chart", "data-from"));
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-970")]
    public async Task APageAnsweredInsideItsKeptLayoutCarriesItsOwnKeptStateAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var site = new Site();
        var restored = new List<int>();
        const string Layout = "<nav><a id=\"to-other\" href=\"/other\">Other</a><a id=\"to-inbox\" href=\"/inbox\">Inbox</a></nav>";
        static RenderPlan Around(IEnumerable<IPlanNode> page) => new([], [new LiteralNode(Layout + PageRegion.Open), .. page, new LiteralNode(PageRegion.Close), KeepNode.Instance], []);
        site.Engine.Plan = Around(Plan.Body);
        site.Engine.PlanFor = page => page.Route == "/inbox" ? site.Engine.Plan : Around([new LiteralNode("<p id=\"other\">Other</p>")]);
        site.Engine.Fields = true;
        site.Engine.Command = models =>
        {
            var dial = (Dial)models[0]!;
            var form = site.Engine.Posted!;
            restored.Add(dial.From);
            dial.From = form.GetValueOrDefault("_chg") == "0" ? int.Parse(form["f0"], CultureInfo.InvariantCulture) : dial.From;
            return ValueTask.CompletedTask;
        };
        var from = FlatSnapshots.Of(0, 1, new FlatMember<Dial>("From", static model => KeptValues.Format(model.From), static (model, text) => KeptValues.TryValue<int>(text, out var value) && Set(model, value)));
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddHttpContextAccessor();
        DataProtectionStateSeal.AddStateSeal(builder.Services);
        await using var app = builder.Build();
        app.MapAiorosPages([
            new PageDefinition("/inbox", "Pages/inbox/Page.axaml", _ => new Dial(), []) { Snapshot = from },
            new PageDefinition("/other", "Pages/other/Page.axaml", _ => new Dial(), []) { Snapshot = from },
        ]);
        await app.StartAsync(cancellationToken);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync();
        var navigations = new List<(string? Partial, string? Keep)>();

        await page.GotoAsync(Address(app) + "/other");
        await page.GotoAsync(Address(app) + "/inbox");
        await ChangeAsync(page, "5", cancellationToken);
        foreach (var (link, shown) in new[] { ("#to-other", "#other"), ("#to-inbox", "#from") })
        {
            var navigated = page.WaitForResponseAsync(response => response.Request.Method == "GET" && response.Request.Headers.ContainsKey("x-aioros-navigation"));
            await page.ClickAsync(link);
            var navigation = await navigated.WaitAsync(cancellationToken);
            navigations.Add((await navigation.HeaderValueAsync("x-aioros-partial"), await navigation.HeaderValueAsync("x-aioros-keep")));
            await page.WaitForSelectorAsync(shown).WaitAsync(cancellationToken);
        }

        var held = await page.EvaluateAsync<string>("() => document.querySelector('form').elements._k?.value ?? ''");
        await ChangeAsync(page, "7", cancellationToken);

        Assert.Equal([("1", string.Empty), ("1", string.Empty)], navigations);
        Assert.Equal(string.Empty, held);
        Assert.Equal([10, 10], restored);
    }

    private static bool Set(Dial dial, int value)
    {
        dial.From = value;
        return true;
    }

    /// <summary>Notes the hashes a post carries; the first one is answered with a view's region when asked, as a view's command would be.</summary>
    private static Task PostAsync(IRoute route, List<string?> posts, bool answersView)
    {
        if (route.Request.Method != "POST")
        {
            return route.ContinueAsync();
        }

        posts.Add(route.Request.Headers.TryGetValue("x-aioros-slots", out var hashes) ? hashes : null);
        return posts.Count == 1 && answersView
            ? route.FulfillAsync(new() { Status = 200, ContentType = "text/html", Headers = new Dictionary<string, string> { ["X-Aioros-View"] = "0" }, Body = "<div data-aioros-view=\"0\">Pushed</div>" })
            : route.ContinueAsync();
    }

    private static async Task ChangeAsync(IPage page, string value, CancellationToken cancellationToken)
    {
        var answered = page.WaitForResponseAsync(response => response.Request.Method == "POST");
        await page.EvalOnSelectorAsync("#from", "(input, value) => { input.value = value; input.dispatchEvent(new Event('change', { bubbles: true })); }", value);
        await answered.WaitAsync(cancellationToken);
        await page.WaitForFunctionAsync("() => !document.querySelector('form').hasAttribute('aria-busy')").WaitAsync(cancellationToken);
    }

    private static string Address(WebApplication app) => app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();

    private static async Task<WebApplication> StartAsync(Site site, Dial? dial, CancellationToken cancellationToken, bool live = false, PageSnapshot? kept = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddHttpContextAccessor();
        if (kept is not null)
        {
            DataProtectionStateSeal.AddStateSeal(builder.Services);
        }

        var app = builder.Build();
        app.MapAiorosPages([new PageDefinition("/inbox", "Pages/inbox/Page.axaml", _ => dial ?? new Dial(), [], Live: live) { Snapshot = kept }]);
        await app.StartAsync(cancellationToken);
        return app;
    }

    private sealed class Dial : IPageModel
    {
        public string Title => "Dial";

        public int From { get; set; } = 10;
    }
}
