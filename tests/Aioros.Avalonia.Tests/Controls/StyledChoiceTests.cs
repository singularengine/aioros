using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Plans;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class StyledChoiceTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "BUTTONS-300")]
    public async Task AChoiceWhoseTemplateAStyleSetsIsDrawnAsItsTemplateAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <StackPanel.Styles>
                <Style Selector="RadioButton.tab">
                  <Setter Property="Template">
                    <ControlTemplate>
                      <Border Name="bd" Background="#EEEEEE" Padding="10,4" CornerRadius="0,0,6,6"><ContentPresenter Content="{TemplateBinding Content}" /></Border>
                    </ControlTemplate>
                  </Setter>
                </Style>
                <Style Selector="RadioButton.tab:checked /template/ Border#bd"><Setter Property="Background" Value="#22AA55" /></Style>
                <Style Selector="ToggleButton.tab">
                  <Setter Property="Background" Value="Transparent" />
                  <Setter Property="Template">
                    <ControlTemplate>
                      <Border Name="Back" Background="{TemplateBinding Background}" Padding="10,4" CornerRadius="0,0,6,6"><ContentPresenter Content="{TemplateBinding Content}" /></Border>
                    </ControlTemplate>
                  </Setter>
                </Style>
                <Style Selector="ToggleButton.tab:checked"><Setter Property="Background" Value="#EEF7F2" /></Style>
              </StackPanel.Styles>
              <RadioButton Classes="tab" GroupName="sheets" Content="Sheet1" IsChecked="True" />
              <RadioButton Classes="tab" GroupName="sheets" Content="Sheet2" />
              <ToggleButton Classes="tab" Content="Pinned" IsChecked="True" />
            </StackPanel>
            """);
        var html = EngineFixture.Body(page);
        var labels = Regex.Matches(html, "<label class=\"([^\"]+)\"><input type=\"(radio|checkbox)\"[^>]*style=\"position:absolute;inset:0;").Select(match => match.Groups[1].Value).ToList();
        string Own(string classes) => classes.Split(' ').Select(name => Regex.Match(page.Css, $@"\.{name}\{{([^}}]*)\}}")).First(rule => rule.Success && rule.Groups[1].Value.Contains("border-radius", StringComparison.Ordinal)).Groups[1].Value;

        Assert.Equal(3, labels.Count);
        Assert.DoesNotContain("class=\"rb", html, StringComparison.Ordinal);
        Assert.All(labels, classes => Assert.Contains("border-radius:0px 0px 6px 6px;", Own(classes), StringComparison.Ordinal));
        Assert.All(labels, classes => Assert.Contains("padding:4px 10px 4px 10px;", Own(classes), StringComparison.Ordinal));
        Assert.Contains("background:#eeeeee;", Own(labels[0]), StringComparison.Ordinal);
        Assert.DoesNotContain("#22aa55", Own(labels[0]), StringComparison.Ordinal);
        Assert.DoesNotContain("#eef7f2", Own(labels[2]), StringComparison.Ordinal);
        Assert.Matches(@":has\(input:checked\)[^{]*\{[^}]*background:#22aa55", page.Css);
        Assert.Matches(@":has\(input:checked\)[^{]*\{[^}]*background:#eef7f2", page.Css);
    }

    [Fact]
    [Trait("AC", "BUTTONS-301")]
    public async Task AStylesFrameOnARadioButtonDrawsOnItsLabelAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <StackPanel.Styles>
                <Style Selector="Border.fare > RadioButton">
                  <Setter Property="Padding" Value="12" />
                  <Setter Property="CornerRadius" Value="8" />
                  <Setter Property="BorderBrush" Value="#888888" />
                  <Setter Property="BorderThickness" Value="1" />
                </Style>
                <Style Selector="Border.fare > RadioButton:checked"><Setter Property="Background" Value="#DDEEFF" /></Style>
              </StackPanel.Styles>
              <Border Classes="fare"><RadioButton GroupName="fare" Content="Saver" /></Border>
              <RadioButton GroupName="plain" Content="Plain" />
            </StackPanel>
            """);
        var labels = Regex.Matches(EngineFixture.Body(page), "<label class=\"([^\"]+)\"><input type=\"radio\"").Select(match => match.Groups[1].Value.Split(' ')).ToList();
        string Rule(string name) => Regex.Match(page.Css, $@"\.{name}\{{([^}}]*)\}}").Groups[1].Value;
        var styled = Rule(labels[0][^1]);
        var plain = Rule(labels[1][^1]);

        Assert.Contains("border-width:1px 1px 1px 1px;border-style:solid;border-color:#888888;", styled, StringComparison.Ordinal);
        Assert.Contains("border-radius:8px 8px 8px 8px;", styled, StringComparison.Ordinal);
        Assert.Contains("padding:12px 12px 12px 0px;padding-inline:0px 12px;", styled, StringComparison.Ordinal);
        Assert.Matches($@"\.{labels[0][0]}:has\(>input:checked\)\{{background:#ddeeff;\}}", page.Css);
        Assert.DoesNotContain("border-width", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("padding", plain, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "BUTTONS-302")]
    public async Task AToggleShowsAndHidesThePartsItsStatesStylesShowAndHideAsync()
    {
        var page = await fixture.CompileAsync("""
            <StackPanel>
              <StackPanel.Styles>
                <Style Selector="Path.pause"><Setter Property="IsVisible" Value="False" /></Style>
                <Style Selector="ToggleButton.play:checked Path.pause"><Setter Property="IsVisible" Value="True" /></Style>
                <Style Selector="ToggleButton.play:checked Path.tri"><Setter Property="IsVisible" Value="False" /></Style>
              </StackPanel.Styles>
              <ToggleButton Classes="play">
                <Panel>
                  <Path Classes="tri" Data="M0,0 L10,5 L0,10Z" Fill="Black" />
                  <Path Classes="pause" Data="M0,0 H3 V10 H0Z" Fill="Black" />
                </Panel>
              </ToggleButton>
            </StackPanel>
            """);
        const string Shown = "[...document.querySelectorAll('label svg')].map(svg => getComputedStyle(svg).display === 'none' ? 'hidden' : 'shown').join(',')";
        var before = await BrowserLayout.EvaluateAsync(page, 400, 200, Shown);
        var after = await BrowserLayout.ClickAndEvaluateAsync(page, 400, 200, "label", "() => document.querySelector('label input').checked", Shown);

        Assert.Equal("shown,hidden", before);
        Assert.Equal("hidden,shown", after);
    }

    [Fact]
    [Trait("AC", "BUTTONS-303")]
    public async Task AToggleWithACommandRunsItWhenItIsPressedAsync()
    {
        const string Body = """
            <StackPanel Orientation="Horizontal">
              <ToggleButton Content="Light" IsChecked="{Binding IsLight, Mode=OneWay}" Command="{Binding UseThemeCommand}" CommandParameter="light" />
              <ToggleButton Content="Dark" IsChecked="{Binding IsDark, Mode=OneWay}" Command="{Binding UseThemeCommand}" CommandParameter="dark" />
            </StackPanel>
            """;
        var html = await fixture.HtmlAsync(Body, new ThemeChoice());
        var toggles = Regex.Matches(html, "<input type=\"checkbox\" tabindex=\"-1\" aria-hidden=\"true\"( checked)? class=\"vh\"><button type=\"submit\" name=\"_btn\" value=\"([^\"]+)\"( aria-pressed=\"true\")?[^>]*></button>(Light|Dark)<");
        var model = new ThemeChoice();
        var outcome = await fixture.PostAsync(Body, model, ("_btn", toggles[1].Groups[2].Value));
        var answer = EngineFixture.Body(outcome.Page!, model);

        Assert.Equal(2, toggles.Count);
        Assert.True(toggles[0].Groups[1].Success && toggles[0].Groups[3].Success);
        Assert.False(toggles[1].Groups[1].Success || toggles[1].Groups[3].Success);
        Assert.Equal(["dark"], model.Calls);
        Assert.Matches("<input type=\"checkbox\" tabindex=\"-1\" aria-hidden=\"true\" class=\"vh\"><button[^>]*></button>Light<", answer);
        Assert.Matches("<input type=\"checkbox\" tabindex=\"-1\" aria-hidden=\"true\" checked class=\"vh\"><button[^>]* aria-pressed=\"true\"[^>]*></button>Dark<", answer);
    }

    [Fact]
    [Trait("AC", "BUTTONS-332")]
    public async Task ARadioButtonWithACommandRunsItWhenItIsPressedAsync()
    {
        const string Body = """
            <StackPanel Orientation="Horizontal">
              <RadioButton GroupName="theme" Content="Light" IsChecked="{Binding IsLight, Mode=OneWay}" Command="{Binding UseThemeCommand}" CommandParameter="light" />
              <RadioButton GroupName="theme" Content="Dark" IsChecked="{Binding IsDark, Mode=OneWay}" Command="{Binding UseThemeCommand}" CommandParameter="dark" />
            </StackPanel>
            """;
        const string Radio = "<input type=\"radio\" tabindex=\"-1\" aria-hidden=\"true\"( checked)?[^>]*><button type=\"submit\" name=\"_btn\" role=\"radio\" value=\"([^\"]+)\"( aria-checked=\"true\")?[^>]*></button>";
        var html = await fixture.HtmlAsync(Body, new ThemeChoice());
        var radios = Regex.Matches(html, Radio);
        var model = new ThemeChoice();
        var outcome = await fixture.PostAsync(Body, model, ("_btn", radios[1].Groups[2].Value));
        var answer = Regex.Matches(EngineFixture.Body(outcome.Page!, model), Radio);
        var light = new ThemeChoice();
        await fixture.PostAsync(Body, light, ("_btn", radios[0].Groups[2].Value));

        Assert.Equal(2, radios.Count);
        Assert.True(radios[0].Groups[1].Success && radios[0].Groups[3].Success);
        Assert.False(radios[1].Groups[1].Success || radios[1].Groups[3].Success);
        Assert.Equal(["dark"], model.Calls);
        Assert.False(answer[0].Groups[1].Success);
        Assert.True(answer[1].Groups[1].Success && answer[1].Groups[3].Success);
        Assert.Equal(["light"], light.Calls);
        Assert.True(light.IsLight);
    }

    [Fact]
    [Trait("AC", "BUTTONS-334")]
    public async Task ARadioButtonWithACommandIsPressedThroughThePlanAsync()
    {
        const string Body = """
            <StackPanel Orientation="Horizontal">
              <RadioButton GroupName="theme" Content="Light" IsChecked="{Binding IsLight, Mode=OneWay}" Command="{Binding UseThemeCommand}" CommandParameter="light" />
              <RadioButton GroupName="theme" Content="Dark" IsChecked="{Binding IsDark, Mode=OneWay}" Command="{Binding UseThemeCommand}" CommandParameter="dark" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body, new ThemeChoice());
        var dark = Regex.Matches(EngineFixture.Body(page, new ThemeChoice()), "name=\"_btn\" role=\"radio\" value=\"([^\"]+)\"")[1].Groups[1].Value;
        var form = ImmutableDictionary<string, string>.Empty.Add("_btn", dark);
        var planned = new ThemeChoice();
        var status = await PlanForms.ApplyAsync(page.Plan, [planned], form, new AdapterSlotResolver());
        var engine = new ThemeChoice();
        var outcome = await fixture.PostAsync(Body, engine, ("_btn", dark));

        Assert.True(page.Reusable, page.Failure);
        Assert.Equal(PostStatus.Rendered, status);
        Assert.Equal(["dark"], planned.Calls);
        Assert.Equal(EngineFixture.Body(outcome.Page!, engine), EngineFixture.Body(page, planned));
    }
}
