using System.Globalization;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>The interactions the lab's control batch 2 found lost on the web: Etude, Bakehouse, Apiary.</summary>
public sealed partial class BatchTwoInteractionTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "RANGES-176")]
    public async Task AFluentCalendarsDaysNavigationAndHeaderPostTheirClicksAsync()
    {
        const string Body = """<Calendar DisplayDate="2025-03-01" SelectionMode="SingleDate" SelectedDate="{Binding Day}" />""";
        static DateTime March(int day) => new(2025, 3, day, 0, 0, 0, DateTimeKind.Unspecified);
        var agenda = new Agenda { Day = March(18) };
        var html = Names.Ordinal(await fixture.HtmlAsync(Body, agenda));
        var buttons = Regex.Matches(html, "<button type=\"submit\" name=\"_btn\" value=\"([0-9]+)\\|\"");
        var eleventh = Regex.Match(html, "<td><button type=\"submit\" name=\"_btn\" value=\"([0-9]+)\\|\" tabindex=\"-1\">11</button></td>").Groups[1].Value;
        var next = buttons[2].Groups[1].Value;

        var picked = EngineFixture.Body((await fixture.PostInOrderAsync(Body, agenda, ("f0", "2025-03-01|Month|||2025-03-18"), ("_btn", eleventh + "|"))).Page!, agenda);
        var chosen = agenda.Day;
        var field = Regex.Match(Names.Ordinal(picked), "<input type=\"hidden\" name=\"f0\" value=\"([^\"]*)\">").Groups[1].Value;
        var april = EngineFixture.Body((await fixture.PostInOrderAsync(Body, agenda, ("f0", field), ("_btn", next + "|"))).Page!, agenda);

        Assert.Contains("<div data-aioros-calendar class=\"", html, StringComparison.Ordinal);
        Assert.Contains("<input type=\"hidden\" name=\"f0\" value=\"2025-03-01|Month|||2025-03-18\">", html, StringComparison.Ordinal);
        Assert.Equal(57, buttons.Count);
        Assert.Matches("<td class=\"s\" aria-selected=\"true\"><button type=\"submit\" name=\"_btn\" value=\"[0-9]+\\|\">18</button></td>", html);
        Assert.Single(Regex.Matches(html, "<table hidden>"));
        Assert.NotEmpty(eleventh);
        Assert.Equal(March(11), chosen);
        Assert.Matches("<td class=\"s\" aria-selected=\"true\"><button[^>]*>11</button></td>", picked);
        Assert.Contains(new DateTime(2025, 4, 1, 0, 0, 0, DateTimeKind.Unspecified).ToString("Y", CultureInfo.CurrentCulture), april, StringComparison.Ordinal);
        Assert.Equal(March(11), agenda.Day);
    }

    [Fact]
    [Trait("AC", "BUTTONS-333")]
    public async Task AButtonHoldingInteractiveContentIsWrittenWithoutAButtonInAButtonAsync()
    {
        const string Body = """
            <StackPanel Width="320" Spacing="12" HorizontalAlignment="Left">
              <Button Command="{Binding PingCommand}" CommandParameter="card" HorizontalAlignment="Stretch">
                <StackPanel Spacing="8">
                  <TextBlock Text="Country loaf" />
                  <Grid ColumnDefinitions="Auto,*,Auto">
                    <RepeatButton Content="Fewer" Command="{Binding PingCommand}" CommandParameter="fewer" />
                    <TextBlock Grid.Column="1" Text="4" HorizontalAlignment="Center" />
                    <RepeatButton Grid.Column="2" Content="More" Command="{Binding PingCommand}" CommandParameter="more" />
                  </Grid>
                </StackPanel>
              </Button>
              <Button Content="Print" Command="{Binding PingCommand}" CommandParameter="print" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body, new Conversation());
        const string Script = """
            (() => {
              const at = e => { const r = e.getBoundingClientRect(); return document.elementFromPoint(r.x + r.width / 2, r.y + r.height / 2)?.closest('button')?.value ?? 'none'; };
              const text = [...document.querySelectorAll('span,div')].find(e => e.textContent === 'Country loaf' && e.children.length === 0);
              const more = [...document.querySelectorAll('button')].find(e => e.textContent === 'More');
              const card = text.closest('div:has(> button[aria-labelledby])');
              const label = document.getElementById(card.querySelector(':scope > button').getAttribute('aria-labelledby'));
              return [document.querySelectorAll('button button').length, card.contains(more), at(text), at(more), label.textContent.includes('Country loaf'), document.querySelectorAll('button').length].join(' ');
            })()
            """;

        var html = EngineFixture.Body(page, new Conversation());
        var shown = await BrowserLayout.EvaluateAsync(page, html, 400, 300, Script);

        Assert.Matches("^0 true [0-9.]+\\|card [0-9.]+\\|more true 4$", shown);
        Assert.Matches("<button type=\"submit\" name=\"_btn\" value=\"[0-9.]+\\|print\"[^>]*>Print</button>", html);
    }

    [Fact]
    [Trait("AC", "ITEMS-349")]
    public async Task ATreeIsWrittenAsAWaiAriaTreeAsync()
    {
        const string Body = """
            <StackPanel>
              <TreeView ItemsSource="{Binding Rooms}" SelectedItem="{Binding Selected}">
                <TreeView.Styles><Style Selector="TreeViewItem"><Setter Property="IsExpanded" Value="True" /></Style></TreeView.Styles>
                <TreeView.DataTemplates>
                  <TreeDataTemplate DataType="m:ChoreRoom" ItemsSource="{Binding Children}"><TextBlock Text="{Binding Title}" /></TreeDataTemplate>
                  <DataTemplate DataType="m:ChoreLeaf"><TextBlock Text="{Binding Title}" /></DataTemplate>
                </TreeView.DataTemplates>
              </TreeView>
              <TreeView>
                <TreeViewItem Header="Documents" IsExpanded="True"><TreeViewItem Header="Report" /></TreeViewItem>
              </TreeView>
            </StackPanel>
            """;
        var model = new ChoreRota();
        model.Selected = model.Rooms[0].Children[1];
        var page = await fixture.CompileAsync(Body, model);
        var planned = EngineFixture.Body(page, model);
        var shown = EngineFixture.Body(await fixture.CompileAsync(Body, model), model);
        static string Item(string html, string title)
        {
            var li = html.LastIndexOf("<li role=\"treeitem\"", html.IndexOf(">" + title + "<", StringComparison.Ordinal), StringComparison.Ordinal) + 19;
            return html[li..html.IndexOf('>', li)];
        }

        Assert.True(page.Reusable, page.Failure);
        Assert.Equal(2, Regex.Count(planned, "<ul class=\"tv[^\"]*\" role=\"tree\" data-aioros-tree"));
        Assert.Equal(3, Regex.Count(planned, "<ul class=\"tv\" role=\"group\">"));
        Assert.Equal(7, Regex.Count(planned, "<li role=\"treeitem\""));
        foreach (var html in new[] { planned, shown })
        {
            Assert.Equal(" aria-selected=\"true\"", Item(html, "Recycle"));
            Assert.Equal(" aria-selected=\"false\"", Item(html, "Wipe"));
            Assert.Equal(" aria-selected=\"false\"", Item(html, "Kitchen"));
            Assert.Equal(4, Regex.Count(html, "aria-selected=\"false\""));
        }

        Assert.Equal(string.Empty, Item(planned, "Report"));
    }
}
