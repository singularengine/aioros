using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class SelectedBindingTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ITEMS-163")]
    public async Task AnItemsContentBoundToItsItemsSelectionFollowsTheSelectionInTheBrowserAsync()
    {
        const string Body = """
            <ListBox ItemsSource="{Binding Games}" SelectedIndex="{Binding Index, Mode=TwoWay}">
              <ListBox.ItemTemplate>
                <DataTemplate x:DataType="m:Planet">
                  <StackPanel>
                    <TextBlock Text="{Binding Name}" />
                    <TextBlock Text="{Binding Kind}" Opacity="{Binding $parent[ListBoxItem].IsSelected, Converter={x:Static m:Emphasis.Selected}}" />
                  </StackPanel>
                </DataTemplate>
              </ListBox.ItemTemplate>
            </ListBox>
            """;
        var page = await fixture.CompileAsync(Body, new Arcade());
        var second = new Arcade { Index = 1 };
        var html = EngineFixture.Body(page, second);
        var engine = await fixture.HtmlAsync(Body, second);
        var rule = Regex.Match(page.Css, @"label:has\(>input:checked\) \.(d[0-9a-z]+)\{opacity:1!important;?\}");

        Assert.True(page.Reusable, page.Failure);
        Assert.Equal(engine, html);
        Assert.True(rule.Success, page.Css);
        Assert.Equal(2, Regex.Count(html, $"class=\"[^\"]*\\b{rule.Groups[1].Value}\\b[^\"]*\"[^>]*>(Rocky|Gas giant)<"));
        Assert.DoesNotContain("opacity:1;", html, StringComparison.Ordinal);
    }
}
