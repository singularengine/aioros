using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>The posts and pages the 0.1.0-preview.19 release's off-plan crawl found answered by the engine where 0.1.0-preview.18's plans answered them.</summary>
public sealed class PlanCoverageTests(EngineFixture fixture)
{
    private const string Cents = """<NumericUpDown FormatString="+0;-0;0" Minimum="-50" Maximum="50" Increment="1" Value="{Binding Quantity}" {0} />""";

    [Fact]
    [Trait("AC", "TEXT-250")]
    public async Task ThePlanBindsANumberBoxsTypedTextAsAvaloniaParsesItAsync()
    {
        const string Kept = """<NumericUpDown Value="{Binding Quantity}" Minimum="0" Maximum="10000" FormatString="N0" />""";
        const string Clipped = """<NumericUpDown Value="{Binding Quantity}" Minimum="0" Maximum="10000" ClipValueToMinMax="True" FormatString="N0" />""";
        const string Weight = """<NumericUpDown Value="{Binding Quantity}" Minimum="0" Maximum="10000" FormatString="{}{0:N0} kg" />""";
        (string Body, string Posted, decimal? Value)[] cases =
        [
            (Kept, "1,234", 1234m), (Kept, "68", 68m), (Kept, "much", 68m), (Kept, string.Empty, null), (Kept, "20,000", 68m), (Clipped, "20,000", 10000m), (Weight, "70 kg", 70m),
        ];

        foreach (var (body, posted, value) in cases)
        {
            var (planned, refusal, engine) = await BothAsync(body, new Order { Quantity = 68m }, ("f0", posted));

            Assert.Equal((body, posted, (string?)null, value, value), (body, posted, refusal, planned.Quantity, engine.Quantity));
        }
    }

    [Fact]
    [Trait("AC", "TEXT-251")]
    public async Task ThePlanSpinsATypedNumberBoxsSpinnerAsAvaloniaDoesAsync()
    {
        var body = Cents.Replace("{0}", string.Empty, StringComparison.Ordinal);
        var locked = Cents.Replace("{0}", "IsReadOnly=\"True\"", StringComparison.Ordinal);
        (string Body, decimal? From, string Shown, string Spin, decimal? Value)[] cases =
        [
            (body, -18m, "-18", "increase", -17m), (body, -18m, "-18", "decrease", -19m), (body, 50m, "+50", "increase", 50m), (body, 50m, "+50", "decrease", 49m),
            (body, null, string.Empty, "increase", -50m), (body, null, string.Empty, "decrease", 50m), (locked, -18m, "-18", "increase", -18m), (locked, -18m, "-18", "decrease", -18m),
        ];

        foreach (var (page, from, shown, spin, value) in cases)
        {
            var (planned, refusal, engine) = await BothAsync(page, new Order { Quantity = from }, ("f0", shown), ("f1", spin));

            Assert.Equal((from, spin, (string?)null, value, value), (from, spin, refusal, planned.Quantity, engine.Quantity));
        }
    }

