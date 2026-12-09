using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Controls;
using Aioros.Avalonia.Tests.Models;
using Aioros.Pages;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed partial class DesignSourceTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "DESIGN-21")]
    public async Task TheDesignRenderMarksEachElementsPlaceInTheXamlAsync()
    {
        const string Source = "Pages/marked/Page.axaml";
        var xaml = ControlHarness.Xaml("""
            <Border Padding="8">
                <StackPanel>
                  <TextBlock Text="{Binding Name}" />
                  <Button Content="Go" />
                  <TextBox Text="{Binding Name}" />
                  <ListBox ItemsSource="{Binding Greeted}" />
                  <ItemsControl ItemsSource="{Binding Greeted}" />
                </StackPanel>
              </Border>
            """, nameof(Greeter));
        fixture.Sources.Override(Source, xaml);
        var page = new PageDefinition("/marked", Source, _ => null, []);
        var model = new Greeter { Name = "Ada" };
        model.Greeted.AddRange(["one", "two"]);
        var file = Path.Combine(EngineFixture.ProjectDirectory, Source);
        var lines = xaml.Split('\n');
        string At(string element)
        {
            var line = Array.FindIndex(lines, text => text.Contains("<" + element, StringComparison.Ordinal));
            return new SourcePosition(file, line + 1, lines[line].IndexOf("<" + element, StringComparison.Ordinal) + 2).ToString();
        }

        var opened = lines.Select((text, line) => (Tag: OpenTag().Match(text), Line: line + 1))
            .Where(static opening => opening.Tag.Success)
            .Select(opening => new SourcePosition(file, opening.Line, opening.Tag.Index + 2).ToString())
            .ToHashSet();
        var cancel = TestContext.Current.CancellationToken;

        var designed = await ((IPageEngine)fixture.Engine).DesignAsync(page, [model], "light", cancel);
        var answered = await fixture.Engine.AnswerAsync(page, [model], "light", cancel);
        var planned = await fixture.RenderAsync(page, "light", model);
        var designedBody = EngineFixture.Body(designed, model);
        var answeredBody = EngineFixture.Body(answered, model);
        var marks = SourceMark().Matches(designedBody).Select(static mark => mark.Groups[1].Value).ToList();

        Assert.All(["Border", "StackPanel", "TextBlock", "Button", "TextBox", "ListBox", "ItemsControl"], element => Assert.Contains(At(element), marks));
        Assert.Subset(opened, marks.ToHashSet());
        Assert.Equal(marks.Count, marks.Distinct(StringComparer.Ordinal).Count());
        Assert.DoesNotContain("data-aioros-src", answeredBody, StringComparison.Ordinal);
        Assert.DoesNotContain("data-aioros-src", EngineFixture.Body(planned, model), StringComparison.Ordinal);
        Assert.Equal(answeredBody, SourceMark().Replace(designedBody, string.Empty));
        Assert.Equal(answered.Css, designed.Css);
    }

    [GeneratedRegex(" data-aioros-src=\"([^\"]*)\"")]
    private static partial Regex SourceMark();

    [GeneratedRegex("<(?=[A-Za-z])")]
    private static partial Regex OpenTag();
}
