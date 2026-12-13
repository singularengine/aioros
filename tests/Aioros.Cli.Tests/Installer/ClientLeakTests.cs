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

    [Fact]
    [Trait("AC", "CLIENT-37")]
    public void TheEditorsBuildOfADesktopClientAppFailsOnTheBoundary()
    {
        var (code, output) = leaky.Strict;

        Assert.NotEqual(0, code);
        Assert.Matches(@"Models[\\/]Leaky\.cs\(4,\d+\): error AIOROS049: 'Leaky' uses 'Stock', which is server-only", output);
        Assert.Contains("error AIOROS050: 'ClientSplit.Backend' is referenced with Aioros=\"Server\", but the client reference 'ClientSplit.Helpers' depends on it (ClientSplit.Helpers > ClientSplit.Backend)", output, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "CLIENT-15")]
    public void AClientInstallerThatWouldCarryAServerReferenceFails()
    {
        var (code, output) = leaky.Published;

        Assert.NotEqual(0, code);
        Assert.Contains("error AIOROS051: 'ClientSplit.Backend' is in the client installer (", output, StringComparison.Ordinal);
        Assert.Contains("but it is server-only (declared in ClientSplit.Backend, referenced with Aioros=\"Server\"): the client reference 'ClientSplit.Helpers' brings it (ClientSplit.Helpers > ClientSplit.Backend). Mark 'ClientSplit.Helpers' Aioros=\"Server\" too, or remove its dependency on 'ClientSplit.Backend'", output, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "CLIENT-16")]
    public void AClientInstallerWithATypeCompiledFromAServerFileFails()
    {
        var (code, output) = leaky.Published;

        Assert.NotEqual(0, code);
        Assert.Contains("error AIOROS051: 'ClientSplit.Server.Leak', compiled from the server file Server/Leak.cs, is in the client installer's ClientSplit.dll", output, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "CLIENT-20")]
    public void AClientInstallerCarryingAPackageOnlyAServerReferenceBringsFails()
    {
        var (code, output) = leaky.Gap;

        Assert.NotEqual(0, code);
        Assert.Contains("error AIOROS051: 'Microsoft.Data.Sqlite.Core' is in the client installer (", output, StringComparison.Ordinal);
        Assert.Contains("(from Microsoft.Data.Sqlite.Core, which only ClientSplit.Backend brings, referenced with Aioros=\"Server\")", output, StringComparison.Ordinal);
        Assert.Contains("error AIOROS051: 'Dapper' is in the client installer (", output, StringComparison.Ordinal);
    }

    /// <summary>
    /// The fixture app, taking Aioros from its packed packages, with a client file that uses the server-marked backend
    /// and a client project reference that references the backend, built normally, built again with its server named in
    /// its project, then published as a client installer without that file and with a step that adds a server file back; and the fixture app published as a client installer with the step that
    /// keeps the server references' packages out of its publish taken away, as a packaging gap would.
    /// </summary>
    public sealed class Leaky(PackedFramework framework) : IAsyncLifetime
    {
        private const string Helpers = """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><IsPackable>false</IsPackable></PropertyGroup><ItemGroup><ProjectReference Include="../ClientSplit.Backend/ClientSplit.Backend.csproj" /></ItemGroup></Project>""";

        private const string Format = """
            namespace ClientSplit.Helpers;

            public static class Format
            {
                public static string Title(string text) => text.ToUpperInvariant() + new ClientSplit.Backend.Stock().Count(text);
            }
            """;

        private const string LeakyModel = """
            namespace ClientSplit.Models;
            public static class Leaky
            {
                public static int Count() => new ClientSplit.Backend.Stock().Count("all");
            }
            """;

        private const string Leak = "namespace ClientSplit.Server;\n\npublic static class Leak\n{\n    public static string Name => \"LEAK_218\";\n}\n";

        private const string AddsLeak = """
              <Target Name="LeakServerFile" AfterTargets="AiorosServerSources" Condition="'$(AiorosClientBuild)' == 'true'">
                <ItemGroup>
                  <Compile Include="Server/Leak.cs" />
                </ItemGroup>
              </Target>
            </Project>
            """;

        private const string Gapped = """<Project><Target Name="AiorosServerPackages" /></Project>""";

        private readonly DirectoryInfo _work = Directory.CreateTempSubdirectory("aioros-client-leak-");

        public (int Code, string Output) Built { get; private set; }

        public (int Code, string Output) Strict { get; private set; }

        public (int Code, string Output) Published { get; private set; }

        public (int Code, string Output) Gap { get; private set; }

        private string Cache => Path.Combine(_work.FullName, "packages");

        public async ValueTask InitializeAsync()
        {
            var app = await CopyAsync(_work.FullName);
            Directory.CreateDirectory(Path.Combine(app, "ClientSplit.Helpers"));
            await File.WriteAllTextAsync(Path.Combine(app, "ClientSplit.Helpers", "ClientSplit.Helpers.csproj"), Helpers);
            await File.WriteAllTextAsync(Path.Combine(app, "ClientSplit.Helpers", "Format.cs"), Format);
            await File.WriteAllTextAsync(Path.Combine(app, "ClientSplit", "Models", "Leaky.cs"), LeakyModel);
            await File.WriteAllTextAsync(Path.Combine(app, "ClientSplit", "Server", "Leak.cs"), Leak);
            var project = Path.Combine(app, "ClientSplit", "ClientSplit.csproj");
            await File.WriteAllTextAsync(project, (await File.ReadAllTextAsync(project)).Replace(
                "<PackageReference Include=\"Aioros\" />",
                "<PackageReference Include=\"Aioros\" />\n    <ProjectReference Include=\"../ClientSplit.Helpers/ClientSplit.Helpers.csproj\" />",
                StringComparison.Ordinal).Replace("</Project>", AddsLeak, StringComparison.Ordinal));
            var gap = await CopyAsync(Path.Combine(_work.FullName, "gap"));
            await File.WriteAllTextAsync(Path.Combine(gap, "Directory.Build.targets"), Gapped);
            if (framework.Packed.Exit != 0)
            {
                Built = Strict = Published = Gap = framework.Packed;
                return;
            }

            string[] client = ["-c", "Release", "-p:AiorosInstalled=true", "-p:AiorosServer=https://shop.example"];
            Built = await DotnetAsync("build", project, "-c", "Release");
            await File.WriteAllTextAsync(project, (await File.ReadAllTextAsync(project)).Replace("<IsPackable>", "<AiorosServer>https://shop.example</AiorosServer><IsPackable>", StringComparison.Ordinal));
            Strict = await DotnetAsync("build", project, "-c", "Release");
            File.Delete(Path.Combine(app, "ClientSplit", "Models", "Leaky.cs"));
            Published = await DotnetAsync(["publish", project, "-o", Path.Combine(_work.FullName, "client"), .. client]);
            Gap = await DotnetAsync(["publish", Path.Combine(gap, "ClientSplit", "ClientSplit.csproj"), "-o", Path.Combine(_work.FullName, "gap-client"), .. client]);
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
