using System.Collections.Immutable;
using System.Globalization;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Controls;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed class TwoWayNegationTests(EngineFixture fixture)
{
    private const string Checks = """
          <CheckBox Content="Muted" IsChecked="{Binding !Muted}" />
          <CheckBox Content="Badge" IsChecked="{Binding !!Badge}" />
          <CheckBox Content="Name" IsChecked="{Binding !Name}" />
          <CheckBox Content="Clock" IsChecked="{Binding !Clock}" />
          <CheckBox Content="Marker" IsThreeState="True" IsChecked="{Binding !Marker}" />
        """;

    private const string ChecksBody = "<StackPanel>" + Checks + """
          <Button Content="Send" Command="{Binding PlayCommand}" CommandParameter="send" />
        </StackPanel>
        """;

    private static readonly (string Key, string Value)[][] CheckPosts =
        [[("f0", "on"), ("f1", "on"), ("f2", "on"), ("f3", "on"), ("f4", "true")], [("f4", "false")], [("f4", "null")]];

    private static readonly GameSeat[] Seats = [GameSeat.Fresh, GameSeat.Taken, GameSeat.Counted];

    [Fact]
    [Trait("AC", "ENGINE-547")]
    public async Task AvaloniaWritesANegatedStateBackThroughItsLogicalNotAsync()
    {
        var written = new List<string>();
        foreach (var seat in (Func<GameSeat>[])[() => GameSeat.Fresh, () => GameSeat.Taken, () => GameSeat.Counted])
        {
            var html = EngineFixture.Body(await fixture.CompileAsync(ChecksBody, seat()), seat());
            foreach (var post in CheckPosts)
            {
                var posted = seat();
                await fixture.PostAsync(ChecksBody, posted, [.. Names.Form(html, [.. post, ("_btn", "0|send")]).Select(static field => (field.Key, field.Value))]);
                written.Add(string.Join(' ', Value(posted.Muted), Value(posted.Badge), Value(posted.Name), Value(posted.Clock), Value(posted.Marker)));
            }
        }

        Assert.Equal(
            [
                "Boolean:False Boolean:True String:False Decimal:0 null",
                "Boolean:True null String:north Decimal:5 Boolean:True",
                "Boolean:True null String:north Decimal:5 null",
                "Boolean:False Boolean:True String:False Decimal:0 Int32:0",
                "Boolean:True String:gold String:true Decimal:1 Boolean:True",
                "Boolean:True String:gold String:true Decimal:1 Int32:0",
                "Boolean:False Int32:1 String:False null Boolean:False",
                "Boolean:True Boolean:False String:north Decimal:1 String:east",
                "Boolean:True Boolean:False String:north Decimal:1 String:east",
            ],
            written);
    }

    private const string TogglesBody = "<StackPanel>" + Checks + """
          <ToggleSwitch IsChecked="{Binding !Hints}" />
          <ToggleButton Content="Lock" IsChecked="{Binding !!Locked}" />
          <ToggleSplitButton Content="Pause" IsChecked="{Binding !Paused}" />
          <RadioButton GroupName="side" Content="Black" IsChecked="{Binding Black}" />
          <RadioButton GroupName="side" Content="White" IsChecked="{Binding !Black}" />
          <CommandBar><CommandBar.PrimaryCommands><CommandBarToggleButton Label="Clock" IsChecked="{Binding !Clockless}" /></CommandBar.PrimaryCommands></CommandBar>
          <Menu><MenuItem Header="View"><MenuItem Header="Sound" ToggleType="CheckBox" IsChecked="{Binding !Silent, Mode=TwoWay}" /></MenuItem></Menu>
          <Button Content="Send" Command="{Binding PlayCommand}" CommandParameter="send" />
        </StackPanel>
        """;

    private static readonly (string Key, string Value)[][] TogglePosts =
        [
            [("f0", "on"), ("f1", "on"), ("f2", "on"), ("f3", "on"), ("f4", "true"), ("f5", "on"), ("f6", "on"), ("f7", "on"), ("f8", "1"), ("f9", "on"), ("_btn", "1|send")],
            [("f4", "false"), ("f8", "0"), ("_btn", "1|send")],
            [("f4", "null"), ("f8", "1"), ("_btn", "1|send")],
            [("f0", "on"), ("f5", "on"), ("_btn", "0|")],
        ];

    [Fact]
    [Trait("AC", "ENGINE-548")]
    public async Task ANegatedTwoWayCheckIsPlannedAndPostedAsAvaloniaDoesAsync()
    {
        var page = await fixture.PlansLikeAvaloniaAsync(TogglesBody, Seats);

        var (engine, planned) = await PostBothAsync(page, TogglesBody, TogglePosts);

        Assert.Equal(engine, planned);
        Assert.Equal(12, engine.Distinct().Count());
    }

    private const string ExpandersBody = """
        <StackPanel>
          <Expander Header="Board" IsExpanded="{Binding !Collapsed, Mode=TwoWay}"><TextBlock Text="board" /></Expander>
          <Expander Header="Badge" IsExpanded="{Binding !!Badge, Mode=TwoWay}"><TextBlock Text="badge" /></Expander>
          <TreeView><TreeViewItem Header="Moves" IsExpanded="{Binding !Collapsed}"><TreeViewItem Header="e4" /></TreeViewItem></TreeView>
          <Button Content="Send" Command="{Binding PlayCommand}" CommandParameter="send" />
        </StackPanel>
        """;

    private static readonly (string Key, string Value)[][] ExpanderPosts =
        [[("f0", "on"), ("f1", "on"), ("_btn", "0|send")], [("_btn", "0|send")], [("_chg", "0")]];

    [Fact]
    [Trait("AC", "ENGINE-549")]
    public async Task ANegatedTwoWayExpansionIsPlannedAndPostedAsAvaloniaDoesAsync()
    {
        var page = await fixture.PlansLikeAvaloniaAsync(ExpandersBody, Seats);

        var (engine, planned) = await PostBothAsync(page, ExpandersBody, ExpanderPosts);

        Assert.Equal(engine, planned);
        Assert.Matches("<details[^>]* open", EngineFixture.Body(page, GameSeat.Fresh));
        Assert.DoesNotMatch("<details[^>]* open", EngineFixture.Body(page, GameSeat.Taken));
    }

    private const string ShellBody = """
        <StackPanel>
          <m:Shell a:Web.Flag="IsOpen" a:Web.Layout="Dock" IsOpen="{Binding !Open}" Height="200">
            <m:ShellSide DockPanel.Dock="Left"><TextBlock Text="Side" /></m:ShellSide>
            <m:ShellToggle a:Web.Flips="IsOpen" Content="Toggle" />
          </m:Shell>
        </StackPanel>
        """;

    private const string ModalBody = """
        <StackPanel>
          <m:PromptHost Height="400" />
          <m:MarkedModal x:Name="edit" IsOpen="{Binding !Open}" />
          <Button a:Web.Opens="{Binding #edit}" Content="Edit" />
        </StackPanel>
        """;

    [Fact]
    [Trait("AC", "ENGINE-550")]
    public async Task ANegatedTwoWayOverlayOrPanelFlagIsPlannedAndPostedAsAvaloniaDoesAsync()
    {
        var shell = await fixture.PlansLikeAvaloniaAsync(ShellBody, new ShellModel(true), new ShellModel(false));
        var modal = await fixture.PlansLikeAvaloniaAsync(ModalBody, new Editing(), new Editing { Open = true });
        var shown = Regex.Match(EngineFixture.Body(modal, new Editing()), "<input type=\"checkbox\" hidden name=\"(f[0-9]+)\"").Groups[1].Value;
        var engine = new List<string>();
        var planned = new List<string>();
        foreach (var open in (bool[])[true, false])
        {
            foreach (var form in (ImmutableDictionary<string, string>[])[Names.On(shell, new ShellModel(open), ("f0", "on")), Names.On(shell, new ShellModel(open), ("_chg", "0"))])
            {
                var (posted, applied) = (new ShellModel(open), new ShellModel(open));
                var outcome = await fixture.PostAsync(ShellBody, posted, [.. form.Select(static field => (field.Key, field.Value))]);
                var status = await PlanForms.ApplyAsync(shell.Plan, [applied], form, new Plans.AdapterSlotResolver());
                engine.Add($"{outcome.Status} {posted.Open}");
                planned.Add($"{status} {applied.Open}");
            }

            foreach (var form in (ImmutableDictionary<string, string>[])[ImmutableDictionary<string, string>.Empty.Add("_m0", "True").Add(shown, "on"), ImmutableDictionary<string, string>.Empty.Add("_m0", "False")])
            {
                var (posted, applied) = (new Editing { Open = open }, new Editing { Open = open });
                var outcome = await fixture.PostAsync(ModalBody, posted, [.. form.Select(static field => (field.Key, field.Value))]);
                var status = await PlanForms.ApplyAsync(modal.Plan, [applied], form, new Plans.AdapterSlotResolver());
                engine.Add($"{outcome.Status} {posted.Open}");
                planned.Add($"{status} {applied.Open}");
            }
        }

        Assert.Equal(engine, planned);
        Assert.Matches("<dialog[^>]* open ", EngineFixture.Body(modal, new Editing()));
        Assert.DoesNotMatch("data-aioros-on", EngineFixture.Body(shell, new ShellModel(true)));
    }

    private async Task<(List<string> Engine, List<string> Planned)> PostBothAsync(CompiledPage page, string body, (string Key, string Value)[][] posts)
    {
        var engine = new List<string>();
        var planned = new List<string>();
        foreach (var seat in (Func<GameSeat>[])[() => GameSeat.Fresh, () => GameSeat.Taken, () => GameSeat.Counted])
        {
            var html = EngineFixture.Body(page, seat());
            foreach (var post in posts)
            {
                var form = Names.Form(html, post);
                var (posted, applied) = (seat(), seat());
                var outcome = await fixture.PostAsync(body, posted, [.. form.Select(static field => (field.Key, field.Value))]);
                var status = await PlanForms.ApplyAsync(page.Plan, [applied], form, new Plans.AdapterSlotResolver());
                engine.Add($"{outcome.Status} {posted.State}");
                planned.Add($"{status} {applied.State}");
            }
        }

        return (engine, planned);
    }

    private static string Value(object? value) => value is null ? "null" : string.Create(CultureInfo.InvariantCulture, $"{value.GetType().Name}:{value}");
}
