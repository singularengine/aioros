using Aioros.Markup;
using Aioros.Avalonia.Controls;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Aioros.Targets.Desktop.Navigation;

/// <summary>
/// A left click on a control with a local <c>a:Web.Href</c>, inside one, or on a linked run of a text (<see cref="InlineLinks"/>) navigates the window there,
/// in the window or in one of its popups (a flyout's, a context menu's): a popup outside the window's visual tree ends the route of the events
/// raised inside it, since Avalonia routes them from the popup's host to the popup and from there along the popup's visual parents, so the
/// popup follows them for the window its placement target is in.
/// </summary>
internal static class LinkClicks
{
    private static readonly AttachedProperty<DesktopNavigator?> NavigatorProperty =
        AvaloniaProperty.RegisterAttached<Window, Window, DesktopNavigator?>("AiorosLinkNavigator");

    static LinkClicks() =>
        InputElement.PointerReleasedEvent.AddClassHandler<Popup>(static (popup, args) =>
        {
            if (popup.GetVisualParent() is null && TopLevel.GetTopLevel(popup.PlacementTarget ?? popup.Parent as Visual) is Window window && window.GetValue(NavigatorProperty) is { } navigator)
            {
                OnReleased(navigator, args);
            }
        }, RoutingStrategies.Bubble, handledEventsToo: true);

    public static void Attach(Window window, DesktopNavigator navigator)
    {
        window.SetValue(NavigatorProperty, navigator);
        window.AddHandler(InputElement.PointerReleasedEvent, (_, args) => OnReleased(navigator, args), RoutingStrategies.Bubble, handledEventsToo: true);
        window.AddHandler(InputElement.PointerMovedEvent, (_, args) => OnMoved(args), RoutingStrategies.Bubble, handledEventsToo: true);
    }

    private static void OnMoved(PointerEventArgs args)
    {
        if (args.Source is TextBlock text)
        {
            InlineLinks.Hover(text, args.GetPosition(text));
        }
    }

    private static void OnReleased(DesktopNavigator navigator, PointerReleasedEventArgs args)
    {
        if (args.InitialPressMouseButton != MouseButton.Left || args.Source is not Visual source)
        {
            return;
        }

        var link = (source as TextBlock is { } text ? InlineLinks.At(text, args.GetPosition(text)) : null)
            ?? source.GetSelfAndVisualAncestors().OfType<Control>().Select(Web.GetHref).FirstOrDefault(href => href is not null);
        if (link is not null && DesktopRequests.IsLocal(link))
        {
            args.Handled = true;
            Dispatcher.UIThread.Post(() => _ = navigator.TryNavigateAsync(link));
        }
    }
}
