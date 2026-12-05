using System.Diagnostics.Metrics;
using System.Text;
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
        [new LiteralNode("<p>"), new ValueNode(model => (model as Model)?.Title is "Known" or "Saved" ? "learned" : throw new PlanMissException("an unknown title")), new LiteralNode("</p>"), new IdNode { Field = new SlotSpec("text") }],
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
        dynamics.Request.Headers[PageHandler.PlanHeader] = Learned.Template.Fingerprint;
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

        var (value, tags) = Assert.Single(counted);
        Assert.Equal(1, value);
        Assert.Equal("/inbox", tags[PlanMisses.RouteTag]);
        Assert.Equal("page", tags[PlanMisses.AnswerTag]);
        var warning = Assert.Single(logs.Entries, entry => entry.Category == "Aioros.Pages.PlanMisses");
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Contains("/inbox", warning.Message, StringComparison.Ordinal);
        Assert.Contains("an unknown title", warning.Message, StringComparison.Ordinal);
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
