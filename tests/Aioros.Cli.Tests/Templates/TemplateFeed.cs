using System.Diagnostics;

namespace Aioros.Cli.Tests.Templates;

public sealed class TemplateFeed : IAsyncLifetime
{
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

    private readonly DirectoryInfo work = Directory.CreateTempSubdirectory("aioros-template-");

    public string Repository { get; } = Root(AppContext.BaseDirectory);

    public string UserCache { get; } = Environment.GetEnvironmentVariable("NUGET_PACKAGES") is { Length: > 0 } configured
        ? configured
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");

    public string UserHive { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".templateengine");

    public string Work => work.FullName;

    public string Hive => Path.Combine(Work, "hive");

    public string Cache => Path.Combine(Work, "packages");

    public IReadOnlyDictionary<string, string> Isolated => new Dictionary<string, string> { ["NUGET_PACKAGES"] = Cache };

    public (DateTime? Cache, DateTime? Hive) Before { get; private set; }

    public (int Exit, string Output) Packed { get; private set; }

    public (int Exit, string Output) PackedTemplates { get; private set; }

    public (int Exit, string Output) Installed { get; private set; }

    public async ValueTask InitializeAsync()
    {
        Before = (Stamp(UserCache), Stamp(UserHive));
        var feed = Path.Combine(Work, "feed");
        var solution = Path.Combine(Work, "pack.slnx");
        await File.WriteAllTextAsync(solution, "<Solution>" + string.Concat(Framework.Select(project => $"<Project Path=\"{Path.Combine(Repository, project)}\" />")) + "</Solution>");
        await File.WriteAllTextAsync(Path.Combine(Work, "NuGet.config"), $"""
            <?xml version="1.0" encoding="utf-8"?>
            <configuration>
              <config><add key="globalPackagesFolder" value="{Cache}" /></config>
              <packageSources>
                <clear />
                <add key="local" value="{feed}" />
                <add key="cache" value="{UserCache}" />
                <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
              </packageSources>
              <packageSourceMapping>
                <packageSource key="local"><package pattern="Aioros" /><package pattern="Aioros.*" /></packageSource>
                <packageSource key="cache"><package pattern="*" /></packageSource>
                <packageSource key="nuget.org"><package pattern="*" /></packageSource>
              </packageSourceMapping>
            </configuration>
            """);
        var repositoryCache = new Dictionary<string, string>();
        Packed = await DotnetAsync(Repository, repositoryCache, "pack", solution, "-c", "Debug", "--no-restore", "-p:PackageOutputPath=" + feed);
        PackedTemplates = await DotnetAsync(Repository, repositoryCache, "pack", Path.Combine(Repository, "templates", "Aioros.Templates.csproj"), "-p:PackageOutputPath=" + feed);
        var package = Directory.GetFiles(feed, "Aioros.Templates.*.nupkg").SingleOrDefault();
        Installed = package is null
            ? (-1, "no Aioros.Templates package in " + feed)
            : await DotnetAsync(Work, Isolated, "new", "install", package, "--debug:custom-hive", Hive);
    }

    public ValueTask DisposeAsync()
    {
        work.Delete(recursive: true);
        return ValueTask.CompletedTask;
    }

    public Task<(int Exit, string Output)> NewAsync(string name, params string[] options) =>
        DotnetAsync(Work, Isolated, ["new", "aioros", "-n", name, "-o", name, "--debug:custom-hive", Hive, .. options]);

    public Task<(int Exit, string Output)> RunAsync(params string[] arguments) => DotnetAsync(Work, Isolated, arguments);

    public static DateTime? Stamp(string directory) => Directory.Exists(directory) ? Directory.GetLastWriteTimeUtc(directory) : null;

    private static string Root(string directory) =>
        File.Exists(Path.Combine(directory, "Aioros.slnx"))
            ? directory
            : Root(Directory.GetParent(directory)?.FullName ?? throw new DirectoryNotFoundException("Aioros.slnx not found"));

    private static async Task<(int Exit, string Output)> DotnetAsync(string directory, IReadOnlyDictionary<string, string> environment, params string[] arguments)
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
}
