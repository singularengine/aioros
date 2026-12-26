using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Input.Raw;
using Avalonia.Interactivity;

namespace Aioros.Avalonia.Events;

/// <summary>
/// Avalonia's own in-process drag source, which the web's Avalonia drags through so a handler's
/// <c>DragDrop.DoDragDropAsync</c> runs as on the desktop: one source for the engine, so a posted drop replays the press
/// its source's handler starts the drag from, reads the data and the effects the handler gave the drag, raises the drag
/// entering and moving over the target, and releases the drag on the target as the mouse button's release does, so
/// Avalonia raises the drop and completes the handler's task with the effect the drop took. Avalonia keeps the source, its
/// state and its locator's registry internal, so they are reached through compile-time bound accessors, which throw if
/// Avalonia renames them.
/// </summary>
internal static class WebDrags
{
    private const string Source = "Avalonia.Platform.InProcessDragSource, Avalonia.Controls";

    private static object? _source;

    /// <summary>Registers the engine's one drag source, on Avalonia's thread once it is set up.</summary>
    public static void Register()
    {
        var source = Create();
        Volatile.Write(ref _source, source);
        Registry(Locator(null))[typeof(IPlatformDragSource)] = () => source;
    }

    /// <summary>The drag a press's handler started while the press was raised, or nothing when it started none.</summary>
    public static Started? Capture(Action press)
    {
        if (Volatile.Read(ref _source) is not { } source)
        {
            return null;
        }

        DataOf(source) = null;
        InitialOf(source) = null;
        press();
        return DataOf(source) is { } data ? new Started(source, data, AllowedOf(source)) : null;
    }

    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "get_CurrentMutable")]
    internal static extern AvaloniaLocator Locator(AvaloniaLocator? locator);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_registry")]
    internal static extern ref Dictionary<Type, Func<object?>> Registry(AvaloniaLocator locator);

    [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
    [return: UnsafeAccessorType(Source)]
    private static extern object Create();

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_draggedData")]
    private static extern ref IDataTransfer? DataOf([UnsafeAccessorType(Source)] object source);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_allowedEffects")]
    private static extern ref DragDropEffects AllowedOf([UnsafeAccessorType(Source)] object source);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_initialInputModifiers")]
    private static extern ref RawInputModifiers? InitialOf([UnsafeAccessorType(Source)] object source);

    /// <summary>A drag a replayed press started: its data and the effects it allows.</summary>
    public sealed class Started(object source, IDataTransfer data, DragDropEffects allowed)
    {
        public IDataTransfer Data { get; } = data;

        public DragDropEffects Allowed { get; } = allowed;

        /// <summary>Releases the drag on the target at a point of the window's, as the mouse button's release does: Avalonia raises the drop there and completes the drag.</summary>
        public void Release(Window window, Interactive target, Point at, KeyModifiers modifiers)
        {
            var device = Device(null);
            LastTarget(device) = target;
            Process(source, Pointer(device, 0, InputRoot(window), RawPointerEventType.LeftButtonUp, at, (RawInputModifiers)(int)modifiers | RawInputModifiers.LeftMouseButton));
            DataOf(source) = null;
        }

        /// <summary>Cancels the drag, as the Escape key does on the desktop: Avalonia completes the handler's task with no effect.</summary>
        public void Abandon()
        {
            Cancel(source);
            DataOf(source) = null;
        }

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "CancelDragging")]
        private static extern void Cancel([UnsafeAccessorType(Source)] object source);

        [UnsafeAccessor(UnsafeAccessorKind.StaticField, Name = "Instance")]
        private static extern ref DragDropDevice Device(DragDropDevice? device);

        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_lastTarget")]
        private static extern ref Interactive? LastTarget(DragDropDevice device);

        [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
        private static extern RawPointerEventArgs Pointer(IInputDevice device, ulong timestamp, IInputRoot root, RawPointerEventType type, Point position, RawInputModifiers inputModifiers);

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ProcessMouseEvents")]
        private static extern void Process([UnsafeAccessorType(Source)] object source, RawPointerEventArgs e);

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_InputRoot")]
        private static extern IInputRoot InputRoot(TopLevel topLevel);
    }
}
