using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

public sealed partial class ContainerQueryOutputTests(EngineFixture fixture)
{
    private static string Card(string wide, string narrow, string body) => $"""
        <Border Container.Name="card" Container.Sizing="Width">
          <Border.Styles>
            {wide}
            <ContainerQuery Name="card" Query="max-width:500">
              {narrow}
            </ContainerQuery>
          </Border.Styles>
          <StackPanel>
            {body}
          </StackPanel>
        </Border>
        """;

    [Fact]
    [Trait("AC", "LAYOUT-252")]
    public async Task ARuleAContainerQueryChangesIsWrittenUnderTheQuerysContainerRuleAsync()
    {
        var body = Card(
            """<Style Selector="SelectableTextBlock.s"><Setter Property="SelectionBrush" Value="Blue" /></Style>""",
            """<Style Selector="SelectableTextBlock.s"><Setter Property="SelectionBrush" Value="Red" /></Style>""",
            """<SelectableTextBlock a:Web.Id="pick" Classes="s" Text="Pick" />""");
        var page = await fixture.CompileAsync(body);
        const string Selection = "() => getComputedStyle(document.getElementById('pick'), '::selection').backgroundColor";

        var narrow = await BrowserLayout.EvaluateAsync(page, 400, 200, Selection);
        var wide = await BrowserLayout.EvaluateAsync(page, 800, 200, Selection);

        Assert.True(page.Reusable, page.Failure);
        Assert.Empty(page.Warnings);
        var name = Assert.Single(Owned().Matches(EngineFixture.Body(page)).Select(static match => match.Groups[1].Value).Distinct());
        Assert.Contains($"@container a-card (max-width:500px){{.{name}::selection{{background:#ff0000}}", page.Css, StringComparison.Ordinal);
        Assert.Contains($"@container a-card not (max-width:500px){{.{name}::selection{{background:#0000ff}}", page.Css, StringComparison.Ordinal);
        Assert.Equal("rgb(255, 0, 0)", narrow);
        Assert.Equal("rgb(0, 0, 255)", wide);
    }

    [Fact]
    [Trait("AC", "LAYOUT-253")]
    public async Task ADrawingWhoseSizeAloneAContainerQueryChangesTakesEachSizeFromARuleAsync()
    {
        var body = Card(
            """<Style Selector="Path.s"><Setter Property="Width" Value="120" /></Style>""",
            """<Style Selector="Path.s"><Setter Property="Width" Value="70" /></Style>""",
            """<Path Classes="s" Stretch="Fill" Height="40" HorizontalAlignment="Left" Fill="Red" Data="M0,0 L10,0 L5,10 Z" />""");
        var page = await fixture.CompileAsync(body);
        const string Width = "() => String(Math.round(document.querySelector('svg').getBoundingClientRect().width))";

        var narrow = await BrowserLayout.EvaluateAsync(page, 400, 160, Width);
        var wide = await BrowserLayout.EvaluateAsync(page, 800, 160, Width);
        var narrowPixels = Pixels.Differing(await fixture.CaptureAsync(body, width: 400, height: 160), await BrowserLayout.ScreenshotAsync(page, 400, 160), 400, 160);
        var widePixels = Pixels.Differing(await fixture.CaptureAsync(body, width: 800, height: 160), await BrowserLayout.ScreenshotAsync(page, 800, 160), 800, 160);

        Assert.True(page.Reusable, page.Failure);
        Assert.Empty(page.Warnings);
        Assert.Matches(Owned(), Regex.Match(EngineFixture.Body(page), "<svg [^>]*>").Value);
        Assert.Equal("70", narrow);
        Assert.Equal("120", wide);
        Assert.InRange(narrowPixels, 0, 0.02);
        Assert.InRange(widePixels, 0, 0.02);
    }

