using System.Reflection;
using System.Text.RegularExpressions;
using Aioros.BuildTasks.ClientSecrets;

namespace Aioros.Cli.Tests.Installer;

/// <summary>
/// The work of the client installer's secret check, counted rather than timed: the characters it hands its patterns for
/// one file, and the patterns that could backtrack. Every pattern runs on .NET's non-backtracking engine, in time linear
/// in what it is handed (as RE2 guarantees), so a count of the handed characters that grows with the file, never faster,
/// bounds the whole scan's time without a clock.
/// </summary>
internal static class SecretScanSteps
{
    /// <summary>The characters handed per character of a file: every format reads each chunk with the window before it, and once more the text its base64 runs decode to.</summary>
    public static long PerCharacter => SecretFormats.Values.Count * 2;

    /// <summary>What one more chunk may add: every format reads it and its windows.</summary>
    public static long PerChunk => SecretFormats.Values.Count * 2 * (65536 + 4096 + 512);

    public static async Task<long> HandedAsync(string text)
    {
        var folder = Directory.CreateTempSubdirectory("aioros-scan-steps-");
        try
        {
            await File.WriteAllTextAsync(Path.Combine(folder.FullName, "line.txt"), text, TestContext.Current.CancellationToken);
            var tally = new ScanTally();
            PublishedSecrets.Find(folder.FullName, "appsettings.Client.json", SecretAllowances.From([]), tally);
            return tally.Handed;
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    /// <summary>The check's patterns that run on a backtracking engine: its value formats and every pattern its types hold.</summary>
    public static IEnumerable<string> Backtracking() =>
        SecretFormats.Values.Select(static format => format.Pattern)
            .Concat(typeof(ScanTally).Assembly.GetTypes().Where(static type => type.Namespace == typeof(ScanTally).Namespace)
                .SelectMany(static type => type.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
                .Where(static field => field.FieldType == typeof(Regex)).Select(static field => (Regex)field.GetValue(null)!))
            .Where(static pattern => !pattern.Options.HasFlag(RegexOptions.NonBacktracking))
            .Select(static pattern => pattern.ToString());
}
