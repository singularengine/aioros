using System.Collections.Immutable;
using System.ComponentModel;
using System.Globalization;
using System.Threading.Channels;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Tests.Snapshots;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Aioros.Targets.Ssr.Tests.Pages;

public sealed class InstantAnswerScriptTests
{
    private const int Rows = 30;

    private const string Frames = "() => { window.shown = []; const record = () => { window.shown.push(document.querySelector('#stack').className + '|' + (document.querySelector('#title')?.textContent ?? '')); requestAnimationFrame(record); }; record(); }";

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-977")]
    public async Task AWarmUpAnswersWhatAViewOnlyCommandChangesAndChangesNothingKeptAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var phone = await PhoneSite.StartAsync(cancellationToken);
        var page = await phone.OpenAsync();
        var warmed = page.WaitForResponseAsync(response => response.Request.Headers.ContainsKey("x-aioros-instant"));

        await page.DispatchEventAsync("#row-s4", "pointerdown", new { bubbles = true, pointerType = "touch" });
        var warm = await warmed.WaitAsync(cancellationToken);
        var body = await warm.TextAsync();
        var pushes = await page.EvaluateAsync<int>("() => window.pushed");
        await phone.RenameAsync(page, "s30", "Zed");

        Assert.Equal(200, warm.Status);
        Assert.Contains("application/json", await warm.HeaderValueAsync("content-type") ?? string.Empty, StringComparison.Ordinal);
        Assert.StartsWith("{\"p\":[", body, StringComparison.Ordinal);
        Assert.Contains("Chat s4", body, StringComparison.Ordinal);
        Assert.Equal(string.Empty, phone.World.Held!.Open);
        Assert.DoesNotContain(phone.World.Held, phone.World.Ran());
        Assert.Single(phone.World.Ran());
        Assert.Equal("off", await page.GetAttributeAsync("#stack", "class"));
        Assert.Equal(pushes + 1, await page.EvaluateAsync<int>("() => window.pushed"));
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-978")]
    public async Task AWarmUpOfAnythingElseIsAnsweredWithNoContentAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var phone = await PhoneSite.StartAsync(cancellationToken);
        var page = await phone.OpenAsync();
        string[] pressed = [await page.GetAttributeAsync("#save", "value") ?? string.Empty, await page.GetAttributeAsync("#locked", "value") ?? string.Empty, "99999|x"];

        var statuses = await page.EvaluateAsync<int[]>("""
            async values => {
              const out = [];
              for (const value of values) {
                const data = new FormData(document.querySelector('form'));
                data.set('_btn', value);
                const answer = await fetch(location.href, { method: 'POST', body: new URLSearchParams(data), headers: { 'X-Aioros-Instant': '1', 'X-Aioros-Navigation': '1', 'X-Aioros-Plan': document.querySelector('meta[name=aioros-plan]').content } });
                out.push(answer.status);
              }
              return out;
            }
            """, pressed);

        Assert.Equal([204, 204, 204], statuses);
        Assert.Empty(phone.World.Ran());
        Assert.Equal(0, phone.World.Held!.Saved);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-979")]
    public async Task AClickOnAWarmedViewOnlyButtonShowsItsAnswerBeforeThePostsAnswerAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var phone = await PhoneSite.StartAsync(cancellationToken);
        var page = await phone.OpenAsync();
        var held = await PhoneSite.HoldPostsAsync(page);
        await PhoneSite.WarmAsync(page, "#row-s4");

        await page.ClickAsync("#row-s4");
        var post = await held.Reader.ReadAsync(cancellationToken);
        await page.WaitForFunctionAsync("() => document.querySelector('#stack').className === 'on' && document.querySelector('#title').textContent === 'Chat s4'").WaitAsync(cancellationToken);
        await page.EvaluateAsync("() => { window.changed = 0; new MutationObserver(records => window.changed += records.length).observe(document.querySelector('.aioros-body'), { subtree: true, childList: true, attributes: true, characterData: true }); }");
        var answered = page.WaitForResponseAsync(response => response.Request.Method == "POST" && !response.Request.Headers.ContainsKey("x-aioros-instant"));
        await post.ContinueAsync();
        var answer = await answered.WaitAsync(cancellationToken);
        await page.WaitForFunctionAsync("() => !document.querySelector('form').hasAttribute('aria-busy')").WaitAsync(cancellationToken);

