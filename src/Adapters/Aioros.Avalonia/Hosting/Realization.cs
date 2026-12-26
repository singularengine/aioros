using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Hosting;

internal static class Realization
{
    /// <summary>
    /// Lays the page out at the window's size before a command runs, as a shown window has, so a control the command
    /// places from its host's size (an overlay dialog host sizes its mask and centers its dialog in its own box) finds it.
    /// </summary>
    public static void Measure(Window window)
    {
        if (window.Content is Control page)
        {
            Remeasured(page);
            var size = new Size(window.Width, window.Height);
            page.Measure(size);
            page.Arrange(new Rect(size));
        }
    }

    /// <summary>
    /// Shows the window and lays it out as Avalonia does before drawing it, so a control a command placed from its host's
    /// size (an overlay dialog host centers its dialog when it learns its size) lands where the window shows it. The page is
    /// checked for objects of another thread once, before the window is first shown, though a page with overlays is laid out
    /// once per overlay.
    /// </summary>
    public static void LayOut(Window window)
    {
        if (!window.IsVisible)
        {
            ForeignObjects.Refuse(window);
        }

        window.Show();
        if (window.Content is Control page)
        {
            Remeasured(page);
        }

        for (var pass = 0; pass < 2; pass++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    /// <summary>
    /// Measures again every grid without rows or columns: reading a grid's definitions, as the writers do of a child's
    /// grid, gives it definitions its last measure did not see, and Avalonia's <c>Grid.ArrangeOverride</c> then arranges
    /// cells it never built and throws.
    /// </summary>
    private static void Remeasured(Control page)
    {
        foreach (var grid in page.GetSelfAndVisualDescendants().OfType<Grid>().Where(static grid => grid.ColumnDefinitions.Count == 0 && grid.RowDefinitions.Count == 0))
        {
            grid.InvalidateMeasure();
        }
    }

    public static void Realize(Visual visual)
    {
        if (visual is TextBlock or TextBox)
        {
            ((Control)visual).ApplyStyling();
            return;
        }

        if (visual is Control control)
        {
            control.ApplyStyling();
            control.ApplyTemplate();
        }

        foreach (var child in visual.GetVisualChildren().ToList())
        {
            Realize(child);
        }
    }
}
