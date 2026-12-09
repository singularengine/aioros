namespace Aioros.DevTools.Pages;

/// <summary>What a pointer does: <c>Input.dispatchMouseEvent</c>'s <c>mousePressed</c>, <c>mouseReleased</c>, <c>mouseMoved</c> and <c>mouseWheel</c>.</summary>
public enum PointerAction
{
    Moved,
    Pressed,
    Released,
    Wheel,
}

/// <summary>A pointer's button, as <c>Input.dispatchMouseEvent</c> names it.</summary>
public enum PointerButton
{
    None,
    Left,
    Middle,
    Right,
}

/// <summary>A pointer or wheel event at a point in the page's CSS pixels.</summary>
public readonly record struct PointerInput(PointerAction Action, double X, double Y, PointerButton Button = PointerButton.None, int ClickCount = 0, double DeltaX = 0, double DeltaY = 0, int Modifiers = 0);

/// <summary>What a touch does: <c>Input.dispatchTouchEvent</c>'s <c>touchStart</c>, <c>touchMove</c>, <c>touchEnd</c> and <c>touchCancel</c>.</summary>
public enum TouchAction
{
    Start,
    Move,
    End,
    Cancel,
}

/// <summary>A key going down or up, as <c>Input.dispatchKeyEvent</c> takes it; <see cref="Text"/> is what a key down types.</summary>
public readonly record struct KeyInput(bool Down, string Key, string Code, int VirtualKeyCode, string? Text = null, int Modifiers = 0);
