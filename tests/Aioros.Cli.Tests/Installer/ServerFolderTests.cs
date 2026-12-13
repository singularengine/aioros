using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text;
using Aioros.Cli.Tests.Packaging;

namespace Aioros.Cli.Tests.Installer;

[Collection(PackedFramework.Collection)]
public sealed class ServerFolderTests(ServerFolderTests.Probed probed) : IClassFixture<ServerFolderTests.Probed>
{
    private static readonly string[] ServerMarkers = ["PROBE_SA_PRIVATE_KEY_218", "PROBE_SEED_218", "PROBE_RESX_SERVER_218", "PROBE_RESX_SATELLITE_218"];

    private static readonly string[] CaseMarkers = ["PROBE_LOWER_FOLDER_218", "PROBE_LOWER_SERVER_218", "PROBE_LOWER_LOADER_218"];

    [Fact]
    [Trait("AC", "CLIENT-27")]
    public async Task AClientInstallerCarriesNoFileOfTheServerFolderAsync()
    {
        Assert.True(probed.Client.Code == 0, probed.Client.Output);
        Assert.True(probed.InProcess.Code == 0, probed.InProcess.Output);
        var client = Read(Path.Combine(probed.ClientFolder, "ClientSplit.dll"));
        var inProcess = Read(Path.Combine(probed.InProcessFolder, "ClientSplit.dll"));

        Assert.DoesNotContain(Files(probed.ClientFolder), file => file.EndsWith("service-account.json", StringComparison.Ordinal) || file.EndsWith("seed.json", StringComparison.Ordinal) || file.EndsWith(".resources.dll", StringComparison.Ordinal));
        Assert.DoesNotContain(client.Resources, resource => resource.StartsWith("ClientSplit.Server.Strings", StringComparison.Ordinal));
        foreach (var marker in ServerMarkers)
        {
            Assert.False(await HoldsAsync(probed.ClientFolder, marker), marker);
            Assert.True(await HoldsAsync(probed.InProcessFolder, marker), marker);
        }

        Assert.Contains("Leak check: the client installer", probed.Client.Output, StringComparison.Ordinal);
        Assert.Contains("Server/service-account.json", Files(probed.InProcessFolder));
        Assert.Contains("Server/data/seed.json", Files(probed.InProcessFolder));
        Assert.Contains("es/ClientSplit.resources.dll", Files(probed.InProcessFolder));
        Assert.Contains("ClientSplit.Server.Strings.resources", inProcess.Resources);
    }

