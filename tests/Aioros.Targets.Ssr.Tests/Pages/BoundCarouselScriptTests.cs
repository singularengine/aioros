using System.Collections.Immutable;
using System.Globalization;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Documents;
using Aioros.Targets.Ssr.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Aioros.Targets.Ssr.Tests.Pages;

public sealed class BoundCarouselScriptTests
{
    [Fact]
    [Trait("AC", "ITEMS-124")]
    public async Task ABoundCarouselPostsEachMoveOnceAsync()
    {
        await using var carousel = await BoundCarousel.OpenAsync();

        var once = await carousel.MovesAsync(1, 1);
        var twice = await carousel.MovesAsync(2, 2, static _ => Task.CompletedTask);

        Assert.Equal(("1", "1:1", 1), once);
        Assert.Equal(("2,3", "3:3", 3), twice);
    }

    [Fact]
    [Trait("AC", "ITEMS-409")]
    public async Task AScrollendBeforeTheStripReachesItsSlideKeepsTheSlideItIsGoingToAsync()
    {
        await using var carousel = await BoundCarousel.OpenAsync();
        await carousel.MovesAsync(1, 1);
        await using var narrow = await BoundCarousel.OpenAsync(50);

        var superseded = await carousel.MovesAsync(2, 3, static page => page.EvaluateAsync("() => document.getElementById('s').dispatchEvent(new Event('scrollend'))"));
        var last = await narrow.SettledAsync(static page => page.ClickAsync("#n"), static async page =>
        {
            await page.ClickAsync("#n");
            await page.ClickAsync("#n");
        });
        var wheeled = await narrow.SettledAsync(static page => page.Mouse.WheelAsync(-400, 0));

        Assert.Equal(("2,3", "3:3", 3), superseded);
        Assert.Equal(("1,2,3", "3:3", 3), last);
        Assert.Equal(("0", "0:0", 0), wheeled);
    }

