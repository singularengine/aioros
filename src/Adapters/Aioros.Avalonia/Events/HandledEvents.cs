using System.Runtime.CompilerServices;
using Aioros.Avalonia.Html;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Events;

/// <summary>
/// The discrete input events the app's own code handles on a control (a page's code-behind, a control of the app's), which
/// the browser sends the server so the same handler runs there: each a letter in the control's <c>data-aioros-events</c>,
/// beside the token a post names it by (<c>data-aioros-event</c>), as Phoenix LiveView marks an element with its
/// <c>phx-</c> bindings. Only the app's handlers count: a handler Avalonia or Aioros adds itself (a context menu's, a
/// virtualizing panel's, a template part's) is the framework's own, which the web does in the browser, so a page whose
/// code handles nothing writes no mark and loads no script. Avalonia keeps a control's handlers private, so they are read
/// through compile-time bound accessors, which throw if Avalonia renames them, and from an event route of the control's own.
/// </summary>
internal static class HandledEvents
{
    public const char Viewport = 'v';
    public const char Entered = 'e';
    public const char Exited = 'x';
    public const char Tapped = 't';
    public const char DoubleTapped = 'd';
    public const char Context = 'c';
    public const char KeyUp = 'k';
    public const char Dragged = 'g';
    public const char Dropped = 'o';

    private static readonly (char Kind, RoutedEvent Event)[] Routed =
    [
        (Entered, InputElement.PointerEnteredEvent),
        (Exited, InputElement.PointerExitedEvent),
        (Tapped, InputElement.TappedEvent),
        (DoubleTapped, InputElement.DoubleTappedEvent),
        (Context, InputElement.ContextRequestedEvent),
        (KeyUp, InputElement.KeyUpEvent),
        (Dragged, InputElement.PointerPressedEvent),
    ];

    private static readonly RoutedEvent[] Drops = [DragDrop.DragEnterEvent, DragDrop.DragOverEvent, DragDrop.DropEvent];

    /// <summary>The letters of the events the app's code handles on the control, in a fixed order; empty when it handles none.</summary>
    public static string Of(Control control)
    {
        if (control.TemplatedParent is not null)
        {
            return string.Empty;
        }

        var kinds = new System.Text.StringBuilder();
        if (Viewports(control).Length > 0)
        {
            kinds.Append(Viewport);
        }

        foreach (var (kind, routed) in Routed)
        {
            if (Handles(control, routed) && !Framework(control, kind))
            {
                kinds.Append(kind);
            }
        }

        if (DropsHere(control))
        {
            kinds.Append(Dropped);
        }

        return kinds.ToString();
    }

    /// <summary>Writes the marks of the events the app's code handles on the control, with the token its posts name it by.</summary>
    public static void Write(HtmlContext context, Control control)
    {
        if (Of(control) is not { Length: > 0 } kinds)
        {
            return;
        }

        context.Plan.Literal($" data-aioros-events=\"{kinds}\" data-aioros-event=\"");
        var fixedId = context.Fields.Add(control, button: true);
        context.Plan.Id(button: true, fixedId: fixedId);
        context.Plan.Literal("\"");
    }

    /// <summary>The app's handlers of the control's viewport changes, which Avalonia keeps as a plain event.</summary>
    public static Delegate[] Viewports(Layoutable control) =>
        ViewportHandlers(control) is { } handlers ? [.. handlers.GetInvocationList().Where(static handler => !OfFramework(handler))] : [];

    /// <summary>Raises a viewport change on the control's own handlers, as Avalonia's layout does.</summary>
    public static void RaiseViewport(Layoutable control, EffectiveViewportChangedEventArgs args) => ViewportHandlers(control)?.Invoke(control, args);