        Assert.Contains("application/json", await answer.HeaderValueAsync("content-type") ?? string.Empty, StringComparison.Ordinal);
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.changed"));
        Assert.Equal("s4", phone.World.Held!.Open);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-980")]
    public async Task APredictionALiveUpdateOrTheServerOverridesIsReplacedOnceWithNoStepBackAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var phone = await PhoneSite.StartAsync(cancellationToken);
        var page = await phone.OpenAsync();
        var held = await PhoneSite.HoldPostsAsync(page);
        await PhoneSite.WarmAsync(page, "#row-s4");
        await page.EvaluateAsync(Frames);

        await page.ClickAsync("#row-s4");
        var post = await held.Reader.ReadAsync(cancellationToken);
        await page.WaitForFunctionAsync("() => document.querySelector('#title')?.textContent === 'Chat s4'").WaitAsync(cancellationToken);
        await phone.RenameAsync(page, "s4", "Renamed");
        var shownOverPush = await page.EvaluateAsync<string>("() => document.querySelector('#stack').className + '|' + document.querySelector('#title').textContent");
        await post.ContinueAsync();
        await page.WaitForFunctionAsync("() => document.querySelector('#title')?.textContent === 'Renamed' && !document.querySelector('form').hasAttribute('aria-busy')").WaitAsync(cancellationToken);
        var frames = Shown(await page.EvaluateAsync<string[]>("() => window.shown"));

        Assert.Equal("on|Chat s4", shownOverPush);
        Assert.Equal(["off|", "on|Chat s4", "on|Renamed"], frames);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-981")]
    public async Task ASecondPressWhileAPostIsInFlightWaitsForItsAnswerAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var phone = await PhoneSite.StartAsync(cancellationToken);
        var page = await phone.OpenAsync();
        var held = await PhoneSite.HoldPostsAsync(page);
        await PhoneSite.WarmAsync(page, "#row-s4");
        await page.EvaluateAsync(Frames);
        var order = Channel.CreateUnbounded<string>();
        page.Request += (_, request) => Note(order, request, "post");
        page.Response += (_, response) => Note(order, response.Request, "answer");

        await page.ClickAsync("#row-s4");
        var first = await held.Reader.ReadAsync(cancellationToken);
        await page.WaitForFunctionAsync("() => document.querySelector('#stack').className === 'on'").WaitAsync(cancellationToken);
        await page.ClickAsync("#back");
        await first.ContinueAsync();
        var second = await held.Reader.ReadAsync(cancellationToken);
        var pressed = second.Request.PostData ?? string.Empty;
        await second.ContinueAsync();
        await page.WaitForFunctionAsync("() => document.querySelector('#stack').className === 'off' && !document.querySelector('form').hasAttribute('aria-busy')").WaitAsync(cancellationToken);
        var frames = Shown(await page.EvaluateAsync<string[]>("() => window.shown"));

