using System.IO;
using Microsoft.Build.Framework;

namespace Aioros.BuildTasks.ClientSecrets;

/// <summary>
/// Fails a client installer's publish with <c>AIOROS047</c> when a published text file holds a value that looks like a
/// secret, or when its client settings name one; it names the file, the line and the key, never the value. The project's
/// <c>AiorosSecretScanAllow</c> items allow a finding by its file and its key or a pattern on its value, one by one.
/// </summary>
public sealed class ClientSecretCheck : Microsoft.Build.Utilities.Task
{
    private const string Remedy = "everything in the client installer reaches every user of the installed app, so keep it on the server (its appsettings.json, user secrets or environment) and reach it through a server function";

    private const string Allowing = "if it is not a secret, allow it with <AiorosSecretScanAllow Include=\"{0}\" Key=\"...\" /> or Pattern=\"...\"";

    /// <summary>The publish folder.</summary>
    [Required]
    public string PublishDirectory { get; set; } = string.Empty;

    /// <summary>The client settings file, relative to the publish folder, whose keys are checked as well.</summary>
    public string Settings { get; set; } = "appsettings.Client.json";

    /// <summary>The <c>AiorosSecretScanAllow</c> items: a published file with the <c>Key</c> or the <c>Pattern</c> it allows.</summary>
    public ITaskItem[] Allow { get; set; } = [];

    public override bool Execute()
    {
        var allowances = SecretAllowances.From(Allow);
        foreach (var file in allowances.Problems)
        {
            Log.LogError(null, "AIOROS047", null, null, 0, 0, 0, 0, $"The AiorosSecretScanAllow entry for '{file}' must name a Key (a configuration path) or a Pattern (a regular expression the value matches): an entry allows the findings it names, never a whole file.");
        }

        if (Log.HasLoggedErrors)
        {
            return false;
        }

        foreach (var found in PublishedSecrets.Find(PublishDirectory, Settings, allowances))
        {
            var message = Message(found);
            Log.LogError(null, "AIOROS047", null, Path.Combine(PublishDirectory, found.File), found.Line, found.Column, 0, 0, message);
        }

        foreach (var file in allowances.Unused)
        {
            Log.LogWarning(null, "AIOROS047", null, null, 0, 0, 0, 0, $"The AiorosSecretScanAllow entry for '{file}' allows nothing; remove it, so it cannot hide a secret added later.");
        }

        return !Log.HasLoggedErrors;
    }

    private static string Message(Found found)
    {
        var allow = Allowing.Replace("{0}", found.File);
        if (found.Unchecked)
        {
            return $"'{found.File}' could not be checked: matching it took longer than {(int)SecretFormats.Timeout.TotalSeconds} seconds, so the client installer is not published; check the file, and the patterns of its AiorosSecretScanAllow entries.";
        }

        return found.Key is { } key && found.Kind is null
            ? $"'{found.File}' names '{key}', which looks like a secret or a connection string; {Remedy}; {allow}."
            : $"'{found.File}' holds a value that looks like {found.Kind}{(found.Encoded ? ", encoded in base64," : string.Empty)}{(found.Key is { } at ? " at '" + at + "'" : string.Empty)}; {Remedy}; {allow}.";
    }
}
