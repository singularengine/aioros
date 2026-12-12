using Avalonia;
using Avalonia.Controls;

namespace ToolkitModels.Modules;

public static class ViewState
{
    public static readonly AttachedProperty<string?> NoteProperty = AvaloniaProperty.RegisterAttached<Control, string?>("Note", typeof(ViewState));

    public static string? GetNote(Control control) => control.GetValue(NoteProperty);

    public static void SetNote(Control control, string? value) => control.SetValue(NoteProperty, value);
}
