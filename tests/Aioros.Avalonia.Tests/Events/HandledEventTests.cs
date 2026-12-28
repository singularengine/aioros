using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Events;

public sealed partial class HandledEventTests(EngineFixture fixture)
{
    private static readonly Aioros.Pages.PageDefinition Page = EngineFixture.Page("Handled");

    [Fact]
    [Trait("AC", "HANDLERS-01")]
    public async Task AControlWhoseAppCodeHandlesADiscreteEventIsMarkedAsync()
    {
        var body = await BodyAsync(new Handling());

        var marked = Marks(body);
        Assert.Equal(["extdck", "v", "oh", "g", "oh", "g", "oh", "g"], marked.Select(static mark => mark.Kinds));
        Assert.Equal(marked.Count, marked.Select(static mark => mark.Token).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(8, Regex.Count(body, "data-aioros-events="));
        Assert.DoesNotMatch("<input [^>]*data-aioros-events", body);
    }

    [Fact]
    [Trait("AC", "HANDLERS-02")]
    public async Task APostedViewportChangeRunsTheViewportHandlerAsync()
    {
        var model = new Handling();
        var page = await fixture.RenderAsync(Page, "light", model);
        var section = Token(EngineFixture.Body(page, model), "v");
        Assert.Contains("opacity:0.25", SectionStyle(page, model), StringComparison.Ordinal);

        var answer = await PostAsync(model, ("_evt", section + "|v|0,-300,1280,800"));

        Assert.Equal(PostStatus.Rendered, answer.Status);
        Assert.Contains("viewport 0,-300,1280,800", model.Log);
        var body = EngineFixture.Body(answer.Page!, model);
        Assert.DoesNotContain("opacity", SectionStyle(answer.Page!, model), StringComparison.Ordinal);
        Assert.DoesNotContain("data-aioros-events=\"v\"", body, StringComparison.Ordinal);
        Assert.Contains("name=\"_se\"", body, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "HANDLERS-03")]
    public async Task ThePointerEnteringAndLeavingRunsTheHandlersAsync()
    {
        var model = new Handling();
        var hover = Token(await BodyAsync(model), "extdck");

        var entered = await PostAsync(model, ("_evt", hover + "|e|12.5,30,6,t"));
        var exited = await PostAsync(model, ("_evt", hover + "|x|0,0,0,m"));

        Assert.Equal((PostStatus.Rendered, PostStatus.Rendered), (entered.Status, exited.Status));
        Assert.Equal(["entered 12.5,30 Control, Shift Touch", "exited 0,0 None Mouse"], Input(model));
    }

    [Fact]
    [Trait("AC", "HANDLERS-04")]
    public async Task ATapADoubleTapAndAContextRequestRunTheirHandlersAsync()
    {
        var model = new Handling();
        var hover = Token(await BodyAsync(model), "extdck");

        await PostAsync(model, ("_evt", hover + "|t|5,6,0,m"));
        await PostAsync(model, ("_evt", hover + "|d|7,8,1,p"));
        await PostAsync(model, ("_evt", hover + "|c|9,10,0,m"));

        Assert.Equal(["tapped 5,6 None Mouse", "double 7,8 Alt Pen", "context 9,10"], Input(model));
    }

    [Fact]
    [Trait("AC", "HANDLERS-05")]
    public async Task AKeysReleaseRunsTheKeyUpHandlerAsync()
    {
        var model = new Handling();
        var hover = Token(await BodyAsync(model), "extdck");

        await PostAsync(model, ("_evt", hover + "|k|4|KeyQ|Q"));
        await PostAsync(model, ("_evt", hover + "|k|0|ArrowLeft|ArrowLeft"));

        Assert.Equal(["keyup Q Q Q Shift", "keyup Left ArrowLeft - None"], Input(model));
    }

    [Fact]
    [Trait("AC", "HANDLERS-06")]
    public async Task ADropRunsTheSourcesDragAndTheTargetsDropOnceAsync()
    {
        var model = new Handling();
        var marks = Marks(await BodyAsync(model));
        var rows = marks.Where(static mark => mark.Kinds == "oh").Select(static mark => mark.Token).ToList();
        var grips = marks.Where(static mark => mark.Kinds == "g").Select(static mark => mark.Token).ToList();

        var answer = await PostAsync(model, ("_evt", $"{grips[2]}|g|4,4,0,m|{rows[0]}|10,12"));

        Assert.Equal(PostStatus.Rendered, answer.Status);
        Assert.Equal(["pressed c True", "enter a 10,12 Move c", "over a 10,12 Move Border", "drop a 10,12 Move c", "moved c 0", "dragged Move"], Input(model));
        Assert.Equal(["c", "a", "b"], model.Tracks.Select(static track => track.Id));
        var body = EngineFixture.Body(answer.Page!, model);
        Assert.True(body.IndexOf("Gamma", StringComparison.Ordinal) < body.IndexOf("Alpha", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "HANDLERS-07")]
    public async Task APressWhoseHandlerStartsNoDragDropsNothingAsync()
    {
        var model = new Handling();
        var marks = Marks(await BodyAsync(model));
        var rows = marks.Where(static mark => mark.Kinds == "oh").Select(static mark => mark.Token).ToList();
        var grips = marks.Where(static mark => mark.Kinds == "g").Select(static mark => mark.Token).ToList();

        var answer = await PostAsync(model, ("_evt", $"{grips[1]}|g|4,4,0,m|{rows[0]}|10,12"));

        Assert.Equal(PostStatus.Rendered, answer.Status);
        Assert.Equal(["pressed b True"], Input(model));
        Assert.Equal(["a", "b", "c"], model.Tracks.Select(static track => track.Id));
    }

    [Fact]
    [Trait("AC", "HANDLERS-08")]
    public async Task AnEventAControlDoesNotHandleIsRefusedAsync()
    {
        var model = new Handling();
        var body = await BodyAsync(model);
        var hover = Token(body, "extdck");
        var section = Token(body, "v");

        var unknown = await PostAsync(model, ("_evt", "900|t|1,1,0,m"));
        var unhandled = await PostAsync(model, ("_evt", section + "|t|1,1,0,m"));
        var malformed = await PostAsync(model, ("_evt", hover + "|t|x,1,0,m"));

        Assert.Equal([PostStatus.Conflict, PostStatus.Conflict, PostStatus.Conflict], [unknown.Status, unhandled.Status, malformed.Status]);
        Assert.Empty(Input(model));
    }

    [Fact]
    [Trait("AC", "HANDLERS-09")]
    public async Task WhatAHandlerChangedIsKeptOnTheNextPostAsync()
    {
        var model = new Handling();
        var section = Token(await BodyAsync(model), "v");
        var revealed = EngineFixture.Body((await PostAsync(model, ("_evt", section + "|v|0,-300,1280,800"))).Page!, model);

        var answer = await PostAsync(model, ("_btn", Button(revealed)), ("_se", Effects(revealed)));

        Assert.Equal(PostStatus.Rendered, answer.Status);
        Assert.Equal(1, model.Pressed);
        var body = EngineFixture.Body(answer.Page!, model);
        Assert.DoesNotContain("opacity", SectionStyle(answer.Page!, model), StringComparison.Ordinal);
        Assert.DoesNotContain("data-aioros-events=\"v\"", body, StringComparison.Ordinal);
        Assert.Equal(Effects(revealed), Effects(body));
    }

    [Fact]
    [Trait("AC", "HANDLERS-17")]
    public async Task ADragMovingBetweenTargetsRaisesTheDragLeavingOneAndEnteringTheOtherAsync()
    {
        var model = new Handling();
        var marks = Marks(await BodyAsync(model));
        var rows = marks.Where(static mark => mark.Kinds == "oh").Select(static mark => mark.Token).ToList();
        var grips = marks.Where(static mark => mark.Kinds == "g").Select(static mark => mark.Token).ToList();

        var moved = await PostAsync(model, ("_evt", $"{grips[2]}|h|4,4,0,m|{rows[0]}|10,12,1280,40|{rows[1]}|30,10,1280,40"));
        var between = Input(model);
        model.Log.Clear();
        var left = await PostAsync(model, ("_evt", $"{grips[2]}|h|4,4,0,m|{rows[1]}|30,10,1280,40||"));

        Assert.Equal((PostStatus.Rendered, PostStatus.Rendered), (moved.Status, left.Status));
        Assert.Equal(["pressed c True", "leave a", "enter b 30,10 Move c", "over b 30,10 Move TextBlock", "dragged None"], between);
        Assert.Equal(["pressed c True", "leave b", "dragged None"], Input(model));
        Assert.Equal(["a", "b", "c"], model.Tracks.Select(static track => track.Id));
        Assert.DoesNotContain("name=\"_se\"", EngineFixture.Body(moved.Page!, model), StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"_se\"", EngineFixture.Body(left.Page!, model), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "HANDLERS-18")]
    public async Task ThePagesFirstAnswerRunsNoViewportHandlerAsync()
    {
        var model = new Handling();
        var reveal = EngineFixture.Page("Reveal");

        var handled = await fixture.RenderAsync(Page, "light", model);
        var revealed = await fixture.RenderAsync(reveal, "light", [null]);

        Assert.DoesNotContain(model.Log, static line => line.StartsWith("viewport ", StringComparison.Ordinal));
        Assert.Contains("opacity:0.25", SectionStyle(handled, model), StringComparison.Ordinal);
        Assert.Single(Marks(EngineFixture.Body(handled, model)), static mark => mark.Kinds == "v");
        Assert.Equal(3, Marks(EngineFixture.Body(revealed, [null])).Count(static mark => mark.Kinds == "v"));
        Assert.All(["s1", "s2", "s3"], name => Assert.Matches("opacity:0[;}]", Style(revealed, null, name)));
    }

    [Fact]
    [Trait("AC", "HANDLERS-24")]
    public async Task WhatAButtonsClickHandlerChangedIsKeptOnTheNextPostAsync()
    {
        var page = PageServer.Page("/lit", "Lit", _ => new Handling());
        var first = new Handling();
        var html = EngineFixture.Body(await fixture.RenderAsync(page, "light", first), first);
        var lit = await fixture.Engine.PostAsync(page, [first], Controls.Names.Form(html, ("_btn", "0|")), [], "light", planAnswers: true, TestContext.Current.CancellationToken);
        var shown = lit.Page is { } answer ? EngineFixture.Body(answer, first) : string.Empty;
        var second = new Handling();
        var idle = await fixture.Engine.PostAsync(page, [second], Controls.Names.Form(shown, ("_btn", "1|"), ("_se", Effects(shown))), [], "dark", planAnswers: false, TestContext.Current.CancellationToken);

        Assert.Contains("Lights on", Effects(shown), StringComparison.Ordinal);
        Assert.Equal(["dock"], second.Log);
        Assert.Contains("Lights on", idle.Page is { } again ? EngineFixture.Body(again, second) : string.Empty, StringComparison.Ordinal);
    }

    private static List<string> Input(Handling model) => [.. model.Log.Where(static line => !line.StartsWith("viewport ", StringComparison.Ordinal))];

    private static string Button(string body) => System.Net.WebUtility.HtmlDecode(Regex.Match(body, "name=\"_btn\" value=\"([^\"]+)\"").Groups[1].Value);

    private static string Effects(string body) => System.Net.WebUtility.HtmlDecode(Regex.Match(body, "name=\"_se\" value=\"([^\"]*)\"").Groups[1].Value);

    [Fact]
    [Trait("AC", "HANDLERS-20")]
    public async Task TheFocusAndTheScrollToTheEndAPagesCodeGivesAsItLoadsAreWrittenAsync()
    {
        var chat = EngineFixture.Body(await fixture.RenderAsync(EngineFixture.Page("Chat"), "light", [null]), [null]);
        var keys = EngineFixture.Body(await fixture.RenderAsync(EngineFixture.Page("Keys"), "light", [null]), [null]);

        var inputs = Regex.Matches(chat, "<input [^>]*>").Select(static input => input.Value).ToList();
        Assert.Equal(2, inputs.Count);
        Assert.Contains(" autofocus", inputs[0], StringComparison.Ordinal);
        Assert.DoesNotContain("autofocus", inputs[1], StringComparison.Ordinal);
        Assert.Matches("<div [^>]*data-aioros-follow[^>]*class=\"[^\"]*\\bff\\b", chat);
        Assert.DoesNotContain("data-aioros-events", chat, StringComparison.Ordinal);
        Assert.Matches("<div tabindex=\"-1\" autofocus class=\"[^\"]*\"></div><div[^>]*>Turn with the arrows", keys);
    }

    private async Task<string> BodyAsync(Handling model) => EngineFixture.Body(await fixture.RenderAsync(Page, "light", model), model);

    private Task<PostOutcome> PostAsync(Handling model, params (string Key, string Value)[] fields) => fixture.PostAsync(Page, model, fields).AsTask();

    private static List<(string Kinds, string Token)> Marks(string body) =>
        [.. MarkPattern().Matches(body).Select(static match => (match.Groups[1].Value, match.Groups[2].Value))];

    private static string SectionStyle(CompiledPage page, Handling model) => Style(page, model, "section");

    private static string Style(CompiledPage page, Handling? model, string label)
    {
        var rule = Regex.Match(EngineFixture.Body(page, model), "<[^>]*aria-label=\"" + label + "\"[^>]*class=\"c (k[0-9a-f]+)\"").Groups[1].Value;
        return Regex.Match(page.Css, "\\." + rule + "\\{[^}]*\\}").Value;
    }

    private static string Token(string body, string kinds) => Marks(body).First(mark => mark.Kinds == kinds).Token;

    [GeneratedRegex("data-aioros-events=\"([a-z]+)\" data-aioros-event=\"([^\"]+)\"")]
    private static partial Regex MarkPattern();
}
