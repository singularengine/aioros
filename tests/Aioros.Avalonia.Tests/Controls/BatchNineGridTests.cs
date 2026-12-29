using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;
using Microsoft.Playwright;

namespace Aioros.Avalonia.Tests.Controls;

/// <summary>What the lab's control batch 9 found in Piste's sorted grid: the current row a header click selects, and the places of rows a reset refills.</summary>
public sealed class BatchNineGridTests(EngineFixture fixture)
{
    private const string Body = """
        <StackPanel>
          <Button Content="Refill" Command="{Binding RefillCommand}" />
          <Button Content="Lend" Command="{Binding LendCommand}" />
          <DataGrid ItemsSource="{Binding Shown}" SelectedItem="{Binding Selected}" IsReadOnly="True" AutoGenerateColumns="False" Width="300" Height="300" HorizontalAlignment="Left">
            <DataGrid.Columns>
              <DataGridTextColumn Header="Kit" Binding="{Binding Kit}" Width="150" x:DataType="m:LabRental" />
              <DataGridTextColumn Header="Back" Binding="{Binding Due}" Width="100" x:DataType="m:LabRental" />
            </DataGrid.Columns>
          </DataGrid>
        </StackPanel>
        """;

    [Fact]
    [Trait("AC", "ITEMS-386")]
    public async Task AClickOnASortableHeaderSelectsTheGridsCurrentRowAsync()
    {
        LabHires? last = null;
        await using var app = await PageServer.StartServedAsync(fixture, PageServer.Page("/hires", "Hired", _ => last = new LabHires()));
        await using var browser = await DataGridTests.LaunchAsync();
        var tab = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 600, Height = 600 } });
        async Task PostedAsync(Func<Task> act)
        {
            var posted = tab.WaitForResponseAsync(response => response.Request.Method == "POST");
            await act();
            await posted.WaitAsync(TestContext.Current.CancellationToken);
            await tab.WaitForFunctionAsync("() => !document.querySelector('form').hasAttribute('aria-busy')");
        }

        Task<string> ChosenAsync() => tab.EvaluateAsync<string>("() => [...document.querySelectorAll('tbody tr')].filter(r => r.cells[0].querySelector('input')?.checked).map(r => r.cells[1].textContent).join() || 'none'");
        await tab.GotoAsync(PageServer.Address(app) + "/hires");
        await PostedAsync(() => tab.ClickAsync("thead th:nth-child(2)"));
        var first = (await ChosenAsync(), last!.Selected?.Kit, await tab.EvaluateAsync<bool>("() => document.activeElement.matches('[data-aioros-grid]')"),
            await tab.EvaluateAsync<string>("() => [...document.querySelectorAll('tbody tr')].map(r => r.cells[1].textContent).join()"));

        await tab.GotoAsync(PageServer.Address(app) + "/hires");
        await PostedAsync(() => tab.Locator("tbody tr", new() { HasText = "Burton" }).Locator("td:nth-child(2)").ClickAsync());
        await tab.ClickAsync("thead th:nth-child(1)");
        var kept = await ChosenAsync();
        await PostedAsync(() => tab.GetByRole(AriaRole.Button, new() { Name = "Deselect" }).ClickAsync());
        await tab.ClickAsync("thead th:nth-child(1)");
        var cleared = (await ChosenAsync(), last.Selected);

        await tab.GotoAsync(PageServer.Address(app) + "/hires");
        await PostedAsync(() => tab.GetByRole(AriaRole.Button, new() { Name = "Refill" }).ClickAsync());
        await tab.ClickAsync("thead th:nth-child(1)");
        var refilled = (await ChosenAsync(), last.Selected);

        Assert.Equal(("Rossignol", "Rossignol", true, "Burton,Rossignol,Salomon,Smith helmet,Atomic,Head"), first);
        Assert.Equal("Burton", kept);
        Assert.Equal(("none", (LabRental?)null), cleared);
        Assert.Equal(("none", (LabRental?)null), refilled);
    }

    [Fact]
    [Trait("AC", "ITEMS-387")]
    public async Task RowsAPostClearsAndRefillsUnderASortTakeThePlacesAvaloniasViewInsertsThemAtAsync()
    {
        var page = await fixture.CompileAsync(Body, LabHires.Overdue());
        var html = EngineFixture.Body(page, LabHires.Overdue());
        string Pressed(string label) => Regex.Match(html, "name=\"_btn\" value=\"([^\"]+)\"[^>]*>(?:<[^>]+>)*" + label + "<").Groups[1].Value;
        static string? Mark(string answer) => Regex.Match(answer, "data-aioros-reset=\"(\\d+)\"") is { Success: true } found ? found.Groups[1].Value : null;
        async Task<string?> EngineAsync(LabHires model, string label)
        {
            PostClock.Watch();
            var outcome = await fixture.PostAsync(Body, model, ("_btn", Pressed(label)));
            return Mark(EngineFixture.Body(outcome.Page!, model));
        }

        async Task<(string? Mark, string Answer)> PlannedAsync(LabHires model, string label)
        {
            PostClock.Watch();
            var shape = Regex.Match(EngineFixture.Body(page, model), "name=\"_shape\" value=\"([^\"]*)\"").Groups[1].Value;
            Assert.Equal(PostStatus.Rendered, await PlanForms.ApplyAsync(page.Plan, [model], ImmutableDictionary<string, string>.Empty.Add("_btn", Pressed(label)).Add("_shape", shape), new Plans.AdapterSlotResolver()));
            var answer = EngineFixture.Body(page, model);
            return (Mark(answer), answer);
        }

        var marks = (await EngineAsync(LabHires.Overdue(), "Refill"), await EngineAsync(new LabHires(), "Lend"), (await PlannedAsync(LabHires.Overdue(), "Refill")).Mark, (await PlannedAsync(new LabHires(), "Lend")).Mark);
        var refill = (await PlannedAsync(LabHires.Overdue(), "Refill")).Answer;
        var lent = (await PlannedAsync(new LabHires(), "Lend")).Answer;
        static string Desktop(Action<System.Collections.ObjectModel.ObservableCollection<LabRental>> change, IEnumerable<LabRental> seed)
        {
            var hires = new System.Collections.ObjectModel.ObservableCollection<LabRental>(seed);
            var view = new global::Avalonia.Collections.DataGridCollectionView(hires);
            view.SortDescriptions.Add(global::Avalonia.Collections.DataGridSortDescription.FromPath(nameof(LabRental.Due)));
            change(hires);
            return string.Join(',', view.Cast<LabRental>().Select(static hire => hire.Kit));
        }

        var desktop = (Desktop(hires => { hires.Clear(); LabHires.All.ToList().ForEach(hires.Add); }, [LabHires.All[2]]), Desktop(hires => hires.Add(new("Elan snowblades", 0)), LabHires.All));
        async Task<string> WebAsync(LabHires before, string answer)
        {
            await using var browser = await DataGridTests.LaunchAsync();
            var tab = await BrowserLayout.ShowAsync(browser.Browser, page, EngineFixture.Body(page, before), new() { ViewportSize = new() { Width = 400, Height = 400 } });
            var script = System.Text.Encoding.UTF8.GetString(Aioros.Targets.Ssr.Documents.SortScript.Bytes.Span);
            await tab.EvaluateAsync("async s => { window.sorting = await import(URL.createObjectURL(new Blob([s], { type: 'text/javascript' }))); }", script);
            await tab.ClickAsync("thead th:nth-child(2)");
            await tab.WaitForFunctionAsync("() => document.querySelector('th[aria-sort=ascending]')");
            return await tab.EvaluateAsync<string>("""
                html => { const t = document.createElement('template'); t.innerHTML = html; const table = document.querySelector('table'), body = table.tBodies[0], made = t.content.querySelector('table');
                  made.hasAttribute('data-aioros-reset') && table.setAttribute('data-aioros-reset', made.getAttribute('data-aioros-reset'));
                  body.replaceChildren(...made.tBodies[0].children); window.sorting.default.i();
                  return [...body.rows].map(r => r.cells[1].textContent).join(); }
                """, answer);
        }

        var web = (await WebAsync(LabHires.Overdue(), refill), await WebAsync(new LabHires(), lent));

        Assert.Equal(("0", (string?)null, "0", (string?)null), marks);
        Assert.Equal(("Burton,Rossignol,Smith helmet,Salomon,Atomic,Head", "Burton,Rossignol,Elan snowblades,Salomon,Smith helmet,Atomic,Head"), desktop);
        Assert.Equal(desktop, web);
    }
}
