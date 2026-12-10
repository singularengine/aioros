using Aioros.Pages;
using Aioros.Runtime.Design;

namespace Aioros.Targets.Desktop.Design;

/// <summary>
/// Design data for a view (hook 31): a page's <c>Page.scenarios.json</c> gives, per scenario, the data of its slots
/// (<c>layout:&lt;n&gt;</c> from the outermost, <c>page</c>, <c>view:&lt;n&gt;</c>), read through the contract's generated
/// mock or the loader's generated reader instead of running the loader, so the page's services are never asked for them.
/// </summary>
public static class Scenarios
{
    public const string Default = "default";

    /// <summary>The page with the scenario's data in place of its loaders; the page as it is for <see cref="Default"/> without data; none for a scenario it does not have.</summary>
    public static async Task<PageDefinition?> ApplyAsync(PageDefinition page, string? projectDirectory, string scenario, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentException.ThrowIfNullOrEmpty(scenario);
        return await ScenarioFiles.ReadAsync(projectDirectory, page.Source, scenario, cancellationToken) is { } slots
            ? DesignSources.Mocked(page, slots)
            : scenario == Default ? page : null;
    }
}
