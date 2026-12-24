using System.Collections.Immutable;
using System.Diagnostics.Metrics;
using System.Net;
using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Controls;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;
using Aioros.Targets.Ssr.Pages;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Avalonia.Tests.Events;

public sealed partial class HandledPlanTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "HANDLERS-10")]
    public async Task APageWithHandlersKeepsItsPlanUntilAHandlerChangesItAsync()
    {
        var model = new Handling();
        var engine = new CountingEngine(fixture.Engine);
        var page = PageServer.Page("/tapping", "Tapping", _ => model) with { AnywhereCommands = ["PressCommand"] };
        await using var app = await PageServer.StartPlannedAsync(fixture, engine, page);
        var reasons = new List<string>();
        using var listener = Listen(app.Services.GetRequiredService<IMeterFactory>(), tags => reasons.Add((string)tags[PlanMisses.ReasonTag]!));
        using var client = app.GetTestClient();

        var written = await client.GetStringAsync(new Uri("/tapping", UriKind.Relative), TestContext.Current.CancellationToken);
        var form = PostedForms.Of(written);
        var button = Regex.Match(written, "name=\"_btn\" value=\"([^\"]+)\"").Groups[1].Value;
        var pad = Regex.Match(written, "data-aioros-events=\"t\" data-aioros-event=\"([^\"]+)\"").Groups[1].Value;
        var start = engine.Posts;
        await SendAsync(client, form.SetItem(PlanForms.ButtonField, button));
        var planned = engine.Posts - start;
        reasons.Clear();
        var tapped = await SendAsync(client, form.SetItem(HandlerForms.EventField, pad + "|t|1,1,0,m"));
        var effects = WebUtility.HtmlDecode(Regex.Match(tapped, "name=\"_se\" value=\"([^\"]*)\"").Groups[1].Value);
        await SendAsync(client, form.SetItem(PlanForms.ButtonField, button).SetItem(HandlerForms.EffectsField, effects));

        Assert.Equal(0, planned);
        Assert.Equal(2, engine.Posts - start);
        Assert.NotEmpty(effects);
        Assert.Equal(2, model.Pressed);
        Assert.Equal([PlanMisses.CodeBehind, PlanMisses.CodeBehind], reasons);
    }

    [Fact]
    [Trait("AC", "HANDLERS-13")]
    public async Task WhatHandlersChangedTravelsSealedAsync()
    {
        var model = new Handling();
        await using var app = await PageServer.StartPlannedAsync(fixture, fixture.Engine, PageServer.Page("/tapping", "Tapping", _ => model) with { AnywhereCommands = ["PressCommand"] });
        using var client = app.GetTestClient();
        var written = await client.GetStringAsync(new Uri("/tapping", UriKind.Relative), TestContext.Current.CancellationToken);
        var form = PostedForms.Of(written);
        var button = Regex.Match(written, "name=\"_btn\" value=\"([^\"]+)\"").Groups[1].Value;
        var pad = Regex.Match(written, "data-aioros-events=\"t\" data-aioros-event=\"([^\"]+)\"").Groups[1].Value;

        var tapped = await SendAsync(client, form.SetItem(HandlerForms.EventField, pad + "|t|1,1,0,m"));
        var effects = WebUtility.HtmlDecode(Regex.Match(tapped, "name=\"_se\" value=\"([^\"]*)\"").Groups[1].Value);
        var kept = await StatusAsync(client, form.SetItem(PlanForms.ButtonField, button).SetItem(HandlerForms.EffectsField, effects));
        var forged = await StatusAsync(client, form.SetItem(PlanForms.ButtonField, button).SetItem(HandlerForms.EffectsField, "0\tc\ton\t1\n"));

        Assert.NotEmpty(effects);
        Assert.DoesNotContain("on", effects.Split('\t'), StringComparer.Ordinal);
        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.Conflict), (kept, forged));
        Assert.Equal(1, model.Pressed);
    }

    private static async Task<string> SendAsync(HttpClient client, ImmutableDictionary<string, string> form)
    {
        using var answer = await PostAsync(client, form);
        return await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<HttpStatusCode> StatusAsync(HttpClient client, ImmutableDictionary<string, string> form)
    {
        using var answer = await PostAsync(client, form);
        return answer.StatusCode;
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, ImmutableDictionary<string, string> form)
    {
        using var content = new FormUrlEncodedContent(form);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/tapping", UriKind.Relative)) { Content = content };
        request.Headers.Add("X-Aioros-Navigation", "1");
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static MeterListener Listen(IMeterFactory factory, Action<Dictionary<string, object?>> measured)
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
        listener.SetMeasurementEventCallback<long>((_, _, tags, _) => measured(tags.ToArray().ToDictionary(tag => tag.Key, tag => tag.Value)));
        listener.Start();
        return listener;
    }
}