        Assert.Equal(["post", "answer", "post", "answer"], await ReadAsync(order, 4));
        Assert.Contains(Uri.EscapeDataString(await page.GetAttributeAsync("#back", "value") ?? "-"), pressed, StringComparison.Ordinal);
        Assert.Equal(["off|", "on|Chat s4", "off|"], frames);
        Assert.Equal(string.Empty, phone.World.Held!.Open);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-982")]
    public async Task ASwipeAcrossTheRowsRunsNoCommandAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var phone = await PhoneSite.StartAsync(cancellationToken);
        var page = await phone.OpenAsync(touch: true);
        var address = page.Url;
        var posts = new List<bool>();
        page.Request += (_, request) =>
        {
            if (request.Method == "POST")
            {
                posts.Add(request.Headers.ContainsKey("x-aioros-instant"));
            }
        };
        var session = await page.Context.NewCDPSessionAsync(page);
        var start = await page.EvaluateAsync<double[]>("() => { const row = [...document.querySelectorAll('.row')].filter(row => row.getBoundingClientRect().bottom < innerHeight).pop().getBoundingClientRect(); return [row.left + row.width / 2, row.top + row.height / 2]; }");
        var (x, bottom, top) = (start[0], start[1], 40.0);
        await page.EvaluateAsync("() => { window.ended = 0; addEventListener('touchend', () => window.ended++); }");

        await TouchAsync(session, "touchStart", (x, bottom));
        for (var step = 1; step <= Rows; step++)
        {
            await TouchAsync(session, "touchMove", (x, bottom - (bottom - top) * step / Rows));
        }

        await TouchAsync(session, "touchEnd", null);
        await page.WaitForFunctionAsync("() => window.ended === 1").WaitAsync(cancellationToken);
        await phone.RenameAsync(page, "s30", "Zed");

        Assert.All(posts, Assert.True);
        Assert.True(posts.Count <= 1);
        Assert.Equal("off", await page.GetAttributeAsync("#stack", "class"));
        Assert.Equal(address, page.Url);
        Assert.Equal(string.Empty, phone.World.Held!.Open);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-983")]
    public async Task ADataCommandIsShownWhenItsPostIsAnsweredAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var phone = await PhoneSite.StartAsync(cancellationToken);
        var page = await phone.OpenAsync();
        var held = await PhoneSite.HoldPostsAsync(page);
        var warmUps = 0;
        page.Request += (_, request) => warmUps += request.Headers.ContainsKey("x-aioros-instant") ? 1 : 0;

        await page.DispatchEventAsync("#save", "pointerdown", new { bubbles = true, pointerType = "touch" });
        await page.ClickAsync("#save");
        var post = await held.Reader.ReadAsync(cancellationToken);
        var before = await page.TextContentAsync("#saved");
        await post.ContinueAsync();
        await page.WaitForFunctionAsync("() => document.querySelector('#saved').textContent === '1'").WaitAsync(cancellationToken);

        Assert.Equal(0, warmUps);
        Assert.Equal("0", before);
        Assert.Equal(1, phone.World.Held!.Saved);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-984")]
    public async Task AnOpenPopoverWhoseAnchorThePredictionHidesStaysWhereItWasAsync()
    {
        const string Place = "() => { const p = document.getElementById('p'), r = p.getBoundingClientRect(); return [p.matches(':popover-open') ? 1 : 0, Math.round(r.left), Math.round(r.top)]; }";
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var phone = await PhoneSite.StartAsync(cancellationToken, popover: true);
        var page = await phone.OpenAsync();
        await page.WaitForFunctionAsync("() => document.getElementById('p').matches(':popover-open')").WaitAsync(cancellationToken);
        var before = await page.EvaluateAsync<int[]>(Place);
        var held = await PhoneSite.HoldPostsAsync(page);
        await PhoneSite.WarmAsync(page, "#row-s4");

        await page.EvaluateAsync("() => document.getElementById('row-s4').click()");
        var post = await held.Reader.ReadAsync(cancellationToken);
        await page.WaitForFunctionAsync("() => document.querySelector('#stack').className === 'on'").WaitAsync(cancellationToken);
        var predicted = await page.EvaluateAsync<int[]>(Place);
        await post.ContinueAsync();
        await page.WaitForFunctionAsync("() => !document.querySelector('form').hasAttribute('aria-busy')").WaitAsync(cancellationToken);
        var answered = await page.EvaluateAsync<int[]>(Place);

        Assert.True(before[1] >= 100 && before[2] >= 100);
        Assert.Equal(before, predicted);
        Assert.Equal(before, answered);
    }

