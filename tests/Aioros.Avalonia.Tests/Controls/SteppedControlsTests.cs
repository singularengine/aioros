using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class SteppedControlsTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "TEXT-201")]
    public async Task ANumericUpDownStepsByItsIncrementAsync()
    {
        const string Body = """
            <StackPanel>
              <NumericUpDown Classes="peak" Minimum="900" Maximum="1300" Increment="5" Value="1220" />
              <NumericUpDown Classes="plain" Value="3" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var html = EngineFixture.Body(page);
        var stepped = await BrowserLayout.ClockedAsync(page, 400, 200, [], async tab =>
            await tab.EvaluateAsync<string>("() => { const i = document.querySelector('input[type=number]'); i.stepUp(); return i.step + ':' + i.value; }"));

        Assert.Matches("<input type=\"number\"[^>]* min=\"900\" max=\"1300\" step=\"5\"", html);
        Assert.Matches("<input type=\"number\"[^>]* step=\"any\"[^>]* value=\"3\"", html);
        Assert.Equal("5:1225", stepped);
    }

    [Fact]
    [Trait("AC", "RANGES-174")]
    public async Task ASliderCarriesTheStepsOfItsArrowAndPageKeysAsync()
    {
        const string Body = """
            <StackPanel>
              <Slider Minimum="0" Maximum="100" Value="35" SmallChange="5" LargeChange="20" />
              <Slider Minimum="0" Maximum="100" Value="35" />
              <Slider Minimum="0" Maximum="100" Value="35" SmallChange="5" TickFrequency="10" IsSnapToTickEnabled="True" />
            </StackPanel>
            """;
        var html = EngineFixture.Body(await fixture.CompileAsync(Body));

        Assert.Matches("<input type=\"range\"[^>]* step=\"any\"[^>]* data-aioros-small=\"5\" data-aioros-large=\"20\"", html);
        Assert.Equal(2, Regex.Count(html, "data-aioros-small"));
        Assert.Matches("<input type=\"range\"[^>]* step=\"any\"[^>]* data-aioros-tick=\"10\" data-aioros-small=\"5\" data-aioros-large=\"10\"", html);
    }

    [Fact]
    [Trait("AC", "TEXT-202")]
    public async Task AnAutoCompleteBoxInsideASizedContainerKeepsItsSuggestionsAsync()
    {
        var page = await fixture.CompileAsync("""
            <Border Container.Name="page" Container.Sizing="Width">
              <Border.Styles>
                <ContainerQuery Name="page" Query="max-width:500">
                  <Style Selector="AutoCompleteBox"><Setter Property="MinHeight" Value="40" /></Style>
                </ContainerQuery>
              </Border.Styles>
              <StackPanel>
                <AutoCompleteBox Text="{Binding Fruit}" ItemsSource="{Binding Fruits}" />
                <AutoCompleteBox ItemsSource="{Binding Fruits}" />
              </StackPanel>
            </Border>
            """, new Order());
        var html = ControlHarness.OrdinalBody(page, new Order());

        Assert.Null(page.Failure);
        Assert.Matches("list=\"(dl[0-9a-f]+)\"[^>]*>(?:</label>)?<datalist id=\"\\1\"><option value=\"Apple\"><option value=\"Banana\"></datalist>", html);
        Assert.Single(Regex.Matches(html, "<datalist"));
        Assert.Equal(2, Regex.Count(html, "list=\"dl"));
    }

    [Fact]
    [Trait("AC", "TEXT-203")]
    public async Task AnAutoCompleteBoxsTextPostsAsItIsTypedAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <AutoCompleteBox Text="{Binding Fruit}" ItemsSource="{Binding Fruits}" />
              <AutoCompleteBox ItemsSource="{Binding Fruits}" />
            </StackPanel>
            """, new Order());
        var boxes = Regex.Matches(ControlHarness.OrdinalBody(page, new Order()), "<input type=\"text\"[^>]*>");

        Assert.Contains(" data-change data-delay=\"300\"", boxes[0].Value, StringComparison.Ordinal);
        Assert.DoesNotContain("data-change", boxes[1].Value, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "LAYOUT-208")]
    public async Task ASliderWhoseFocusedLookIsReadIsNotBroughtIntoViewAsync()
    {
        var page = await fixture.CompileAsync("""
            <DockPanel Container.Name="guide" Container.Sizing="Width">
              <DockPanel.Styles>
                <ContainerQuery Name="guide" Query="max-width:500">
                  <Style Selector="Border.tall"><Setter Property="Height" Value="1200" /></Style>
                </ContainerQuery>
              </DockPanel.Styles>
              <ScrollViewer>
                <StackPanel>
                  <Border Classes="tall" Height="900" />
                  <Slider Minimum="0" Maximum="100" Value="35" />
                </StackPanel>
              </ScrollViewer>
            </DockPanel>
            """);
        var html = EngineFixture.Body(page);

        Assert.Null(page.Failure);
        Assert.DoesNotContain("data-aioros-into-view", html, StringComparison.Ordinal);
        Assert.Matches("<input type=\"range\"[^>]* value=\"35\"", html);
    }
}
