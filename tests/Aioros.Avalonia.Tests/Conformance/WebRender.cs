using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Documents;
using Aioros.Targets.Ssr.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Playwright;

namespace Aioros.Avalonia.Tests.Conformance;

/// <summary>
/// A page of cases in Chromium as a visitor gets it: the document the web target writes, its fonts and the framework's
/// script and modules answered as the host serves them, read once the modules the page asked for have run and two frames
/// were laid out after them (so a module's <c>ResizeObserver</c> has drawn), never after a wait on time.
/// </summary>
internal sealed class WebRender : IAsyncDisposable
{
    private const string Origin = "https://conformance.aioros.test";
    private const string FontRoot = "https://fonts.aioros.test";

    private static readonly ImmutableArray<(string Path, Func<HttpContext, string, Task> Serve)> Served =
    [
        (Scripts.Path, Scripts.ServeAsync), (MorphScript.Path, MorphScript.ServeAsync), (PointerScript.Path, PointerScript.ServeAsync),
        (OverlayScript.Path, OverlayScript.ServeAsync), (KeyboardScript.Path, KeyboardScript.ServeAsync), (SplitScript.Path, SplitScript.ServeAsync),
        (CarouselScript.Path, CarouselScript.ServeAsync), (FilterScript.Path, FilterScript.ServeAsync), (FlagScript.Path, FlagScript.ServeAsync),
        (ScrollScript.Path, ScrollScript.ServeAsync), (CopyScript.Path, CopyScript.ServeAsync), (ChoiceScript.Path, ChoiceScript.ServeAsync),
        (ModalScript.Path, ModalScript.ServeAsync), (RangeScript.Path, RangeScript.ServeAsync), (ScrollerScript.Path, ScrollerScript.ServeAsync),
        (SwipeScript.Path, SwipeScript.ServeAsync), (AnswerScript.Path, AnswerScript.ServeAsync), (DraftScript.Path, DraftScript.ServeAsync),
        (RevealScript.Path, RevealScript.ServeAsync), (TransitionScript.Path, TransitionScript.ServeAsync), (FitScript.Path, FitScript.ServeAsync),
        (ShareScript.Path, ShareScript.ServeAsync), (TileScript.Path, TileScript.ServeAsync), (SortScript.Path, SortScript.ServeAsync),
        (GridScript.Path, GridScript.ServeAsync), (EventScript.Path, EventScript.ServeAsync),
    ];