    private static void Note(Channel<string> order, IRequest request, string what)
    {
        if (request.Method == "POST" && !request.Headers.ContainsKey("x-aioros-instant"))
        {
            order.Writer.TryWrite(what);
        }
    }

    private static async Task<List<string>> ReadAsync(Channel<string> order, int count)
    {
        var read = new List<string>();
        while (read.Count < count)
        {
            read.Add(await order.Reader.ReadAsync(TestContext.Current.CancellationToken));
        }

        return read;
    }

    private static List<string> Shown(string[] frames)
    {
        var shown = new List<string>();
        foreach (var frame in frames)
        {
            if (shown.Count == 0 || shown[^1] != frame)
            {
                shown.Add(frame);
            }
        }

        return shown;
    }

    private static Task<System.Text.Json.JsonElement?> TouchAsync(ICDPSession session, string type, (double X, double Y)? point) =>
        session.SendAsync("Input.dispatchTouchEvent", new Dictionary<string, object>
        {
            ["type"] = type,
            ["touchPoints"] = point is { } at ? new[] { new Dictionary<string, object> { ["x"] = at.X, ["y"] = at.Y } } : Array.Empty<object>(),
        });

    /// <summary>The chats every model of the page reads, as a loader's data is the same for each, and what ran the open command.</summary>
    private sealed class World
    {
        private ImmutableDictionary<string, string> _names = Enumerable.Range(1, Rows).ToImmutableDictionary(static index => "s" + index.ToString(CultureInfo.InvariantCulture), static index => "Chat s" + index.ToString(CultureInfo.InvariantCulture));
        private ImmutableList<Phone> _ran = [];
        private Phone? _held;

        /// <summary>The model the page's live connection holds: the last one its stream started watching.</summary>
        public Phone? Held => Volatile.Read(ref _held);

        public string Name(string id) => Volatile.Read(ref _names)[id];

        public void Rename(string id, string name) => ImmutableInterlocked.Update(ref _names, names => names.SetItem(id, name));

        public void Hold(Phone phone) => Volatile.Write(ref _held, phone);

        public void Opened(Phone phone) => ImmutableInterlocked.Update(ref _ran, ran => ran.Add(phone));

        public ImmutableList<Phone> Ran() => Volatile.Read(ref _ran);
    }

    private sealed class Phone : IPageModel, INotifyPropertyChanged
    {
        private string _open = string.Empty;
        private int _saved;

        public Phone(World world)
        {
            World = world;
            Chats = [.. Enumerable.Range(1, Rows).Select(index => new Chat(this, "s" + index.ToString(CultureInfo.InvariantCulture)))];
        }

        private PropertyChangedEventHandler? _changed;

        public event PropertyChangedEventHandler? PropertyChanged
        {
            add
            {
                _changed += value;
                World.Hold(this);
            }

            remove => _changed -= value;
        }

        public World World { get; }

        public string Title => "Chats";

        public ImmutableArray<Chat> Chats { get; }

        public string Open
        {
            get => _open;
            set
            {
                _open = value;
                Changed(nameof(Open));
            }
        }

        public int Saved
        {
            get => _saved;
            set
            {
                _saved = value;
                Changed(nameof(Saved));
            }
        }

        public void Changed(string name) => _changed?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    private sealed record Chat(Phone Phone, string Id)
    {
        public string Name => Phone.World.Name(Id);
    }

    private sealed class Commands : IFieldResolver
    {
        public FieldBinding? Binding(SlotSpec field) => null;

