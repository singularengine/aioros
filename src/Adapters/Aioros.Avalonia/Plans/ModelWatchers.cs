using System.ComponentModel;
using System.Reflection;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Plans;

/// <summary>
/// The app's own control whose code handles its model's <c>PropertyChanged</c> (a page's code-behind that rebuilds a text's
/// inlines when the model changes, Helix's strand): what that code sets follows the model where no binding says so, so a
/// plan, which writes what is not bound as it was when it was recorded, would keep the first render's. Bindings subscribe
/// through Avalonia's own objects, so a handler whose target is an app's control, or a lambda's closure holding one, is the page's code.
/// </summary>
internal static class ModelWatchers
{
    /// <summary>The first app's control handling the <c>PropertyChanged</c> of a model the page shows (its own, a layout's, a view's), and its handler; or null.</summary>
    public static (Control Control, string Handler)? Of(Control root) =>
        root.GetSelfAndVisualDescendants().OfType<Control>().Select(static control => control.DataContext).OfType<INotifyPropertyChanged>().Distinct()
            .Select(Handlers).OfType<PropertyChangedEventHandler>()
            .SelectMany(static handlers => handlers.GetInvocationList())
            .Select(static handler => (Control: Owner(handler.Target), Handler: handler))
            .Where(static entry => entry.Control is { } control && !UnseenProperties.Owned(control.GetType().Assembly))
            .Select(static entry => ((Control Control, string Handler)?)(entry.Control!, entry.Control!.GetType().Name + (entry.Handler.Method.Name.Contains('<', StringComparison.Ordinal) ? "'s lambda" : "." + entry.Handler.Method.Name)))
            .FirstOrDefault();

    /// <summary>
    /// The control whose code a handler is: its target, or the control a lambda's closure holds (the lab's Waypoint, whose
    /// code-behind subscribes a lambda that moves its popup to the picked marker), C#'s compiler keeping the captured
    /// <c>this</c> and locals as fields of a class of its own.
    /// </summary>
    private static Control? Owner(object? target) => target switch
    {
        Control control => control,
        { } closure when closure.GetType().IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), inherit: false) =>
            closure.GetType().GetRuntimeFields().Where(static field => !field.IsStatic).Select(field => field.GetValue(closure)).OfType<Control>().FirstOrDefault(),
        _ => null,
    };

    private static PropertyChangedEventHandler? Handlers(INotifyPropertyChanged model)
    {
        for (var type = model.GetType(); type is not null; type = type.BaseType)
        {
            if (type.GetRuntimeFields().FirstOrDefault(field => !field.IsStatic && field.FieldType == typeof(PropertyChangedEventHandler)) is { } field)
            {
                return field.GetValue(model) as PropertyChangedEventHandler;
            }
        }

        return null;
    }
}
