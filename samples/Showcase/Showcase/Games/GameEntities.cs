namespace Showcase.Games;

public sealed class Game
{
    public int Id { get; init; }

    public required string Title { get; init; }

    public required string Studio { get; init; }

    public required string Genre { get; init; }

    public required List<string> Tags { get; init; }

    public required string Summary { get; init; }

    public decimal Price { get; init; }

    public int Discount { get; init; }

    public DateOnly Released { get; init; }

    public required string Cover { get; init; }

    public required string Accent { get; init; }

    public required string Glyph { get; init; }

    public int Positive { get; set; }

    public int Negative { get; set; }

    public int Owners { get; set; }

    public int Peak { get; init; }
}

public sealed class Player
{
    public int Id { get; init; }

    public required string Name { get; init; }

    public required string Country { get; init; }

    public int Level { get; init; }
}

public sealed class Review
{
    public long Id { get; init; }

    public int GameId { get; init; }

    public int PlayerId { get; init; }

    public bool Recommended { get; init; }

    public int Hours { get; init; }

    public required string Text { get; init; }

    public DateTime At { get; init; }
}

public sealed class Purchase
{
    public long Id { get; init; }

    public int GameId { get; init; }

    public int? PlayerId { get; init; }

    public string? UserId { get; init; }

    public decimal Price { get; init; }

    public DateTime At { get; init; }
}
