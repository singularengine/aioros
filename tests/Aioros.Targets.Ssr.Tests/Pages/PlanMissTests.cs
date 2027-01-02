using System.Diagnostics.Metrics;
using System.Text;
using Aioros.Pages;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Pages;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Aioros.Targets.Ssr.Tests.Pages;

public sealed class PlanMissTests
{
    private static RenderPlan Learned { get; } = new(
        [],
        [new LiteralNode("<p>"), new ValueNode(model => (model as Model)?.Title is "Known" or "Saved" ? "learned" : throw new PlanMissException("an unknown title") { At = new SourcePosition("Pages/inbox/Page.axaml", 4, 8) }), new LiteralNode("</p>"), new IdNode { Field = new SlotSpec("text") }],
        []);

    private static RenderPlan Engine { get; } = new([], [new LiteralNode("<p>engine "), new ValueNode(model => (model as Model)?.Title), new LiteralNode("</p>")], []);

    [Fact]
    [Trait("AC", "SSR-152")]
    public async Task PagesTheirPlanCannotWriteAreRenderedByTheEngineAsync()
    {
        var site = new Site(fields: new FakeFields());
        site.Engine.PlanFor = _ => site.Engine.Renders.Count == 1 ? Learned : Engine;
        var known = Site.Http();
        var unknown = Site.Http();
        var dynamics = Site.Http();
        dynamics.Request.Headers[PageHandler.PlanHeader] = FakeEngine.Fingerprint(Learned);
        var posted = Posted("f0=Posted");
        var again = Site.Http();

        await site.Handler.GetAsync(known, Site.Page(() => new Model("Known")));
        await site.Handler.GetAsync(unknown, Site.Page(() => new Model("Other")));
        await site.Handler.GetAsync(dynamics, Site.Page(() => new Model("Other")));
        await site.Handler.PostAsync(posted, Site.Page(() => new Model("Other")));
        var renders = site.Engine.Renders.Count;
        await site.Handler.GetAsync(again, Site.Page(() => new Model("Known")));

        Assert.Contains("<p>learned</p>", Site.Body(known), StringComparison.Ordinal);
        Assert.Equal(200, unknown.Response.StatusCode);
        Assert.Contains("<p>engine Other</p>", Site.Body(unknown), StringComparison.Ordinal);
        Assert.Equal("text/html; charset=utf-8", dynamics.Response.ContentType);
        Assert.Contains("<p>engine Other</p>", Site.Body(dynamics), StringComparison.Ordinal);
        Assert.Equal("Posted", site.Engine.Posted?["f0"]);
        Assert.Contains("<p>learned</p>", Site.Body(again), StringComparison.Ordinal);
        Assert.Equal(renders, site.Engine.Renders.Count);
        Assert.Equal(2, site.Engine.Answers);
    }

