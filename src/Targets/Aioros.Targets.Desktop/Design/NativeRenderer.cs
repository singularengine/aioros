using System.Collections.Immutable;
using Aioros.Avalonia.Hosting;
using Aioros.Pages;
using Aioros.Routing.Tables;
using Aioros.Runtime.Design;
using Aioros.Targets.Desktop.Navigation;
using Avalonia.Controls;

namespace Aioros.Targets.Desktop.Design;

/// <summary>
/// The headless desktop composition as a renderer for design tools: one window and one navigator per view, each writing
/// its frames to its own ring while it is awake. Every member runs on the UI thread, which owns the views.
/// </summary>
public sealed class NativeRenderer(RendererApp app, IFrameClock clock)
{
    public const string UnknownView = "unknown-view";

    public const string UnknownScenario = "unknown-scenario";

    private readonly RouteTable _routes = app.Pages.Aggregate(RouteTable.Empty, static (table, page) => table.Add(page.Route));

    private ImmutableDictionary<string, NativeView> _views = ImmutableDictionary<string, NativeView>.Empty.WithComparers(StringComparer.Ordinal);

    public RendererApp App => app;

    public event EventHandler<FrameWritten>? FrameWritten;

    public IReadOnlyCollection<string> Views => [.. _views.Keys];

    public Window? WindowOf(string view) => _views.GetValueOrDefault(view)?.Window;

    public string? RingOf(string view) => _views.GetValueOrDefault(view)?.Ring.Path;

    /// <summary>Opens a view on its path at its size, in its theme and on its design data source or scenario, and writes its first frame; a view of the same name is closed first.</summary>
    public async Task<RendererAnswer> OpenAsync(ViewRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Width <= 0 || request.Height <= 0)
        {
            return RendererAnswer.Refuse("invalid-size", $"A view needs a positive size, not {request.Width} × {request.Height}.");
        }

        var pages = app.Pages;
        if (request.Source is { } source)
        {
            var (sourced, refusal) = await SourcedAsync(source, request.Path);
            if (refusal is not null)
            {
                return refusal;
            }

            pages = sourced;
        }
        else if (request.Scenario is { } scenario)
        {
            var page = Routed(request.Path);
            if (page is not null && await Scenarios.ApplyAsync(page, app.ProjectDirectory, scenario) is null)
            {
                return RendererAnswer.Refuse(UnknownScenario, $"'{page.Source}' has no scenario '{scenario}'.");
            }

            var applied = ImmutableArray.CreateBuilder<PageDefinition>(app.Pages.Length);
            foreach (var candidate in app.Pages)
            {
                applied.Add(await Scenarios.ApplyAsync(candidate, app.ProjectDirectory, scenario) ?? candidate);
            }

            pages = applied.MoveToImmutable();
        }

        Close(request.Id);
        var window = new Window { Width = request.Width, Height = request.Height, Title = request.Id };
        if (request.Theme is { } theme)
        {
            window.RequestedThemeVariant = DesktopRequests.Variant(theme, window.ActualThemeVariant);
        }

