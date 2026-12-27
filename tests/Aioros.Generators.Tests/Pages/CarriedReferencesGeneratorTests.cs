namespace Aioros.Generators.Tests.Pages;

public sealed class CarriedReferencesGeneratorTests
{
    [Fact]
    [Trait("AC", "GENERATOR-689")]
    public void AListWhoseItemsTheModelsOtherListsHoldTravelsAsWhichItemsTheyAre()
    {
        var result = new GeneratorHarness()
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using System.Collections.ObjectModel;
                using System.Linq;
                public sealed class Produce(string id)
                {
                    public string Id => id;
                    public int Quantity { get; set; }
                }
                public sealed class BoxModel
                {
                    public BoxModel()
                    {
                        All = [new("kale"), new("leek"), new("pear")];
                        Fruit = [All[2]];
                        Change(All[0], 1);
                    }
                    public IReadOnlyList<Produce> All { get; }
                    public IReadOnlyList<Produce> Fruit { get; }
                    public ObservableCollection<Produce> Box { get; } = [];
                    public void Change(Produce item, int delta)
                    {
                        item.Quantity += delta;
                        if (item.Quantity > 0 && !Box.Contains(item)) Box.Add(item);
                        else if (item.Quantity == 0) Box.Remove(item);
                    }
                    public void Extra() => Box.Add(new Produce("gift") { Quantity = 4 });
                }
                public sealed class Player(string name)
                {
                    public string Name => name;
                    public bool IsAvailable { get; set; } = true;
                    public bool IsCaptain { get; set; }
                }
                public sealed class LineupModel
                {
                    public LineupModel()
                    {
                        Squad = [new("Noor"), new("Omar"), new("Maya"), new("Rui")];
                        Squad[2].IsCaptain = true;
                        Pick();
                    }
                    public IReadOnlyList<Player> Squad { get; }
                    public ObservableCollection<Player> Starting { get; } = [];
                    public void Drop(int index) { Squad[index].IsAvailable = false; Pick(); }
                    public void Captain(int index) { foreach (var player in Squad) player.IsCaptain = player == Squad[index]; }
                    private void Pick()
                    {
                        Starting.Clear();
                        foreach (var player in Squad.Where(static player => player.IsAvailable).Reverse()) Starting.Add(player);
                    }
                }
                """)
            .Xaml("Pages/Page.axaml", """<ItemsControl ItemsSource="{Binding Box}" />""", "BoxModel")
            .Xaml("Pages/team/Page.axaml", """<ItemsControl ItemsSource="{Binding Starting}" />""", "LineupModel")
            .Run();
        var pages = result.Pages(out var assembly);
        var shop = assembly.GetType("App.Models.BoxModel")!;
        var team = assembly.GetType("App.Models.LineupModel")!;
        var box = pages.Single(page => page.Route == "/").Kept;
        var lineup = pages.Single(page => page.Route == "/team").Kept;
        var source = (dynamic)Activator.CreateInstance(shop)!;
        source.Change(At(source.All, 1), 2);
        source.Change(At(source.All, 0), -1);
        source.Change(At(source.Fruit, 0), 1);
        var texts = box.Select(member => member.Read((object)source)).ToList();
        var target = (dynamic)Activator.CreateInstance(shop)!;
        var restored = box.Select((member, index) => member.Write((object)target, texts[index])).ToList();
        var squad = (dynamic)Activator.CreateInstance(team)!;
        squad.Drop(1);
        squad.Captain(3);
        var picked = lineup.Select(member => member.Read((object)squad)).ToList();
        var fresh = (dynamic)Activator.CreateInstance(team)!;
        var kept = lineup.Select((member, index) => member.Write((object)fresh, picked[index])).ToList();
        var starting = (IEnumerable<object>)fresh.Starting;
        var gifted = (dynamic)Activator.CreateInstance(shop)!;
        gifted.Extra();
        var withGift = box.Single(member => member.Path == "Box");

        Assert.Empty(result.Diagnostics);
        Assert.Equal(["All", "Fruit", "Box"], box.Select(static member => member.Path));
        Assert.All(restored, Assert.True);
        Assert.Equal(["leek", "pear"], ((IEnumerable<dynamic>)target.Box).Select(static item => (string)item.Id));
        Assert.Same((object)At(target.All, 1), (object)At(target.Box, 0));
        Assert.Same((object)At(target.All, 2), (object)At(target.Box, 1));
        Assert.Equal(2, (int)At(target.All, 1).Quantity);
        Assert.Equal(0, (int)At(target.All, 0).Quantity);
        Assert.DoesNotContain("leek", texts[2], StringComparison.Ordinal);
        Assert.All(kept, Assert.True);
        Assert.Equal(new object[] { At(fresh.Squad, 3), At(fresh.Squad, 2), At(fresh.Squad, 0) }, starting);
        Assert.Equal([false, false, false, true], ((IEnumerable<dynamic>)fresh.Squad).Select(static player => (bool)player.IsCaptain));
        var regifted = (dynamic)Activator.CreateInstance(shop)!;
        Assert.Contains("gift", withGift.Read((object)gifted), StringComparison.Ordinal);
        Assert.True(withGift.Write((object)regifted, withGift.Read((object)gifted)));
        Assert.Equal(4, (int)At(regifted.Box, 1).Quantity);
        Assert.False(withGift.Write(Activator.CreateInstance(shop)!, """["@0.7"]"""));
    }

    [Fact]
    [Trait("AC", "GENERATOR-690")]
    public void ASelectionAmongATreesNodesTravelsAsWhichNodeItIs()
    {
        var result = new GeneratorHarness()
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using System.Linq;
                public abstract class Node
                {
                    public abstract string Title { get; }
                    public virtual IReadOnlyList<Node> Children => [];
                }
                public sealed class Chore(string title) : Node
                {
                    public override string Title => title;
                    public string Owner { get; set; } = "Mei";
                }
                public sealed class Room(string name, IReadOnlyList<Chore> chores) : Node
                {
                    public string Id => name;
                    public override string Title => name;
                    public override IReadOnlyList<Node> Children => chores;
                }
                public sealed class RotaModel
                {
                    public RotaModel()
                    {
                        Rooms = [new("Kitchen", [new("Counters"), new("Fridge")]), new("Bath", [new("Tiles")])];
                        Selected = Rooms[0].Children[0];
                    }
                    public IReadOnlyList<Room> Rooms { get; }
                    public Node? Selected { get; set; }
                    public void Pass() => ((Chore)Selected!).Owner = "Jonas";
                }
                """, "Models/RotaModel.cs")
            .Xaml("Pages/Page.axaml", """
                <TreeView ItemsSource="{Binding Rooms}" SelectedItem="{Binding Selected}">
                  <TreeView.DataTemplates>
                    <TreeDataTemplate DataType="vm:Room" ItemsSource="{Binding Children}"><TextBlock Text="{Binding Title}" /></TreeDataTemplate>
                  </TreeView.DataTemplates>
                </TreeView>
                """, "RotaModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.RotaModel")!;
        var selected = page.Kept.Single(member => member.Path == "Selected");
        var source = (dynamic)Activator.CreateInstance(model)!;
        source.Selected = At(At(source.Rooms, 1).Children, 0);
        var chore = selected.Read((object)source);
        source.Selected = At(source.Rooms, 1);
        var room = selected.Read((object)source);
        var target = (dynamic)Activator.CreateInstance(model)!;
        var restoredChore = selected.Write((object)target, chore);
        var tiles = (object)target.Selected;
        var restoredRoom = selected.Write((object)target, room);

