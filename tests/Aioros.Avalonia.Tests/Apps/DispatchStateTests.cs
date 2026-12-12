using System.Collections.Immutable;
using System.Net;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Plans;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Runtime.Rendering;
using Dispatch.Data;
using Dispatch.Modules.Inventory;
using Dispatch.Modules.Orders;
using Dispatch.Modules.Overview;
using Dispatch.Modules.Reports;
using Dispatch.Modules.Technicians;

namespace Aioros.Avalonia.Tests.Apps;

public sealed partial class DispatchStateTests(EngineFixture fixture)
{
    private static readonly InMemoryInventory Inventory = new();
    private static readonly InMemoryOrders Orders = new();
    private static readonly InMemoryOverview Overview = new();
    private static readonly InMemoryReports Reports = new();
    private static readonly InMemoryTechnicians Technicians = new();

    private static ImmutableDictionary<string, Walk> Walks { get; } = new Dictionary<string, Walk>
    {
        ["inventory"] = new("inventory/Page.axaml", static async () => new InventoryViewModel(await Inventory.LoadAsync(CancellationToken.None), Inventory),
            ["Pumps", "Low", "Show as list", "Next suppliers", "Next restocks", "SKU-019", "Check SKU-019", "Stock tab", "View photo"],
            ["Group by category", "Page 2 of 4", "Page 2 of 4", "Uncheck SKU-019", "1 checked", "SKU-019 · Part 019", "on hand (Low)", "Photo of the selected part"]),
        ["orders"] = new("orders/Page.axaml", static async () => new OrdersViewModel(await Orders.ListAsync(CancellationToken.None), Orders),
            ["Scheduled", "Raise priority", "Placed this week", "Order 1013", "Mark 1013", "Cancel marked"],
            ["Priority Normal and up", "Placed from 2026-11-24", "Order 1013 for", "1 marked", "Cancel the marked orders?"]),
        ["order"] = new("orders/[id]/Page.axaml", static async () => new OrderDetailViewModel(new OrderDetailData((await Orders.FindAsync(1001, CancellationToken.None))!, await Orders.TimelineAsync(1001, CancellationToken.None)), Orders),
            ["Timeline tab", "Newest first", "Next events", "Add note"],
            ["Oldest first", "Page 2 of 3", "New note"]),
        ["overview"] = new("Page.axaml", static async () => new OverviewViewModel(await Overview.LoadAsync(CancellationToken.None)),
            ["Quarter", "East", "Show all activity", "Read announcement"],
            ["last quarter", "Show less activity", "winter schedule"]),
        ["reports"] = new("reports/Page.axaml", static async () => new ReportsViewModel(await Reports.RowsAsync(CancellationToken.None)),
            ["Quarter report", "Group by region", "Skip weekends", "Pick a day", "Export report", "PDF"],
            ["Period: Quarter", "Show days", "Include weekends", "Day 2026-11-27", "Format: Pdf"]),
        ["technicians"] = new("technicians/Page.axaml", static async () => new TechniciansViewModel(new TechniciansData(await Technicians.ListAsync(CancellationToken.None), await Technicians.ShiftsAsync(CancellationToken.None)), Technicians),
            ["Next skill", "Show off duty", "Early starters", "Dee", "Pin Dee", "Week view", "Assign an order"],
            ["Skill: Appliances", "Hide off duty", "Starts before 08:30", "Unpin Dee", "This week", "Order number"]),
    }.ToImmutableDictionary();

    public static TheoryData<string> Modules { get; } = [.. Walks.Keys.Order(StringComparer.Ordinal)];

    [Theory]
    [MemberData(nameof(Modules))]
    [Trait("AC", "ENGINE-520")]
    public async Task AModulesHandWrittenStateSurvivesStatelessEnginePostsAsync(string module)
    {
        var walk = Walks[module];
        var xaml = await XamlAsync(walk);
        var html = EngineFixture.Body(await fixture.Engine.RenderXamlAsync(xaml, [await walk.Model()], "light", TestContext.Current.CancellationToken), await walk.Model());

        foreach (var press in walk.Presses)
        {
            var posted = await fixture.Engine.PostXamlAsync(xaml, [await walk.Model()], Form(html, press), [], "light", TestContext.Current.CancellationToken);
            Assert.Equal(PostStatus.Rendered, posted.Status);
            html = EngineFixture.Body(posted.Page!);
        }

        Assert.All(walk.Shows, shown => Assert.Contains(shown, WebUtility.HtmlDecode(html), StringComparison.Ordinal));
        Assert.Matches("<input type=\"hidden\" name=\"_s0\" value=\"[^\"]+\">", html);
    }

    [Theory]
    [MemberData(nameof(Modules))]
    [Trait("AC", "ENGINE-521")]
    public async Task AModulesHandWrittenStateSurvivesStatelessPlannedPostsAsync(string module)
    {
        var walk = Walks[module];
        var first = await walk.Model();
        var page = await fixture.Engine.RenderXamlAsync(await XamlAsync(walk), [first], "light", TestContext.Current.CancellationToken);
        var html = EngineFixture.Body(page, first);

        foreach (var press in walk.Presses)
        {
            var model = await walk.Model();
            Assert.Equal(PostStatus.Rendered, await PlanForms.ApplyAsync(page.Plan, [model], Form(html, press), new AdapterSlotResolver()));
            html = EngineFixture.Body(page, model);
        }

        Assert.True(page.Reusable, page.Failure);
        Assert.All(walk.Shows, shown => Assert.Contains(shown, WebUtility.HtmlDecode(html), StringComparison.Ordinal));
    }

    private static async Task<string> XamlAsync(Walk walk) =>
        await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Dispatch", walk.Page), TestContext.Current.CancellationToken);

    private static ImmutableDictionary<string, string> Form(string html, string press)
    {
        var form = Inputs().Matches(html).Select(static input => input.Value)
            .Where(static input => Named().Match(input).Groups[1].Value is { Length: > 0 } name && name != PlanForms.ButtonField && !Unchecked().IsMatch(input))
            .GroupBy(static input => Named().Match(input).Groups[1].Value, StringComparer.Ordinal)
            .ToImmutableDictionary(static group => group.Key, static group => WebUtility.HtmlDecode(Valued().Match(group.First()).Groups[1].Value), StringComparer.Ordinal);
        var button = Buttons().Matches(html).FirstOrDefault(match => WebUtility.HtmlDecode(Tags().Replace(match.Groups["content"].Value, string.Empty)).Trim() == press);
        Assert.True(button is not null, $"no button {press}");
        return form.SetItem(PlanForms.ButtonField, WebUtility.HtmlDecode(button.Groups["value"].Value));
    }

    private sealed record Walk(string Page, Func<ValueTask<object>> Model, ImmutableArray<string> Presses, ImmutableArray<string> Shows);

    [GeneratedRegex("<input\\b[^>]*>")]
    private static partial Regex Inputs();

    [GeneratedRegex("\\bname=\"([^\"]*)\"")]
    private static partial Regex Named();

    [GeneratedRegex("\\bvalue=\"([^\"]*)\"")]
    private static partial Regex Valued();

    [GeneratedRegex("type=\"(?:checkbox|radio)\"(?![^>]*\\bchecked)")]
    private static partial Regex Unchecked();

    [GeneratedRegex("<button\\b[^>]*?name=\"_btn\"[^>]*?value=\"(?<value>[^\"]*)\"[^>]*>(?<content>.*?)</button>", RegexOptions.Singleline)]
    private static partial Regex Buttons();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tags();
}
