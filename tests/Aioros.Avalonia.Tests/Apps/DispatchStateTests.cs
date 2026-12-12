using System.Collections.Immutable;
using System.Net;
using System.Reflection;
using Aioros.Avalonia.Hosting;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Dispatch.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Avalonia.Tests.Apps;

public sealed class DispatchStateTests(EngineFixture fixture)
{
    private static readonly Assembly App = Assembly.Load("Dispatch");

    private static readonly XamlSources Sources = new(App);

    private static ImmutableArray<PageDefinition> Pages { get; } =
        (ImmutableArray<PageDefinition>)App.GetType("Aioros.Generated.AiorosPages")!.GetProperty("All")!.GetValue(null)!;

    private static ImmutableDictionary<string, Walk> Walks { get; } = new Dictionary<string, Walk>
    {
        ["inventory"] = new("/inventory",
            ["Pumps", "Low", "Show as list", "Next suppliers", "Next restocks", "SKU-019", "Check SKU-019", "Stock tab", "View photo"],
            ["Group by category", "Page 2 of 4", "Page 2 of 4", "Uncheck SKU-019", "1 checked", "SKU-019 · Part 019", "on hand (Low)", "Photo of the selected part"]),
        ["orders"] = new("/orders",
            ["Scheduled", "Raise priority", "Placed this week", "Order 1013", "Mark 1013", "Cancel marked"],
            ["Priority Normal and up", "Placed from 2026-11-24", "Order 1013 for", "1 marked", "Cancel the marked orders?"]),
        ["order"] = new("/orders/1001",
            ["Timeline tab", "Newest first", "Next events", "Add note"],
            ["Oldest first", "Page 2 of 3", "New note"]),
        ["overview"] = new("/",
            ["Quarter", "East", "Show all activity", "Read announcement"],
            ["last quarter", "Show less activity", "winter schedule"]),
        ["reports"] = new("/reports",
            ["Quarter report", "Group by region", "Skip weekends", "Pick a day", "Export report", "PDF"],
            ["Period: Quarter", "Show days", "Include weekends", "Day 2026-11-27", "Format: Pdf"]),
        ["technicians"] = new("/technicians",
            ["Next skill", "Show off duty", "Early starters", "Dee", "Pin Dee", "Week view", "Assign an order"],
            ["Skill: Appliances", "Hide off duty", "Starts before 08:30", "Unpin Dee", "This week", "Order number"]),
    }.ToImmutableDictionary();

    public static TheoryData<string> Modules { get; } = [.. Walks.Keys.Order(StringComparer.Ordinal)];

    [Theory]
    [MemberData(nameof(Modules))]
    [Trait("AC", "ENGINE-520")]
    public async Task APagesKeptStateSurvivesStatelessEnginePostsAsync(string module)
    {
        var walk = Walks[module];
        var engine = new Posts(new AvaloniaPageEngine(fixture.Host, Sources), commands: true);
        await using var app = await PageServer.StartAppAsync(fixture, engine, planned: false, Services, Pages);

        var html = await WalkAsync(app, walk);

        Assert.Equal(walk.Presses.Length, engine.Count);
        Assert.All(walk.Shows, shown => Assert.Contains(shown, WebUtility.HtmlDecode(html), StringComparison.Ordinal));
        Assert.Matches("<input type=\"hidden\" name=\"_k\" value=\"[^\"]+\">", html);
        Assert.DoesNotContain("name=\"_s0\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Modules))]
    [Trait("AC", "ENGINE-521")]
    public async Task APagesKeptStateSurvivesStatelessPlannedPostsAsync(string module)
    {
        var walk = Walks[module];
        var engine = new Posts(new AvaloniaPageEngine(fixture.Host, Sources), commands: false);
        await using var app = await PageServer.StartAppAsync(fixture, engine, planned: true, Services, Pages);

        var html = await WalkAsync(app, walk);

        Assert.Equal(0, engine.Count);
        Assert.All(walk.Shows, shown => Assert.Contains(shown, WebUtility.HtmlDecode(html), StringComparison.Ordinal));
    }

    private static void Services(IServiceCollection services) =>
        services.AddSingleton<IInventorySource, InMemoryInventory>()
            .AddSingleton<IOrderSource, InMemoryOrders>()
            .AddSingleton<ITechnicianSource, InMemoryTechnicians>()
            .AddSingleton<IReportSource, InMemoryReports>()
            .AddSingleton<IOverviewSource, InMemoryOverview>();

    private static async Task<string> WalkAsync(WebApplication app, Walk walk)
    {
        using var client = app.GetTestClient();
        var route = new Uri(walk.Route, UriKind.Relative);
        var html = await client.GetStringAsync(route, TestContext.Current.CancellationToken);
        Assert.DoesNotContain("name=\"_k\"", html, StringComparison.Ordinal);
        foreach (var press in walk.Presses)
        {
            using var content = new FormUrlEncodedContent(PressedForms.Press(html, press));
            using var answer = await client.PostAsync(route, content, TestContext.Current.CancellationToken);
            PressedForms.Remember(answer, client);
            html = await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.True(answer.StatusCode == HttpStatusCode.OK, $"{press}: {(int)answer.StatusCode}");
        }

        return html;
    }

    private sealed record Walk(string Route, ImmutableArray<string> Presses, ImmutableArray<string> Shows);

    /// <summary>The engine with a count of the posts it answered, running commands or leaving them to the plan.</summary>
    private sealed class Posts(IPageEngine inner, bool commands) : IPageEngine
    {
        private int _count;

        public int Count => Volatile.Read(ref _count);

        public bool OwnsCommands => commands;

        public bool RunsCommands => commands;

        public ValueTask<CompiledPage> RenderAsync(PageDefinition page, ImmutableArray<object?> models, string theme, CancellationToken cancellationToken) =>
            inner.RenderAsync(page, models, theme, cancellationToken);

        public ValueTask<CompiledPage> AnswerAsync(PageDefinition page, ImmutableArray<object?> models, string theme, CancellationToken cancellationToken) =>
            inner.AnswerAsync(page, models, theme, cancellationToken);

        public ValueTask<PostOutcome> PostAsync(PageDefinition page, ImmutableArray<object?> models, ImmutableDictionary<string, string> form, ImmutableArray<PostedFile> files, string theme, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _count);
            return inner.PostAsync(page, models, form, files, theme, cancellationToken);
        }

        public ValueTask<PostOutcome> PostAsync(PageDefinition page, ImmutableArray<object?> models, ImmutableDictionary<string, string> form, ImmutableArray<PostedFile> files, string theme, bool planAnswers, Func<bool> leaves, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _count);
            return inner.PostAsync(page, models, form, files, theme, planAnswers, leaves, cancellationToken);
        }
    }
}
