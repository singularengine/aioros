using System.ComponentModel;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Aioros.Targets.Ssr.Tests.Pages;

public sealed class LiveStateScriptTests
{
    [Fact]
    [Trait("AC", "SSR-261")]
    public async Task EachTabsLivePageKeepsItsOwnStateAsync()
    {
        var models = new List<Model>();
        Model? pressed = null;
        var site = new Site();
        site.Engine.Plan = new RenderPlan([], [
            new LiteralNode("<p id=\"title\">"), new ValueNode(static model => ((Model)model!).Title),
            new LiteralNode("</p><button type=\"submit\" name=\"_btn\" value=\"0|\" id=\"go\">Go</button>"),
        ], []);
        site.Engine.Outcome = new PostOutcome(PostStatus.Rendered, FakeEngine.Page(reusable: false) with { Plan = site.Engine.Plan });
        site.Engine.Command = models =>
        {
            pressed = (Model)models[0]!;
            pressed.Title = "Pressed";
            return ValueTask.CompletedTask;
        };
        var page = new PageDefinition("/inbox", "Pages/inbox/Page.axaml", _ =>
        {
            var model = new Model("Start");
            models.Add(model);
            return model;
        }, [], Live: true);
        await using var app = await HostAsync(site, page);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var first = await OpenAsync(browser, app);
        var second = await OpenAsync(browser, app);
        var streams = 0;
        first.Request += (_, request) => streams += request.Url.Contains("/live", StringComparison.Ordinal) ? 1 : 0;

        var answered = first.WaitForResponseAsync(static response => response.Request.Method == "POST");
        await first.ClickAsync("#go");
        await answered;
        await first.WaitForFunctionAsync("() => document.getElementById('title').textContent === 'Pressed'", null, new() { PollingInterval = 10 });
        pressed!.Title = "Played";
        await first.WaitForFunctionAsync("() => document.getElementById('title').textContent === 'Played'", null, new() { PollingInterval = 10 });

        Assert.Equal("Start", await second.TextContentAsync("#title"));
        Assert.Equal(0, streams);
        Assert.Contains(pressed, models);
        Assert.All(models.Where(model => model != pressed), static model => Assert.Equal("Start", model.Title));
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-451")]
    public async Task APostsAnswerOlderThanThePushesShownLeavesThemAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var live = new List<Noted>();
        var site = new Site();
        site.Engine.Plan = new RenderPlan([], [
            new LiteralNode("<p id=\"title\">"), new ValueNode(static model => ((Noted)model!).Title),
            new LiteralNode("</p><p id=\"note\">"), new ValueNode(static model => ((Noted)model!).Note),
            new LiteralNode("</p><button type=\"submit\" name=\"_btn\" value=\"0|\" id=\"go\">Go</button>"),
        ], []);
        site.Engine.Outcome = new PostOutcome(PostStatus.Rendered, FakeEngine.Page(reusable: false) with { Plan = site.Engine.Plan });
        site.Engine.Command = static models =>
        {
            var model = (Noted)models[0]!;
            if (model.Title == "Start")
            {
                model.Title = "Pressed";
            }
            else
            {
                model.Note = "Noted";
            }

            return ValueTask.CompletedTask;
        };
        var page = new PageDefinition("/inbox", "Pages/inbox/Page.axaml", _ =>
        {
            var model = new Noted();
            live.Add(model);
            return model;
        }, [], Live: true);
        var plain = new PageDefinition("/plain", "Pages/plain/Page.axaml", static _ => new Noted(), []);
        var held = new Held();
        await using var app = await HostAsync(site, [page, plain], held);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var tab = await OpenAsync(browser, app);
        var kept = new List<string?>();
        tab.Response += (_, response) =>
        {
            if (response.Request.Method == "POST")
            {
                kept.Add(response.Headers.GetValueOrDefault("x-aioros-live-kept"));
            }
        };

        var first = held.Next();
        await tab.ClickAsync("#go");
        await first.Answered.Task.WaitAsync(cancellationToken);
        await tab.WaitForFunctionAsync("() => document.getElementById('title').textContent === 'Pressed'", null, new() { PollingInterval = 10 });
        live.Single(static model => model.Title == "Pressed").Title = "Played";
        await tab.WaitForFunctionAsync("() => document.getElementById('title').textContent === 'Played'", null, new() { PollingInterval = 10 });
        first.Release.SetResult();
        await tab.WaitForFunctionAsync("() => !document.querySelector('form').hasAttribute('aria-busy')", null, new() { PollingInterval = 10 }).WaitAsync(cancellationToken);
        var afterHeld = await tab.TextContentAsync("#title");
        await tab.ClickAsync("#go");
        await tab.WaitForFunctionAsync("() => document.getElementById('note').textContent === 'Noted' && !document.querySelector('form').hasAttribute('aria-busy')", null, new() { PollingInterval = 10 }).WaitAsync(cancellationToken);
        var other = await (await browser.NewContextAsync()).NewPageAsync();
        await other.GotoAsync(Address(app) + "/plain");
        var third = held.Next();
        await other.ClickAsync("#go");
        await third.Answered.Task.WaitAsync(cancellationToken);
        third.Release.SetResult();
        await other.WaitForFunctionAsync("() => !document.querySelector('form').hasAttribute('aria-busy')", null, new() { PollingInterval = 10 }).WaitAsync(cancellationToken);

        Assert.Equal("Played", afterHeld);
        Assert.Equal(["0", "2"], kept);
        Assert.Equal("Pressed", await other.TextContentAsync("#title"));
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-605")]
    public async Task ALivePushLeavesTheNoticesTheVisitorSeesAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var live = new List<Noted>();
        var site = new Site();
        site.Engine.Plan = new RenderPlan([], [
            new LiteralNode("<p id=\"title\">"), new ValueNode(static model => ((Noted)model!).Title),
            new LiteralNode("</p><button type=\"submit\" name=\"_btn\" value=\"0|\" id=\"go\">Go</button>"),
        ], []);
        var answered = new RenderPlan([], [.. site.Engine.Plan.Body, new LiteralNode("<div popover=\"manual\" class=\"notice\" id=\"toast\">Sent</div>")], []);
        site.Engine.Outcome = new PostOutcome(PostStatus.Rendered, FakeEngine.Page(reusable: false) with { Plan = answered });
        site.Engine.Command = static models =>
        {
            ((Noted)models[0]!).Title = "Pressed";
            return ValueTask.CompletedTask;
        };
        var page = new PageDefinition("/inbox", "Pages/inbox/Page.axaml", _ =>
        {
            var model = new Noted();
            live.Add(model);
            return model;
        }, [], Live: true);
        await using var app = await HostAsync(site, page);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var tab = await OpenAsync(browser, app);

        var posted = tab.WaitForResponseAsync(static response => response.Request.Method == "POST");
        await tab.ClickAsync("#go");
        await posted.WaitAsync(cancellationToken);
        await tab.WaitForFunctionAsync("() => document.getElementById('toast')?.matches(':popover-open') && !document.querySelector('form').hasAttribute('aria-busy')", null, new() { PollingInterval = 10 }).WaitAsync(cancellationToken);
        live.Single(static model => model.Title == "Pressed").Title = "Played";
        await tab.WaitForFunctionAsync("() => document.getElementById('title').textContent === 'Played'", null, new() { PollingInterval = 10 }).WaitAsync(cancellationToken);

        Assert.True(await tab.EvaluateAsync<bool>("() => document.getElementById('toast')?.matches(':popover-open') ?? false"));
    }

