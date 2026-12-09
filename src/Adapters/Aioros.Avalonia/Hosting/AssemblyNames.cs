using System.Collections.Immutable;
using System.Reflection;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// The simple names of assemblies, read once each: <see cref="Assembly.GetName()"/> builds a new <see cref="AssemblyName"/>
/// on every call, and a page's compile asks it of every control and property it weighs.
/// </summary>
internal static class AssemblyNames
{
    private static ImmutableDictionary<Assembly, string> _names = ImmutableDictionary<Assembly, string>.Empty;

    public static string Of(Assembly assembly) =>
        _names.TryGetValue(assembly, out var name) ? name : ImmutableInterlocked.GetOrAdd(ref _names, assembly, static assembly => assembly.GetName().Name ?? string.Empty);
}
