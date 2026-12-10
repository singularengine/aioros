using Avalonia.Controls;

namespace Aioros.Avalonia.Hosting.Incremental;

/// <summary>The place a control holds in its parent, a panel's children, a decorator's child or a content control's content, which another control can take.</summary>
internal static class Slots
{
    public static bool Fits(Control control) => control.Parent switch
    {
        Panel => true,
        Decorator decorator => ReferenceEquals(decorator.Child, control),
        ContentControl content => ReferenceEquals(content.Content, control),
        _ => false,
    };

    /// <summary>Takes the control out of its parent.</summary>
    public static void Take(Control control)
    {
        switch (control.Parent)
        {
            case Panel panel:
                panel.Children.Remove(control);
                break;
            case Decorator decorator:
                decorator.Child = null;
                break;
            case ContentControl content:
                content.Content = null;
                break;
        }
    }

    /// <summary>Puts <paramref name="replacement"/> where <paramref name="old"/> is, which leaves its parent.</summary>
    public static void Put(Control old, Control replacement)
    {
        switch (old.Parent)
        {
            case Panel panel:
                panel.Children[panel.Children.IndexOf(old)] = replacement;
                break;
            case Decorator decorator:
                decorator.Child = replacement;
                break;
            case ContentControl content:
                content.Content = replacement;
                break;
        }
    }
}