    /// <summary>Opens the page in a tab of its own, once the stream it opens with the page's plan named its connection.</summary>
    private static async Task<IPage> OpenAsync(IBrowser browser, WebApplication app)
    {
        var page = await (await browser.NewContextAsync()).NewPageAsync();
        await page.RunAndWaitForResponseAsync(
            () => page.GotoAsync(Address(app) + "/inbox"),
            static response => response.Url.Contains("/live?", StringComparison.Ordinal) && response.Url.Contains("plan=", StringComparison.Ordinal));
        await page.WaitForFunctionAsync("() => document.documentElement.hasAttribute('data-aioros-live')", null, new() { PollingInterval = 10 });
        return page;
    }

    private static string Address(WebApplication app) => app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();

    private static Task<WebApplication> HostAsync(Site site, PageDefinition page) => HostAsync(site, [page], null);

    private static async Task<WebApplication> HostAsync(Site site, PageDefinition[] pages, Held? held)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddHttpContextAccessor();
        var app = builder.Build();
        if (held is not null)
        {
            app.Use(held.HoldAsync);
        }

        app.MapAiorosPages(pages);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    /// <summary>A post's answer the server holds once it is written, until the test releases it.</summary>
    private sealed record Hold(TaskCompletionSource Answered, TaskCompletionSource Release);

    /// <summary>Holds the answer of the post that follows each <see cref="Next"/>, letting every other request through.</summary>
    private sealed class Held
    {
        private Hold? _next;

        public Hold Next()
        {
            var hold = new Hold(new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously), new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
            Volatile.Write(ref _next, hold);
            return hold;
        }

        public async Task HoldAsync(HttpContext http, RequestDelegate next)
        {
            if (!HttpMethods.IsPost(http.Request.Method) || Interlocked.Exchange(ref _next, null) is not { } hold)
            {
                await next(http);
                return;
            }

            var body = http.Response.Body;
            using var written = new MemoryStream();
            http.Response.Body = written;
            await next(http);
            hold.Answered.SetResult();
            await hold.Release.Task;
            http.Response.Body = body;
            written.Position = 0;
            await written.CopyToAsync(body, http.RequestAborted);
        }
    }

    private sealed class Noted : IPageModel, INotifyPropertyChanged
    {
        private string _title = "Start";

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Title
        {
            get => _title;
            set
            {
                _title = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Title)));
            }
        }

        public string Note { get; set; } = "None";
    }
}
