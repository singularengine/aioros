using System.Collections.Immutable;
using System.Net;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Playwright;

namespace Aioros.Avalonia.Tests.Controls;

public sealed partial class LongListTests(EngineFixture fixture)
{
    private const string Lists = """
        <StackPanel>
          <TextBlock Text="{Binding Added}" />
          <ListBox ItemsSource="{Binding Few}">
            <ListBox.ItemTemplate>
              <DataTemplate x:DataType="m:ShelfRow"><TextBlock Text="{Binding Name}" /></DataTemplate>
            </ListBox.ItemTemplate>
          </ListBox>
          <ListBox ItemsSource="{Binding Rows}">
            <ListBox.ItemTemplate>
              <DataTemplate x:DataType="m:ShelfRow">
                <Button Content="{Binding Name}" Command="{Binding $parent[UserControl].((m:LongShelf)DataContext).AddCommand}" CommandParameter="{Binding}" />
              </DataTemplate>
            </ListBox.ItemTemplate>
          </ListBox>
        </StackPanel>
        """;

    [Fact]
    [Trait("AC", "ITEMS-155")]
    public async Task ALongListBoxIsWrittenInAWindowAsync()
    {
        var first = await fixture.HtmlAsync(Lists, new LongShelf());
        ListWindows.Use(200);
        var wider = await fixture.HtmlAsync(Lists, new LongShelf());
        var planned = await fixture.PlansLikeAvaloniaAsync(Lists, new LongShelf());
        ListWindows.Use(500_000);
        var whole = await fixture.HtmlAsync(Lists, new LongShelf());
        ListWindows.Chosen = null;

        Assert.Equal(100, Regex.Count(first, ">Row \\d+<"));
        Assert.Equal(40, Regex.Count(first, ">Few \\d+<"));
        Assert.Contains("<input type=\"hidden\" name=\"_win\" value=\"100\"><div data-aioros-more=\"200\" aria-hidden=\"true\"></div>", first, StringComparison.Ordinal);
        Assert.Equal(1, Regex.Count(first, "name=\"_win\""));
        Assert.Equal(200, Regex.Count(wider, ">Row \\d+<"));
        Assert.Contains("<input type=\"hidden\" name=\"_win\" value=\"200\"><div data-aioros-more=\"300\" aria-hidden=\"true\"></div>", wider, StringComparison.Ordinal);
        Assert.True(planned.Reusable, planned.Failure);
        Assert.Equal(250, Regex.Count(whole, ">Row \\d+<"));
        Assert.DoesNotContain("data-aioros-more", whole, StringComparison.Ordinal);

        var model = new LongShelf();
        await using var app = await PageServer.StartPlannedAsync(fixture, fixture.Engine, PageServer.Page("/shelf", "LongShelf", _ => model));
        using var client = app.GetTestClient();
        var page = await client.GetStringAsync(new Uri("/shelf", UriKind.Relative), TestContext.Current.CancellationToken);
        var grown = await PostAsync(client, PressedForms.Press(page, "Row 1").Remove(PlanForms.ButtonField).SetItem(ListWindows.More, "200"));
        var pressed = await PostAsync(client, PressedForms.Press(grown, "Row 150"));
        var asked = await PostAsync(client, PressedForms.Press(page, "Row 1").Remove(PlanForms.ButtonField).SetItem(ListWindows.More, "500000"));

        Assert.Equal(100, Regex.Count(page, ">Row \\d+<"));
        Assert.Equal(200, Regex.Count(grown, ">Row \\d+<"));
        Assert.Contains("added Row 150", pressed, StringComparison.Ordinal);
        Assert.Equal(250, Regex.Count(asked, ">Row \\d+<"));
    }

