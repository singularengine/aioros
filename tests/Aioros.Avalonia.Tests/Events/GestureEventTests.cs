using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Events;

public sealed partial class GestureEventTests(EngineFixture fixture)
{
    private static readonly Aioros.Pages.PageDefinition Page = EngineFixture.Page("Gestured");

    [Fact]
    [Trait("AC", "POINTER-10")]
    public async Task ControlsWhoseCodeHandlesAGestureAreMarkedAsync()
    {
        var model = new Gesturing();
        var page = await fixture.RenderAsync(Page, "light", model);
        var body = EngineFixture.Body(page, model);

        Assert.Equal(["tn", "s", "f"], Marks(body).Select(static mark => mark.Kinds));
        Assert.Matches("data-aioros-events=\"s\" data-aioros-event=\"[^\"]+\" data-aioros-swiper=\"x m 5\"", body);
        Assert.Matches("data-aioros-events=\"f\" data-aioros-event=\"[^\"]+\" data-aioros-pull=\"down 80\"", body);
        Assert.Matches("<button type=\"submit\" name=\"_btn\" value=\"[^\"]+\" data-aioros-repeat=\"400 100\"", body);
        Assert.Contains("[data-aioros-pull],[data-aioros-pull] *{overscroll-behavior:contain}", page.Css, StringComparison.Ordinal);
        Assert.Contains("[data-aioros-swiper^=\"x \"]{touch-action:pan-y}", page.Css, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "POINTER-11")]
    public async Task APostedHoldRunsHoldingAsAvaloniaRaisesItAsync()
    {
        var model = new Gesturing();
        var tile = Token(EngineFixture.Body(await fixture.RenderAsync(Page, "light", model), model), "tn");

        foreach (var posted in (string[])["s|150,40,0,m,200,80", "e|150,40,0,m,200,80", "s|50,40,0,m,200,80", "e|50,40,0,m,200,80", "s|50,40,0,t,200,80", "c|50,40,0,t,200,80"])
        {
            Assert.Equal(PostStatus.Rendered, (await PostAsync(model, ("_evt", tile + "|n|" + posted))).Status);
        }

        Assert.Equal(
            ["holding Started 150,40 Mouse Tile", "holding Completed 150,40 Mouse Tile", "right Tile", "tapped Inner", "holding Started 50,40 Touch Inner", "holding Canceled 50,40 Touch Inner"],
            model.Log);
    }

    [Fact]
    [Trait("AC", "POINTER-13")]
    public async Task APostedSwipeRunsItsStepsAndItsEndOnTheRecognizersElementAsync()
    {
        var model = new Gesturing();
        var line = Token(EngineFixture.Body(await fixture.RenderAsync(Page, "light", model), model), "s");

        var answer = await PostAsync(model, ("_evt", line + "|s|30,0,600,0;50,0,800,0;45,0,900,0|900,0"));

        Assert.Equal(PostStatus.Rendered, answer.Status);
        var id = Regex.Match(model.Log[0], "^swipe Line ([0-9]+) ").Groups[1].Value;
        Assert.Equal([$"swipe Line {id} 30,0", $"swipe Line {id} 50,0", $"swipe Line {id} 45,0", $"swiped {id} 900,0"], model.Log);
        Assert.True(model.Removed);
        Assert.DoesNotContain(">Soup<", EngineFixture.Body(answer.Page!, model), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "POINTER-15")]
    public async Task APostedPullRunsTheRefreshAndAnswersOnceItCompletesAsync()
    {
        var model = new Gesturing();
        var container = Token(EngineFixture.Body(await fixture.RenderAsync(Page, "light", model), model), "f");

        var answer = await PostAsync(model, ("_evt", container + "|f|"));

        Assert.Equal(PostStatus.Rendered, answer.Status);
        Assert.Equal(["refresh", "refreshed"], model.Log);
        Assert.Contains("Synced now", EngineFixture.Body(answer.Page!, model), StringComparison.Ordinal);
    }

    private Task<PostOutcome> PostAsync(Gesturing model, params (string Key, string Value)[] fields) => fixture.PostAsync(Page, model, fields).AsTask();

    private static List<(string Kinds, string Token)> Marks(string body) =>
        [.. MarkPattern().Matches(body).Select(static match => (match.Groups[1].Value, match.Groups[2].Value))];

    private static string Token(string body, string kinds) => Marks(body).First(mark => mark.Kinds == kinds).Token;

    [GeneratedRegex("data-aioros-events=\"([a-z]+)\" data-aioros-event=\"([^\"]+)\"")]
    private static partial Regex MarkPattern();
}
