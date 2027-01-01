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
/// popup follows them for the window its placement target is in. A button with an address follows it on its <c>Click</c>,
/// which Avalonia raises for a left click, for Enter and for Space, as its <c>HyperlinkButton</c> opens its
/// <c>NavigateUri</c>; the pointer leaves that link to the click, so a click navigates once. Any other element with an
/// address follows it on Enter while it has the focus, and not on Space, as an HTML link does.
/// </summary>
internal static class LinkClicks
{
    private static readonly AttachedProperty<DesktopNavigator?> NavigatorProperty =
        AvaloniaProperty.RegisterAttached<Window, Window, DesktopNavigator?>("AiorosLinkNavigator");

    static LinkClicks()
    {
        InputElement.PointerReleasedEvent.AddClassHandler<Popup>(static (popup, args) => Inside(popup, navigator => OnReleased(navigator, args)), RoutingStrategies.Bubble, handledEventsToo: true);
        Button.ClickEvent.AddClassHandler<Popup>(static (popup, args) => Inside(popup, navigator => OnClicked(navigator, args)), RoutingStrategies.Bubble, handledEventsToo: true);
        InputElement.KeyDownEvent.AddClassHandler<Popup>(static (popup, args) => Inside(popup, navigator => OnKeyDown(navigator, args)));
    }

    public static void Attach(Window window, DesktopNavigator navigator)
    {
        window.SetValue(NavigatorProperty, navigator);
        window.AddHandler(InputElement.PointerReleasedEvent, (_, args) => OnReleased(navigator, args), RoutingStrategies.Bubble, handledEventsToo: true);
        window.AddHandler(InputElement.PointerMovedEvent, (_, args) => OnMoved(args), RoutingStrategies.Bubble, handledEventsToo: true);
        window.AddHandler(Button.ClickEvent, (_, args) => OnClicked(navigator, args), RoutingStrategies.Bubble, handledEventsToo: true);
        window.AddHandler(InputElement.KeyDownEvent, (_, args) => OnKeyDown(navigator, args));
    }

    private static void Inside(Popup popup, Action<DesktopNavigator> follow)
    {
        if (popup.GetVisualParent() is null && TopLevel.GetTopLevel(popup.PlacementTarget ?? popup.Parent as Visual) is Window window && window.GetValue(NavigatorProperty) is { } navigator)
        {
            follow(navigator);
        }
    }

    private static void OnClicked(DesktopNavigator navigator, RoutedEventArgs args)
    {
        if (args.Source is Button button && Web.GetHref(button) is { } link)
        {
            Follow(navigator, link);
        }
    }

    private static void OnKeyDown(DesktopNavigator navigator, KeyEventArgs args)
    {
        if (args is { Key: Key.Enter, KeyModifiers: KeyModifiers.None, Source: Control control and not Button } && Web.GetHref(control) is { } link && DesktopRequests.IsLocal(link))
        {
            args.Handled = true;
            Follow(navigator, link);
        }
    }

    private static void Follow(DesktopNavigator navigator, string link)
    {
        if (DesktopRequests.IsLocal(link))
        {
            Dispatcher.UIThread.Post(() => _ = navigator.TryNavigateAsync(link));
        }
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

        var owner = source.GetSelfAndVisualAncestors().OfType<Control>().FirstOrDefault(control => Web.GetHref(control) is not null);
        var link = (source as TextBlock is { } text ? InlineLinks.At(text, args.GetPosition(text)) : null) ?? (owner is null or Button ? null : Web.GetHref(owner));
        if (link is not null && DesktopRequests.IsLocal(link))
        {
            args.Handled = true;
            Follow(navigator, link);
        }
    }
}