    [Fact]
    [Trait("AC", "LAYOUT-254")]
    public async Task AnAttributeAContainerQueryChangesIsReportedAtItsElementAsync()
    {
        var page = await fixture.CompileAsync(Card(
            """<Style Selector="Rectangle.s"><Setter Property="Width" Value="120" /><Setter Property="Height" Value="130" /></Style>""",
            """<Style Selector="Rectangle.s"><Setter Property="Width" Value="70" /><Setter Property="Height" Value="80" /></Style>""",
            """<Rectangle Classes="s" RadiusX="14" RadiusY="14" StrokeThickness="3"><Rectangle.Stroke><LinearGradientBrush><GradientStop Offset="0" Color="Red" /><GradientStop Offset="1" Color="Blue" /></LinearGradientBrush></Rectangle.Stroke></Rectangle>"""));

        Assert.Contains(page.Warnings, static warning => Regex.IsMatch(warning, @"^AIOROS108: .*\(11,6\): the container query 'max-width:500' of the container 'card' changes the viewBox attribute it writes for this Rectangle, .*the web keeps what it writes at the compile width"));
    }

    [Fact]
    [Trait("AC", "LAYOUT-255")]
    public async Task ATextAContainerQueryChangesIsReportedAtItsElementAsync()
    {
        var page = await fixture.CompileAsync(Card(
            """<Style Selector="ToggleSwitch"><Setter Property="OnContent" Value="Yes" /></Style>""",
            """<Style Selector="ToggleSwitch"><Setter Property="OnContent" Value="Y" /></Style>""",
            """<ToggleSwitch IsChecked="True" />"""));

        Assert.Contains(page.Warnings, static warning => Regex.IsMatch(warning, @"^AIOROS108: .*\(11,6\): the container query 'max-width:500' of the container 'card' changes the text it writes for this ToggleSwitch"));
    }

    [Fact]
    [Trait("AC", "LAYOUT-256")]
    public async Task ElementsAContainerQueryChangesAreReportedAtTheirElementAsync()
    {
        var page = await fixture.CompileAsync(Card(
            """<Style Selector="ContentControl.s"><Setter Property="ContentTemplate"><DataTemplate><TextBlock Text="wide" /></DataTemplate></Setter></Style>""",
            """<Style Selector="ContentControl.s"><Setter Property="ContentTemplate"><DataTemplate><StackPanel><TextBlock Text="narrow" /><TextBlock Text="two" /></StackPanel></DataTemplate></Setter></Style>""",
            """<ContentControl Classes="s" Content="x" />"""));

        Assert.Contains(page.Warnings, static warning => Regex.IsMatch(warning, @"^AIOROS108: .*\(11,6\): the container query 'max-width:500' of the container 'card' changes the elements it writes for this ContentControl"));
    }

    [Fact]
    [Trait("AC", "LAYOUT-257")]
    public async Task AWrapperAContainerQueryGivesABoxKeepsItsElementAtEveryWidthAsync()
    {
        const string Body = """
            <Border Container.Name="shell" Container.Sizing="Width">
              <Border.Styles>
                <ContainerQuery Name="shell" Query="max-width:700">
                  <Style Selector="Border.frame"><Setter Property="Padding" Value="40" /></Style>
                </ContainerQuery>
              </Border.Styles>
              <Border Classes="frame"><TextBlock Text="Framed" /></Border>
            </Border>
            """;
        var page = await fixture.CompileAsync(Body);
        var places = new List<string>();
        foreach (var width in (int[])[500, 900])
        {
            var desktop = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", width, 300))).Texts.Single(static text => text.Text == "Framed");
            var web = (await BrowserLayout.TextsAsync(page, width, 300)).Single(static text => text.Text == "Framed");
            places.Add($"{width}: {Math.Round(desktop.X)} {Math.Round(web.X)}");
        }

        Assert.True(page.Reusable, page.Failure);
        Assert.Empty(page.Warnings);
        Assert.Equal(["500: 40 40", "900: 0 0"], places);
    }

