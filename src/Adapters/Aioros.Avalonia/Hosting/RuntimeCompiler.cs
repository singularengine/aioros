using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.CompilerServices;
using Avalonia.Markup.Xaml;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// Avalonia's run-time XAML loader with a bounded memory: the loader adds the types of every compile to one collectible
/// dynamic module it keeps in static fields for the life of the process, so a design session that pushes many texts kept
/// every text's types. After every <see cref="Limit"/> compiles its state is dropped and built again on the next compile,
/// so the older module and its types are freed once no control built from them is alive. A template the loader builds
/// calls its module's code through a function pointer, which keeps no module alive, so every object a compile builds
/// keeps the module that built it (<see cref="Keep"/>): a template a page still holds never calls freed code.
/// </summary>
internal static class RuntimeCompiler
{
    /// <summary>How many compiles share one dynamic module before the loader's state is replaced.</summary>
    public const int Limit = 32;

    private const string Compiler = "Avalonia.Markup.Xaml.XamlIl.AvaloniaXamlIlRuntimeCompiler";

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "S3011", Justification = "The loader's state has no public reset; it is only dropped, so the loader builds it again as on its first compile.")]
    private static readonly FieldInfo[] State = [.. typeof(AvaloniaRuntimeXamlLoader).Assembly
        .GetType(Compiler)?
        .GetFields(BindingFlags.Static | BindingFlags.NonPublic)
        .Where(static field => field.Name.StartsWith("_sre", StringComparison.Ordinal) || field.Name == "_ignoresAccessChecksFromAttribute") ?? []];

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "S3011", Justification = "Development only: the loader keeps the module it emits into in a private field.")]
    private static readonly FieldInfo? Emitting = typeof(AvaloniaRuntimeXamlLoader).Assembly.GetType(Compiler)?.GetField("_sreAsm", BindingFlags.Static | BindingFlags.NonPublic);

    private static readonly ConditionalWeakTable<object, Modules> Kept = [];

    private static int _compiles;

    /// <summary>The dynamic module the loader emits into now, none before its first compile.</summary>
    public static Assembly? Module => Emitting?.GetValue(null) as Assembly;

    public static object Load(RuntimeXamlLoaderDocument document, RuntimeXamlLoaderConfiguration configuration)
    {
        if (Interlocked.Increment(ref _compiles) % Limit == 0)
        {
            foreach (var field in State)
            {
                field.SetValue(null, null);
            }
        }

        return Keep(AvaloniaRuntimeXamlLoader.Load(document, configuration), Module);
    }

    /// <summary>
    /// Keeps <paramref name="module"/> alive as long as <paramref name="built"/> is: every template the module built holds
    /// the root it was built for, so the module lives while any of them can still be built.
    /// </summary>
    public static object Keep(object built, Assembly? module)
    {
        if (module is not null)
        {
            Kept.AddOrUpdate(built, Kept.TryGetValue(built, out var modules) ? modules.With(module) : new Modules([module]));
        }

        return built;
    }

    private sealed record Modules(ImmutableHashSet<Assembly> All)
    {
        public Modules With(Assembly module) => All.Contains(module) ? this : new Modules(All.Add(module));
    }
}
