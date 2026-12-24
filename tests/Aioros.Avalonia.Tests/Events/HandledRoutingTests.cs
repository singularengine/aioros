using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Events;

public sealed partial class HandledRoutingTests(EngineFixture fixture)
{
    private static readonly Aioros.Pages.PageDefinition Page = EngineFixture.Page("Bubbling");

    [Fact]
    [Trait("AC", "HANDLERS-14")]
    public async Task ATapIsRaisedOnTheElementUnderThePointerAndBubblesAsync()
    {
        var model = new Handling();
        var body = await BodyAsync(model);
        var (outer, inner) = (Token(body, "Outer"), Token(body, "Inner"));

        await PostAsync(model, inner + "|t|10,10,0,m,100,40");
        await PostAsync(model, outer + "|t|150,20,0,m,300,120");
        await PostAsync(model, outer + "|t|50,20,0,m,600,240");

        Assert.Equal(["inner 10,10 Label", "outer 10,10 Label", "outer 150,20 Outer", "inner 25,10 Label", "outer 25,10 Label"], model.Log);
    }

    [Fact]
    [Trait("AC", "HANDLERS-15")]
    public async Task AKeysReleaseIsRaisedOnTheFocusedElementAndBubblesAsync()
    {
        var model = new Handling();
        var outer = Token(await BodyAsync(model), "Outer");

        var answer = await PostAsync(model, outer + "|k|0|KeyA|a|100,56,300,120");

        Assert.Equal(PostStatus.Rendered, answer.Status);
        Assert.Equal(["keyup A Field"], model.Log);
    }

    [Fact]
    [Trait("AC", "HANDLERS-16")]
    public async Task ATextBoxTheAppsCodeHandlesATapOnIsMarkedAPlainOneIsNotAsync()
    {
        var model = new Handling();
        var body = await BodyAsync(model);
        var tappable = Token(body, "Tappable");

        var answer = await PostAsync(model, tappable + "|t|5,5,0,m");

        Assert.Equal(["tk", "t", "t"], MarkPattern().Matches(body).Select(static match => match.Groups[1].Value));
        Assert.Equal(PostStatus.Rendered, answer.Status);
        Assert.Single(model.Log, static line => line.StartsWith("field ", StringComparison.Ordinal));
    }

    private async Task<string> BodyAsync(Handling model) => EngineFixture.Body(await fixture.RenderAsync(Page, "light", model), model);

    private async Task<PostOutcome> PostAsync(Handling model, string posted) => await fixture.PostAsync(Page, model, ("_evt", posted));

    private static string Token(string body, string name) => MarkPattern().Matches(body)[Array.IndexOf(Marked, name)].Groups[2].Value;

    private static readonly string[] Marked = ["Outer", "Inner", "Tappable"];

    [GeneratedRegex("data-aioros-events=\"([a-z]+)\" data-aioros-event=\"([^\"]+)\"")]
    private static partial Regex MarkPattern();
}
