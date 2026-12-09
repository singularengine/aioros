using System.Collections.Immutable;
using Aioros.Avalonia.Hosting;
using Aioros.Pages;
using Aioros.Targets.Desktop.Design;
using Aioros.Targets.Desktop.Tests.Navigation;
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

/// <summary>A renderer over pages written in a project folder of their own, its frames in a folder of their own, moving a frame each time it is asked.</summary>
internal sealed class RendererHarness : IDisposable
{
    public const string Head = "<UserControl xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:m=\"using:Aioros.Targets.Desktop.Tests.Design\"";

    private readonly DirectoryInfo _project = Directory.CreateTempSubdirectory("aioros-renderer-");

    private readonly DirectoryInfo _frames = Directory.CreateTempSubdirectory("aioros-frames-");

    public RendererHarness(PageDefinition[] pages, IServiceProvider? services = null)
    {
        Sources = new XamlSources(typeof(RendererHarness).Assembly, _project.FullName);
        Renderer = new NativeRenderer(new RendererApp(Sources, services ?? new NoServices(), [.. pages], null, null, _project.FullName, _frames.FullName), new NextFrame());
    }

    public XamlSources Sources { get; }

    public NativeRenderer Renderer { get; }

    public string Frames => _frames.FullName;

    public static string Text(string text) => Head + "><TextBlock Text=\"" + text + "\" /></UserControl>";

    public static PageDefinition Page(string route, string source, Func<IServiceProvider, object?> model) => new(route, source, model, []);

    public void Write(string source, string xaml)
    {
        var path = Path.Combine(_project.FullName, source);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, xaml);
        Sources.Override(source, xaml);
    }

    public void WriteFile(string relative, string text)
    {
        var path = Path.Combine(_project.FullName, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    public static IReadOnlyList<string> Texts(Window window)
    {
        DesktopFixture.Settle(window);
        return [.. window.GetVisualDescendants().OfType<TextBlock>().Select(static text => text.Text ?? string.Empty).Where(static text => text.Length > 0)];
    }

    public void Dispose()
    {
        Renderer.CloseAll();
        _project.Delete(recursive: true);
        _frames.Delete(recursive: true);
    }

    private sealed class NextFrame : IFrameClock
    {
        public ValueTask NextAsync(CancellationToken cancellationToken)
        {
            Dispatcher.UIThread.RunJobs();
            return ValueTask.CompletedTask;
        }
    }

    private sealed class NoServices : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }
}
