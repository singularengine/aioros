using System.Collections.Immutable;
using Aioros.Development;
using Aioros.Events;
using Aioros.Runtime.Design;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// Shows the texts a tool sends without saving them, through the same reload a saved file takes
/// (<see cref="AvaloniaPageEngine.ReloadAsync"/>), and publishes the same events, so open pages refresh as after a save.
/// Only <paramref name="live"/> sources are shown: pages, layouts, placed views, special pages and the application, the
/// sources the engine reads its shown text from; includes and components never read it (ENGINE-09, ENGINE-16). A control of
/// a project the app references is live too: its class's instances are populated with the text (DESIGN-27).
/// </summary>
public sealed class DesignFeed(Func<ValueTask<AvaloniaPageEngine>> engine, IEventBus bus, IReadOnlySet<string> live, string projectDirectory) : IDesignFeed
{
    /// <summary>The application's source, live in every app.</summary>
    public const string Application = "App.axaml";

    private Task<ImmutableArray<ReferencedProject>>? _references;

    /// <summary>The sources the engine reads its shown texts from, which <see cref="ShownText"/> answers from.</summary>
    public XamlSources? Sources { get; init; }

    public string? ShownText(string source) => Sources?.TextOf(ProjectSources.Normalize(source));

    public async ValueTask<DesignShown> ShowAsync(string source, string xaml, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(xaml);
        source = ProjectSources.Normalize(source);
        return await RefusalAsync(source, xaml) is { } refused ? refused : await ReloadAsync(source, xaml, cancellationToken);
    }

    public async ValueTask<DesignShown> RevertAsync(string source, CancellationToken cancellationToken)
    {
        source = ProjectSources.Normalize(source);
        if ((ProjectSources.PathOf(projectDirectory, source) ?? await LibraryPathAsync(source)) is not { } path)
        {
            return new DesignShown(DesignRefusal.OutsideProject);
        }

        if (!File.Exists(path))
        {
            return new DesignShown(DesignRefusal.UnknownSource);
        }

        var xaml = await File.ReadAllTextAsync(path, cancellationToken);
        return await RefusalAsync(source, xaml) is { } refused ? refused : await ReloadAsync(source, xaml, cancellationToken);
    }

    public async ValueTask<DesignError?> ParseAsync(string xaml, CancellationToken cancellationToken) =>
        await (await engine()).ParseAsync(xaml, cancellationToken) is { } failure ? new DesignError(failure.Message, failure.Line, failure.Column) : null;

    private async ValueTask<DesignShown?> RefusalAsync(string source, string xaml) =>
        ProjectSources.PathOf(projectDirectory, source) is not null
            ? source != Application && !live.Contains(source) ? new DesignShown(DesignRefusal.NotLive) : null
            : await LibraryPathAsync(source) is null ? new DesignShown(DesignRefusal.OutsideProject)
            : !DeclaresControl(xaml) ? new DesignShown(DesignRefusal.NotLive)
            : null;

    /// <summary>The file of a source in the folder of a project the app references, directly or not; none for any other source.</summary>
    private async ValueTask<string?> LibraryPathAsync(string source)
    {
        var projects = await (_references ??= ReferencedProjects.ReadAsync(projectDirectory, CancellationToken.None));
        return ReferencedProjects.Find(projects, projectDirectory, source) is { } library ? Path.Combine(library.Project.Directory, library.Resource) : null;
    }

    /// <summary>Whether a library source's text is a control's: a root with an <c>x:Class</c> that is not a dictionary, a style or the application.</summary>
    private static bool DeclaresControl(string xaml)
    {
        var at = 0;
        while ((at = xaml.IndexOf('<', at)) >= 0 && at + 1 < xaml.Length && xaml[at + 1] is '?' or '!')
        {
            at++;
        }

        if (at < 0)
        {
            return false;
        }

        var name = new string([.. xaml.Skip(at + 1).TakeWhile(static letter => !char.IsWhiteSpace(letter) && letter is not '>' and not '/')]);
        return name is not ("ResourceDictionary" or "Styles" or "Style" or "ControlTheme" or "Application") && xaml.Contains(":Class=\"", StringComparison.Ordinal);
    }

    private async ValueTask<DesignShown> ReloadAsync(string source, string xaml, CancellationToken cancellationToken)
    {
        if (await (await engine()).ReloadAsync(source, xaml, cancellationToken) is { } failure)
        {
            await bus.PublishAsync(new XamlReloadFailed(source, failure.Message, failure.Line, failure.Column), cancellationToken);
            return new DesignShown(DesignRefusal.None, new DesignError(failure.Message, failure.Line, failure.Column), XamlSources.Restyles(xaml));
        }

        await bus.PublishAsync(new XamlReloaded(source), cancellationToken);
        return new DesignShown(DesignRefusal.None, Restyled: XamlSources.Restyles(xaml));
    }
}
