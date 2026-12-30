using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Plans;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

public sealed partial class NestedItemStatesTests(EngineFixture fixture)
{
    private const string Turns = """
        <ItemsControl ItemsSource="{Binding Turns}">
          <ItemsControl.DataTemplates>
            <DataTemplate x:DataType="m:NestedText"><TextBlock Text="{Binding Text}" /></DataTemplate>
            <DataTemplate x:DataType="m:NestedTool"><ToggleButton IsChecked="{Binding IsOpen}" Content="{Binding Verb}" /></DataTemplate>
          </ItemsControl.DataTemplates>
          <ItemsControl.ItemTemplate>
            <DataTemplate x:DataType="m:NestedTurn">
              <ItemsControl IsVisible="{Binding FromAgent}" ItemsSource="{Binding Parts}" />
            </DataTemplate>
          </ItemsControl.ItemTemplate>
        </ItemsControl>
        """;

    [Fact]
    [Trait("AC", "ENGINE-999")]
    public async Task AStateInANestedListsItemNamesItsPlaceInTheKeyedItemAsync()
    {
        var page = await fixture.PlansLikeAvaloniaAsync(Turns, NestedTurns.With(1), NestedTurns.With(0), NestedTurns.With(2), NestedTurns.With(3));
        await fixture.PlansLikeAvaloniaAsync(Turns, NestedTurns.AfterAQuestion(1), NestedTurns.AfterAQuestion(0), NestedTurns.AfterAQuestion(2));
        var body = EngineFixture.Body(page, NestedTurns.With(2));
        var states = StateName().Matches(body).Select(static match => match.Value).ToList();
        var written = Hidden().Matches(body).ToImmutableDictionary(static match => match.Groups[1].Value, static match => match.Groups[2].Value);
        var toggles = Toggle().Matches(body).Select(static match => match.Groups[1].Value).ToList();

        var (opened, openedPlan) = await PostBothAsync(page, written.SetItem(toggles[1], "on"), 2);
        var (gone, gonePlan) = await PostBothAsync(page, ImmutableDictionary<string, string>.Empty.Add(states[1], "False"), 1);

        Assert.Equal(2, states.Count);
        Assert.Matches("^_s0~[0-9a-f]{24}\\.1$", states[0]);
        Assert.Equal(states[0][..^1] + "2", states[1]);
        Assert.Equal((PostStatus.Rendered, PostStatus.Rendered), (opened.Status, openedPlan.Status));
        Assert.Equal([false, true], opened.Model.Opened);
        Assert.Equal([false, true], openedPlan.Model.Opened);
        Assert.Equal((PostStatus.Stale, PostStatus.Stale), (gone.Status, gonePlan.Status));
        Assert.Equal([false], gone.Model.Opened);
        Assert.Equal([false], gonePlan.Model.Opened);
    }

    private async Task<((PostStatus Status, NestedTurns Model) Engine, (PostStatus Status, NestedTurns Model) Plan)> PostBothAsync(CompiledPage page, ImmutableDictionary<string, string> form, int tools)
    {
        var (engine, planned) = (NestedTurns.With(tools), NestedTurns.With(tools));
        var posted = await fixture.PostAsync(Turns, engine, [.. form.Select(static field => (field.Key, field.Value))]);
        var applied = await PlanForms.ApplyAsync(page.Plan, [planned], form, new AdapterSlotResolver());
        return ((posted.Status, engine), (applied ?? throw new InvalidOperationException("the plan does not answer the post"), planned));
    }

    [GeneratedRegex("_s[0-9]+~[0-9a-f]{24}(\\.[0-9]+)*")]
    private static partial Regex StateName();

    [GeneratedRegex("<input type=\"hidden\" name=\"([^\"]+)\" value=\"([^\"]*)\">")]
    private static partial Regex Hidden();

    [GeneratedRegex("<input type=\"checkbox\" name=\"([^\"]+)\"")]
    private static partial Regex Toggle();
}