    [Fact]
    [Trait("AC", "LAYOUT-258")]
    public async Task ATextAContainerQuerySizesByItsContentTakesItsWidestLineAtThatWidthAsync()
    {
        const string Body = """
            <Border Container.Name="shell" Container.Sizing="Width">
              <Border.Styles>
                <Style Selector="Border.card"><Setter Property="Width" Value="300" /></Style>
                <Style Selector="Border.rest"><Setter Property="Width" Value="NaN" /></Style>
                <ContainerQuery Name="shell" Query="max-width:700">
                  <Style Selector="Border.card"><Setter Property="Width" Value="NaN" /></Style>
                  <Style Selector="Border.rest"><Setter Property="Width" Value="300" /></Style>
                </ContainerQuery>
              </Border.Styles>
              <StackPanel>
                <Border Classes="card" BorderBrush="Gray" BorderThickness="1" Padding="10" HorizontalAlignment="Left">
                  <StackPanel>
                    <TextBlock Text="Internationalization Accommodations" TextWrapping="Wrap" MaxWidth="200" />
                    <TextBlock Text="End" HorizontalAlignment="Right" />
                  </StackPanel>
                </Border>
                <Border Classes="rest" BorderBrush="Gray" BorderThickness="1" Padding="10" HorizontalAlignment="Left">
                  <StackPanel>
                    <TextBlock Text="Internationalization Accommodations" TextWrapping="Wrap" MaxWidth="200" />
                    <TextBlock Text="Close" HorizontalAlignment="Right" />
                  </StackPanel>
                </Border>
              </StackPanel>
            </Border>
            """;
        var page = await fixture.CompileAsync(Body);
        var ends = new List<string>();
        foreach (var width in (int[])[500, 900])
        {
            var desktop = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", width, 300))).Texts;
            var web = await BrowserLayout.TextsAsync(page, EngineFixture.Body(page), width, 300, [Aioros.Targets.Ssr.Documents.FitScript.Bytes]);
            foreach (var end in (string[])["End", "Close"])
            {
                var (mine, theirs) = (desktop.Single(text => text.Text == end), web.Single(text => text.Text == end));
                ends.Add(Math.Abs(mine.X + mine.Width - theirs.X - theirs.Width) <= 2 ? $"{width} {end}: same" : $"{width} {end}: desktop {mine.X + mine.Width:0}, web {theirs.X + theirs.Width:0}");
            }
        }

        Assert.True(page.Reusable, page.Failure);
        Assert.Empty(page.Warnings);
        Assert.Equal(["500 End: same", "500 Close: same", "900 End: same", "900 Close: same"], ends);
    }

    [Fact]
    [Trait("AC", "LAYOUT-259")]
    public async Task AFieldAContainerQuerySizesByItsTextTakesItsTextsWidthAtThatWidthAsync()
    {
        const string Body = """
            <Border Container.Name="shell" Container.Sizing="Width">
              <Border.Styles>
                <Style Selector="TextBox.name"><Setter Property="Width" Value="280" /></Style>
                <ContainerQuery Name="shell" Query="max-width:700">
                  <Style Selector="TextBox.name"><Setter Property="Width" Value="NaN" /></Style>
                </ContainerQuery>
              </Border.Styles>
              <StackPanel Orientation="Horizontal" Spacing="10">
                <TextBox Classes="name" Text="Ada" />
                <TextBlock Text="After" />
              </StackPanel>
            </Border>
            """;
        var page = await fixture.CompileAsync(Body);
        var places = new List<string>();
        foreach (var width in (int[])[500, 900])
        {
            var desktop = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", width, 300))).Texts.Single(static text => text.Text == "After");
            var web = (await BrowserLayout.TextsAsync(page, width, 300)).Single(static text => text.Text == "After");
            places.Add(Math.Abs(desktop.X - web.X) <= 2 ? $"{width}: same" : $"{width}: desktop {desktop.X:0}, web {web.X:0}");
        }

        Assert.True(page.Reusable, page.Failure);
        Assert.Empty(page.Warnings);
        Assert.Equal(["500: same", "900: same"], places);
    }

