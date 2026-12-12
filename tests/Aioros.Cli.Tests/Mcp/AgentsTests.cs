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
        try
        {
            var file = Path.Combine(folder.FullName, AgentsFile.Name);
            var earlier = "# Shop\n\n" + AgentsFile.Section;
            await File.WriteAllTextAsync(file, earlier, TestContext.Current.CancellationToken);

            var wrote = await AgentsFile.WriteAsync(folder.FullName, TestContext.Current.CancellationToken);
            var text = await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken);

            Assert.True(wrote);
            Assert.Equal(earlier + "\n" + AgentsFile.WebPatterns, text);
            Assert.Equal(1, text.Split(AgentsFile.Heading).Length - 1);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
