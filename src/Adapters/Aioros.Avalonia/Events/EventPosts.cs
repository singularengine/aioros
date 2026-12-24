using System.Globalization;
using Aioros.Avalonia.Html;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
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
        if (parts.Length < 3 || parts[1].Length != 1 || Find(fields, parts[0]) is not { } control || HandledEvents.Of(control).IndexOf(parts[1][0], StringComparison.Ordinal) < 0)
        {
            return false;
        }

        var before = ControlEffects.Snapshot(root);
        var raised = parts[1][0] switch
        {
            HandledEvents.Viewport => Viewport(control, parts[2]),
            HandledEvents.KeyUp => KeyUp(control, posted.Split('|', 5)),
            HandledEvents.Dragged => parts.Length == 5 && Find(fields, parts[3]) is { } target && Drop(window, control, parts[2], target, parts[4]),
            var kind => Pointer(window, control, kind, parts[2]),
        };
        Dispatcher.UIThread.RunJobs();
        ControlEffects.Record(root, before);
        return raised;
    }

    private static Control? Find(FormFields fields, string token) =>
        Enumerable.Range(0, fields.Count).Where(index => fields.IsButton(index) && !fields.IsInert(index) && fields.Named(index, token)).Select(index => fields[index]).FirstOrDefault();

    /// <summary>The viewport the browser saw, in the control's coordinates (<c>x,y,width,height</c>), handed to the control's handlers.</summary>
    private static bool Viewport(Control control, string text) =>
        Numbers(text, 4) is { } rect && Raised(() => HandledEvents.RaiseViewport(control, new EffectiveViewportChangedEventArgs(new Rect(rect[0], rect[1], Math.Max(0, rect[2]), Math.Max(0, rect[3])))));

    /// <summary>A pointer entering or leaving the control, a tap, a double tap or a context request, at <c>x,y,modifiers,pointer</c>.</summary>
    private static bool Pointer(Window window, Control control, char kind, string text)
    {
        if (Press(text) is not { } press)
        {
            return false;
        }

        var released = kind == HandledEvents.Context ? PointerUpdateKind.RightButtonReleased : PointerUpdateKind.LeftButtonReleased;
        if (ArgsOf(window, control, kind, press, released) is not { } args)
        {
            return false;
        }

        control.RaiseEvent(args);
        return true;
    }

    private static global::Avalonia.Interactivity.RoutedEventArgs? ArgsOf(Window window, Control control, char kind, (Point At, KeyModifiers Modifiers, PointerType Type) press, PointerUpdateKind released) => kind switch
    {
        HandledEvents.Entered => PointerArgs(window, control, InputElement.PointerEnteredEvent, press, PointerUpdateKind.Other),
        HandledEvents.Exited => PointerArgs(window, control, InputElement.PointerExitedEvent, press, PointerUpdateKind.Other),
        HandledEvents.Tapped => new TappedEventArgs(InputElement.TappedEvent, PointerArgs(window, control, InputElement.PointerReleasedEvent, press, released)),
        HandledEvents.DoubleTapped => new TappedEventArgs(InputElement.DoubleTappedEvent, PointerArgs(window, control, InputElement.PointerReleasedEvent, press, released)),
        HandledEvents.Context => new ContextRequestedEventArgs(PointerArgs(window, control, InputElement.PointerReleasedEvent, press, released)),
        _ => null,
    };

    /// <summary>A key released over the control: <c>modifiers|code|key</c>, the key's W3C code and the text the browser names it by.</summary>
    private static bool KeyUp(Control control, string[] parts)
    {
        if (parts.Length != 5 || !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var modifiers))
        {
            return false;
        }

        var physical = WebKeys.Physical(parts[3]);
        control.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyUpEvent,
            Source = control,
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
    /// target at <c>x,y</c> on it, each offered the effects the drag allows, as Avalonia's in-process drag raises them.
    /// </summary>
    private static bool Drop(Window window, Control source, string from, Control target, string to)
    {
        if (Press(from) is not { } press || Numbers(to, 2) is not { } at || !HandledEvents.Of(target).Contains(HandledEvents.Dropped, StringComparison.Ordinal))
        {
            return false;
        }

        var properties = new PointerPointProperties(Raw(press.Modifiers) | RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
        var pressed = new PointerPressedEventArgs(source, new global::Avalonia.Input.Pointer(global::Avalonia.Input.Pointer.GetNextFreeId(), press.Type, true), window, Root(window, source, press.At), 0, properties, press.Modifiers, 1);
        var drag = WebDrags.Capture(() => source.RaiseEvent(pressed));
        if (drag is null)
        {
            return true;
        }

        Dispatcher.UIThread.RunJobs();
        var point = new Point(at[0], at[1]);
        Drag(target, DragDrop.DragEnterEvent, drag, point, press.Modifiers);
        Drag(target, DragDrop.DragOverEvent, drag, point, press.Modifiers);
        drag.Release(window, target, Root(window, target, point), press.Modifiers);
        return true;
    }

    private static void Drag(Control target, global::Avalonia.Interactivity.RoutedEvent<DragEventArgs> routed, WebDrags.Started drag, Point point, KeyModifiers modifiers) =>
        target.RaiseEvent(new DragEventArgs(routed, drag.Data, target, point, modifiers) { RoutedEvent = routed, DragEffects = drag.Allowed });

    private static PointerEventArgs PointerArgs(Window window, Control control, global::Avalonia.Interactivity.RoutedEvent routed, (Point At, KeyModifiers Modifiers, PointerType Type) press, PointerUpdateKind update) =>
        new(routed, control, new global::Avalonia.Input.Pointer(global::Avalonia.Input.Pointer.GetNextFreeId(), press.Type, true), window, Root(window, control, press.At), 0, new PointerPointProperties(Raw(press.Modifiers), update), press.Modifiers);

    private static Point Root(Window window, Control control, Point at) => control.TranslatePoint(at, window) ?? at;

    private static RawInputModifiers Raw(KeyModifiers modifiers) => (RawInputModifiers)(int)modifiers;

    /// <summary>A pointer's <c>x,y,modifiers,pointer</c>: its position on the control, Avalonia's key modifiers and <c>m</c>, <c>t</c> or <c>p</c> for a mouse, a touch or a pen.</summary>
    private static (Point At, KeyModifiers Modifiers, PointerType Type)? Press(string text)
    {
        var parts = text.Split(',');
        return parts.Length == 4 && Numbers(parts[0] + "," + parts[1], 2) is { } at && int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var modifiers)
            ? (new Point(at[0], at[1]), (KeyModifiers)(modifiers & 15), parts[3] switch { "t" => PointerType.Touch, "p" => PointerType.Pen, _ => PointerType.Mouse })
            : null;
    }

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
