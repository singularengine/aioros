using System.IO;
using Microsoft.Build.Framework;

namespace Aioros.BuildTasks.ClientSecrets;

/// <summary>
/// Fails a client installer's publish with <c>AIOROS047</c> when a published text file holds a value that looks like a
/// secret, or when its client settings name one; it names the file, the line and the key, never the value. The project's
/// <c>AiorosSecretScanAllow</c> items allow one finding at a time, in the file they name: by its key, by a pattern its whole
/// value matches, or by its value's SHA-256, the only way to allow a provider's key; nothing allows a private key.
/// </summary>
public sealed class ClientSecretCheck : Microsoft.Build.Utilities.Task
{
    private const string Remedy = "everything in the client installer reaches every user of the installed app, so keep it on the server (its appsettings.json, user secrets or environment) and reach it through a server function";


    /// <summary>The publish folder.</summary>
    [Required]
    public string PublishDirectory { get; set; } = string.Empty;

    /// <summary>The client settings file, relative to the publish folder, whose keys are checked as well.</summary>
    public string Settings { get; set; } = "appsettings.Client.json";

    /// <summary>The <c>AiorosSecretScanAllow</c> items: a published file with the <c>Key</c>, the <c>Pattern</c> or the <c>Sha256</c> it allows.</summary>
    public ITaskItem[] Allow { get; set; } = [];

    public override bool Execute()
    {
        var allowances = SecretAllowances.From(Allow);
        foreach (var file in allowances.Problems)
        {
            Log.LogError(null, "AIOROS047", null, null, 0, 0, 0, 0, $"The AiorosSecretScanAllow entry for '{file}' must name a Key (a configuration path or a line's name), a Pattern (a regular expression without backreferences or lookarounds that matches the whole value, never an empty one) or a Sha256 (the value's SHA-256 in hexadecimal): an entry allows the findings it names, never a whole file.");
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

        foreach (var entry in allowances.Broad)
        {
            Log.LogError(null, "AIOROS047", null, null, 0, 0, 0, 0, $"The AiorosSecretScanAllow entry for {entry} matches more than one finding, so the client installer is not published: an entry allows exactly one, so give each finding its own entry, with its Key, a Pattern only its value matches, or its Sha256.");
        }

        foreach (var entry in allowances.Unused)
        {
            Log.LogWarning(null, "AIOROS047", null, null, 0, 0, 0, 0, $"The AiorosSecretScanAllow entry for {entry} allows nothing; remove it, so it cannot hide a secret added later.");
        }

        return !Log.HasLoggedErrors;
    }

    private static string Message(Found found)
    {
        var allow = Allowing(found);
        if (found.Unchecked)
        {
            return $"'{found.File}' could not be checked: matching it took longer than {(int)SecretFormats.Timeout.TotalSeconds} seconds, so the client installer is not published; check the file, and the patterns of its AiorosSecretScanAllow entries.";
        }

        return found.Key is { } key && found.Kind is null
            ? $"'{found.File}' names '{key}', which looks like a secret or a connection string; {Remedy}; {allow}."
            : $"'{found.File}' holds a value that looks like {found.Kind}{(found.Encoded ? ", encoded in base64," : string.Empty)}{(found.Key is { } at ? " at '" + at + "'" : string.Empty)}; {Remedy}; {allow}.";
    }

    private static string Allowing(Found found)
    {
        var entry = $"<AiorosSecretScanAllow Include=\"{found.File}\"";
        return found.Evidence switch
        {
            Evidence.PrivateKey => "no AiorosSecretScanAllow entry allows a private key",
            Evidence.Provider => $"if it is not a secret, allow this value alone with {entry} Sha256=\"{found.Hash}\" />",
            Evidence.Generic => $"if it is not a secret, allow it with {entry} Pattern=\"...\" />, a regular expression its whole value matches",
            _ => $"if it is not a secret, allow it with {entry} Key=\"{found.Key}\" />",
        };
    }
}