        public FieldCommand? Command(SlotSpec field) => field.Kind switch
        {
            "open" => new FieldCommand(static scope => ((Chat)scope!).Id, static (scope, parameter) =>
            {
                var chat = (Chat)scope!;
                chat.Phone.Open = (string)parameter!;
                chat.Phone.World.Opened(chat.Phone);
                return ValueTask.CompletedTask;
            }),
            "close" => new FieldCommand(static _ => string.Empty, static (scope, _) =>
            {
                ((Phone)scope!).Open = string.Empty;
                return ValueTask.CompletedTask;
            }),
            "save" => new FieldCommand(static _ => string.Empty, static (scope, _) =>
            {
                ((Phone)scope!).Saved++;
                return ValueTask.CompletedTask;
            }),
            "locked" => new FieldCommand(static _ => string.Empty, static (_, _) => ValueTask.CompletedTask) { CanExecute = static (_, _) => false },
            _ => null,
        };
    }

    private sealed class PhoneSite(WebApplication app, World world) : IAsyncDisposable
    {
        private IPlaywright? _playwright;
        private IBrowser? _browser;

        public World World => world;

        public static async Task<PhoneSite> StartAsync(CancellationToken cancellationToken, bool popover = false)
        {
            var world = new World();
            var site = new Site(fields: new Commands());
            site.Engine.Plan = Plan(popover);
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddHttpContextAccessor();
            DataProtectionStateSeal.AddStateSeal(builder.Services);
            var app = builder.Build();
            var kept = FlatSnapshots.Of(0, 1,
                new FlatMember<Phone>("Open", static model => model.Open, static (model, text) => Set(model, text ?? string.Empty)),
                new FlatMember<Phone>("Saved", static model => model.Saved.ToString(CultureInfo.InvariantCulture), static (model, text) => int.TryParse(text, CultureInfo.InvariantCulture, out var saved) && Saved(model, saved)));
            app.MapAiorosPages([new PageDefinition("/phone", "Pages/phone/Page.axaml", _ => new Phone(world), [], Live: true) { Snapshot = kept, ViewCommands = ["CloseCommand", "LockedCommand", "OpenCommand"] }]);
            await app.StartAsync(cancellationToken);
            return new PhoneSite(app, world);
        }

        /// <summary>Opens the page and waits until its stream pushed its dynamics once, from which the script knows its view-only buttons.</summary>
        public async Task<IPage> OpenAsync(bool touch = false)
        {
            _playwright ??= await Playwright.CreateAsync();
            _browser ??= await _playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
            var context = await _browser.NewContextAsync(new() { ViewportSize = new() { Width = 390, Height = 844 }, HasTouch = touch, IsMobile = touch });
            var page = await context.NewPageAsync();
            await page.AddInitScriptAsync("window.pushed = 0; const Source = window.EventSource; window.EventSource = function (url) { const stream = new Source(url); stream.addEventListener('message', () => window.pushed++); return stream; };");
            var planned = page.WaitForRequestAsync(request => request.Url.Contains("/live?plan=", StringComparison.Ordinal));
            await page.GotoAsync(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First() + "/phone");
            await planned.WaitAsync(TestContext.Current.CancellationToken);
            await page.WaitForFunctionAsync("() => document.documentElement.dataset.aiorosLive !== undefined").WaitAsync(TestContext.Current.CancellationToken);
            await RenameAsync(page, "s29", "Yan");
            return page;
        }

        /// <summary>Renames a chat and waits until the page shows the push it causes.</summary>
        public async Task RenameAsync(IPage page, string id, string name)
        {
            var pushed = await page.EvaluateAsync<int>("() => window.pushed");
            world.Rename(id, name);
            world.Held!.Changed("Chats");
            await page.WaitForFunctionAsync("n => window.pushed > n", pushed).WaitAsync(TestContext.Current.CancellationToken);
        }

        /// <summary>Holds every post that presses a button on its way to the server, the warm-ups let through.</summary>
        public static async Task<Channel<IRoute>> HoldPostsAsync(IPage page)
        {
            var held = Channel.CreateUnbounded<IRoute>();
            await page.RouteAsync("**/phone", async route =>
            {
                if (route.Request.Method == "POST" && !route.Request.Headers.ContainsKey("x-aioros-instant"))
                {
                    held.Writer.TryWrite(route);
                    return;
                }

                await route.ContinueAsync();
            });
            return held;
        }

