using System.Collections.Immutable;
using Aioros.Avalonia.Hosting;
using Aioros.Pages;
using Aioros.Targets.Desktop.Design;
using Aioros.Targets.Desktop.Tests.Navigation;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;

namespace Aioros.Targets.Desktop.Tests.Design;

public sealed class Counter
{
    public Counter() => Count = new RelayCommand(() => Clicks++);

    public int Clicks { get; private set; }

    public IRelayCommand Count { get; }
}

public sealed record Titled(string Title);

/// <summary>A control that counts how often it joins a window, each instance kept by its tag.</summary>
public sealed class Joins : Control
{
    private static ImmutableDictionary<string, Joins> s_made = ImmutableDictionary<string, Joins>.Empty;

    public int Joined { get; private set; }

    public static Joins? Tagged(string tag) => s_made.GetValueOrDefault(tag);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Joined++;
        if (Tag is string tag)
        {
            ImmutableInterlocked.AddOrUpdate(ref s_made, tag, this, (_, _) => this);
        }
    }
}

/// <summary>A control that throws when it is measured.</summary>
public sealed class Throws : Control
{
    protected override Size MeasureOverride(Size availableSize) => throw new InvalidOperationException("Throws was measured.");
}

/// <summary>A renderer over pages written in a project folder of their own, its frames in a folder of their own, moving a frame each time it is asked, after yielding the UI thread.</summary>
internal sealed class RendererHarness : IAsyncDisposable
{
    public const string Head = "<UserControl xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:m=\"using:Aioros.Targets.Desktop.Tests.Design\"";

    private readonly DirectoryInfo _project = Directory.CreateTempSubdirectory("aioros-renderer-");

    private readonly DirectoryInfo _frames = Directory.CreateTempSubdirectory("aioros-frames-");

    private readonly DesktopFixture _fixture;

    private readonly NextFrame _clock = new();

    public RendererHarness(DesktopFixture fixture, PageDefinition[] pages, IServiceProvider? services = null)
    {
        _fixture = fixture;
        Sources = new XamlSources(typeof(RendererHarness).Assembly, _project.FullName);
        App = new RendererApp(Sources, services ?? new NoServices(), [.. pages], null, null, _project.FullName, _frames.FullName);
        Renderer = new NativeRenderer(App, _clock);
    }

    public XamlSources Sources { get; }

    public RendererApp App { get; }

    public IFrameClock Clock => _clock;

    public NativeRenderer Renderer { get; }

    public string Frames => _frames.FullName;

    /// <summary>How many frames the renderer asked for.</summary>
    public int Ticks => _clock.Ticks;

    /// <summary>Runs on each frame, before the UI thread's pending work.</summary>
    public Action? OnTick
    {
        get => _clock.OnTick;
        set => _clock.OnTick = value;
    }

    public static string Text(string text) => Head + "><TextBlock Text=\"" + text + "\" /></UserControl>";

    public static PageDefinition Page(string route, string source, Func<IServiceProvider, object?> model) => new(route, source, model, []);

    public async Task WriteAsync(string source, string xaml)
    {
        await WriteFileAsync(source, xaml);
        Sources.Override(source, xaml);
    }

    public async Task WriteFileAsync(string relative, string text)
    {
        var path = Path.Combine(_project.FullName, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, text);
    }

    public static IReadOnlyList<string> Texts(Window window)
    {
        DesktopFixture.Settle(window);
        return [.. window.GetVisualDescendants().OfType<TextBlock>().Select(static text => text.Text ?? string.Empty).Where(static text => text.Length > 0)];
    }

    public async ValueTask DisposeAsync()
    {
        await _fixture.OnUiAsync(() =>
        {
            Renderer.CloseAll();
            return Task.FromResult(true);
        });
        _project.Delete(recursive: true);
        _frames.Delete(recursive: true);
    }

    private sealed class NextFrame : IFrameClock
    {
        public int Ticks { get; private set; }

        public Action? OnTick { get; set; }

        public async ValueTask NextAsync(CancellationToken cancellationToken)
        {
            await Task.Yield();
            Ticks++;
            OnTick?.Invoke();
            Dispatcher.UIThread.RunJobs();
        }
    }

    private sealed class NoServices : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }
}
