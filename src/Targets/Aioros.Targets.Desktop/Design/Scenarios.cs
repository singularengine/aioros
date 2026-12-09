using System.Collections.Immutable;
using System.Text.Json;
using Aioros.Pages;

namespace Aioros.Targets.Desktop.Design;

/// <summary>
/// Design data for a view (hook 31): a page's <c>Page.scenarios.json</c> gives, per scenario, the loader data of its
/// slots (<c>layout:&lt;n&gt;</c> from the outermost, <c>page</c>, <c>view:&lt;n&gt;</c>), read through the loader's generated
/// reader instead of running the loader, so the page's services are never asked for them. A slot the scenario does not
/// name, and a repeated view, keep their loaders.
/// </summary>
public static class Scenarios
{
    public const string Default = "default";

    private const string Suffix = ".scenarios.json";

    /// <summary>The page with the scenario's data in place of its loaders; the page as it is for <see cref="Default"/> without data; none for a scenario it does not have.</summary>
    public static async Task<PageDefinition?> ApplyAsync(PageDefinition page, string? projectDirectory, string scenario, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentException.ThrowIfNullOrEmpty(scenario);
        if (await DataAsync(page, projectDirectory, scenario, cancellationToken) is not { } slots)
        {
            return scenario == Default ? page : null;
        }

        var layouts = page.Layouts.Select((layout, index) => slots.TryGetValue("layout:" + index, out var data) && Fed(layout.Loader, data) is { } fed ? layout with { Loader = fed } : layout);
        var views = page.Views.Select((view, index) => view.List is null && slots.TryGetValue("view:" + index, out var data) && Fed(view.View.Loader, data) is { } fed ? view with { View = view.View with { Loader = fed } } : view);
        return page with
        {
            Layouts = [.. layouts],
            Views = [.. views],
            Loader = slots.TryGetValue("page", out var own) && Fed(page.Loader, own) is { } loader ? loader : page.Loader,
        };
    }

    private static async Task<ImmutableDictionary<string, JsonElement>?> DataAsync(PageDefinition page, string? projectDirectory, string scenario, CancellationToken cancellationToken)
    {
        if (projectDirectory is null)
        {
            return null;
        }

        var file = Path.Combine(projectDirectory, Path.ChangeExtension(page.Source, null) + Suffix);
        if (!File.Exists(file))
        {
            return null;
        }

        await using var stream = File.OpenRead(file);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        return document.RootElement.TryGetProperty("scenarios", out var scenarios) && scenarios.ValueKind == JsonValueKind.Object
            && scenarios.TryGetProperty(scenario, out var found) && found.ValueKind == JsonValueKind.Object
            ? found.EnumerateObject().ToImmutableDictionary(static slot => slot.Name, static slot => slot.Value.Clone(), StringComparer.Ordinal)
            : null;
    }

    private static LoaderDefinition? Fed(LoaderDefinition? loader, JsonElement data) =>
        loader?.Read is { } read ? loader with { LoadAsync = (_, _, _) => ValueTask.FromResult(new LoaderOutcome(read(data))), LoadManyAsync = null } : null;
}
