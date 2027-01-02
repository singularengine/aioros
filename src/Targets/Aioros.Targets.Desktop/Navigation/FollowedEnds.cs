using Aioros.Markup;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Aioros.Targets.Desktop.Navigation;

/// <summary>
/// Keeps a scroll viewer marked <c>a:Web.FollowsEnd</c> at its end as the web does: it opens there and stays there while its
/// content grows, as long as it was at its end before it grew, and once a command a button of its window ran has settled
/// (<see cref="DesktopNavigator.CommandSettled"/>), it scrolls to its end if its content grew since the press, wherever the
/// user had scrolled, as a chat shows the message just sent; the viewer a pressed button names with <c>a:Web.ScrollsToEnd</c>
/// scrolls to its end then too.
/// </summary>
internal static class FollowedEnds
{
    private static readonly AttachedProperty<double> PressedExtentProperty =
        AvaloniaProperty.RegisterAttached<ScrollViewer, ScrollViewer, double>("AiorosPressedExtent", double.NaN);

    private static readonly AttachedProperty<bool> NamedProperty =
        AvaloniaProperty.RegisterAttached<ScrollViewer, ScrollViewer, bool>("AiorosNamedByPress");

    public static void Attach(Window window, DesktopNavigator navigator)
    {
        window.AddHandler(ScrollViewer.ScrollChangedEvent, (_, args) => Grown(args), RoutingStrategies.Bubble, handledEventsToo: true);
        window.AddHandler(Button.ClickEvent, (_, args) => Pressed(window, args), RoutingStrategies.Bubble, handledEventsToo: true);
        navigator.CommandSettled += (_, _) => Settled(window);
    }

    private static void Grown(ScrollChangedEventArgs args)
    {
        if (args is { Source: ScrollViewer viewer, ExtentDelta.Y: > 0 } && Web.GetFollowsEnd(viewer)
            && viewer.Offset.Y - args.OffsetDelta.Y + viewer.Viewport.Height - args.ViewportDelta.Y >= viewer.Extent.Height - args.ExtentDelta.Y - 1)
        {
            viewer.ScrollToEnd();
        }
    }

    private static void Pressed(Window window, RoutedEventArgs args)
    {
        foreach (var viewer in Followed(window))
        {
            viewer.SetValue(PressedExtentProperty, viewer.Extent.Height);
        }

        if (args.Source is Button { Command: not null } button && Web.GetScrollsToEnd(button) is { Length: > 0 } name && Named(button, name) is { } named)
        {
            named.SetValue(NamedProperty, true);
        }
    }

    private static void Settled(Window window)
    {
        window.UpdateLayout();
        foreach (var viewer in window.GetVisualDescendants().OfType<ScrollViewer>())
        {
            var pressed = viewer.GetValue(PressedExtentProperty);
            if (viewer.GetValue(NamedProperty) || viewer.Extent.Height > pressed + 0.5)
            {
                viewer.ScrollToEnd();
            }

            viewer.ClearValue(PressedExtentProperty);
            viewer.ClearValue(NamedProperty);
        }
    }

    private static IEnumerable<ScrollViewer> Followed(Window window) =>
        window.GetVisualDescendants().OfType<ScrollViewer>().Where(static viewer => Web.GetFollowsEnd(viewer));

    private static ScrollViewer? Named(Button button, string name)
    {
        for (var scope = button.GetVisualParent(); scope is not null; scope = scope.GetVisualParent())
        {
            if (scope.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault(viewer => viewer.Name == name) is { } viewer)
            {
                return viewer;
            }
        }

        return null;
    }
}