    [Fact]
    [Trait("AC", "LAYOUT-260")]
    public async Task AStackAContainerQueryTurnsKeepsItsChildrenAtTheirSizeEitherWayAsync()
    {
        const string Body = """
            <Border Container.Name="shell" Container.Sizing="Width">
              <Border.Styles>
                <Style Selector="StackPanel.turns"><Setter Property="Orientation" Value="Horizontal" /></Style>
                <ContainerQuery Name="shell" Query="max-width:700">
                  <Style Selector="StackPanel.turns"><Setter Property="Orientation" Value="Vertical" /></Style>
                </ContainerQuery>
              </Border.Styles>
              <StackPanel Classes="turns" Spacing="10">
                <TextBlock Text="One" />
                <TextBlock Text="Two" />
              </StackPanel>
            </Border>
            """;
        var page = await fixture.CompileAsync(Body);
        var places = new List<string>();
        foreach (var width in (int[])[500, 900])
        {
            var desktop = (await fixture.CaptureInAsync(Body, new CaptureOptions("light", width, 300))).Texts.Single(static text => text.Text == "Two");
            var web = (await BrowserLayout.TextsAsync(page, width, 300)).Single(static text => text.Text == "Two");
            places.Add(Math.Abs(desktop.X - web.X) <= 2 && Math.Abs(desktop.Y - web.Y) <= 2 ? $"{width}: same" : $"{width}: desktop {desktop.X:0},{desktop.Y:0}, web {web.X:0},{web.Y:0}");
        }

        Assert.True(page.Reusable, page.Failure);
        Assert.Empty(page.Warnings);
        Assert.Equal(["500: same", "900: same"], places);
    }

    [Fact]
    [Trait("AC", "LAYOUT-261")]
    public async Task ARowAContainerQueryRecyclesIsComparedForItsOwnItemAsync()
    {
        const string Body = """
            <DockPanel Container.Name="shell" Container.Sizing="Width">
              <DockPanel.Styles>
                <Style Selector="DataGrid.wines"><Setter Property="Width" Value="640" /></Style>
                <ContainerQuery Name="shell" Query="max-width:900">
                  <Style Selector="DataGrid.wines"><Setter Property="Width" Value="NaN" /></Style>
                </ContainerQuery>
              </DockPanel.Styles>
              <DataGrid Classes="wines" ItemsSource="{x:Static m:GroupedRack.Listed}" IsReadOnly="True" AutoGenerateColumns="False"
                        RowDetailsVisibilityMode="VisibleWhenSelected" HeadersVisibility="Column">
                <DataGrid.RowDetailsTemplate>
                  <DataTemplate x:DataType="m:Bottle">
                    <TextBlock Text="{Binding Name, StringFormat={}{0} is a wine whose tasting notes run long enough to wrap onto a second line when the grid is narrow}" TextWrapping="Wrap" Margin="8" />
                  </DataTemplate>
                </DataGrid.RowDetailsTemplate>
                <DataGrid.Columns>
                  <DataGridTemplateColumn Header="Wine" Width="*">
                    <DataGridTemplateColumn.CellTemplate>
                      <DataTemplate x:DataType="m:Bottle">
                        <TextBlock Text="{Binding Name}" />
                      </DataTemplate>
                    </DataGridTemplateColumn.CellTemplate>
                  </DataGridTemplateColumn>
                </DataGrid.Columns>
              </DataGrid>
            </DockPanel>
            """;
        var page = await fixture.CompileAsync(Body);

        Assert.DoesNotContain(page.Warnings, static warning => warning.StartsWith("AIOROS108", StringComparison.Ordinal));
        Assert.Contains("Bottle 29", EngineFixture.Body(page), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "LAYOUT-262")]
    public async Task APopoverAfterOneAContainerQueryHidesKeepsItsOwnNameAsync()
    {
        const string Body = """
            <Border Container.Name="shell" Container.Sizing="Width">
              <Border.Styles>
                <ContainerQuery Name="shell" Query="max-width:700">
                  <Style Selector="Border.extra"><Setter Property="IsVisible" Value="False" /></Style>
                </ContainerQuery>
              </Border.Styles>
              <StackPanel>
                <Border Classes="extra" ToolTip.Tip="Only when wide"><TextBlock Text="Extra" /></Border>
                <Button Content="Pass it on" ToolTip.Tip="Give this chore to the next person" />
              </StackPanel>
            </Border>
            """;
        var page = await fixture.CompileAsync(Body);
        var html = EngineFixture.Body(page);
        var described = Regex.Match(html, "aria-describedby=\"([^\"]+)\"[^>]*>Pass it on").Groups[1].Value;

        Assert.True(page.Reusable, page.Failure);
        Assert.Empty(page.Warnings);
        Assert.Contains($"role=\"tooltip\" id=\"{described}\"", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "LAYOUT-263")]
    public async Task ABrushLearnedPerValueIsComparedForItsOwnValueAsync()
    {
        const string Body = """
            <DockPanel Container.Name="shell" Container.Sizing="Width">
              <DockPanel.Styles>
                <Style Selector="DataGrid.wines"><Setter Property="Width" Value="640" /></Style>
                <ContainerQuery Name="shell" Query="max-width:900">
                  <Style Selector="Border.detail"><Setter Property="Margin" Value="16" /></Style>
                  <Style Selector="DataGrid.wines"><Setter Property="Width" Value="NaN" /></Style>
                </ContainerQuery>
              </DockPanel.Styles>
              <Border Classes="detail" DockPanel.Dock="Top" Height="40" Background="{Binding Selected.Style, Converter={x:Static m:BottleLooks.Brush}}" />
              <DataGrid Classes="wines" ItemsSource="{Binding Shown}" SelectedItem="{Binding Selected}" IsReadOnly="True" AutoGenerateColumns="False"
                        CanUserSortColumns="True" RowDetailsVisibilityMode="VisibleWhenSelected" HeadersVisibility="Column">
                <DataGrid.RowDetailsTemplate>
                  <DataTemplate x:DataType="m:Bottle">
                    <TextBlock Text="{Binding Name, StringFormat={}{0} is a wine whose tasting notes run long enough to wrap onto a second line when the grid is narrow}" TextWrapping="Wrap" Margin="8" />
                  </DataTemplate>
                </DataGrid.RowDetailsTemplate>
                <DataGrid.Columns>
                  <DataGridTemplateColumn Header="Wine" Width="*">
                    <DataGridTemplateColumn.CellTemplate>
                      <DataTemplate x:DataType="m:Bottle">
                        <StackPanel Orientation="Horizontal" Spacing="8">
                          <Ellipse Width="10" Height="10" Fill="{Binding Style, Converter={x:Static m:BottleLooks.Brush}}" />
                          <TextBlock Text="{Binding Name}" />
                        </StackPanel>
                      </DataTemplate>
                    </DataGridTemplateColumn.CellTemplate>
                  </DataGridTemplateColumn>
                </DataGrid.Columns>
              </DataGrid>
            </DockPanel>
            """;
        var page = await fixture.CompileAsync(Body, new Aioros.Avalonia.Tests.Models.GroupedRack());

        Assert.True(page.Reusable, page.Failure);
        Assert.Empty(page.Warnings);
    }

