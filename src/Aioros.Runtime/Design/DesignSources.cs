using System.Collections.Immutable;
using System.Text.Json;
using Aioros.Pages;

namespace Aioros.Runtime.Design;

/// <summary>A page with a design request's data source applied, or the refusal's code with what it names.</summary>
public sealed record DesignOutcome(PageDefinition? Page, string? Code = null)
{
    /// <summary>The fakes the page has, named when an unknown fake is refused.</summary>
    public ImmutableArray<string> Fakes { get; init; } = [];

    /// <summary>The scenario named when an unknown scenario is refused.</summary>
    public string? Scenario { get; init; }
}

/// <summary>
/// Applies a design request's data source to a page, as MSW's request handlers answer the same app with real or mocked
/// data per request: <c>real</c> keeps its models; <c>mock:&lt;scenario&gt;</c> takes each slot's data from the page's
/// scenarios file, through the contract's generated mock or the loader's generated reader; <c>fake:&lt;Type&gt;</c> builds
/// the page's model from one of its contract's <c>[DesignData]</c> fakes.
/// </summary>
public static class DesignSources
{
    public const string Real = "real";

    public const string MockPrefix = "mock:";

    public const string FakePrefix = "fake:";

    public const string UnknownFake = "unknown-fake";

    public const string UnknownScenario = "unknown-scenario";

    public const string UnknownSource = "unknown-source";

    public static async Task<DesignOutcome> ApplyAsync(PageDefinition page, string source, string? projectDirectory, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(source);
        if (source == Real)
        {
            return new DesignOutcome(page);
        }

        if (source.StartsWith(MockPrefix, StringComparison.Ordinal))
        {
            var scenario = source[MockPrefix.Length..];
            return await ScenarioFiles.ReadAsync(projectDirectory, page.Source, scenario, cancellationToken) is { } slots
                ? new DesignOutcome(Mocked(page, slots))
                : new DesignOutcome(null, UnknownScenario) { Scenario = scenario };
        }

        if (source.StartsWith(FakePrefix, StringComparison.Ordinal))
        {
            var fakes = page.Design?.Fakes ?? ImmutableDictionary<string, Func<IServiceProvider, object?>>.Empty;
            return fakes.TryGetValue(source[FakePrefix.Length..], out var fake)
                ? new DesignOutcome(page with { CreateModel = fake, Loader = null })
                : new DesignOutcome(null, UnknownFake) { Fakes = [.. fakes.Keys.Order(StringComparer.Ordinal)] };
        }

        return new DesignOutcome(null, UnknownSource);
    }

    /// <summary>
    /// The page with a scenario's data in its slots (<c>layout:&lt;n&gt;</c> from the outermost, <c>page</c>,
    /// <c>view:&lt;n&gt;</c>): a slot bound to a contract is the contract's mock built from the data, a slot with a loader
    /// reads the data through the loader's generated reader. A slot the scenario does not name, and a repeated view, keep
    /// their loaders.
    /// </summary>
    public static PageDefinition Mocked(PageDefinition page, IReadOnlyDictionary<string, JsonElement> slots)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(slots);
        var layouts = page.Layouts.Select((layout, index) => slots.TryGetValue("layout:" + index, out var data) ? Mocked(layout, data) : layout);
        var views = page.Views.Select((view, index) => view.List is null && slots.TryGetValue("view:" + index, out var data) && Fed(view.View.Loader, data) is { } fed ? view with { View = view.View with { Loader = fed } } : view);
        var mocked = page with { Layouts = [.. layouts], Views = [.. views] };
        return !slots.TryGetValue("page", out var own) ? mocked
            : page.Design is { } contract ? mocked with { CreateModel = _ => contract.Mock(own), Loader = null }
            : Fed(page.Loader, own) is { } loader ? mocked with { Loader = loader } : mocked;
    }

    private static LayoutDefinition Mocked(LayoutDefinition layout, JsonElement data) =>
        layout.Design is { } design ? layout with { CreateModel = _ => design.Mock(data), Loader = null }
            : Fed(layout.Loader, data) is { } fed ? layout with { Loader = fed } : layout;

    private static LoaderDefinition? Fed(LoaderDefinition? loader, JsonElement data) =>
        loader?.Read is { } read ? loader with { LoadAsync = (_, _, _) => ValueTask.FromResult(new LoaderOutcome(read(data))), LoadManyAsync = null } : null;
}

/// <summary>A page's scenarios, from the <c>Page.scenarios.json</c> beside its source: <c>{ "scenarios": { "&lt;name&gt;": { "&lt;slot&gt;": … } } }</c>.</summary>
public static class ScenarioFiles
{
    public const string Suffix = ".scenarios.json";

    /// <summary>The scenario's data by slot, or <see langword="null"/> when the page has no such file or no such scenario.</summary>
    public static async Task<ImmutableDictionary<string, JsonElement>?> ReadAsync(string? projectDirectory, string pageSource, string scenario, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pageSource);
        if (projectDirectory is null || ProjectSources.PathOf(projectDirectory, Path.ChangeExtension(pageSource, null) + Suffix) is not { } file || !File.Exists(file))
        {
            return null;
        }

        await using var stream = File.OpenRead(file);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        return document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("scenarios", out var scenarios) && scenarios.ValueKind == JsonValueKind.Object
            && scenarios.TryGetProperty(scenario, out var found) && found.ValueKind == JsonValueKind.Object
            ? found.EnumerateObject().ToImmutableDictionary(static slot => slot.Name, static slot => slot.Value.Clone(), StringComparer.Ordinal)
            : null;
    }
}
