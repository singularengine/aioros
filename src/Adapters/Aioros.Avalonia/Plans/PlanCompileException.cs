using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Plans;

/// <summary>
/// A compile of a page's plan that threw, with what the plan was doing and where in the app's XAML, so the reason the engine
/// answers the page names the cause rather than the bare message of what threw.
/// </summary>
public sealed class PlanCompileException : Exception
{
    public PlanCompileException()
    {
    }

    public PlanCompileException(string message)
        : base(message)
    {
    }

    public PlanCompileException(string message, Exception inner)
        : base(message, inner)
    {
    }

    /// <summary>Where in the app's XAML the element the plan was writing is, when it is known.</summary>
    public SourcePosition? At { get; init; }

    /// <summary>
    /// What threw, as a reason reads it: the exception's type, the first method of an Avalonia control or of code outside
    /// Avalonia and .NET it passed through (the control or the app code that was handed a value it refused), and its
    /// message. The library methods below that one are skipped, as the JIT may inline them and leave them off the stack.
    /// </summary>
    public static string Thrown(Exception error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return Thrown(error, new System.Diagnostics.StackTrace(error, false).GetFrames().Select(static frame => frame.GetMethod()));
    }

    internal static string Thrown(Exception error, IEnumerable<System.Reflection.MethodBase?> passed)
    {
        var named = passed.Where(Named).ToList();
        var method = named.Find(Owned) ?? named.FirstOrDefault() ?? error.TargetSite;
        var site = method is not null ? $" in {method.DeclaringType?.Name}.{method.Name}" : string.Empty;
        return $"{error.GetType().Name}{site} ({error.Message})";
    }

    private static bool Owned(System.Reflection.MethodBase? method) =>
        method?.DeclaringType is { } type && (typeof(global::Avalonia.Visual).IsAssignableFrom(type) || type.Namespace is not { } space || !(space == "Avalonia" || space.StartsWith("Avalonia.", StringComparison.Ordinal)));

    private static bool Named(System.Reflection.MethodBase? method) =>
        method?.DeclaringType is { } type && type.Namespace?.StartsWith("System", StringComparison.Ordinal) != true && !type.Name.Contains("ThrowHelper", StringComparison.Ordinal);
}
