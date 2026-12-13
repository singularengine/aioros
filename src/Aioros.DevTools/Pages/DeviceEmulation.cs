namespace Aioros.DevTools.Pages;

/// <summary>
/// The device a page emulates: its size in CSS pixels, its device pixels per CSS pixel, whether it is a mobile device
/// (the page's <c>meta viewport</c> is honored and its scrollbars overlay), touch (<c>(pointer: coarse)</c>,
/// <c>navigator.maxTouchPoints</c> and touch events), and the user agent it announces, the browser's own when none.
/// </summary>
public sealed record DeviceEmulation(int Width, int Height, double Scale = 1, bool Mobile = false, bool Touch = false, string? UserAgent = null);
