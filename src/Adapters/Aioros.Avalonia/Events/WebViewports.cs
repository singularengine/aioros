using System.Runtime.CompilerServices;
using Aioros.Runtime.Handlers;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Threading;

namespace Aioros.Avalonia.Events;

/// <summary>
/// The viewport handlers of the app's code, which on the web run on the viewport the browser shows, never on the server's:
/// the server's window is never shown, so its layout would raise them an empty viewport no desktop window raises, and a
/// handler could reveal or hide what the browser has not shown yet. So the server holds them back while it lays the page
/// out: on mounting the page, after the controls' <c>Loaded</c> handlers (which may subscribe more) and after a posted
/// event's handlers, the handlers of the controls the app's code watches (<see cref="HandledEvents.WatchesViewport"/>) are
/// set aside, and the browser's first observation of each control raises them, as the desktop's first layout does. Avalonia
/// keeps a control's viewport handlers in a private field it raises from its layout, so they are moved through a
/// compile-time bound accessor, which throws if Avalonia renames it: Avalonia has no public way to raise the event or to
/// keep its layout from raising it.
/// </summary>
internal static class WebViewports
{
    private static readonly AttachedProperty<EventHandler<EffectiveViewportChangedEventArgs>?> HeldProperty =
        AvaloniaProperty.RegisterAttached<Control, Control, EventHandler<EffectiveViewportChangedEventArgs>?>("AiorosHeldViewports");

    private static readonly HashSet<Control> Pending = [];

    /// <summary>Holds the handlers back after the controls' <c>Loaded</c> handlers, before any layout runs again, on Avalonia's thread once the web engine is set up.</summary>
    public static void Register() => Control.LoadedEvent.AddClassHandler<Control>(static (control, _) => Schedule(control), handledEventsToo: true);

    /// <summary>Sets aside the viewport handlers of the controls under the root the app's code watches.</summary>
    public static void Hold(Control root)
    {
        foreach (var control in Watched(root))
        {
            if (Handlers(control) is { } handlers)
            {
                control.SetValue(HeldProperty, (EventHandler<EffectiveViewportChangedEventArgs>?)Delegate.Combine(control.GetValue(HeldProperty), handlers));
                Handlers(control) = null;
            }
        }
    }

    /// <summary>Gives the controls under the root their handlers back, so the app's code can raise, add or remove them as on the desktop.</summary>
    public static void Restore(Control root)
    {
        foreach (var control in Watched(root))
        {
            if (control.GetValue(HeldProperty) is { } held)
            {
                control.ClearValue(HeldProperty);
                Handlers(control) = (EventHandler<EffectiveViewportChangedEventArgs>?)Delegate.Combine(held, Handlers(control));
            }
        }
    }

    /// <summary>Raises the viewport the browser saw on the control's handlers, as Avalonia's layout does.</summary>
    public static void Raise(Control control, EffectiveViewportChangedEventArgs args) => Handlers(control)?.Invoke(control, args);

    /// <summary>Whether the control has viewport handlers, held or not.</summary>
    public static bool Listens(Layoutable control) => Handlers(control) is not null || control.GetValue(HeldProperty) is not null;

    /// <summary>Drops the control's viewport handlers, which a handler of an earlier post released.</summary>
    public static void Release(Control control)
    {
        control.ClearValue(HeldProperty);
        Handlers(control) = null;
    }

    private static IEnumerable<Control> Watched(Control root) =>
        HandlerSites.All.Any(static site => site.Kind == HandledEvents.Viewport)
            ? root.GetLogicalDescendants().Prepend(root).OfType<Control>().Where(HandledEvents.WatchesViewport)
            : [];

    /// <summary>Holds the handlers of the page the control was loaded in once its <c>Loaded</c> handlers have run, on Avalonia's thread, which owns the pages waiting.</summary>
    private static void Schedule(Control control)
    {
        if (!HandlerSites.All.Any(static site => site.Kind == HandledEvents.Viewport) || TopLevel.GetTopLevel(control) is not Window { Content: Control root }
            || !Aioros.Markup.Web.GetIsWritten(root) || !Pending.Add(root))
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            Pending.Remove(root);
            Hold(root);
        }, DispatcherPriority.Normal);
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_effectiveViewportChanged")]
    private static extern ref EventHandler<EffectiveViewportChangedEventArgs>? Handlers(Layoutable target);
}
