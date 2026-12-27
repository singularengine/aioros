using Aioros.Runtime.Rendering;

namespace Aioros.Runtime.Tests.Pages;

public sealed class KeptBaselineTests
{
    [Fact]
    [Trait("AC", "SSR-964")]
    public void AMemberWhoseLoadedObjectsMovedKeepsItsListAsBuiltAndWhatThePostChangedOnTheObjectsStill()
    {
        using var seal = StateSeals.Use(new OpenSeal());
        var page = Boards.Page(keyed: false);
        List<(string, string)> store = [("a", "Apples"), ("b", "Bread"), ("c", "Cheese")];
        var kept = Boards.Post(page, Boards.Load(store), null, static board =>
        {
            board.Cards[1].Done = true;
            board.Picked = board.Cards[2];
            board.Cards.Add(new Card { Code = "d", Label = "Dates" });
        });
        store.Insert(0, ("z", "Zest"));
        var next = Boards.Load(store);

        Boards.Post(page, next, kept, static _ => { });

        Assert.Equal("Zest,Apples,Bread+,Cheese", Boards.Labels(next));
        Assert.Same(next.Cards[3], next.Picked);
    }

    [Fact]
    [Trait("AC", "SSR-965")]
    public void WhatAPostChangedIsKeptUnderAMemberWhoseLoadedValuesChangeOnEveryPost()
    {
        using var seal = StateSeals.Use(new OpenSeal());
        var page = Boards.Page(keyed: false);
        List<(string, string)> store = [("a", "Apples"), ("b", "Bread"), ("c", "Cheese")];
        var first = Boards.Post(page, Boards.Load(store, "1"), null, static board => board.Cards[1].Done = true);
        var second = Boards.Post(page, Boards.Load(store, "2"), first, static board =>
        {
            board.Cards.Add(new Card { Code = "d", Label = "Dates" });
            board.Cards[2].Done = true;
            board.Picked = board.Cards[0];
        });
        var last = Boards.Load(store, "3");

        Boards.Post(page, last, second, static _ => { });

        Assert.Equal("Apples,Bread+,Cheese+,Dates", Boards.Labels(last));
        Assert.Same(last.Cards[0], last.Picked);
        Assert.Equal("3", last.Cards[1].Seen);
    }

    [Fact]
    [Trait("AC", "SSR-966")]
    public void WhatAPostChangedFollowsAnObjectTheLoadersSwappedWithAnotherOfItsType()
    {
        using var seal = StateSeals.Use(new OpenSeal());
        foreach (var keyed in new[] { false, true })
        {
            var page = Boards.Page(keyed);
            List<(string, string)> store = [("a", "Apples"), ("b", "Bread"), ("c", "Cheese")];
            var kept = Boards.Post(page, Boards.Load(store), null, static board =>
            {
                board.Cards[0].Done = true;
                board.Picked = board.Cards[1];
            });
            (store[0], store[1]) = (store[1], keyed ? ("a", "Green apples") : store[0]);
            var next = Boards.Load(store);

            Boards.Post(page, next, kept, static _ => { });

            Assert.Equal(keyed ? "Bread,Green apples+,Cheese" : "Bread,Apples+,Cheese", Boards.Labels(next));
            Assert.Same(next.Cards[0], next.Picked);
        }
    }

    [Fact]
    [Trait("AC", "SSR-968")]
    public void AnObjectWhoseIdentityAnotherSharedWhenTheSnapshotWasTakenIsFoundOnlyAtItsPlace()
    {
        using var seal = StateSeals.Use(new OpenSeal());
        var page = Boards.Page(keyed: false);
        List<(string, string)> store = [("a", "Apples"), ("a", "Apples"), ("c", "Cheese")];
        var kept = Boards.Post(page, Boards.Load(store), null, static board => board.Cards[0].Done = true);
        store[0] = ("a", "Apples, sliced");
        var next = Boards.Load(store);

        Boards.Post(page, next, kept, static _ => { });

        Assert.Equal("Apples, sliced+,Apples,Cheese", Boards.Labels(next));
    }

    [Fact]
    [Trait("AC", "SSR-967")]
    public void ABaselineThatDoesNotParseIsRefusedAndOneThatDoesNotMatchRestoresNothingUnderItsMembers()
    {
        using var seal = StateSeals.Use(new OpenSeal());
        var page = Boards.Page(keyed: false);
        List<(string, string)> store = [("a", "Apples"), ("b", "Bread")];
        const string Entries = "\"g\":[[\"0.0.1\",\"\",{\"3\":\"1\"}]]";
        string[] garbled =
        [
            "{\"b\":[\"0.0\"]," + Entries + "}",
            "{\"b\":{\"0.0\":\"short\"}," + Entries + "}",
            "{\"b\":{\"board\":\"AAAAAAAAAAAAAAAA\"}," + Entries + "}",
            "{\"b\":{\"0.0\":\"AAAAAAAAAAAAAAAA\"},\"i\":{\"0.0.1\":7}," + Entries + "}",
            "{\"b\":{\"0.0\":\"AAAAAAAAAAAAAAAA\"},\"i\":{\"0.0.1\":\"toolong!\"}," + Entries + "}",
            "{\"b\":{\"0.0\":\"AAAAAAAAAAAAAAAA\"},\"i\":{\"0.1.0\":\"AAAAAA\"}," + Entries + "}",
            "{\"b\":{\"0.0\":\"AAAAAAAAAAAAAAAA\"},\"i\":[]," + Entries + "}",
        ];

        Assert.All(garbled, json => Assert.Contains("does not parse", Boards.Refused(page, Boards.Load(store), Boards.Sealed(page, json)), StringComparison.Ordinal));
        var stale = Boards.Load(store);
        Assert.Null(Boards.Refused(page, stale, Boards.Sealed(page, "{\"b\":{\"0.0\":\"AAAAAAAAAAAAAAAA\"},\"i\":{\"0.0.1\":\"AAAAAA\"}," + Entries + "}")));
        Assert.Equal("Apples,Bread", Boards.Labels(stale));
        var fresh = Boards.Load(store);
        Assert.Null(Boards.Refused(page, fresh, Boards.Sealed(page, "{" + Entries + "}")));
        Assert.Equal("Apples,Bread+", Boards.Labels(fresh));
    }
}
