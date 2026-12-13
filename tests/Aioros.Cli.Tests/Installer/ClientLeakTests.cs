using Aioros.Cli.Tests.Packaging;

namespace Aioros.Cli.Tests.Installer;

[Collection(PackedFramework.Collection)]
public sealed class ClientLeakTests(ClientLeakTests.Leaky leaky) : IClassFixture<ClientLeakTests.Leaky>
{
    [Fact]
    [Trait("AC", "CLIENT-14")]
    public void TheBuildDescribesTheServerReferencesToTheAnalyzer()
    {
        var (code, output) = leaky.Built;

        Assert.True(code == 0, output);
        Assert.Matches(@"Models[\\/]Leaky\.cs\(4,\d+\): warning AIOROS049: 'Leaky' uses 'Stock', which is server-only \(declared in ClientSplit\.Backend, referenced with Aioros=""Server""\)", output);
        Assert.Contains("warning AIOROS050: 'ClientSplit.Backend' is referenced with Aioros=\"Server\", but the client reference 'ClientSplit.Helpers' depends on it (ClientSplit.Helpers > ClientSplit.Backend)", output, StringComparison.Ordinal);
    }

    /// <summary>
    /// The fixture app, taking Aioros from its packed packages, with a client file that uses the server-marked backend
    /// and a client project reference that references the backend, built normally.
    /// </summary>
    public sealed class Leaky(PackedFramework framework) : IAsyncLifetime
    {
        private const string Helpers = """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><IsPackable>false</IsPackable></PropertyGroup><ItemGroup><ProjectReference Include="../ClientSplit.Backend/ClientSplit.Backend.csproj" /></ItemGroup></Project>""";

        private const string Format = """
            namespace ClientSplit.Helpers;

            public static class Format
            {
                public static string Title(string text) => text.ToUpperInvariant();
            }
            """;

        private const string LeakyModel = """
            namespace ClientSplit.Models;
            public static class Leaky
            {
                public static int Count() => new ClientSplit.Backend.Stock().Count("all");
            }
            """;

        private readonly DirectoryInfo _work = Directory.CreateTempSubdirectory("aioros-client-leak-");

        public (int Code, string Output) Built { get; private set; }

        private string Cache => Path.Combine(_work.FullName, "packages");

        public async ValueTask InitializeAsync()
        {
            var app = await CopyAsync(_work.FullName);
            Directory.CreateDirectory(Path.Combine(app, "ClientSplit.Helpers"));
            await File.WriteAllTextAsync(Path.Combine(app, "ClientSplit.Helpers", "ClientSplit.Helpers.csproj"), Helpers);
            await File.WriteAllTextAsync(Path.Combine(app, "ClientSplit.Helpers", "Format.cs"), Format);
            await File.WriteAllTextAsync(Path.Combine(app, "ClientSplit", "Models", "Leaky.cs"), LeakyModel);
            var project = Path.Combine(app, "ClientSplit", "ClientSplit.csproj");
            await File.WriteAllTextAsync(project, (await File.ReadAllTextAsync(project)).Replace(
                "<PackageReference Include=\"Aioros\" />",
                "<PackageReference Include=\"Aioros\" />\n    <ProjectReference Include=\"../ClientSplit.Helpers/ClientSplit.Helpers.csproj\" />",
                StringComparison.Ordinal));
            Built = framework.Packed.Exit == 0 ? await DotnetAsync("build", project, "-c", "Release") : framework.Packed;
        }

        public ValueTask DisposeAsync()
        {
            _work.Delete(recursive: true);
            return ValueTask.CompletedTask;
        }

        private async Task<string> CopyAsync(string folder)
        {
            var app = Path.Combine(folder, "ClientSplit");
            var from = Path.Combine(framework.Repository, "tests", "Apps", "ClientSplit");
            foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories).Where(file => !Path.GetRelativePath(from, file).Split(Path.DirectorySeparatorChar).Any(static part => part is "bin" or "obj")))
            {
                var target = Path.Combine(app, Path.GetRelativePath(from, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
            }

            await File.WriteAllTextAsync(Path.Combine(folder, "NuGet.config"), framework.Config(Cache));
            await File.WriteAllTextAsync(Path.Combine(folder, "Directory.Build.props"), $"""<Project><Import Project="{Path.Combine(framework.Repository, "tests", "Apps", "Directory.Build.props")}" /></Project>""");
            await File.WriteAllTextAsync(Path.Combine(folder, "Directory.Packages.props"), $"""<Project><Import Project="{Path.Combine(framework.Repository, "Directory.Packages.props")}" /><ItemGroup><PackageVersion Include="Aioros" Version="{framework.Version}" /></ItemGroup></Project>""");
            return app;
        }

        private Task<(int Exit, string Output)> DotnetAsync(params string[] arguments) =>
            PackedFramework.DotnetAsync(_work.FullName, new Dictionary<string, string> { ["NUGET_PACKAGES"] = Cache }, [.. arguments, "-nologo", "--disable-build-servers"]);
    }
}
