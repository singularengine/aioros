using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class ItemStateTests(EngineFixture fixture)
{
    private static string Rule(string css, string name) => Regex.Match(css, $@"(?<![-\w])\.{name}\{{([^}}]*)\}}").Groups[1].Value;

    [Fact]
    [Trait("AC", "ITEMS-301")]
    public async Task APartThatTwoOfItsItemsStatesRestyleCarriesTheRulesOfBothAsync()
    {
        var page = await fixture.CompileAsync("""
            <ListBox SelectedIndex="1">
              <ListBox.Styles>
                <Style Selector="Border.card"><Setter Property="BorderThickness" Value="1.5" /><Setter Property="BorderBrush" Value="Transparent" /></Style>
                <Style Selector="ListBoxItem:pointerover Border.card"><Setter Property="BorderBrush" Value="#CCCCCC" /></Style>
                <Style Selector="ListBoxItem:selected Border.card"><Setter Property="BorderBrush" Value="#FF6600" /><Setter Property="Background" Value="#FFFBF8" /></Style>
              </ListBox.Styles>
              <ListBox.ItemTemplate><DataTemplate><Border Classes="card"><TextBlock Text="{Binding}" /></Border></DataTemplate></ListBox.ItemTemplate>
              <x:String>One</x:String>
              <x:String>Two</x:String>
            </ListBox>
            """);
        var hover = Regex.Match(page.Css, @"label:hover \.(d[0-9a-z]+)\{border-color:#cccccc!important;\}").Groups[1].Value;
        var selected = Regex.Match(page.Css, @"label:has\(>input:checked\) \.(d[0-9a-z]+)\{background:#fffbf8!important;border-color:#ff6600!important;\}").Groups[1].Value;
        var cards = Regex.Matches(EngineFixture.Body(page), "<label[^>]*><input[^>]*><div class=\"([^\"]+)\">").Select(match => match.Groups[1].Value.Split(' ')).ToList();

        Assert.NotEmpty(hover);
        Assert.NotEmpty(selected);
        Assert.Equal(2, cards.Count);
        Assert.All(cards, classes => Assert.Contains(hover, classes));
        Assert.All(cards, classes => Assert.Contains(selected, classes));
    }

    [Fact]
    [Trait("AC", "ITEMS-302")]
    public async Task AnItemsPaddingAStateSetsIsWrittenForThatStateOnlyAsync()
    {
        var page = await fixture.CompileAsync("""
            <ListBox Classes="rooms" SelectedIndex="1">
              <ListBox.Styles>
                <Style Selector="ListBox.rooms ListBoxItem">
                  <Setter Property="Padding" Value="12" />
                  <Setter Property="Transitions"><Transitions><ThicknessTransition Property="Padding" Duration="0:0:0.25" /></Transitions></Setter>
                </Style>
                <Style Selector="ListBox.rooms ListBoxItem:selected"><Setter Property="Padding" Value="20,12,12,12" /></Style>
              </ListBox.Styles>
              <x:String>Kitchen</x:String>
              <x:String>Studio</x:String>
            </ListBox>
            """);
        var labels = Regex.Matches(EngineFixture.Body(page), "<label class=\"([^\"]+)\">").Select(match => match.Groups[1].Value).ToList();
        var names = labels[0].Split(' ');

        Assert.Equal(labels[0], labels[1]);
        Assert.Contains("padding:12px 12px 12px 12px;", Rule(page.Css, names[^1]), StringComparison.Ordinal);
        Assert.Contains("padding:12px 12px 12px 20px;", Regex.Match(page.Css, $@"\.{names[0]}:has\(>input:checked\)\{{([^}}]*)\}}").Groups[1].Value, StringComparison.Ordinal);
        Assert.DoesNotContain("padding:12px 12px 12px 20px;", Rule(page.Css, names[0]), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ITEMS-303")]
    public async Task ATemplatedControlInAnItemTakesItsItemsStateOnItsTemplatesPartsAsync()
    {
        var page = await fixture.CompileAsync("""
            <ListBox SelectedIndex="1">
              <ListBox.Styles>
                <Style Selector="m|Seat">
                  <Setter Property="Background" Value="#EAF1F4" />
                  <Setter Property="BorderBrush" Value="#C9D8E0" />
                  <Setter Property="Template">
                    <ControlTemplate>
                      <Border Name="Back" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="1.5">
                        <TextBlock Name="Mark" Text="{TemplateBinding Letter}" />
                      </Border>
                    </ControlTemplate>
                  </Setter>
                  <Setter Property="Transitions"><Transitions><BrushTransition Property="Background" Duration="0:0:0.18" /></Transitions></Setter>
                </Style>
                <Style Selector="ListBoxItem:selected m|Seat">
                  <Setter Property="Background" Value="#0E7C86" />
                  <Setter Property="BorderBrush" Value="#0A5D64" />
                  <Setter Property="Foreground" Value="White" />
                </Style>
              </ListBox.Styles>
              <ListBox.ItemTemplate><DataTemplate><m:Seat Letter="A" /></DataTemplate></ListBox.ItemTemplate>
              <x:String>1</x:String>
              <x:String>2</x:String>
            </ListBox>
            """);
        var html = EngineFixture.Body(page);
        var back = Regex.Match(page.Css, @"label:has\(>input:checked\) \.(d[0-9a-z]+)\{background:#0e7c86!important;border-color:#0a5d64!important;\}").Groups[1].Value;
        var mark = Regex.Match(page.Css, @"label:has\(>input:checked\) \.(d[0-9a-z]+)\{color:#ffffff!important;\}").Groups[1].Value;

        Assert.NotEmpty(back);
        Assert.NotEmpty(mark);
        Assert.Equal(2, Regex.Count(html, $"<div class=\"c {back} [^\"]+\"><div class=\"{mark} [^\"]+\">A</div></div>"));
    }

    [Fact]
    [Trait("AC", "ITEMS-304")]
    public async Task AnItemAStyleDisablesIsWrittenDisabledAsync()
    {
        const string Body = """
            <ListBox Classes="seats" ItemsSource="{Binding Seats}" SelectionMode="Multiple,Toggle">
              <ListBox.Styles>
                <Style Selector="ListBox.seats ListBoxItem" x:DataType="m:SeatChoice"><Setter Property="IsEnabled" Value="{Binding IsFree}" /></Style>
              </ListBox.Styles>
              <ListBox.ItemTemplate><DataTemplate x:DataType="m:SeatChoice"><TextBlock Text="{Binding Letter}" /></DataTemplate></ListBox.ItemTemplate>
            </ListBox>
            """;
        var page = await fixture.CompileAsync(Body, new SeatMap());
        static string Inputs(string html) => string.Join(",", Regex.Matches(html, "<input type=\"checkbox\"[^>]*>").Select(input => input.Value.Contains(" disabled", StringComparison.Ordinal) ? "off" : "on"));

        Assert.True(page.Reusable, page.Failure);
        Assert.Equal("on,off", Inputs(EngineFixture.Body(page, new SeatMap())));
        Assert.Equal("off,on", Inputs(EngineFixture.Body(page, new SeatMap(firstFree: false))));
        Assert.Equal("off,on", Inputs(await fixture.HtmlAsync(Body, new SeatMap(firstFree: false))));
    }

    [Fact]
    [Trait("AC", "ITEMS-305")]
    public async Task AnItemsStatesAreReadAtTheirValuesNotWhereTheirTransitionsStartAsync()
    {
        var page = await fixture.CompileAsync("""
            <ListBox Classes="tickets" SelectedIndex="1">
              <ListBox.Styles>
                <Style Selector="ListBox.tickets ListBoxItem /template/ ContentPresenter">
                  <Setter Property="BorderBrush" Value="#E0E0E0" />
                  <Setter Property="BorderThickness" Value="1" />
                  <Setter Property="Background" Value="White" />
                  <Setter Property="Transitions">
                    <Transitions>
                      <BrushTransition Property="Background" Duration="0:0:0.2" />
                      <BrushTransition Property="BorderBrush" Duration="0:0:0.2" />
                    </Transitions>
                  </Setter>
                </Style>
                <Style Selector="ListBox.tickets ListBoxItem:pointerover /template/ ContentPresenter"><Setter Property="BorderBrush" Value="#AAAAAA" /><Setter Property="Background" Value="#FFFDFA" /></Style>
                <Style Selector="ListBox.tickets ListBoxItem:selected /template/ ContentPresenter"><Setter Property="BorderBrush" Value="#B87333" /><Setter Property="Background" Value="#FFF8F1" /></Style>
              </ListBox.Styles>
              <x:String>One</x:String>
              <x:String>Two</x:String>
            </ListBox>
            """);
        var look = Regex.Match(EngineFixture.Body(page), "<label class=\"(it[0-9a-z]+)").Groups[1].Value;
        string State(string selector) => Regex.Match(page.Css, $@"\.{look}{Regex.Escape(selector)}\{{([^}}]*)\}}").Groups[1].Value;

        Assert.Contains("background:#ffffff;", State(string.Empty), StringComparison.Ordinal);
        Assert.Contains("border-color:#e0e0e0;", State(string.Empty), StringComparison.Ordinal);
        Assert.Contains("background:#fffdfa;", State(":hover"), StringComparison.Ordinal);
        Assert.Contains("border-color:#aaaaaa;", State(":hover"), StringComparison.Ordinal);
        Assert.Contains("background:#fff8f1;", State(":has(>input:checked)"), StringComparison.Ordinal);
        Assert.Contains("border-color:#b87333;", State(":has(>input:checked)"), StringComparison.Ordinal);
    }
}
