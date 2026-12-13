using System.IO;
using Microsoft.Build.Framework;

namespace Aioros.BuildTasks.ClientSecrets;

/// <summary>
/// Fails a client installer's publish with <c>AIOROS047</c> when a published text file holds a value that looks like a
/// secret, or when its client settings name one; it names the file, the line and the key, never the value.
/// </summary>
public sealed class ClientSecretCheck : Microsoft.Build.Utilities.Task
{
    private const string Remedy = "everything in the client installer reaches every user of the installed app, so keep it on the server (its appsettings.json, user secrets or environment) and reach it through a server function";

    /// <summary>The publish folder.</summary>
    [Required]
    public string PublishDirectory { get; set; } = string.Empty;

    /// <summary>The client settings file, relative to the publish folder, whose keys are checked as well.</summary>
    public string Settings { get; set; } = "appsettings.Client.json";

    public override bool Execute()
    {
        foreach (var found in PublishedSecrets.Find(PublishDirectory, Settings))
        {
            var message = found.Key is { } key && found.Kind is null
                ? $"'{found.File}' names '{key}', which looks like a secret or a connection string; {Remedy}."
                : $"'{found.File}' holds a value that looks like {found.Kind}{(found.Key is { } at ? " at '" + at + "'" : string.Empty)}; {Remedy}.";
            Log.LogError(null, "AIOROS047", null, Path.Combine(PublishDirectory, found.File), found.Line, found.Column, 0, 0, message);
        }

        return !Log.HasLoggedErrors;
    }
}
