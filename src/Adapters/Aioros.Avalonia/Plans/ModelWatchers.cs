using System.ComponentModel;
using System.Reflection;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Plans;

/// <summary>
/// The app's own control whose code handles its model's <c>PropertyChanged</c> (a page's code-behind that rebuilds a text's
/// inlines when the model changes, Helix's strand): what that code sets follows the model where no binding says so, so a
/// plan, which writes what is not bound as it was when it was recorded, would keep the first render's. Bindings subscribe
/// through Avalonia's own objects, so a handler whose target is an app's control is the page's code.
/// </summary>
internal static class ModelWatchers
{
    /// <summary>The first app's control handling the <c>PropertyChanged</c> of a model the page shows (its own, a layout's, a view's), and its handler; or null.</summary>
    public static (Control Control, string Handler)? Of(Control root) =>
        root.GetSelfAndVisualDescendants().OfType<Control>().Select(static control => control.DataContext).OfType<INotifyPropertyChanged>().Distinct()
            .Select(Handlers).OfType<PropertyChangedEventHandler>()
            .SelectMany(static handlers => handlers.GetInvocationList())
            .Where(static handler => handler.Target is Control control && !UnseenProperties.Owned(control.GetType().Assembly))
            .Select(static handler => ((Control Control, string Handler)?)((Control)handler.Target!, $"{handler.Method.DeclaringType?.Name}.{handler.Method.Name}"))
            .FirstOrDefault();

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
