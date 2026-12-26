using System.Globalization;
using System.Runtime.CompilerServices;
using Aioros.Avalonia.Hosting;
using Aioros.Avalonia.Html;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;

namespace Aioros.Avalonia.Events;

/// <summary>
/// Runs an event a page's code handles, which the browser posts in <c>_evt</c> (<c>token|kind|arguments</c>), on the page
/// instance the server renders: it builds Avalonia's own arguments from the browser's (the position relative to the control,
/// the modifiers, the pointer's type, the key, the viewport) and raises the event on the control the token names, as
/// Avalonia's input raises it, so the same handler runs as on the desktop; what it changes is answered as a command's is.
/// A drop replays the press its source's handler starts the drag from, and the drag events on the target with the data
/// that handler put in the drag (<see cref="WebDrags"/>). A post naming a control that does not handle the kind is refused.
/// </summary>
internal static class EventPosts
{
    /// <summary>The status of a post without a button: rendered, after raising the event it posts, which a control that does not handle it refuses.</summary>
    public static PostStatus RaisePosted(Window window, Control root, FormFields fields, IReadOnlyDictionary<string, string> form) =>
        !form.TryGetValue(HandlerForms.EventField, out var posted) || Raise(window, root, fields, posted) ? PostStatus.Rendered : PostStatus.Conflict;

    /// <summary>Raises the posted event on the control at this index of the page's fields; whether the control handles it.</summary>
    public static bool Raise(Window window, Control root, FormFields fields, string posted)
    {
        var parts = posted.Split('|');
        if (parts.Length < 3 || parts[1].Length != 1 || Find(fields, parts[0]) is not { } control
            || HandledEvents.Of(control).IndexOf(parts[1][0] == HandledEvents.Hovered ? HandledEvents.Dragged : parts[1][0], StringComparison.Ordinal) < 0)
        {
            return false;
        }

        Hosting.Realization.Measure(window);
        var before = ControlEffects.Snapshot(root);
        WebViewports.Restore(root);
        var running = PageClock.Running(control);
        var raised = parts[1][0] switch
        {
            HandledEvents.Viewport => Viewport(control, parts[2]),
            HandledEvents.Drawn => Numbers(parts[2], 1) is [var width] && Html.Vectors.DrawnWidths.Take(control, width),
            HandledEvents.KeyUp => KeyUp(control, posted.Split('|', 6)),
            HandledEvents.Dragged => parts.Length == 5 && Target(fields, parts[3]) is { } target && Drop(window, control, parts[2], target, parts[4]),
            HandledEvents.Hovered => parts.Length == 7 && Hover(window, control, parts[2], (Target(fields, parts[3]), parts[4]), (Target(fields, parts[5]), parts[6])),
            HandledEvents.Held => posted.Split('|', 4) is [_, _, var state, var at] && Hold(window, control, state, at),
            HandledEvents.Swiped => posted.Split('|', 4) is [_, _, var steps, var end] && Swipe(control, steps, end),
            HandledEvents.Pulled => control is RefreshContainer container && Raised(container.RequestRefresh),
            var kind => Pointer(window, control, kind, parts[2]),
        };
        running?.Dispose();
        WebViewports.Hold(root);
        Dispatcher.UIThread.RunJobs();
        if (parts[1][0] != HandledEvents.Hovered)
        {
            ControlEffects.Record(root, before);
        }

        return raised;
    }

    private static Control? Find(FormFields fields, string token) =>
        token.Length == 0 ? null : Enumerable.Range(0, fields.Count).Where(index => fields.IsButton(index) && !fields.IsInert(index) && fields.Named(index, token)).Select(index => fields[index]).FirstOrDefault();

    private static Control? Target(FormFields fields, string token) =>
        Find(fields, token) is { } target && HandledEvents.Of(target).Contains(HandledEvents.Dropped, StringComparison.Ordinal) ? target : null;

    /// <summary>The viewport the browser saw, in the control's coordinates (<c>x,y,width,height</c>), handed to the control's handlers.</summary>
    private static bool Viewport(Control control, string text) =>
        Numbers(text, 4) is { } rect && Raised(() => WebViewports.Raise(control, new EffectiveViewportChangedEventArgs(new Rect(rect[0], rect[1], Math.Max(0, rect[2]), Math.Max(0, rect[3])))));

