using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>The plans the lab's control batch 1 found answered by the engine: Cellar, Shelf, Roster, Rota, Kiln, Trailhead.</summary>
public sealed class BatchOnePlanTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ENGINE-875")]
    public async Task ABrushAConverterGivesIsKeptForEveryValueItGivesOnThePageAsync()
    {
        const string Body = """
            <StackPanel Width="300">
              <ContentControl Content="{Binding Selected}">
                <ContentControl.ContentTemplate>
                  <DataTemplate x:DataType="m:Bottle">
                    <Border Width="40" Height="40" Background="{Binding Style, Converter={x:Static m:BottleLooks.Brush}}"><TextBlock Text="{Binding Name}" /></Border>
                  </DataTemplate>
                </ContentControl.ContentTemplate>
              </ContentControl>
              <ItemsControl ItemsSource="{Binding All}">
                <ItemsControl.ItemTemplate>
                  <DataTemplate x:DataType="m:Bottle">
                    <StackPanel Orientation="Horizontal"><Ellipse Width="10" Height="10" Fill="{Binding Style, Converter={x:Static m:BottleLooks.Brush}}" /><TextBlock Text="{Binding Name}" /></StackPanel>
                  </DataTemplate>
                </ItemsControl.ItemTemplate>
              </ItemsControl>
            </StackPanel>
            """;
        var planned = await fixture.CompileAsync(Body, Rack.Red);
        Assert.True(planned.Reusable, planned.Failure);

        var red = await Task.Run(() => EngineFixture.Body(planned, Rack.Red), TestContext.Current.CancellationToken);
        var white = await Task.Run(() => EngineFixture.Body(planned, Rack.White), TestContext.Current.CancellationToken);

        Assert.Equal(EngineFixture.Body(await fixture.CompileAsync(Body, Rack.Red), Rack.Red), red);
        Assert.Equal(EngineFixture.Body(await fixture.CompileAsync(Body, Rack.White), Rack.White), white);
    }

    [Fact]
    [Trait("AC", "ENGINE-876")]
    public async Task AContextMenuItemWhoseCommandResolvesToNothingIsPlannedAsAvaloniaRendersItAsync()
    {
        const string Body = """
            <ItemsControl ItemsSource="{Binding Rows}">
              <ItemsControl.ItemTemplate>
                <DataTemplate x:DataType="m:LoanRow">
                  <Border Padding="4">
                    <Border.ContextMenu>
                      <ContextMenu>
                        <MenuItem Header="Renew" IsEnabled="{Binding IsOut}" Command="{Binding $parent[ItemsControl].((m:Loans)DataContext).RenewCommand}" CommandParameter="{Binding}" />
                      </ContextMenu>
                    </Border.ContextMenu>
                    <TextBlock Text="{Binding Title}" />
                  </Border>
                </DataTemplate>
              </ItemsControl.ItemTemplate>
            </ItemsControl>
            """;
        await fixture.PlansLikeAvaloniaAsync(Body, Loans.First, Loans.Other);
    }

    [Fact]
    [Trait("AC", "ENGINE-877")]
    public async Task AMemberOnlyAnInterfaceDeclaresIsReadThroughItAsync()
    {
        const string Body = """
            <StackPanel x:CompileBindings="True">
              <TextBlock>
                <TextBlock.Text>
                  <MultiBinding StringFormat="{}{0} of {1} available">
                    <Binding Path="AvailableCount" />
                    <Binding Path="Players.Count" />
                  </MultiBinding>
                </TextBlock.Text>
              </TextBlock>
              <TextBlock Text="{Binding Players.Count}" />
            </StackPanel>
            """;

        var planned = await fixture.PlansLikeAvaloniaAsync(Body, Squad.First, Squad.Other);

        Assert.Contains(">3 of 3 available<", EngineFixture.Body(planned, Squad.Other), StringComparison.Ordinal);
        Assert.Equal(3, new Aioros.Runtime.Slots.MemberPaths(null).Lookup(Squad.Other.Players.GetType(), "Count")(Squad.Other.Players));
    }

    [Fact]
    [Trait("AC", "ENGINE-878")]
    public async Task ATreeWithAPlainDataTemplateForItsLeavesWritesEveryNodeAsync()
    {
        const string Body = """
            <TreeView ItemsSource="{Binding Spaces}" Width="300">
              <TreeView.Styles>
                <Style Selector="TreeViewItem"><Setter Property="IsExpanded" Value="True" /></Style>
              </TreeView.Styles>
              <TreeView.DataTemplates>
                <TreeDataTemplate DataType="m:Space" ItemsSource="{Binding Children}">
                  <Grid ColumnDefinitions="*,Auto">
                    <TextBlock Text="{Binding Title}" />
                    <TextBlock Grid.Column="1" Text="{Binding Count}" />
                  </Grid>
                </TreeDataTemplate>
                <DataTemplate DataType="m:Duty">
                  <TextBlock Text="{Binding Title}" />
                </DataTemplate>
              </TreeView.DataTemplates>
            </TreeView>
            """;
        await fixture.PlansLikeAvaloniaAsync(Body, House.First, House.Other);
    }

    [Fact]
    [Trait("AC", "ENGINE-879")]
    public async Task ADatePickersErrorLookLeavesItWithoutErrorAsync()
    {
        const string Body = """
            <StackPanel Classes="page" Container.Name="page" Container.Sizing="Width">
              <StackPanel.Styles>
                <ContainerQuery Name="page" Query="max-width:760">
                  <Style Selector="StackPanel.page"><Setter Property="Margin" Value="16,20" /></Style>
                </ContainerQuery>
              </StackPanel.Styles>
              <Label Content="_Due back" Target="{Binding #DuePicker}" />
              <CalendarDatePicker Name="DuePicker" SelectedDate="{Binding Due}" DisplayDateStart="{Binding DueStart}" DisplayDateEnd="{Binding DueEnd}" Width="200" />
            </StackPanel>
            """;
        await fixture.PlansLikeAvaloniaAsync(Body, new Lending(), new Lending { IsOut = true });
    }

    [Fact]
    [Trait("AC", "ENGINE-880")]
    public void TheSelfCheckLeavesOutARuleNoElementOfTheRenderNames()
    {
        var plan = new RenderPlan([], [new LiteralNode("<p class=\"a\">x</p>")], []);
        var literal = new CompiledPage(plan, ".a{color:red}\n.b{color:blue}", "#fff", "#000", Reusable: true);

        var unused = global::Aioros.Avalonia.Hosting.VerifiedPlans.Verified(literal, literal with { Css = ".a{color:red}" }, []);
        var used = global::Aioros.Avalonia.Hosting.VerifiedPlans.Verified(literal, literal with { Css = ".b{color:blue}" }, []);

        Assert.Null(unused);
        Assert.Equal("the plan's style sheet lacks \".a{color:red}\"", used?.Text);
    }

    [Fact]
    [Trait("AC", "MEDIA-273")]
    public async Task APathWhoseDataTheModelGivesKeepsThePlanInACanvasOfShapesAsync()
    {
        const string Body = """
            <Viewbox Width="320" Height="140" Stretch="Uniform">
              <Canvas Width="400" Height="190">
                <Path Stroke="Gray" StrokeThickness="12" StrokeLineCap="Round" Data="{Binding Route}" />
                <Path Stroke="Red" StrokeThickness="4" StrokeDashArray="2,1.5" Data="{Binding Route}" />
              </Canvas>
            </Viewbox>
            """;
        await fixture.PlansLikeAvaloniaAsync(Body, TrailMap.First, TrailMap.Other);
    }

    [Fact]
    [Trait("AC", "MEDIA-274")]
    public async Task AStrokesRelativeGradientFollowsTheGeometryTheModelGivesAsync()
    {
        const string Shapes = """
            <Viewbox Stretch="Uniform" StretchDirection="DownOnly" HorizontalAlignment="Left">
              <Canvas Width="620" Height="230">
                <Polyline Points="{Binding Curve}" StrokeThickness="3">
                  <Polyline.Stroke>
                    <LinearGradientBrush StartPoint="0%,100%" EndPoint="0%,0%">
                      <GradientStop Offset="0" Color="#F2B04A" />
                      <GradientStop Offset="1" Color="#E8422A" />
                    </LinearGradientBrush>
                  </Polyline.Stroke>
                </Polyline>
              </Canvas>
            </Viewbox>
            """;
        const string Placed = """
            <Viewbox Stretch="Uniform" StretchDirection="DownOnly" HorizontalAlignment="Left">
              <Canvas Width="620" Height="230">
                <Line Stroke="Gray" StrokeThickness="1" StartPoint="0,57.5" EndPoint="620,57.5" />
                <TextBlock Canvas.Left="4" Canvas.Top="40" Text="1000" />
                <Polyline Points="{Binding Curve}" StrokeThickness="3" StrokeLineCap="Round" StrokeJoin="Round">
                  <Polyline.Stroke>
                    <LinearGradientBrush StartPoint="0%,100%" EndPoint="0%,0%">
                      <GradientStop Offset="0" Color="#F2B04A" />
                      <GradientStop Offset="1" Color="#E8422A" />
                    </LinearGradientBrush>
                  </Polyline.Stroke>
                </Polyline>
              </Canvas>
            </Viewbox>
            """;

        await fixture.PlansLikeAvaloniaAsync(Shapes, TrailMap.First, TrailMap.Other);
        var placed = await fixture.PlansLikeAvaloniaAsync(Placed, TrailMap.First, TrailMap.Other);

        Assert.Contains("gradientUnits=\"userSpaceOnUse\" x1=\"-1.5\" y1=\"211.5\" x2=\"-1.5\" y2=\"8.5\"", EngineFixture.Body(placed, TrailMap.Other), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-882")]
    public async Task AGradientStopBoundToTextIsWrittenAsAvaloniaLeavesItAsync()
    {
        const string Body = """
            <Carousel ItemsSource="{Binding Cards}" SelectedIndex="{Binding Index}" Height="100" Width="200">
              <Carousel.ItemTemplate>
                <DataTemplate x:DataType="m:Card">
                  <Border Padding="8">
                    <Border.Background>
                      <LinearGradientBrush StartPoint="0%,0%" EndPoint="100%,100%">
                        <GradientStop Offset="0" Color="{Binding From}" />
                        <GradientStop Offset="1" Color="{Binding To}" />
                      </LinearGradientBrush>
                    </Border.Background>
                    <TextBlock Text="{Binding Caption}" />
                  </Border>
                </DataTemplate>
              </Carousel.ItemTemplate>
            </Carousel>
            """;
        CardDeck[] models = [new(new Card("Dawn", "#f4a261", "#264653")), new(new Card("Dusk", "#e76f51", "#2a9d8f"))];

        var planned = await fixture.PlansLikeAvaloniaAsync(Body, models);

        Assert.Contains("background:linear-gradient(135deg,rgba(0,0,0,0) 0%,rgba(0,0,0,0) 100%)", EngineFixture.Body(planned, models[1]), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-883")]
    public async Task ASelfDrawnControlBoundThroughAListsSelectionIsLearnedForEachItemAsync()
    {
        const string Body = """
            <StackPanel>
              <ListBox ItemsSource="{Binding Meters}" SelectedItem="{Binding Selected}">
                <ListBox.ItemTemplate><DataTemplate x:DataType="m:Meter"><TextBlock Text="{Binding Level}" /></DataTemplate></ListBox.ItemTemplate>
              </ListBox>
              <m:LevelBar Width="100" Height="10" Portions="{Binding Selected.Portions}" />
            </StackPanel>
            """;
        Meter[] meters = [new(0.2, new Portion(10, "a"), new Portion(40, "b")), new(0.7, new Portion(70, "c"))];

        await fixture.PlansLikeAvaloniaAsync(Body, new Gauges(0, meters), new Gauges(1, meters));
        var planned = await fixture.CompileAsync(Body, new Gauges(0, meters));

        Assert.Throws<PlanMissException>(() => EngineFixture.Body(planned, new Gauges(0, new Meter(0.2, new Portion(90, "d")))));
    }
}
