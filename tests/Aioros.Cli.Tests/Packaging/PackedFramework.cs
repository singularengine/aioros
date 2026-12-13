using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Aioros.Cli.Tests.Packaging;

/// <summary>The framework packed once into a feed of its own, for the tests that build an app as a NuGet consumer does.</summary>
public sealed partial class PackedFramework : IAsyncLifetime
{
    public const string Collection = "Packed framework";

    private static readonly string[] Framework =
    [
        "src/Aioros/Aioros.csproj",
        "src/Aioros.Abstractions/Aioros.Abstractions.csproj",
        "src/Aioros.Runtime/Aioros.Runtime.csproj",
        "src/Aioros.Routing/Aioros.Routing.csproj",
        "src/Adapters/Aioros.Avalonia/Aioros.Avalonia.csproj",
        "src/Targets/Aioros.Targets.Ssr/Aioros.Targets.Ssr.csproj",
        "src/Targets/Aioros.Targets.Desktop/Aioros.Targets.Desktop.csproj",
        "src/Platform/Aioros.Platform/Aioros.Platform.csproj",
        "src/Aioros.Markup/Aioros.Markup.csproj",
    ];

    private readonly DirectoryInfo work = Directory.CreateTempSubdirectory("aioros-feed-");

    public string Repository { get; } = PackagedBuild.Repository;

    public string UserCache { get; } = Environment.GetEnvironmentVariable("NUGET_PACKAGES") is { Length: > 0 } configured
        ? configured
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");

    public string Feed => Path.Combine(work.FullName, "feed");

    public (int Exit, string Output) Packed { get; private set; }

    /// <summary>The version the framework's packages were packed with.</summary>
    public string Version => Directory.GetFiles(Feed, "Aioros.*.nupkg").Select(Path.GetFileName).Select(name => Packaged().Match(name!)).First(match => match.Success).Groups["version"].Value;

    public async ValueTask InitializeAsync()
    {
        var solution = Path.Combine(work.FullName, "pack.slnx");
        await File.WriteAllTextAsync(solution, "<Solution>" + string.Concat(Framework.Select(project => $"<Project Path=\"{Path.Combine(Repository, project)}\" />")) + "</Solution>");
        Packed = await DotnetAsync(Repository, new Dictionary<string, string>(), "pack", solution, "-c", "Debug", "--no-restore", "-p:PackageOutputPath=" + Feed);
    }

    public ValueTask DisposeAsync()
    {
        work.Delete(recursive: true);
        return ValueTask.CompletedTask;
    }

    /// <summary>A <c>NuGet.config</c> that takes the framework from the feed and every other package from the user's cache or nuget.org, restored into <paramref name="cache"/>.</summary>
    public string Config(string cache) => $"""
        <?xml version="1.0" encoding="utf-8"?>
        <configuration>
          <config><add key="globalPackagesFolder" value="{cache}" /></config>
          <packageSources>
            <clear />
            <add key="local" value="{Feed}" />
            <add key="cache" value="{UserCache}" />
            <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
          </packageSources>
          <packageSourceMapping>
            <packageSource key="local"><package pattern="Aioros" /><package pattern="Aioros.*" /></packageSource>
            <packageSource key="cache"><package pattern="*" /></packageSource>
            <packageSource key="nuget.org"><package pattern="*" /></packageSource>
          </packageSourceMapping>
        </configuration>
        """;

    public static async Task<(int Exit, string Output)> DotnetAsync(string directory, IReadOnlyDictionary<string, string> environment, params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        foreach (var inherited in start.Environment.Keys.Where(key => key.StartsWith("MSBuild", StringComparison.OrdinalIgnoreCase) || key.StartsWith("DOTNET_HOST", StringComparison.Ordinal)).ToList())
        {
            start.Environment.Remove(inherited);
        }

        start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        start.Environment["DOTNET_NOLOGO"] = "1";
        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        foreach (var (key, value) in environment)
        {
            start.Environment[key] = value;
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException("dotnet did not start.");
        var output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        return (process.ExitCode, $"dotnet {string.Join(' ', arguments)}\n{await output}{await error}");
    }

    [GeneratedRegex(@"^Aioros\.(?<version>\d.*)\.nupkg$")]
    private static partial Regex Packaged();
}

[CollectionDefinition(PackedFramework.Collection)]
public sealed class PackedFrameworkGroup : ICollectionFixture<PackedFramework>;
