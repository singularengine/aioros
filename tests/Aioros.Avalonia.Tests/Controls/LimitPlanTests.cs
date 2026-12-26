using System.Collections.Immutable;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>Bindings the lab's Docket, Nimbus, Conductor, Relay, Kinship and Waypoint found sending their pages to the engine.</summary>
public sealed class LimitPlanTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "TEXT-200")]
    public async Task InlinesAConverterBuildsFollowTheModelAsync()
    {
        const string Body = """
            <StackPanel Width="360">
              <StackPanel.Styles>
                <Style Selector="SelectableTextBlock.body Span.added"><Setter Property="Background" Value="#d8f0dc" /><Setter Property="Foreground" Value="#1e5c2b" /></Style>
                <Style Selector="SelectableTextBlock.body Span.removed"><Setter Property="Background" Value="#f6dcdc" /></Style>
              </StackPanel.Styles>
              <SelectableTextBlock Classes="body" TextWrapping="Wrap" Inlines="{Binding Pieces, Converter={x:Static m:Diffs.Inlines}}" />
            </StackPanel>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, Clause.First, Clause.Other);
        var other = EngineFixture.Body(planned, Clause.Other);

        Assert.Contains("Rent &lt;due&gt; ", other, StringComparison.Ordinal);
        Assert.Contains(">in advance</span>", other, StringComparison.Ordinal);
        Assert.Throws<PlanMissException>(() => EngineFixture.Body(planned, Clause.Moved));
    }

    [Fact]
    [Trait("AC", "ITEMS-330")]
    public async Task AppControlsInABoundListFollowTheirItemsAsync()
    {
        const string Body = """
            <ItemsControl ItemsSource="{Binding Berths}" Width="300">
              <ItemsControl.Styles>
                <Style Selector="m|Berth">
                  <Setter Property="Width" Value="40" />
                  <Setter Property="Height" Value="40" />
                  <Setter Property="Background" Value="#eaf1f4" />
                  <Setter Property="Template">
                    <ControlTemplate>
                      <Border Background="{TemplateBinding Background}" CornerRadius="6">
                        <TextBlock Name="Mark" Text="{TemplateBinding Letter}" HorizontalAlignment="Center" VerticalAlignment="Center" />
                      </Border>
                    </ControlTemplate>
                  </Setter>
                </Style>
                <Style Selector="m|Berth:taken"><Setter Property="Background" Value="#dad5cc" /></Style>
                <Style Selector="m|Berth:taken /template/ TextBlock#Mark"><Setter Property="Text" Value="x" /></Style>
                <Style Selector="m|Berth[Tone=Alert]"><Setter Property="BorderBrush" Value="#c33" /></Style>
              </ItemsControl.Styles>
              <ItemsControl.ItemsPanel><ItemsPanelTemplate><WrapPanel /></ItemsPanelTemplate></ItemsControl.ItemsPanel>
              <ItemsControl.ItemTemplate>
                <DataTemplate x:DataType="m:BerthChoice">
                  <m:Berth Letter="{Binding Letter}" IsTaken="{Binding IsTaken}" Tone="{Binding Tone}" ToolTip.Tip="{Binding Note}" />
                </DataTemplate>
              </ItemsControl.ItemTemplate>
            </ItemsControl>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, Cabin.First, Cabin.Other);
        var other = EngineFixture.Body(planned, Cabin.Other);

        Assert.Contains(">E<", other, StringComparison.Ordinal);
        Assert.Contains(">x<", other, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ITEMS-331")]
    public async Task AppButtonsInABoundListFollowTheirBrushesAndGeometriesAsync()
    {
        const string Body = """
            <ItemsControl ItemsSource="{Binding Stages}" Width="300">
              <ItemsControl.Styles>
                <Style Selector="m|StageCard">
                  <Setter Property="Template">
                    <ControlTemplate>
                      <Border Name="Card" Background="#222" Padding="8">
                        <DockPanel>
                          <ContentPresenter DockPanel.Dock="Bottom" Content="{TemplateBinding Content}" />
                          <Path Data="{TemplateBinding Icon}" Stroke="{TemplateBinding Accent}" StrokeThickness="2" Width="14" Height="14" Stretch="Uniform" />
                          <TextBlock Text="{TemplateBinding Title}" Foreground="White" />
                        </DockPanel>
                      </Border>
                    </ControlTemplate>
                  </Setter>
                </Style>
                <Style Selector="m|StageCard:current /template/ Border#Card"><Setter Property="BorderBrush" Value="#fff" /><Setter Property="BorderThickness" Value="2" /></Style>
                <Style Selector="m|StatusChip">
                  <Setter Property="Template"><ControlTemplate><Border Background="{TemplateBinding Background}"><TextBlock Text="{TemplateBinding Text}" /></Border></ControlTemplate></Setter>
                </Style>
                <Style Selector="m|StatusChip:done"><Setter Property="Background" Value="#14301f" /></Style>
                <Style Selector="m|StatusChip:running"><Setter Property="Background" Value="#16304a" /></Style>
              </ItemsControl.Styles>
              <ItemsControl.ItemTemplate>
                <DataTemplate x:DataType="m:StageItem">
                  <m:StageCard Title="{Binding Title}" Accent="{Binding Accent}" Icon="{Binding Icon}" IsCurrent="{Binding IsCurrent}">
                    <m:StatusChip Text="{Binding Status}" Tone="{Binding Status}" />
                  </m:StageCard>
                </DataTemplate>
              </ItemsControl.ItemTemplate>
            </ItemsControl>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, Pipeline.First, Pipeline.Other);

        Assert.Contains(">Package<", EngineFixture.Body(planned, Pipeline.Other), StringComparison.Ordinal);
        Assert.Throws<PlanMissException>(() => EngineFixture.Body(planned, new Pipeline(new StageItem("Deploy", "build", "failed", false))));
    }

    [Fact]
    [Trait("AC", "BUTTONS-320")]
    public async Task TogglesShowingTheirItemFollowTheItemsAsync()
    {
        const string Body = """
            <ItemsControl ItemsSource="{Binding Names}">
              <ItemsControl.ItemTemplate>
                <DataTemplate x:DataType="x:String">
                  <StackPanel Orientation="Horizontal" Spacing="8">
                    <RadioButton Content="{Binding}" />
                    <CheckBox Content="{Binding}" />
                    <ToggleSwitch Content="{Binding}" />
                  </StackPanel>
                </DataTemplate>
              </ItemsControl.ItemTemplate>
            </ItemsControl>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, Fares.First, Fares.Other);
        var other = EngineFixture.Body(planned, Fares.Other);

        Assert.Contains(">Saver<", other, StringComparison.Ordinal);
        Assert.DoesNotContain("Basic", other, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "NAVIGATION-140")]
    public async Task APopupOpenedByTheModelFollowsTheModelAsync()
    {
        const string Body = """
            <StackPanel Width="300">
              <Border Name="Pin" Width="40" Height="40" Background="#2a6" />
              <Popup IsOpen="{Binding IsOpen}" Placement="Top" PlacementTarget="{Binding #Pin}" IsLightDismissEnabled="False">
                <Border Background="White" Padding="8"><TextBlock Text="{Binding Note}" /></Border>
              </Popup>
            </StackPanel>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, PierTip.Shut, PierTip.Shown);

        Assert.Contains("data-aioros-open", EngineFixture.Body(planned, PierTip.Shown), StringComparison.Ordinal);
        Assert.DoesNotContain("data-aioros-open", EngineFixture.Body(planned, PierTip.Shut), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-820")]
    public async Task APageWhoseCodeWatchesItsModelThroughAClosureIsRenderedByTheEngineAsync()
    {
        var tracker = await fixture.Engine.DispatchAsync(static () => new Tracker(), TestContext.Current.CancellationToken);
        var page = await fixture.CompileAsync("""<StackPanel><m:TrackerView Width="20" Height="20" /></StackPanel>""", tracker);

        Assert.False(page.Reusable);
        Assert.StartsWith("TrackerView", page.Failure, StringComparison.Ordinal);
        Assert.Contains("handles the model's PropertyChanged in the app's code", page.Failure, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ITEMS-332")]
    public async Task AListSelectedByValueFollowsTheModelAsync()
    {
        const string Body = """
            <ListBox ItemsSource="{Binding Folders}" SelectedValueBinding="{Binding Id, x:DataType=m:MailFolder}" SelectedValue="{Binding Current}" Width="200">
              <ListBox.ItemTemplate>
                <DataTemplate x:DataType="m:MailFolder"><TextBlock Text="{Binding Name}" /></DataTemplate>
              </ListBox.ItemTemplate>
            </ListBox>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, Mailbox.Inbox, Mailbox.Sent);

        var picked = new Mailbox("inbox", new("inbox", "Inbox"), new("sent", "Sent"), new("drafts", "Drafts"));
        var field = PlanForms.Fields(planned.Plan, [picked]).Fields.Single(field => field.Field is { Kind: "choice-value" });
        var status = await PlanForms.ApplyAsync(planned.Plan, [picked], new Dictionary<string, string> { [PlanForms.FieldName(field.Id)] = "2" }.ToImmutableDictionary(), new Plans.AdapterSlotResolver());

        Assert.Matches("value=\"1\"[^>]* checked", EngineFixture.Body(planned, Mailbox.Sent));
        Assert.Equal(PostStatus.Rendered, status);
        Assert.Equal("drafts", picked.Current);
    }

    [Fact]
    [Trait("AC", "ITEMS-333")]
    public async Task AGroupedGridFollowsItsGroupsAsync()
    {
        const string Body = """
            <DataGrid ItemsSource="{Binding Messages}" SelectedItem="{Binding Selected}" AutoGenerateColumns="False" IsReadOnly="True" HeadersVisibility="Column" Height="400" Width="500">
              <DataGrid.Columns>
                <DataGridTextColumn Header="Subject" Binding="{Binding Subject}" Width="*" />
              </DataGrid.Columns>
            </DataGrid>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, MailGrid.First(), MailGrid.Other());
        var other = EngineFixture.Body(planned, MailGrid.Other());

        Assert.Equal(2, System.Text.RegularExpressions.Regex.Count(other, "data-aioros-group"));
        Assert.Contains("aria-label=\"Monday\"", other, StringComparison.Ordinal);
        Assert.Contains("Invoice &lt;42&gt;", EngineFixture.Body(planned, MailGrid.First()), StringComparison.Ordinal);
        var searched = EngineFixture.Body(planned, MailGrid.Searched("Offsite"));
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(searched, "data-aioros-group"));
        Assert.Contains("aria-label=\"Monday\"", searched, StringComparison.Ordinal);
        var picked = MailGrid.Searched("Offsite");
        var field = PlanForms.Fields(planned.Plan, [picked]).Fields.Single(field => field.Field is { Kind: "choice-item" });
        var form = new Dictionary<string, string> { [PlanForms.FieldName(field.Id)] = "0" }.ToImmutableDictionary();
        Assert.Null(PlanForms.Refusal(planned.Plan, [picked], form, new Plans.AdapterSlotResolver()));
        Assert.Equal(PostStatus.Rendered, await PlanForms.ApplyAsync(planned.Plan, [picked], form, new Plans.AdapterSlotResolver()));
        Assert.Equal("Offsite", picked.Selected?.Subject);
    }

    [Fact]
    [Trait("AC", "ITEMS-334")]
    public async Task ATreeSelectedByTheModelFollowsTheModelAsync()
    {
        const string Body = """
            <TreeView ItemsSource="{Binding Roots}" SelectedItem="{Binding Selected, Mode=TwoWay}" Width="300">
              <TreeView.ItemTemplate>
                <TreeDataTemplate x:DataType="m:Relative" ItemsSource="{Binding Children}"><TextBlock Text="{Binding Name}" /></TreeDataTemplate>
              </TreeView.ItemTemplate>
            </TreeView>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, FamilyTree.First(), FamilyTree.Other());

        Assert.Matches("value=\"2\" checked>.*June", EngineFixture.Body(planned, FamilyTree.Other()));
    }

    [Fact]
    [Trait("AC", "ITEMS-336")]
    public async Task AnAppControlInEveryTabsListLearnsTheValuesOfEveryTabsItemsAsync()
    {
        const string Body = """
            <TabControl ItemsSource="{Binding Tabs}" SelectedItem="{Binding Shown}" Width="400">
              <TabControl.Styles>
                <Style Selector="m|StatusChip">
                  <Setter Property="Template"><ControlTemplate><Border Background="{TemplateBinding Background}"><TextBlock Text="{TemplateBinding Text}" /></Border></ControlTemplate></Setter>
                </Style>
                <Style Selector="m|StatusChip:done"><Setter Property="Background" Value="#14301f" /></Style>
                <Style Selector="m|StatusChip:queued"><Setter Property="Background" Value="#3a3a14" /></Style>
              </TabControl.Styles>
              <TabControl.ItemTemplate>
                <DataTemplate x:DataType="m:Pipeline"><TextBlock Text="{Binding Stages[0].Title}" /></DataTemplate>
              </TabControl.ItemTemplate>
              <TabControl.ContentTemplate>
                <DataTemplate x:DataType="m:Pipeline">
                  <ItemsControl ItemsSource="{Binding Stages}">
                    <ItemsControl.ItemTemplate>
                      <DataTemplate x:DataType="m:StageItem">
                        <m:StatusChip Text="{Binding Title}" Tone="{Binding Status}" />
                      </DataTemplate>
                    </ItemsControl.ItemTemplate>
                  </ItemsControl>
                </DataTemplate>
              </TabControl.ContentTemplate>
            </TabControl>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, PipelineTabs.First(), PipelineTabs.Other());

        Assert.Contains(">Audit<", EngineFixture.Body(planned, PipelineTabs.Other()), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ITEMS-337")]
    public async Task AGroupedGridWithTallDetailsWritesItsGroupsHeadersAfterAPostAsync()
    {
        const string Body = """
            <DockPanel Height="500" Width="600">
              <TextBox DockPanel.Dock="Top" Text="{Binding Search}" />
              <TextBox DockPanel.Dock="Top" Text="{Binding Day}" />
              <DataGrid ItemsSource="{Binding Messages}" SelectedItem="{Binding Selected}" RowDetailsVisibilityMode="VisibleWhenSelected" AutoGenerateColumns="False" IsReadOnly="True" HeadersVisibility="Column">
                <DataGrid.Columns>
                  <DataGridTextColumn Header="Subject" Binding="{Binding Subject}" Width="*" />
                </DataGrid.Columns>
                <DataGrid.RowDetailsTemplate><DataTemplate x:DataType="m:MailRow"><TextBlock Text="{Binding Day}" Height="90" /></DataTemplate></DataGrid.RowDetailsTemplate>
              </DataGrid>
            </DockPanel>
            """;
        var posted = await fixture.PostInOrderAsync(Body, new SearchedMail { Day = "Today", Search = "Lunch" }, ("f0", "Lunc"), ("f1", ""), ("f2", "0"));
        var html = EngineFixture.Body(posted.Page!, new SearchedMail { Day = "Today", Search = "Lunc" });

        Assert.Equal(PostStatus.Rendered, posted.Status);
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(html, "data-aioros-group"));
        Assert.Contains("aria-label=\"Today\"", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ITEMS-335")]
    public async Task AButtonInAPlannedGridsRowsIsNumberedAsTheEngineNumbersItAsync()
    {
        const string Body = """
            <DataGrid Name="Grid" ItemsSource="{Binding Messages}" SelectedItem="{Binding Selected}" AutoGenerateColumns="False" IsReadOnly="True" HeadersVisibility="Column" Height="400" Width="500">
              <DataGrid.Columns>
                <DataGridTemplateColumn Width="44">
                  <DataGridTemplateColumn.CellTemplate>
                    <DataTemplate x:DataType="m:MailRow">
                      <Button Content="F" Command="{Binding #Grid.((m:MailGrid)DataContext).FlagCommand}" CommandParameter="{Binding}" />
                    </DataTemplate>
                  </DataGridTemplateColumn.CellTemplate>
                </DataGridTemplateColumn>
                <DataGridTextColumn Header="Subject" Binding="{Binding Subject}" Width="*" />
              </DataGrid.Columns>
            </DataGrid>
            """;
        var (a, b) = (MailGrid.First(), MailGrid.Other());
        a.Messages.GroupDescriptions.Clear();
        b.Messages.GroupDescriptions.Clear();
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, a, b);

        Assert.Contains("name=\"_btn\" value=\"0|", EngineFixture.Body(planned, b), StringComparison.Ordinal);
    }
}
