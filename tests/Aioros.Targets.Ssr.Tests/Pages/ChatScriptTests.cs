using System.ComponentModel;
using System.Globalization;
using Aioros.Functions;
using Aioros.Pages;
using Aioros.Runtime.Caching;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Aioros.Targets.Ssr.Tests.Pages;

public sealed class ChatScriptTests
{
    private const string Idle = "() => !document.querySelector('form').hasAttribute('aria-busy')";

    private const string AtEnd = "() => document.getElementById('log').scrollTop >= -1";

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-1021")]
    public async Task APostsAnswerOlderThanAPushStillGivesTheFieldsItSentTheirValuesAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var note = "None";
        var site = new Site();
        site.Engine.Plan = new RenderPlan([], [
            new ViewNode(1, NoteKey, [new LiteralNode("<p id=\"note\">"), new ValueNode(static model => ((Note)model!).Text), new LiteralNode("</p>")], []),
            new LiteralNode("<p id=\"log\">"), new ValueNode(static model => ((Chat)model!).Log),
            new LiteralNode("</p><textarea name=\"t\">"), new ValueNode(static model => ((Chat)model!).Text),
            new LiteralNode("</textarea><button type=\"submit\" name=\"_btn\" value=\"0|\" id=\"send\">Send</button>"),
        ], []);
        site.Engine.Outcome = new PostOutcome(PostStatus.Rendered, FakeEngine.Page(reusable: false) with { Plan = site.Engine.Plan });
        Chat? posted = null;
        site.Engine.Command = models =>
        {
            posted = (Chat)models[0]!;
            posted.Log += site.Engine.Posted!["t"] + ";";
            posted.Text = string.Empty;
            return ValueTask.CompletedTask;
        };
        var page = new PageDefinition("/inbox", ChatPage, static _ => new Chat(), [], Live: true)
        {
            Views =
            [
                new ViewInstance(NoteKey, 1, new ViewDefinition("Views/Note.axaml", static _ => null)
                {
                    Loader = new LoaderDefinition(
                        (services, _, _) =>
                        {
                            services.GetRequiredService<IDataKeys>().Read("notes");
                            return ValueTask.FromResult(new LoaderOutcome(note));
                        },
                        static (_, data) => new Note((string)data!))
                    {
                        Receive = static (model, data) => ((Note)model).Text = (string)data!,
                    },
                }),
            ],
        };
        var held = new HeldAnswers();
        await using var app = await HostAsync(site, held, page);
        var versions = app.Services.GetRequiredService<DataVersions>();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var tab = await OpenAsync(browser, app).WaitAsync(cancellationToken);

        await tab.FillAsync("[name=t]", "hello");
        await PushedNoteAsync(tab, held, versions, () => note = "Newer", () => tab.ClickAsync("#send"), null);
        var cleared = await tab.EvaluateAsync<string>("() => [document.querySelector('[name=t]').value, document.getElementById('note').textContent].join('|')");
        await tab.FillAsync("[name=t]", "again");
        await PushedNoteAsync(tab, held, versions, () => note = "Newest", () => tab.ClickAsync("#send"), async () =>
        {
            await tab.EvaluateAsync("() => { const t = document.querySelector('[name=t]'); t.focus(); t.setSelectionRange(t.value.length, t.value.length); }");
            await tab.Keyboard.TypeAsync(" more");
        });
        var kept = await tab.EvaluateAsync<string>("() => document.querySelector('[name=t]').value");

        Assert.Equal("|Newer", cleared);
        Assert.Equal("again more", kept);
        Assert.Equal("hello;again;", posted?.Log);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-1022")]
    public async Task AFollowedViewerScrollsToItsEndWhenItsOwnPostAddsToItAsync()
    {
        var live = new List<Feed>();
        var site = new Site();
        site.Engine.Plan = new RenderPlan([], [
            new LiteralNode("<div id=\"log\" data-aioros-follow data-aioros-scroll-name=\"Log\" style=\"display:flex;flex-direction:column-reverse;overflow:auto;height:100px\"><div>"),
            new ValueNode(static model => string.Concat(Enumerable.Range(0, ((Feed)model!).Rows).Select(static row => $"<p style=\"height:40px;margin:0\">row {row}</p>")), Raw: true),
            new LiteralNode("</div></div><i id=\"n\">"), new ValueNode(static model => ((Feed)model!).Rows),
            new LiteralNode("</i><i id=\"sends\">"), new ValueNode(static model => ((Feed)model!).Sends),
            new LiteralNode("</i><button type=\"submit\" name=\"_btn\" value=\"0|\" id=\"send\" data-aioros-scrolls-after=\"Log\">Send</button><button type=\"submit\" name=\"_btn\" value=\"1|\" id=\"mark\">Mark</button><button type=\"submit\" name=\"_btn\" value=\"2|\" id=\"add\">Add</button>"),
        ], []);
        site.Engine.Outcome = new PostOutcome(PostStatus.Rendered, FakeEngine.Page(reusable: false) with { Plan = site.Engine.Plan });
        site.Engine.Command = models =>
        {
            var feed = (Feed)models[0]!;
            switch (site.Engine.Posted!["_btn"])
            {
                case "0|":
                    feed.Sends++;
                    break;
                case "2|":
                    feed.Rows++;
                    break;
            }

            return ValueTask.CompletedTask;
        };
        await using var app = await HostAsync(site, null, Live(() =>
        {
            var feed = new Feed();
            live.Add(feed);
            return feed;
        }));
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var tab = await OpenAsync(browser, app).WaitAsync(TestContext.Current.CancellationToken);
        var seen = new List<bool>();

        seen.Add(await tab.EvaluateAsync<bool>(AtEnd));
        await AwayAsync(tab);
        await PressAsync(tab, "#add", "n", 7);
        seen.Add(await tab.EvaluateAsync<bool>(AtEnd));
        var connection = live.Single(static feed => feed.Rows == 7);
        await AwayAsync(tab);
        connection.Rows++;
        await ShownAsync(tab, "n", 8);
        seen.Add(await tab.EvaluateAsync<bool>(AtEnd));
        await PressAsync(tab, "#mark", "n", 8);
        seen.Add(await tab.EvaluateAsync<bool>(AtEnd));
        await tab.EvaluateAsync("() => { document.getElementById('log').scrollTop = 0; }");
        connection.Rows++;
        await ShownAsync(tab, "n", 9);
        seen.Add(await tab.EvaluateAsync<bool>(AtEnd));
        await AwayAsync(tab);
        await PressAsync(tab, "#send", "sends", 1);
        seen.Add(await tab.EvaluateAsync<bool>(AtEnd));
        var shown = await tab.EvaluateAsync<bool>("() => document.getElementById('send').checkVisibility()");

        Assert.Equal([true, true, false, false, true, true], seen);
        Assert.True(shown);
    }

