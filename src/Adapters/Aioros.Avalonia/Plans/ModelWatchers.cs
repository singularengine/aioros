using System.ComponentModel;
using System.Reflection;
using Avalonia.Controls;

namespace Aioros.Avalonia.Plans;

/// <summary>
/// The app's own control whose code handles its model's <c>PropertyChanged</c> (a page's code-behind that rebuilds a text's
/// inlines when the model changes, Helix's strand): what that code sets follows the model where no binding says so, so a
/// plan, which writes what is not bound as it was when it was recorded, would keep the first render's. Bindings subscribe
/// through Avalonia's own objects, so a handler whose target is an app's control is the page's code.
/// </summary>
internal static class ModelWatchers
{
    public static (Control Control, string Handler)? Of(Control root)
    {
        if (root.DataContext is not INotifyPropertyChanged model || Handlers(model) is not { } handlers)
        {
            return null;
        }

        return handlers.GetInvocationList().Where(handler => handler.Target is Control control && !UnseenProperties.Owned(control.GetType().Assembly))
            .Select(handler => ((Control Control, string Handler)?)((Control)handler.Target!, $"{handler.Method.DeclaringType?.Name}.{handler.Method.Name}"))
            .FirstOrDefault();
    }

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
