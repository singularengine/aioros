using System.Collections.Immutable;
using System.Globalization;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Models;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Tests.Snapshots;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Playwright;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed partial class ChosenCultureTests(EngineFixture fixture)
{
    private const string SpanishDate = "jueves, 12 de junio de 2025";

    private const string JapaneseDate = "2025年6月12日木曜日";

    private const string Rating = "() => [...document.querySelectorAll('body *')].find(e => !e.children.length && /^4[.,]92$/.test(e.textContent.trim()))?.textContent.trim()";

    private static readonly PageSnapshot Kept = FlatSnapshots.Of<Tongue>(0, 1, new FlatMember<Tongue>("LanguageIndex", static model => KeptValues.Format(model.LanguageIndex), static (model, text) => KeptValues.TryValue<int>(text, out var index) && Pick(model, index)));

    private static bool Pick(Tongue model, int index)
    {
        model.LanguageIndex = index;
        return true;
    }

    private static readonly PageSnapshot Quiet = FlatSnapshots.Of<Tongue>(0, 1, new FlatMember<Tongue>("LanguageIndex", static model => KeptValues.Format(model.LanguageIndex), static (model, text) => KeptValues.TryValue<int>(text, out var index) && Store(model, index)));

    private static PageDefinition Page(bool planned) =>
        PageServer.Page("/tongue", "Tongue", static _ => new Tongue()) with { Snapshot = Kept, AnywhereCommands = planned ? ["PickCommand"] : [] };

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "<LanguageIndex>k__BackingField")]
    private static extern ref int LanguageIndex(Tongue model);

    private static bool Store(Tongue model, int index)
    {
        LanguageIndex(model) = index;
        return true;
    }

    [Fact]
    [Trait("AC", "SSR-680")]
    public async Task TheCultureAViewModelChoseStaysForThePostsAfterItAsync()
    {
        foreach (var planned in new[] { true, false })
        {
            await using var app = await PageServer.StartPlannedAsync(fixture, fixture.Engine, Page(planned) with { Snapshot = Quiet, AnywhereCommands = planned ? ["PickCommand", "StayCommand"] : [] });
            var visitor = new Visitor(app);
            var first = await visitor.GetAsync("/tongue");

            var spanish = await visitor.PressAsync(first, "Spanish");
            var stayed = await visitor.PressAsync(spanish.Html, "Stay");
            var again = await visitor.PressAsync(stayed.Html, "Stay");
            var anew = await visitor.GetAsync("/tongue");

            Assert.Equal(("4,92", SpanishDate), Shown(spanish.Html));
            Assert.Equal((("4,92", SpanishDate), "es-ES"), (Shown(stayed.Html), stayed.Language));
            Assert.Equal((("4,92", SpanishDate), "es-ES"), (Shown(again.Html), again.Language));
            Assert.Equal(("4.92", "Thursday, June 12, 2025"), Shown(anew));
        }
    }

    [Fact]
    [Trait("AC", "SSR-651")]
    public async Task APostRendersInTheCultureItsViewModelChoseAsync()
    {
        foreach (var planned in new[] { true, false })
        {
            await using var app = await PageServer.StartPlannedAsync(fixture, fixture.Engine, Page(planned));
            var visitor = new Visitor(app);
            var first = await visitor.GetAsync("/tongue");

            var spanish = await visitor.PressAsync(first, "Spanish");
            var japanese = await visitor.PressAsync(spanish.Html, "Japanese");
            var again = await visitor.PressAsync(japanese.Html, "Spanish");

            Assert.Equal(("4.92", "Thursday, June 12, 2025"), Shown(first));
            Assert.Equal(("4,92", SpanishDate), Shown(spanish.Html));
            Assert.Equal(("4.92", JapaneseDate), Shown(japanese.Html));
            Assert.Equal(("4,92", SpanishDate), Shown(again.Html));
        }
    }

    [Fact]
    [Trait("AC", "SSR-652")]
    public async Task ACultureAVisitorChoseNeverReachesAnotherVisitorAsync()
    {
        await using var app = await PageServer.StartPlannedAsync(fixture, fixture.Engine, Page(planned: true), Page(planned: false) with { Route = "/engine" });
        var spaniard = new Visitor(app);
        var japanese = new Visitor(app);
        var reader = new Visitor(app);

        static async Task<List<(string, string)>> PostsAsync(Visitor visitor, string path, string press)
        {
            var shown = new List<(string, string)>();
            var html = await visitor.GetAsync(path);
            for (var round = 0; round < 20; round++)
            {
                html = (await visitor.PressAsync(html, press)).Html;
                shown.Add(Shown(html));
            }

            return shown;
        }

        async Task<List<(string, string)>> ReadsAsync()
        {
            var shown = new List<(string, string)>();
            for (var round = 0; round < 20; round++)
            {
                shown.Add(Shown(await reader.GetAsync(round % 2 == 0 ? "/tongue" : "/engine")));
            }

            return shown;
        }

        var spanish = PostsAsync(spaniard, "/tongue", "Spanish");
        var nihon = PostsAsync(japanese, "/engine", "Japanese");
        var read = ReadsAsync();
        await Task.WhenAll(spanish, nihon, read);

        Assert.All(await spanish, static shown => Assert.Equal(("4,92", SpanishDate), shown));
        Assert.All(await nihon, static shown => Assert.Equal(("4.92", JapaneseDate), shown));
        Assert.All(await read, static shown => Assert.Equal(("4.92", "Thursday, June 12, 2025"), shown));
    }

    [Fact]
    [Trait("AC", "SSR-653")]
    public async Task TheDocumentsLanguageFollowsTheCultureAViewModelChoseAsync()
    {
        await using var app = await PageServer.StartServedAsync(fixture, Page(planned: true));
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var page = await browser.NewPageAsync();
        var languages = new List<string?>();
        page.Response += (_, response) =>
        {
            if (response.Request.Method == "POST")
            {
                languages.Add(response.Headers.GetValueOrDefault("content-language"));
            }
        };

        await page.GotoAsync(PageServer.Address(app) + "/tongue");
        var start = await page.EvaluateAsync<string>("() => document.documentElement.lang");
        await page.GetByRole(AriaRole.Button, new() { Name = "Spanish" }).ClickAsync();
        await page.WaitForFunctionAsync("() => document.documentElement.lang === 'es-ES' && !document.querySelector('form[aria-busy=\"true\"]')");
        var spanish = await page.EvaluateAsync<string>(Rating);
        await page.GetByRole(AriaRole.Button, new() { Name = "Japanese" }).ClickAsync();
        await page.WaitForFunctionAsync("() => document.documentElement.lang === 'ja-JP' && !document.querySelector('form[aria-busy=\"true\"]')");
        var japanese = await page.EvaluateAsync<string>(Rating);

        Assert.Equal("en", start);
        Assert.Equal(["es-ES", "ja-JP"], languages);
        Assert.Equal("4,92", spanish);
        Assert.Equal("4.92", japanese);
    }

    private static (string Rating, string When) Shown(string html)
    {
        var texts = Texts().Matches(html).Select(static match => WebUtility.HtmlDecode(match.Groups[1].Value)).ToList();
        return (texts.First(static text => text.StartsWith('4')), texts.First(static text => text.Contains("2025", StringComparison.Ordinal)));
    }

    [GeneratedRegex(">([^<>]*(?:4[.,]92|2025)[^<>]*)<")]
    private static partial Regex Texts();

    [GeneratedRegex("aioros-visitor=([0-9a-f]{32})")]
    private static partial Regex VisitorCookie();

    private sealed class Visitor(WebApplication app)
    {
        private readonly HttpClient _client = app.GetTestClient();
        private string? _cookie;

        public async Task<string> GetAsync(string path)
        {
            using var request = Request(HttpMethod.Get, path);
            using var answer = await _client.SendAsync(request, TestContext.Current.CancellationToken);
            Remember(answer);
            return await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        }

        public async Task<(HttpStatusCode Status, string Html, string? Language)> PressAsync(string html, string press)
        {
            var path = Action().Match(html) is { Success: true } action ? WebUtility.HtmlDecode(action.Groups[1].Value) : "/tongue";
            using var request = Request(HttpMethod.Post, path);
            using var content = new FormUrlEncodedContent(PressedForms.Press(html, press));
            request.Content = content;
            using var answer = await _client.SendAsync(request, TestContext.Current.CancellationToken);
            Remember(answer);
            var text = await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.True(answer.StatusCode == HttpStatusCode.OK, text);
            return (answer.StatusCode, text, answer.Content.Headers.ContentLanguage.FirstOrDefault());
        }

        private HttpRequestMessage Request(HttpMethod method, string path)
        {
            var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
            if (_cookie is not null)
            {
                request.Headers.Add("Cookie", "aioros-visitor=" + _cookie);
            }

            return request;
        }

        private void Remember(HttpResponseMessage answer)
        {
            if (answer.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Select(static cookie => VisitorCookie().Match(cookie)).FirstOrDefault(static match => match.Success) is { } issued)
            {
                _cookie = issued.Groups[1].Value;
            }
        }
    }

    [GeneratedRegex("<form\\b[^>]*\\baction=\"([^\"]*)\"")]
    private static partial Regex Action();
}
