using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Aioros.Cli.Tests.Packaging;

public sealed class DesignFilesTests
{
    [Fact]
    [Trait("AC", "CONTRACT-18")]
    public async Task AReleaseBuildLeavesOutTheAppsDesignFilesAsync()
    {
        var work = Directory.CreateTempSubdirectory("aioros-design-files-");
        try
        {
            var debug = await TypesAsync(Path.Combine(work.FullName, "debug"), "-c", "Debug");
            var release = await TypesAsync(Path.Combine(work.FullName, "release"), "-c", "Release");
            var designed = await TypesAsync(Path.Combine(work.FullName, "designed"), "-c", "Release", "-p:AiorosDesign=true");

            Assert.Superset(new HashSet<string>(["Consumer.Models.Inbox", "Consumer.Models.InboxFake"]), debug);
            Assert.Contains("Consumer.Models.Inbox", release);
            Assert.DoesNotContain("Consumer.Models.InboxFake", release);
            Assert.Superset(new HashSet<string>(["Consumer.Models.Inbox", "Consumer.Models.InboxFake"]), designed);
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    private static async Task<HashSet<string>> TypesAsync(string directory, params string[] arguments)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        Directory.CreateDirectory(Path.Combine(directory, "Models"));
        await File.WriteAllTextAsync(Path.Combine(directory, "Consumer.csproj"), $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <Nullable>enable</Nullable>
                <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
              </PropertyGroup>
              <Import Project="{Path.Combine(PackagedBuild.Repository, "src", "Aioros", "build", "Aioros.targets")}" />
            </Project>
            """, cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(directory, "Models", "Inbox.cs"), """
            namespace Consumer.Models;
            public sealed class Inbox { public string Workspace => "real"; }
            """, cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(directory, "Models", "InboxFake.Design.cs"), """
            namespace Consumer.Models;
            public sealed class InboxFake { public string Workspace => "fake"; }
            """, cancellationToken);
        var target = Path.Combine(directory, "out");
        var (exit, log) = await PackagedBuild.DotnetAsync(directory, ["build", "-tl:off", "--disable-build-servers", "-o", target, .. arguments]);
        Assert.True(exit == 0, log);
        await using var stream = File.OpenRead(Path.Combine(target, "Consumer.dll"));
        using var pe = new PEReader(stream);
        var metadata = pe.GetMetadataReader();
        return [.. metadata.TypeDefinitions.Select(handle => metadata.GetTypeDefinition(handle))
            .Select(type => metadata.GetString(type.Namespace) + "." + metadata.GetString(type.Name))];
    }
}
