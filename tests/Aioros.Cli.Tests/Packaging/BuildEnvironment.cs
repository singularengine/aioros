using System.Diagnostics;

namespace Aioros.Cli.Tests.Packaging;

/// <summary>The environment a test's child build starts from, without what the runner's own build left in it.</summary>
public static class BuildEnvironment
{
    private static readonly string[] Properties = ["Configuration", "Platform"];

    /// <summary>
    /// Removes the variables that would steer the child build: the runner's MSBuild and host settings, and the
    /// variables MSBuild reads as properties, where a <c>CONFIGURATION</c> set for another tool would build a
    /// project reference into another folder than the one the test reads.
    /// </summary>
    public static void Isolate(ProcessStartInfo start)
    {
        ArgumentNullException.ThrowIfNull(start);
        foreach (var inherited in start.Environment.Keys.Where(Inherited).ToList())
        {
            start.Environment.Remove(inherited);
        }
    }

    private static bool Inherited(string key) =>
        key.StartsWith("MSBuild", StringComparison.OrdinalIgnoreCase)
        || key.StartsWith("DOTNET_HOST", StringComparison.OrdinalIgnoreCase)
        || Properties.Contains(key, StringComparer.OrdinalIgnoreCase);
}
