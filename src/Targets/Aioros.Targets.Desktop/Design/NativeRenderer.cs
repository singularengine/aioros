using Avalonia.Controls;

namespace Aioros.Targets.Desktop.Design;

/// <summary>
/// The headless desktop composition as a renderer for design tools: one window and one navigator per view, each writing
/// its frames to its own ring while it is awake. Every member runs on the UI thread, which owns the views.
/// </summary>
public sealed class NativeRenderer(RendererApp app, IFrameClock clock)
{
    public RendererApp App => app;

    public IFrameClock Clock => clock;

    public event EventHandler<FrameWritten>? FrameWritten;

    public IReadOnlyCollection<string> Views => [];

    public Window? WindowOf(string view) => null;

    public string? RingOf(string view) => null;

    public Task<RendererAnswer> OpenAsync(ViewRequest request) => Task.FromResult(RendererAnswer.Ok);

    public Task<int> WakeAsync(string view, CancellationToken cancellationToken = default) => Task.FromResult(0);

    public RendererAnswer Close(string view) => RendererAnswer.Ok;

    public void CloseAll()
    {
    }

    public Task<RendererAnswer> NavigateAsync(string view, string path) => Task.FromResult(RendererAnswer.Ok);

    public RendererAnswer Theme(string view, string theme) => RendererAnswer.Ok;

    public Task<RendererAnswer> InputAsync(string view, ViewInput input) => Task.FromResult(RendererAnswer.Ok);

    public Task<RendererAnswer> ShowAsync(string source, string xaml) => Task.FromResult(RendererAnswer.Ok);

    public Task<RendererAnswer> RevertAsync(string source) => Task.FromResult(RendererAnswer.Ok);

    public byte[]? Capture(string view) => null;

    internal void Raise(FrameWritten frame) => FrameWritten?.Invoke(this, frame);
}