    /// <summary>
    /// Whether a handler of the app's subscribes to the routed event on the control. Avalonia lists a control's handlers
    /// only on an event route of its own, whose items are private structs, so the route's two references (the event and
    /// its list) and each item's three (the target, the handler and its adapter) are read by their kind, and checked once
    /// against a handler of a known control, so an Avalonia that lays them out otherwise fails at the first page.
    /// </summary>
    public static bool Handles(Interactive control, RoutedEvent routed) => Probe.Verified && Subscribed(control, routed).Any(static handler => !OfFramework(handler));

    private static List<Delegate> Subscribed(Interactive control, RoutedEvent routed)
    {
        using var route = new EventRoute(routed);
        AddToRoute(control, routed, route);
        if (!route.HasHandlers)
        {
            return [];
        }

        var references = Unsafe.As<Pair>(route);
        if ((references.First as System.Collections.IList ?? references.Second as System.Collections.IList) is not { } items)
        {
            return [];
        }

        var handlers = new List<Delegate>(items.Count);
        foreach (var item in items)
        {
            var parts = Unsafe.As<Triple>(item);
            if (new[] { parts.First, parts.Second, parts.Third }.OfType<Delegate>().FirstOrDefault(static part => part is not Action<Delegate, object, RoutedEventArgs>) is { } handler)
            {
                handlers.Add(handler);
            }
        }

        return handlers;
    }

    /// <summary>
    /// Whether the control takes drops for the app's code: it allows them where its parent does not, and it or an ancestor
    /// handles a drag event; the lists of <see cref="Controls.Drag"/> are the framework's own.
    /// </summary>
    private static bool DropsHere(Control control) =>
        DragDrop.GetAllowDrop(control) && !(control.GetVisualParent() is Control parent && DragDrop.GetAllowDrop(parent)) && !Controls.Drag.IsTarget(control)
        && control.GetVisualAncestors().Prepend(control).OfType<Interactive>().Any(static target => Array.Exists(Drops, routed => Handles(target, routed)));

    /// <summary>Whether a handler of this kind on the control is one Avalonia or Aioros adds: a context menu's or a context flyout's, a drag list's press.</summary>
    private static bool Framework(Control control, char kind) =>
        (kind == Context && (control.ContextMenu is not null || control.ContextFlyout is not null))
        || (kind == Dragged && Controls.Drag.GetItem(control) is not null);

    private static readonly string[] Libraries = ["Aioros.Cosmo", "Aioros.Pictor", "Aioros.Graphs", "Aioros.Markup"];

    private static bool OfFramework(Delegate handler) =>
        (handler.Target?.GetType() ?? handler.Method.DeclaringType) is { } type
        && (type.Assembly == typeof(HandledEvents).Assembly || type.Namespace is "Avalonia" || (type.Namespace?.StartsWith("Avalonia.", StringComparison.Ordinal) ?? false)
            || Array.Exists(Libraries, library => type.Assembly.GetName().Name is { } name && (name == library || name.StartsWith(library + ".", StringComparison.Ordinal))));

    private sealed class Pair(object? first, object? second)
    {
        public object? First { get; } = first;

        public object? Second { get; } = second;
    }

    private sealed class Triple(object? first, object? second, object? third)
    {
        public object? First { get; } = first;

        public object? Second { get; } = second;

        public object? Third { get; } = third;
    }

    private static class Probe
    {
        public static readonly bool Verified = Check();

        private static bool Check()
        {
            var border = new Border();
            EventHandler<TappedEventArgs> handler = static (_, _) => { };
            border.Tapped += handler;
            return Subscribed(border, InputElement.TappedEvent) is [var found] && ReferenceEquals(found, handler)
                ? true
                : throw new InvalidOperationException("Avalonia's event routes are laid out otherwise: the app's handlers cannot be read.");
        }
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "AddToEventRoute")]
    private static extern void AddToRoute(Interactive target, RoutedEvent routedEvent, EventRoute route);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_effectiveViewportChanged")]
    private static extern ref EventHandler<EffectiveViewportChangedEventArgs>? ViewportHandlers(Layoutable target);
}
