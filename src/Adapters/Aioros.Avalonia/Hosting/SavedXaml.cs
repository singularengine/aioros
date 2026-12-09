namespace Aioros.Avalonia.Hosting;

/// <summary>A saved XAML file reloaded and what came of it.</summary>
public sealed record SavedReload(string Xaml, XamlError? Failure);

/// <summary>
/// Reloads a saved <c>.axaml</c> file as a file watcher reports it, never reporting a failure of a text the file no longer
/// holds: an editor that truncates a file before writing it leaves it empty or half written for a moment, and the watcher
/// reports the same save again once it is written.
/// </summary>
public static class SavedXaml
{
    /// <summary>
    /// Reloads the file's text; nothing while it is empty. When the text fails and the file holds another text by then,
    /// that one is reloaded instead, so a failure is only reported for the text the file still holds.
    /// </summary>
    public static async ValueTask<SavedReload?> ReloadAsync(string path, Func<string, ValueTask<XamlError?>> reload, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reload);
        var xaml = await File.ReadAllTextAsync(path, cancellationToken);
        while (xaml.Length > 0)
        {
            var failure = await reload(xaml);
            if (failure is null)
            {
                return new SavedReload(xaml, null);
            }

            var now = await File.ReadAllTextAsync(path, cancellationToken);
            if (now == xaml)
            {
                return new SavedReload(xaml, failure);
            }

            xaml = now;
        }

        return null;
    }
}
