using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// Names, in each <c>using:</c> namespace of XAML loaded at run time, the assembly that defines the types the XAML uses
/// through it: the app's own first, then the assemblies beside it that it references, as the build's XAML compiler resolves
/// them from the project's references. Avalonia's run-time loader looks a namespace without an assembly up only among the
/// assemblies already loaded when its type system was built (XamlX <c>SreTypeSystem.FindType(name)</c>), and resolves the
/// types of compiled-binding casts only from namespaces that name their assembly; with one, <c>Type.GetType</c> loads it.
/// </summary>
internal sealed partial class RuntimeNamespaces(Assembly app)
{
    private FrozenDictionary<string, ImmutableArray<Assembly>> Owners => field ??= Index(app);

    public string Rewrite(string xaml)
    {
        var used = Used(xaml);
        return Declaration().Replace(xaml, match =>
        {
            var ns = match.Groups["ns"].Value;
            return Owner(ns, used.GetValueOrDefault(match.Groups["prefix"].Value) ?? []) is { } owner
                ? $"{match.Groups["head"].Value}\"clr-namespace:{ns};assembly={owner.GetName().Name}\""
                : match.Value;
        });
    }

    /// <summary>The type named <paramref name="fullName"/> in the app's assembly or one it references, as an <c>x:Class</c> names it.</summary>
    public Type? TypeOf(string fullName)
    {
        var dot = fullName.LastIndexOf('.');
        return dot > 0 && Owners.TryGetValue(fullName[..dot], out var candidates)
            ? candidates.Select(assembly => assembly.GetType(fullName)).FirstOrDefault(static type => type is not null)
            : null;
    }

    private Assembly? Owner(string ns, IReadOnlySet<string> types)
    {
        if (!Owners.TryGetValue(ns, out var candidates))
        {
            return null;
        }

        return candidates.FirstOrDefault(assembly => types.All(type => assembly.GetType(ns + "." + type) is not null))
            ?? candidates.FirstOrDefault(assembly => types.Any(type => assembly.GetType(ns + "." + type) is not null))
            ?? candidates[0];
    }

    private static Dictionary<string, HashSet<string>> Used(string xaml)
    {
        var used = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var groups in Qualified().Matches(xaml).Select(static match => match.Groups))
        {
            var prefix = groups["prefix"].Value;
            if (!used.TryGetValue(prefix, out var types))
            {
                used[prefix] = types = new HashSet<string>(StringComparer.Ordinal);
            }

            types.Add(groups["type"].Value);
        }

        return used;
    }

    /// <summary>Every namespace of the app's assembly and of the assemblies beside it that it references, directly or not, with the assemblies defining types in it, the app's first.</summary>
    private static FrozenDictionary<string, ImmutableArray<Assembly>> Index(Assembly app)
    {
        var owners = new Dictionary<string, ImmutableArray<Assembly>.Builder>(StringComparer.Ordinal);
        foreach (var assembly in Referenced(app))
        {
            foreach (var ns in Types(assembly).Select(static type => type.Namespace).OfType<string>().Distinct(StringComparer.Ordinal))
            {
                if (!owners.TryGetValue(ns, out var list))
                {
                    owners[ns] = list = ImmutableArray.CreateBuilder<Assembly>();
                }

                list.Add(assembly);
            }
        }

        return owners.ToFrozenDictionary(static pair => pair.Key, static pair => pair.Value.ToImmutable(), StringComparer.Ordinal);
    }

    private static IEnumerable<Assembly> Referenced(Assembly app)
    {
        var folder = Path.GetDirectoryName(app.Location);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { app.GetName().Name ?? string.Empty };
        var pending = new Queue<Assembly>([app]);
        while (pending.TryDequeue(out var assembly))
        {
            yield return assembly;
            foreach (var name in assembly.GetReferencedAssemblies().Where(name => seen.Add(name.Name ?? string.Empty)))
            {
                if (Load(name) is { } loaded && Beside(loaded, folder))
                {
                    pending.Enqueue(loaded);
                }
            }
        }
    }

    private static bool Beside(Assembly assembly, string? folder) =>
        string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(assembly.Location) || string.Equals(Path.GetDirectoryName(assembly.Location), folder, StringComparison.Ordinal);

    private static Assembly? Load(AssemblyName name)
    {
        try
        {
            return Assembly.Load(name);
        }
        catch (Exception error) when (error is FileNotFoundException or FileLoadException or BadImageFormatException)
        {
            return null;
        }
    }

    private static IEnumerable<Type> Types(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException partial)
        {
            return partial.Types.OfType<Type>();
        }
    }

    [GeneratedRegex("(?<head>xmlns(?::(?<prefix>[A-Za-z_][\\w.-]*))?=)\"using:(?<ns>[A-Za-z_][\\w.]*)\"")]
    private static partial Regex Declaration();

    [GeneratedRegex("(?<![\\w.:])(?<prefix>[A-Za-z_][\\w-]*):(?<type>[A-Za-z_]\\w*)")]
    private static partial Regex Qualified();
}
