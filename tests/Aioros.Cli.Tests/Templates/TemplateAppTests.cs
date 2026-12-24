using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Aioros.Cli.Tests.Packaging;

namespace Aioros.Cli.Tests.Templates;

[Collection(PackedFramework.Collection)]
public sealed partial class TemplateAppTests(TemplateFeed feed) : IClassFixture<TemplateFeed>
{
    [Fact]
    [Trait("AC", "CLI-06")]
    public async Task TheTemplateCreatesAnAppThatBuildsAndPrecompilesAsync()
    {
        var plans = Path.Combine(feed.Work, "plans.json");
        var created = await feed.NewAsync("Starter");
        var project = Path.Combine(feed.Work, "Starter", "Starter", "Starter.csproj");
        var built = await feed.RunAsync("build", project, "-tl:off", "--disable-build-servers");
        var referencing = Directory.CreateDirectory(Path.Combine(feed.Work, "Starter", "Starter.Tests"));
        await File.WriteAllTextAsync(Path.Combine(referencing.FullName, "Starter.Tests.csproj"), $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net11.0</TargetFramework>
              </PropertyGroup>
              <ItemGroup>
                <ProjectReference Include="{project}" />
              </ItemGroup>
            </Project>
            """, TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(referencing.FullName, "Probe.cs"), "public static class Probe { public static System.Type Functions => typeof(Aioros.Generated.AiorosFunctions); }", TestContext.Current.CancellationToken);
        var referenced = await feed.RunAsync("build", referencing.FullName, "-tl:off", "--disable-build-servers");
        var items = await feed.RunAsync("msbuild", project, "-t:GenerateMSBuildEditorConfigFileShouldRun", "-getItem:AdditionalFiles", "-nologo");
        var xaml = JsonElement.Parse(items.Output[(items.Output.IndexOf('{', StringComparison.Ordinal))..]).GetProperty("Items").GetProperty("AdditionalFiles")
            .EnumerateArray().Select(item => item.GetProperty("FullPath").GetString()!).Where(path => path.EndsWith(".axaml", StringComparison.Ordinal)).ToList();
        var positions = await feed.RunAsync("msbuild", project, "-getProperty:AvaloniaXamlCreateSourceInfo", "-p:Configuration=Release", "-nologo");
        var settings = JsonElement.Parse(await File.ReadAllTextAsync(Path.Combine(feed.Work, "Starter", "Starter", "appsettings.json"), TestContext.Current.CancellationToken));
        var launch = JsonElement.Parse(await File.ReadAllTextAsync(Path.Combine(feed.Work, "Starter", "Starter", "Properties", "launchSettings.json"), TestContext.Current.CancellationToken));
        var ran = await feed.RunAsync("run", "--no-build", "--no-launch-profile", "--project", project, "--", "--precompile=" + plans);
        var precompiled = Precompiled().Match(ran.Output);

        Assert.True(feed.Packed.Exit == 0, feed.Packed.Output);
        Assert.True(feed.PackedTemplates.Exit == 0, feed.PackedTemplates.Output);
        Assert.True(feed.Installed.Exit == 0, feed.Installed.Output);
        Assert.True(created.Exit == 0, created.Output);
        Assert.True(built.Exit == 0, built.Output);
        Assert.Matches(@"\b0 Warning\(s\)", built.Output);
        Assert.True(referenced.Exit == 0, referenced.Output);
        Assert.True(items.Exit == 0, items.Output);
        Assert.NotEmpty(xaml);
        Assert.Equal(xaml.Distinct(StringComparer.Ordinal).Count(), xaml.Count);
        Assert.Equal("true", positions.Output.Split('\n')[^2].Trim());
        Assert.Equal("Warning", settings.GetProperty("Logging").GetProperty("LogLevel").GetProperty("Microsoft.AspNetCore").GetString());
        Assert.All(launch.GetProperty("profiles").EnumerateObject(), profile => Assert.False(profile.Value.GetProperty("launchBrowser").GetBoolean()));
        Assert.True(ran.Exit == 0, ran.Output);
        Assert.True(precompiled.Success, ran.Output);
        Assert.Equal(precompiled.Groups["planned"].Value, precompiled.Groups["pages"].Value);
        Assert.NotEqual("0", precompiled.Groups["pages"].Value);
        Assert.True(File.Exists(plans));
        Assert.True(Directory.Exists(Path.Combine(feed.Cache, "aioros")));
        Assert.Equal(feed.Before, (TemplateFeed.Stamp(feed.UserCache), TemplateFeed.Stamp(feed.UserHive)));
    }

    [Fact]
    [Trait("AC", "CLI-48")]
    public async Task TheTemplateTargetsDotnet11ByDefaultAndDotnet10OnRequestAsync()
    {
        var plans = Path.Combine(feed.Work, "plans10.json");
        var latest = await feed.NewAsync("Latest");
        var earlier = await feed.NewAsync("Earlier", "--framework", "net10.0");
        var refused = await feed.NewAsync("Refused", "--framework", "net9.0");
        var project = Path.Combine(feed.Work, "Earlier", "Earlier", "Earlier.csproj");
        var built = await feed.RunAsync("build", project, "-tl:off", "--disable-build-servers");
        var ran = await feed.RunAsync("run", "--no-build", "--no-launch-profile", "--project", project, "--", "--precompile=" + plans);
        var precompiled = Precompiled().Match(ran.Output);

        Assert.True(latest.Exit == 0, latest.Output);
        Assert.Equal("net11.0", TargetFramework(Path.Combine(feed.Work, "Latest", "Latest", "Latest.csproj")));
        Assert.True(earlier.Exit == 0, earlier.Output);
        Assert.Equal("net10.0", TargetFramework(project));
        Assert.True(built.Exit == 0, built.Output);
        Assert.Matches(@"\b0 Warning\(s\)", built.Output);
        Assert.True(ran.Exit == 0, ran.Output);
        Assert.True(precompiled.Success, ran.Output);
        Assert.Equal(precompiled.Groups["planned"].Value, precompiled.Groups["pages"].Value);
        Assert.NotEqual("0", precompiled.Groups["pages"].Value);
        Assert.NotEqual(0, refused.Exit);
        Assert.False(Directory.Exists(Path.Combine(feed.Work, "Refused", "Refused")), refused.Output);
    }

    [Fact]
    [Trait("AC", "CLI-49")]
    public async Task TheTemplateFollowsTheClientAndServerConventionsAsync()
    {
        var created = await feed.NewAsync("Split");
        var folder = Path.Combine(feed.Work, "Split", "Split");
        var project = Path.Combine(folder, "Split.csproj");
        var output = Path.Combine(feed.Work, "split-client");
        var built = await feed.RunAsync("build", project, "-tl:off", "--disable-build-servers", "-warnaserror");
        var client = await feed.RunAsync("build", project, "-tl:off", "--disable-build-servers", "-warnaserror", "-p:AiorosInstalled=true", "-p:AiorosServer=https://split.example", "-o", output);
        var registrations = await File.ReadAllTextAsync(Path.Combine(folder, "Program.Server.cs"), TestContext.Current.CancellationToken);
        var program = await File.ReadAllTextAsync(Path.Combine(folder, "Program.cs"), TestContext.Current.CancellationToken);

        Assert.True(created.Exit == 0, created.Output);
        Assert.Contains("builder.AddServerFunction<IClickFunctions, ClickFunctions>(\"clicks\");", registrations, StringComparison.Ordinal);
        Assert.Contains("builder.Services.AddSingleton<ClickCounter>();", registrations, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(folder, "Server", "ClickFunctions.cs")));
        Assert.True(File.Exists(Path.Combine(folder, "Server", "ClickCounter.cs")));
        Assert.DoesNotContain("AddServerFunction", program, StringComparison.Ordinal);
        Assert.DoesNotContain("ClickCounter", program, StringComparison.Ordinal);
        Assert.True(built.Exit == 0, built.Output);
        Assert.Matches(@"\b0 Warning\(s\)", built.Output);
        Assert.True(client.Exit == 0, client.Output);
        Assert.Matches(@"\b0 Warning\(s\)", client.Output);
        Assert.DoesNotContain(Namespaces(Path.Combine(output, "Split.dll")), space => space.StartsWith("Split.Server", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "CLI-50")]
    public async Task TheTemplatesLaunchProfileLeavesTheAddressToTheEnvironmentAsync()
    {
        var created = await feed.NewAsync("Addressed");
        var project = Path.Combine(feed.Work, "Addressed", "Addressed", "Addressed.csproj");
        var built = await feed.RunAsync("build", project, "-tl:off", "--disable-build-servers");
        var launch = JsonElement.Parse(await File.ReadAllTextAsync(Path.Combine(feed.Work, "Addressed", "Addressed", "Properties", "launchSettings.json"), TestContext.Current.CancellationToken));
        var named = await ListenedAsync(project, ("ASPNETCORE_URLS", "http://127.0.0.1:0"));
        var unnamed = await ListenedAsync(project);

        Assert.True(feed.Packed.Exit == 0, feed.Packed.Output);
        Assert.True(created.Exit == 0, created.Output);
        Assert.True(built.Exit == 0, built.Output);
        Assert.All(launch.GetProperty("profiles").EnumerateObject(), profile => Assert.False(profile.Value.TryGetProperty("applicationUrl", out _)));
        Assert.Matches(@"^Now listening on: http://127\.0\.0\.1:(?!3000\b)\d+$", named);
        Assert.Matches(@"(localhost|127\.0\.0\.1|\[::1\]):3000\b", unnamed);
    }

    private async Task<string> ListenedAsync(string project, params (string Key, string Value)[] settings)
    {
        var start = new System.Diagnostics.ProcessStartInfo("dotnet") { WorkingDirectory = feed.Work, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var argument in (string[])["run", "--no-build", "--project", project])
        {
            start.ArgumentList.Add(argument);
        }

        foreach (var inherited in start.Environment.Keys.Where(key => key.StartsWith("MSBuild", StringComparison.OrdinalIgnoreCase) || key.StartsWith("DOTNET_HOST", StringComparison.Ordinal) || key.StartsWith("ASPNETCORE_", StringComparison.Ordinal) || key.EndsWith("_URLS", StringComparison.Ordinal)).ToList())
        {
            start.Environment.Remove(inherited);
        }

        start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        start.Environment["DOTNET_NOLOGO"] = "1";
        start.Environment["NUGET_PACKAGES"] = feed.Cache;
        start.Environment["Logging__LogLevel__Microsoft.Hosting.Lifetime"] = "Information";
        foreach (var (key, value) in settings)
        {
            start.Environment[key] = value;
        }

        using var process = System.Diagnostics.Process.Start(start) ?? throw new InvalidOperationException("dotnet did not start.");
        var errors = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        var seen = new System.Text.StringBuilder();
        try
        {
            while (await process.StandardOutput.ReadLineAsync(TestContext.Current.CancellationToken) is { } line)
            {
                if (line.TrimStart().StartsWith("Now listening on: ", StringComparison.Ordinal))
                {
                    return line.Trim();
                }

                seen.AppendLine(line);
            }

            return seen + await errors;
        }
        finally
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        }
    }

    private static string[] Namespaces(string assembly)
    {
        using var stream = File.OpenRead(assembly);
        using var image = new PEReader(stream);
        var reader = image.GetMetadataReader();
        return [.. reader.TypeDefinitions.Select(handle => reader.GetString(reader.GetTypeDefinition(handle).Namespace)).Distinct(StringComparer.Ordinal)];
    }

    [GeneratedRegex(@"Precompiled (?<planned>\d+) of (?<pages>\d+) pages")]
    private static partial Regex Precompiled();

    private static string? TargetFramework(string project) =>
        File.Exists(project) ? XDocument.Load(project).Descendants("TargetFramework").Single().Value : null;
}
