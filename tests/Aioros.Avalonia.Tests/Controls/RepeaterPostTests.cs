using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class RepeaterPostTests(EngineFixture fixture)
{
    private const string Body = """
        <StackPanel>
          <ItemsRepeater ItemsSource="{Binding Patches}" a:Web.ItemKey="Index">
            <ItemsRepeater.ItemTemplate>
              <DataTemplate x:DataType="m:QuiltPatch">
                <Button Command="{Binding $parent[ItemsRepeater].((m:Quilt)DataContext).TurnCommand}" CommandParameter="{Binding}" Content="{Binding Turn}" />
              </DataTemplate>
            </ItemsRepeater.ItemTemplate>
          </ItemsRepeater>
          <TextBlock Text="{Binding Status}" />
        </StackPanel>
        """;

    private async Task<(PostOutcome Outcome, string Answer, string Turned)> TurnSecondAsync()
    {
        var html = await fixture.HtmlAsync(Body, new Quilt());
        var pressed = Regex.Matches(html, "name=\"_btn\" value=\"([^\"]*)\"")[1].Groups[1].Value;
        var model = new Quilt();
        var outcome = await fixture.PostAsync(Body, model, ("_btn", pressed));
        return (outcome, EngineFixture.Body(outcome.Page!, model), PlanValues.Parameter(model.Patches[1]));
    }

    [Fact]
    [Trait("AC", "ENGINE-751")]
    public async Task ARepeatersNewElementsAreNotTakenForAPromptAsync()
    {
        var (outcome, answer, _) = await TurnSecondAsync();

        Assert.False(outcome.Shows);
        Assert.DoesNotContain("class=\"prompt\"", answer, StringComparison.Ordinal);
        Assert.Equal(3, Regex.Count(answer, "<div role=\"listitem\" class=\"li\"><button "));
        Assert.Contains("Patch 1 turned", answer, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-752")]
    public async Task ARepeaterWritesTheItemACommandPutInPlaceOfAnotherAsync()
    {
        var (_, answer, turned) = await TurnSecondAsync();
        var patches = Regex.Matches(answer, "<button type=\"submit\" name=\"_btn\" value=\"[^|\"]*\\|([^\"]*)\"[^>]*>([^<]*)</button>").Select(match => (Parameter: match.Groups[1].Value, Text: match.Groups[2].Value)).ToList();

        Assert.Equal(["0", "90", "0"], patches.Select(patch => patch.Text));
        Assert.Equal(turned, patches[1].Parameter);
    }
}
