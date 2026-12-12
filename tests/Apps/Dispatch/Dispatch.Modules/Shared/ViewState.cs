using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;

namespace Dispatch.Shared;

public static class ViewState
{
    public static readonly AttachedProperty<string?> StateProperty =
        AvaloniaProperty.RegisterAttached<Control, string?>("State", typeof(ViewState), defaultBindingMode: BindingMode.TwoWay);

    public static string? GetState(Control control) => control.GetValue(StateProperty);

    public static void SetState(Control control, string? value) => control.SetValue(StateProperty, value);
}
