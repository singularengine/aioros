using Aioros.Cli.Tests.Packaging;

namespace Aioros.Cli.Tests.Templates;

public sealed class TemplateFeed(PackedFramework framework) : IAsyncLifetime
{
    private readonly DirectoryInfo work = Directory.CreateTempSubdirectory("aioros-template-");

    public string Repository => framework.Repository;

    public string UserCache => framework.UserCache;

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
        var feed = Path.Combine(Work, "templates");
        await File.WriteAllTextAsync(Path.Combine(Work, "NuGet.config"), framework.Config(Cache));
        Packed = framework.Packed;
        PackedTemplates = await PackedFramework.DotnetAsync(Repository, new Dictionary<string, string>(), "pack", Path.Combine(Repository, "templates", "Aioros.Templates.csproj"), "-p:PackageOutputPath=" + feed);
        var package = Directory.GetFiles(feed, "Aioros.Templates.*.nupkg").SingleOrDefault();
        Installed = package is null
            ? (-1, "no Aioros.Templates package in " + feed)
            : await PackedFramework.DotnetAsync(Work, Isolated, "new", "install", package, "--debug:custom-hive", Hive);
    }

    public ValueTask DisposeAsync()
    {
        work.Delete(recursive: true);
        return ValueTask.CompletedTask;
    }

    public Task<(int Exit, string Output)> NewAsync(string name, params string[] options) =>
        PackedFramework.DotnetAsync(Work, Isolated, ["new", "aioros", "-n", name, "-o", name, "--debug:custom-hive", Hive, .. options]);

    public Task<(int Exit, string Output)> RunAsync(params string[] arguments) => PackedFramework.DotnetAsync(Work, Isolated, arguments);

    public static DateTime? Stamp(string directory) => Directory.Exists(directory) ? Directory.GetLastWriteTimeUtc(directory) : null;
}
