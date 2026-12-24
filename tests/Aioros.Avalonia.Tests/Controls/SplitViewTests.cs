using System.Collections.Immutable;
using System.Globalization;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class SplitViewTests(EngineFixture fixture)
{
    private static readonly string[] Modes = ["Inline", "CompactInline", "Overlay", "CompactOverlay"];

    [Fact]
    [Trait("AC", "NAVIGATION-111")]
    public async Task ASplitViewsPaneIsLaidOutAsAvaloniaLaysItOutInEachDisplayModeAsync()
    {
        var views = new List<string>();
        foreach (var placement in (string[])["Left", "Right"])
        {
            foreach (var mode in Modes)
            {
                foreach (var open in (bool[])[true, false])
                {
                    var n = views.Count.ToString(CultureInfo.InvariantCulture);
                    views.Add($"""
                        <SplitView DisplayMode="{mode}" IsPaneOpen="{open}" PanePlacement="{placement}" OpenPaneLength="200" CompactPaneLength="48" a:Web.CollapseBelow="400" Height="40">
                          <SplitView.Pane><TextBlock Text="P{n}" /></SplitView.Pane>
                          <TextBlock Text="M{n}" HorizontalAlignment="Left" />
                        </SplitView>
                        """);
                }
            }
        }

        var body = $"<StackPanel Width=\"600\" HorizontalAlignment=\"Left\">{string.Concat(views)}</StackPanel>";
        var page = await fixture.CompileAsync(body);

        var desktop = Places((await fixture.CaptureInAsync(body, new CaptureOptions("light", 800, 1200))).Texts);
        var web = Places(await BrowserLayout.TextsAsync(page, 800, 1200));

        Assert.Equal(desktop, web);
    }

    private static ImmutableSortedDictionary<string, long> Places(IEnumerable<LaidOutText> texts) =>
        texts.Where(static text => Regex.IsMatch(text.Text, "^[PM][0-9]+$")).ToImmutableSortedDictionary(static text => text.Text, static text => (long)Math.Round(text.X), StringComparer.Ordinal);

    private const string BoundBody = """
        <StackPanel>
          <SplitView DisplayMode="Overlay" IsPaneOpen="{Binding Hints, Mode=TwoWay}" OpenPaneLength="200" Height="60">
            <SplitView.Pane><TextBlock Text="Hints" /></SplitView.Pane>
            <TextBlock Text="Board" />
          </SplitView>
          <SplitView DisplayMode="CompactOverlay" IsPaneOpen="{Binding !Collapsed, Mode=TwoWay}" OpenPaneLength="200" Height="60">
            <SplitView.Pane><TextBlock Text="Moves" /></SplitView.Pane>
            <TextBlock Text="Clock" />
          </SplitView>
          <SplitView DisplayMode="Inline" IsPaneOpen="{Binding !!Badge, Mode=OneWay}" OpenPaneLength="200" Height="60">
            <SplitView.Pane><TextBlock Text="Badge" /></SplitView.Pane>
            <TextBlock Text="Seat" />
          </SplitView>
          <SplitView DisplayMode="Overlay" IsPaneOpen="{Binding Locked, Mode=OneWay}" OpenPaneLength="200" Height="60">
            <SplitView.Pane><TextBlock Text="Lock" /></SplitView.Pane>
            <TextBlock Text="Table" />
          </SplitView>
          <Button Content="Send" Command="{Binding PlayCommand}" CommandParameter="send" />
        </StackPanel>
        """;

    private static readonly (string Key, string Value)[][] Posts =
        [[("f0", "on"), ("f1", "on"), ("_btn", "0|send")], [("_btn", "0|send")], [("f1", "on"), ("_chg", "0")]];

    [Fact]
    [Trait("AC", "NAVIGATION-112")]
    public async Task ABoundSplitViewsPaneIsPlannedAndPostedAsAvaloniaDoesAsync()
    {
        var page = await fixture.PlansLikeAvaloniaAsync(BoundBody, GameSeat.Fresh, GameSeat.Taken, GameSeat.Counted);
        var engine = new List<string>();
        var planned = new List<string>();
        foreach (var seat in (Func<GameSeat>[])[() => GameSeat.Fresh, () => GameSeat.Taken, () => GameSeat.Counted])
        {
            var html = EngineFixture.Body(page, seat());
            foreach (var post in Posts)
            {
                var form = Names.Form(html, post);
                var (posted, applied) = (seat(), seat());
                var outcome = await fixture.PostAsync(BoundBody, posted, [.. form.Select(static field => (field.Key, field.Value))]);
                var status = await PlanForms.ApplyAsync(page.Plan, [applied], form, new Plans.AdapterSlotResolver());
                engine.Add($"{outcome.Status} {posted.State}");
                planned.Add($"{status} {applied.State}");
            }
        }

        Assert.Equal(2, Names.Fields(EngineFixture.Body(page, GameSeat.Taken)).Count);
        Assert.Equal(engine, planned);
        Assert.Equal(9, engine.Distinct().Count());
    }

    [Fact]
    [Trait("AC", "NAVIGATION-113")]
    public async Task AnOpenOverlayPaneClosesOnAClickOutsideItAsync()
    {
        var page = await fixture.CompileAsync("""
            <SplitView DisplayMode="Overlay" IsPaneOpen="True" OpenPaneLength="200" a:Web.CollapseBelow="400" Height="300">
              <SplitView.Pane><TextBlock Text="Pane" /></SplitView.Pane>
              <TextBlock Text="Main" HorizontalAlignment="Right" />
            </SplitView>
            """);

        var shown = await BrowserLayout.EvaluateAsync(page, 800, 400, "() => getComputedStyle(document.querySelector('aside')).display");
        var hit = await BrowserLayout.EvaluateAsync(page, 800, 400, "() => document.elementFromPoint(600, 100).tagName");
        var closed = await BrowserLayout.ClickAndEvaluateAsync(page, 800, 400, "label", "() => getComputedStyle(document.querySelector('aside')).display == 'none'", "() => getComputedStyle(document.querySelector('aside')).display");

        Assert.Equal(("flex", "LABEL", "none"), (shown, hit, closed));
    }
}
