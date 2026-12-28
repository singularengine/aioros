using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.WebSockets;
using Aioros.DevTools.Browser;
using Aioros.DevTools.Pages;

namespace Aioros.DevTools.Tests;

public sealed class BrowserTests
{
    private const string Blank = "<!doctype html><html><body style=\"margin:0\"><p id=\"text\">page</p></body></html>";

    private static (int Width, int Height) PngSize(byte[] png)
    {
        Assert.Equal([0x89, 0x50, 0x4E, 0x47], png[..4]);
        return (BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)), BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)));
    }

    [Fact]
    [Trait("AC", "DEVTOOLS-01")]
    public async Task ChromiumIsStartedHeadlessAndEndedWithItsProfileAsync()
    {
        var chromium = await Browsers.LaunchAsync();
        var process = Process.GetProcessById(chromium.ProcessId);
        var arguments = (await File.ReadAllTextAsync($"/proc/{chromium.ProcessId}/cmdline", Browsers.Cancel)).Split("\0 ".ToCharArray());
        var profile = chromium.Profile;
        var version = await chromium.Browser.VersionAsync(Browsers.Cancel);

        await chromium.DisposeAsync();

        Assert.Contains("--headless=new", arguments);
        Assert.Contains("--disable-background-timer-throttling", arguments);
        Assert.Contains("--disable-renderer-backgrounding", arguments);
        Assert.Contains("--disable-backgrounding-occluded-windows", arguments);
        Assert.Contains($"--user-data-dir={profile.FullName}", arguments);
        Assert.Contains("Chrome", version, StringComparison.Ordinal);
        Assert.True(process.HasExited);
        Assert.False(Directory.Exists(profile.FullName));
    }

    [Fact]
    [Trait("AC", "DEVTOOLS-17")]
    public async Task NoOtherProcessReachesTheBrowserWithoutTheToolsTokenAsync()
    {
        var secret = Path.Combine(Directory.CreateTempSubdirectory("aioros-secret-").FullName, "secret.txt");
        await File.WriteAllTextAsync(secret, "developer-private-key", Browsers.Cancel);
        await using var chromium = await Browsers.LaunchAsync();
        var browser = chromium.Browser;
        var target = await browser.CreateTargetAsync(await browser.CreateContextAsync(Browsers.Cancel), new TargetOptions(new Uri("about:blank"), 200, 100), Browsers.Cancel);
        var arguments = (await File.ReadAllTextAsync($"/proc/{chromium.ProcessId}/cmdline", Browsers.Cancel)).Split("\0 ".ToCharArray());
        var activePort = Path.Combine(chromium.Profile.FullName, "DevToolsActivePort");

        string? read = null;
        if (File.Exists(activePort))
        {
            var lines = await File.ReadAllLinesAsync(activePort, Browsers.Cancel);
            await using var other = await DevToolsBrowser.ConnectAsync(new Uri($"ws://127.0.0.1:{lines[0]}{lines[1]}"), Browsers.Cancel);
            var opened = await other.CreateTargetAsync(await other.CreateContextAsync(Browsers.Cancel), new TargetOptions(new Uri(secret), 200, 100, Design: false), Browsers.Cancel);
            read = (await opened.Page.EvaluateAsync("document.body.innerText", Browsers.Cancel)).GetString();
        }

        var tokenless = new UriBuilder(target.Endpoint) { Query = string.Empty }.Uri;
        var wrong = new UriBuilder(target.Endpoint) { Query = "token=wrong" }.Uri;
        var withoutToken = await Assert.ThrowsAsync<DevToolsException>(() => DevToolsPage.ConnectAsync(tokenless, Browsers.Cancel));
        var withWrongToken = await Assert.ThrowsAsync<DevToolsException>(() => DevToolsPage.ConnectAsync(wrong, Browsers.Cancel));
        using var fromAPage = new ClientWebSocket();
        fromAPage.Options.CollectHttpResponseDetails = true;
        fromAPage.Options.SetRequestHeader("Origin", "https://example.com");
        await Assert.ThrowsAsync<WebSocketException>(() => fromAPage.ConnectAsync(target.Endpoint, Browsers.Cancel));

        Assert.Null(read);
        Assert.False(File.Exists(activePort));
        Assert.Contains("--remote-debugging-pipe", arguments);
        Assert.DoesNotContain(arguments, static argument => argument.StartsWith("--remote-debugging-port", StringComparison.Ordinal));
        Assert.Equal(DevToolsException.TokenRefused, withoutToken.Code);
        Assert.Equal(DevToolsException.TokenRefused, withWrongToken.Code);
        Assert.Equal(HttpStatusCode.Forbidden, fromAPage.HttpStatusCode);
    }

    [Fact]
    [Trait("AC", "DEVTOOLS-18")]
    public async Task AnotherProcessAttachesToATargetThroughTheToolsEndpointWithItsTokenAsync()
    {
        await using var server = await PageServer.StartAsync(new Dictionary<string, string> { ["/"] = Blank, ["/next"] = "<!doctype html><html><body><p id=\"text\">next</p></body></html>" });
        await using var chromium = await Browsers.LaunchAsync();
        var browser = chromium.Browser;
        var context = await browser.CreateContextAsync(Browsers.Cancel);
        var target = await browser.CreateTargetAsync(context, new TargetOptions(server["/"], 400, 300), Browsers.Cancel);
        var other = await browser.CreateTargetAsync(context, new TargetOptions(server["/next"], 400, 300), Browsers.Cancel);

        var attached = await DevToolsPage.ConnectAsync(target.Endpoint, Browsers.Cancel);
        await attached.NavigateAsync(server["/next"], Browsers.Cancel);
        var text = (await attached.EvaluateAsync("document.getElementById('text').textContent", Browsers.Cancel)).GetString();
        var capture = await attached.CaptureAsync(Browsers.Cancel);
        await attached.ClickAsync(10, 10, Browsers.Cancel);
        var otherStill = (await other.Page.EvaluateAsync("location.pathname", Browsers.Cancel)).GetString();
        var file = await Assert.ThrowsAsync<DevToolsException>(() => attached.NavigateAsync(new Uri("file:///etc/hostname"), Browsers.Cancel));
        var settings = await Assert.ThrowsAsync<DevToolsException>(() => attached.NavigateAsync(new Uri("chrome://settings"), Browsers.Cancel));
        var create = await Assert.ThrowsAsync<DevToolsException>(() => attached.SendAsync("Target.createTarget", static json => json.WriteString("url"u8, "about:blank"), Browsers.Cancel));
        var close = await Assert.ThrowsAsync<DevToolsException>(() => attached.SendAsync("Browser.close", null, Browsers.Cancel));
        var stillThere = (await attached.EvaluateAsync("location.pathname", Browsers.Cancel)).GetString();
        await browser.CloseTargetAsync(target.Id, Browsers.Cancel);
        var afterClose = await Assert.ThrowsAsync<DevToolsException>(() => attached.EvaluateAsync("1", Browsers.Cancel));
        await attached.DisposeAsync();

        Assert.Equal("next", text);
        Assert.Equal(400, PngSize(capture).Width);
        Assert.Equal("/next", otherStill);
        Assert.Equal((DevToolsException.ProtocolError, DevToolsException.ProtocolError, DevToolsException.ProtocolError, DevToolsException.ProtocolError), (file.Code, settings.Code, create.Code, close.Code));
        Assert.Equal("/next", stillThere);
        Assert.Equal(DevToolsException.TargetGone, afterClose.Code);
        Assert.Equal("127.0.0.1", target.Endpoint.Host);
        Assert.Equal($"/devtools/page/{target.Id}", target.Endpoint.AbsolutePath);
        Assert.StartsWith("?token=", target.Endpoint.Query, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "DEVTOOLS-02")]
    public async Task NoChromiumIsRefusedAsync()
    {
        var empty = Directory.CreateTempSubdirectory("aioros-no-chromium-");
        try
        {
            var missing = Path.Combine(empty.FullName, "chromium");

            var failure = await Assert.ThrowsAsync<DevToolsException>(() => Chromium.LaunchAsync(new ChromiumOptions(missing), Browsers.Cancel));

            Assert.Equal(DevToolsException.BrowserUnavailable, failure.Code);
            Assert.Contains(missing, failure.Message, StringComparison.Ordinal);
            Assert.Null(Chromium.Find(null, empty.FullName));
            Assert.Null(Chromium.Find(missing, Environment.GetEnvironmentVariable("PATH")));
            Assert.Equal(Browsers.Executable, Chromium.Find(Browsers.Executable, empty.FullName));
        }
        finally
        {
            empty.Delete(recursive: true);
        }
    }

    [Fact]
    [Trait("AC", "DEVTOOLS-03")]
    public async Task EachTargetHasItsOwnBrowserContextAsync()
    {
        await using var server = await PageServer.StartAsync(new Dictionary<string, string> { ["/"] = Blank });
        await using var chromium = await Browsers.LaunchAsync();
        var browser = chromium.Browser;
        var first = await browser.CreateTargetAsync(await browser.CreateContextAsync(Browsers.Cancel), new TargetOptions(server["/"], 400, 300), Browsers.Cancel);
        var second = await browser.CreateTargetAsync(await browser.CreateContextAsync(Browsers.Cancel), new TargetOptions(server["/"], 400, 300), Browsers.Cancel);

        await first.Page.EvaluateAsync("document.cookie = 'kept=yes'; localStorage.setItem('kept', 'yes'); document.cookie", Browsers.Cancel);
        var seen = await second.Page.EvaluateAsync("[document.cookie, localStorage.getItem('kept') ?? 'none'].join('|')", Browsers.Cancel);
        await browser.DisposeContextAsync(first.Context, Browsers.Cancel);
        var closed = await Assert.ThrowsAsync<DevToolsException>(() => first.Page.EvaluateAsync("1", Browsers.Cancel));
        var still = await second.Page.EvaluateAsync("document.getElementById('text').textContent", Browsers.Cancel);

        Assert.Equal("|none", seen.GetString());
        Assert.Equal(DevToolsException.TargetGone, closed.Code);
        Assert.Equal("page", still.GetString());
    }

    [Fact]
    [Trait("AC", "DEVTOOLS-04")]
    public async Task ATargetOpensAtItsSizeScaleAndColorSchemeWithItsHeadersAsync()
    {
        const string Page = "<!doctype html><html><head><script>window.designBeforePage = !!window.aiorosDesign;</script></head><body>page</body></html>";
        await using var server = await PageServer.StartAsync(new Dictionary<string, string> { ["/"] = Page });
        await using var chromium = await Browsers.LaunchAsync();
        var browser = chromium.Browser;
        var headers = new Dictionary<string, string> { ["X-Aioros-Design"] = "token=t; theme=dark" };

        var target = await browser.CreateTargetAsync(await browser.CreateContextAsync(Browsers.Cancel), new TargetOptions(server["/"], 390, 844, 2, "dark", headers), Browsers.Cancel);
        var seen = await target.Page.EvaluateAsync("[innerWidth, innerHeight, devicePixelRatio, matchMedia('(prefers-color-scheme: dark)').matches, window.designBeforePage].join('|')", Browsers.Cancel);
        var capture = await target.Page.CaptureAsync(Browsers.Cancel);
        await using var attached = await DevToolsPage.ConnectAsync(target.Endpoint, Browsers.Cancel);
        var attachedSees = await attached.EvaluateAsync("[innerWidth, document.body.textContent].join('|')", Browsers.Cancel);
        var attachedCapture = await attached.CaptureAsync(Browsers.Cancel);

        Assert.Equal("390|844|2|true|true", seen.GetString());
        Assert.Contains(server.Requests, static request => request.Path == "/" && request.Headers["X-Aioros-Design"] == "token=t; theme=dark");
        Assert.Equal((780, 1688), PngSize(capture));
        Assert.Equal("390|page", attachedSees.GetString());
        Assert.Equal(390, PngSize(attachedCapture).Width);
    }

    [Fact]
    [Trait("AC", "DEVTOOLS-20")]
    public async Task ATargetEmulatesAMobileDeviceAndSwitchesBackAsync()
    {
        const string Page = "<!doctype html><html><head><meta name=\"viewport\" content=\"width=600\"></head><body>page</body></html>";
        const string Seen = "[document.documentElement.clientWidth, screen.width, devicePixelRatio, matchMedia('(pointer: coarse)').matches, matchMedia('(hover: none)').matches, navigator.maxTouchPoints > 0, navigator.userAgent].join('|')";
        await using var server = await PageServer.StartAsync(new Dictionary<string, string> { ["/"] = Page });
        await using var chromium = await Browsers.LaunchAsync();
        var browser = chromium.Browser;
        var own = (await browser.CreateTargetAsync(await browser.CreateContextAsync(Browsers.Cancel), new TargetOptions(server["/"], 800, 600), Browsers.Cancel)).Page;
        var ownSeen = (await own.EvaluateAsync(Seen, Browsers.Cancel)).GetString();

        var target = await browser.CreateTargetAsync(await browser.CreateContextAsync(Browsers.Cancel), new TargetOptions(server["/"], 390, 844, 3, Touch: true, Mobile: true, UserAgent: "Aioros-Phone/1.0 Mobile"), Browsers.Cancel);
        var phone = await target.Page.EvaluateAsync(Seen, Browsers.Cancel);
        await target.Page.EmulateAsync(new DeviceEmulation(800, 600), Browsers.Cancel);
        var desktop = await target.Page.EvaluateAsync(Seen, Browsers.Cancel);
        var refused = new[]
        {
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => target.Page.EmulateAsync(new DeviceEmulation(0, 600), Browsers.Cancel)),
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => target.Page.EmulateAsync(new DeviceEmulation(800, 0), Browsers.Cancel)),
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => target.Page.EmulateAsync(new DeviceEmulation(800, 600, 0), Browsers.Cancel)),
        };
        var after = await target.Page.EvaluateAsync("innerWidth", Browsers.Cancel);

        Assert.Equal("600|390|3|true|true|true|Aioros-Phone/1.0 Mobile", phone.GetString());
        Assert.Equal(ownSeen, desktop.GetString());
        Assert.Equal(["800", "800", "1", "false", "false"], ownSeen!.Split('|').Where(static (_, index) => index is not 4 and not 6));
        Assert.Equal(3, refused.Length);
        Assert.Equal(800, after.GetInt32());
    }

    [Fact]
    [Trait("AC", "DEVTOOLS-21")]
    public async Task ATargetWithAllowedOriginsBlocksEveryOtherOriginAndReportsItAsync()
    {
        const string Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"1\" height=\"1\"></svg>";
        const string Load = "url => new Promise(done => { const image = new Image(); image.onload = () => done('loaded'); image.onerror = () => done('failed'); image.src = url; })";
        await using var app = await PageServer.StartAsync(new Dictionary<string, string> { ["/"] = Blank });
        await using var allowed = await PageServer.StartAsync(new Dictionary<string, string> { ["/image.svg"] = Svg });
        await using var other = await PageServer.StartAsync(new Dictionary<string, string> { ["/image.svg"] = Svg });
        await using var chromium = await Browsers.LaunchAsync();
        var browser = chromium.Browser;
        var page = (await browser.CreateTargetAsync(await browser.CreateContextAsync(Browsers.Cancel), new TargetOptions(app["/"], 400, 300, AllowedOrigins: [allowed.Address]), Browsers.Cancel)).Page;

        var allowedImage = await page.EvaluateAsync($"({Load})('{allowed["/image.svg"]}')", Browsers.Cancel);
        var otherImage = await page.EvaluateAsync($"({Load})('{other["/image.svg"]}')", Browsers.Cancel);
        var otherFetch = await page.EvaluateAsync($"fetch('{other["/image.svg"]}', {{ mode: 'no-cors' }}).then(() => 'fetched', () => 'failed')", Browsers.Cancel);
        var navigation = await Assert.ThrowsAsync<DevToolsException>(() => page.NavigateAsync(other["/"], Browsers.Cancel));
        var blocked = new List<BlockedRequest>();
        while (page.Blocked.TryRead(out var request))
        {
            blocked.Add(request);
        }

        var otherBefore = other.Requests.Count;
        await page.NavigateAsync(app["/"], Browsers.Cancel);
        await page.AllowEveryOriginAsync(Browsers.Cancel);
        var lifted = await page.EvaluateAsync($"({Load})('{other["/image.svg"]}')", Browsers.Cancel);
        var free = (await browser.CreateTargetAsync(await browser.CreateContextAsync(Browsers.Cancel), new TargetOptions(app["/"], 400, 300), Browsers.Cancel)).Page;
        var freeImage = await free.EvaluateAsync($"({Load})('{other["/image.svg"]}')", Browsers.Cancel);

        Assert.Equal(("loaded", "failed", "failed"), (allowedImage.GetString(), otherImage.GetString(), otherFetch.GetString()));
        Assert.Contains("net::ERR_BLOCKED_BY_CLIENT", navigation.Message, StringComparison.Ordinal);
        Assert.Equal(0, otherBefore);
        var origin = other.Address.GetLeftPart(UriPartial.Authority);
        Assert.Equal(
            [(other["/image.svg"].AbsoluteUri, origin, "Image"), (other["/image.svg"].AbsoluteUri, origin, "XHR"), (other["/"].AbsoluteUri, origin, "Document")],
            blocked.Select(static request => (request.Url, request.Origin, request.ResourceType)));
        Assert.Equal(("loaded", "loaded"), (lifted.GetString(), freeImage.GetString()));
        Assert.False(free.Blocked.TryRead(out _));
        Assert.False(page.Blocked.TryRead(out _));
    }

    [Fact]
    [Trait("AC", "DEVTOOLS-22")]
    public async Task ThePopupsIframesAndWorkersARestrictedTargetStartsKeepItsAllowedOriginsAsync()
    {
        const string Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"1\" height=\"1\"></svg>";
        const string Load = "const load = url => new Promise(done => { const image = new Image(); image.onload = () => done('loaded'); image.onerror = () => done('failed'); image.src = url; });";
        await using var other = await PageServer.StartAsync(new Dictionary<string, string> { ["/image.svg"] = Svg });
        var otherImage = other["/image.svg"].AbsoluteUri;
        await using var allowed = await PageServer.StartAsync(new Dictionary<string, string>
        {
            ["/image.svg"] = Svg,
            ["/frame"] = $"<!doctype html><script>{Load} Promise.all([load('/image.svg'), load('{otherImage}')]).then(results => parent.postMessage('frame ' + results.join('|'), '*'));</script>",
        });
        var allowedOrigin = new UriBuilder(allowed.Address) { Host = "localhost" }.Uri;
        var allowedImage = new Uri(allowedOrigin, "/image.svg").AbsoluteUri;
        const string Main = """
            <!doctype html><html><body style="margin:0">
            <button style="position:absolute;left:0;top:0;width:100px;height:40px" onclick="window.open('/popup#open')">open</button>
            <a href="/popup#blank" target="_blank" style="position:absolute;left:0;top:50px;width:100px;height:40px;display:block">blank</a>
            <script>
            const seen = []; let wake = null;
            const hear = data => { if (wake) { const woken = wake; wake = null; woken(data); } else { seen.push(data); } };
            new BroadcastChannel('guard').onmessage = event => hear(event.data);
            addEventListener('message', event => hear(event.data));
            window.take = () => seen.length ? Promise.resolve(seen.shift()) : new Promise(done => wake = done);
            </script></body></html>
            """;
        await using var app = await PageServer.StartAsync(new Dictionary<string, string>
        {
            ["/"] = Main,
            ["/popup"] = $"<!doctype html><script>{Load} Promise.all([load('{allowedImage}'), load('{otherImage}')]).then(results => new BroadcastChannel('guard').postMessage(location.hash.slice(1) + ' ' + results.join('|')));</script>",
            ["/worker.js"] = $"fetch('{otherImage}', {{ mode: 'no-cors' }}).then(() => postMessage('fetched'), () => postMessage('failed'));",
            ["/shared.js"] = $"onconnect = event => fetch('{otherImage}', {{ mode: 'no-cors' }}).then(() => event.ports[0].postMessage('fetched'), () => event.ports[0].postMessage('failed'));",
            ["/sw.js"] = $"self.addEventListener('install', () => self.skipWaiting()); self.addEventListener('activate', event => event.waitUntil(self.clients.claim())); self.addEventListener('fetch', event => {{ if (new URL(event.request.url).pathname === '/proxied') event.respondWith(fetch('{otherImage}', {{ mode: 'no-cors' }}).then(() => new Response('fetched'), () => new Response('failed'))); }});",
        });
        await using var chromium = await Browsers.LaunchAsync();
        var browser = chromium.Browser;
        var page = (await browser.CreateTargetAsync(await browser.CreateContextAsync(Browsers.Cancel), new TargetOptions(app["/"], 400, 300, AllowedOrigins: [allowedOrigin]), Browsers.Cancel)).Page;

        await page.ClickAsync(50, 20, Browsers.Cancel);
        var opened = await page.EvaluateAsync("take()", Browsers.Cancel);
        await page.ClickAsync(50, 70, Browsers.Cancel);
        var blank = await page.EvaluateAsync("take()", Browsers.Cancel);
        await page.EvaluateAsync($"document.body.appendChild(Object.assign(document.createElement('iframe'), {{ src: '{new Uri(allowedOrigin, "/frame").AbsoluteUri}' }})) && true", Browsers.Cancel);
        var frame = await page.EvaluateAsync("take()", Browsers.Cancel);
        var dedicated = await page.EvaluateAsync("new Promise(done => new Worker('/worker.js').onmessage = event => done(event.data))", Browsers.Cancel);
        const string Shared = "new Promise(done => new SharedWorker('/shared.js').port.onmessage = event => done(event.data))";
        var shared = await page.EvaluateAsync(Shared, Browsers.Cancel);
        var worker = await page.EvaluateAsync("navigator.serviceWorker.register('/sw.js').then(() => navigator.serviceWorker.controller || new Promise(done => navigator.serviceWorker.addEventListener('controllerchange', done, { once: true }))).then(() => fetch('/proxied')).then(answer => answer.text())", Browsers.Cancel);
        var blocked = new List<BlockedRequest>();
        while (page.Blocked.TryRead(out var request))
        {
            blocked.Add(request);
        }

        var otherBefore = other.Requests.Count;
        var free = (await browser.CreateTargetAsync(await browser.CreateContextAsync(Browsers.Cancel), new TargetOptions(app["/"], 400, 300), Browsers.Cancel)).Page;
        var freeShared = await free.EvaluateAsync(Shared, Browsers.Cancel);

        Assert.Equal(("open loaded|failed", "blank loaded|failed", "frame loaded|failed"), (opened.GetString(), blank.GetString(), frame.GetString()));
        Assert.Equal(("failed", "failed", "failed"), (dedicated.GetString(), shared.GetString(), worker.GetString()));
        Assert.Equal(0, otherBefore);
        Assert.Equal("fetched", freeShared.GetString());
        Assert.False(free.Blocked.TryRead(out _));
        var origin = other.Address.GetLeftPart(UriPartial.Authority);
        Assert.Equal(
            [(otherImage, origin, "Image"), (otherImage, origin, "Image"), (otherImage, origin, "Image"), (otherImage, origin, "XHR"), (otherImage, origin, "XHR"), (otherImage, origin, "XHR")],
            blocked.Select(static request => (request.Url, request.Origin, request.ResourceType)));
    }

    [Fact]
    [Trait("AC", "DEVTOOLS-05")]
    public async Task AScreencastStreamsJpegFramesAtTheTargetsSizeAsync()
    {
        const string Changing = "<!doctype html><html><body style=\"margin:0\"><p id=\"n\">0</p><script>let n = 0; const tick = () => { n++; document.getElementById('n').textContent = n; requestAnimationFrame(tick); }; requestAnimationFrame(tick);</script></body></html>";
        await using var server = await PageServer.StartAsync(new Dictionary<string, string> { ["/"] = Changing });
        await using var chromium = await Browsers.LaunchAsync();
        var browser = chromium.Browser;
        var target = await browser.CreateTargetAsync(await browser.CreateContextAsync(Browsers.Cancel), new TargetOptions(server["/"], 400, 300), Browsers.Cancel);
        var two = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var frames = new Frames();
        var streaming = new Streaming(frames, two);

        await target.Page.StartScreencastAsync(new ScreencastOptions(400, 300), streaming, Browsers.Cancel);
        await two.Task.WaitAsync(Browsers.Cancel);
        await target.Page.SetRateAsync(ScreencastRate.Parked, Browsers.Cancel);
        var parked = frames.Received.Count;
        await target.Page.EvaluateAsync("new Promise(done => requestAnimationFrame(() => requestAnimationFrame(() => done(true))))", Browsers.Cancel);

        Assert.True(parked >= 2);
        Assert.All(frames.Received, static frame => Assert.Equal([0xFF, 0xD8], frame.Jpeg[..2]));
        Assert.All(frames.Received, static frame => Assert.Equal((400d, 300d), (frame.Metadata.DeviceWidth, frame.Metadata.DeviceHeight)));
        Assert.Equal(parked, frames.Received.Count);
    }

    [Fact]
    [Trait("AC", "DEVTOOLS-09")]
    public async Task AnExactCaptureIsAPngAtTheTargetsSizeAsync()
    {
        await using var server = await PageServer.StartAsync(new Dictionary<string, string> { ["/"] = Blank });
        await using var chromium = await Browsers.LaunchAsync();
        var browser = chromium.Browser;
        var target = await browser.CreateTargetAsync(await browser.CreateContextAsync(Browsers.Cancel), new TargetOptions(server["/"], 320, 200, 2), Browsers.Cancel);

        var capture = await target.Page.CaptureAsync(Browsers.Cancel);

        Assert.Equal((640, 400), PngSize(capture));
    }

    [Fact]
    [Trait("AC", "DEVTOOLS-10")]
    public async Task PointerWheelTouchKeysAndTextReachThePageAsync()
    {
        const string Inputs = """
            <!doctype html><html><body style="margin:0">
            <input id="box" style="position:absolute;left:10px;top:10px;width:200px;height:30px">
            <div id="list" style="position:absolute;left:10px;top:60px;width:200px;height:100px;overflow:auto"><div style="height:1000px"></div></div>
            <div id="touch" style="position:absolute;left:10px;top:200px;width:100px;height:100px"></div>
            <script>
              window.log = [];
              const box = document.getElementById('box');
              for (const type of ['mousedown', 'mouseup', 'click']) box.addEventListener(type, e => log.push(type + ':' + e.clientX + ',' + e.clientY));
              box.addEventListener('keydown', e => log.push('keydown:' + e.key));
              const touch = document.getElementById('touch');
              touch.addEventListener('touchstart', () => log.push('touchstart'));
              touch.addEventListener('touchend', () => log.push('touchend'));
            </script>
            </body></html>
            """;
        await using var server = await PageServer.StartAsync(new Dictionary<string, string> { ["/"] = Inputs });
        await using var chromium = await Browsers.LaunchAsync();
        var browser = chromium.Browser;
        var target = await browser.CreateTargetAsync(await browser.CreateContextAsync(Browsers.Cancel), new TargetOptions(server["/"], 400, 400, Touch: true), Browsers.Cancel);
        var page = target.Page;

        await page.ClickAsync(50, 25, Browsers.Cancel);
        await page.InsertTextAsync("héllo", Browsers.Cancel);
        await page.PressAsync("Enter", Browsers.Cancel);
        await page.PointerAsync(new PointerInput(PointerAction.Wheel, 50, 100, DeltaY: 120), Browsers.Cancel);
        await page.TouchAsync(TouchAction.Start, 50, 250, Browsers.Cancel);
        await page.TouchAsync(TouchAction.End, 50, 250, Browsers.Cancel);
        var scrolled = await page.EvaluateAsync("""
            new Promise(done => {
              const list = document.getElementById('list');
              if (list.scrollTop >= 120) { done(list.scrollTop); return; }
              list.addEventListener('scroll', function seen() { if (list.scrollTop >= 120) { list.removeEventListener('scroll', seen); done(list.scrollTop); } });
            })
            """, Browsers.Cancel);
        var log = await page.EvaluateAsync("log.join(' ')", Browsers.Cancel);
        var value = await page.EvaluateAsync("document.getElementById('box').value", Browsers.Cancel);

        Assert.Equal("mousedown:50,25 mouseup:50,25 click:50,25 keydown:Enter touchstart touchend", log.GetString());
        Assert.Equal("héllo", value.GetString());
        Assert.Equal(120, scrolled.GetDouble());
    }

    [Fact]
    [Trait("AC", "DEVTOOLS-11")]
    public async Task ATargetThatIsGoneRefusesItsCommandsAsync()
    {
        await using var server = await PageServer.StartAsync(new Dictionary<string, string> { ["/"] = Blank });
        await using var chromium = await Browsers.LaunchAsync();
        var browser = chromium.Browser;
        var target = await browser.CreateTargetAsync(await browser.CreateContextAsync(Browsers.Cancel), new TargetOptions(server["/"], 400, 300), Browsers.Cancel);

        await browser.CloseTargetAsync(target.Id, Browsers.Cancel);
        var capture = await Assert.ThrowsAsync<DevToolsException>(() => target.Page.CaptureAsync(Browsers.Cancel));
        var later = await Assert.ThrowsAsync<DevToolsException>(() => target.Page.EvaluateAsync("1", Browsers.Cancel));

        Assert.Equal(DevToolsException.TargetGone, capture.Code);
        Assert.Equal(DevToolsException.TargetGone, later.Code);
    }

    [Fact]
    [Trait("AC", "DEVTOOLS-15")]
    public async Task ATargetsLayoutTreeGivesEveryElementsBoxAndItsPlaceInTheXamlAsync()
    {
        const string Placed = """
            <!doctype html><html><head><style>
            body { margin: 0 }
            #card { position: absolute; left: 10px; top: 20px; width: 100px; height: 50px }
            #card::before { content: "•" }
            #note { position: absolute; left: 30px; top: 200px; width: 40px; height: 40px; margin: 0; border: 5px solid red }
            </style></head><body><div id="card" data-aioros-src="Pages/Page.axaml(3,6)"><span>text</span></div><p id="note" data-aioros-src="Pages/Page.axaml(4,6)"></p><i style="display: none"></i></body></html>
            """;
        await using var server = await PageServer.StartAsync(new Dictionary<string, string> { ["/"] = Placed });
        await using var chromium = await Browsers.LaunchAsync();
        var target = await chromium.Browser.CreateTargetAsync(await chromium.Browser.CreateContextAsync(Browsers.Cancel), new TargetOptions(server["/"], 400, 300), Browsers.Cancel);

        var tree = await target.Page.LayoutAsync(Browsers.Cancel);

        Assert.Equal(["html", "head", "style", "body", "div", "span", "p", "i"], tree.Select(static node => node.Name));
        Assert.Equal([-1, 0, 1, 0, 3, 4, 3, 3], tree.Select(static node => node.Parent));
        Assert.Equal(400, tree[0].Box?.Width);
        Assert.Equal(new LayoutBox(10, 20, 100, 50), tree[4].Box);
        Assert.Equal(new LayoutBox(30, 200, 50, 50), tree[6].Box);
        Assert.NotNull(tree[5].Box);
        Assert.Null(tree[1].Box);
        Assert.Null(tree[7].Box);
        Assert.Equal([null, null, null, null, "Pages/Page.axaml(3,6)", null, "Pages/Page.axaml(4,6)", null], tree.Select(static node => node.Source));
    }

    [Fact]
    [Trait("AC", "DEVTOOLS-16")]
    public async Task ATargetWhoseContextWasClosedHasNoLayoutTreeAsync()
    {
        await using var server = await PageServer.StartAsync(new Dictionary<string, string> { ["/"] = Blank });
        await using var chromium = await Browsers.LaunchAsync();
        var browser = chromium.Browser;
        var first = await browser.CreateTargetAsync(await browser.CreateContextAsync(Browsers.Cancel), new TargetOptions(server["/"], 400, 300), Browsers.Cancel);
        var second = await browser.CreateTargetAsync(await browser.CreateContextAsync(Browsers.Cancel), new TargetOptions(server["/"], 400, 300), Browsers.Cancel);

        await browser.DisposeContextAsync(first.Context, Browsers.Cancel);
        var refused = await Assert.ThrowsAsync<DevToolsException>(() => first.Page.LayoutAsync(Browsers.Cancel));
        var still = await second.Page.LayoutAsync(Browsers.Cancel);

        Assert.Equal(DevToolsException.TargetGone, refused.Code);
        Assert.Contains(still, static node => node.Name == "p");
    }

    private sealed class Streaming(Frames frames, TaskCompletionSource two) : IScreencastSink
    {
        public void Frame(ReadOnlySpan<byte> jpeg, ScreencastMetadata metadata)
        {
            frames.Frame(jpeg, metadata);
            if (frames.Received.Count >= 2)
            {
                two.TrySetResult();
            }
        }
    }
}
