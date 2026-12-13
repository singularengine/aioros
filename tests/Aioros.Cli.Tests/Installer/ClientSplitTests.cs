using System.Diagnostics;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;
using Aioros.Cli.Tests.Packaging;

namespace Aioros.Cli.Tests.Installer;

[Collection(PackedFramework.Collection)]
public sealed partial class ClientSplitTests(ClientSplitTests.Published published) : IClassFixture<ClientSplitTests.Published>
{
    private static readonly string[] ServerAssemblies = ["ClientSplit.Backend", "Dapper", "Microsoft.Data.Sqlite", "SQLitePCLRaw.core"];

    private static readonly string[] ServerPackages = ["ClientSplit.Backend/", "Dapper/", "Microsoft.Data.Sqlite", "SQLitePCLRaw.", "\"SQLite/"];

    private static readonly string[] ServerTypes = ["ClientSplit.Server.Orders", "ClientSplit.Pages.HomeLoader"];

    private static readonly string[] ServerStrings = ["LOADER_SECRET_FILTER_218", "FUNCTION_SECRET_QUERY_218"];

    private static readonly string[] AuthorizationNames = ["PROBE_ROLE_218", "PROBE_CONST_POLICY_VALUE_218", "PROBE_LOADER_ROLE_218", "PROBE_DERIVED_ROLE_218"];

    [Fact]
    [Trait("AC", "CLIENT-01")]
    public async Task AClientInstallerCarriesNoServerCodeAsync()
    {
        Assert.True(published.Outputs.All(output => output.Code == 0), string.Join("\n", published.Outputs.Select(output => output.Output)));
        var client = Assembly(published.Client);
        var inProcess = Assembly(published.InProcess);

        Assert.Empty(client.Types.Intersect(ServerTypes, StringComparer.Ordinal));
        Assert.DoesNotContain(client.Strings, text => ServerStrings.Any(secret => text.Contains(secret, StringComparison.Ordinal)));
        Assert.Empty(client.References.Intersect(ServerAssemblies, StringComparer.Ordinal));
        Assert.DoesNotContain("Server", client.ApplicationMethods);
        Assert.DoesNotContain(Files(published.Client), file => ServerAssemblies.Any(name => file == name + ".dll") || file.Contains("e_sqlite3", StringComparison.Ordinal));
        var dependencies = await File.ReadAllTextAsync(Path.Combine(published.Client, "ClientSplit.deps.json"), TestContext.Current.CancellationToken);
        Assert.DoesNotContain(ServerPackages, package => dependencies.Contains(package, StringComparison.Ordinal));
        Assert.Contains("ClientSplit.Models.OrdersClient", client.Types);
        Assert.Contains("Aioros.Generated.AiorosPages", client.Types);
        Assert.All(ServerTypes, type => Assert.Contains(type, inProcess.Types));
        Assert.All(ServerStrings, secret => Assert.Contains(inProcess.Strings, text => text.Contains(secret, StringComparison.Ordinal)));
        Assert.Contains("Server", inProcess.ApplicationMethods);
        Assert.All(ServerAssemblies, name => Assert.Contains(name + ".dll", Files(published.InProcess)));
        foreach (var name in AuthorizationNames)
        {
            Assert.False(await HoldsAsync(published.Client, name), name);
            Assert.True(await HoldsAsync(published.InProcess, name), name);
        }
    }

