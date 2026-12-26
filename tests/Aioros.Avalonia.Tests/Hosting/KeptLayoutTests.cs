using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Hosting;

/// <summary>A page the engine keeps between answers laid out again after the model moved it (the lab's Kinship).</summary>
public sealed class KeptLayoutTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "LAYOUT-202")]
    public async Task AKeptPageZoomedByTheModelIsAnsweredAgainAsync()
    {
        var page = EngineFixture.Page("Zoomed");
        var pedigree = new Pedigree();
        await fixture.Engine.AnswerAsync(page, [pedigree], "light", TestContext.Current.CancellationToken);
        pedigree.ZoomInCommand.Execute(null);

        var zoomed = await fixture.Engine.AnswerAsync(page, [pedigree], "light", TestContext.Current.CancellationToken);

        Assert.Contains("<polyline points=\"225,320 675,320\"", EngineFixture.Body(zoomed, pedigree), StringComparison.Ordinal);
    }
}
