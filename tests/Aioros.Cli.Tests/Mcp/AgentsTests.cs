using Aioros.Mcp.Agents;

namespace Aioros.Cli.Tests.Mcp;

public sealed class AgentsTests
{
    [Fact]
    [Trait("AC", "MCP-21")]
    public async Task TheAgentsInstructionsAreWrittenIntoTheAppAsync()
    {
        var empty = Directory.CreateTempSubdirectory("aioros-agents-");
        var kept = Directory.CreateTempSubdirectory("aioros-agents-");
        try
        {
            var file = Path.Combine(kept.FullName, AgentsFile.Name);
            await File.WriteAllTextAsync(file, "# Shop\n\nRun the tests before pushing.\n", TestContext.Current.CancellationToken);

            var wroteEmpty = await AgentsFile.WriteAsync(empty.FullName, TestContext.Current.CancellationToken);
            var wroteKept = await AgentsFile.WriteAsync(kept.FullName, TestContext.Current.CancellationToken);
            var once = await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken);
            var again = await AgentsFile.WriteAsync(kept.FullName, TestContext.Current.CancellationToken);
            var twice = await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken);

            Assert.Equal((true, true, false), (wroteEmpty, wroteKept, again));
            Assert.StartsWith("# Shop\n\nRun the tests before pushing.\n\n## ", once, StringComparison.Ordinal);
            Assert.All(["aioros mcp", "xaml_push", "render_route", "xaml_commit", "claim"], word => Assert.Contains(word, once, StringComparison.Ordinal));
            Assert.Equal(once, twice);
            Assert.All(["a:Web.Keep", "a:Web.State", "AIOROS040", "a:Web.ItemKey", "INotifyDataErrorInfo", "INavigator", "URL", "search_docs"], word => Assert.Contains(word, once, StringComparison.Ordinal));
            Assert.Equal(1, once.Split("## Building the interface with aioros mcp").Length - 1);
            Assert.Equal(1, once.Split("## Web patterns in an Aioros app").Length - 1);
            Assert.Equal(1, once.Split("## Client and server code in an Aioros app").Length - 1);
            Assert.All(["Program.Server.cs", "Server/", "*.Server.cs", "Page.Loader.cs", "Aioros=\"Server\"", "Aioros=\"Contract\"", "IHostedService", "[Authorize]", "[AllowAnonymous]", "DbContext", "DTO", "appsettings.Client.json", "Page.Client.Loader.cs", "a:Page.Platforms=\"Desktop\"", "C# or not", "in any case", "PublishSingleFile", "deriving from `AuthorizeAttribute`", "a page model's class", "AiorosSecretScanAllow", "`Sha256`", "AiorosServerContentAllow", "<AiorosServer>", "<AiorosClient>false</AiorosClient>"], word => Assert.Contains(word, once, StringComparison.Ordinal));
            Assert.All(Enumerable.Range(45, 15), code => Assert.Contains($"| `AIOROS0{code}` |", once, StringComparison.Ordinal));
            Assert.True(once.IndexOf("1. **Contracts**", StringComparison.Ordinal) < once.IndexOf("10. **Client loaders.**", StringComparison.Ordinal) && once.IndexOf("10. **Client loaders.**", StringComparison.Ordinal) < once.IndexOf("11. **Strict boundary.**", StringComparison.Ordinal));
            Assert.Contains("xaml_push", await File.ReadAllTextAsync(Path.Combine(empty.FullName, AgentsFile.Name), TestContext.Current.CancellationToken), StringComparison.Ordinal);
        }
        finally
        {
            empty.Delete(recursive: true);
            kept.Delete(recursive: true);
        }
    }

    [Fact]
    [Trait("AC", "MCP-51")]
    public async Task EarlierAgentsInstructionsGainTheSectionsTheyLackAsync()
    {
        var folder = Directory.CreateTempSubdirectory("aioros-agents-");
        var patterns = Directory.CreateTempSubdirectory("aioros-agents-");
        try
        {
            var file = Path.Combine(folder.FullName, AgentsFile.Name);
            var later = Path.Combine(patterns.FullName, AgentsFile.Name);
            var earlier = "# Shop\n\n" + AgentsFile.Section;
            var withPatterns = earlier + "\n" + AgentsFile.WebPatterns;
            await File.WriteAllTextAsync(file, earlier, TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(later, withPatterns, TestContext.Current.CancellationToken);

            var wrote = await AgentsFile.WriteAsync(folder.FullName, TestContext.Current.CancellationToken);
            var wroteLater = await AgentsFile.WriteAsync(patterns.FullName, TestContext.Current.CancellationToken);
            var text = await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken);
            var laterText = await File.ReadAllTextAsync(later, TestContext.Current.CancellationToken);

            Assert.Equal((true, true), (wrote, wroteLater));
            Assert.Equal(earlier + "\n" + AgentsFile.WebPatterns + "\n" + AgentsFile.ClientServer, text);
            Assert.Equal(withPatterns + "\n" + AgentsFile.ClientServer, laterText);
            Assert.All([text, laterText], written => Assert.Equal((1, 1), (written.Split(AgentsFile.Heading).Length - 1, written.Split(AgentsFile.WebPatternsHeading).Length - 1)));
        }
        finally
        {
            folder.Delete(recursive: true);
            patterns.Delete(recursive: true);
        }
    }
}
