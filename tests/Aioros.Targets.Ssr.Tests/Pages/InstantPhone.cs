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

/// <summary>The phone page the instant answer tests press: thirty chat rows whose open command is view-only, a back button, a data command and a locked one, on a live page.</summary>
internal static class InstantPhone
{
    public const int Rows = 30;

    /// <summary>The chats every model of the page reads, as a loader's data is the same for each, and what ran the open command.</summary>
    internal sealed class World
    {
        private ImmutableDictionary<string, string> _names = Enumerable.Range(1, Rows).ToImmutableDictionary(static index => "s" + index.ToString(CultureInfo.InvariantCulture), static index => "Chat s" + index.ToString(CultureInfo.InvariantCulture));
        private ImmutableList<Phone> _ran = [];
        private Phone? _held;
        private int _warmUps;

        /// <summary>The model the page's live connection holds: the last one its stream started watching.</summary>
        public Phone? Held => Volatile.Read(ref _held);

        public string Name(string id) => Volatile.Read(ref _names)[id];

        public void Rename(string id, string name) => ImmutableInterlocked.Update(ref _names, names => names.SetItem(id, name));

        public void Hold(Phone phone) => Volatile.Write(ref _held, phone);

        public void Opened(Phone phone) => ImmutableInterlocked.Update(ref _ran, ran => ran.Add(phone));

        public ImmutableList<Phone> Ran() => Volatile.Read(ref _ran);

        /// <summary>The warm-ups that reached the server.</summary>
        public int WarmUps => Volatile.Read(ref _warmUps);

        public void WarmedUp() => Interlocked.Increment(ref _warmUps);
    }

    internal sealed class Phone : IPageModel, INotifyPropertyChanged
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

    internal sealed record Chat(Phone Phone, string Id)
    {
        public string Name => Phone.World.Name(Id);
    }

    internal sealed class Commands : IFieldResolver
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

    internal sealed class PhoneSite(WebApplication app, World world) : IAsyncDisposable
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
            app.Use(async (http, next) =>
            {
                if (http.Request.Headers.ContainsKey("X-Aioros-Instant"))
                {
                    world.WarmedUp();
                }

                await next(http);
            });
            var kept = FlatSnapshots.Of(0, 1,
                new FlatMember<Phone>("Open", static model => model.Open, static (model, text) => Set(model, text ?? string.Empty)),
                new FlatMember<Phone>("Saved", static model => model.Saved.ToString(CultureInfo.InvariantCulture), static (model, text) => int.TryParse(text, CultureInfo.InvariantCulture, out var saved) && Saved(model, saved)));
            app.MapAiorosPages([new PageDefinition("/phone", "Pages/phone/Page.axaml", _ => new Phone(world), [], Live: true) { Snapshot = kept, ViewCommands = ["CloseCommand", "LockedCommand", "OpenCommand"] }]);
            await app.StartAsync(cancellationToken);
            return new PhoneSite(app, world);
        }

        /// <summary>Opens the page and waits until its stream pushed its dynamics once, from which the script knows its view-only buttons; with a clock, the page's timers are stopped then and run only as the test runs them.</summary>
        public async Task<IPage> OpenAsync(bool touch = false, bool clock = false, int height = 844)
        {
            _playwright ??= await Playwright.CreateAsync();
            _browser ??= await _playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
            var context = await _browser.NewContextAsync(new() { ViewportSize = new() { Width = 390, Height = height }, HasTouch = touch, IsMobile = touch });
            var page = await context.NewPageAsync();
            await page.AddInitScriptAsync("window.pushed = 0; const Source = window.EventSource; window.EventSource = function (url) { const stream = new Source(url); stream.addEventListener('message', () => window.pushed++); return stream; };");
            var planned = page.WaitForRequestAsync(request => request.Url.Contains("/live?plan=", StringComparison.Ordinal));
            if (clock)
            {
                await page.Clock.InstallAsync();
            }

            await page.GotoAsync(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First() + "/phone");
            await planned.WaitAsync(TestContext.Current.CancellationToken);
            await page.WaitForFunctionAsync("() => document.documentElement.dataset.aiorosLive !== undefined").WaitAsync(TestContext.Current.CancellationToken);
            await RenameAsync(page, "s29", "Yan");
            if (clock)
            {
                await page.Clock.PauseAtAsync(DateTime.UtcNow.AddMinutes(1));
            }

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
