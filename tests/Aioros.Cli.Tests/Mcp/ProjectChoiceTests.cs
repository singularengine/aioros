using Aioros.Cli.Commands;

namespace Aioros.Cli.Tests.Mcp;

public sealed class ProjectChoiceTests
{
    [Fact]
    [Trait("AC", "MCP-62")]
    public async Task TheProjectOptionChoosesTheAppAsync()
    {
        var folder = Directory.CreateTempSubdirectory("aioros-mcp-");
        try
        {
            var admin = Path.Combine("Admin", "Admin.csproj");
            var shop = Path.Combine("Shop", "Shop.csproj");
            foreach (var project in new[] { admin, shop })
            {
                Directory.CreateDirectory(Path.Combine(folder.FullName, Path.GetDirectoryName(project)!));
                await File.WriteAllTextAsync(Path.Combine(folder.FullName, project), "<Project Sdk=\"Microsoft.NET.Sdk.Web\" />", TestContext.Current.CancellationToken);
            }

            var found = AppFolder.Find([admin, shop], static _ => true);
            var missing = Path.Combine("Missing", "Missing.csproj");

            var chosen = McpCommand.Resolve(["mcp", "--project", admin], folder.FullName, found, "1.2.3");
            var refused = McpCommand.Resolve(["mcp", "--project", missing], folder.FullName, found, "1.2.3");

            Assert.Equal((admin, 0, (string?)null), (chosen.App?.Project, chosen.App?.Candidates.Length ?? -1, chosen.Problem));
            Assert.Null(refused.App);
            Assert.Contains("--project", refused.Problem, StringComparison.Ordinal);
            Assert.Contains(Path.Combine(folder.FullName, missing), refused.Problem, StringComparison.Ordinal);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