    private const string Read = """
        frames => {
          const marked = [...document.querySelectorAll('[data-aioros-src]')]
          const place = e => { const m = /\((\d+),(\d+)\)$/.exec(e.getAttribute('data-aioros-src')); return m ? m[1] + ',' + m[2] : null }
          const rect = e => {
            if (getComputedStyle(e).display !== 'contents') { const r = e.getBoundingClientRect(); return [r.left, r.top, r.width, r.height] }
            const boxes = [...e.children].filter(c => !c.hasAttribute('popover') && c.getAttribute('role') !== 'tooltip' && !['absolute', 'fixed'].includes(getComputedStyle(c).position)).map(rect).filter(b => b[2] > 0 || b[3] > 0)
            if (!boxes.length) return [0, 0, 0, 0]
            const l = Math.min(...boxes.map(b => b[0])), t = Math.min(...boxes.map(b => b[1]))
            return [l, t, Math.max(...boxes.map(b => b[0] + b[2])) - l, Math.max(...boxes.map(b => b[1] + b[3])) - t]
          }
          const visible = (start, box, position) => {
            let [l, t, r, b] = [box[0], box[1], box[0] + box[2], box[1] + box[3]]
            let skip = position
            for (let a = start; a && a !== document.documentElement; a = a.parentElement) {
              const s = getComputedStyle(a)
              const block = s.transform !== 'none' || s.filter !== 'none' || /paint|layout|strict|content/.test(s.contain) || s.containerType !== 'normal'
              if (skip === 'absolute' && s.position === 'static' && !block) continue
              if (skip === 'fixed' && !block) continue
              skip = s.position === 'absolute' || s.position === 'fixed' ? s.position : null
              if (s.display === 'contents') continue
              const ar = a.getBoundingClientRect()
              const [ow, oh] = [a.offsetWidth ?? a.clientWidth, a.offsetHeight ?? a.clientHeight]
              const [sx, sy] = [ow ? ar.width / ow : 1, oh ? ar.height / oh : 1]
              const [bl, bt] = [parseFloat(s.borderLeftWidth) * sx, parseFloat(s.borderTopWidth) * sy]
              let [x0, y0] = [ar.left + bl, ar.top + bt]
              let [x1, y1] = [x0 + (a.tagName === 'INPUT' ? a.offsetWidth - parseFloat(s.borderLeftWidth) - parseFloat(s.borderRightWidth) : a.clientWidth) * sx, y0 + a.clientHeight * sy]
              if (s.overflowClipMargin.startsWith('content-box')) {
                const [pl, pt, pr, pb] = [s.paddingLeft, s.paddingTop, s.paddingRight, s.paddingBottom].map(parseFloat)
                x0 += pl * sx; y0 += pt * sy; x1 -= pr * sx; y1 -= pb * sy
              }
              if (s.overflowX !== 'visible') { l = Math.max(l, x0); r = Math.min(r, x1) }
              if (s.overflowY !== 'visible') { t = Math.max(t, y0); b = Math.min(b, y1) }
            }
            return r > l && b > t ? [l, t, r - l, b - t] : [0, 0, 0, 0]
          }
          const lines = e => {
            const s = getComputedStyle(e), bottom = s.overflowY === 'visible' ? Infinity : e.getBoundingClientRect().bottom - parseFloat(s.borderBottomWidth)
            const tops = new Set(), walker = document.createTreeWalker(e, NodeFilter.SHOW_TEXT)
            for (let n = walker.nextNode(); n; n = walker.nextNode()) {
              if (!n.textContent.trim()) continue
              const range = document.createRange(); range.selectNodeContents(n)
              for (const r of range.getClientRects()) if (r.width > 0 && r.height > 0 && r.top < bottom - 0.5) tops.add(Math.round(r.top))
            }
            return tops.size
          }
          const trimmed = e => {
            const s = getComputedStyle(e)
            return (s.textOverflow === 'ellipsis' && e.scrollWidth > e.clientWidth + 0.5) || (s.webkitLineClamp !== 'none' && e.scrollHeight > e.clientHeight + 0.5)
          }
          const elements = marked.map(e => {
            const box = rect(e)
            const shown = (getComputedStyle(e).display === 'contents' || e.checkVisibility({ opacityProperty: true, visibilityProperty: true })) && box[2] > 0 && box[3] > 0
            const seen = shown ? visible(e.parentElement, box, getComputedStyle(e).position) : [0, 0, 0, 0]
            return { place: place(e), box, visible: seen, shown: shown && seen[2] > 0 && seen[3] > 0, lines: lines(e), trimmed: trimmed(e) }
          })
          const texts = [], walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT)
          for (let n = walker.nextNode(); n; n = walker.nextNode()) {
            if (!n.textContent.trim() || !n.parentElement.checkVisibility({ opacityProperty: true, visibilityProperty: true })) continue
            const own = getComputedStyle(n.parentElement), drawn = own.overflowY === 'visible' ? Infinity : n.parentElement.getBoundingClientRect().bottom - parseFloat(own.borderBottomWidth)
            const rects = [...n.textContent.matchAll(/\S+/g)].flatMap(word => {
              const range = document.createRange(); range.setStart(n, word.index); range.setEnd(n, word.index + word[0].length)
              return [...range.getClientRects()]
            }).filter(r => r.width > 0 && r.height > 0 && r.top < drawn - 0.5)
            if (!rects.length) continue
            const l = Math.min(...rects.map(r => r.left)), t = Math.min(...rects.map(r => r.top))
            const seen = visible(n.parentElement, [l, t, Math.max(...rects.map(r => r.right)) - l, Math.max(...rects.map(r => r.bottom)) - t], null)
            if (seen[2] > 0 && seen[3] > 0) texts.push({ text: n.textContent.trim(), box: seen })
          }
          const fielded = f => {
            const rules = [...document.styleSheets].flatMap(sheet => { try { return [...sheet.cssRules] } catch { return [] } })
            const all = list => list.flatMap(r => r.cssRules ? [r, ...all([...r.cssRules])] : [r])
            const pseudo = '::-webkit-textfield-decoration-container'
            const rule = all(rules).find(r => r.selectorText?.endsWith(pseudo) && r.style.alignItems && f.matches(r.selectorText.slice(0, -pseudo.length)))
            return rule ? rule.style.alignItems : 'center'
          }
          const wrapped = (f, s, value, x0, y0, sx, sy) => {
            const m = document.createElement('div'), t = document.createElement('span')
            m.style.setProperty('all', 'initial'); t.style.setProperty('all', 'initial'); m.style.display = 'block'; t.style.font = 'inherit'; t.style.letterSpacing = t.style.whiteSpace = t.style.overflowWrap = t.style.wordBreak = t.style.lineHeight = 'inherit'
            for (const p of ['font', 'letterSpacing', 'lineHeight', 'whiteSpace', 'overflowWrap', 'wordBreak', 'textAlign', 'direction', 'tabSize']) m.style[p] = s[p]
            m.style.position = 'absolute'; m.style.visibility = 'hidden'; m.style.left = m.style.top = '0'; m.style.padding = m.style.border = '0'; m.style.boxSizing = 'content-box'
            m.style.width = (f.clientWidth - parseFloat(s.paddingLeft) - parseFloat(s.paddingRight)) + 'px'
            t.textContent = value; m.append(t); document.body.append(m)
            const o = m.getBoundingClientRect(), rs = [...value.matchAll(/\S+/g)].flatMap(word => {
              const range = document.createRange(); range.setStart(t.firstChild, word.index); range.setEnd(t.firstChild, word.index + word[0].length)
              return [...range.getClientRects()]
            }).filter(r => r.width > 0)
            m.remove()
            if (!rs.length) return [x0, y0, 0, 0]
            const [l, tp] = [Math.min(...rs.map(r => r.left)), Math.min(...rs.map(r => r.top))], [r, b] = [Math.max(...rs.map(r => r.right)), Math.max(...rs.map(r => r.bottom))]
            return [x0 + (l - o.left) * sx, y0 + (tp - o.top) * sy, (r - l) * sx, (b - tp) * sy]
          }
          const canvas = document.createElement('canvas').getContext('2d')
          for (const f of document.querySelectorAll('input:not([type]),input[type=text],input[type=number],input[type=search],input[type=email],input[type=password],textarea,select')) {
            const value = f.tagName === 'SELECT' ? (f.selectedOptions[0]?.textContent ?? '') : f.value
            if (!value.trim() || !f.checkVisibility({ opacityProperty: true, visibilityProperty: true })) continue
            const s = getComputedStyle(f), r = f.getBoundingClientRect()
            const [sx, sy] = [f.offsetWidth ? r.width / f.offsetWidth : 1, f.offsetHeight ? r.height / f.offsetHeight : 1]
            canvas.font = s.font
            const inner = f.tagName === 'TEXTAREA' ? f.clientWidth : f.offsetWidth - parseFloat(s.borderLeftWidth) - parseFloat(s.borderRightWidth)
            const m = canvas.measureText(value.trim()), width = Math.min(m.width, inner - parseFloat(s.paddingLeft) - parseFloat(s.paddingRight)) * sx
            const [x0, x1] = [r.left + (parseFloat(s.borderLeftWidth) + parseFloat(s.paddingLeft)) * sx, r.right - (parseFloat(s.borderRightWidth) + parseFloat(s.paddingRight)) * sx]
            const [y0, y1] = [r.top + (parseFloat(s.borderTopWidth) + parseFloat(s.paddingTop)) * sy, r.bottom - (parseFloat(s.borderBottomWidth) + parseFloat(s.paddingBottom)) * sy]
            const line = (parseFloat(s.lineHeight) || (m.fontBoundingBoxAscent + m.fontBoundingBoxDescent)) * sy
            const align = ({ start: s.direction === 'rtl' ? 'right' : 'left', end: s.direction === 'rtl' ? 'left' : 'right' })[s.textAlign] ?? s.textAlign
            const left = align === 'center' ? (x0 + x1 - width) / 2 : align === 'right' ? x1 - width : x0
            const field = f.tagName === 'SELECT' ? (CSS.supports('appearance', 'base-select') ? ({ start: 'flex-start', 'flow-start': 'flex-start', 'flex-start': 'flex-start', end: 'flex-end', 'flow-end': 'flex-end', 'flex-end': 'flex-end' }[s.alignItems.replace('safe ', '')] ?? 'center') : 'center') : fielded(f)
            const top = f.tagName === 'TEXTAREA' || field === 'flex-start' ? y0 : field === 'flex-end' ? y1 - line : (y0 + y1 - line) / 2
            const seen = visible(f, f.tagName === 'TEXTAREA' ? wrapped(f, s, value.trim(), x0, y0, sx, sy) : [left, top, width, line], null)
            if (seen[2] > 0 && seen[3] > 0) texts.push({ text: value.trim(), box: seen })
          }
          const html = {}
          for (const e of marked) { const p = place(e); if (frames.includes(p)) html[p] = e.outerHTML.slice(0, 6000) }
          return JSON.stringify({ elements, texts, html })
        }
        """;

