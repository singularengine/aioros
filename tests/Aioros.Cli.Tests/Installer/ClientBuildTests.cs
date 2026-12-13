using System.Diagnostics;

namespace Aioros.Cli.Tests.Installer;

public sealed class ClientBuildTests
{
    private const string Server = "-p:AiorosServer=https://shop.example";

    private const string Installed = "-p:AiorosInstalled=true";

    [Fact]
    [Trait("AC", "INSTALL-23")]
    public async Task AClientInstallerShipsNoServerConfigurationAndNoSymbolsAsync()
    {
        var work = Directory.CreateTempSubdirectory("aioros-client-");
        try
        {
            var project = await ProjectAsync(work.FullName);
            var installer = Path.Combine(work.FullName, "installer");

            var client = await PublishAsync(project, Path.Combine(installer, "publish"), Installed, Server);
            var inProcess = await PublishAsync(project, Path.Combine(work.FullName, "in-process"), Installed);
            var website = await PublishAsync(project, Path.Combine(work.FullName, "website"));

            Assert.True(client.Code == 0, client.Output);
            Assert.Equal(["appsettings.Client.json"], Files(Path.Combine(installer, "publish"), "appsettings*.json"));
            Assert.Empty(Files(Path.Combine(installer, "publish"), "*.pdb"));
            Assert.Contains("Shop.pdb", Files(Path.Combine(installer, "symbols"), "*.pdb"));
            Assert.True(inProcess.Code == 0, inProcess.Output);
            Assert.True(website.Code == 0, website.Output);
            string[] all = ["appsettings.Client.json", "appsettings.Development.json", "appsettings.Production.json", "appsettings.json"];
            Assert.Equal(all, Files(Path.Combine(work.FullName, "in-process"), "appsettings*.json"));
            Assert.Equal(all, Files(Path.Combine(work.FullName, "website"), "appsettings*.json"));
            Assert.Contains("Shop.pdb", Files(Path.Combine(work.FullName, "in-process"), "*.pdb"));
            Assert.Contains("Shop.pdb", Files(Path.Combine(work.FullName, "website"), "*.pdb"));
            Assert.False(Directory.Exists(Path.Combine(work.FullName, "symbols")));
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    [Fact]
    [Trait("AC", "INSTALL-24")]
    public async Task AClientPublishFailsOnServerConfigurationOrASecretInItsOutputAsync()
    {
        var work = Directory.CreateTempSubdirectory("aioros-client-check-");
        try
        {
            var project = await ProjectAsync(work.FullName);
            string[] refused =
            [
                """{ "ConnectionStrings": { "Main": "Data Source=shop.db" } }""",
                "{ \"Payments\": {\n  \"Region\": \"eu\",\n  \"StripeApiKey\": \"x\" } }",
                """{ "Auth": { "clientsecret": "x" } }""",
                """{ "Db": { "AdminPassword": "x" } }""",
                """{ "Feed": { "access_token": "x" } }""",
                """{ "Api": { "api-key": "x" } }""",
                """{ "Db": { "Main": "Server=db;User Id=sa;Password=hunter2" } }""",
                """{ "Signing": { "Pem": "-----BEGIN RSA PRIVATE KEY-----MIIB" } }""",
                """{ "Repo": { "Url": "ghp_0123456789abcdefghijABCDEFGHIJ012345" } }""",
                """{ "Shop": { "Stripe": "sk_live_0123456789abcdefABCDEF" } }""",
                """{ "Cloud": { "Id": "AKIAIOSFODNN7EXAMPLE" } }""",
                """{ "Chat": { "Hook": "xoxb-0123456789-abcdefghij" } }""",
                """{ "Maps": { "Id": "AIzaSyA0123456789abcdefghijklmnopqrstuv" } }""",
            ];
            var outcomes = new List<(int Code, string Output)>();
            foreach (var (settings, index) in refused.Select((settings, index) => (settings, index)))
            {
                outcomes.Add(await CheckAsync(project, Path.Combine(work.FullName, "refused" + index), ("appsettings.Client.json", settings)));
            }

            var stale = await CheckAsync(project, Path.Combine(work.FullName, "stale"), ("appsettings.json", "{}"), ("appsettings.Client.json", "{}"));
            var secrets = await CheckAsync(project, Path.Combine(work.FullName, "secrets"), ("secrets.json", "{}"));
            var symbols = await CheckAsync(project, Path.Combine(work.FullName, "symbols"), (Path.Combine("runtimes", "Shop.pdb"), "pdb"));
            var clean = await CheckAsync(project, Path.Combine(work.FullName, "clean"), ("appsettings.Client.json", """{ "Shop": { "Banner": "Welcome", "Theme": "dark" } }"""), ("Shop.deps.json", """{ "ConnectionStrings": 1 }"""));
            var empty = await CheckAsync(project, Path.Combine(work.FullName, "empty"));

            Assert.All(outcomes, outcome => Assert.True(outcome.Code != 0, outcome.Output));
            Assert.All(outcomes, outcome => Assert.Contains("error AIOROS047", outcome.Output, StringComparison.Ordinal));
            Assert.Contains("appsettings.Client.json(1,", outcomes[0].Output, StringComparison.Ordinal);
            Assert.Contains("'ConnectionStrings'", outcomes[0].Output, StringComparison.Ordinal);
            Assert.Contains("appsettings.Client.json(3,", outcomes[1].Output, StringComparison.Ordinal);
            Assert.Contains("'StripeApiKey'", outcomes[1].Output, StringComparison.Ordinal);
            Assert.Contains("server function", outcomes[1].Output, StringComparison.Ordinal);
            Assert.DoesNotContain("hunter2", outcomes[6].Output, StringComparison.Ordinal);
            Assert.DoesNotContain("sk_live_0123456789abcdefABCDEF", outcomes[9].Output, StringComparison.Ordinal);
            Assert.True(stale.Code != 0 && stale.Output.Contains("appsettings.json : error AIOROS047", StringComparison.Ordinal), stale.Output);
            Assert.True(secrets.Code != 0 && secrets.Output.Contains("secrets.json : error AIOROS047", StringComparison.Ordinal), secrets.Output);
            Assert.True(symbols.Code != 0 && symbols.Output.Contains("Shop.pdb : error AIOROS047", StringComparison.Ordinal), symbols.Output);
            Assert.True(clean.Code == 0, clean.Output);
            Assert.True(empty.Code == 0, empty.Output);
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    private static string[] Files(string folder, string pattern) =>
        Directory.Exists(folder) ? [.. Directory.EnumerateFiles(folder, pattern, SearchOption.AllDirectories).Select(Path.GetFileName).Order(StringComparer.Ordinal)!] : [];

    private static async Task<string> ProjectAsync(string work)
    {
        var folder = Directory.CreateDirectory(Path.Combine(work, "Shop")).FullName;
        var targets = Path.Combine(Root(AppContext.BaseDirectory), "src", "Aioros", "build", "Aioros.targets");
        var project = Path.Combine(folder, "Shop.csproj");
        await File.WriteAllTextAsync(project, $"""
            <Project Sdk="Microsoft.NET.Sdk.Web">
              <PropertyGroup>
                <TargetFramework>net11.0</TargetFramework>
                <AssemblyName>Shop</AssemblyName>
                <ImplicitUsings>enable</ImplicitUsings>
              </PropertyGroup>
              <Import Project="{targets}" />
            </Project>
            """, TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(folder, "Program.cs"), "System.Console.WriteLine(\"shop\");\n", TestContext.Current.CancellationToken);
        foreach (var (name, settings) in ((string, string)[])[
            ("appsettings.json", """{ "ConnectionStrings": { "Main": "Server=db;Password=server-only" } }"""),
            ("appsettings.Development.json", """{ "Payments": { "ApiKey": "development-only" } }"""),
            ("appsettings.Production.json", """{ "Payments": { "ApiKey": "production-only" } }"""),
            ("appsettings.Client.json", """{ "Shop": { "Banner": "Welcome" } }""")])
        {
            await File.WriteAllTextAsync(Path.Combine(folder, name), settings, TestContext.Current.CancellationToken);
        }

        return project;
    }

    private static Task<(int Code, string Output)> PublishAsync(string project, string output, params string[] properties) =>
        DotnetAsync(["publish", project, "-c", "Release", "-o", output, "-nologo", .. properties]);

    private static async Task<(int Code, string Output)> CheckAsync(string project, string publish, params (string Name, string Text)[] files)
    {
        Directory.CreateDirectory(publish);
        foreach (var (name, text) in files)
        {
            var path = Path.Combine(publish, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, text, TestContext.Current.CancellationToken);
        }

        return await DotnetAsync(["msbuild", project, "-t:AiorosClientCheck", "-restore:false", "-nologo", Installed, Server, "-p:PublishDir=" + publish + Path.DirectorySeparatorChar]);
    }

    private static async Task<(int Code, string Output)> DotnetAsync(string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        foreach (var inherited in start.Environment.Keys.Where(key => key.StartsWith("MSBuild", StringComparison.OrdinalIgnoreCase) || key.StartsWith("DOTNET_HOST", StringComparison.Ordinal)).ToList())
        {
            start.Environment.Remove(inherited);
        }

        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        return (process.ExitCode, await output + await error);
    }

    private static string Root(string directory) =>
        File.Exists(Path.Combine(directory, "Aioros.slnx")) ? directory : Root(Path.GetDirectoryName(directory) ?? throw new InvalidOperationException("The repository root was not found."));
}
