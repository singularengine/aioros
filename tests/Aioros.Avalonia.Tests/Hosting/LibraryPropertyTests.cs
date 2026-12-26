using Aioros.Avalonia.Tests.Controls;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed class LibraryPropertyTests(EngineFixture fixture)
{
    private static string Themed(string body) => $"""
        <StackPanel>
          <StackPanel.Resources>
            <ResourceDictionary><ResourceDictionary.MergedDictionaries><ResourceInclude Source="avares://Aioros.Avalonia.Tests/Themes/CalloutTheme.axaml" /></ResourceDictionary.MergedDictionaries></ResourceDictionary>
          </StackPanel.Resources>
          {body}
        </StackPanel>
        """;

    private const string Items = """<ItemsControl ItemsSource="{Binding Items}"><ItemsControl.ItemTemplate><DataTemplate x:DataType="m:Bulletin"><StackPanel><m:Callout Title="{Binding Title}" Description="{Binding Description}" /><m:Portrait Content="{Binding Initials}" /></StackPanel></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>""";

    [Fact]
    [Trait("AC", "ENGINE-218")]
    public async Task ShownLibraryPropertiesAreSlotsAsync()
    {
        var body = Themed("""<m:Callout Title="{Binding Title}" Description="{Binding Description}" />""");

        var planned = await fixture.PlansLikeAvaloniaAsync(body, new Bulletin("First", "One"), new Bulletin("Second", "Two"), new Bulletin("Third"));

        Assert.Contains(">Fourth<", EngineFixture.Body(planned, new Bulletin("Fourth", "Four")), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-444")]
    public async Task ALibraryControlsBoundContentIsASlotAsync()
    {
        var body = Themed("""<m:Advisory Title="Reason" Content="{Binding Title}" /><m:Advisory Title="Reason" Content="{Binding Description}" /><m:Pill Content="{Binding Description}" />""");

        var planned = await fixture.PlansLikeAvaloniaAsync(body, new Bulletin("First", "One"), new Bulletin("Second"), new Bulletin("Third", "Three"));
        var nullAtCompile = await fixture.PlansLikeAvaloniaAsync(body, new Bulletin("First"), new Bulletin("Second", "Two"));

        Assert.Contains(">Fourth<", EngineFixture.Body(planned, new Bulletin("Fourth")), StringComparison.Ordinal);
        Assert.Equal(2, EngineFixture.Body(nullAtCompile, new Bulletin("Fifth", "Five")).Split(">Five<").Length - 1);
    }

    [Fact]
    [Trait("AC", "ENGINE-489")]
    public async Task ADialogHeadersBoundDescriptionKeepsItsLabelIdAsync()
    {
        var body = Themed("""<m:PromptHost Height="400" /><m:MarkedModal IsOpen="{Binding Open, Mode=OneWay}"><StackPanel><m:Heading Title="{Binding Title}" Description="{Binding Description}" /></StackPanel></m:MarkedModal>""");

        var planned = await fixture.PlansLikeAvaloniaAsync(body, new Bulletin("item.log", "GET /items/1/log", Open: true), new Bulletin("other.log", "GET /items/2/log", Open: true), new Bulletin("empty.log", Open: true));
        var nullAtCompile = await fixture.PlansLikeAvaloniaAsync(body, new Bulletin("empty.log", Open: true), new Bulletin("item.log", "GET /items/1/log", Open: true));

        Assert.Matches("aria-describedby=\"dlg1-description\".*<div id=\"dlg1-description\"[^>]*>GET /items/2/log</div>", EngineFixture.Body(planned, new Bulletin("other.log", "GET /items/2/log", Open: true)));
        Assert.DoesNotContain("dlg1-description", EngineFixture.Body(nullAtCompile, new Bulletin("empty.log", Open: true)), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-511")]
    public async Task ADialogHeaderUnderADataContextOfItsOwnIsPlannedInItsScopeAsync()
    {
        var body = Themed("""<m:PromptHost Height="400" /><m:MarkedModal IsOpen="{Binding Open, Mode=OneWay}"><StackPanel DataContext="{Binding Author}" x:DataType="m:Byline"><m:Heading Title="{Binding Name}" Description="{Binding Initials}" /></StackPanel></m:MarkedModal>""");

        var planned = await fixture.PlansLikeAvaloniaAsync(body, new Bulletin("item.log", Open: true, Author: new Byline("Ada", "AL")), new Bulletin("other.log", Open: true, Author: new Byline("Grace", "GH")));
        var nullAtCompile = await fixture.CompileAsync(body, new Bulletin("empty.log", Open: true));

        Assert.True(nullAtCompile.Reusable, nullAtCompile.Failure);

        Assert.Contains(">Grace<", EngineFixture.Body(planned, new Bulletin("other.log", Open: true, Author: new Byline("Grace", "GH"))), StringComparison.Ordinal);
        Assert.Contains(">GH<", EngineFixture.Body(nullAtCompile, new Bulletin("other.log", Open: true, Author: new Byline("Grace", "GH"))), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-219")]
    public async Task LibraryPropertiesInListItemsAreSlotsAsync()
    {
        var planned = await fixture.PlansLikeAvaloniaAsync(
            Themed(Items),
            new Bulletins([new Bulletin("First", "One", Initials: "FO")]),
            new Bulletins([new Bulletin("Second", Initials: "SE"), new Bulletin("Third", "Three", Initials: "TH")]));

        Assert.Contains(">TH<", EngineFixture.Body(planned, new Bulletins([new Bulletin("Third", "Three", Initials: "TH")])), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-437")]
    public async Task LibraryContentInAListEmptyAtCompileIsASlotAsync()
    {
        const string Body = """<ItemsControl ItemsSource="{Binding Items}"><ItemsControl.ItemTemplate><DataTemplate x:DataType="m:Bulletin"><StackPanel><m:Portrait Content="{Binding Initials}" /></StackPanel></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>""";

        var planned = await fixture.PlansLikeAvaloniaAsync(Themed(Body), new Bulletins([]), new Bulletins([new Bulletin("First", Initials: "FI")]));

        Assert.Contains(">FI<", EngineFixture.Body(planned, new Bulletins([new Bulletin("First", Initials: "FI")])), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-439")]
    public async Task LibraryContentBoundThroughANestedMemberInAListEmptyAtCompileIsASlotAsync()
    {
        const string Body = """<ItemsControl ItemsSource="{Binding Items}"><ItemsControl.ItemTemplate><DataTemplate x:DataType="m:Bulletin"><StackPanel><m:Portrait Content="{Binding Author.Initials}" /></StackPanel></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>""";
        var filled = new Bulletins([new Bulletin("First", Author: new Byline("Ada Lovelace", "AL"))]);

        var planned = await fixture.PlansLikeAvaloniaAsync(Themed(Body), new Bulletins([]), filled);

        Assert.Contains(">AL<", EngineFixture.Body(planned, filled), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-220")]
    public async Task LibraryDecoratorValuesAreLearnedAsync()
    {
        const string Body = """<m:Proportion Value="{Binding Shape}" Width="200"><Border Background="Red" /></m:Proportion>""";

        var planned = await fixture.PlansLikeAvaloniaAsync(Body, new Bulletin("A", Shape: 2));

        Assert.Throws<PlanMissException>(() => EngineFixture.Body(planned, new Bulletin("A", Shape: 4)));
    }

    [Fact]
    [Trait("AC", "ENGINE-435")]
    public async Task ALibraryValueInAFlyoutOfAListItemIsNotLearnedAsync()
    {
        const string Body = """
            <ItemsControl ItemsSource="{Binding Items}">
              <ItemsControl.ItemTemplate>
                <DataTemplate x:DataType="m:Bulletin">
                  <Button Content="{Binding Title}">
                    <Button.Flyout>
                      <Flyout><m:Proportion Value="{Binding Shape}" Width="200"><Border Background="Red" /></m:Proportion></Flyout>
                    </Button.Flyout>
                  </Button>
                </DataTemplate>
              </ItemsControl.ItemTemplate>
            </ItemsControl>
            """;

        var page = await fixture.CompileAsync(Body, new Bulletins([new Bulletin("A", Shape: 2), new Bulletin("B", Shape: 3)]));

        Assert.False(page.Reusable);
        Assert.Contains("Proportion.Value", page.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-436")]
    public async Task ALibraryValueInAListsTemplateIsLearnedFromItsItemsNotFromTheStandInAsync()
    {
        const string Body = """
            <ItemsControl ItemsSource="{Binding Items}">
              <ItemsControl.ItemTemplate>
                <DataTemplate x:DataType="m:Measured">
                  <m:Proportion Value="{Binding Ratio}" Width="200"><TextBlock Text="{Binding Name}" /></m:Proportion>
                </DataTemplate>
              </ItemsControl.ItemTemplate>
            </ItemsControl>
            """;

        var empty = await fixture.CompileAsync(Body, new Measures([]));
        var held = await fixture.CompileAsync(Body, new Measures([new Measured("ab")]));

        Assert.False(empty.Reusable);
        Assert.Contains("Proportion.Value", empty.Failure, StringComparison.Ordinal);
        Assert.True(held.Reusable, held.Failure);
        Assert.Contains(">cd<", EngineFixture.Body(held, new Measures([new Measured("cd")])), StringComparison.Ordinal);
        Assert.Throws<PlanMissException>(() => EngineFixture.Body(held, new Measures([new Measured("abc")])));
    }

    [Fact]
    [Trait("AC", "ENGINE-221")]
    public async Task BoundOpenFlagsOfFlyoutsArePlannedAsync()
    {
        const string Body = """<Button Content="Open" m:Pop.IsOpen="{Binding Open}"><Button.Flyout><Flyout><TextBlock Text="Inside" /></Flyout></Button.Flyout></Button>""";

        var planned = await fixture.PlansLikeAvaloniaAsync(Body, new Bulletin("A"), new Bulletin("A", Open: true));

        Assert.DoesNotContain("data-aioros-open", EngineFixture.Body(planned, new Bulletin("A")), StringComparison.Ordinal);
        Assert.Contains("data-aioros-open", EngineFixture.Body(planned, new Bulletin("A", Open: true)), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-285")]
    public async Task BoundFlagsOfLibraryButtonsArePlannedAsync()
    {
        var body = Themed("""<m:Tab Content="Inbox" IsActive="{Binding Open}" />""");

        var planned = await fixture.PlansLikeAvaloniaAsync(body, new Bulletin("A"), new Bulletin("A", Open: true));

        Assert.NotEqual(EngineFixture.Body(planned, new Bulletin("A")), EngineFixture.Body(planned, new Bulletin("A", Open: true)));
    }

    [Fact]
    [Trait("AC", "ENGINE-286")]
    public async Task FlyoutsOpenFromTheStartArePlannedAsync()
    {
        const string Body = """<Button Content="Open" m:Pop.IsOpen="{Binding Open}"><Button.Flyout><Flyout><StackPanel><TextBlock Text="Inside" /></StackPanel></Flyout></Button.Flyout></Button>""";

        var planned = await fixture.PlansLikeAvaloniaAsync(Body, new Bulletin("A", Open: true), new Bulletin("A"));

        Assert.Contains("data-aioros-open", EngineFixture.Body(planned, new Bulletin("A", Open: true)), StringComparison.Ordinal);
        Assert.DoesNotContain("data-aioros-open", EngineFixture.Body(planned, new Bulletin("A")), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-288")]
    public async Task ControlsHiddenInTheFirstItemArePlannedAsTheyShowAsync()
    {
        const string Body = """<ItemsControl ItemsSource="{Binding Items}"><ItemsControl.ItemTemplate><DataTemplate x:DataType="m:Bulletin"><Panel><TextBlock Text="{Binding Title}" IsVisible="{Binding Open}" /><ComboBox Width="152" PlaceholderText="Assign" IsVisible="{Binding !Open}"><x:String>Eddie</x:String><x:String>Jamik</x:String></ComboBox></Panel></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>""";

        var planned = await fixture.PlansLikeAvaloniaAsync(Body, new Bulletins([new Bulletin("A", Open: true), new Bulletin("C")]), new Bulletins([new Bulletin("C"), new Bulletin("D")]));

        Assert.Equal(2, EngineFixture.Body(planned, new Bulletins([new Bulletin("C"), new Bulletin("D")])).Split("<select", StringSplitOptions.None).Length - 1);
    }

    [Fact]
    [Trait("AC", "ENGINE-292")]
    public async Task PathsStrokedWithTheForegroundOfALearnedLibraryControlArePlannedAsync()
    {
        var body = Themed("""<m:Phase Content="Thinking" Status="{Binding Phase}"><m:Phase.Icon><Path Width="10" Height="10" StrokeThickness="2" Stroke="{Binding $parent[m:Phase].Foreground}" Data="M0,0 L10,10" /></m:Phase.Icon></m:Phase>""");

        var planned = await fixture.PlansLikeAvaloniaAsync(body, new Bulletin("A"), new Bulletin("A", Phase: PhaseStatus.Running));

        Assert.Contains("#0a0a0a", EngineFixture.Body(planned, new Bulletin("A")), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("#737373", EngineFixture.Body(planned, new Bulletin("A", Phase: PhaseStatus.Running)), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("AC", "ENGINE-293")]
    public async Task PathsStrokedWithTheForegroundOfAButtonEnabledByTheModelArePlannedAsync()
    {
        const string Body = """<Button IsEnabled="{Binding Idle}" Command="{Binding ReplayCommand}"><StackPanel Orientation="Horizontal" Spacing="4"><Path Width="10" Height="10" StrokeThickness="2" Stroke="{Binding $parent[Button].Foreground}" Data="M0,0 L10,10" /><TextBlock Text="Replay" /></StackPanel></Button>""";

        var planned = await fixture.PlansLikeAvaloniaAsync(Body, new Turn { Idle = true }, new Turn());

        Assert.NotEqual(EngineFixture.Body(planned, new Turn { Idle = true }), EngineFixture.Body(planned, new Turn()));
    }

    [Fact]
    [Trait("AC", "ENGINE-294")]
    public async Task PathsStrokedWithTheForegroundOfALineShownByTheModelArePlannedAsync()
    {
        var body = Themed("""<m:Phase IsVisible="{Binding Asked}" Content="Thinking" Status="{Binding Phase}"><m:Phase.Icon><Path Width="10" Height="10" StrokeThickness="2" Stroke="{Binding $parent[m:Phase].Foreground}" Data="M0,0 L10,10" /></m:Phase.Icon></m:Phase>""");

        var planned = await fixture.PlansLikeAvaloniaAsync(body, new Turn(), new Turn { Asked = true }, new Turn { Asked = true, Phase = PhaseStatus.Running });

        Assert.Contains("#737373", EngineFixture.Body(planned, new Turn { Asked = true, Phase = PhaseStatus.Running }), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("AC", "ENGINE-295")]
    public async Task PathsStrokedWithTheForegroundOfALineWithBoundTextArePlannedAsync()
    {
        var body = Themed("""<Expander><Expander.Header><m:Phase Content="{Binding Title}" Status="{Binding Phase}"><m:Phase.Icon><Path Width="10" Height="10" StrokeThickness="2" Stroke="{Binding $parent[m:Phase].Foreground}" Data="M0,0 L10,10" /></m:Phase.Icon></m:Phase></Expander.Header><TextBlock Text="Steps" /></Expander>""");

        var planned = await fixture.PlansLikeAvaloniaAsync(body, new Bulletin("Thinking"), new Bulletin("Thought", Phase: PhaseStatus.Running));

        Assert.Contains(">Thought<", EngineFixture.Body(planned, new Bulletin("Thought", Phase: PhaseStatus.Running)), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-438")]
    public async Task PathsStrokedWithTheForegroundOfALineInAListItemArePlannedAsync()
    {
        const string Icon = """<m:Phase.Icon><Path Width="10" Height="10" StrokeThickness="2" Stroke="{Binding $parent[m:Phase].Foreground}" Data="M0,0 L10,10" /></m:Phase.Icon>""";
        var body = Themed($"""<ItemsControl ItemsSource="{"{Binding Items}"}"><ItemsControl.ItemTemplate><DataTemplate x:DataType="m:Bulletin"><StackPanel><m:Phase IsVisible="{"{Binding Open}"}" Content="Static" Status="Running">{Icon}</m:Phase><m:Phase Content="{"{Binding Title}"}" Status="Running">{Icon}</m:Phase></StackPanel></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>""");
        var later = new Bulletins([new Bulletin("Second", Open: true), new Bulletin("Third")]);

        var planned = await fixture.PlansLikeAvaloniaAsync(body, new Bulletins([new Bulletin("First")]), later);

        Assert.Contains("#737373", EngineFixture.Body(planned, later), StringComparison.OrdinalIgnoreCase);
    }
}