    [Fact]
    [Trait("AC", "MEDIA-297")]
    public async Task AnImagesBoundAddressIsASlotWhereverItStandsAsync()
    {
        const string Body = """
            <StackPanel>
              <Image loader:ImageLoader.Source="{Binding Featured.Url}" AutomationProperties.Name="{Binding Featured.Title}" Width="40" Height="40" />
              <ItemsControl ItemsSource="{Binding Items}">
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="m:Poster">
                    <Image loader:ImageLoader.Source="{Binding Url}" AutomationProperties.Name="{Binding Title}" Height="100" Stretch="UniformToFill" />
                  </DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
            </StackPanel>
            """;
        var other = new Billboard(new Poster("/art/2.png?a=1&b=\"x\"<", "Two"), new Poster("/art/3.png", "Three"), new Poster("/art/4.png", "Four"));

        var page = await fixture.PlansLikeAvaloniaAsync(Body, new Billboard(new Poster("/art/1.png", "One")), other);
        var html = EngineFixture.Body(page, other);

        Assert.Contains("<img src=\"/art/2.png?a=1&amp;b=&quot;x&quot;&lt;\" alt=\"Two\"", html, StringComparison.Ordinal);
        Assert.Contains("<img src=\"/art/3.png\" alt=\"Three\"", html, StringComparison.Ordinal);
        Assert.Contains("<img src=\"/art/4.png\" alt=\"Four\"", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ITEMS-405")]
    public async Task ADataGridsUnboundSelectionIsThePagesOwnStateAsync()
    {
        const string Body = """
            <StackPanel>
              <CheckBox IsChecked="{Binding Metric}" Content="Metric" />
              <DataGrid ItemsSource="{Binding Rows}" IsReadOnly="True" SelectedIndex="1" RowDetailsVisibilityMode="VisibleWhenSelected" HeadersVisibility="Column" Height="260">
                <DataGrid.Columns>
                  <DataGridTextColumn Header="Name" Binding="{Binding Name}" Width="160" x:DataType="m:AtlasRow" />
                  <DataGridTextColumn Header="Region" Binding="{Binding Region}" Width="160" x:DataType="m:AtlasRow" />
                </DataGrid.Columns>
                <DataGrid.RowDetailsTemplate>
                  <DataTemplate x:DataType="m:AtlasRow"><TextBlock Text="{Binding Area, StringFormat='Area: {0}'}" /></DataTemplate>
                </DataGrid.RowDetailsTemplate>
              </DataGrid>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body, new Atlas());
        var resolver = new Plans.AdapterSlotResolver();
        var kept = new Atlas();
        var keptForm = Names.On(page, kept, ("f0", "true"), ("f1", "1"));
        var keptRefusal = PlanForms.Refusal(page.Plan, [kept], keptForm, resolver);
        var keptStatus = await PlanForms.ApplyAsync(page.Plan, [kept], keptForm, resolver);
        var picked = new Atlas();
        var pickedForm = Names.On(page, picked, ("f1", "3"));
        var pickedRefusal = PlanForms.Refusal(page.Plan, [picked], pickedForm, resolver);
        string answer;
        using (LocalValues.Use())
        {
            Assert.NotNull(await PlanForms.ApplyAsync(page.Plan, [picked], pickedForm, resolver));
            answer = ControlHarness.OrdinalBody(page, picked);
        }

        var engine = await fixture.PostInOrderAsync(Body, new Atlas(), ("f1", "3"));
        var engineAnswer = ControlHarness.OrdinalBody(engine.Page!, new Atlas());

        Assert.True(page.Reusable, page.Failure);
        Assert.Equal(((string?)null, (string?)null, true), (keptRefusal, pickedRefusal, kept.Metric));
        Assert.NotNull(keptStatus);
        foreach (var written in new[] { answer, engineAnswer })
        {
            Assert.Matches("name=\"f1\" value=\"3\" checked", written);
            Assert.DoesNotMatch("name=\"f1\" value=\"1\" checked", written);
        }
    }

    [Fact]
    [Trait("AC", "RANGES-193")]
    public async Task AnUnboundCalendarsMonthAndDayAreThePagesOwnStateAsync()
    {
        const string Body = """<Calendar DisplayDate="2026-03-14" SelectedDate="2026-03-14" HorizontalAlignment="Left" />""";
        const string Refused = "fields whose posted state it does not write: f0";
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, new Order());
        var resolver = new Plans.AdapterSlotResolver();
        var html = EngineFixture.Body(planned, new Order());
        var twentieth = Regex.Match(html, "<td><button type=\"submit\" name=\"_btn\" value=\"([0-9]+)\\|\" tabindex=\"-1\">20</button></td>").Groups[1].Value;
        var buttons = Regex.Matches(html, "<button type=\"submit\" name=\"_btn\" value=\"([0-9]+)\\|\"").Select(static match => match.Groups[1].Value).ToList();
        var fields = PlanForms.Fields(planned.Plan, [new Order()]).Fields.Where(static field => !field.Button).ToList();

        async Task<(PostStatus? Status, string Planned, string Engine)> PressAsync(string state, string button)
        {
            var form = Names.On(planned, new Order(), ("f0", state), ("_btn", button + "|"));
            string answer;
            PostStatus? status;
            using (LocalValues.Use())
            {
                status = await PlanForms.ApplyAsync(planned.Plan, [new Order()], form, resolver);
                answer = EngineFixture.Body(planned, new Order());
            }

            var engine = await fixture.PostInOrderAsync(Body, new Order(), ("f0", state), ("_btn", button + "|"));
            return (status, answer, EngineFixture.Body(engine.Page!, new Order()));
        }

        var picked = await PressAsync("2026-03-14|Month|||2026-03-14", twentieth);
        var next = await PressAsync("2026-04-01|Month|||2026-03-20", buttons[2]);
        var year = Names.On(planned, new Order(), ("f0", "2026-03-14|Year|||2026-03-14"), ("_btn", twentieth + "|"));
        var held = Names.On(planned, new Order(), ("f0", "2026-03-14|Month||c|2026-03-14"), ("_btn", twentieth + "|"));
        var header = Names.On(planned, new Order(), ("f0", "2026-03-14|Month|||2026-03-14"), ("_btn", buttons[0] + "|"));

        Assert.Equal(["calendar-local"], fields.Select(static field => field.Field?.Kind));
        Assert.Equal((PostStatus.Rendered, PostStatus.Rendered), (picked.Status, next.Status));
        Assert.Equal(picked.Engine, picked.Planned);
        Assert.Matches("<td class=\"s\" aria-selected=\"true\"><button[^>]*>20</button></td>", picked.Planned);
        Assert.Equal(next.Engine, next.Planned);
        Assert.Contains("value=\"2026-05-01|Month|||2026-03-20\"", next.Planned, StringComparison.Ordinal);
        Assert.Equal((Refused, Refused), (Names.Rename(html, PlanForms.Refusal(planned.Plan, [new Order()], year, resolver)), Names.Rename(html, PlanForms.Refusal(planned.Plan, [new Order()], held, resolver))));
        Assert.Null(await PlanForms.ApplyAsync(planned.Plan, [new Order()], header, resolver));
    }

    [Fact]
    [Trait("AC", "ENGINE-1004")]
    public async Task APostFromAFlyoutThePlanKnowsIsAnsweredWithTheFlyoutOpenAsync()
    {
        const string Body = """
            <StackPanel>
              <Button Content="Sort">
                <Button.Flyout>
                  <Flyout>
                    <StackPanel>
                      <ComboBox ItemsSource="{Binding Options}" SelectedItem="{Binding Sort}" />
                      <Button Content="Apply" Command="{Binding ApplyCommand}" />
                      <Button Content="Step" />
                    </StackPanel>
                  </Flyout>
                </Button.Flyout>
              </Button>
              <Button Content="Outside" Command="{Binding ApplyCommand}" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body, new SortChoice());
        var html = ControlHarness.OrdinalBody(page, new SortChoice());
        var resolver = new Plans.AdapterSlotResolver();
        string Id(string text) => Regex.Match(html, "value=\"([0-9]+)\\|\"[^>]*>(<[^>]+>)*" + text).Groups[1].Value + "|";

        async Task<(PostStatus? Status, SortChoice Planned, string Answer, SortChoice Engine, string Engined)> PostAsync(params (string Key, string Value)[] fields)
        {
            var planned = new SortChoice();
            var form = Names.On(page, planned, fields);
            PostStatus? status;
            string answer;
            using (LocalValues.Use())
            {
                status = await PlanForms.ApplyAsync(page.Plan, [planned], form, resolver);
                answer = ControlHarness.OrdinalBody(page, planned);
            }

            var engine = new SortChoice();
            var outcome = await fixture.PostInOrderAsync(Body, engine, fields);
            return (status, planned, answer, engine, ControlHarness.OrdinalBody(outcome.Page!, engine));
        }

        var answers = new[]
        {
            await PostAsync(("f0", "1"), ("_chg", "0")), await PostAsync(("f0", "0"), ("_btn", Id("Step"))), await PostAsync(("f0", "0"), ("_btn", Id("Apply"))), await PostAsync(("f0", "0"), ("_btn", Id("Outside"))),
        };

        Assert.DoesNotContain("data-aioros-open", html, StringComparison.Ordinal);
        Assert.All(answers, static answer => Assert.Equal(PostStatus.Rendered, answer.Status));
        Assert.Equal([("Title", 0), ("Due Date", 0), ("Due Date", 1), ("Due Date", 1)], answers.Select(static answer => (answer.Planned.Sort, answer.Planned.Applied)));
        Assert.Equal(answers.Select(static answer => (answer.Engine.Sort, answer.Engine.Applied)), answers.Select(static answer => (answer.Planned.Sort, answer.Planned.Applied)));
        Assert.Equal([true, true, true, false], answers.Select(static answer => answer.Answer.Contains(" data-aioros-open", StringComparison.Ordinal)));
        Assert.Equal(answers.Select(static answer => answer.Engined.Contains(" data-aioros-open", StringComparison.Ordinal)), answers.Select(static answer => answer.Answer.Contains(" data-aioros-open", StringComparison.Ordinal)));
        Assert.Equal(Regex.Match(answers[1].Engined, "<div popover[^>]*>").Value, Regex.Match(answers[1].Answer, "<div popover[^>]*>").Value);
    }

    private async Task<(Order Planned, string? Refusal, Order Engine)> BothAsync(string body, Order model, params (string Key, string Value)[] fields)
    {
        var page = await fixture.CompileAsync(body, model);
        Assert.True(page.Reusable, page.Failure);
        var resolver = new Plans.AdapterSlotResolver();
        var planned = new Order { Quantity = model.Quantity };
        var form = Names.On(page, planned, fields);
        var refusal = PlanForms.Refusal(page.Plan, [planned], form, resolver);
        var status = await PlanForms.ApplyAsync(page.Plan, [planned], form, resolver);
        var engine = new Order { Quantity = model.Quantity };
        await fixture.PostInOrderAsync(body, engine, fields);
        return (planned, refusal ?? (status is null ? "declined" : null), engine);
    }

    [Fact]
    [Trait("AC", "ITEMS-406")]
    public async Task AListBoxWhoseListItsOwnerReplacedKeepsOnlyASelectionTheNewListHoldsAsync()
    {
        const string Body = """
            <StackPanel>
              <Button Content="Filter" Command="{Binding FilterCommand}" />
              <Button Content="Refresh" Command="{Binding RefreshCommand}" />
              <ListBox ItemsSource="{Binding Shown}" SelectedItem="{Binding Picked}" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body, new Nursery());
        var html = EngineFixture.Body(page, new Nursery());
        var buttons = Regex.Matches(html, "name=\"_btn\" value=\"([^\"]+)\"").Select(static press => press.Groups[1].Value).ToList();
        var shape = Regex.Match(html, "name=\"_shape\" value=\"([^\"]*)\"").Groups[1].Value;
        var presses = buttons.Select(button => System.Collections.Immutable.ImmutableDictionary<string, string>.Empty.Add("_btn", button).Add("_shape", shape)).ToList();
        var engine = new List<string?>();
        var planned = new List<string?>();
        foreach (var press in presses)
        {
            var engined = new Nursery();
            await fixture.PostAsync(Body, engined, [.. press.Select(static field => (field.Key, field.Value))]);
            engine.Add(engined.Picked);
            var model = new Nursery();
            Assert.Equal(PostStatus.Rendered, await PlanForms.ApplyAsync(page.Plan, [model], press, new Plans.AdapterSlotResolver()));
            planned.Add(model.Picked);
        }

        Assert.True(page.Reusable, page.Failure);
        Assert.Equal<string?>([null, "Sid"], engine);
        Assert.Equal<string?>([null, "Sid"], planned);
    }

}
