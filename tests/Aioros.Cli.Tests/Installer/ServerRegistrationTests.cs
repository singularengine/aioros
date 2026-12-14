using Aioros.Cli.Tests.Packaging;

namespace Aioros.Cli.Tests.Installer;

[Collection(PackedFramework.Collection)]
public sealed class ServerRegistrationTests(PackedFramework framework)
{
    private const string Reregistered = """
                builder.AddServerFunction<IOrders, Orders>("orders");
                builder.Services.AddScoped<IOrders, ClientOrders>();
                builder.AddServerFunction<IPrices, ClientPrices>("prices");
        """;

    private const string ClientOrders = """
        namespace ClientSplit.Models;

        public sealed class ClientOrders : IOrders
        {
            public Task<string> LatestAsync() => Task.FromResult("CLIENT_ORDERS_BODY_218");

            public Task<string> AuditAsync() => Task.FromResult("audited");

            public Task<string> ShiftAsync() => Task.FromResult("shift");
        }
        """;

    private const string ClientPrices = """
        namespace ClientSplit.Models;

        public interface IPrices
        {
            Task<int> PriceAsync();
        }

        [Microsoft.AspNetCore.Authorization.AllowAnonymous]
        public sealed class ClientPrices : IPrices
        {
            public Task<int> PriceAsync() => Task.FromResult(218);
        }
        """;

    [Fact]
    [Trait("AC", "CLIENT-47")]
    public async Task AClientBuildReportsTheServerFilesRegistrationsOfClientCodeAsync()
    {
        Assert.True(framework.Packed.Exit == 0, framework.Packed.Output);
        var work = Directory.CreateTempSubdirectory("aioros-server-registration-");
        try
        {
            var app = Path.Combine(work.FullName, "ClientSplit");
            Copy(Path.Combine(framework.Repository, "tests", "Apps", "ClientSplit"), app);
            await File.WriteAllTextAsync(Path.Combine(work.FullName, "NuGet.config"), framework.Config(Path.Combine(work.FullName, "packages")), TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(work.FullName, "Directory.Build.props"), $"""<Project><Import Project="{Path.Combine(framework.Repository, "tests", "Apps", "Directory.Build.props")}" /></Project>""", TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(work.FullName, "Directory.Packages.props"), $"""<Project><Import Project="{Path.Combine(framework.Repository, "Directory.Packages.props")}" /><ItemGroup><PackageVersion Include="Aioros" Version="{framework.Version}" /></ItemGroup></Project>""", TestContext.Current.CancellationToken);
            var project = Path.Combine(app, "ClientSplit");
            var server = Path.Combine(project, "Program.Server.cs");
            var registrations = await File.ReadAllTextAsync(server, TestContext.Current.CancellationToken);
            const string Registration = "        builder.AddServerFunction<IOrders, Orders>(\"orders\");";
            Assert.Contains(Registration, registrations, StringComparison.Ordinal);
            await File.WriteAllTextAsync(server, registrations.Replace(Registration, Reregistered, StringComparison.Ordinal), TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(project, "Models", "ClientOrders.cs"), ClientOrders, TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(project, "Models", "ClientPrices.cs"), ClientPrices, TestContext.Current.CancellationToken);

            var (code, output) = await ClientAsync(work.FullName, project);
            await File.WriteAllTextAsync(server, registrations, TestContext.Current.CancellationToken);
            var (keptCode, keptOutput) = await ClientAsync(work.FullName, project);

            Assert.NotEqual(0, code);
            Assert.Matches(@"Program\.Server\.cs\(14,\d+\): error AIOROS060: 'ClientOrders' implements the server function 'IOrders', but it is declared in Models/ClientOrders\.cs, client code, so the installed client would carry its body;", output);
            Assert.Matches(@"Models[\\/]ClientPrices\.cs\(9,\d+\): error AIOROS060: 'ClientPrices' implements the server function 'IPrices', but it is declared in Models/ClientPrices\.cs, client code, so the installed client would carry its body;", output);
            Assert.True(keptCode == 0, keptOutput);
            Assert.DoesNotContain("AIOROS060", keptOutput, StringComparison.Ordinal);
            Assert.DoesNotContain("AIOROS048", keptOutput, StringComparison.Ordinal);
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    private static Task<(int Exit, string Output)> ClientAsync(string work, string project) =>
        PackedFramework.DotnetAsync(work, new Dictionary<string, string> { ["NUGET_PACKAGES"] = Path.Combine(work, "packages") },
            "build", Path.Combine(project, "ClientSplit.csproj"), "-c", "Release", "-p:AiorosInstalled=true", "-p:AiorosServer=https://shop.example", "-nologo", "--disable-build-servers");

    private static void Copy(string from, string to)
    {
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories).Where(file => !Path.GetRelativePath(from, file).Split(Path.DirectorySeparatorChar).Any(static part => part is "bin" or "obj")))
        {
            var target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }
}
