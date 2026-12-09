using Aioros.Development;
using Aioros.Events;
using Aioros.Runtime.Design;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// Shows the texts a tool sends without saving them, through the same reload a saved file takes
/// (<see cref="AvaloniaPageEngine.ReloadAsync"/>), and publishes the same events, so open pages refresh as after a save.
/// Only <paramref name="live"/> sources are shown: pages, layouts, placed views, special pages and the application, the
/// sources the engine reads its shown text from; includes and components never read it (ENGINE-09, ENGINE-16).
/// </summary>
public sealed class DesignFeed(Func<ValueTask<AvaloniaPageEngine>> engine, IEventBus bus, IReadOnlySet<string> live, string projectDirectory) : IDesignFeed
{
    /// <summary>The application's source, live in every app.</summary>
    public const string Application = "App.axaml";

    public async ValueTask<DesignShown> ShowAsync(string source, string xaml, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(xaml);
        source = ProjectSources.Normalize(source);
        return Refusal(source) is { } refused ? refused : await ReloadAsync(source, xaml, cancellationToken);
    }

    public async ValueTask<DesignShown> RevertAsync(string source, CancellationToken cancellationToken)
    {
        source = ProjectSources.Normalize(source);
        if (ProjectSources.PathOf(projectDirectory, source) is not { } path)
        {
            return new DesignShown(DesignRefusal.OutsideProject);
        }

        if (!File.Exists(path))
        {
            return new DesignShown(DesignRefusal.UnknownSource);
        }

        return Refusal(source) is { } refused ? refused : await ReloadAsync(source, await File.ReadAllTextAsync(path, cancellationToken), cancellationToken);
    }

    public async ValueTask<DesignError?> ParseAsync(string xaml, CancellationToken cancellationToken) =>
        await (await engine()).ParseAsync(xaml, cancellationToken) is { } failure ? new DesignError(failure.Message, failure.Line, failure.Column) : null;

    private DesignShown? Refusal(string source) =>
        ProjectSources.PathOf(projectDirectory, source) is null ? new DesignShown(DesignRefusal.OutsideProject)
        : source != Application && !live.Contains(source) ? new DesignShown(DesignRefusal.NotLive)
        : null;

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
