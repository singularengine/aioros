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
    /// What threw, as a reason reads it: the exception's type, the first method outside .NET's own libraries and throw
    /// helpers it passed through (the library code that was handed a value it refused), and its message.
    /// </summary>
    public static string Thrown(Exception error)
    {
        ArgumentNullException.ThrowIfNull(error);
        var method = new System.Diagnostics.StackTrace(error, false).GetFrames().Select(static frame => frame.GetMethod()).FirstOrDefault(Named) ?? error.TargetSite;
        var site = method is not null ? $" in {method.DeclaringType?.Name}.{method.Name}" : string.Empty;
        return $"{error.GetType().Name}{site} ({error.Message})";
    }

    private static bool Named(System.Reflection.MethodBase? method) =>
        method?.DeclaringType is { } type && type.Namespace?.StartsWith("System", StringComparison.Ordinal) != true && !type.Name.Contains("ThrowHelper", StringComparison.Ordinal);
}