    private const string ChatPage = "Pages/chat/Page.axaml";

    private const string NoteKey = ChatPage + ":0.1";

    /// <summary>Presses the button, holds its answer until a push of the note's view, which leaves the text area out, is shown, then lets it through.</summary>
    private static async Task PushedNoteAsync(IPage tab, HeldAnswers held, DataVersions versions, Action change, Func<Task> press, Func<Task>? meanwhile)
    {
        var token = TestContext.Current.CancellationToken;
        var hold = held.Next();
        await press();
        await hold.Answered.Task.WaitAsync(token);
        change();
        var text = await tab.EvaluateAsync<string>("() => document.getElementById('note').textContent");
        versions.Invalidate("notes");
        await tab.WaitForFunctionAsync("was => document.getElementById('note').textContent !== was", text, new() { PollingInterval = 10 }).WaitAsync(token);
        if (meanwhile is not null)
        {
            await meanwhile();
        }

        hold.Release.SetResult();
        await tab.WaitForFunctionAsync(Idle, null, new() { PollingInterval = 10 }).WaitAsync(token);
    }

    private static Task<System.Text.Json.JsonElement?> AwayAsync(IPage tab) => tab.EvaluateAsync("() => { document.getElementById('log').scrollTop = -100; }");

    private static async Task PressAsync(IPage tab, string button, string counter, int value)
    {
        await tab.ClickAsync(button);
        await ShownAsync(tab, counter, value);
        await tab.WaitForFunctionAsync(Idle, null, new() { PollingInterval = 10 }).WaitAsync(TestContext.Current.CancellationToken);
    }

    private static Task<IJSHandle> ShownAsync(IPage tab, string counter, int value) =>
        tab.WaitForFunctionAsync("([id, n]) => document.getElementById(id).textContent === n", new object[] { counter, value.ToString(CultureInfo.InvariantCulture) }, new() { PollingInterval = 10 }).WaitAsync(TestContext.Current.CancellationToken);

    private static PageDefinition Live(Func<object> model) => new("/inbox", "Pages/inbox/Page.axaml", _ => model(), [], Live: true);

    private static async Task<IPage> OpenAsync(IBrowser browser, WebApplication app)
    {
        var page = await (await browser.NewContextAsync()).NewPageAsync();
        await page.RunAndWaitForResponseAsync(
            () => page.GotoAsync(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First() + "/inbox"),
            static response => response.Url.Contains("/live?", StringComparison.Ordinal) && response.Url.Contains("plan=", StringComparison.Ordinal));
        await page.WaitForFunctionAsync("() => document.documentElement.hasAttribute('data-aioros-live')", null, new() { PollingInterval = 10 });
        return page;
    }

    private static async Task<WebApplication> HostAsync(Site site, HeldAnswers? held, PageDefinition page)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddSingleton<DataVersions>().AddHttpContextAccessor();
        Aioros.Runtime.Pages.PageNavigatorRegistration.AddPageNavigator(builder.Services);
        var app = builder.Build();
        if (held is not null)
        {
            app.Use(held.HoldAsync);
        }

        app.MapAiorosPages([page]);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private sealed class Chat : IPageModel
    {
        public string Title => "Chat";

        public string Log { get; set; } = string.Empty;

        public string Text { get; set; } = "Write here";
    }

    private sealed class Note(string text)
    {
        public string Text { get; set; } = text;
    }

    private sealed class Feed : IPageModel, INotifyPropertyChanged
    {
        private int _rows = 6;

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Title => "Feed";

        public int Rows
        {
            get => _rows;
            set
            {
                _rows = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Rows)));
            }
        }

        public int Sends { get; set; }
    }
}
