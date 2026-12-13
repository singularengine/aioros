using Microsoft.EntityFrameworkCore;

namespace Showcase.Games;

public static partial class GamesSetup
{
    /// <summary>
    /// What the games need on every host: the output cache and the installed app's sign-in through the system browser
    /// (<c>AddInstalledAppSignIn</c>), on the web's <c>/login</c> page. Their server is <c>AddGamesServer</c>, in a server file.
    /// </summary>
    public static WebApplicationBuilder AddGames(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddOutputCache();
        return builder.AddInstalledAppSignIn(static stores => stores.UseEntityFrameworkCore().UseDbContext<SignInDb>());
    }

    /// <summary>Serves the game art; on the desktop, <see cref="GameArtSource"/> draws it in process instead.</summary>
    public static WebApplication MapGameArt(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.UseOutputCache();

        app.MapGet(GameArt.Prefix + "{id:int}/{kind}.png", (HttpContext http, int id, string kind) =>
        {
            if (!GameArt.TryParse(http.Request.Path.Value ?? string.Empty, out _, out _))
            {
                return Results.NotFound();
            }

            http.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            return Results.File(GameArt.Render(id, kind), "image/png");
        }).CacheOutput(policy => policy.Expire(TimeSpan.FromDays(7)));
        return app;
    }
}
