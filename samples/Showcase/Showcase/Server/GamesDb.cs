using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Showcase.Games;

public sealed class GamesDb(DbContextOptions<GamesDb> options) : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<Game> Games => Set<Game>();

    public DbSet<Player> Players => Set<Player>();

    public DbSet<Review> Reviews => Set<Review>();

    public DbSet<Purchase> Purchases => Set<Purchase>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        if (Database.IsSqlite())
        {
            builder.Entity<Game>().Property(entry => entry.Price).HasConversion<double>();
            builder.Entity<Purchase>().Property(entry => entry.Price).HasConversion<double>();
        }

        builder.Entity<Game>(game =>
        {
            game.Property(entry => entry.Id).ValueGeneratedNever();
            game.Property(entry => entry.Price).HasPrecision(8, 2);
            game.HasIndex(entry => entry.Genre);
            game.HasIndex(entry => entry.Owners);
            game.HasIndex(entry => entry.Released);
        });
        builder.Entity<Player>().Property(entry => entry.Id).ValueGeneratedNever();
        builder.Entity<Review>(review =>
        {
            review.HasIndex(entry => new { entry.GameId, entry.At });
            review.HasOne<Game>().WithMany().HasForeignKey(entry => entry.GameId);
            review.HasOne<Player>().WithMany().HasForeignKey(entry => entry.PlayerId);
        });
        builder.Entity<Purchase>(purchase =>
        {
            purchase.Property(entry => entry.Price).HasPrecision(8, 2);
            purchase.HasIndex(entry => new { entry.GameId, entry.At });
            purchase.HasIndex(entry => entry.UserId);
            purchase.HasOne<Game>().WithMany().HasForeignKey(entry => entry.GameId);
        });
    }
}