    [Fact]
    [Trait("AC", "ITEMS-156")]
    public async Task TheBrowserAsksForMoreOfALongListAsTheVisitorScrollsAsync()
    {
        var model = new LongShelf();
        await using var app = await PageServer.StartServedAsync(fixture, PageServer.Page("/shelf", "LongShelf", _ => model));
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { ExecutablePath = Environment.GetEnvironmentVariable("AIOROS_CHROMIUM") ?? "/usr/bin/chromium", Args = ["--no-sandbox"] });
        var tab = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 800, Height = 900 } });
        var windows = new List<string>();
        tab.Request += (_, request) =>
        {
            if (request.Method == "POST" && WebUtility.UrlDecode(request.PostData ?? string.Empty).Split('&').FirstOrDefault(static field => field.StartsWith("_more=", StringComparison.Ordinal)) is { } window && !request.PostData!.Contains("_btn=", StringComparison.Ordinal))
            {
                windows.Add(window[6..]);
            }
        };
        const string Rows = "() => [...document.querySelectorAll('button')].filter(b => /^Row \\d+$/.test(b.textContent.trim())).length";
        const string Idle = "() => !document.querySelector('form[aria-busy=\"true\"]')";

        await tab.GotoAsync(PageServer.Address(app) + "/shelf");
        var written = await tab.EvaluateAsync<int>(Rows);
        var first = await tab.Locator("button", new() { HasTextString = "Row 1" }).First.ElementHandleAsync();
        await tab.Locator("button", new() { HasTextString = "Row 100" }).ScrollIntoViewIfNeededAsync();
        await tab.WaitForFunctionAsync("() => (" + Rows + ")() >= 200");
        await tab.WaitForFunctionAsync(Idle);
        await tab.Locator("button", new() { HasTextString = "Row 200" }).ScrollIntoViewIfNeededAsync();
        await tab.WaitForFunctionAsync("() => (" + Rows + ")() === 250 && !document.querySelector('[data-aioros-more]')");
        await tab.WaitForFunctionAsync(Idle);
        var kept = await first.EvaluateAsync<bool>("e => e.isConnected");
        await tab.Locator("button", new() { HasTextString = "Row 230" }).ClickAsync();
        await tab.WaitForFunctionAsync("() => document.body.textContent.includes('added Row 230')");

        Assert.Equal(100, written);
        Assert.Equal(["200", "300"], windows);
        Assert.True(kept);
        Assert.Equal("added Row 230", model.Added);
    }

    [Fact]
    [Trait("AC", "ITEMS-157")]
    public async Task AnItemsRepeaterIsWrittenAsItsLayoutLaysItOutAsync()
    {
        const string Body = """
            <StackPanel Width="430" HorizontalAlignment="Left">
              <ItemsRepeater ItemsSource="{Binding Rows}">
                <ItemsRepeater.Layout><UniformGridLayout MinItemWidth="100" MinItemHeight="50" MinColumnSpacing="8" MinRowSpacing="8" ItemsStretch="Fill" /></ItemsRepeater.Layout>
                <ItemsRepeater.ItemTemplate>
                  <DataTemplate x:DataType="m:ShelfRow"><Border Classes="tile" Height="50" Background="#ddd"><TextBlock Text="{Binding Name}" /></Border></DataTemplate>
                </ItemsRepeater.ItemTemplate>
              </ItemsRepeater>
              <ItemsRepeater ItemsSource="{Binding Few}">
                <ItemsRepeater.Layout><StackLayout Spacing="4" /></ItemsRepeater.Layout>
                <ItemsRepeater.ItemTemplate>
                  <DataTemplate x:DataType="m:ShelfRow"><TextBlock Classes="few" Text="{Binding Name}" Height="20" /></DataTemplate>
                </ItemsRepeater.ItemTemplate>
              </ItemsRepeater>
            </StackPanel>
            """;
        var planned = await fixture.PlansLikeAvaloniaAsync(Body, new LongShelf());
        var html = await fixture.HtmlAsync(Body, new LongShelf());
        var page = await fixture.CompileAsync(Body, new LongShelf());
        var laid = await BrowserLayout.EvaluateAsync(page, EngineFixture.Body(page, new LongShelf()), 800, 600, """
            () => {
              const tiles = [...document.querySelectorAll('[role=listitem]')].filter(i => /^Row /.test(i.textContent.trim())).map(i => i.firstElementChild.getBoundingClientRect());
              const few = [...document.querySelectorAll('[role=listitem]')].filter(i => /^Few /.test(i.textContent.trim())).map(i => i.firstElementChild.getBoundingClientRect());
              return [tiles[0].width, tiles[5].x - tiles[0].x, tiles[5].y - tiles[0].y, new Set(tiles.slice(0, 8).map(t => t.y)).size, few[1].y - few[0].bottom].join(' ');
            }
            """);

        Assert.True(planned.Reusable, planned.Failure);
        Assert.Equal(100, Regex.Count(html, ">Row \\d+<"));
        Assert.Equal(40, Regex.Count(html, ">Few \\d+<"));
        Assert.Contains("<div data-aioros-more=\"200\" aria-hidden=\"true\"></div>", html, StringComparison.Ordinal);
        Assert.Equal("101.5 109.5 58 2 4", laid);
    }

    [Fact]
    [Trait("AC", "ITEMS-164")]
    public async Task AListBoxACommandFillsIsWrittenInAWindowAsync()
    {
        FilledShelf? model = null;
        await using var app = await PageServer.StartAsync(fixture, PageServer.Page("/shelf", "FilledShelf", _ => model ??= new FilledShelf()));
        using var client = app.GetTestClient();
        var page = await client.GetStringAsync(new Uri("/shelf", UriKind.Relative), TestContext.Current.CancellationToken);
        var emptied = await PostAsync(client, PressedForms.Press(page, "Empty"));
        var filled = await PostAsync(client, PressedForms.Press(emptied, "Fill"));
        var again = await PostAsync(client, PressedForms.Press(filled, "Fill"));

        Assert.Equal(0, Regex.Count(page, ">Row \\d+<"));
        Assert.Equal(0, Regex.Count(emptied, ">Row \\d+<"));
        Assert.Equal((100, 1), (Regex.Count(filled, ">Row \\d+<"), Regex.Count(filled, "data-aioros-more=\"200\"")));
        Assert.Equal((100, 1), (Regex.Count(again, ">Row \\d+<"), Regex.Count(again, "data-aioros-more=\"200\"")));
        Assert.InRange(model!.Reads, 100, 400);
    }

    private static async Task<string> PostAsync(HttpClient client, ImmutableDictionary<string, string> form)
    {
        using var content = new FormUrlEncodedContent(form);
        using var answer = await client.PostAsync(new Uri("/shelf", UriKind.Relative), content, TestContext.Current.CancellationToken);
        var text = await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(answer.StatusCode == HttpStatusCode.OK, answer.StatusCode + " " + string.Join(",", form.Keys));
        return text;
    }
}