    [Fact]
    [Trait("AC", "CLIENT-28")]
    public void AClientInstallerCarryingAServerFileFails()
    {
        var (code, output) = probed.Readded;

        Assert.NotEqual(0, code);
        Assert.Contains("error AIOROS051: The server file Server/data/seed.json is in the client installer; a client build leaves everything under the Server/ folder out", output, StringComparison.Ordinal);
        Assert.Contains("error AIOROS051: 'credentials/service-account.json' in the client installer is the server file Server/service-account.json;", output, StringComparison.Ordinal);
        Assert.Contains("error AIOROS047: 'credentials/service-account.json' holds a value that looks like a private key at 'private_key'", output, StringComparison.Ordinal);
        Assert.DoesNotContain("PROBE_SA_PRIVATE_KEY_218", output, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "CLIENT-29")]
    public void AClientInstallerCarryingAResourceOfTheServerFolderFails()
    {
        var (code, output) = probed.Readded;

        Assert.NotEqual(0, code);
        Assert.Contains("error AIOROS051: 'ClientSplit.Server.Strings.resources', a resource built from the server file Server/Strings.resx, is in the client installer's ClientSplit.dll;", output, StringComparison.Ordinal);
        Assert.Contains("error AIOROS051: 'ClientSplit.Server.Strings.es.resources', a resource built from the server file Server/Strings.es.resx, is in the client installer's es/ClientSplit.resources.dll;", output, StringComparison.Ordinal);
        Assert.True(probed.Client.Code == 0, probed.Client.Output);
        Assert.Contains("ClientSplit.Server.resources", Read(Path.Combine(probed.ClientFolder, "ClientSplit.dll")).Resources);
        Assert.DoesNotContain("'ClientSplit.Server.resources'", output, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "CLIENT-33")]
    public void ServerContentThatLeavesTheServerFolderUnderAnotherNameFails()
    {
        var (code, output) = probed.Readded;

        Assert.NotEqual(0, code);
        Assert.Contains("error AIOROS051: 'Config/linked.json' in the client installer has the content of the server file Server/linked-source.json;", output, StringComparison.Ordinal);
        Assert.Contains("error AIOROS051: 'Data/rows.json' in the client installer has the content of the server file Server/datadir/rows.json;", output, StringComparison.Ordinal);
        Assert.Contains("error AIOROS051: 'copied.json' in the client installer has the content of the server file Server/copy-source.json;", output, StringComparison.Ordinal);
        Assert.DoesNotContain("'Config/tiny.json' in the client installer has the content", output, StringComparison.Ordinal);
        Assert.DoesNotContain("'Config/shared.json' in the client installer has the content", output, StringComparison.Ordinal);
        Assert.Contains("error AIOROS051: 'Config/dup.json' in the client installer has the content of the server file Server/dup.json;", output, StringComparison.Ordinal);
        Assert.Contains("error AIOROS051: 'credentials/service-account.json' in the client installer is the server file Server/service-account.json;", output, StringComparison.Ordinal);
        Assert.Contains("error AIOROS051: The AiorosServerContentAllow entry for 'Config/other.json' must name the server file whose content it allows, as Source=\"Server/...\"", output, StringComparison.Ordinal);
        Assert.Contains("warning AIOROS051: The AiorosServerContentAllow entry for 'Config/tiny.json' allows nothing", output, StringComparison.Ordinal);
        Assert.Contains("warning AIOROS051: The AiorosServerContentAllow entry for 'Config/dup.json' allows nothing", output, StringComparison.Ordinal);
        Assert.Contains("warning AIOROS051: The AiorosServerContentAllow entry for 'credentials/service-account.json' allows nothing", output, StringComparison.Ordinal);
        Assert.DoesNotContain("AiorosServerContentAllow entry for 'Config/shared.json'", output, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "CLIENT-30")]
    public void TheServerFileConventionsIgnoreCase()
    {
        Assert.True(probed.Client.Code == 0, probed.Client.Output);
        var client = Read(Path.Combine(probed.ClientFolder, "ClientSplit.dll"));
        var inProcess = Read(Path.Combine(probed.InProcessFolder, "ClientSplit.dll"));

        Assert.All(CaseMarkers, marker => Assert.DoesNotContain(client.Strings, text => text.Contains(marker, StringComparison.Ordinal)));
        Assert.All(CaseMarkers, marker => Assert.Contains(inProcess.Strings, text => text.Contains(marker, StringComparison.Ordinal)));
        Assert.Contains("ClientSplit.Pages.MachineLoader", client.Types);
        Assert.Contains(client.Strings, text => text.Contains("CLIENT_LOADER_LOCAL_222", StringComparison.Ordinal));
        Assert.Contains("error AIOROS051: 'ClientSplit.Lower.LowerProbe', compiled from the server file server/Lower.cs, is in the client installer's ClientSplit.dll", probed.Readded.Output, StringComparison.Ordinal);
    }

    private static string[] Files(string folder) =>
        [.. Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Select(file => Path.GetRelativePath(folder, file).Replace('\\', '/'))];

    private static async Task<bool> HoldsAsync(string folder, string marker)
    {
        byte[][] needles = [Encoding.UTF8.GetBytes(marker), Encoding.Unicode.GetBytes(marker)];
        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            var bytes = await File.ReadAllBytesAsync(file, TestContext.Current.CancellationToken);
            if (needles.Any(needle => bytes.AsSpan().IndexOf(needle) >= 0))
            {
                return true;
            }
        }

