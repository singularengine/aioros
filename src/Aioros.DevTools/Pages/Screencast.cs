namespace Aioros.DevTools.Pages;

/// <summary>
/// Takes a page's screencast frames. <see cref="Frame"/> runs on the connection's receiving thread and must copy what it
/// keeps before it returns: the frame is acknowledged once it returned, so a slow consumer slows the stream instead of
/// queueing frames, and the bytes are reused for the next frame.
/// </summary>
public interface IScreencastSink
{
    void Frame(ReadOnlySpan<byte> jpeg, ScreencastMetadata metadata);
}

/// <summary>A frame's metadata as Chromium sends it (<c>Page.ScreencastFrameMetadata</c>), in CSS pixels.</summary>
public readonly record struct ScreencastMetadata(double DeviceWidth, double DeviceHeight, double OffsetTop, double PageScaleFactor, double ScrollOffsetX, double ScrollOffsetY, double Timestamp);

/// <summary>A screencast's size and JPEG quality; the frame rate comes from the page's <see cref="ScreencastRate"/>.</summary>
public sealed record ScreencastOptions(int MaxWidth, int MaxHeight, int Quality = 80);

/// <summary>
/// How often a page streams: <see cref="Live"/> sends every frame the compositor produces, <see cref="Throttled"/> every
/// sixth, and <see cref="Parked"/> stops the screencast.
/// </summary>
public enum ScreencastRate
{
    Parked,
    Throttled,
    Live,
}
