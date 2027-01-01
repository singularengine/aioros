using Avalonia.Controls;

namespace Aioros.Avalonia.Html;

internal interface IControlWriter
{
    bool Handles(Control control);

    /// <summary>
    /// Whether the writer's element is the control's frame and holds its text, so its bound background, padding, corner
    /// radius, text color and size are written in its inline style too; its bound box values always are (<see cref="BoxValues"/>).
    /// </summary>
    bool Looks { get; }

    void Write(HtmlContext context, Control control, ParentKind parent);
}

internal sealed class ControlWriter<T>(Action<HtmlContext, T, ParentKind> write, Func<T, bool>? when = null) : IControlWriter
    where T : Control
{
    public bool Looks { get; init; }

    public bool Handles(Control control) => control is T typed && (when is null || when(typed));

    public void Write(HtmlContext context, Control control, ParentKind parent) => write(context, (T)control, parent);
}
