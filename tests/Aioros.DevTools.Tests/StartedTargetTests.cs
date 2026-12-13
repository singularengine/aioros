using System.Text.Json;
using Aioros.DevTools.Pages;

namespace Aioros.DevTools.Tests;

public sealed class StartedTargetTests
{
    private static string Method(JsonElement command) => command.GetProperty("method").GetString()!;

    private static string? Session(JsonElement command) => command.TryGetProperty("sessionId", out var session) ? session.GetString() : null;

    private static async Task<DevToolsPage> RestrictedAsync(Wire wire)
    {
        var page = wire.Connection.Attach("P");
        var allowing = page.AllowOriginsAsync([new Uri("http://allowed.test")], Browsers.Cancel);
        while (!allowing.IsCompleted)
        {
            await Task.WhenAny(wire.Connection.Outgoing.WaitToReadAsync(Browsers.Cancel).AsTask(), allowing);
            foreach (var command in wire.Written())
            {
                wire.Answer(command);
            }
        }

        await allowing;
        return page;
    }

    private static string Started(string session, string target, string type = "iframe") =>
        $$"""{"method":"Target.attachedToTarget","params":{"sessionId":"{{session}}","targetInfo":{"targetId":"{{target}}","type":"{{type}}","browserContextId":"X"},"waitingForDebugger":true},"sessionId":"P"}""";

    [Fact]
    [Trait("AC", "DEVTOOLS-23")]
    public async Task ATargetARestrictedPageStartedRunsOnlyOnceItsFetchIsEnabledAsync()
    {
        await using var wire = Wire.Browser();
        await RestrictedAsync(wire);

        wire.Send(Started("C1", "T1"));
        var firstEnable = await wire.NextAsync();
        var queuedBeforeFirst = wire.Written();
        wire.Fail(firstEnable);
        var close = await wire.NextAsync();
        wire.Send(Started("C2", "T2"));
        var secondEnable = await wire.NextAsync();
        var queuedBeforeSecond = wire.Written();
        wire.Answer(secondEnable);
        var autoAttach = await wire.NextAsync();
        var resume = await wire.NextAsync();
        wire.Send(Started("C3", "T3", "worker"));
        var workerResume = await wire.NextAsync();

        Assert.Equal(("Fetch.enable", "C1"), (Method(firstEnable), Session(firstEnable)));
        Assert.Empty(queuedBeforeFirst);
        Assert.Equal(("Target.closeTarget", null, "T1"), (Method(close), Session(close), close.GetProperty("params").GetProperty("targetId").GetString()));
        Assert.Equal(("Fetch.enable", "C2"), (Method(secondEnable), Session(secondEnable)));
        Assert.Empty(queuedBeforeSecond);
        Assert.Equal(("Target.setAutoAttach", "C2"), (Method(autoAttach), Session(autoAttach)));
        Assert.Equal(("Runtime.runIfWaitingForDebugger", "C2"), (Method(resume), Session(resume)));
        Assert.Equal(("Runtime.runIfWaitingForDebugger", "C3"), (Method(workerResume), Session(workerResume)));
        Assert.Empty(wire.Written());
    }

    [Fact]
    [Trait("AC", "DEVTOOLS-24")]
    public async Task ABrowserWideAutoAttachThatFailedIsSentAgainAsync()
    {
        await using var wire = Wire.Browser();
        var page = wire.Connection.Attach("P");

        async Task<List<JsonElement>> AllowAsync(bool failBrowserWide)
        {
            var sent = new List<JsonElement>();
            var allowing = page.AllowOriginsAsync([new Uri("http://allowed.test")], Browsers.Cancel);
            while (!allowing.IsCompleted)
            {
                await Task.WhenAny(wire.Connection.Outgoing.WaitToReadAsync(Browsers.Cancel).AsTask(), allowing);
                foreach (var command in wire.Written())
                {
                    sent.Add(command);
                    if (failBrowserWide && Session(command) is null)
                    {
                        wire.Fail(command);
                    }
                    else
                    {
                        wire.Answer(command);
                    }
                }
            }

            await allowing;
            return sent;
        }

        await Assert.ThrowsAsync<DevToolsException>(() => AllowAsync(failBrowserWide: true));
        var second = await AllowAsync(failBrowserWide: false);
        var third = await AllowAsync(failBrowserWide: false);

        Assert.Equal([("Fetch.enable", "P"), ("Target.setAutoAttach", "P"), ("Target.setAutoAttach", null)], second.Select(static command => (Method(command), Session(command))));
        Assert.Equal([("Fetch.enable", "P"), ("Target.setAutoAttach", "P")], third.Select(static command => (Method(command), Session(command))));
    }
}
