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

    private static async Task<string> PostAsync(HttpClient client, ImmutableDictionary<string, string> form)
    {
        using var content = new FormUrlEncodedContent(form);
        using var answer = await client.PostAsync(new Uri("/shelf", UriKind.Relative), content, TestContext.Current.CancellationToken);
        var text = await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(answer.StatusCode == HttpStatusCode.OK, answer.StatusCode + " " + string.Join(",", form.Keys));
        return text;
    }
}
