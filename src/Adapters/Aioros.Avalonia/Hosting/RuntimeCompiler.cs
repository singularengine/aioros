using System.Reflection;
using Avalonia.Markup.Xaml;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// Avalonia's run-time XAML loader with a bounded memory: the loader adds the types of every compile to one collectible
/// dynamic module it keeps in static fields for the life of the process, so a design session that pushes many texts kept
/// every text's types. After every <see cref="Limit"/> compiles its state is dropped and built again on the next compile,
/// so the older module and its types are freed once no control built from them is alive.
/// </summary>
internal static class RuntimeCompiler
{
    /// <summary>How many compiles share one dynamic module before the loader's state is replaced.</summary>
    public const int Limit = 32;

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "S3011", Justification = "The loader's state has no public reset; it is only dropped, so the loader builds it again as on its first compile.")]
    private static readonly FieldInfo[] State = [.. typeof(AvaloniaRuntimeXamlLoader).Assembly
        .GetType("Avalonia.Markup.Xaml.XamlIl.AvaloniaXamlIlRuntimeCompiler")?
        .GetFields(BindingFlags.Static | BindingFlags.NonPublic)
        .Where(static field => field.Name.StartsWith("_sre", StringComparison.Ordinal) || field.Name == "_ignoresAccessChecksFromAttribute") ?? []];

    private static int _compiles;

    public static object Load(RuntimeXamlLoaderDocument document, RuntimeXamlLoaderConfiguration configuration)
    {
        if (Interlocked.Increment(ref _compiles) % Limit == 0)
        {
            foreach (var field in State)
            {
                field.SetValue(null, null);
            }
        }

        return AvaloniaRuntimeXamlLoader.Load(document, configuration);
    }
}
