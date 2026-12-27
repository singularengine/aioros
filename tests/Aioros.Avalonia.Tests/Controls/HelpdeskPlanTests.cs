using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Plans;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>An app's attached property and Avalonia's XAML behaviors the lab's Helpdesk found sending its page to the engine.</summary>
public sealed class HelpdeskPlanTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ENGINE-870")]
    public async Task AnAppsAttachedPropertyIsNamedByItsClassAsync()
    {
        var page = await fixture.CompileAsync("""<Border Width="20" Height="20" m:Sla.Note="{Binding Note}" />""", SlaDesk.First);

        Assert.False(page.Reusable);
        Assert.Contains("Sla.Note on a Border is bound", page.Failure, StringComparison.Ordinal);
        Assert.DoesNotContain("Control.Note", page.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-871")]
    public async Task AnAppsAttachedPropertyInAListIsLearnedByItsItemsValuesAsync()
    {
        const string Body = """
            <ItemsControl ItemsSource="{Binding Tickets}" Width="200">
              <ItemsControl.Styles>
                <Style Selector="Border.stripe"><Setter Property="Background" Value="#ddd" /></Style>
                <Style Selector="Border.stripe.overdue"><Setter Property="Background" Value="#c33" /></Style>
                <Style Selector="Border.stripe.soon"><Setter Property="Background" Value="#e90" /></Style>
                <Style Selector="Border.stripe.calm"><Setter Property="Background" Value="#3a6" /></Style>
              </ItemsControl.Styles>
              <ItemsControl.ItemTemplate>
                <DataTemplate x:DataType="m:SlaTicket">
                  <Border Classes="stripe" Height="12" m:Sla.Minutes="{Binding Minutes}" />
                </DataTemplate>
              </ItemsControl.ItemTemplate>
            </ItemsControl>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, new SlaDesk(false, new SlaTicket("A", -5), new SlaTicket("B", 10), new SlaTicket("C", 45)), new SlaDesk(false, new SlaTicket("D", 45), new SlaTicket("E", -5)));

        Assert.Throws<PlanMissException>(() => EngineFixture.Body(planned, SlaDesk.Unheld));
    }

    [Fact]
    [Trait("AC", "ENGINE-872")]
    public async Task DataTriggersAreWrittenForEachOfTheirConditionsAsync()
    {
        const string Body = """
            <DockPanel Width="600">
              <Border Name="Rail" DockPanel.Dock="Left" Width="60" Background="#223"><TextBlock Text="Rail" /></Border>
              <Border Name="List" DockPanel.Dock="Left" Width="80"><TextBlock Text="List" /></Border>
              <ItemsControl ItemsSource="{Binding Tickets}">
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="m:SlaTicket">
                    <Border Classes="sla" Padding="4" Background="#eee">
                      <i:Interaction.Behaviors>
                        <ia:DataTriggerBehavior Binding="{Binding Minutes}" ComparisonCondition="LessThan" Value="0">
                          <ia:ChangePropertyAction PropertyName="Background" Value="#fdd" />
                        </ia:DataTriggerBehavior>
                        <ia:DataTriggerBehavior Binding="{Binding IsResolved}" Value="True">
                          <ia:ChangePropertyAction PropertyName="Background" Value="#dfd" />
                        </ia:DataTriggerBehavior>
                      </i:Interaction.Behaviors>
                      <TextBlock Text="{Binding Id}" />
                    </Border>
                  </DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
              <i:Interaction.Behaviors>
                <ia:DataTriggerBehavior Binding="{Binding IsFocused}" Value="True">
                  <ia:ChangePropertyAction TargetObject="{Binding #Rail}" PropertyName="IsVisible" Value="False" />
                  <ia:ChangePropertyAction TargetObject="{Binding #List}" PropertyName="IsVisible" Value="False" />
                </ia:DataTriggerBehavior>
                <ia:DataTriggerBehavior Binding="{Binding IsFocused}" Value="False">
                  <ia:ChangePropertyAction TargetObject="{Binding #Rail}" PropertyName="IsVisible" Value="True" />
                  <ia:ChangePropertyAction TargetObject="{Binding #List}" PropertyName="IsVisible" Value="True" />
                </ia:DataTriggerBehavior>
              </i:Interaction.Behaviors>
            </DockPanel>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, SlaDesk.First, SlaDesk.Other, SlaDesk.First);
        var focused = EngineFixture.Body(planned, SlaDesk.Other);

        Assert.DoesNotContain(">Rail<", focused, StringComparison.Ordinal);
        Assert.DoesNotContain(">List<", focused, StringComparison.Ordinal);
        Assert.Throws<PlanMissException>(() => EngineFixture.Body(planned, SlaDesk.Unheld));
    }

    [Fact]
    [Trait("AC", "ENGINE-873")]
    public async Task ADataTriggerThePlanCannotReplayKeepsThePageOnTheEngineAsync()
    {
        var outside = await fixture.CompileAsync("""
            <StackPanel>
              <Border Name="Side" Height="10" Background="#ccc" />
              <Border Height="10">
                <i:Interaction.Behaviors>
                  <ia:DataTriggerBehavior Binding="{Binding IsFocused}" Value="True">
                    <ia:ChangePropertyAction TargetObject="{Binding #Side}" PropertyName="IsVisible" Value="False" />
                  </ia:DataTriggerBehavior>
                </i:Interaction.Behaviors>
              </Border>
            </StackPanel>
            """, SlaDesk.First);
        var command = await fixture.CompileAsync("""
            <Border Height="10">
              <i:Interaction.Behaviors>
                <ia:DataTriggerBehavior Binding="{Binding IsFocused}" Value="True">
                  <ia:InvokeCommandAction Command="{Binding SendCommand}" />
                </ia:DataTriggerBehavior>
              </i:Interaction.Behaviors>
            </Border>
            """, SlaDesk.First);

        Assert.False(outside.Reusable);
        Assert.Contains("changes Side, outside the Border that holds it", outside.Failure, StringComparison.Ordinal);
        Assert.False(command.Reusable);
        Assert.Contains("InvokeCommandAction", command.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-874")]
    public async Task ACommandAnAppsBehaviorHoldsIsFollowedWhenItChangesNothingShownAsync()
    {
        await fixture.PlansLikeAvaloniaAsync("""
            <TextBox Text="{Binding Reply}" AcceptsReturn="True">
              <i:Interaction.Behaviors><m:SendOnCtrlEnter Command="{Binding SendCommand}" /></i:Interaction.Behaviors>
            </TextBox>
            """, SlaDesk.First, SlaDesk.Other);
        var enabling = await fixture.CompileAsync("""
            <TextBox Text="{Binding Reply}">
              <i:Interaction.Behaviors><m:EnableFromCommand Command="{Binding ClosedCommand}" /></i:Interaction.Behaviors>
            </TextBox>
            """, SlaDesk.First);

        Assert.False(enabling.Reusable);
        Assert.Contains("EnableFromCommand.Command is bound, and the plan does not follow it", enabling.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ITEMS-345")]
    public async Task AListWhoseItemsAPlannedPostReplacesClearsItsSelectionAsync()
    {
        const string Body = """
            <StackPanel Width="300">
              <ListBox ItemsSource="{Binding Queues}" SelectedItem="{Binding SelectedQueue}" />
              <ListBox ItemsSource="{Binding Tickets}" SelectedItem="{Binding Selected}">
                <ListBox.ItemTemplate><DataTemplate x:DataType="m:QueueRow"><TextBlock Text="{Binding Id}" /></DataTemplate></ListBox.ItemTemplate>
              </ListBox>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body, new QueueBoard());
        var html = EngineFixture.Body(page, new QueueBoard());
        var queues = Regex.Match(html, "name=\"(?<name>f[0-9]+)\"").Groups["name"].Value;
        var form = ImmutableDictionary<string, string>.Empty.Add(queues, "1").Add("_chg", queues[1..]);
        var (planned, kept) = (new QueueBoard(), new QueueBoard());
        var applied = await PlanForms.ApplyAsync(page.Plan, [planned], form, new AdapterSlotResolver());
        await PlanForms.ApplyAsync(page.Plan, [kept], ImmutableDictionary<string, string>.Empty.Add(queues, "0").Add("_chg", queues[1..]), new AdapterSlotResolver());
        var engine = new QueueBoard();
        await fixture.PostAsync(Body, engine, (queues, "1"), ("_chg", queues[1..]));

        Assert.True(page.Reusable, page.Failure);
        Assert.Equal(PostStatus.Rendered, applied);
        Assert.Equal(("4", true), (engine.Selected?.Id, engine.Tickets.Contains(engine.Selected!)));
        Assert.Equal(("4", true), (planned.Selected?.Id, planned.Tickets.Contains(planned.Selected!)));
        Assert.Equal("3", kept.Selected?.Id);
    }

    [Fact]
    [Trait("AC", "ITEMS-350")]
    public async Task AGridWhoseViewAPlannedPostRefreshesSelectsItsCurrentRowAsync()
    {
        const string Body = """
            <DockPanel>
              <ListBox DockPanel.Dock="Top" ItemsSource="{Binding Styles}" SelectedItem="{Binding StyleFilter}" />
              <TextBlock DockPanel.Dock="Top" IsVisible="{Binding HasSelection}" Text="{Binding Selected.Name}" />
              <DataGrid ItemsSource="{Binding Wines}" SelectedItem="{Binding Selected}">
                <DataGrid.Columns><DataGridTextColumn x:DataType="m:CellarWine" Header="Wine" Binding="{Binding Name}" /></DataGrid.Columns>
              </DataGrid>
            </DockPanel>
            """;
        var page = await fixture.CompileAsync(Body, new CellarRack());
        var styles = Regex.Match(EngineFixture.Body(page, new CellarRack()), "name=\"(?<name>f[0-9]+)\"").Groups["name"].Value;
        var form = ImmutableDictionary<string, string>.Empty.Add(styles, "2").Add("_chg", styles[1..]);
        var (planned, kept, followed) = (new CellarRack("Margaux"), new CellarRack("Vermentino"), new CellarRack("Margaux") { Reselects = false });
        var applied = await PlanForms.ApplyAsync(page.Plan, [planned], form, new AdapterSlotResolver());
        await PlanForms.ApplyAsync(page.Plan, [kept], form, new AdapterSlotResolver());
        await PlanForms.ApplyAsync(page.Plan, [followed], form, new AdapterSlotResolver());
        var engine = new CellarRack("Margaux");
        var answer = await fixture.PostAsync(Body, engine, (styles, "2"), ("_chg", styles[1..]));
        var unaided = new CellarRack("Margaux") { Reselects = false };
        await fixture.PostAsync(Body, unaided, (styles, "2"), ("_chg", styles[1..]));

        Assert.True(page.Reusable, page.Failure);
        Assert.Equal(PostStatus.Rendered, applied);
        Assert.Equal(("Pierres", "Pierres", "Vermentino"), (engine.Selected?.Name, planned.Selected?.Name, kept.Selected?.Name));
        Assert.Equal(("Pierres", "Pierres"), (unaided.Selected?.Name, followed.Selected?.Name));
        Assert.Equal(EngineFixture.Body(answer.Page!, engine), EngineFixture.Body(page, planned));
    }
}