        return false;
    }

    private static (string[] Types, string[] Strings, string[] Resources) Read(string assembly)
    {
        using var stream = File.OpenRead(assembly);
        using var image = new PEReader(stream);
        var reader = image.GetMetadataReader();
        var strings = new List<string>();
        var size = reader.GetHeapSize(HeapIndex.UserString);
        for (var handle = MetadataTokens.UserStringHandle(1); !handle.IsNil && MetadataTokens.GetHeapOffset(handle) < size; handle = reader.GetNextHandle(handle))
        {
            strings.Add(reader.GetUserString(handle));
        }

        return (
            [.. reader.TypeDefinitions.Select(handle => reader.GetTypeDefinition(handle)).Select(type => reader.GetString(type.Namespace) is { Length: > 0 } space ? space + "." + reader.GetString(type.Name) : reader.GetString(type.Name))],
            [.. strings],
            [.. reader.ManifestResources.Select(handle => reader.GetString(reader.GetManifestResource(handle).Name))]);
    }

    /// <summary>
    /// The fixture app, taking Aioros from its packed packages, with server files that are not C# (a service account key,
    /// seed data, a resource and its Spanish satellite) and server files and a client loader spelled in another case,
    /// published as an installer with its server in process and as a client installer; and a copy whose build steps add
    /// those files and resources back to the client installer after the client build left them out.
    /// </summary>
    public sealed class Probed(PackedFramework framework) : IAsyncLifetime
    {
        private const string Resx = """
            <?xml version="1.0" encoding="utf-8"?>
            <root>
              <resheader name="resmimetype"><value>text/microsoft-resx</value></resheader>
              <resheader name="version"><value>2.0</value></resheader>
              <resheader name="reader"><value>System.Resources.ResXResourceReader, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value></resheader>
              <resheader name="writer"><value>System.Resources.ResXResourceWriter, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value></resheader>
              <data name="Probe" xml:space="preserve"><value>{0}</value></data>
            </root>
            """;

        private const string AddsBack = """
              <Target Name="ProbeServerResources" AfterTargets="AiorosServerFiles" Condition="'$(AiorosClientBuild)' == 'true'">
                <ItemGroup>
                  <EmbeddedResource Include="Server/Strings.resx;Server/Strings.es.resx" />
                </ItemGroup>
              </Target>
              <Target Name="ProbeServerSource" AfterTargets="AiorosServerSources" Condition="'$(AiorosClientBuild)' == 'true'">
                <ItemGroup>
                  <Compile Include="server/Lower.cs" />
                </ItemGroup>
              </Target>
              <Target Name="ProbeServerFiles" AfterTargets="AiorosClientFiles" Condition="'$(AiorosClientBuild)' == 'true'">
                <ItemGroup>
                  <ResolvedFileToPublish Include="Server/data/seed.json" RelativePath="Server/data/seed.json" CopyToPublishDirectory="PreserveNewest" />
                  <ResolvedFileToPublish Include="Server/service-account.json" RelativePath="credentials/service-account.json" CopyToPublishDirectory="PreserveNewest" />
                </ItemGroup>
              </Target>
              <ItemGroup>
                <AiorosServerContentAllow Include="config/SHARED.json" Source="Server/shared.json" />
                <AiorosServerContentAllow Include="Config/tiny.json" Source="Server/tiny.json" />
                <AiorosServerContentAllow Include="Config/dup.json" Source="Server/shared.json" />
                <AiorosServerContentAllow Include="credentials/service-account.json" Source="Server/service-account.json" />
                <AiorosServerContentAllow Include="Config/other.json" />
              </ItemGroup>
              <Target Name="ProbeServerCopy" AfterTargets="CopyFilesToPublishDirectory" Condition="'$(AiorosClientBuild)' == 'true'">
                <Copy SourceFiles="Server/copy-source.json" DestinationFiles="$(PublishDir)copied.json" />
              </Target>
            </Project>
            """;

        private static readonly (string Path, string Text)[] Probes =
        [
            ("Server/service-account.json", "{\n  \"type\": \"service_account\",\n  \"private_key\": \"-----BEGIN PRIVATE KEY-----\\nPROBE_SA_PRIVATE_KEY_218\\n-----END PRIVATE KEY-----\\n\"\n}\n"),
            ("Server/data/seed.json", "{ \"Seed\": \"PROBE_SEED_218\" }\n"),
            ("Server/Strings.resx", Resx.Replace("{0}", "PROBE_RESX_SERVER_218", StringComparison.Ordinal)),
            ("Server/Strings.es.resx", Resx.Replace("{0}", "PROBE_RESX_SATELLITE_218", StringComparison.Ordinal)),
            ("server/Lower.cs", "namespace ClientSplit.Lower;\n\npublic static class LowerProbe\n{\n    public static string Marker() => \"PROBE_LOWER_FOLDER_218\";\n}\n"),
            ("Models/Pricing.server.cs", "namespace ClientSplit.Models;\n\npublic static class PricingProbe\n{\n    public static string Marker() => \"PROBE_LOWER_SERVER_218\";\n}\n"),
            ("Server.resx", Resx.Replace("{0}", "CLIENT_SERVER_STATUS_222", StringComparison.Ordinal)),
            ("Pages/Extra.loader.cs", "namespace ClientSplit.Pages;\n\npublic static class ExtraProbe\n{\n    public static string Marker() => \"PROBE_LOWER_LOADER_218\";\n}\n"),
        ];

        private readonly DirectoryInfo _work = Directory.CreateTempSubdirectory("aioros-server-folder-");

        public (int Code, string Output) InProcess { get; private set; }

        public (int Code, string Output) Client { get; private set; }

        public (int Code, string Output) Readded { get; private set; }

        public string InProcessFolder => Path.Combine(_work.FullName, "in-process");

        public string ClientFolder => Path.Combine(_work.FullName, "client");

        private string Cache => Path.Combine(_work.FullName, "packages");

        public async ValueTask InitializeAsync()
        {
            var app = await CopyAsync(Path.Combine(_work.FullName, "probed"));
            var readded = await CopyAsync(Path.Combine(_work.FullName, "readded"));
            var project = Path.Combine(readded, "ClientSplit", "ClientSplit.csproj");
            await LinkAsync(Path.Combine(readded, "ClientSplit"));
            await File.WriteAllTextAsync(project, (await File.ReadAllTextAsync(project)).Replace("</Project>", AddsBack, StringComparison.Ordinal));
            if (framework.Packed.Exit != 0)
            {
                InProcess = Client = Readded = framework.Packed;
                return;
            }

            string[] client = ["-c", "Release", "-p:AiorosInstalled=true", "-p:AiorosServer=https://shop.example"];
            var probed = Path.Combine(app, "ClientSplit", "ClientSplit.csproj");
            InProcess = await DotnetAsync("publish", probed, "-o", InProcessFolder, "-c", "Release", "-p:AiorosInstalled=true");
            Client = await DotnetAsync(["publish", probed, "-o", ClientFolder, .. client]);
            Readded = await DotnetAsync(["publish", project, "-o", Path.Combine(_work.FullName, "readded-client"), .. client]);
        }

        public ValueTask DisposeAsync()
        {
            _work.Delete(recursive: true);
            return ValueTask.CompletedTask;
        }

        private static async Task LinkAsync(string app)
        {
            foreach (var (path, text) in ((string, string)[])[
                ("Server/linked-source.json", "{ \"Linked\": \"PROBE_LINKED_218\" }\n"),
                ("Server/datadir/rows.json", "{ \"Rows\": \"PROBE_ROWS_218\" }\n"),
                ("Server/copy-source.json", "{ \"Copied\": \"PROBE_COPIED_218\" }\n"),
                ("Server/tiny.json", "{}\n"),
                ("Config/tiny.json", "{}\n"),
                ("Server/shared.json", "{ \"Shared\": \"PROBE_SHARED_218\" }\n"),
                ("Config/shared.json", "{ \"Shared\": \"PROBE_SHARED_218\" }\n"),
                ("Server/dup.json", "{ \"Dup\": \"PROBE_DUP_218\" }\n"),
                ("Config/dup.json", "{ \"Dup\": \"PROBE_DUP_218\" }\n")])
            {
                var target = Path.Combine(app, path);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                await File.WriteAllTextAsync(target, text);
            }

            File.CreateSymbolicLink(Path.Combine(app, "Config", "linked.json"), Path.Combine("..", "Server", "linked-source.json"));
            Directory.CreateSymbolicLink(Path.Combine(app, "Data"), Path.Combine("Server", "datadir"));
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

            foreach (var (path, text) in Probes)
            {
                var target = Path.Combine(app, "ClientSplit", path);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                await File.WriteAllTextAsync(target, text);
            }

            File.Move(Path.Combine(app, "ClientSplit", "Pages", "machine", "Page.Client.Loader.cs"), Path.Combine(app, "ClientSplit", "Pages", "machine", "Page.CLIENT.loader.cs"));
            await File.WriteAllTextAsync(Path.Combine(folder, "NuGet.config"), framework.Config(Cache));
            await File.WriteAllTextAsync(Path.Combine(folder, "Directory.Build.props"), $"""<Project><Import Project="{Path.Combine(framework.Repository, "tests", "Apps", "Directory.Build.props")}" /></Project>""");
            await File.WriteAllTextAsync(Path.Combine(folder, "Directory.Packages.props"), $"""<Project><Import Project="{Path.Combine(framework.Repository, "Directory.Packages.props")}" /><ItemGroup><PackageVersion Include="Aioros" Version="{framework.Version}" /></ItemGroup></Project>""");
            return app;
        }

        private Task<(int Exit, string Output)> DotnetAsync(params string[] arguments) =>
            PackedFramework.DotnetAsync(_work.FullName, new Dictionary<string, string> { ["NUGET_PACKAGES"] = Cache }, [.. arguments, "-nologo", "--disable-build-servers"]);
    }
}