    private const string Settled = "() => (window.aioros ? aioros.modules() : Promise.resolve(['the script did not run'])).then(failed => document.fonts.ready.then(() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(() => done(failed))))))";

    private readonly IPlaywright _playwright;
    private readonly IBrowser _browser;
    private readonly ModuleAnswers _answers;

    private WebRender(IPlaywright playwright, IBrowser browser, ModuleAnswers answers) => (_playwright, _browser, _answers) = (playwright, browser, answers);

    public static async Task<WebRender> StartAsync(ModuleAnswers? answers = null)
    {
        var playwright = await Playwright.CreateAsync();
        var browser = await playwright.Chromium.LaunchAsync(new()
        {
            ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium",
            Args = ["--no-sandbox", "--force-color-profile=srgb", "--hide-scrollbars"],
        });
        return new WebRender(playwright, browser, answers ?? new ModuleAnswers());
    }

    /// <summary>
    /// Reads the page once the modules its script asked for have loaded, as the script itself counts them, however late
    /// their requests reach the harness. A page whose modules did not load is read once more in a new tab, then reported
    /// as an error naming them, so a page drawn without its modules is never compared.
    /// </summary>
    public async Task<MeasuredPage> ReadAsync(CompiledPage page, string body, int width, int height, IReadOnlyList<string> frames)
    {
        var (measured, failed) = await AttemptAsync(page, body, width, height, frames);
        if (failed.Length > 0)
        {
            (measured, failed) = await AttemptAsync(page, body, width, height, frames);
        }

        return failed.Length == 0 ? measured : throw new InvalidOperationException($"the page's modules did not load: {string.Join(", ", failed)}");
    }

