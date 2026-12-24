using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Controls;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed class NegatedBindingTests(EngineFixture fixture)
{
    private const string GameBody = """
        <StackPanel>
          <Button Content="Resign" Command="{Binding ResignCommand}" IsEnabled="{Binding !IsOver}" />
          <Button Content="Rematch" Command="{Binding PlayCommand}" CommandParameter="rematch" IsEnabled="{Binding !!IsOver}" />
          <Button Content="Claim" Command="{Binding PlayCommand}" CommandParameter="claim" IsEnabled="{Binding !Winner}" />
          <Button Content="Review" IsEnabled="{Binding !!Winner}" />
          <TextBlock Text="decided" IsVisible="{Binding !!Winner}" />
        </StackPanel>
        """;

    private static readonly (string Pressed, bool Over, PostStatus? Status, string Moves)[] Presses =
        [("Resign", false, PostStatus.Rendered, ""), ("Resign", true, PostStatus.Conflict, ""), ("Rematch", false, PostStatus.Conflict, ""), ("Rematch", true, PostStatus.Rendered, "rematch")];

    [Fact]
    [Trait("AC", "ENGINE-545")]
    public async Task ANegatedEnabledStateIsPlannedAsAvaloniaRendersItAsync()
    {
        var page = await fixture.PlansLikeAvaloniaAsync(GameBody, GameBoard.Playing, GameBoard.Over, GameBoard.Counted);
        var engine = new List<(string, bool, PostStatus?, string)>();
        var planned = new List<(string, bool, PostStatus?, string)>();
        foreach (var (pressed, over, _, _) in Presses)
        {
            var html = EngineFixture.Body(page, Board(over));
            var form = ImmutableDictionary<string, string>.Empty.Add("_btn", Regex.Match(html, "name=\"_btn\" value=\"([^\"]*)\"[^>]*>" + pressed).Groups[1].Value);
            var posted = Board(over);
            var applied = Board(over);

            var outcome = await fixture.PostAsync(GameBody, posted, [.. form.Select(static field => (field.Key, field.Value))]);
            var status = await PlanForms.ApplyAsync(page.Plan, [applied], form, new Plans.AdapterSlotResolver());

            engine.Add((pressed, over, outcome.Status, string.Join(',', posted.Moves)));
            planned.Add((pressed, over, status, string.Join(',', applied.Moves)));
        }

        Assert.Equal(Presses, engine);
        Assert.Equal(Presses, planned);
        Assert.Equal((false, true), (Disabled(page, GameBoard.Playing, "Resign"), Disabled(page, GameBoard.Over, "Resign")));
    }

    private const string NoteBody = """
        <StackPanel>
          <TextBox Text="{Binding Note}" IsReadOnly="{Binding !IsOver}" />
          <NumericUpDown Value="{Binding Clock}" IsReadOnly="{Binding !!IsOver}" />
          <Button Content="Send" Command="{Binding PlayCommand}" CommandParameter="send" />
        </StackPanel>
        """;

    [Fact]
    [Trait("AC", "ENGINE-546")]
    public async Task ANegatedReadOnlyFlagIsPlannedAsAvaloniaRendersItAsync()
    {
        var page = await fixture.PlansLikeAvaloniaAsync(NoteBody, GameBoard.Playing, GameBoard.Over, GameBoard.Counted);
        var engine = new List<(bool, string, decimal?)>();
        var planned = new List<(bool, string, decimal?)>();
        foreach (var over in (bool[])[false, true])
        {
            var html = EngineFixture.Body(page, Board(over));
            var form = Names.Form(html, ("f0", "resign"), ("f1", "9")).SetItem("_btn", Regex.Match(html, "name=\"_btn\" value=\"([^\"]*)\"").Groups[1].Value);
            var posted = Board(over);
            var applied = Board(over);

            await fixture.PostAsync(NoteBody, posted, [.. form.Select(static field => (field.Key, field.Value))]);
            await PlanForms.ApplyAsync(page.Plan, [applied], form, new Plans.AdapterSlotResolver());

            engine.Add((over, posted.Note, posted.Clock));
            planned.Add((over, applied.Note, applied.Clock));
        }

        Assert.Equal([(false, "draw?", 9m), (true, "resign", 5m)], engine);
        Assert.Equal(engine, planned);
        Assert.Matches("<input[^>]* readonly", EngineFixture.Body(page, GameBoard.Playing));
    }

    private static GameBoard Board(bool over) => over ? GameBoard.Over : GameBoard.Playing;

    private static bool Disabled(CompiledPage page, GameBoard model, string content) =>
        Regex.IsMatch(EngineFixture.Body(page, model), "<button[^>]* disabled>" + content);
}
