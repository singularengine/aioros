using System.Collections.Immutable;
using Aioros.Pages;
using Aioros.Runtime.Rendering;

namespace Aioros.Runtime.Tests.Pages;

internal sealed class Card
{
    public string Code { get; set; } = string.Empty;

    public string Label { get; set; } = string.Empty;

    public string Seen { get; set; } = string.Empty;

    public bool Done { get; set; }
}

internal sealed class Board
{
    public List<Card> Cards { get; set; } = [];

    public Card? Picked { get; set; }
}

/// <summary>
/// The snapshot descriptor the build would write for a board of cards loaded from a store: the board (its cards and the
/// card it picked), the list, and a card whose first field is named <c>Id</c> when the card has a key, <c>Code</c> when not.
/// </summary>
internal static class Boards
{
    public const string Path = "/board";

    public const string Visitor = "visitor";

    public static PageDefinition Page(bool keyed)
    {
        static int Card(object _) => 2;
        var board = new SnapshotType
        {
            Name = "App.Board",
            Fields = ["Cards", "Picked"],
            Read = static (model, parts) =>
            {
                var it = (Board)model;
                parts.Node(it.Cards, static _ => 1);
                parts.Node(it.Picked, Card);
            },
            Fill = static (model, fill) => FillBoard((Board)model, fill),
        };
        var list = new SnapshotType
        {
            Name = "System.Collections.Generic.List<App.Card>",
            Kind = SnapshotKind.Collection,
            Read = static (model, parts) =>
            {
                foreach (var card in (List<Card>)model)
                {
                    parts.Node(card, Card);
                }
            },
            Fill = static (model, fill) => FillList((List<Card>)model, fill),
            Create = static count => new List<Card>(count),
        };
        var card = new SnapshotType
        {
            Name = "App.Card",
            Fields = [keyed ? "Id" : "Code", "Label", "Seen", "Done"],
            Read = static (model, parts) =>
            {
                var it = (Card)model;
                parts.Text(it.Code);
                parts.Text(it.Label);
                parts.Text(it.Seen);
                parts.Text(it.Done ? "1" : "0");
            },
            Fill = static (model, fill) => FillCard((Card)model, fill),
            Create = static _ => new Card(),
        };
        var snapshot = new PageSnapshot([board, list, card], [static model => model is Board ? 0 : -1], "boards" + keyed);
        return new PageDefinition(Path, "Pages/Page.axaml", static _ => null, []) { Snapshot = snapshot };
    }

    /// <summary>The board a post's loader builds from the store, each card stamped with <paramref name="seen"/>.</summary>
    public static Board Load(IEnumerable<(string Code, string Label)> store, string seen = "") =>
        new() { Cards = [.. store.Select(row => new Card { Code = row.Code, Label = row.Label, Seen = seen })] };

    /// <summary>
    /// A post as the web answers it: the loaders built <paramref name="loaded"/>, the last answer's <c>_k</c> is restored into
    /// it, <paramref name="act"/> runs, and the answer's <c>_k</c> is returned.
    /// </summary>
    public static string? Post(PageDefinition page, Board loaded, string? kept, Action<Board> act)
    {
        using var state = KeptStates.Begin(page, [loaded], new KeptScope(Path, Visitor, TimeSpan.FromHours(1)))!;
        Assert.True(state.Restore(Form(kept)), state.Refusal);
        Assert.True(state.Apply([loaded]), state.Refusal);
        act(loaded);
        return state.Written([loaded]);
    }

    /// <summary>Whether a post carrying <paramref name="kept"/> is taken back, and why not.</summary>
    public static string? Refused(PageDefinition page, Board loaded, string kept)
    {
        using var state = KeptStates.Begin(page, [loaded], new KeptScope(Path, Visitor, TimeSpan.FromHours(1)))!;
        return state.Restore(Form(kept)) && state.Apply([loaded]) ? null : state.Refusal ?? "refused";
    }

    /// <summary>A <c>_k</c> sealed for the board with <paramref name="json"/> as its plain text.</summary>
    public static string Sealed(PageDefinition page, string json)
    {
        var head = System.Text.Encoding.UTF8.GetBytes(KeptStates.Digest(KeptStates.Purpose(Path, Visitor, page.Snapshot!)) + "\n");
        return StateSeals.Current!.SealBytes([.. head, (byte)'J', .. System.Text.Encoding.UTF8.GetBytes(json)]);
    }

    public static string Labels(Board board) => string.Join(",", board.Cards.Select(static card => card.Label + (card.Done ? "+" : string.Empty)));

    private static void FillBoard(Board board, SnapshotFill fill)
    {
        if (fill.Node(out var cards))
        {
            board.Cards = (List<Card>)cards!;
        }

        if (fill.Node(out var picked))
        {
            board.Picked = (Card?)picked;
        }
    }

    private static void FillList(List<Card> cards, SnapshotFill fill)
    {
        var items = new List<Card>(fill.Count);
        for (var index = 0; index < fill.Count; index++)
        {
            items.Add(fill.Node(out var card) ? (Card)card! : cards.ElementAtOrDefault(index)!);
        }

        SnapshotFill.Refill(cards, items);
    }

    private static void FillCard(Card card, SnapshotFill fill)
    {
        card.Code = fill.Text(out var code) ? code ?? string.Empty : card.Code;
        card.Label = fill.Text(out var label) ? label ?? string.Empty : card.Label;
        card.Seen = fill.Text(out var seen) ? seen ?? string.Empty : card.Seen;
        card.Done = fill.Text(out var done) ? done == "1" : card.Done;
    }

    private static ImmutableDictionary<string, string> Form(string? kept) =>
        kept is null ? ImmutableDictionary<string, string>.Empty : ImmutableDictionary<string, string>.Empty.Add(KeptStates.Field, kept);
}

/// <summary>A seal that hides nothing, so a test can write the plain text a sealed state carries.</summary>
internal sealed class OpenSeal : IStateSeal
{
    public string Seal(string value) => value;

    public bool TryOpen(string sealedValue, out string value)
    {
        value = sealedValue;
        return true;
    }
}
