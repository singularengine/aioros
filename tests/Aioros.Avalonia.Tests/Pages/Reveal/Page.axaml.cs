using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.LogicalTree;

namespace Aioros.Avalonia.Tests.Pages;

public sealed partial class RevealPage : UserControl
{
    public RevealPage()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            foreach (var section in this.GetLogicalDescendants().OfType<Border>().Where(static border => border.Classes.Contains("reveal")))
            {
                section.EffectiveViewportChanged += OnViewport;
            }
        };
    }

    private static void OnViewport(object? sender, EffectiveViewportChangedEventArgs e)
    {
        if (sender is Border section && e.EffectiveViewport.Bottom > section.Bounds.Height * 0.15 && e.EffectiveViewport.Top < section.Bounds.Height * 0.85)
        {
            section.Classes.Add("shown");
            section.EffectiveViewportChanged -= OnViewport;
        }
    }
}
