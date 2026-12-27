using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>What the lab's control batch 2 found drawn wrong or off its plan: Apiary, Meeple, Ferry, Birdsong, Kennel, Roastery, Crux, Bakehouse, Etude.</summary>
public sealed class BatchTwoLayoutTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ITEMS-370")]
    public async Task ATreeItemsChevronIsFluentsAtItsSizeAsync()
    {
        var page = await fixture.CompileAsync("""
            <TreeView>
              <TreeViewItem Header="Orchard" IsExpanded="True">
                <TreeViewItem Header="Meadow"><TreeViewItem Header="Clover" /></TreeViewItem>
              </TreeViewItem>
            </TreeView>
            """);

        Assert.Contains("<svg class=\"chev\" viewBox=\"0 0 10 20\" width=\"12\" height=\"12\"", EngineFixture.Body(page), StringComparison.Ordinal);
        Assert.Equal("12x6 6x12", await BrowserLayout.EvaluateAsync(page, 400, 300, """
            () => [...document.querySelectorAll('svg.chev path')].map(p => { const r = p.getBoundingClientRect(); return Math.round(r.width) + 'x' + Math.round(r.height); }).join(' ')
            """));
    }

    [Fact]
    [Trait("AC", "TEXT-230")]
    public async Task AnAppsTextBlockStyleColoursAControlsTextContentOverTheForegroundItInheritsAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel HorizontalAlignment="Left">
              <StackPanel.Styles>
                <Style Selector="TextBlock"><Setter Property="Foreground" Value="#333333" /></Style>
                <Style Selector="ListBoxItem:selected /template/ ContentPresenter"><Setter Property="Foreground" Value="White" /></Style>
              </StackPanel.Styles>
              <RepeatButton Foreground="White" Background="Green" Content="+" />
              <Button Foreground="White" Background="Green" Content="x" />
              <ListBox SelectedIndex="1"><ListBoxItem Content="Mon" /><ListBoxItem Content="Tue" /></ListBox>
              <Border TextElement.Foreground="White"><TextBlock Text="Own" /></Border>
            </StackPanel>
            """);

        Assert.Equal("rgb(51, 51, 51) rgb(255, 255, 255) rgb(51, 51, 51) rgb(51, 51, 51) rgb(51, 51, 51)", await BrowserLayout.EvaluateAsync(page, 400, 400, """
            () => ['+', 'x', 'Mon', 'Tue', 'Own'].map(t => {
              const w = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
              while (w.nextNode()) if (w.currentNode.textContent.trim() === t) return getComputedStyle(w.currentNode.parentElement).color;
              return 'none';
            }).join(' ')
            """));
    }

    [Fact]
    [Trait("AC", "LAYOUT-230")]
    public async Task ACenteredControlTallerThanItsCellStartsAtTheCellsTopAsync()
    {
        const string Body = """
            <StackPanel Orientation="Horizontal" HorizontalAlignment="Left" VerticalAlignment="Top" Margin="0,100,0,0" Spacing="20">
              <Grid Width="100" Height="100"><StackPanel VerticalAlignment="Center"><TextBlock Height="50" Text="A1" /><TextBlock Height="50" Text="A2" /><TextBlock Height="50" Text="A3" /></StackPanel></Grid>
              <Grid Width="100" Height="100"><StackPanel VerticalAlignment="Center"><TextBlock Height="50" Text="B1" /></StackPanel></Grid>
              <Grid Width="100" Height="100"><StackPanel Height="150" VerticalAlignment="Center"><TextBlock Height="50" Text="C1" /><TextBlock Height="50" Text="C2" /><TextBlock Height="50" Text="C3" /></StackPanel></Grid>
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", 500, 400))).Texts;
        var web = await BrowserLayout.TextsAsync(page, 500, 400);

        foreach (var text in new[] { "A1", "B1", "C1" })
        {
            Assert.Equal(Math.Round(desktop.First(laid => laid.Text == text).Y), Math.Round(web.First(laid => laid.Text == text).Y));
        }

        Assert.Equal(100, Math.Round(desktop.First(laid => laid.Text == "A1").Y));
        Assert.Equal(125, Math.Round(desktop.First(laid => laid.Text == "B1").Y));
        Assert.Equal(75, Math.Round(desktop.First(laid => laid.Text == "C1").Y));
    }

    [Fact]
    [Trait("AC", "ITEMS-371")]
    public async Task ADataGridsFixedColumnsKeepTheirWidthsAtAnyWidthOfTheGridAsync()
    {
        var page = await fixture.CompileAsync("""
            <DataGrid AutoGenerateColumns="False" HeadersVisibility="Column" IsReadOnly="True">
              <DataGrid.Columns>
                <DataGridTextColumn Header="Dog" Width="800" />
                <DataGridTextColumn Header="Slot" Width="800" />
              </DataGrid.Columns>
            </DataGrid>
            """);

        Assert.Equal("800,800,true", await BrowserLayout.EvaluateAsync(page, 2000, 400, """
            () => { const th = [...document.querySelectorAll('thead th')]; return th.filter(h => !h.hasAttribute('data-fill')).map(h => Math.round(h.getBoundingClientRect().width)).join(',') + ',' + th.some(h => h.hasAttribute('data-fill')); }
            """));
    }

    [Fact]
    [Trait("AC", "ITEMS-372")]
    public async Task AUniformGridLayoutsRowsKeepTheirItemsHeightInATallerViewerAsync()
    {
        const string Body = """
            <ScrollViewer Width="340" Height="600" HorizontalAlignment="Left" VerticalAlignment="Top">
              <ItemsRepeater ItemsSource="{Binding Few}">
                <ItemsRepeater.Layout><UniformGridLayout MinItemWidth="50" MinItemHeight="50" MinColumnSpacing="8" MinRowSpacing="8" ItemsStretch="Fill" /></ItemsRepeater.Layout>
                <ItemsRepeater.ItemTemplate>
                  <DataTemplate x:DataType="m:ShelfRow"><Border Background="#ddd"><TextBlock Text="{Binding Name}" /></Border></DataTemplate>
                </ItemsRepeater.ItemTemplate>
              </ItemsRepeater>
            </ScrollViewer>
            """;
        var page = await fixture.CompileAsync(Body, new LongShelf());

        Assert.Equal("50 50 58", await BrowserLayout.EvaluateAsync(page, EngineFixture.Body(page, new LongShelf()), 800, 800, """
            () => { const t = [...document.querySelectorAll('[role=listitem]')].map(i => i.firstElementChild.getBoundingClientRect()); return [t[0].height, t[6].height, t[6].y - t[0].y].map(Math.round).join(' '); }
            """));
    }

    [Fact]
    [Trait("AC", "ENGINE-960")]
    public async Task AnItemsMultiBoundBrushIsPlannedWithItsOwnColourAsync()
    {
        const string Body = """
            <ListBox ItemsSource="{Binding Roasts}" Width="300">
              <ListBox.Resources><m:LabRoastColour x:Key="RoastColour" /></ListBox.Resources>
              <ListBox.ItemTemplate>
                <DataTemplate x:DataType="m:LabRoast">
                  <Grid ColumnDefinitions="Auto,*" ColumnSpacing="12">
                    <Ellipse Width="20" Height="20">
                      <Ellipse.Fill>
                        <MultiBinding Converter="{StaticResource RoastColour}">
                          <Binding Path="Drop" />
                          <Binding Path="Development" />
                        </MultiBinding>
                      </Ellipse.Fill>
                    </Ellipse>
                    <TextBlock Grid.Column="1" Text="{Binding Bean}" />
                  </Grid>
                </DataTemplate>
              </ListBox.ItemTemplate>
            </ListBox>
            """;

        var planned = await fixture.PlansLikeAvaloniaAsync(Body, LabRoastery.First, LabRoastery.Other);
        var body = EngineFixture.Body(planned, LabRoastery.Other);

        Assert.Contains("background:#2b1a10", body, StringComparison.Ordinal);
        Assert.Contains("background:#bc9b64", body, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-961")]
    public async Task AnEllipseWithABoundSizeIsPlannedAtItsItemsSizeAsync()
    {
        const string Body = """
            <ItemsControl ItemsSource="{Binding Holds}" HorizontalAlignment="Left">
              <ItemsControl.Styles>
                <Style Selector="Ellipse.hold">
                  <Setter Property="Fill">
                    <RadialGradientBrush GradientOrigin="35%,30%"><GradientStop Offset="0" Color="#BDB5AB" /><GradientStop Offset="1" Color="#7C746B" /></RadialGradientBrush>
                  </Setter>
                </Style>
                <Style Selector="Ellipse.hold.lit">
                  <Setter Property="Fill">
                    <RadialGradientBrush GradientOrigin="35%,30%"><GradientStop Offset="0" Color="#FFB199" /><GradientStop Offset="1" Color="#E2552F" /></RadialGradientBrush>
                  </Setter>
                  <Setter Property="Stroke" Value="Black" />
                  <Setter Property="StrokeThickness" Value="2" />
                </Style>
              </ItemsControl.Styles>
              <ItemsControl.ItemTemplate>
                <DataTemplate x:DataType="m:LabHold">
                  <Ellipse Classes="hold" Classes.lit="{Binding IsLit}" Width="{Binding Size}" Height="{Binding Size}" />
                </DataTemplate>
              </ItemsControl.ItemTemplate>
            </ItemsControl>
            """;

        var planned = await fixture.PlansLikeAvaloniaAsync(Body, LabWall.First, LabWall.Other);
        var shot = await BrowserLayout.ScreenshotAsync(planned, EngineFixture.Body(planned, LabWall.Other), 200, 200);

        Assert.InRange(Pixels.Differing(await fixture.CaptureAsync(Body, LabWall.Other, 200, 200), shot, 200, 200, step: 1, tolerance: 24), 0, 0.01);
    }

    [Fact]
    [Trait("AC", "ENGINE-962")]
    public async Task ARepeatersButtonsInEachTabArePlannedAsItsItemsAsync()
    {
        const string Body = """
            <TabControl ItemsSource="{Binding Days}">
              <TabControl.Resources>
                <Pen x:Key="IconPen" Brush="#8A5A2B" Thickness="1.5" />
                <DrawingImage x:Key="IconLoaf"><GeometryDrawing Pen="{StaticResource IconPen}" Geometry="M2,12 C1,7 4,3 8,3 C12,3 15,7 14,12 Z" /></DrawingImage>
                <DrawingImage x:Key="IconPastry"><GeometryDrawing Pen="{StaticResource IconPen}" Geometry="M1,11 C3,6 6,4 8,4 C10,4 13,6 15,11 Z" /></DrawingImage>
                <DrawingImage x:Key="IconCake"><GeometryDrawing Pen="{StaticResource IconPen}" Geometry="M2,13 L14,13 L14,8 L2,8 Z" /></DrawingImage>
              </TabControl.Resources>
              <TabControl.ItemTemplate>
                <DataTemplate x:DataType="m:LabBakeDay"><TextBlock Text="{Binding Name}" /></DataTemplate>
              </TabControl.ItemTemplate>
              <TabControl.ContentTemplate>
                <DataTemplate x:DataType="m:LabBakeDay">
                  <ScrollViewer>
                    <ItemsRepeater ItemsSource="{Binding Lines}">
                      <ItemsRepeater.Layout><UniformGridLayout MinItemWidth="250" MinItemHeight="50" ItemsStretch="Fill" /></ItemsRepeater.Layout>
                      <ItemsRepeater.ItemTemplate>
                        <DataTemplate x:DataType="m:LabBake">
                          <Button>
                            <StackPanel Orientation="Horizontal" Spacing="8">
                              <Border Width="44" Height="44" Padding="10">
                                <Panel>
                                  <Image Source="{StaticResource IconLoaf}" IsVisible="{Binding IsLoaf}" />
                                  <Image Source="{StaticResource IconPastry}" IsVisible="{Binding IsPastry}" />
                                  <Image Source="{StaticResource IconCake}" IsVisible="{Binding IsCake}" />
                                </Panel>
                              </Border>
                              <TextBlock Text="{Binding Name}" />
                            </StackPanel>
                          </Button>
                        </DataTemplate>
                      </ItemsRepeater.ItemTemplate>
                    </ItemsRepeater>
                  </ScrollViewer>
                </DataTemplate>
              </TabControl.ContentTemplate>
            </TabControl>
            """;

        await fixture.PlansLikeAvaloniaAsync(Body, LabBakeWeek.First, LabBakeWeek.Other);
    }

    [Fact]
    [Trait("AC", "ENGINE-963")]
    public async Task AListItemsContextMenuItemsAreNumberedAsTheItemsButtonsAsync()
    {
        const string Body = """
            <ItemsControl Name="Tiles" ItemsSource="{Binding Shown}" x:DataType="m:LabCount">
              <ItemsControl.ItemTemplate>
                <DataTemplate x:DataType="m:LabTally">
                  <Border Background="#eee" Padding="8">
                    <Border.ContextMenu>
                      <ContextMenu>
                        <MenuItem Header="Reset to zero" Command="{Binding #Tiles.((m:LabCount)DataContext).ResetCommand}" CommandParameter="{Binding}" />
                      </ContextMenu>
                    </Border.ContextMenu>
                    <StackPanel Orientation="Horizontal" Spacing="8">
                      <TextBlock Text="{Binding Name}" />
                      <RepeatButton Content="+" Command="{Binding #Tiles.((m:LabCount)DataContext).AddCommand}" CommandParameter="{Binding}" />
                    </StackPanel>
                  </Border>
                </DataTemplate>
              </ItemsControl.ItemTemplate>
            </ItemsControl>
            """;

        await fixture.PlansLikeAvaloniaAsync(Body, LabCount.First, LabCount.Other);
    }

    [Fact]
    [Trait("AC", "ENGINE-964")]
    public async Task AContextMenuItemsCommandFromAnAncestorIsEnabledAsItsItemAllowsAsync()
    {
        const string Body = """
            <TreeView ItemsSource="{Binding Hives}" Width="300">
              <TreeView.DataTemplates>
                <DataTemplate DataType="m:LabHive">
                  <StackPanel Orientation="Horizontal" Background="Transparent">
                    <StackPanel.ContextMenu>
                      <ContextMenu>
                        <MenuItem Header="Feed syrup" Command="{Binding $parent[TreeView].((m:LabApiary)DataContext).FeedCommand}" CommandParameter="{Binding}" />
                      </ContextMenu>
                    </StackPanel.ContextMenu>
                    <TextBlock Text="{Binding Title}" />
                  </StackPanel>
                </DataTemplate>
              </TreeView.DataTemplates>
            </TreeView>
            """;

        var planned = await fixture.PlansLikeAvaloniaAsync(Body, LabApiary.First, LabApiary.Other);

        Assert.Equal(["false", "true", "false"], System.Text.RegularExpressions.Regex.Matches(EngineFixture.Body(planned, LabApiary.Other), "role=\"menuitem\"[^>]*?( disabled)?>").Select(static match => (match.Groups[1].Length > 0).ToString().ToLowerInvariant()));
    }

    [Fact]
    [Trait("AC", "ENGINE-965")]
    public async Task ACalendarWithABoundMonthAndDayIsPlannedForEachRenderAsync()
    {
        const string Body = """
            <Calendar SelectedDate="{Binding Day}" DisplayDate="{Binding Month}" SelectionMode="SingleDate" HorizontalAlignment="Left" />
            """;

        var planned = await fixture.PlansLikeAvaloniaAsync(Body, LabPractice.First, LabPractice.Other);
        var body = EngineFixture.Body(planned, LabPractice.Other);

        Assert.Contains("value=\"2024-09-01|Month|||2024-10-02\"", body, StringComparison.Ordinal);
        Assert.Matches("class=\"hb\">September 2024</button>", body);
        Assert.Matches("<td class=\"o s\" aria-selected=\"true\"><button type=\"submit\" name=\"_btn\" value=\"\\d+\\|\" tabindex=\"-1\">2</button></td>", body);
    }

    [Fact]
    [Trait("AC", "ENGINE-966")]
    public async Task AnAppsControlWhoseCodeClassifiesAShownValueIsLearnedPerValueAsync()
    {
        const string Body = """
            <ListBox ItemsSource="{Binding Routes}" Width="300">
              <ListBox.Resources>
                <ControlTheme x:Key="{x:Type m:LabGradeBadge}" TargetType="m:LabGradeBadge">
                  <Setter Property="Template">
                    <ControlTemplate>
                      <Border Name="PART_Box" CornerRadius="8" Padding="9,3">
                        <TextBlock Name="PART_Text" Text="{TemplateBinding Grade}" FontWeight="Bold" Foreground="{TemplateBinding Foreground}" />
                      </Border>
                    </ControlTemplate>
                  </Setter>
                  <Style Selector="^ /template/ Border#PART_Box"><Setter Property="Background" Value="#FBEFD9" /></Style>
                  <Style Selector="^"><Setter Property="Foreground" Value="#9A6512" /></Style>
                  <Style Selector="^:easy /template/ Border#PART_Box"><Setter Property="Background" Value="#E3F2E7" /></Style>
                  <Style Selector="^:easy"><Setter Property="Foreground" Value="#2E7D4F" /></Style>
                  <Style Selector="^:hard /template/ Border#PART_Box"><Setter Property="Background" Value="#211C18" /></Style>
                  <Style Selector="^:hard"><Setter Property="Foreground" Value="#FFFFFF" /></Style>
                </ControlTheme>
              </ListBox.Resources>
              <ListBox.ItemTemplate>
                <DataTemplate x:DataType="m:LabRoute">
                  <StackPanel Orientation="Horizontal" Spacing="8">
                    <TextBlock Text="{Binding Name}" />
                    <m:LabGradeBadge Grade="{Binding Grade}" />
                  </StackPanel>
                </DataTemplate>
              </ListBox.ItemTemplate>
            </ListBox>
            """;

        await fixture.PlansLikeAvaloniaAsync(Body, LabCrag.First, LabCrag.Other);
    }

    private const string Narrowing = """
        <DockPanel.Styles>
          <Style Selector="Border.detail"><Setter Property="DockPanel.Dock" Value="Right" /><Setter Property="Width" Value="320" /></Style>
          <ContainerQuery Name="bake" Query="max-width:900">
            <Style Selector="Border.detail"><Setter Property="DockPanel.Dock" Value="Top" /><Setter Property="Width" Value="NaN" /></Style>
          </ContainerQuery>
        </DockPanel.Styles>
        """;

    private const string Icons = """
        <Pen x:Key="IconPen" Brush="#8A5A2B" Thickness="1.5" />
        <DrawingImage x:Key="IconLoaf"><GeometryDrawing Pen="{StaticResource IconPen}" Geometry="M2,12 C1,7 4,3 8,3 C12,3 15,7 14,12 Z" /></DrawingImage>
        <DrawingImage x:Key="IconPastry"><GeometryDrawing Pen="{StaticResource IconPen}" Geometry="M1,11 C3,6 6,4 8,4 C10,4 13,6 15,11 Z" /></DrawingImage>
        <DrawingImage x:Key="IconCake"><GeometryDrawing Pen="{StaticResource IconPen}" Geometry="M2,13 L14,13 L14,8 L2,8 Z" /></DrawingImage>
        """;

    private const string Shelf = """
        <ScrollViewer>
          <ItemsRepeater ItemsSource="{Binding Lines}">
            <ItemsRepeater.Layout><UniformGridLayout MinItemWidth="250" MinItemHeight="150" MinColumnSpacing="14" MinRowSpacing="14" ItemsStretch="Fill" /></ItemsRepeater.Layout>
            <ItemsRepeater.ItemTemplate>
              <DataTemplate x:DataType="m:LabBake">
                <Button>
                  <StackPanel Orientation="Horizontal" Spacing="8">
                    <Panel Width="24" Height="24">
                      <Image Source="{StaticResource IconLoaf}" IsVisible="{Binding IsLoaf}" />
                      <Image Source="{StaticResource IconPastry}" IsVisible="{Binding IsPastry}" />
                      <Image Source="{StaticResource IconCake}" IsVisible="{Binding IsCake}" />
                    </Panel>
                    <TextBlock Text="{Binding Name}" />
                  </StackPanel>
                </Button>
              </DataTemplate>
            </ItemsRepeater.ItemTemplate>
          </ItemsRepeater>
        </ScrollViewer>
        """;

    [Fact]
    [Trait("AC", "ENGINE-967")]
    public async Task ARepeatersItemsUnderAContainerQueryKeepTheirOwnLooksAsync()
    {
        const string Body = """
            <DockPanel Container.Name="bake" Container.Sizing="Width">
              <DockPanel.Styles>
                <Style Selector="Border.detail"><Setter Property="DockPanel.Dock" Value="Right" /><Setter Property="Width" Value="320" /></Style>
                <ContainerQuery Name="bake" Query="max-width:900">
                  <Style Selector="Border.detail"><Setter Property="DockPanel.Dock" Value="Top" /><Setter Property="Width" Value="NaN" /></Style>
                </ContainerQuery>
                <ContainerQuery Name="bake" Query="max-width:600">
                  <Style Selector="TextBlock.sub"><Setter Property="IsVisible" Value="False" /></Style>
                  <Style Selector="TabControl"><Setter Property="Margin" Value="6,4,16,16" /></Style>
                </ContainerQuery>
              </DockPanel.Styles>
              <TextBlock Classes="sub" DockPanel.Dock="Top" Text="Weekend" />
            <TabControl ItemsSource="{Binding Days}" SelectedIndex="{Binding DayIndex}">
              <TabControl.Resources>
                <Pen x:Key="IconPen" Brush="#8A5A2B" Thickness="1.5" />
                <DrawingImage x:Key="IconLoaf"><GeometryDrawing Pen="{StaticResource IconPen}" Geometry="M2,12 C1,7 4,3 8,3 C12,3 15,7 14,12 Z" /></DrawingImage>
                <DrawingImage x:Key="IconPastry"><GeometryDrawing Pen="{StaticResource IconPen}" Geometry="M1,11 C3,6 6,4 8,4 C10,4 13,6 15,11 Z" /></DrawingImage>
                <DrawingImage x:Key="IconCake"><GeometryDrawing Pen="{StaticResource IconPen}" Geometry="M2,13 L14,13 L14,8 L2,8 Z" /></DrawingImage>
              </TabControl.Resources>
              <TabControl.ItemTemplate>
                <DataTemplate x:DataType="m:LabBakeDay"><TextBlock Text="{Binding Name}" /></DataTemplate>
              </TabControl.ItemTemplate>
              <TabControl.ContentTemplate>
                <DataTemplate x:DataType="m:LabBakeDay">
                  <DockPanel>
                  <Border Classes="detail"><TextBlock Text="Detail" /></Border>
                  <ScrollViewer>
                    <ItemsRepeater ItemsSource="{Binding Lines}">
                      <ItemsRepeater.Layout><UniformGridLayout MinItemWidth="250" MinItemHeight="150" MinColumnSpacing="14" MinRowSpacing="14" ItemsStretch="Fill" /></ItemsRepeater.Layout>
                      <ItemsRepeater.ItemTemplate>
                        <DataTemplate x:DataType="m:LabBake">
                          <Button>
                            <StackPanel Orientation="Horizontal" Spacing="8">
                              <Border Width="44" Height="44" Padding="10">
                                <Panel>
                                  <Image Source="{StaticResource IconLoaf}" IsVisible="{Binding IsLoaf}" />
                                  <Image Source="{StaticResource IconPastry}" IsVisible="{Binding IsPastry}" />
                                  <Image Source="{StaticResource IconCake}" IsVisible="{Binding IsCake}" />
                                </Panel>
                              </Border>
                              <TextBlock Text="{Binding Name}" />
                            </StackPanel>
                          </Button>
                        </DataTemplate>
                      </ItemsRepeater.ItemTemplate>
                    </ItemsRepeater>
                  </ScrollViewer>
                  </DockPanel>
                </DataTemplate>
              </TabControl.ContentTemplate>
            </TabControl>
            </DockPanel>
            """;
        var many = LabBakery.Dozen.Lines;
        var first = new LabBakeWeek([new("Fri", many), new("Sat", [.. many.Take(4)]), new("Sun", [.. many.Skip(2)])]);
        var other = new LabBakeWeek([new("Fri", [.. many.Skip(3)]), new("Sat", many)]);
        await fixture.PlansLikeAvaloniaAsync(Body, first, other);
    }

    [Fact]
    [Trait("AC", "ENGINE-968")]
    public async Task AHiddenTabsContentTakesItsContainerQueriesAsync()
    {
        const string Body = $$"""
            <DockPanel Container.Name="bake" Container.Sizing="Width">
              {{Narrowing}}
              <TabControl ItemsSource="{Binding Days}">
                <TabControl.ItemTemplate>
                  <DataTemplate x:DataType="m:LabBakeDay"><TextBlock Text="{Binding Name}" /></DataTemplate>
                </TabControl.ItemTemplate>
                <TabControl.ContentTemplate>
                  <DataTemplate x:DataType="m:LabBakeDay">
                    <DockPanel>
                      <Border Classes="detail"><TextBlock Text="Detail" /></Border>
                      <TextBlock Text="{Binding Name}" />
                    </DockPanel>
                  </DataTemplate>
                </TabControl.ContentTemplate>
              </TabControl>
            </DockPanel>
            """;

        await fixture.PlansLikeAvaloniaAsync(Body, LabBakeWeek.First, LabBakeWeek.Other);
    }

    [Fact]
    [Trait("AC", "ENGINE-969")]
    public async Task ARepeatersFirstItemStaysItsTabStopWhenItsElementsAreRecycledAsync()
    {
        const string Body = $$"""
            <DockPanel Container.Name="bake" Container.Sizing="Width">
              {{Narrowing}}
              <DockPanel.Resources>{{Icons}}</DockPanel.Resources>
              <Border Classes="detail"><TextBlock Text="Detail" /></Border>
              {{Shelf}}
            </DockPanel>
            """;

        var html = await fixture.HtmlAsync(Body, LabBakery.Dozen);

        var buttons = Regex.Matches(html, "<button[^>]*>").Select(button => button.Value).ToList();
        Assert.Equal(10, buttons.Count);
        Assert.DoesNotContain("tabindex", buttons[0], StringComparison.Ordinal);
        Assert.All(buttons.Skip(1), button => Assert.Contains("tabindex=\"-1\"", button, StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "ENGINE-970")]
    public async Task AListBoxsTemplateSelectorGivesEachItemItsOwnTemplateAsync()
    {
        const string Body = """
            <ListBox ItemsSource="{Binding Items}" Width="300">
              <ListBox.Styles>
                <Style Selector="Border.tag"><Setter Property="Width" Value="12" /><Setter Property="Height" Value="36" /><Setter Property="CornerRadius" Value="6" /></Style>
                <Style Selector="Border.tag.rope"><Setter Property="CornerRadius" Value="2" /></Style>
              </ListBox.Styles>
              <ListBox.ItemTemplate>
                <m:NoticeTemplates>
                  <DataTemplate x:Key="info" x:DataType="m:Notice"><StackPanel Orientation="Horizontal"><Border Classes="tag" Background="Blue" /><TextBlock Text="{Binding Text}" /></StackPanel></DataTemplate>
                  <DataTemplate x:Key="warn" x:DataType="m:Notice"><StackPanel Orientation="Horizontal"><Border Classes="tag rope" Background="Blue" /><TextBlock Text="{Binding Text}" /></StackPanel></DataTemplate>
                </m:NoticeTemplates>
              </ListBox.ItemTemplate>
            </ListBox>
            """;

        await fixture.PlansLikeAvaloniaAsync(Body, new Notices(new Notice("info", "a"), new Notice("warn", "b"), new Notice("info", "c")), new Notices(new Notice("warn", "x"), new Notice("info", "y"), new Notice("warn", "z")));
    }

    [Fact]
    [Trait("AC", "ENGINE-971")]
    public async Task AFluentExpandersChevronIsTurnedByItsOpenStateAloneAsync()
    {
        const string Body = """
            <StackPanel Width="400">
              <m:LabTurnedExpander Header="Method" HorizontalAlignment="Stretch"><TextBlock Text="Inside" /></m:LabTurnedExpander>
            </StackPanel>
            """;

        var page = await fixture.CompileAsync(Body);

        var svg = Regex.Match(EngineFixture.Body(page), "<svg [^>]*class=\"[^\"]*xfc ([a-z0-9]+)\"");
        Assert.True(svg.Success);
        var rule = Regex.Match(page.Css, $"\\.{svg.Groups[1].Value}\\{{[^}}]*\\}}").Value;
        Assert.DoesNotContain("transform", rule, StringComparison.Ordinal);
        Assert.Contains("details>summary .xfc{transition:transform 62.5ms;transform:none}details[open]>summary .xfc{transform:rotate(180deg)}", page.Css, StringComparison.Ordinal);
        Assert.DoesNotContain("z-index", Regex.Match(EngineFixture.Body(page), "<summary.*</summary>").Value, StringComparison.Ordinal);
    }
}