    /// <summary>
    /// A pointer entering or leaving the control, raised on it as Avalonia raises them; or a tap, a double tap or a context
    /// request, raised on the element under the pointer, from which it bubbles through the control to its ancestors, as
    /// Avalonia's gestures raise them: at <c>x,y,modifiers,pointer,width,height</c>, the last two the control's size in the browser.
    /// </summary>
    private static bool Pointer(Window window, Control control, char kind, string text)
    {
        if (Press(text) is not { } press)
        {
            return false;
        }

        if (kind == HandledEvents.Pressed)
        {
            return control is global::Avalonia.Controls.Primitives.ColorSpectrum spectrum && press.Size is { } size && Forms.ColorPicks.Pick(spectrum, press.At, size);
        }

        var (element, at) = kind is HandledEvents.Entered or HandledEvents.Exited ? (control, press.At) : HitTargets.At(control, press.At, press.Size);
        var released = kind == HandledEvents.Context ? PointerUpdateKind.RightButtonReleased : PointerUpdateKind.LeftButtonReleased;
        if (ArgsOf(window, element, kind, press with { At = at }, released) is not { } args)
        {
            return false;
        }

        element.RaiseEvent(args);
        return true;
    }

    private static global::Avalonia.Interactivity.RoutedEventArgs? ArgsOf(Window window, Interactive element, char kind, Pressed press, PointerUpdateKind released) => kind switch
    {
        HandledEvents.Entered => PointerArgs(window, element, InputElement.PointerEnteredEvent, press, PointerUpdateKind.Other),
        HandledEvents.Exited => PointerArgs(window, element, InputElement.PointerExitedEvent, press, PointerUpdateKind.Other),
        HandledEvents.Tapped => new TappedEventArgs(InputElement.TappedEvent, PointerArgs(window, element, InputElement.PointerReleasedEvent, press, released)),
        HandledEvents.DoubleTapped => new TappedEventArgs(InputElement.DoubleTappedEvent, PointerArgs(window, element, InputElement.PointerReleasedEvent, press, released)),
        HandledEvents.Context => new ContextRequestedEventArgs(PointerArgs(window, element, InputElement.PointerReleasedEvent, press, released)),
        _ => null,
    };

    /// <summary>
    /// A press held on the control, its state <c>s</c>, <c>e</c> or <c>c</c> at <c>x,y,modifiers,pointer,width,height</c>,
    /// raised on the element under the pointer as Avalonia's <c>Gestures</c> raises it there: where that element allows a
    /// hold (<c>IsHoldingEnabled</c>, and <c>IsHoldWithMouseEnabled</c> for a mouse), <c>Holding</c> started, then
    /// completed with <c>RightTapped</c>, or cancelled by a move; where it does not, its release is the tap the browser
    /// did not send, since it waited to know whether the press would hold.
    /// </summary>
    private static bool Hold(Window window, Control control, string state, string text)
    {
        if (state is not ("s" or "e" or "c") || Press(text) is not { } press)
        {
            return false;
        }

        var (element, at) = HitTargets.At(control, press.At, press.Size);
        var holds = element is InputElement input && InputElement.GetIsHoldingEnabled(input) && (press.Type != PointerType.Mouse || InputElement.GetIsHoldWithMouseEnabled(input));
        var pointer = PointerArgs(window, element, InputElement.PointerReleasedEvent, press with { At = at }, PointerUpdateKind.LeftButtonReleased);
        if (!holds)
        {
            if (state == "e")
            {
                element.RaiseEvent(new TappedEventArgs(InputElement.TappedEvent, pointer));
            }

            return true;
        }

        element.RaiseEvent(Holding(state switch { "s" => HoldingState.Started, "e" => HoldingState.Completed, _ => HoldingState.Canceled }, at, press.Type, pointer));
        if (state == "e")
        {
            element.RaiseEvent(new TappedEventArgs(InputElement.RightTappedEvent, pointer));
        }

        return true;
    }