        Assert.DoesNotContain(result.Diagnostics, static diagnostic => diagnostic.Id == "AIOROS044");
        Assert.Equal("4", chore);
        Assert.True(restoredChore);
        Assert.Same((object)At(At(target.Rooms, 1).Children, 0), tiles);
        Assert.True(restoredRoom);
        Assert.Same((object)At(target.Rooms, 1), (object)target.Selected);
        Assert.False(selected.Write((object)target, "9"));
    }

    private const string Tallies = """
        namespace App.Models;
        using System.Collections.Generic;
        using System.Collections.ObjectModel;
        using System.Linq;
        public sealed record Species(string Name, string Habitat);
        public sealed class Tally(Species species, int count)
        {
            public string Id => species.Name;
            public string Habitat => species.Habitat;
            public int Count { get; set; } = count;
        }
        public sealed class CountModel
        {
            private readonly List<Tally> _all = [new(new("Robin", "Garden"), 2), new(new("Heron", "Water"), 1)];
            public CountModel() => Refresh();
            public ObservableCollection<Tally> Shown { get; } = [];
            public bool Water { get; set; } = true;
            public void Add(string name, string habitat)
            {
                var tally = new Tally(new(name, habitat), 1);
                _all.Add(tally);
                Refresh();
            }
            public void Up(Tally tally) => tally.Count++;
            public void Drop(Tally tally) { _all.Remove(tally); Refresh(); }
            public int Birds => _all.Sum(static t => t.Count);
            public void Refresh()
            {
                Shown.Clear();
                foreach (var t in _all.Where(t => Water || t.Habitat != "Water")) Shown.Add(t);
            }
        }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-691")]
    public void AnItemAListDoesNotHoldIsCreatedThroughTheConstructorItsStateNames()
    {
        var result = new GeneratorHarness().Source(Tallies).Xaml("Pages/Page.axaml", """<ItemsControl ItemsSource="{Binding Shown}" />""", "CountModel").Run();
        var kept = result.Pages(out var assembly).Single().Kept;
        var type = assembly.GetType("App.Models.CountModel")!;
        var source = (dynamic)Activator.CreateInstance(type)!;
        source.Add("Kingfisher", "Water");
        source.Up(At(source.Shown, 2));
        var texts = kept.Select(member => member.Read((object)source)).ToList();
        var target = (dynamic)Activator.CreateInstance(type)!;
        var restored = kept.Select((member, index) => member.Write((object)target, texts[index])).ToList();
        var all = kept.Single(member => member.Path == "_all");

        Assert.Empty(result.Diagnostics);
        Assert.All(restored, Assert.True);
        Assert.Equal(["Robin", "Heron", "Kingfisher"], ((IEnumerable<dynamic>)target.Shown).Select(static tally => (string)tally.Id));
        Assert.Equal(2, (int)At(target.Shown, 2).Count);
        Assert.Equal("Water", (string)At(target.Shown, 2).Habitat);
        Assert.Equal(5, (int)target.Birds);
        Assert.False(all.Write(Activator.CreateInstance(type)!, Aioros.Pages.KeptValues.Join([Aioros.Pages.KeptValues.Join(["Kingfisher", Aioros.Pages.KeptValues.Join(["not a species", "1", "1"])])])));
    }

    [Fact]
    [Trait("AC", "GENERATOR-692")]
    public void AListWhoseItemsAListTheModelsCodeFillsHoldsTravelsAsWhichItemsTheyAre()
    {
        var result = new GeneratorHarness().Source(Tallies).Xaml("Pages/Page.axaml", """<ItemsControl ItemsSource="{Binding Shown}" />""", "CountModel").Run();
        var kept = result.Pages(out var assembly).Single().Kept;
        var type = assembly.GetType("App.Models.CountModel")!;
        var source = (dynamic)Activator.CreateInstance(type)!;
        source.Add("Kingfisher", "Water");
        var texts = kept.Select(member => member.Read((object)source)).ToList();
        var target = (dynamic)Activator.CreateInstance(type)!;
        var restored = kept.Select((member, index) => member.Write((object)target, texts[index])).ToList();
        target.Up(At(target.Shown, 2));

        Assert.All(restored, Assert.True);
        Assert.Equal(["_all", "Shown"], kept.Where(static member => member.Path is "_all" or "Shown").Select(static member => member.Path));
        Assert.Equal("""["@0.0","@0.1","@0.2"]""", texts[kept.ToList().FindIndex(static member => member.Path == "Shown")]);
        Assert.Contains("Kingfisher", texts[kept.ToList().FindIndex(static member => member.Path == "_all")], StringComparison.Ordinal);
        Assert.Equal(5, (int)target.Birds);
    }

    [Fact]
    [Trait("AC", "GENERATOR-694")]
    public void ATupleHoldingAViewModelAnotherListHoldsTravelsAsWhichItemItIs()
    {
        var undoable = Tallies
            .Replace("public void Up(Tally tally) => tally.Count++;", "private readonly Stack<(Tally Tally, int Before)> _undo = new();\n    public void Up(Tally tally) { _undo.Push((tally, tally.Count)); tally.Count++; }\n    public void Undo() { if (_undo.TryPop(out var last)) last.Tally.Count = last.Before; }", StringComparison.Ordinal)
            .Replace("_all.Add(tally);", "_all.Add(tally);\n        _undo.Push((tally, 0));", StringComparison.Ordinal);
        var result = new GeneratorHarness().Source(undoable).Xaml("Pages/Page.axaml", """<ItemsControl ItemsSource="{Binding Shown}" />""", "CountModel").Run();
        var kept = result.Pages(out var assembly).Single().Kept.ToList();
        var type = assembly.GetType("App.Models.CountModel")!;
        var source = (dynamic)Activator.CreateInstance(type)!;
        source.Add("Kingfisher", "Water");
        source.Up(At(source.Shown, 0));
        var texts = kept.Select(member => member.Read((object)source)).ToList();
        var target = (dynamic)Activator.CreateInstance(type)!;
        var restored = kept.Select((member, index) => member.Write((object)target, texts[index])).ToList();
        target.Undo();
        var once = (int)target.Birds;
        target.Undo();

        Assert.Empty(result.Diagnostics);
        Assert.All(restored, Assert.True);
        Assert.Equal("""["[\u0022@0.0\u0022,\u00222\u0022]","[\u0022@0.2\u0022,\u00220\u0022]"]""", texts[kept.FindIndex(static member => member.Path == "_undo")]);
        Assert.Equal(4, once);
        Assert.Equal(2, (int)At(target.Shown, 0).Count);
        Assert.Equal(0, (int)At(target.Shown, 2).Count);
        Assert.Equal(3, (int)target.Birds);
    }

    private static dynamic At(object list, int index) => ((IEnumerable<object>)list).ElementAt(index);
}
