using System.Collections.Immutable;

namespace Aioros.Runtime.Functions;

/// <summary>
/// A generated in-process caller that checks a function's <c>[Authorize]</c> rules before it runs the implementation or
/// reads the cache, as the dispatcher checks them over HTTP: its registration hands it the access of the caller's flow.
/// </summary>
public interface IGuardedCalls
{
    IFunctionAccess? Access { get; set; }
}

/// <summary>Checks a function's access rules for whoever is calling it in process.</summary>
public interface IFunctionAccess
{
    /// <summary>
    /// Returns when every rule holds or there are none; throws <see cref="SignIn.SignInRequiredException"/> for an anonymous
    /// caller and <see cref="UnauthorizedAccessException"/> for a signed-in one the rules refuse.
    /// </summary>
    ValueTask CheckAsync(ImmutableArray<ServerFunctionAccess> rules);
}