    private static async Task<bool> HoldsAsync(string folder, string marker)
    {
        byte[][] needles = [System.Text.Encoding.UTF8.GetBytes(marker), System.Text.Encoding.Unicode.GetBytes(marker)];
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

    [Fact]
    [Trait("AC", "CLIENT-26")]
    public void AClientInstallerKeepsItsClientLoaders()
    {
        Assert.True(published.Outputs.All(output => output.Code == 0), string.Join("\n", published.Outputs.Select(output => output.Output)));
        var client = Assembly(published.Client);

        Assert.Contains("ClientSplit.Pages.MachineLoader", client.Types);
        Assert.Contains(client.Strings, text => text.Contains("CLIENT_LOADER_LOCAL_222", StringComparison.Ordinal));
        Assert.DoesNotContain("ClientSplit.Pages.HomeLoader", client.Types);
    }

    [Fact(Timeout = 120_000)]
    [Trait("AC", "CLIENT-02")]
    public async Task TheClientBuildLoadsItsDataAndCallsItsFunctionsOnTheServerAsync()
    {
        var cancellation = TestContext.Current.CancellationToken;
        Assert.True(published.Outputs.All(output => output.Code == 0), string.Join("\n", published.Outputs.Select(output => output.Output)));
        using var server = Start(published.Server, "--urls", "http://127.0.0.1:0");
        try
        {
            var origin = await LineAsync(server, line => Listening().Match(line) is { Success: true } match ? match.Groups["origin"].Value : null, cancellation);
            using var client = Start(published.Client, ("AIOROS_DESKTOP_HEADLESS", "1"), ("Aioros__Server", origin));
            try
            {
                var reported = await LineAsync(client, static line => line.StartsWith("CLIENT-SPLIT ", StringComparison.Ordinal) ? line : null, cancellation);
                var answered = new HashSet<string>(StringComparer.Ordinal);
                while (answered.Count < 2 && await LineAsync(server, static line => Answered().Match(line) is { Success: true } match ? match.Groups["path"].Value : null, cancellation) is { } path)
                {
                    answered.Add(path);
                }

                Assert.Equal("CLIENT-SPLIT count=42 latest=order-25", reported);
                Assert.Equal(["/_data/", "/_sf/orders/latest"], answered.Order(StringComparer.Ordinal));
            }
            finally
            {
                client.Kill(entireProcessTree: true);
            }
        }
        finally
        {
            server.Kill(entireProcessTree: true);
        }
    }

    [Fact(Timeout = 120_000)]
    [Trait("AC", "ACCESS-12")]
    public async Task AWebsiteRefusesAnonymousCallersWhoseRuleIsInheritedOrDerivedAsync()
    {
        var cancellation = TestContext.Current.CancellationToken;
        Assert.True(published.Outputs.All(output => output.Code == 0), string.Join("\n", published.Outputs.Select(output => output.Output)));
        using var server = Start(published.Server, "--urls", "http://127.0.0.1:0");
        try
        {
            var origin = await LineAsync(server, line => Listening().Match(line) is { Success: true } match ? match.Groups["origin"].Value : null, cancellation);
            using var handler = new HttpClientHandler { AllowAutoRedirect = false };
            using var http = new HttpClient(handler) { BaseAddress = new Uri(origin) };
            async Task<HttpResponseMessage> AskAsync(HttpMethod method, string path, Dictionary<string, string> headers)
            {
                using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative)) { Content = method == HttpMethod.Post ? new StringContent("{}", System.Text.Encoding.UTF8, "application/json") : null };
                foreach (var (name, value) in headers)
                {
                    request.Headers.Add(name, value);
                }

                var response = await http.SendAsync(request, cancellation);
                if (response.StatusCode != System.Net.HttpStatusCode.UpgradeRequired)
                {
                    return response;
                }

                using (response)
                {
                    return await AskAsync(method, path, new Dictionary<string, string>(headers) { ["X-Aioros-Contract"] = response.Headers.GetValues("X-Aioros-Contract").Single() });
                }
            }

            Dictionary<string, string> function = new() { ["X-Aioros-Fn"] = "1" };
            using var staff = await AskAsync(HttpMethod.Get, "/staff", []);
            using var lead = await AskAsync(HttpMethod.Get, "/lead", []);
            using var staffData = await AskAsync(HttpMethod.Get, "/_data/staff", []);
            using var leadData = await AskAsync(HttpMethod.Get, "/_data/lead", []);
            using var shift = await AskAsync(HttpMethod.Post, "/_sf/orders/shift", function);
            using var latest = await AskAsync(HttpMethod.Post, "/_sf/orders/latest", function);

            Assert.Equal((System.Net.HttpStatusCode.Redirect, "/Account/Login"), (staff.StatusCode, staff.Headers.Location?.AbsolutePath));
            Assert.Equal((System.Net.HttpStatusCode.Redirect, "/Account/Login"), (lead.StatusCode, lead.Headers.Location?.AbsolutePath));
            Assert.Equal(System.Net.HttpStatusCode.Unauthorized, staffData.StatusCode);
            Assert.Equal(System.Net.HttpStatusCode.Unauthorized, leadData.StatusCode);
            Assert.Equal(System.Net.HttpStatusCode.Unauthorized, shift.StatusCode);
            Assert.Equal(System.Net.HttpStatusCode.OK, latest.StatusCode);
        }
        finally
        {
            server.Kill(entireProcessTree: true);
        }
    }

    private static (string[] Types, string[] Strings, string[] References, string[] ApplicationMethods) Assembly(string folder)
    {
        using var stream = File.OpenRead(Path.Combine(folder, "ClientSplit.dll"));
        using var image = new PEReader(stream);
        var reader = image.GetMetadataReader();
        var types = reader.TypeDefinitions.Select(handle => reader.GetTypeDefinition(handle)).ToList();
        string Name(TypeDefinition type) => reader.GetString(type.Namespace) is { Length: > 0 } space ? space + "." + reader.GetString(type.Name) : reader.GetString(type.Name);
        var strings = new List<string>();
        var size = reader.GetHeapSize(HeapIndex.UserString);
        for (var handle = MetadataTokens.UserStringHandle(1); !handle.IsNil && MetadataTokens.GetHeapOffset(handle) < size; handle = reader.GetNextHandle(handle))
        {
            strings.Add(reader.GetUserString(handle));
        }

        var application = types.Single(type => Name(type) == "AiorosApplication");
        return (
            [.. types.Select(Name)],
            [.. strings],
            [.. reader.AssemblyReferences.Select(handle => reader.GetString(reader.GetAssemblyReference(handle).Name))],
            [.. application.GetMethods().Select(handle => reader.GetString(reader.GetMethodDefinition(handle).Name))]);
    }

    private static string[] Files(string folder) =>
        [.. Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Select(file => Path.GetFileName(file))];

    private static Process Start(string folder, params string[] arguments) => Start(folder, [], arguments);

    private static Process Start(string folder, params (string Key, string Value)[] settings) => Start(folder, settings, []);

    private static Process Start(string folder, (string Key, string Value)[] settings, string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet") { WorkingDirectory = folder, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        start.ArgumentList.Add(Path.Combine(folder, "ClientSplit.dll"));
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        Published.Clean(start);
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
        start.Environment["DOTNET_ENVIRONMENT"] = "Production";
        start.Environment["Logging__LogLevel__Default"] = "Information";
        foreach (var (key, value) in settings)
        {
            start.Environment[key] = value;
        }

        var process = Process.Start(start) ?? throw new InvalidOperationException("dotnet did not start.");
        _ = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        return process;
    }

    private static async Task<string> LineAsync(Process process, Func<string, string?> match, CancellationToken cancellationToken)
    {
        while (await process.StandardOutput.ReadLineAsync(cancellationToken) is { } line)
        {
            if (match(line) is { } found)
            {
                return found;
            }
        }

        throw new InvalidOperationException("The app ended before the expected line.");
    }

    [GeneratedRegex(@"Now listening on: (?<origin>http://\S+)")]
    private static partial Regex Listening();

    [GeneratedRegex(@"Request finished HTTP/1\.1 (GET|POST) http://[^/]+(?<path>/_(data|sf)/\S*) - 200")]
    private static partial Regex Answered();

    /// <summary>
    /// The fixture app, taking Aioros from its packed packages as a NuGet consumer does, published as the website, as an
    /// installer with its server in process, and as a client installer.
    /// </summary>
    public sealed class Published(PackedFramework framework) : IAsyncLifetime
    {
        private readonly DirectoryInfo _work = Directory.CreateTempSubdirectory("aioros-client-split-");

        public string Server => Path.Combine(_work.FullName, "server");

        public string InProcess => Path.Combine(_work.FullName, "in-process");

        public string Client => Path.Combine(_work.FullName, "installer", "publish");

        private string Cache => Path.Combine(_work.FullName, "packages");

        public List<(int Code, string Output)> Outputs { get; } = [];

        public static void Clean(ProcessStartInfo start)
        {
            foreach (var inherited in start.Environment.Keys.Where(key => key.StartsWith("MSBuild", StringComparison.OrdinalIgnoreCase) || key.StartsWith("DOTNET_HOST", StringComparison.Ordinal)).ToList())
            {
                start.Environment.Remove(inherited);
            }

            start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
            start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
            start.Environment["DOTNET_NOLOGO"] = "1";
        }

        public async ValueTask InitializeAsync()
        {
            var repository = framework.Repository;
            var app = Path.Combine(_work.FullName, "ClientSplit");
            Outputs.Add(framework.Packed);
            Copy(Path.Combine(repository, "tests", "Apps", "ClientSplit"), app);
            await File.WriteAllTextAsync(Path.Combine(_work.FullName, "NuGet.config"), framework.Config(Cache));
            await File.WriteAllTextAsync(Path.Combine(_work.FullName, "Directory.Build.props"), $"""<Project><Import Project="{Path.Combine(repository, "tests", "Apps", "Directory.Build.props")}" /></Project>""");
            await File.WriteAllTextAsync(Path.Combine(_work.FullName, "Directory.Packages.props"), $"""<Project><Import Project="{Path.Combine(repository, "Directory.Packages.props")}" /><ItemGroup><PackageVersion Include="Aioros" Version="{framework.Version}" /></ItemGroup></Project>""");
            var project = Path.Combine(app, "ClientSplit", "ClientSplit.csproj");
            Outputs.Add(await PublishAsync(project, Server));
            Outputs.Add(await PublishAsync(project, InProcess, "-p:AiorosInstalled=true"));
            Outputs.Add(await PublishAsync(project, Client, "-p:AiorosInstalled=true", "-p:AiorosServer=https://shop.example"));
        }

        public ValueTask DisposeAsync()
        {
            _work.Delete(recursive: true);
            return ValueTask.CompletedTask;
        }

        private static void Copy(string from, string to)
        {
            foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(from, file);
                if (relative.Split(Path.DirectorySeparatorChar).Any(static part => part is "bin" or "obj"))
                {
                    continue;
                }

                var target = Path.Combine(to, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
            }
        }

        private async Task<(int Code, string Output)> PublishAsync(string project, string output, params string[] properties)
        {
            var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            foreach (var argument in (string[])["publish", project, "-c", "Release", "-o", output, "-nologo", "--disable-build-servers", .. properties])
            {
                start.ArgumentList.Add(argument);
            }

            Clean(start);
            start.Environment["NUGET_PACKAGES"] = Cache;
            using var process = Process.Start(start) ?? throw new InvalidOperationException("dotnet did not start.");
            var standard = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            return (process.ExitCode, await standard + await error);
        }
    }
}
