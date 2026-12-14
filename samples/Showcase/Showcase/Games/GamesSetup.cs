using OpenIddict.Core;

namespace Showcase.Games;

public static partial class GamesSetup
{
    /// <summary>
    /// What the games need on every host: the output cache and the installed app's sign-in through the system browser
    /// (<c>AddInstalledAppSignIn</c>), on the web's <c>/login</c> page. Where the server keeps the sign-in's clients and
    /// tokens is <c>UseSignInStore</c>, a partial method the installed app's build drops, and their server is
    /// <c>AddGamesServer</c>, both in a server file.
    /// </summary>
    public static WebApplicationBuilder AddGames(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddOutputCache();
        return builder.AddInstalledAppSignIn(static core => UseSignInStore(core));
    }

    static partial void UseSignInStore(OpenIddictCoreBuilder core);
}
