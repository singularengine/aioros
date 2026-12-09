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
            Assert.Equal(1, once.Split("## Building the interface with aioros mcp").Length - 1);
            Assert.Contains("xaml_push", await File.ReadAllTextAsync(Path.Combine(empty.FullName, AgentsFile.Name), TestContext.Current.CancellationToken), StringComparison.Ordinal);
        }
        finally
        {
            empty.Delete(recursive: true);
            kept.Delete(recursive: true);
        }
    }
}
