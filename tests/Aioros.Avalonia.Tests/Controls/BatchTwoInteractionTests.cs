using System.Globalization;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Runtime.Rendering;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>The interactions the lab's control batch 2 found lost on the web: Etude, Bakehouse, Apiary.</summary>
public sealed partial class BatchTwoInteractionTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "RANGES-176")]
    public async Task AFluentCalendarsDaysNavigationAndHeaderPostTheirClicksAsync()
    {
        const string Body = """<Calendar DisplayDate="2025-03-01" SelectionMode="SingleDate" SelectedDate="{Binding Day}" />""";
        static DateTime March(int day) => new(2025, 3, day, 0, 0, 0, DateTimeKind.Unspecified);
        var agenda = new Agenda { Day = March(18) };
        var html = Names.Ordinal(await fixture.HtmlAsync(Body, agenda));
        var buttons = Regex.Matches(html, "<button type=\"submit\" name=\"_btn\" value=\"([0-9]+)\\|\"");
        var eleventh = Regex.Match(html, "<td><button type=\"submit\" name=\"_btn\" value=\"([0-9]+)\\|\" tabindex=\"-1\">11</button></td>").Groups[1].Value;
        var next = buttons[2].Groups[1].Value;

        var picked = EngineFixture.Body((await fixture.PostInOrderAsync(Body, agenda, ("f0", "2025-03-01|Month|||2025-03-18"), ("_btn", eleventh + "|"))).Page!, agenda);
        var chosen = agenda.Day;
        var field = Regex.Match(Names.Ordinal(picked), "<input type=\"hidden\" name=\"f0\" value=\"([^\"]*)\">").Groups[1].Value;
        var april = EngineFixture.Body((await fixture.PostInOrderAsync(Body, agenda, ("f0", field), ("_btn", next + "|"))).Page!, agenda);

        Assert.Contains("<div data-aioros-calendar class=\"", html, StringComparison.Ordinal);
        Assert.Contains("<input type=\"hidden\" name=\"f0\" value=\"2025-03-01|Month|||2025-03-18\">", html, StringComparison.Ordinal);
        Assert.Equal(57, buttons.Count);
        Assert.Matches("<td class=\"s\" aria-selected=\"true\"><button type=\"submit\" name=\"_btn\" value=\"[0-9]+\\|\">18</button></td>", html);
        Assert.Single(Regex.Matches(html, "<table hidden>"));
        Assert.NotEmpty(eleventh);
        Assert.Equal(March(11), chosen);
        Assert.Matches("<td class=\"s\" aria-selected=\"true\"><button[^>]*>11</button></td>", picked);
        Assert.Contains(new DateTime(2025, 4, 1, 0, 0, 0, DateTimeKind.Unspecified).ToString("Y", CultureInfo.CurrentCulture), april, StringComparison.Ordinal);
        Assert.Equal(March(11), agenda.Day);
    }

    [Fact]
    [Trait("AC", "RANGES-177")]
    public async Task ADayClickOnACalendarWithABoundMonthAndDayIsAnsweredByThePlanAsync()
    {
        const string Body = """<Calendar SelectedDate="{Binding Day}" DisplayDate="{Binding Month}" SelectionMode="SingleDate" HorizontalAlignment="Left" />""";
        static DateTime Local(int month, int day) => new(2025, month, day, 0, 0, 0, DateTimeKind.Local);
        static LabPractice March() => new(Local(3, 1), Local(3, 18));
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, March());
        var resolver = new Plans.AdapterSlotResolver();
        static string Day(string html, string cell, string day) => Regex.Match(html, $"<td{cell}><button type=\"submit\" name=\"_btn\" value=\"([0-9]+)\\|\" tabindex=\"-1\">{day}</button></td>").Groups[1].Value;
        var html = ControlHarness.OrdinalBody(planned, March());
        var (eleventh, april) = (Day(html, string.Empty, "11"), Day(html, " class=\"o\"", "2"));
        var buttons = Regex.Matches(html, "<button type=\"submit\" name=\"_btn\" value=\"([0-9]+)\\|\"");
        const string Shown = "2025-03-01|Month|||2025-03-18";

        async Task<(LabPractice Planned, LabPractice Engine, PostStatus? Status, string Answer)> PressAsync(string state, string button)
        {
            var (mine, theirs) = (March(), March());
            var status = await PlanForms.ApplyAsync(planned.Plan, [mine], Names.On(planned, mine, ("f0", state), ("_btn", button + "|")), resolver);
            await fixture.PostInOrderAsync(Body, theirs, ("f0", state), ("_btn", button + "|"));
            return (mine, theirs, status, ControlHarness.OrdinalBody(planned, mine));
        }

        var picked = await PressAsync(Shown, eleventh);
        var next = await PressAsync(Shown, april);
        var year = March();
        var yearForm = Names.On(planned, year, ("f0", "2025-03-01|Year|||2025-03-18"), ("_btn", eleventh + "|"));
        var yearStatus = await PlanForms.ApplyAsync(planned.Plan, [year], yearForm, resolver);
        var held = March();
        var heldStatus = await PlanForms.ApplyAsync(planned.Plan, [held], Names.On(planned, held, ("f0", "2025-03-01|Month||c|2025-03-18"), ("_btn", eleventh + "|")), resolver);
        var header = March();
        var headerStatus = await PlanForms.ApplyAsync(planned.Plan, [header], Names.On(planned, header, ("f0", Shown), ("_btn", buttons[0].Groups[1].Value + "|")), resolver);

        Assert.Equal(PostStatus.Rendered, picked.Status);
        Assert.Equal((Local(3, 1), Local(3, 11)), (picked.Planned.Month, picked.Planned.Day));
        Assert.Equal((picked.Engine.Month, picked.Engine.Day), (picked.Planned.Month, picked.Planned.Day));
        Assert.Equal((picked.Engine.Month.Kind, picked.Engine.Day.GetValueOrDefault().Kind), (picked.Planned.Month.Kind, picked.Planned.Day.GetValueOrDefault().Kind));
        Assert.Matches("<td class=\"s\" aria-selected=\"true\"><button[^>]*>11</button></td>", picked.Answer);
        Assert.Equal(PostStatus.Rendered, next.Status);
        Assert.Equal((next.Engine.Month, next.Engine.Day), (next.Planned.Month, next.Planned.Day));
        Assert.Equal((next.Engine.Month.Kind, next.Engine.Day.GetValueOrDefault().Kind), (next.Planned.Month.Kind, next.Planned.Day.GetValueOrDefault().Kind));
        Assert.Equal((4, 2, 4), (next.Planned.Day!.Value.Month, next.Planned.Day.Value.Day, next.Planned.Month.Month));
        Assert.Matches("<td class=\"s\" aria-selected=\"true\"><button[^>]*>2</button></td>", next.Answer);
        Assert.Null(yearStatus);
        Assert.Equal("fields whose posted state it does not write: f0", Names.Rename(EngineFixture.Body(planned, year), PlanForms.Refusal(planned.Plan, [year], yearForm, resolver)));
        Assert.Equal((Local(3, 1), Local(3, 18)), (year.Month, year.Day));
        Assert.Null(heldStatus);
        Assert.Equal(Local(3, 18), held.Day);
        Assert.Null(headerStatus);
    }

    [Fact]
    [Trait("AC", "RANGES-178")]
    public async Task ThePreviousAndNextButtonsOfACalendarWithABoundMonthAndDayAreAnsweredByThePlanAsync()
    {
        const string Body = """<Calendar SelectedDate="{Binding Day}" DisplayDate="{Binding Month}" SelectionMode="SingleDate" HorizontalAlignment="Left" />""";
        static DateTime Local(int month, int day) => new(2025, month, day, 0, 0, 0, DateTimeKind.Local);
        static LabPractice January() => new(Local(1, 31), Local(1, 18));
        static LabPractice March() => new(Local(3, 1), Local(1, 18));
        var february = new DateTime(2025, 2, 1, 0, 0, 0, DateTimeKind.Unspecified);
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, January());
        var resolver = new Plans.AdapterSlotResolver();
        var buttons = Regex.Matches(ControlHarness.OrdinalBody(planned, January()), "<button type=\"submit\" name=\"_btn\" value=\"([0-9]+)\\|\"");
        var (previous, next) = (buttons[1].Groups[1].Value + "|", buttons[2].Groups[1].Value + "|");

        async Task<(LabPractice Planned, LabPractice Engine, PostStatus? Status, string Answer)> PressAsync(Func<LabPractice> model, string state, string button)
        {
            var (mine, theirs) = (model(), model());
            var status = await PlanForms.ApplyAsync(planned.Plan, [mine], Names.On(planned, mine, ("f0", state), ("_btn", button)), resolver);
            await fixture.PostInOrderAsync(Body, theirs, ("f0", state), ("_btn", button));
            return (mine, theirs, status, ControlHarness.OrdinalBody(planned, mine));
        }

        var forward = await PressAsync(January, "2025-01-31|Month|||2025-01-18", next);
        var back = await PressAsync(March, "2025-03-01|Month|||2025-01-18", previous);
        var stale = January();
        var staleForm = Names.On(planned, stale, ("f0", "2025-02-01|Month|||2025-01-18"), ("_btn", next));
        var staleStatus = await PlanForms.ApplyAsync(planned.Plan, [stale], staleForm, resolver);

        Assert.Equal(PostStatus.Rendered, forward.Status);
        Assert.Equal((february, Local(1, 18)), (forward.Planned.Month, forward.Planned.Day));
        Assert.Equal((forward.Engine.Month, forward.Engine.Day), (forward.Planned.Month, forward.Planned.Day));
        Assert.Equal(forward.Engine.Month.Kind, forward.Planned.Month.Kind);
        Assert.Contains(february.ToString("Y", CultureInfo.CurrentCulture.DateTimeFormat), forward.Answer, StringComparison.Ordinal);
        Assert.Equal(PostStatus.Rendered, back.Status);
        Assert.Equal((back.Engine.Month, back.Engine.Day), (back.Planned.Month, back.Planned.Day));
        Assert.Equal((february, DateTimeKind.Unspecified), (back.Planned.Month, back.Planned.Month.Kind));
        Assert.Equal(back.Engine.Month.Kind, back.Planned.Month.Kind);
        Assert.Null(staleStatus);
        Assert.Equal("fields whose posted state it does not write: f0", Names.Rename(EngineFixture.Body(planned, stale), PlanForms.Refusal(planned.Plan, [stale], staleForm, resolver)));
        Assert.Equal((Local(1, 31), Local(1, 18)), (stale.Month, stale.Day));
    }

    [Fact]
    [Trait("AC", "ENGINE-973")]
    public async Task ABrushAConverterKeepsIsLearnedForAnyValueThatGivesOneOfTheLearnedBrushesAsync()
    {
        const string Body = """
            <ItemsControl ItemsSource="{Binding Hives}" Width="200">
              <ItemsControl.ItemTemplate>
                <DataTemplate x:DataType="m:LabStoredHive">
                  <StackPanel Orientation="Horizontal" Spacing="6"><Ellipse Width="10" Height="10" Fill="{Binding Stores, Converter={x:Static m:LabStores.Brush}}" /><TextBlock Text="{Binding Name}" /></StackPanel>
                </DataTemplate>
              </ItemsControl.ItemTemplate>
            </ItemsControl>
            """;
        var resolver = new Plans.AdapterSlotResolver();
        static CompiledPage Saved(CompiledPage page, Plans.AdapterSlotResolver resolver) => PlansFile.Read(PlansFile.Write([new PlannedPage("/", "light", page)]).Json, resolver).Single().Page;
        var all = await fixture.CompileAsync(Body, new LabStoredYard(22, 45, 80));
        var two = await fixture.CompileAsync(Body, new LabStoredYard(22, 45));
        Assert.True(all.Reusable, all.Failure);
        var (saved, fewer) = (Saved(all, resolver), Saved(two, resolver));
        var (fed, low, green) = (new LabStoredYard(37, 45, 80), new LabStoredYard(22, 5, 80), new LabStoredYard(22, 90));

        var fedBody = await Task.Run(() => EngineFixture.Body(saved, fed), TestContext.Current.CancellationToken);
        var lowBody = await Task.Run(() => EngineFixture.Body(saved, low), TestContext.Current.CancellationToken);
        var missed = await Task.Run(() => Record.Exception(() => EngineFixture.Body(fewer, green)), TestContext.Current.CancellationToken);

        Assert.Equal(EngineFixture.Body(await fixture.CompileAsync(Body, fed), fed), fedBody);
        Assert.Equal(EngineFixture.Body(await fixture.CompileAsync(Body, low), low), lowBody);
        Assert.Contains("the value '90' of 'Stores', which the compiled page did not hold", Assert.IsType<PlanMissException>(missed).Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "BUTTONS-333")]
    public async Task AButtonHoldingInteractiveContentIsWrittenWithoutAButtonInAButtonAsync()
    {
        const string Body = """
            <StackPanel Width="320" Spacing="12" HorizontalAlignment="Left">
              <Button Command="{Binding PingCommand}" CommandParameter="card" HorizontalAlignment="Stretch">
                <StackPanel Spacing="8">
                  <TextBlock Text="Country loaf" />
                  <Grid ColumnDefinitions="Auto,*,Auto">
                    <RepeatButton Content="Fewer" Command="{Binding PingCommand}" CommandParameter="fewer" />
                    <TextBlock Grid.Column="1" Text="4" HorizontalAlignment="Center" />
                    <RepeatButton Grid.Column="2" Content="More" Command="{Binding PingCommand}" CommandParameter="more" />
                  </Grid>
                </StackPanel>
              </Button>
              <Button Content="Print" Command="{Binding PingCommand}" CommandParameter="print" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body, new Conversation());
        const string Script = """
            (() => {
              const at = e => { const r = e.getBoundingClientRect(); return document.elementFromPoint(r.x + r.width / 2, r.y + r.height / 2)?.closest('button')?.value ?? 'none'; };
              const text = [...document.querySelectorAll('span,div')].find(e => e.textContent === 'Country loaf' && e.children.length === 0);
              const more = [...document.querySelectorAll('button')].find(e => e.textContent === 'More');
              const card = text.closest('div:has(> button[aria-labelledby])');
              const label = document.getElementById(card.querySelector(':scope > button').getAttribute('aria-labelledby'));
              return [document.querySelectorAll('button button').length, card.contains(more), at(text), at(more), label.textContent.includes('Country loaf'), document.querySelectorAll('button').length].join(' ');
            })()
            """;

        var html = EngineFixture.Body(page, new Conversation());
        var shown = await BrowserLayout.EvaluateAsync(page, html, 400, 300, Script);

        Assert.Matches("^0 true [0-9.]+\\|card [0-9.]+\\|more true 4$", shown);
        Assert.Matches("<button type=\"submit\" name=\"_btn\" value=\"[0-9.]+\\|print\"[^>]*>Print</button>", html);
    }

    [Fact]
    [Trait("AC", "ITEMS-349")]
    public async Task ATreeIsWrittenAsAWaiAriaTreeAsync()
    {
        const string Body = """
            <StackPanel>
              <TreeView ItemsSource="{Binding Rooms}" SelectedItem="{Binding Selected}">
                <TreeView.Styles><Style Selector="TreeViewItem"><Setter Property="IsExpanded" Value="True" /></Style></TreeView.Styles>
                <TreeView.DataTemplates>
                  <TreeDataTemplate DataType="m:ChoreRoom" ItemsSource="{Binding Children}"><TextBlock Text="{Binding Title}" /></TreeDataTemplate>
                  <DataTemplate DataType="m:ChoreLeaf"><TextBlock Text="{Binding Title}" /></DataTemplate>
                </TreeView.DataTemplates>
              </TreeView>
              <TreeView>
                <TreeViewItem Header="Documents" IsExpanded="True"><TreeViewItem Header="Report" /></TreeViewItem>
              </TreeView>
            </StackPanel>
            """;
        var model = new ChoreRota();
        model.Selected = model.Rooms[0].Children[1];
        var page = await fixture.CompileAsync(Body, model);
        var planned = EngineFixture.Body(page, model);
        var shown = EngineFixture.Body(await fixture.CompileAsync(Body, model), model);
        static string Item(string html, string title)
        {
            var li = html.LastIndexOf("<li role=\"treeitem\"", html.IndexOf(">" + title + "<", StringComparison.Ordinal), StringComparison.Ordinal) + 19;
            return html[li..html.IndexOf('>', li)];
        }

        Assert.True(page.Reusable, page.Failure);
        Assert.Equal(2, Regex.Count(planned, "<ul class=\"tv[^\"]*\" role=\"tree\" data-aioros-tree"));
        Assert.Equal(3, Regex.Count(planned, "<ul class=\"tv\" role=\"group\">"));
        Assert.Equal(7, Regex.Count(planned, "<li role=\"treeitem\""));
        foreach (var html in new[] { planned, shown })
        {
            Assert.Equal(" aria-selected=\"true\"", Item(html, "Recycle"));
            Assert.Equal(" aria-selected=\"false\"", Item(html, "Wipe"));
            Assert.Equal(" aria-selected=\"false\"", Item(html, "Kitchen"));
            Assert.Equal(4, Regex.Count(html, "aria-selected=\"false\""));
        }

        Assert.Equal(string.Empty, Item(planned, "Report"));
    }
}
