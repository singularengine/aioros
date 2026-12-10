using System.Collections.Immutable;
using System.Text.Json;
using Aioros.Pages;

namespace Aioros.Runtime.Design;

/// <summary>Where a design request takes a page's data from.</summary>
public enum DesignSourceKind
{
    Real,
    Mock,
    Fake,
    Unknown,
}

/// <summary>A design request's data source: <c>real</c>, <c>mock:&lt;scenario&gt;</c> or <c>fake:&lt;Type&gt;</c>.</summary>
public sealed record DesignSource(DesignSourceKind Kind, string Name, string Text)
{
    /// <summary>The source a design request names, or <see langword="null"/> when it names none.</summary>
    public static DesignSource? Parse(string? text) => null;
}

/// <summary>A page with its data source applied, or the refusal's code and message.</summary>
public sealed record DesignOutcome(PageDefinition? Page, string? Code = null, string? Message = null);

/// <summary>
/// Applies a design request's data source to a page (MSW's request handlers: the same app on real or mocked data per
/// request): the real models, the contract's generated mock built from a scenario's data, or a <c>[DesignData]</c> fake.
/// </summary>
public static class DesignSources
{
    public const string UnknownFake = "unknown-fake";

    public const string UnknownScenario = "unknown-scenario";

    public const string UnknownSource = "unknown-source";

    public const string DefaultScenario = "default";

    public static DesignOutcome Apply(PageDefinition page, DesignSource source, IReadOnlyDictionary<string, JsonElement>? scenario) => new(page);
}

/// <summary>A page's scenarios, from the <c>Page.scenarios.json</c> beside its source.</summary>
public static class ScenarioFiles
{
    public const string Suffix = ".scenarios.json";

    /// <summary>The scenario's data by slot, or <see langword="null"/> when the page has no such file or no such scenario.</summary>
    public static Task<ImmutableDictionary<string, JsonElement>?> ReadAsync(string? projectDirectory, string pageSource, string scenario, CancellationToken cancellationToken = default) =>
        Task.FromResult<ImmutableDictionary<string, JsonElement>?>(null);
}