    private async Task<(MeasuredPage Page, string[] Failed)> AttemptAsync(CompiledPage page, string body, int width, int height, IReadOnlyList<string> frames)
    {
        await using var context = await _browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height }, DeviceScaleFactor = 1 });
        var tab = await context.NewPageAsync();
        var document = Document(page, body);
        if (Environment.GetEnvironmentVariable("AIOROS_CONFORMANCE_DUMP") is { } dump)
        {
            Directory.CreateDirectory(dump);
            await File.WriteAllTextAsync(System.IO.Path.Combine(dump, $"{width}-{frames[0].Replace(',', '-')}.html"), document);
        }

        await tab.RouteAsync(FontRoot + "/**", async route =>
        {
            var file = await WebFonts.ReadAsync(route.Request.Url[(FontRoot.Length + 1)..], CancellationToken.None);
            await (file is null
                ? route.FulfillAsync(new() { Status = 404 })
                : route.FulfillAsync(new() { BodyBytes = file, ContentType = "font/woff2", Headers = new Dictionary<string, string>(StringComparer.Ordinal) { ["Access-Control-Allow-Origin"] = "*" } }));
        });
        await tab.RouteAsync(Origin + "/**", async route =>
        {
            var path = new Uri(route.Request.Url).AbsolutePath;
            if (path == "/")
            {
                await route.FulfillAsync(new() { Body = document, ContentType = "text/html" });
                return;
            }

            if (Served.FirstOrDefault(module => module.Path == path) is { Serve: { } serve })
            {
                if (!await _answers.Answer(path))
                {
                    await route.FulfillAsync(new() { Status = 500 });
                    return;
                }

                var http = new DefaultHttpContext();
                http.Response.Body = new MemoryStream();
                await serve(http, path[(path.LastIndexOf('/') + 1)..]);
                await route.FulfillAsync(new() { BodyBytes = ((MemoryStream)http.Response.Body).ToArray(), ContentType = "text/javascript" });
                return;
            }

            var parts = path.Split('/', 5);
            var image = parts.Length == 5 && path.StartsWith("/_aioros/images/", StringComparison.Ordinal)
                ? await global::Aioros.Avalonia.Hosting.AvaloniaResourceFiles.ReadImageAsync(parts[3], Uri.UnescapeDataString(parts[4].Split('/', 2)[0]), Uri.UnescapeDataString(parts[4].Split('/', 2)[1]), new Uri(route.Request.Url).Query, CancellationToken.None)
                : null;
            await (image is { } served ? route.FulfillAsync(new() { BodyBytes = served.Bytes, ContentType = served.ContentType }) : route.FulfillAsync(new() { Status = 404 }));
        });
        await tab.GotoAsync(Origin + "/", new() { WaitUntil = WaitUntilState.Load });
        _answers.Reading();
        var failed = await tab.EvaluateAsync<string[]>(Settled);
        var read = JsonElement.Parse(await tab.EvaluateAsync<string>(Read, frames));
        var png = await tab.ScreenshotAsync(new() { FullPage = false });
        return (new MeasuredPage(
            [.. read.GetProperty("elements").EnumerateArray().Where(static e => e.GetProperty("place").ValueKind == JsonValueKind.String).Select(static e => new MeasuredElement(
                e.GetProperty("place").GetString()!, string.Empty, Boxed(e.GetProperty("box")), Boxed(e.GetProperty("visible")), e.GetProperty("shown").GetBoolean(), e.GetProperty("lines").GetInt32(), e.GetProperty("trimmed").GetBoolean()))],
            [.. read.GetProperty("texts").EnumerateArray().Select(static t => new MeasuredText(t.GetProperty("text").GetString()!, Boxed(t.GetProperty("box"))))],
            DesktopRender.Decoded(png))
        {
            Html = read.GetProperty("html").EnumerateObject().ToImmutableDictionary(static h => h.Name, static h => h.Value.GetString()!, StringComparer.Ordinal),
        }, failed);
    }

    private static Box Boxed(JsonElement box) =>
        new(box[0].GetDouble(), box[1].GetDouble(), box[2].GetDouble(), box[3].GetDouble());

    private static string Document(CompiledPage page, string body)
    {
        var parts = DocumentParts.For(page, new SsrOptions { HeadCss = WebFonts.Css(FontRoot) }, live: false);
        return "<!doctype html><html lang=\"en\">" + Encoding.UTF8.GetString(parts.Head) + "Conformance" + Encoding.UTF8.GetString(parts.AfterTitle)
            + Encoding.UTF8.GetString(parts.Css) + Encoding.UTF8.GetString(parts.Start) + Encoding.UTF8.GetString(DocumentParts.BodyOpen)
            + body + Encoding.UTF8.GetString(parts.Tail);
    }

    public async ValueTask DisposeAsync()
    {
        await _browser.DisposeAsync();
        _playwright.Dispose();
    }

    internal static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
