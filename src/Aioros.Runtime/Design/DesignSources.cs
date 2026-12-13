using System.Collections.Immutable;
using System.Text.Json;
using Aioros.Pages;

namespace Aioros.Runtime.Design;

/// <summary>A page with a design request's data source applied, or the refusal's code with what it names.</summary>
public sealed record DesignOutcome(PageDefinition? Page, string? Code = null)
{
    /// <summary>The fakes the page has, named when an unknown fake is refused.</summary>
    public ImmutableArray<string> Fakes { get; init; } = [];

    /// <summary>The scenario named when an unknown scenario or a scenario no slot can take is refused.</summary>
    public string? Scenario { get; init; }

    /// <summary>The slots a scenario names that have no mock and no loader that reads data, when a mock source is refused for them.</summary>
    public ImmutableArray<string> Slots { get; init; } = [];

    /// <summary>The type the page's shown text binds (<c>x:DataType</c>) when the running build has no mock for it.</summary>
    public string? DataType { get; init; }
}

/// <summary>
/// What a design request's data source is applied with: the project's folder, where the scenarios files are; the mock of
/// every view contract the build knows, by the contract's full name; and the text each source shows now, a tool's draft
/// over its file, from which a page's contract is read.
/// </summary>
public sealed record DesignScope(string? ProjectDirectory)
{
    public ImmutableDictionary<string, PageDesign> Contracts { get; init; } = ImmutableDictionary<string, PageDesign>.Empty;

    /// <summary>The text a source shows now, or <see langword="null"/> when the build's text stands.</summary>
    public Func<string, string?> ShownText { get; init; } = static _ => null;
}

/// <summary>
/// Applies a design request's data source to a page, as MSW's request handlers answer the same app with real or mocked
/// data per request: <c>real</c> keeps its models; <c>mock:&lt;scenario&gt;</c> takes each slot's data from the page's
/// scenarios file, through the contract's generated mock or the loader's generated reader, and is refused when a slot it
/// names has neither, as MSW's <c>onUnhandledRequest: "error"</c> fails a request no handler mocks instead of letting it
/// through; <c>fake:&lt;Type&gt;</c> builds the page's model from one of its contract's <c>[DesignData]</c> fakes.
/// </summary>
public static class DesignSources
{
    public const string Real = "real";

    public const string MockPrefix = "mock:";

    public const string FakePrefix = "fake:";

    public const string UnknownFake = "unknown-fake";

    public const string UnknownScenario = "unknown-scenario";

    public const string UnknownSource = "unknown-source";

    public const string NoMock = "no-mock";

    public static Task<DesignOutcome> ApplyAsync(PageDefinition page, string source, string? projectDirectory, CancellationToken cancellationToken = default) =>
        ApplyAsync(page, source, new DesignScope(projectDirectory), cancellationToken);

    public static async Task<DesignOutcome> ApplyAsync(PageDefinition page, string source, DesignScope scope, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(scope);
        if (source == Real)
        {
            return new DesignOutcome(page);
        }

        if (source.StartsWith(MockPrefix, StringComparison.Ordinal))
        {
            var scenario = source[MockPrefix.Length..];
            if (await ScenarioFiles.ReadAsync(scope.ProjectDirectory, page.Source, scenario, cancellationToken) is not { } slots)
            {
                return new DesignOutcome(null, UnknownScenario) { Scenario = scenario };
            }

            var (shown, unknown) = Shown(page, scope);
            return Unmocked(shown, slots) is { IsEmpty: false } unmocked
                ? new DesignOutcome(null, NoMock) { Scenario = scenario, Slots = unmocked, DataType = unknown }
                : new DesignOutcome(Mocked(shown, slots));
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

    /// <summary>
    /// The page with the design data its shown texts bind: a page or layout whose shown text names a view contract in
    /// <c>x:DataType</c> takes that contract's mock, one whose shown text binds no contract the build knows has none; with
    /// the type the page's own text binds when the build has no mock for it.
    /// </summary>
    private static (PageDefinition Page, string? Unknown) Shown(PageDefinition page, DesignScope scope)
    {
        var (design, unknown) = Bound(page.Source, page.Design, scope);
        var layouts = page.Layouts.Select(layout => layout with { Design = Bound(layout.Source, layout.Design, scope).Design });
        return (page with { Design = design, Layouts = [.. layouts] }, unknown);
    }

    private static (PageDesign? Design, string? Unknown) Bound(string source, PageDesign? built, DesignScope scope)
    {
        if (scope.ShownText(source) is not { } text)
        {
            return (built, null);
        }

        var type = ShownDataTypes.Of(text);
        return type is null ? (null, null)
            : built?.Contract == type ? (built, null)
            : scope.Contracts.TryGetValue(type, out var contract) ? (contract, null)
            : (null, type);
    }

    /// <summary>The slots a scenario names that the page has but cannot fill: no contract mock and no loader reading data; a repeated view keeps its loader.</summary>
    private static ImmutableArray<string> Unmocked(PageDefinition page, ImmutableDictionary<string, JsonElement> slots) =>
        [.. slots.Keys.Where(slot => slot switch
        {
            "page" => page.Design is null && page.Loader?.Read is null,
            _ when Index(slot, "layout:") is { } index && index < page.Layouts.Length => page.Layouts[index].Design is null && page.Layouts[index].Loader?.Read is null,
            _ when Index(slot, "view:") is { } index && index < page.Views.Length => page.Views[index].List is null && page.Views[index].View.Loader?.Read is null,
            _ => false,
        }).Order(StringComparer.Ordinal)];

    private static int? Index(string slot, string prefix) =>
        slot.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(slot.AsSpan(prefix.Length), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var index) ? index : null;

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