        var navigator = new DesktopNavigator(window, app.Sources, app.Services, pages, app.NotFound, app.Error) { ThemePerWindow = true, User = DesignUsers.Parse(request.User) ?? new() };
        Directory.CreateDirectory(app.FramesDirectory);
        var ring = FrameRingWriter.Create(Path.Combine(app.FramesDirectory, Name(request.Id) + "-" + Guid.NewGuid().ToString("N") + ".frames"), request.Width * 4 * request.Height);
        var view = new NativeView(request.Id, window, navigator, ring);
        _views = _views.SetItem(request.Id, view);
        window.Show();
        await navigator.TryNavigateAsync(request.Path);
        await ShownAsync(view);
        return RendererAnswer.Ok;
    }

    private PageDefinition? Routed(string path)
    {
        var match = _routes.Match(path.Split('?', 2)[0]);
        return match.IsMatch ? app.Pages.First(candidate => candidate.Route == match.Template) : null;
    }

    /// <summary>
    /// The pages with a design data source applied as the web target applies <c>X-Aioros-Design</c>'s <c>source</c>: the
    /// routed page must have it, every other page that has it takes it, so a view keeps its data as it navigates.
    /// </summary>
    private async Task<(ImmutableArray<PageDefinition> Pages, RendererAnswer? Refusal)> SourcedAsync(string source, string path)
    {
        if (Routed(path) is { } routed && await DesignSources.ApplyAsync(routed, source, app.ProjectDirectory) is { Page: null } refused)
        {
            return ([], refused.Code switch
            {
                DesignSources.UnknownFake => RendererAnswer.Refuse(DesignSources.UnknownFake, $"'{routed.Source}' has no fake '{source[DesignSources.FakePrefix.Length..]}'; its fakes: {(refused.Fakes.IsEmpty ? "none" : string.Join(", ", refused.Fakes))}."),
                DesignSources.UnknownScenario => RendererAnswer.Refuse(DesignSources.UnknownScenario, $"'{routed.Source}' has no scenario '{refused.Scenario}'."),
                DesignSources.NoMock => RendererAnswer.Refuse(DesignSources.NoMock, $"'{routed.Source}' cannot take scenario '{refused.Scenario}' in {string.Join(", ", refused.Slots)}: no contract mock and no loader that reads data{(refused.DataType is { } type ? $"; its text binds {type}, which the running build has no mock for" : string.Empty)}."),
                _ => UnknownSource(source),
            });
        }

        if (source != DesignSources.Real && !source.StartsWith(DesignSources.MockPrefix, StringComparison.Ordinal) && !source.StartsWith(DesignSources.FakePrefix, StringComparison.Ordinal))
        {
            return ([], UnknownSource(source));
        }

        var applied = ImmutableArray.CreateBuilder<PageDefinition>(app.Pages.Length);
        foreach (var candidate in app.Pages)
        {
            applied.Add((await DesignSources.ApplyAsync(candidate, source, app.ProjectDirectory)).Page ?? candidate);
        }

        return (applied.MoveToImmutable(), null);
    }

    private static RendererAnswer UnknownSource(string source) =>
        RendererAnswer.Refuse(DesignSources.UnknownSource, $"'{source}' is none of real, mock:<scenario> and fake:<Type>.");

    /// <summary>Keeps a view awake until its frames settle; the number of frames it wrote, none for an unknown view.</summary>
    public Task<int> WakeAsync(string view, CancellationToken cancellationToken = default) =>
        _views.GetValueOrDefault(view) is { } found ? found.WakeAsync(clock, Raise, cancellationToken) : Task.FromResult(0);

    public RendererAnswer Close(string view)
    {
        if (_views.GetValueOrDefault(view) is not { } found)
        {
            return Unknown(view);
        }

        _views = _views.Remove(view);
        found.Dispose();
        return RendererAnswer.Ok;
    }

    public void CloseAll()
    {
        foreach (var view in _views.Keys)
        {
            Close(view);
        }
    }

    public async Task<RendererAnswer> NavigateAsync(string view, string path)
    {
        if (_views.GetValueOrDefault(view) is not { } found)
        {
            return Unknown(view);
        }

        await found.Navigator.TryNavigateAsync(path);
        await ShownAsync(found);
        return RendererAnswer.Ok;
    }

    public RendererAnswer Theme(string view, string theme)
    {
        if (_views.GetValueOrDefault(view) is not { } found)
        {
            return Unknown(view);
        }

        found.Theme(theme);
        _ = WakeAsync(view);
        return RendererAnswer.Ok;
    }

    public async Task<RendererAnswer> InputAsync(string view, ViewInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (_views.GetValueOrDefault(view) is not { } found)
        {
            return Unknown(view);
        }

        if (!found.Input(input))
        {
            return RendererAnswer.Refuse("invalid-input", $"'{input.Kind}' is not an input a view takes, or misses its key or text.");
        }

        await ShownAsync(found);
        return RendererAnswer.Ok;
    }

    /// <summary>
    /// Shows a source's text in every view, as a saved file is shown, without the fault overlay: an edit that does not parse
    /// answers its error with its position and leaves the views on the last text that did.
    /// </summary>
    public async Task<RendererAnswer> ShowAsync(string source, string xaml)
    {
        ArgumentException.ThrowIfNullOrEmpty(source);
        ArgumentNullException.ThrowIfNull(xaml);
        var previous = app.Sources.TextOf(source);
        var failure = app.Sources.Reload(source, xaml, laidOut: false);
        if (failure is null)
        {
            var shows = XamlSources.Restyles(xaml) || app.Sources.IsLibrary(source) ? null : source;
            var views = _views.Values.ToList();
            failure = Remount(views, shows, xaml);
            if (failure is not null)
            {
                app.Sources.Restore(source, previous);
                Remount(views, shows, previous ?? xaml);
            }

            await Task.WhenAll(views.Select(ShownAsync));
        }

        return failure is null ? RendererAnswer.Ok : new RendererAnswer(Message: failure.Message, Line: failure.Line, Column: failure.Column);
    }

    /// <summary>Loads the views again from an edited source and lays each out where it shows, the one place the edit is built; the first error, when one fails there.</summary>
    private static XamlError? Remount(List<NativeView> views, string? source, string xaml)
    {
        XamlError? failure = null;
        foreach (var view in views)
        {
            try
            {
                view.Navigator.Reload(source);
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                failure ??= XamlSources.Failure(error, xaml);
                continue;
            }

            failure ??= XamlSources.LayOut(view.Window, xaml);
        }

        return failure;
    }

    /// <summary>Builds every open view's page again, in the window it has, as an applied C# edit needs.</summary>
    public async Task ReloadAsync()
    {
        var views = _views.Values.ToList();
        foreach (var view in views)
        {
            view.Navigator.Reload(null);
        }

        await Task.WhenAll(views.Select(ShownAsync));
    }

    /// <summary>Shows the text saved on disk for a source again.</summary>
    public async Task<RendererAnswer> RevertAsync(string source)
    {
        ArgumentException.ThrowIfNullOrEmpty(source);
        var path = app.ProjectDirectory is { } project ? Path.GetFullPath(Path.Combine(project, source)) : null;
        return path is not null && File.Exists(path)
            ? await ShowAsync(source, await File.ReadAllTextAsync(path))
            : RendererAnswer.Refuse("unknown-source", $"'{source}' is not saved in the app's folder.");
    }

    public byte[]? Capture(string view) => _views.GetValueOrDefault(view)?.Capture();

    private Task ShownAsync(NativeView view) => view.ShownAsync(clock, Raise, CancellationToken.None);

    private void Raise(FrameWritten frame) => FrameWritten?.Invoke(this, frame);

    private static RendererAnswer Unknown(string view) => RendererAnswer.Refuse(UnknownView, $"No view is named '{view}'.");

    private static string Name(string view) => string.Concat(view.Select(static letter => char.IsAsciiLetterOrDigit(letter) ? letter : '-'));
}