    [Fact]
    [Trait("AC", "SSR-445")]
    public async Task ARequestTheEngineAnswersBecauseItsPlanMissedIsObservableAsync()
    {
        var site = new Site(fields: new FakeFields());
        site.Engine.PlanFor = _ => site.Engine.Renders.Count == 1 ? Learned : Engine;
        var logs = new RecordedLogs();
        var services = new ServiceCollection().AddLogging(logging => logging.AddProvider(logs)).AddAiorosPages(new SsrOptions()).BuildServiceProvider();
        var factory = services.GetRequiredService<IMeterFactory>();
        List<(long Value, Dictionary<string, object?> Tags)> counted = [];
        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, listening) =>
            {
                if (instrument.Meter.Scope == factory && instrument.Meter.Name == PlanMisses.MeterName && instrument.Name == PlanMisses.CounterName)
                {
                    listening.EnableMeasurementEvents(instrument);
                }
            },
        };
        listener.SetMeasurementEventCallback<long>((_, value, tags, _) => counted.Add((value, tags.ToArray().ToDictionary(tag => tag.Key, tag => tag.Value))));
        listener.Start();

        foreach (var title in (string[])["Known", "Other", "Known"])
        {
            var http = Site.Http();
            http.RequestServices = services;
            await site.Handler.GetAsync(http, Site.Page(() => new Model(title)));
        }

        var (value, tags) = Assert.Single(counted, measured => PlanMisses.PlanMiss.Equals(measured.Tags[PlanMisses.ReasonTag]));
        Assert.Equal(1, value);
        Assert.Equal("/inbox", tags[PlanMisses.RouteTag]);
        Assert.Equal("page", tags[PlanMisses.AnswerTag]);
        var warning = Assert.Single(logs.Entries, entry => entry.Category == "Aioros.Pages.PlanMisses");
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal("Pages/inbox/Page.axaml(4,8): /inbox is answered by the engine (page): an unknown title", warning.Message);
    }

    [Fact]
    [Trait("AC", "SSR-948")]
    public async Task APostWhoseStateThePlanCannotRestoreIsAWarningNamingTheControlAsync()
    {
        var logs = new RecordedLogs();
        var services = new ServiceCollection().AddLogging(logging => logging.AddProvider(logs)).AddAiorosPages(new SsrOptions()).BuildServiceProvider();
        var site = new Site(fields: new FakeFields());
        site.Engine.Plan = new RenderPlan([], [new LiteralNode("<p>"), new StateValueNode("_s0", [new LiteralNode("open")]) { At = new SourcePosition("Pages/inbox/Page.axaml", 35, 8) }, new LiteralNode("</p>")], []);

        await site.Handler.GetAsync(With(Site.Http(), services), Site.Page(() => new Model()));
        await site.Handler.PostAsync(With(Posted("_s0=closed"), services), Site.Page(() => new Model()));

        var warning = Assert.Single(logs.Entries, entry => entry.Category == "Aioros.Pages.PlanMisses" && entry.Level >= LogLevel.Warning);
        Assert.Equal((LogLevel.Warning, "/inbox is answered by the engine (post, unrestored-state): travelling states it cannot restore: _s0 (Pages/inbox/Page.axaml(35,8))"), (warning.Level, warning.Message));
    }

    [Fact]
    [Trait("AC", "SSR-513")]
    public async Task APageThatCannotKeepItsPlanIsAWarningInTheLogOnceAsync()
    {
        var logs = new RecordedLogs();
        var services = new ServiceCollection().AddLogging(logging => logging.AddProvider(logs)).AddAiorosPages(new SsrOptions()).BuildServiceProvider();
        var unkept = new Site { Engine = { Reusable = false, Failure = "the plan's style sheet lacks \".k1{}\"", FailureAt = new SourcePosition("Pages/lab/Page.axaml", 12, 6) } };
        var kept = new Site();
        foreach (var site in (Site[])[unkept, kept])
        {
            for (var round = 0; round < 3; round++)
            {
                var http = Site.Http();
                http.RequestServices = services;
                await site.Handler.GetAsync(http, Site.Page(() => new Model()));
            }
        }

        var warning = Assert.Single(logs.Entries, entry => entry.Category == "Aioros.Pages.PlanMisses" && entry.Level >= LogLevel.Warning);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal("Pages/lab/Page.axaml(12,6): /inbox cannot keep a plan, so the engine renders every request of it: the plan's style sheet lacks \".k1{}\"", warning.Message);
        Assert.Equal(3, unkept.Engine.Renders.Count);
    }

    [Fact]
    [Trait("AC", "SSR-480")]
    public async Task EveryRequestTheEngineAnswersRecordsWhyItLeftThePlanAsync()
    {
        var logs = new RecordedLogs();
        var services = new ServiceCollection().AddLogging(logging => logging.AddProvider(logs).SetMinimumLevel(LogLevel.Debug)).AddAiorosPages(new SsrOptions()).BuildServiceProvider();
        var reasons = new List<string>();
        using var listener = Listen(services.GetRequiredService<IMeterFactory>(), (_, tags) => reasons.Add((string)tags[PlanMisses.ReasonTag]!));
        var plan = new RenderPlan([], [new IdNode { Field = new SlotSpec("text") }, new IdNode { Optional = true }, new IdNode { Field = new SlotSpec("command", "Go"), Button = true }], []);
        var site = new Site(fields: new FakeFields());
        site.Engine.Plan = plan;
        site.Engine.OwnsCommands = true;
        var unplanned = new Site(fields: new FakeFields());
        unplanned.Engine.Reusable = false;
        static PageDefinition Page(bool avalonia = false) => Site.Page(() => new Model()) with { AnywhereCommands = ["Other"], ModelsUseAvalonia = avalonia };

        await site.Handler.GetAsync(With(Site.Http(), services), Page());
        await site.Handler.GetAsync(With(Site.Http(), services), Page());
        await site.Handler.PostAsync(With(Posted("f0=Ada&_btn=0%7Cgo"), services), Page());
        await site.Handler.PostAsync(With(Posted("f0=Ada&_btn=0%7Cgo"), services), Page(avalonia: true));
        await site.Handler.PostAsync(With(Posted("f0=Ada&f1=x"), services), Page());
        await site.Handler.PostAsync(With(UploadTests.Multipart(("f0", null, "Ada"), ("f1", "notes.txt", "hello")), services), Page());
        await unplanned.Handler.GetAsync(With(Site.Http(), services), Page());
        await unplanned.Handler.GetAsync(With(Site.Http(), services), Page());

        Assert.Equal(
            [PlanMisses.NotPrecompiled, PlanMisses.CommandNotProven, PlanMisses.CommandNotProven, PlanMisses.UndescribedField, PlanMisses.FilePost, PlanMisses.NotPrecompiled, PlanMisses.NoPlan],
            reasons);
        var left = Assert.Single(logs.Entries, entry => entry.Category == "Aioros.Pages.PlanMisses" && entry.Level == LogLevel.Debug);
        Assert.Contains("undescribed-field", left.Message, StringComparison.Ordinal);
        Assert.Contains("fields it holds no description of: f1", left.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "SSR-481")]
    public async Task TheOffPlanLogWritesALinePerPageRequestAsync()
    {
        var path = Path.Combine(Path.GetTempPath(), "aioros-offplan-" + Guid.NewGuid().ToString("N") + ".tsv");
        var services = new ServiceCollection()
            .AddSingleton<TimeProvider>(new Microsoft.Extensions.Time.Testing.FakeTimeProvider())
            .AddAiorosPages(new SsrOptions { OffPlanLog = path })
            .BuildServiceProvider();
        var site = new Site(fields: new FakeFields());
        site.Engine.Plan = new RenderPlan([], [new IdNode { Field = new SlotSpec("text") }, IdNode.Instance], []);

        await site.Handler.GetAsync(With(Get(), services), Site.Page(() => new Model()));
        await site.Handler.GetAsync(With(Get(), services), Site.Page(() => new Model()));
        await site.Handler.PostAsync(With(Posted("f0=Ada"), services), Site.Page(() => new Model()));
        await services.DisposeAsync();
        var lines = await File.ReadAllLinesAsync(path, TestContext.Current.CancellationToken);
        File.Delete(path);

        Assert.Equal(
            ["/inbox\tGET\tengine\tnot-precompiled\t0.0\t200", "/inbox\tGET\tplan\t-\t0.0\t200", "/inbox\tPOST\tengine\tundescribed-field\t0.0\t200\tf1"],
            lines);
        Assert.Equal(Environment.GetEnvironmentVariable("AIOROS_OFFPLAN_LOG"), new SsrOptions().OffPlanLog);
    }

    [Fact]
    [Trait("AC", "SSR-1017")]
    public async Task TheOffPlanLogNamesWhatOfARequestLeftThePlanAsync()
    {
        var path = Path.Combine(Path.GetTempPath(), "aioros-offplan-" + Guid.NewGuid().ToString("N") + ".tsv");
        var services = new ServiceCollection()
            .AddSingleton<TimeProvider>(new Microsoft.Extensions.Time.Testing.FakeTimeProvider())
            .AddAiorosPages(new SsrOptions { OffPlanLog = path })
            .BuildServiceProvider();
        var site = new Site(fields: new FakeFields());
        var plan = new RenderPlan([], [.. Learned.Body, IdNode.Instance], []);
        site.Engine.PlanFor = _ => site.Engine.Renders.Count == 1 ? plan : Engine;

        await site.Handler.GetAsync(With(Get(), services), Site.Page(() => new Model("Known")));
        await site.Handler.GetAsync(With(Get(), services), Site.Page(() => new Model("Other")));
        await site.Handler.PostAsync(With(Posted("f0=Saved&f1=x"), services), Site.Page(() => new Model("Known")));
        await site.Handler.PostAsync(With(Posted("f0=Saved&f1=x&f9%09engine%0A%3Cb%3E=y&_chg=1&_btn=3%7Cgo"), services), Site.Page(() => new Model("Known")));
        await services.DisposeAsync();
        var lines = await File.ReadAllLinesAsync(path, TestContext.Current.CancellationToken);
        File.Delete(path);

        Assert.Equal(
            [
                "/inbox\tGET\tengine\tnot-precompiled\t0.0\t200", "/inbox\tGET\tengine\tplan-miss\t0.0\t200\tPage.axaml(4,8)",
                "/inbox\tPOST\tengine\tundescribed-field\t0.0\t200\tf1", "/inbox\tPOST\tengine\tundescribed-field\t0.0\t200\tf1 3|",
            ],
            lines);
    }

    [Fact]
    [Trait("AC", "SSR-492")]
    public async Task AnOffPlanLogThatCannotBeWrittenWarnsOnceAndWritesNothingAsync()
    {
        var logs = new RecordedLogs();
        var directory = Path.Combine(Path.GetTempPath(), "aioros-missing-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "offplan.tsv");
        var services = new ServiceCollection()
            .AddLogging(logging => logging.AddProvider(logs))
            .AddSingleton<TimeProvider>(new Microsoft.Extensions.Time.Testing.FakeTimeProvider())
            .AddAiorosPages(new SsrOptions { OffPlanLog = path })
            .BuildServiceProvider();
        var site = new Site(fields: new FakeFields());
        site.Engine.Plan = new RenderPlan([], [IdNode.Instance], []);

        for (var request = 0; request < 3; request++)
        {
            await site.Handler.GetAsync(With(Get(), services), Site.Page(() => new Model()));
        }

        await services.DisposeAsync();

        var warning = Assert.Single(logs.Entries, entry => entry.Category == "Aioros.Pages.PlanMisses");
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Contains(path, warning.Message, StringComparison.Ordinal);
        Assert.False(Directory.Exists(directory));
    }

    [Fact]
    [Trait("AC", "SSR-493")]
    public async Task TheOffPlanLogWritesTheRouteTemplateToAFileOnlyItsOwnerReadsAsync()
    {
        var path = Path.Combine(Path.GetTempPath(), "aioros-offplan-" + Guid.NewGuid().ToString("N") + ".tsv");
        var services = new ServiceCollection()
            .AddSingleton<TimeProvider>(new Microsoft.Extensions.Time.Testing.FakeTimeProvider())
            .AddAiorosPages(new SsrOptions { OffPlanLog = path })
            .BuildServiceProvider();
        var site = new Site(fields: new FakeFields());
        site.Engine.Plan = new RenderPlan([], [IdNode.Instance], []);
        var http = Get();
        http.Request.Path = "/posts/x\n/admin\tPOST\tengine";

        await site.Handler.GetAsync(With(http, services), Site.Page(() => new Model()) with { Route = "/posts/{slug}" });
        await services.DisposeAsync();
        var lines = await File.ReadAllLinesAsync(path, TestContext.Current.CancellationToken);
        UnixFileMode? mode = OperatingSystem.IsWindows() ? null : File.GetUnixFileMode(path);
        File.Delete(path);

        Assert.Equal(["/posts/{slug}\tGET\tengine\tnot-precompiled\t0.0\t200"], lines);
        Assert.True(OperatingSystem.IsWindows() || mode == (UnixFileMode.UserRead | UnixFileMode.UserWrite), $"The log was created {mode}.");
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-994")]
    public async Task ARequestThatMeetsItsPagesCompileInFlightSharesItAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var logs = new RecordedLogs();
        var services = new ServiceCollection().AddLogging(logging => logging.AddProvider(logs)).AddAiorosPages(new SsrOptions()).BuildServiceProvider();
        var site = Unkept();
        var page = Site.Page(() => new Model());
        var hold = site.Engine.Hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var listener = Listen(services.GetRequiredService<IMeterFactory>(), (_, tags) =>
        {
            if ((string?)tags[PlanMisses.ReasonTag] == PlanMisses.NotPrecompiled)
            {
                reached.TrySetResult();
            }
        });

        var warming = Warmup.RunAsync([page], new ServiceCollection().BuildServiceProvider(), site.Handler, cancellationToken);
        await site.Engine.Holding.Task.WaitAsync(cancellationToken);
        site.Engine.Holding = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var request = site.Handler.GetAsync(With(Site.Http(), services), page);
        await reached.Task.WaitAsync(cancellationToken);
        var compiledAgain = site.Engine.Holding.Task.IsCompleted;
        hold.SetResult();
        await request.WaitAsync(cancellationToken);
        var outcome = Assert.Single(await warming.WaitAsync(cancellationToken));

        Assert.False(compiledAgain);
        Assert.Equal((2, 1), (site.Engine.Renders.Count, site.Engine.Answers));
        Assert.Equal((true, "not reusable: " + Failure, At), (outcome.Unplanned, outcome.Reason, outcome.At));
        Assert.DoesNotContain(logs.Entries, static entry => entry.Category == "Aioros.Pages.PlanMisses" && entry.Level >= LogLevel.Warning);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-995")]
    public async Task ARequestThatCompilesItsPageBeforeTheWarmupLeavesTheReportToTheWarmupAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var logs = new RecordedLogs();
        var services = new ServiceCollection().AddLogging(logging => logging.AddProvider(logs)).AddAiorosPages(new SsrOptions()).BuildServiceProvider();
        var site = Unkept();
        var page = Site.Page(() => new Model());
        var hold = site.Engine.Hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Warmup.Announce([page], site.Handler);

        var request = site.Handler.GetAsync(With(Site.Http(), services), page);
        await site.Engine.Holding.Task.WaitAsync(cancellationToken);
        var warming = Warmup.RunAsync([page], new ServiceCollection().BuildServiceProvider(), site.Handler, cancellationToken);
        hold.SetResult();
        await request.WaitAsync(cancellationToken);
        var outcome = Assert.Single(await warming.WaitAsync(cancellationToken));

        Assert.Equal((2, 1), (site.Engine.Renders.Count, site.Engine.Answers));
        Assert.Equal((true, "not reusable: " + Failure, At), (outcome.Unplanned, outcome.Reason, outcome.At));
        Assert.DoesNotContain(logs.Entries, static entry => entry.Category == "Aioros.Pages.PlanMisses" && entry.Level >= LogLevel.Warning);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "SSR-996")]
    public async Task ARequestForARouteWithParametersLeavesItsReportToTheWarmupThatFindsNoUrlForItAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var logs = new RecordedLogs();
        var services = new ServiceCollection().AddLogging(logging => logging.AddProvider(logs)).AddAiorosPages(new SsrOptions()).BuildServiceProvider();
        var site = Unkept();
        var book = new PageDefinition("/book/{id}", "Pages/book/[id]/Page.axaml", _ => new Model(), []);
        var tags = new PageDefinition("/tags/{tag}", "Pages/tags/[tag]/Page.axaml", _ => new Model(), []);
        Warmup.Announce([book, tags], site.Handler);

        var first = With(Site.Http(), services);
        first.Request.Path = "/book/1";
        await site.Handler.GetAsync(first, book);
        var before = logs.Entries.Count(static entry => entry.Category == "Aioros.Pages.PlanMisses" && entry.Level >= LogLevel.Warning);
        var outcomes = await Warmup.RunAsync([book, tags], new ServiceCollection().BuildServiceProvider(), site.Handler, cancellationToken);
        var later = With(Site.Http(), services);
        later.Request.Path = "/tags/1";
        await site.Handler.GetAsync(later, tags);

        Assert.Equal(0, before);
        Assert.Equal((true, false, "not reusable: " + Failure, At), (outcomes[0].Unplanned, outcomes[0].Deferred, outcomes[0].Reason, outcomes[0].At));
        Assert.Equal((false, true), (outcomes[1].Unplanned, outcomes[1].Deferred));
        var warning = Assert.Single(logs.Entries, static entry => entry.Category == "Aioros.Pages.PlanMisses" && entry.Level >= LogLevel.Warning);
        Assert.Equal("Pages/lab/Page.axaml(12,6): /tags/{tag} cannot keep a plan, so the engine renders every request of it: " + Failure, warning.Message);
    }

    private const string Failure = "the plan's style sheet lacks \".k1{}\"";

    private static SourcePosition At { get; } = new("Pages/lab/Page.axaml", 12, 6);

    private static Site Unkept() => new() { Engine = { Reusable = false, Failure = Failure, FailureAt = At } };

    private static DefaultHttpContext Get()
    {
        var http = Site.Http();
        http.Request.Method = "GET";
        return http;
    }

    private static DefaultHttpContext With(DefaultHttpContext http, IServiceProvider services)
    {
        http.RequestServices = services;
        return http;
    }

    private static MeterListener Listen(IMeterFactory factory, Action<long, Dictionary<string, object?>> measured)
    {
        var listener = new MeterListener
        {
            InstrumentPublished = (instrument, listening) =>
            {
                if (instrument.Meter.Scope == factory && instrument.Meter.Name == PlanMisses.MeterName && instrument.Name == PlanMisses.CounterName)
                {
                    listening.EnableMeasurementEvents(instrument);
                }
            },
        };
        listener.SetMeasurementEventCallback<long>((_, value, tags, _) => measured(value, tags.ToArray().ToDictionary(tag => tag.Key, tag => tag.Value)));
        listener.Start();
        return listener;
    }

    private static DefaultHttpContext Posted(string body)
    {
        var http = Site.Http();
        http.Request.Method = "POST";
        http.Request.ContentType = "application/x-www-form-urlencoded";
        http.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        return http;
    }
}