    [Fact]
    [Trait("AC", "ITEMS-160")]
    public async Task ACarouselFollowsTheSlideACommandSelectsAsync()
    {
        var model = new Slides();
        var site = new Site();
        site.Engine.Command = _ =>
        {
            if (site.Engine.Posted is { } posted && posted.TryGetValue("f0", out var index))
            {
                model.Index = int.Parse(index, CultureInfo.InvariantCulture) + (posted.ContainsKey("_btn") ? 1 : 0);
            }

            return ValueTask.CompletedTask;
        };
        site.Engine.Plan = new RenderPlan([], [
            new LiteralNode("<style>.st{display:flex;overflow-x:auto;scroll-snap-type:x mandatory;width:200px;scrollbar-width:none}.cs{flex:0 0 100%;scroll-snap-align:start;height:50px}</style>"
                + "<div id=\"c\" data-aioros-carousel data-change role=\"region\" aria-roledescription=\"carousel\"><div id=\"s\" data-aioros-strip class=\"st\">"),
            .. Enumerable.Range(0, 4).SelectMany(Slide),
            new LiteralNode("</div></div><button type=\"submit\" id=\"x\" name=\"_btn\" value=\"1|\">Next</button>"),
        ], []);
        await using var app = await HostAsync(site, model);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 800, Height = 600 } });
        var module = page.WaitForResponseAsync(response => response.Url.Contains(CarouselScript.Prefix, StringComparison.Ordinal));
        await page.GotoAsync(Address(app) + "/slides");
        await module.WaitAsync(TestContext.Current.CancellationToken);
        await page.EvaluateAsync("u => import(u).then(() => 0)", CarouselScript.Path);
        var posts = new List<string>();
        page.Request += (_, request) =>
        {
            if (request.Method == "POST")
            {
                var form = System.Web.HttpUtility.ParseQueryString(request.PostData ?? string.Empty);
                posts.Add((form["_btn"] is null ? "change " : "press ") + form["f0"]);
            }
        };
        async Task<string> PressedAsync(int index)
        {
            var answered = page.WaitForResponseAsync(response => response.Request.Method == "POST");
            await page.ClickAsync("#x");
            await (await answered).FinishedAsync();
            await page.WaitForFunctionAsync("i => Math.round(document.getElementById('s').scrollLeft) === i * 200 && !document.querySelector('form').hasAttribute('aria-busy')", index, new() { PollingInterval = 20, Timeout = 5000 }).WaitAsync(TestContext.Current.CancellationToken);
            await page.EvaluateAsync("() => new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)))");
            return await page.EvaluateAsync<string>("() => [...document.getElementById('s').children].findIndex(x => x.classList.contains('sel')) + ':' + document.querySelector('#s input').value");
        }

        var first = await PressedAsync(1);
        var second = await PressedAsync(2);

        Assert.Equal(("1:1", "2:2", 2), (first, second, model.Index));
        Assert.Equal(["press 0", "press 1"], posts);
    }

    private static IEnumerable<IPlanNode> Slide(int index) =>
    [
        new LiteralNode("<div class=\"cs"), new ConditionNode(model => ((Slides)model!).Index == index, [new LiteralNode(" sel")]), new LiteralNode("\">"),
        new ConditionNode(model => ((Slides)model!).Index == index, [new LiteralNode($"<input type=\"hidden\" name=\"f0\" value=\"{index}\">")]),
        new LiteralNode($"S{index}</div>"),
    ];

    private static string Address(WebApplication app) => app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();

    private static async Task<WebApplication> HostAsync(Site site, Slides model)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(site.Handler).AddSingleton(site.Cache).AddSingleton(site.Options).AddHttpContextAccessor();
        var app = builder.Build();
        app.MapAiorosPages([new PageDefinition("/slides", "Pages/slides/Page.axaml", _ => model, [])]);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private sealed class Slides : IPageModel
    {
        public string Title => "Slides";

        public int Index { get; set; }
    }

    private sealed class BoundCarousel : IAsyncDisposable
    {
        private const string Selection = "() => [...document.getElementById('s').children].findIndex(x => x.classList.contains('sel')) + ':' + document.querySelector('#s input').value";

        private readonly Slides _model = new();
        private readonly TaskCompletionSource _held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _width = 100;
        private readonly List<string> _posts = [];
        private WebApplication? _app;
        private IPlaywright? _playwright;
        private IBrowser? _browser;
        private IPage? _page;

        private IPage Page => _page!;

        public static async Task<BoundCarousel> OpenAsync(int width = 100)
        {
            var carousel = new BoundCarousel { _width = width };
            await carousel.StartAsync();
            return carousel;
        }

        public async Task<(string Posts, string Selected, int Model)> MovesAsync(int clicks, int ends, Func<IPage, Task>? whileScrolling = null)
        {
            _posts.Clear();
            var index = Math.Min(_model.Index + clicks, 3);
            for (var i = 0; i < clicks; i++)
            {
                await Page.ClickAsync("#n");
            }

            if (whileScrolling is not null)
            {
                await Page.WaitForFunctionAsync("() => document.getElementById('s').scrollLeft > 410").WaitAsync(TestContext.Current.CancellationToken);
                await whileScrolling(Page);
                _held.SetResult();
            }

            await Page.WaitForFunctionAsync("([i, e]) => window.ends >= e && Math.round(document.getElementById('s').scrollLeft) === i * 200 && !document.querySelector('form').hasAttribute('aria-busy')", new[] { index, ends }, new() { PollingInterval = 20 }).WaitAsync(TestContext.Current.CancellationToken);
            return (string.Join(',', _posts), await Page.EvaluateAsync<string>(Selection), _model.Index);
        }

        public async Task<(string Posts, string Selected, int Model)> SettledAsync(params Func<IPage, Task>[] steps)
        {
            _posts.Clear();
            var strip = (await Page.Locator("#s").BoundingBoxAsync())!;
            foreach (var step in steps)
            {
                var ends = await Page.EvaluateAsync<int>("() => window.ends");
                await Page.Mouse.MoveAsync(strip.X + (strip.Width / 2), strip.Y + (strip.Height / 2));
                await step(Page);
                await Page.WaitForFunctionAsync("e => window.ends > e && !document.querySelector('form').hasAttribute('aria-busy')", ends, new() { PollingInterval = 20 }).WaitAsync(TestContext.Current.CancellationToken);
            }

            return (string.Join(',', _posts), await Page.EvaluateAsync<string>(Selection), _model.Index);
        }

        public async ValueTask DisposeAsync()
        {
            if (_browser is not null)
            {
                await _browser.DisposeAsync();
            }

            _playwright?.Dispose();
            if (_app is not null)
            {
                await _app.DisposeAsync();
            }
        }

        private async Task StartAsync()
        {
            var site = new Site();
            site.Engine.Command = async _ =>
            {
                if (site.Engine.Posted?.TryGetValue("f0", out var posted) == true)
                {
                    _model.Index = int.Parse(posted, CultureInfo.InvariantCulture);
                    if (posted == "2" && _width == 100)
                    {
                        await _held.Task;
                    }
                }
            };
            site.Engine.Plan = new RenderPlan([], [
                new LiteralNode("<style>.st{display:flex;overflow-x:auto;scroll-snap-type:x mandatory;width:200px;scrollbar-width:none}.cs{flex:0 0 " + _width + "%;scroll-snap-align:start;height:50px}</style>"
                    + "<div id=\"c\" data-aioros-carousel data-change role=\"region\" aria-roledescription=\"carousel\"><div id=\"s\" data-aioros-strip class=\"st\">"),
                .. Enumerable.Range(0, 4).SelectMany(Slide),
                new LiteralNode("</div><button type=\"button\" id=\"n\" data-aioros-slide=\"1\">N</button></div>"),
            ], []);
            _app = await HostAsync(site, _model);
            _playwright = await Playwright.CreateAsync();
            _browser = await _playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
            _page = await _browser.NewPageAsync(new() { ViewportSize = new() { Width = 800, Height = 600 } });
            var module = _page.WaitForResponseAsync(response => response.Url.Contains(CarouselScript.Prefix, StringComparison.Ordinal));
            await _page.GotoAsync(Address(_app) + "/slides");
            await module.WaitAsync(TestContext.Current.CancellationToken);
            await _page.EvaluateAsync("u => import(u).then(() => 0)", CarouselScript.Path);
            await _page.EvaluateAsync("() => { window.ends = 0; document.getElementById('s').addEventListener('scrollend', () => window.ends++) }");
            _page.Request += (_, request) =>
            {
                if (request.Method == "POST")
                {
                    _posts.Add(System.Web.HttpUtility.ParseQueryString(request.PostData ?? string.Empty)["f0"] ?? "-");
                }
            };
        }
    }
}