    [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
    private static extern HoldingRoutedEventArgs Holding(HoldingState state, Point position, PointerType type, PointerEventArgs pointer);

    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "GetNextFreeId")]
    private static extern int NextSwipe(SwipeGestureEventArgs? owner);

    /// <summary>
    /// A swipe let go on the control, which holds the recognizer: its steps <c>dx,dy,vx,vy;…</c> as the recognizer measures
    /// them (the delta from the last point to the new one, the velocity it averages), then <c>vx,vy</c>, its velocity as it
    /// was let go, raised as Avalonia's <c>SwipeGestureRecognizer</c> raises them on its element, with one gesture's id.
    /// </summary>
    private static bool Swipe(Control control, string steps, string end)
    {
        var moves = steps.Split(';', StringSplitOptions.RemoveEmptyEntries);
        if (moves.Length is 0 or > MostSteps || Numbers(end, 2) is not [var vx, var vy] || moves.Select(move => Numbers(move, 4)).ToList() is var read && read.Contains(null))
        {
            return false;
        }

        var id = NextSwipe(null);
        foreach (var step in read)
        {
            control.RaiseEvent(new SwipeGestureEventArgs(id, new Vector(step![0], step[1]), new Vector(step[2], step[3])));
        }

        control.RaiseEvent(new SwipeGestureEndedEventArgs(id, new Vector(vx, vy)));
        return true;
    }

    /// <summary>The most steps a swipe's post carries: the browser merges the later ones into its last.</summary>
    private const int MostSteps = 64;

    /// <summary>
    /// A key released in the control: <c>modifiers|code|key|x,y,width,height</c>, the key's W3C code, the text the browser
    /// names it by and the center of the focused element in the control, raised on the focusable element there, from which
    /// it bubbles, as Avalonia raises a key on the focused element.
    /// </summary>
    private static bool KeyUp(Control control, string[] parts)
    {
        if (parts.Length < 5 || !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var modifiers))
        {
            return false;
        }

        var place = parts.Length == 6 ? Numbers(parts[5], 4) : null;
        var element = place is null ? control : HitTargets.Focused(control, new Point(place[0], place[1]), new Size(place[2], place[3]));
        var physical = WebKeys.Physical(parts[3]);
        element.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyUpEvent,
            Source = element,
            Key = WebKeys.Key(physical, parts[4]),
            PhysicalKey = physical,
            KeySymbol = parts[4].Length == 1 || char.IsSurrogatePair(parts[4], 0) ? parts[4] : null,
            KeyModifiers = (KeyModifiers)(modifiers & 15),
            KeyDeviceType = KeyDeviceType.Keyboard,
        });
        return true;
    }

    /// <summary>
    /// A drag from the source to the target: the press its handler starts the drag from, at <c>x,y,modifiers,pointer</c> on
    /// the source, then, with the data the handler put in the drag, the drag entering, moving over and dropping on the
    /// element under the pointer in the target at <c>x,y,width,height</c> on it, each offered the effects the drag allows, as
    /// Avalonia's in-process drag raises them.
    /// </summary>
    private static bool Drop(Window window, Control source, string from, Control target, string to)
    {
        var (drag, modifiers, valid) = Start(window, source, from);
        if (drag is null)
        {
            return valid;
        }

        if (Place(target, to) is not { } over)
        {
            drag.Abandon();
            return false;
        }

        Drag(over, DragDrop.DragEnterEvent, drag, modifiers);
        Drag(over, DragDrop.DragOverEvent, drag, modifiers);
        drag.Release(window, over.Element, Root(window, over.Element, over.At), modifiers);
        return true;
    }

    /// <summary>
    /// A drag moving from one target to another, or off every target, which the browser posts when the target under the
    /// pointer changes: the press its handler starts the drag from, then the drag leaving the element it was over and
    /// entering and moving over the element under the pointer in the new target, as Avalonia's in-process drag raises them
    /// as the pointer moves; the drag is then cancelled, as the drop's post starts it again, and nothing it changed is kept.
    /// </summary>
    private static bool Hover(Window window, Control source, string from, (Control? Target, string At) left, (Control? Target, string At) entered)
    {
        var (drag, modifiers, valid) = Start(window, source, from);
        if (drag is null)
        {
            return valid;
        }

        if (left.Target is not null && Place(left.Target, left.At) is { } was)
        {
            Drag(was, DragDrop.DragLeaveEvent, drag, modifiers);
        }

        if (entered.Target is not null && Place(entered.Target, entered.At) is { } now)
        {
            Drag(now, DragDrop.DragEnterEvent, drag, modifiers);
            Drag(now, DragDrop.DragOverEvent, drag, modifiers);
        }

        drag.Abandon();
        Dispatcher.UIThread.RunJobs();
        return true;
    }

    /// <summary>Replays the press on the source: the drag its handler started, if any, and whether the press could be read.</summary>
    private static (WebDrags.Started? Drag, KeyModifiers Modifiers, bool Valid) Start(Window window, Control source, string from)
    {
        if (Press(from) is not { } press)
        {
            return (null, default, false);
        }

        var properties = new PointerPointProperties(Raw(press.Modifiers) | RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
        var pressed = new PointerPressedEventArgs(source, new global::Avalonia.Input.Pointer(global::Avalonia.Input.Pointer.GetNextFreeId(), press.Type, true), window, Root(window, source, press.At), 0, properties, press.Modifiers, 1);
        var drag = WebDrags.Capture(() => source.RaiseEvent(pressed));
        if (drag is null)
        {
            return (null, default, true);
        }

        Dispatcher.UIThread.RunJobs();
        return (drag, press.Modifiers, true);
    }

    private static (Interactive Element, Point At)? Place(Control target, string text) =>
        text.Split(',') is { Length: 4 } && Numbers(text, 4) is { } place ? HitTargets.At(target, new Point(place[0], place[1]), new Size(place[2], place[3]))
        : Numbers(text, 2) is { } at ? (target, new Point(at[0], at[1]))
        : null;

    private static void Drag((Interactive Element, Point At) over, global::Avalonia.Interactivity.RoutedEvent<DragEventArgs> routed, WebDrags.Started drag, KeyModifiers modifiers) =>
        over.Element.RaiseEvent(new DragEventArgs(routed, drag.Data, over.Element, over.At, modifiers) { RoutedEvent = routed, DragEffects = drag.Allowed });

    private static PointerEventArgs PointerArgs(Window window, Interactive element, global::Avalonia.Interactivity.RoutedEvent routed, Pressed press, PointerUpdateKind update) =>
        new(routed, element, new global::Avalonia.Input.Pointer(global::Avalonia.Input.Pointer.GetNextFreeId(), press.Type, true), window, Root(window, element, press.At), 0, new PointerPointProperties(Raw(press.Modifiers), update), press.Modifiers);

    private static Point Root(Window window, Interactive element, Point at) => (element as Visual)?.TranslatePoint(at, window) ?? at;

    private static RawInputModifiers Raw(KeyModifiers modifiers) => (RawInputModifiers)(int)modifiers;

    /// <summary>
    /// A pointer's <c>x,y,modifiers,pointer[,width,height]</c>: its position on the control, Avalonia's key modifiers,
    /// <c>m</c>, <c>t</c> or <c>p</c> for a mouse, a touch or a pen, and the control's size in the browser.
    /// </summary>
    private static Pressed? Press(string text)
    {
        var parts = text.Split(',');
        return parts.Length is 4 or 6 && Numbers(parts[0] + "," + parts[1], 2) is { } at && int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var modifiers)
            && (parts.Length == 4 || Numbers(parts[4] + "," + parts[5], 2) is not null)
            ? new Pressed(new Point(at[0], at[1]), (KeyModifiers)(modifiers & 15), parts[3] switch { "t" => PointerType.Touch, "p" => PointerType.Pen, _ => PointerType.Mouse },
                parts.Length == 6 && Numbers(parts[4] + "," + parts[5], 2) is { } size ? new Size(size[0], size[1]) : null)
            : null;
    }

    private sealed record Pressed(Point At, KeyModifiers Modifiers, PointerType Type, Size? Size);


    private static double[]? Numbers(string text, int count)
    {
        var parts = text.Split(',');
        var numbers = new double[count];
        for (var index = 0; index < count; index++)
        {
            if (parts.Length != count || !double.TryParse(parts[index], NumberStyles.Float, CultureInfo.InvariantCulture, out numbers[index]) || !double.IsFinite(numbers[index]))
            {
                return null;
            }
        }

        return numbers;
    }

    private static bool Raised(Action raise)
    {
        raise();
        return true;
    }
}
