using System.Collections.Immutable;
using System.Text.Json;

namespace Aioros.Pages;

/// <summary>
/// The design data of a page or layout bound to a view contract, written by the generator in design builds only: the mock
/// built from a scenario's JSON, and the contract's <c>[DesignData]</c> fakes by name, built from the services.
/// </summary>
public sealed record PageDesign(string Contract, Func<JsonElement, object?> Mock)
{
    /// <summary>The fakes implementing the contract, by their type's name, each built from the services.</summary>
    public ImmutableDictionary<string, Func<IServiceProvider, object?>> Fakes { get; init; } = ImmutableDictionary<string, Func<IServiceProvider, object?>>.Empty;
}