        /// <summary>Presses a button down until its warm-up is answered.</summary>
        public static async Task WarmAsync(IPage page, string selector)
        {
            var warmed = page.WaitForResponseAsync(response => response.Request.Headers.ContainsKey("x-aioros-instant"));
            await page.DispatchEventAsync(selector, "pointerdown", new { bubbles = true, pointerType = "mouse" });
            Assert.Equal(200, (await warmed.WaitAsync(TestContext.Current.CancellationToken)).Status);
        }

        public async ValueTask DisposeAsync()
        {
            if (_browser is not null)
            {
                await _browser.DisposeAsync();
            }

            _playwright?.Dispose();
            await app.DisposeAsync();
        }

        private static bool Set(Phone phone, string open)
        {
            phone.Open = open;
            return true;
        }

        private static bool Saved(Phone phone, int saved)
        {
            phone.Saved = saved;
            return true;
        }

        private static RenderPlan Plan(bool popover) => new([], [
            .. popover ? Anchored() : [],
            new LiteralNode("<div id=\"stack\" class=\""),
            new ValueNode(static model => ((Phone)model!).Open.Length > 0 ? "on" : "off"),
            new LiteralNode("\">"),
            new ConditionNode(static model => ((Phone)model!).Open.Length > 0, [
                new LiteralNode("<h2 id=\"title\">"),
                new ValueNode(static model => ((Phone)model!).World.Name(((Phone)model).Open)),
                new LiteralNode("</h2>"),
            ]),
            new LiteralNode("<button id=\"back\" type=\"submit\" name=\"_btn\" value=\""),
            new IdNode { Button = true, Field = new SlotSpec("close", "CloseCommand") },
            new LiteralNode("|\">Back</button></div><p id=\"saved\">"),
            new ValueNode(static model => ((Phone)model!).Saved.ToString(CultureInfo.InvariantCulture)),
            new LiteralNode("</p><button id=\"save\" type=\"submit\" name=\"_btn\" value=\""),
            new IdNode { Button = true, Field = new SlotSpec("save", "SaveCommand") },
            new LiteralNode("|\">Save</button><button id=\"locked\" type=\"submit\" name=\"_btn\" value=\""),
            new IdNode { Button = true, Field = new SlotSpec("locked", "LockedCommand") },
            new LiteralNode("|\">Locked</button><ul>"),
            new RepeatNode(static model => ((Phone)model!).Chats, [
                new LiteralNode("<li><button class=\"row\" style=\"display:block;height:48px;width:100%\" id=\"row-"),
                new ValueNode(static chat => ((Chat)chat!).Id),
                new LiteralNode("\" type=\"submit\" name=\"_btn\" value=\""),
                new IdNode { Button = true, Field = new SlotSpec("open", "OpenCommand") },
                new LiteralNode("|"),
                new ValueNode(static chat => ((Chat)chat!).Id),
                new LiteralNode("\">"),
                new ValueNode(static chat => ((Chat)chat!).Name),
                new LiteralNode("</button></li>"),
            ]),
            new LiteralNode("</ul>"),
        ], []);

        private static IPlanNode[] Anchored() =>
        [
            new LiteralNode("<style>[popover]{position:fixed;inset:auto;margin:0;padding:0;border:0;width:60px;height:20px}</style><div style=\"height:100px\"></div>"),
            new ConditionNode(static model => ((Phone)model!).Open.Length == 0, [
                new LiteralNode("<button type=\"button\" style=\"anchor-name:--p;display:block;width:80px;margin-left:300px\">Owner</button>"),
            ]),
            new LiteralNode("<div popover id=\"p\" data-aioros-open style=\"position-anchor:--p;position-area:bottom\">Inside</div>"),
        ];
    }
}
