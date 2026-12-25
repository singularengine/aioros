using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Plans;

/// <summary>
/// The properties of an app's own control that draws nothing (a toaster watching a bound list to show window
/// notifications): a direct <c>Control</c> of the app, with no writer, no visual children and no render of its own, is an
/// empty box whatever its own properties hold, so a binding of one of them reaches no HTML and the plan need not follow
/// it. What such a control shows elsewhere (a notification card) is the engine's, as every post of a page holding a
/// notification manager is (<see cref="Runtime.Rendering.CompiledPage.Notices"/>).
/// </summary>
internal static class UnseenProperties
{
    public static bool Unseen(AvaloniaObject target, AvaloniaProperty property) =>
        target is Control control && control.GetType().BaseType == typeof(Control) && !Owned(property.OwnerType.Assembly) && !Owned(control.GetType().Assembly)
        && Html.ControlWriters.For(control) is null && !control.GetVisualChildren().Any() && !Draws(control.GetType());

    /// <summary>Whether an assembly is Avalonia's or the framework's own.</summary>
    public static bool Owned(Assembly assembly) => Hosting.AssemblyNames.Of(assembly) is var name && (name.StartsWith("Avalonia", StringComparison.Ordinal) || Framework.Contains(name));

    private static readonly string[] Framework = ["Aioros", "Aioros.Avalonia", "Aioros.Markup"];

    private static bool Draws(Type type) => type.GetMethod(nameof(Visual.Render), BindingFlags.Instance | BindingFlags.Public)?.DeclaringType != typeof(Visual);
}
