using System.Text.Json;

namespace Aioros.Cli.Tests.Packaging;

public sealed class SignInPackageTests
{
    [Fact]
    [Trait("AC", "SIGNIN-29")]
    public async Task AnAppThatDoesNotSignInIsNotTiedToOpenIddictAsync()
    {
        var aioros = await RestoredAsync("src/Aioros");
        var signIn = await RestoredAsync("src/Aioros.SignIn");

        Assert.DoesNotContain(aioros, static library => library.StartsWith("OpenIddict", StringComparison.Ordinal));
        Assert.DoesNotContain("Aioros.SignIn", aioros);
        Assert.Contains("OpenIddict.Server.AspNetCore", signIn);
        Assert.Contains("OpenIddict.Validation.AspNetCore", signIn);
        Assert.Contains("Aioros", signIn);
    }

    private static async Task<IReadOnlyList<string>> RestoredAsync(string project)
    {
        await using var assets = File.OpenRead(Path.Combine(PackagedBuild.Repository, project, "obj", "project.assets.json"));
        using var json = await JsonDocument.ParseAsync(assets);
        return [.. json.RootElement.GetProperty("libraries").EnumerateObject().Select(static library => library.Name.Split('/')[0])];
    }
}
