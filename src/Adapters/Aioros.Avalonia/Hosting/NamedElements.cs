using System.Reflection;
using Avalonia.Controls;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// Points the fields a control's build generated for its named elements (<c>x:Name</c>) at the elements its namescope holds
/// now, after its text was populated again at run time, as the generated <c>InitializeComponent</c> assigns them after a load.
/// </summary>
internal static class NamedElements
{
    public static void Refresh(Control control)
    {
        if (NameScope.GetNameScope(control) is not { } names)
        {
            return;
        }

        foreach (var field in control.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                     .Where(static field => field.IsDefined(typeof(System.CodeDom.Compiler.GeneratedCodeAttribute), inherit: false)))
        {
            if (names.Find(field.Name) is { } element && field.FieldType.IsInstanceOfType(element))
            {
                field.SetValue(control, element);
            }
        }
    }
}