    [Fact]
    [Trait("AC", "LAYOUT-264")]
    public async Task AValueMadeAgainOnEachReadIsTheSameCaseAsync()
    {
        const string Body = """
            <Border Container.Name="shell" Container.Sizing="Width">
              <Border.Styles>
                <Style Selector="StackPanel.page"><Setter Property="Width" Value="860" /></Style>
                <ContainerQuery Name="shell" Query="max-width:900">
                  <Style Selector="StackPanel.page"><Setter Property="Width" Value="NaN" /></Style>
                </ContainerQuery>
              </Border.Styles>
              <StackPanel Orientation="Horizontal">
              <StackPanel Classes="page">
                <ItemsControl ItemsSource="{Binding Jobs}">
                  <ItemsControl.ItemTemplate>
                    <DataTemplate x:DataType="m:CallOut">
                      <Border Classes="job" Classes.urgent="{Binding Urgent}">
                        <StackPanel Spacing="2">
                          <HyperlinkButton NavigateUri="{Binding Href}" Content="{Binding Customer}" />
                          <TextBlock Text="{Binding Problem}" TextWrapping="Wrap" />
                        </StackPanel>
                      </Border>
                    </DataTemplate>
                  </ItemsControl.ItemTemplate>
                </ItemsControl>
              </StackPanel>
              </StackPanel>
            </Border>
            """;
        var page = await fixture.PlansLikeAvaloniaAsync(Body, new Aioros.Avalonia.Tests.Models.CallOuts());

        Assert.Empty(page.Warnings);
    }

    [GeneratedRegex("class=\"(?:[^\"]* )?(q[0-9a-f]{8})[ \"]")]
    private static partial Regex Owned();
}
