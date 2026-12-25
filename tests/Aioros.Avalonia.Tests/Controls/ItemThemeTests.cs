using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class ItemThemeTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ITEMS-161")]
    public async Task AListsItemContainerThemeFramesItsItemsAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <StackPanel.Resources>
                <ControlTheme x:Key="Tile" TargetType="ListBoxItem">
                  <Setter Property="Template">
                    <ControlTemplate>
                      <Border Name="PART_Frame" CornerRadius="16" BorderThickness="2" BorderBrush="Transparent" Padding="3">
                        <ContentPresenter Name="PART_ContentPresenter" Content="{TemplateBinding Content}" ContentTemplate="{TemplateBinding ContentTemplate}" />
                      </Border>
                    </ControlTemplate>
                  </Setter>
                  <Style Selector="^:pointerover /template/ Border#PART_Frame"><Setter Property="BorderBrush" Value="#44FFFFFF" /></Style>
                  <Style Selector="^:selected /template/ Border#PART_Frame"><Setter Property="BorderBrush" Value="#FF3D8B" /></Style>
                </ControlTheme>
              </StackPanel.Resources>
              <ListBox ItemContainerTheme="{StaticResource Tile}" SelectedIndex="1">
                <ListBoxItem>One</ListBoxItem>
                <ListBoxItem>Two</ListBoxItem>
              </ListBox>
            </StackPanel>
            """);

        var html = EngineFixture.Body(page);
        var classes = Regex.Matches(html, "<label class=\"([^\"]+)\">").Select(static match => match.Groups[1].Value).Distinct().ToList();
        var name = Assert.Single(classes).Split(' ').Single(static part => part.StartsWith("it", StringComparison.Ordinal));
        var css = page.Css;

        Assert.Matches($"\\.{name}\\{{[^}}]*border-color:transparent;", css);
        Assert.Matches("border-width:2px 2px 2px 2px;border-style:solid;border-radius:16px 16px 16px 16px;padding:3px 3px 3px 3px;", css);
        Assert.Matches($"\\.{name}:has\\(>input:checked\\)\\{{[^}}]*border-color:#ff3d8b;", css);
        Assert.Matches($"\\.{name}:hover\\{{[^}}]*border-color:rgba\\(255,255,255,0\\.267\\);", css);
    }

    [Fact]
    [Trait("AC", "ITEMS-162")]
    public async Task ASelectedStyleOnAnItemsPresenterBorderIsWrittenForTheSelectedItemOnlyAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <StackPanel.Styles>
                <Style Selector="ListBox.watch ListBoxItem:selected /template/ ContentPresenter">
                  <Setter Property="BorderThickness" Value="3,0,0,0" />
                  <Setter Property="BorderBrush" Value="#F5A524" />
                </Style>
              </StackPanel.Styles>
              <ListBox Classes="watch" SelectedIndex="0">
                <ListBoxItem>AAPL</ListBoxItem>
                <ListBoxItem>MSFT</ListBoxItem>
              </ListBox>
            </StackPanel>
            """);

        var html = EngineFixture.Body(page);
        var name = Regex.Match(html, "<label class=\"[^\"]*(it[0-9a-f]+)").Groups[1].Value;
        var css = page.Css;
        var rest = Regex.Match(css, $"\\.{name}\\{{([^}}]*)\\}}").Groups[1].Value;

        Assert.DoesNotContain("border-width:3px", rest, StringComparison.Ordinal);
        Assert.DoesNotMatch("\\.k[0-9a-f]+\\{[^}]*border-width:3px", css);
        Assert.Matches($"\\.{name}:has\\(>input:checked\\)\\{{[^}}]*border-color:#f5a524;[^}}]*border-width:0px 0px 0px 3px;", css);
    }
}
