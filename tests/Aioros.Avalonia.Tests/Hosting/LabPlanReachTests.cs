using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Controls;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed partial class LabPlanReachTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "BUTTONS-304")]
    public async Task RadiosOfOneGroupAcrossAListsItemsKeepThePlanAsync()
    {
        const string Body = """
            <StackPanel Orientation="Horizontal" KeyboardNavigation.TabNavigation="Once">
            <ItemsControl ItemsSource="{Binding Sheets}">
              <ItemsControl.Styles>
                <Style Selector="RadioButton.tab">
                  <Setter Property="Template">
                    <ControlTemplate>
                      <Border Name="Back" Background="{TemplateBinding Background}" Padding="16,6"><ContentPresenter Content="{TemplateBinding Content}" /></Border>
                    </ControlTemplate>
                  </Setter>
                  <Setter Property="Background" Value="Transparent" />
                </Style>
                <Style Selector="RadioButton.tab:checked"><Setter Property="Background" Value="#EEF7F2" /></Style>
              </ItemsControl.Styles>
              <ItemsControl.ItemsPanel><ItemsPanelTemplate><StackPanel Orientation="Horizontal" /></ItemsPanelTemplate></ItemsControl.ItemsPanel>
              <ItemsControl.ItemTemplate>
                <DataTemplate x:DataType="x:String">
                  <RadioButton Classes="tab" GroupName="sheets" Content="{Binding}" IsChecked="{Binding ., Converter={x:Static ObjectConverters.Equal}, ConverterParameter='Plan', Mode=OneTime}" />
                </DataTemplate>
              </ItemsControl.ItemTemplate>
            </ItemsControl>
            </StackPanel>
            """;

        var planned = await fixture.PlansLikeAvaloniaAsync(Body, new SheetTabs("Plan", "Suppliers", "Rota"), new SheetTabs("Rota", "Plan"));
        var body = EngineFixture.Body(planned, new SheetTabs("Plan", "Suppliers", "Rota"));
        var radios = Radio().Matches(body).Select(static match => match.Groups[1].Value + "=" + match.Groups[2].Value).ToList();

        Assert.Equal(3, radios.Count);
        Assert.Single(radios.Select(static radio => radio.Split('=')[0]).Distinct());
        Assert.Equal(["0", "1", "2"], radios.Select(static radio => radio.Split('=')[1]));
        Assert.Equal([false, true, true], Tabbed().Matches(body).Select(static match => match.Groups[1].Success));
    }

    [GeneratedRegex("<input type=\"radio\"( tabindex=\"-1\")?")]
    private static partial Regex Tabbed();

    [GeneratedRegex("<input type=\"radio\"[^>]* name=\"(f[^\"]+)\" value=\"(\\d+)\"")]
    private static partial Regex Radio();
}
