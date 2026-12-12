using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Avalonia.Markup.Xaml.XamlIl.Runtime;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// The builds of the texts loaded at run time: Avalonia's runtime loader compiles a text into a type of its own each time
/// it loads it, so each render and post of a pushed page compiled the page again. The type the loader emitted for a
/// source's text is kept, and later loads of the same text build from it, as the loader itself builds a text it compiled
/// (its <c>__AvaloniaXamlIlBuild</c>, or its <c>__AvaloniaXamlIlPopulate</c> through a class's populate override).
/// </summary>
internal sealed class PushedBuilds
{
    [SuppressMessage("Security", "S3011", Justification = "Development only: Avalonia's runtime loader keeps the assembly it emits pushed texts into in a private field, and offers no build of a text it compiled.")]
    private static readonly FieldInfo? Emitted = Type.GetType("Avalonia.Markup.Xaml.XamlIl.AvaloniaXamlIlRuntimeCompiler, Avalonia.Markup.Xaml.Loader")?.GetField("_sreAsm", BindingFlags.NonPublic | BindingFlags.Static);

    private ImmutableDictionary<string, (string Xaml, Func<object> Build)> _builds = ImmutableDictionary<string, (string Xaml, Func<object> Build)>.Empty.WithComparers(StringComparer.Ordinal);

    /// <summary>How many texts were compiled, each load of a text not kept.</summary>
    public int Compiles => Volatile.Read(ref _compiles);

    private int _compiles;

    /// <summary>The source's text built from the type kept for it, or compiled by <paramref name="compile"/>, whose type is kept.</summary>
    public object Load(string source, string xaml, Func<object> compile)
    {
        if (_builds.TryGetValue(source, out var kept) && kept.Xaml == xaml)
        {
            return kept.Build();
        }

        Interlocked.Increment(ref _compiles);
        var before = Builders();
        var loaded = compile();
        if (Builders().Except(before).ToList() is [var emitted] && Build(emitted) is { } build)
        {
            ImmutableInterlocked.AddOrUpdate(ref _builds, source, (xaml, build), (_, _) => (xaml, build));
        }
        else
        {
            ImmutableInterlocked.TryRemove(ref _builds, source, out _);
        }

        return loaded;
    }

    private static HashSet<Type> Builders() =>
        Emitted?.GetValue(null) is Assembly assembly ? Types(assembly).Where(static type => type.Name.StartsWith("Builder_", StringComparison.Ordinal)).ToHashSet() : [];

    /// <summary>The types an emitted assembly holds, those a failed compile left unfinished left out.</summary>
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

    [SuppressMessage("Security", "S3011", Justification = "Development only: a class's populate override is a private field the loader sets as it builds the class.")]
    private static Func<object>? Build(Type builder)
    {
        if (builder.GetMethod("__AvaloniaXamlIlPopulate") is not { } populate || populate.GetParameters() is not [_, var target])
        {
            return null;
        }

        var root = target.ParameterType;
        if (root.GetField("!XamlIlPopulateOverride", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) is { } populated)
        {
            return () =>
            {
                var services = XamlIlRuntimeHelpers.CreateRootServiceProviderV3(null);
                populated.SetValue(null, (Action<object>)(instance => populate.Invoke(null, BindingFlags.DoNotWrapExceptions, null, [services, instance], null)));
                try
                {
                    return Activator.CreateInstance(root)!;
                }
                finally
                {
                    populated.SetValue(null, null);
                }
            };
        }

        return builder.GetMethod("__AvaloniaXamlIlBuild") is { } build
            ? () => build.Invoke(null, BindingFlags.DoNotWrapExceptions, null, [XamlIlRuntimeHelpers.CreateRootServiceProviderV3(null)], null)!
            : null;
    }
}
