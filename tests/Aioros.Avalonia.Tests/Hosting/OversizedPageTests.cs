using Aioros.Avalonia.Tests.Models;
using Aioros.Targets.Ssr.Pages;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed class OversizedPageTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "SSR-730")]
    public async Task VerifyingThePlansReportsAPageWhoseBodyIsOversizedAsync()
    {
        var heavy = PageServer.Page("/heavy", "Heavy", static _ => new Heavy(1100));
        var light = PageServer.Page("/light", "Heavy", static _ => new Heavy(10));
        await using var app = await PageServer.StartPlannedAsync(fixture, fixture.Engine, heavy, light);
        using var scope = app.Services.CreateScope();

        var outcomes = await Warmup.RunAsync([heavy, light], scope.ServiceProvider, scope.ServiceProvider.GetRequiredService<PageHandler>(), posts: false, verify: true, TestContext.Current.CancellationToken);

        var warning = Assert.Single(outcomes[0].Warnings, static warning => warning.Contains("KB of HTML", StringComparison.Ordinal));
        Assert.StartsWith("the page writes 1", warning, StringComparison.Ordinal);
        Assert.Contains("let the list virtualize", warning, StringComparison.Ordinal);
        Assert.DoesNotContain(outcomes[1].Warnings, static warning => warning.Contains("KB of HTML", StringComparison.Ordinal));
    }
}
