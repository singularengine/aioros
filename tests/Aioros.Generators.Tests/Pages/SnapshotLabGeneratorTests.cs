using static Aioros.Generators.Tests.Pages.Snapshots;

namespace Aioros.Generators.Tests.Pages;

public sealed class SnapshotLabGeneratorTests
{
    private const string Tailor = """
        namespace App.Models;
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using CommunityToolkit.Mvvm.ComponentModel;
        public enum Stage { Waiting, InWork, Ready }
        public abstract class Node : ObservableObject { public abstract string Title { get; } }
        public sealed partial class Order : Node
        {
            public required int Ticket { get; init; }
            public required string Customer { get; init; }
            public required string Notes { get; init; }
            [ObservableProperty] public partial Stage Stage { get; set; }
            public override string Title => "#" + Ticket;
        }
        public sealed class Group(Stage stage, IReadOnlyList<Order> orders) : Node
        {
            public Stage Stage => stage;
            public IReadOnlyList<Order> Orders => orders;
            public override string Title => stage.ToString();
        }
        public sealed class Workroom
        {
            public List<Order> Orders() =>
            [
                new() { Ticket = 412, Customer = "Okafor", Notes = "Wedding on the 21st", Stage = Stage.InWork },
                new() { Ticket = 414, Customer = "Patel", Notes = "Lining in burgundy", Stage = Stage.Waiting },
            ];
        }
        public sealed partial class TailorModel : ObservableValidator
        {
            private readonly List<Order> _orders;
            public TailorModel(Workroom workroom) { _orders = workroom.Orders(); Selected = _orders[0]; }
            public IReadOnlyList<Group> Groups => [.. Enum.GetValues<Stage>().Select(s => new Group(s, [.. _orders.Where(o => o.Stage == s)]))];
            public IReadOnlyList<Order> Orders => _orders;
            [ObservableProperty] public partial Node? Selected { get; set; }
            public Order? Order => Selected as Order;
            public void Add(string customer) { var order = new Order { Ticket = _orders.Max(o => o.Ticket) + 1, Customer = customer, Notes = "", Stage = Stage.Waiting }; _orders.Add(order); Selected = order; }
            public void Move(int index) { var order = _orders[index]; order.Stage = order.Stage + 1; Selected = order; }
            public void Pick(int index) => Selected = _orders[index];
        }
        """;

    private const string TailorGenerated = """
        namespace App.Models;
        public sealed partial class Order { public partial Stage Stage { get => field; set { field = value; OnPropertyChanged(nameof(Stage)); } } }
        public sealed partial class TailorModel { public partial Node? Selected { get => field; set { field = value; OnPropertyChanged(nameof(Selected)); } } }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-710")]
    public void LanesAListAHookRebuildsKeepsTheSubscriptionsTheHookMade()
    {
        var result = new GeneratorHarness()
            .Source(ToolkitStubs.Toolkit)
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using System.Linq;
                using CommunityToolkit.Mvvm.ComponentModel;
                public sealed partial class Slot : ObservableObject
                {
                    public required int Lane { get; init; }
                    public required int Hour { get; init; }
                    public required string TakenBy { get; init; }
                    [ObservableProperty] public partial bool Picked { get; set; }
                }
                public sealed record Lane(int Number, IReadOnlyList<Slot> Slots);
                public sealed class Pool
                {
                    public IReadOnlyList<Lane> LanesFor(int day) =>
                        [.. Enumerable.Range(1, 3).Select(n => new Lane(n, [.. Enumerable.Range(7, 4).Select(h => new Slot { Lane = n, Hour = h, TakenBy = (day + n + h) % 3 == 0 ? "club" : "" })]))];
                }
                public sealed partial class LanesModel : ObservableObject
                {
                    private readonly Pool _pool;
                    public LanesModel(Pool pool) { _pool = pool; Day = 14; Lanes = Build(Day); }
                    [ObservableProperty] public partial int Day { get; set; }
                    [ObservableProperty] public partial IReadOnlyList<Lane> Lanes { get; private set; }
                    public int Count { get; private set; }
                    partial void OnDayChanged(int value) { Lanes = Build(value); Refresh(); }
                    private IReadOnlyList<Lane> Build(int day)
                    {
                        var lanes = _pool.LanesFor(day);
                        foreach (var slot in lanes.SelectMany(static lane => lane.Slots)) slot.PropertyChanged += (_, _) => Refresh();
                        return lanes;
                    }
                    private void Refresh() => Count = Lanes?.Sum(static lane => lane.Slots.Count(static slot => slot.Picked)) ?? 0;
                    public void Pick(int lane, int hour) => Lanes[lane].Slots[hour].Picked = true;
                    public string Taken => string.Join(",", Lanes.SelectMany(static lane => lane.Slots).Select(static slot => slot.TakenBy.Length));
                }
                """)
            .Generated("""
                namespace App.Models;
                public sealed partial class Slot { public partial bool Picked { get => field; set { if (field != value) { field = value; OnPropertyChanged(nameof(Picked)); } } } }
                public sealed partial class LanesModel
                {
                    public partial int Day { get => field; set { if (field != value) { field = value; OnDayChanged(value); OnPropertyChanged(nameof(Day)); } } }
                    public partial System.Collections.Generic.IReadOnlyList<Lane> Lanes { get => field; private set { field = value; OnPropertyChanged(nameof(Lanes)); } }
                    partial void OnDayChanged(int value);
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "LanesModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var (model, pool) = (assembly.GetType("App.Models.LanesModel")!, assembly.GetType("App.Models.Pool")!);
        dynamic Built() => Activator.CreateInstance(model, Activator.CreateInstance(pool))!;
        var (built, first, second, third) = (Built(), Built(), Built(), Built());
        var expected = Built();
        expected.Day = 20;
        var entries = Posted(page, (object)built, null, () => { built.Day = 20; built.Pick(0, 1); });
        entries = Posted(page, (object)first, entries, () => first.Pick(2, 3));
        entries = Posted(page, (object)second, entries, () => { });

        Assert.Equal(["AIOROS107"], result.Diagnostics.Select(static diagnostic => diagnostic.Id));
        Assert.Contains("'ObservableObject.PropertyChanged' is subscribed in 'LanesModel.Build'", result.Diagnostics[0].GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Null(Restored(page, entries, (object)third));
        Assert.Equal(20, (int)third.Day);
        Assert.Equal((string)expected.Taken, (string)third.Taken);
        Assert.Equal((2, 2), ((int)first.Count, (int)third.Count));
        third.Pick(1, 0);
        Assert.Equal(3, (int)third.Count);
    }

    [Fact]
    [Trait("AC", "GENERATOR-711")]
    public void TailorAnItemAddedToAPrivateListTravelsAndTheSelectionIsThatItem()
    {
        var result = new GeneratorHarness().Source(ToolkitStubs.Toolkit).Source(Tailor).Generated(TailorGenerated).Xaml("Pages/Page.axaml", "<TextBlock />", "TailorModel").Run();
        var page = result.Pages(out var assembly).Single();
        var (model, workroom) = (assembly.GetType("App.Models.TailorModel")!, assembly.GetType("App.Models.Workroom")!);
        dynamic Built() => Activator.CreateInstance(model, Activator.CreateInstance(workroom))!;
        var (built, first, second) = (Built(), Built(), Built());
        var entries = Posted(page, (object)built, null, () => { built.Move(1); built.Add("Rossi"); });
        entries = Posted(page, (object)first, entries, () => first.Add("Byrne"));
        Assert.Null(Restored(page, entries, (object)second));
        var orders = (IEnumerable<dynamic>)second.Orders;

        Assert.Empty(result.Diagnostics);
        Assert.Equal(["Okafor", "Patel", "Rossi", "Byrne"], orders.Select(static order => (string)order.Customer));
        Assert.Equal([412, 414, 415, 416], orders.Select(static order => (int)order.Ticket));
        Assert.Equal("InWork", ((object)orders.ElementAt(1).Stage).ToString());
        Assert.Same(orders.Last(), second.Selected);
        Assert.Equal(["Rossi", "Byrne"], ((IEnumerable<dynamic>)((IEnumerable<dynamic>)second.Groups).First().Orders).Select(static order => (string)order.Customer));
    }

    [Fact]
    [Trait("AC", "GENERATOR-712")]
    public void TailorADetailBoundToTheSelectionShowsTheSelectedItemAfterAPost()
    {
        var result = new GeneratorHarness().Source(ToolkitStubs.Toolkit).Source(Tailor).Generated(TailorGenerated).Xaml("Pages/Page.axaml", "<TextBlock />", "TailorModel").Run();
        var page = result.Pages(out var assembly).Single();
        var (model, workroom) = (assembly.GetType("App.Models.TailorModel")!, assembly.GetType("App.Models.Workroom")!);
        var (built, fresh) = ((dynamic)Activator.CreateInstance(model, Activator.CreateInstance(workroom))!, (dynamic)Activator.CreateInstance(model, Activator.CreateInstance(workroom))!);
        Carry(page, (object)built, () => built.Pick(1), (object)fresh);

        Assert.Empty(result.Diagnostics);
        Assert.Same(((IEnumerable<object>)fresh.Orders).ElementAt(1), fresh.Order);
        Assert.Equal("Lining in burgundy", (string)fresh.Order.Notes);
    }

    [Fact]
    [Trait("AC", "GENERATOR-713")]
    public void BoxlotTheBoxesOfAPrivateListOfRoomsKeepWhatCommandsChanged()
    {
        var result = new GeneratorHarness()
            .Source(ToolkitStubs.Toolkit)
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using CommunityToolkit.Mvvm.ComponentModel;
                public sealed partial class Box : ObservableObject
                {
                    public required string Name { get; init; }
                    [ObservableProperty] public partial bool IsPacked { get; set; }
                    [ObservableProperty] public partial bool Fragile { get; set; }
                }
                public sealed partial class Room : ObservableObject
                {
                    public required string Name { get; init; }
                    public required IReadOnlyList<Box> Boxes { get; init; }
                    [ObservableProperty] public partial IReadOnlyList<Box> Shown { get; set; } = [];
                    [ObservableProperty] public partial Box? Picked { get; set; }
                }
                public sealed class Inventory
                {
                    public IReadOnlyList<Room> Seed() =>
                        [new() { Name = "Study", Boxes = [new() { Name = "Books" }, new() { Name = "Lamp" }] }, new() { Name = "Kitchen", Boxes = [new() { Name = "Plates" }] }];
                }
                public sealed class MoveModel
                {
                    private readonly IReadOnlyList<Room> _all;
                    public MoveModel(Inventory inventory)
                    {
                        _all = inventory.Seed();
                        foreach (var room in _all)
                        {
                            room.Shown = room.Boxes;
                            room.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(Room.Picked)) Seen++; };
                        }
                    }
                    public int Seen { get; private set; }
                    public IReadOnlyList<Room> Rooms => _all;
                    public void PackAll(int room) { foreach (var box in _all[room].Boxes) box.IsPacked = true; }
                }
                """)
            .Generated("""
                namespace App.Models;
                public sealed partial class Box
                {
                    public partial bool IsPacked { get => field; set { field = value; OnPropertyChanged(nameof(IsPacked)); } }
                    public partial bool Fragile { get => field; set { field = value; OnPropertyChanged(nameof(Fragile)); } }
                }
                public sealed partial class Room
                {
                    public partial System.Collections.Generic.IReadOnlyList<Box> Shown { get => field; set { field = value; OnPropertyChanged(nameof(Shown)); } }
                    public partial Box? Picked { get => field; set { field = value; OnPropertyChanged(nameof(Picked)); } }
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "MoveModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var (model, inventory) = (assembly.GetType("App.Models.MoveModel")!, assembly.GetType("App.Models.Inventory")!);
        var (built, fresh) = ((dynamic)Activator.CreateInstance(model, Activator.CreateInstance(inventory))!, (dynamic)Activator.CreateInstance(model, Activator.CreateInstance(inventory))!);
        Carry(page, (object)built, () => { built.PackAll(0); At(At(built.Rooms, 1).Boxes, 0).Fragile = true; At(built.Rooms, 0).Picked = At(At(built.Rooms, 0).Boxes, 1); }, (object)fresh);
        var seen = (int)fresh.Seen;
        At(fresh.Rooms, 0).Picked = At(At(fresh.Rooms, 0).Boxes, 0);

        Assert.Empty(result.Diagnostics);
        Assert.Equal([true, true, false], ((IEnumerable<dynamic>)fresh.Rooms).SelectMany(static room => (IEnumerable<dynamic>)room.Boxes).Select(static box => (bool)box.IsPacked));
        Assert.True((bool)At(At(fresh.Rooms, 1).Boxes, 0).Fragile);
        Assert.Equal(1, seen);
        Assert.Equal(2, (int)fresh.Seen);
    }

    [Fact]
    [Trait("AC", "GENERATOR-714")]
    public void FernTheItemsOfAPrivateListAServiceBuiltKeepTheirChanges()
    {
        var result = new GeneratorHarness()
            .Source(ToolkitStubs.Toolkit)
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using System.Collections.ObjectModel;
                using System.Linq;
                using CommunityToolkit.Mvvm.ComponentModel;
                public sealed partial class Plant : ObservableObject
                {
                    public required string Name { get; init; }
                    public required int Every { get; init; }
                    [ObservableProperty] public partial int DaysSince { get; set; }
                    public ObservableCollection<string> Log { get; } = [];
                    public bool IsThirsty => DaysSince >= Every;
                }
                public sealed class Greenhouse
                {
                    public IReadOnlyList<Plant> Plants() => [new() { Name = "Bertie", Every = 2, DaysSince = 3 }, new() { Name = "Sid", Every = 5, DaysSince = 1 }, new() { Name = "Basil", Every = 1, DaysSince = 1 }];
                }
                public sealed partial class FernModel : ObservableObject
                {
                    private readonly IReadOnlyList<Plant> _plants;
                    public FernModel(Greenhouse greenhouse) => _plants = greenhouse.Plants();
                    [ObservableProperty] public partial bool ThirstyOnly { get; set; }
                    [ObservableProperty] public partial Plant? Picked { get; set; }
                    public IReadOnlyList<Plant> Shown => [.. _plants.Where(p => !ThirstyOnly || p.IsThirsty)];
                    public void Water(Plant plant) { plant.DaysSince = 0; plant.Log.Add("watered"); }
                }
                """)
            .Generated("""
                namespace App.Models;
                public sealed partial class Plant { public partial int DaysSince { get => field; set { field = value; OnPropertyChanged(nameof(DaysSince)); } } }
                public sealed partial class FernModel
                {
                    public partial bool ThirstyOnly { get => field; set { field = value; OnPropertyChanged(nameof(ThirstyOnly)); } }
                    public partial Plant? Picked { get => field; set { field = value; OnPropertyChanged(nameof(Picked)); } }
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "FernModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var (model, greenhouse) = (assembly.GetType("App.Models.FernModel")!, assembly.GetType("App.Models.Greenhouse")!);
        var (built, fresh) = ((dynamic)Activator.CreateInstance(model, Activator.CreateInstance(greenhouse))!, (dynamic)Activator.CreateInstance(model, Activator.CreateInstance(greenhouse))!);
        Carry(page, (object)built, () => { built.Water(At(built.Shown, 0)); built.Picked = At(built.Shown, 1); }, (object)fresh);
        var bertie = ((IEnumerable<dynamic>)fresh.Shown).First();
        fresh.ThirstyOnly = true;

        Assert.Empty(result.Diagnostics);
        Assert.Equal((0, "watered"), ((int)bertie.DaysSince, (string)bertie.Log[0]));
        Assert.Equal("Sid", (string)fresh.Picked.Name);
        Assert.Same(fresh.Picked, ((IEnumerable<dynamic>)Snapshots.Field((object)fresh, "_plants")!).ElementAt(1));
        Assert.Equal(["Basil"], ((IEnumerable<dynamic>)fresh.Shown).Select(static plant => (string)plant.Name));
    }

    [Fact]
    [Trait("AC", "GENERATOR-715")]
    public void MashAReadingAddedToAnItemsCollectionTravels()
    {
        var result = new GeneratorHarness()
            .Source(ToolkitStubs.Toolkit)
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using System.Collections.ObjectModel;
                using CommunityToolkit.Mvvm.ComponentModel;
                public sealed record Reading(int Day, double Gravity);
                public sealed class Batch
                {
                    public required string Name { get; init; }
                    public required double Original { get; init; }
                    public ObservableCollection<Reading> Readings { get; } = [];
                    public double Latest => Readings.Count > 0 ? Readings[^1].Gravity : Original;
                }
                public sealed partial class MashModel : ObservableObject
                {
                    public MashModel()
                    {
                        Batches = [new() { Name = "Wit", Original = 1.05 }, new() { Name = "Stout", Original = 1.07 }];
                        Batches[0].Readings.Add(new(1, 1.045));
                        Batches[0].Readings.Add(new(2, 1.041));
                        Picked = Batches[0];
                    }
                    public IReadOnlyList<Batch> Batches { get; }
                    [ObservableProperty] public partial Batch? Picked { get; set; }
                    public void Log(double gravity) => Picked!.Readings.Add(new(Picked.Readings.Count + 1, gravity));
                }
                """)
            .Generated("""
                namespace App.Models;
                public sealed partial class MashModel { public partial Batch? Picked { get => field; set { field = value; OnPropertyChanged(nameof(Picked)); } } }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "MashModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.MashModel")!;
        var (built, fresh) = ((dynamic)Activator.CreateInstance(model)!, (dynamic)Activator.CreateInstance(model)!);
        Carry(page, (object)built, () => built.Log(1.030), (object)fresh);

        Assert.Empty(result.Diagnostics);
        Assert.Equal([1.045, 1.041, 1.030], ((IEnumerable<dynamic>)At(fresh.Batches, 0).Readings).Select(static reading => (double)reading.Gravity));
        Assert.Equal(1.030, (double)fresh.Picked.Latest);
    }

    [Fact]
    [Trait("AC", "GENERATOR-716")]
    public void BirdsongATallyCreatedByAPostItsFilteredViewAndItsUndoHistoryTravel()
    {
        var result = new GeneratorHarness()
            .Source(ToolkitStubs.Toolkit)
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using System.Collections.ObjectModel;
                using System.Linq;
                using CommunityToolkit.Mvvm.ComponentModel;
                public sealed record Species(string Name, string Habitat);
                public sealed partial class Tally(Species species, int count) : ObservableObject
                {
                    public string Name => species.Name;
                    public string Habitat => species.Habitat;
                    [ObservableProperty] public partial int Count { get; set; } = count;
                }
                public sealed partial class Filter(string name, bool isOn) : ObservableObject
                {
                    public string Name => name;
                    [ObservableProperty] public partial bool IsOn { get; set; } = isOn;
                }
                public sealed class Survey { public IReadOnlyList<Species> Guide { get; } = [new("Robin", "Garden"), new("Heron", "Water"), new("Kingfisher", "Water")]; }
                public sealed class CountModel
                {
                    private readonly Survey _survey;
                    private readonly List<Tally> _all;
                    private readonly Stack<(Tally Tally, int Before)> _undo = new();
                    public CountModel(Survey survey)
                    {
                        _survey = survey;
                        _all = [new(survey.Guide[0], 2), new(survey.Guide[1], 1)];
                        Filters = [new("Garden", true), new("Water", true)];
                        foreach (var filter in Filters) filter.PropertyChanged += (_, _) => Refresh();
                        Refresh();
                    }
                    public IReadOnlyList<Filter> Filters { get; }
                    public ObservableCollection<Tally> Shown { get; } = [];
                    public IReadOnlyList<Tally> All => _all;
                    public void Add(string name) { var tally = new Tally(_survey.Guide.First(s => s.Name == name), 0); _all.Add(tally); Refresh(); Change(tally, 1); }
                    public void Change(Tally tally, int count) { _undo.Push((tally, tally.Count)); tally.Count = count; }
                    public void Undo() { if (_undo.TryPop(out var step)) step.Tally.Count = step.Before; }
                    private void Refresh() { Shown.Clear(); foreach (var t in _all.Where(t => Filters.Any(f => f.IsOn && f.Name == t.Habitat))) Shown.Add(t); }
                }
                """)
            .Generated("""
                namespace App.Models;
                public sealed partial class Tally { public partial int Count { get => field; set { field = value; OnPropertyChanged(nameof(Count)); } } }
                public sealed partial class Filter { public partial bool IsOn { get => field; set { field = value; OnPropertyChanged(nameof(IsOn)); } } }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "CountModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var (model, survey) = (assembly.GetType("App.Models.CountModel")!, assembly.GetType("App.Models.Survey")!);
        var (built, fresh) = ((dynamic)Activator.CreateInstance(model, Activator.CreateInstance(survey))!, (dynamic)Activator.CreateInstance(model, Activator.CreateInstance(survey))!);
        Carry(page, (object)built, () => { built.Add("Kingfisher"); built.Change(At(built.All, 0), 3); At(built.Filters, 0).IsOn = false; }, (object)fresh);
        var kingfisher = At(fresh.All, 2);
        var shown = ((IEnumerable<dynamic>)fresh.Shown).Select(static tally => (string)tally.Name).ToList();
        At(fresh.Filters, 0).IsOn = true;
        var refilled = ((IEnumerable<dynamic>)fresh.Shown).Select(static tally => (string)tally.Name).ToList();
        fresh.Undo();
        fresh.Undo();

        Assert.Empty(result.Diagnostics);
        Assert.Equal(("Kingfisher", "Water"), ((string)kingfisher.Name, (string)kingfisher.Habitat));
        Assert.Contains((object)kingfisher, (IEnumerable<object>)fresh.Shown);
        Assert.Equal(["Heron", "Kingfisher"], shown);
        Assert.Equal(["Robin", "Heron", "Kingfisher"], refilled);
        Assert.Equal([2, 1, 0], ((IEnumerable<dynamic>)fresh.All).Select(static tally => (int)tally.Count));
    }

    [Fact]
    [Trait("AC", "GENERATOR-717")]
    public void RosterALineupReorderedAndItsCaptainStayTheSquadsPlayers()
    {
        var result = new GeneratorHarness()
            .Source(ToolkitStubs.Toolkit)
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using System.Collections.ObjectModel;
                using System.Linq;
                using CommunityToolkit.Mvvm.ComponentModel;
                public sealed partial class Player(string name) : ObservableObject
                {
                    public string Name => name;
                    [ObservableProperty] public partial bool IsCaptain { get; set; }
                    [ObservableProperty] public partial bool Starts { get; set; }
                }
                public sealed class Squad { public IReadOnlyList<Player> Players() => [new("Noor") { Starts = true }, new("Omar") { Starts = true }, new("Maya"), new("Rui")]; }
                public sealed class RosterModel
                {
                    private readonly IReadOnlyList<Player> _squad;
                    public RosterModel(Squad squad)
                    {
                        _squad = squad.Players();
                        foreach (var player in _squad) player.PropertyChanged += (_, _) => Starters = _squad.Count(static p => p.Starts);
                        Fill();
                    }
                    public int Starters { get; private set; } = 2;
                    public ObservableCollection<Player> Starting { get; } = [];
                    public ObservableCollection<Player> Bench { get; } = [];
                    public void Sit(int index) { Starting[index].Starts = false; Fill(); }
                    public void Start(int index) { Bench[index].Starts = true; Fill(); }
                    public void Captain(int index) { foreach (var player in _squad) player.IsCaptain = player == Starting[index]; }
                    public IReadOnlyList<Player> Squad => _squad;
                    private void Fill()
                    {
                        Starting.Clear(); Bench.Clear();
                        foreach (var player in _squad.Reverse()) (player.Starts ? Starting : Bench).Add(player);
                    }
                }
                """)
            .Generated("""
                namespace App.Models;
                public sealed partial class Player
                {
                    public partial bool IsCaptain { get => field; set { field = value; OnPropertyChanged(nameof(IsCaptain)); } }
                    public partial bool Starts { get => field; set { field = value; OnPropertyChanged(nameof(Starts)); } }
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "RosterModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var (model, squad) = (assembly.GetType("App.Models.RosterModel")!, assembly.GetType("App.Models.Squad")!);
        var (built, fresh) = ((dynamic)Activator.CreateInstance(model, Activator.CreateInstance(squad))!, (dynamic)Activator.CreateInstance(model, Activator.CreateInstance(squad))!);
        Carry(page, (object)built, () => { built.Sit(1); built.Start(0); built.Captain(0); }, (object)fresh);
        var players = (IEnumerable<object>)fresh.Squad;
        var starting = ((IEnumerable<object>)fresh.Starting).ToList();
        At(fresh.Squad, 2).Starts = true;

        Assert.Empty(result.Diagnostics);
        Assert.Equal([players.ElementAt(3), players.ElementAt(1)], starting);
        Assert.Equal([players.ElementAt(2), players.ElementAt(0)], (IEnumerable<object>)fresh.Bench);
        Assert.Equal([false, false, false, true], ((IEnumerable<dynamic>)fresh.Squad).Select(static player => (bool)player.IsCaptain));
        Assert.Equal(3, (int)fresh.Starters);
    }

    [Fact]
    [Trait("AC", "GENERATOR-718")]
    public void HarvestABasketOfCatalogueItemsStaysTheCataloguesItems()
    {
        var result = new GeneratorHarness()
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using System.Collections.ObjectModel;
                using System.Linq;
                public sealed class Produce(string id, bool fruit) { public string Id => id; public bool IsFruit => fruit; public int Quantity { get; set; } }
                public sealed class HarvestModel
                {
                    public HarvestModel()
                    {
                        All = [new("kale", false), new("leek", false), new("pear", true), new("plum", true)];
                        Vegetables = [.. All.Where(static item => !item.IsFruit)];
                        Fruit = [.. All.Where(static item => item.IsFruit)];
                        Change(All[0], 1);
                    }
                    public IReadOnlyList<Produce> All { get; }
                    public IReadOnlyList<Produce> Vegetables { get; }
                    public IReadOnlyList<Produce> Fruit { get; }
                    public ObservableCollection<Produce> Box { get; } = [];
                    public void Change(Produce item, int delta)
                    {
                        item.Quantity += delta;
                        if (item.Quantity > 0 && !Box.Contains(item)) Box.Add(item);
                        else if (item.Quantity == 0) Box.Remove(item);
                    }
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "HarvestModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.HarvestModel")!;
        var (built, fresh) = ((dynamic)Activator.CreateInstance(model)!, (dynamic)Activator.CreateInstance(model)!);
        Carry(page, (object)built, () => { built.Change(At(built.Vegetables, 1), 2); built.Change(At(built.Fruit, 0), 1); built.Change(At(built.All, 0), -1); }, (object)fresh);
        var all = ((IEnumerable<dynamic>)fresh.All).ToList();

        Assert.Empty(result.Diagnostics);
        Assert.Equal(new object[] { all[1], all[2] }, (IEnumerable<object>)fresh.Box);
        Assert.Equal([0, 2, 1, 0], all.Select(static item => (int)item.Quantity));
        Assert.Same(all[2], ((IEnumerable<object>)fresh.Fruit).First());
    }

    [Fact]
    [Trait("AC", "GENERATOR-719")]
    public void GridlockASheetsCurrentCellIsItsOwnCellAndAnEditTravelsAsASmallDelta()
    {
        var result = new GeneratorHarness()
            .Source(ToolkitStubs.Toolkit)
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using System.Linq;
                using CommunityToolkit.Mvvm.ComponentModel;
                public sealed partial class Cell(SheetModel sheet, int row, int column) : ObservableObject
                {
                    public int Row => row;
                    public int Column => column;
                    public SheetModel Sheet => sheet;
                    public string Address => ((char)('A' + column)).ToString() + (row + 1);
                    [ObservableProperty] public partial string Raw { get; set; } = "";
                }
                public sealed class SheetRow(SheetModel sheet, int row) { public Cell[] Cells { get; } = [.. Enumerable.Range(0, 26).Select(c => new Cell(sheet, row, c))]; }
                public sealed partial class SheetModel : ObservableObject
                {
                    public SheetModel() { Rows = [.. Enumerable.Range(0, 1000).Select(r => new SheetRow(this, r))]; Current = Rows[1].Cells[1]; }
                    public IReadOnlyList<SheetRow> Rows { get; }
                    [ObservableProperty] public partial Cell? Current { get; set; }
                    public void Edit(string address, string raw) { Current = Rows.SelectMany(static r => r.Cells).First(c => c.Address == address); Current.Raw = raw; }
                }
                """)
            .Generated("""
                namespace App.Models;
                public sealed partial class Cell { public partial string Raw { get => field; set { field = value; OnPropertyChanged(nameof(Raw)); } } }
                public sealed partial class SheetModel { public partial Cell? Current { get => field; set { field = value; OnPropertyChanged(nameof(Current)); } } }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "SheetModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.SheetModel")!;
        var (built, fresh) = ((dynamic)Activator.CreateInstance(model)!, (dynamic)Activator.CreateInstance(model)!);
        var entries = Carry(page, (object)built, () => built.Edit("C7", "=SUM(A1:A3)"), (object)fresh);
        var rows = (IEnumerable<dynamic>)fresh.Rows;

        Assert.Empty(result.Diagnostics);
        Assert.Same(rows.ElementAt(6).Cells[2], fresh.Current);
        Assert.Equal(("=SUM(A1:A3)", ""), ((string)fresh.Current.Raw, (string)rows.ElementAt(1).Cells[1].Raw));
        Assert.Equal(2, Entries(entries));
        Assert.True(System.Text.Encoding.UTF8.GetByteCount(entries) < 1024, entries);
    }

    [Fact]
    [Trait("AC", "GENERATOR-720")]
    public void BabelARecordAModelSwapsForAnotherIsNeverWrittenInto()
    {
        var result = new GeneratorHarness()
            .Source("""
                namespace App.Models;
                public sealed class Go : System.Windows.Input.ICommand
                {
                    public event System.EventHandler? CanExecuteChanged { add { } remove { } }
                    public bool CanExecute(object? parameter) => true;
                    public void Execute(object? parameter) { }
                }
                public sealed record UiText(string Title, string Book, System.Windows.Input.ICommand Pick, System.Collections.Generic.IReadOnlyDictionary<string, string> Stays);
                public static class Translations
                {
                    public static readonly Go Shared = new();
                    public static readonly UiText English = new("Find a quiet place", "Book now", Shared, new System.Collections.Generic.Dictionary<string, string> { ["loft"] = "Cliffside Loft" });
                    public static readonly UiText Arabic = new("اعثر على مكان هادئ", "احجز الآن", Shared, new System.Collections.Generic.Dictionary<string, string> { ["loft"] = "علية الجرف" });
                    public static UiText For(string code) => code == "ar" ? Arabic : English;
                }
                public sealed class BabelModel
                {
                    public UiText T { get; private set; } = Translations.For("en");
                    public void Speak() => T = Translations.For("ar");
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "BabelModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.BabelModel")!;
        var english = assembly.GetType("App.Models.Translations")!.GetField("English")!;
        var (built, fresh) = ((dynamic)Activator.CreateInstance(model)!, (dynamic)Activator.CreateInstance(model)!);
        var pick = fresh.T.Pick;
        Carry(page, (object)built, () => built.Speak(), (object)fresh);
        var after = (dynamic)Activator.CreateInstance(model)!;

        Assert.Empty(result.Diagnostics);
        Assert.Equal(("اعثر على مكان هادئ", "احجز الآن", "علية الجرف"), ((string)fresh.T.Title, (string)fresh.T.Book, (string)fresh.T.Stays["loft"]));
        Assert.Same(pick, fresh.T.Pick);
        Assert.Equal(("Find a quiet place", "Cliffside Loft"), ((string)((dynamic)english.GetValue(null)!).Title, (string)((dynamic)english.GetValue(null)!).Stays["loft"]));
        Assert.Equal(("Find a quiet place", "Cliffside Loft"), ((string)after.T.Title, (string)after.T.Stays["loft"]));
    }

    [Fact]
    [Trait("AC", "GENERATOR-721")]
    public void CellarAHookThatRefreshesAViewTheModelHoldsIsReplayed()
    {
        var result = new GeneratorHarness()
            .Source(ToolkitStubs.Toolkit)
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using System.Linq;
                using CommunityToolkit.Mvvm.ComponentModel;
                public sealed class FilteredView<T>(IReadOnlyList<T> items, System.Func<T, bool> filter)
                {
                    public IReadOnlyList<T> Shown { get; private set; } = [.. items.Where(filter)];
                    public void Refresh() => Shown = [.. items.Where(filter)];
                }
                public sealed partial class CellarModel : ObservableObject
                {
                    private readonly List<string> _rows = ["Clos des Ruelles", "Les Pierres Blanches", "Riesling Kabinett"];
                    public CellarModel() => Wines = new FilteredView<string>(_rows, Matches);
                    public FilteredView<string> Wines { get; }
                    [ObservableProperty] public partial string Search { get; set; } = "";
                    partial void OnSearchChanged(string value) => Refresh();
                    private void Refresh() => Wines.Refresh();
                    private bool Matches(string row) => row.Contains(Search, System.StringComparison.OrdinalIgnoreCase);
                }
                """)
            .Generated("""
                namespace App.Models;
                public sealed partial class CellarModel
                {
                    public partial string Search { get => field; set { if (field != value) { field = value; OnSearchChanged(value); OnPropertyChanged(nameof(Search)); } } }
                    partial void OnSearchChanged(string value);
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "CellarModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.CellarModel")!;
        var (built, fresh) = ((dynamic)Activator.CreateInstance(model)!, (dynamic)Activator.CreateInstance(model)!);
        Carry(page, (object)built, () => built.Search = "riesling", (object)fresh);

        Assert.Empty(result.Diagnostics);
        Assert.Equal("riesling", (string)fresh.Search);
        Assert.Equal(["Riesling Kabinett"], (IEnumerable<string>)fresh.Wines.Shown);
    }

    [Fact]
    [Trait("AC", "GENERATOR-722")]
    public void CatalogAHookThatOnlyRestartsPendingWorkIsNotReplayed()
    {
        var result = new GeneratorHarness()
            .Source(ToolkitStubs.Toolkit)
            .Source("""
                namespace App.Models;
                using System.Threading;
                using CommunityToolkit.Mvvm.ComponentModel;
                public sealed class Searcher
                {
                    public int Begun { get; private set; }
                    public void Begin(string query, CancellationToken token) => Begun++;
                }
                public sealed partial class StoreModel : ObservableObject
                {
                    private readonly Searcher _searcher;
                    private CancellationTokenSource? _pending;
                    public StoreModel(Searcher searcher) => _searcher = searcher;
                    [ObservableProperty] public partial string Query { get; set; } = "";
                    partial void OnQueryChanged(string value)
                    {
                        _pending?.Cancel();
                        _pending = new CancellationTokenSource();
                        _searcher.Begin(value, _pending.Token);
                    }
                }
                """)
            .Generated("""
                namespace App.Models;
                public sealed partial class StoreModel
                {
                    public partial string Query { get => field; set { if (field != value) { field = value; OnQueryChanged(value); OnPropertyChanged(nameof(Query)); } } }
                    partial void OnQueryChanged(string value);
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "StoreModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var (model, searcher) = (assembly.GetType("App.Models.StoreModel")!, assembly.GetType("App.Models.Searcher")!);
        var (builtSearcher, freshSearcher) = ((dynamic)Activator.CreateInstance(searcher)!, (dynamic)Activator.CreateInstance(searcher)!);
        var (built, fresh) = ((dynamic)Activator.CreateInstance(model, (object)builtSearcher)!, (dynamic)Activator.CreateInstance(model, (object)freshSearcher)!);
        Carry(page, (object)built, () => built.Query = "lamp", (object)fresh);

        Assert.Empty(result.Diagnostics);
        Assert.Equal((1, "lamp", 0), ((int)builtSearcher.Begun, (string)fresh.Query, (int)freshSearcher.Begun));
    }

    [Fact]
    [Trait("AC", "GENERATOR-723")]
    public void ForgeAMemberWhoseDataASavedCommandChangedIsKeptAsTheLoadersBuildIt()
    {
        var result = new GeneratorHarness()
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using System.Collections.ObjectModel;
                using System.Linq;
                public static class Store
                {
                    public static readonly List<(string Id, string Kind, string Label)> Rows = [("a", "short", "A"), ("b", "short", "B"), ("c", "dropdown", "C")];
                    public static int Next = 10;
                }
                public sealed class Field(string id, string kind)
                {
                    public string Id => id;
                    public string Kind => kind;
                    public bool Open { get; set; }
                    public string Label { get; set; } = "";
                }
                public sealed class FormModel
                {
                    public FormModel() => Load();
                    public ObservableCollection<Field> Fields { get; } = [];
                    public Field? Selected { get; set; }
                    public string Status { get; set; } = "";
                    public void Drop(string kind, int index)
                    {
                        Store.Rows.Insert(index, ("f" + Store.Next++, kind, kind));
                        Load();
                        Selected = Fields[index];
                        Status = "Added " + kind;
                    }
                    public void Rename(string id, string label)
                    {
                        var at = Store.Rows.FindIndex(row => row.Id == id);
                        Store.Rows[at] = Store.Rows[at] with { Label = label };
                        Load();
                    }
                    private void Load()
                    {
                        for (var index = 0; index < Store.Rows.Count; index++)
                        {
                            var (id, kind, label) = Store.Rows[index];
                            var existing = Fields.Skip(index).FirstOrDefault(field => field.Id == id);
                            if (existing is null) Fields.Insert(index, existing = new Field(id, kind));
                            else if (Fields.IndexOf(existing) != index) Fields.Move(Fields.IndexOf(existing), index);
                            existing.Label = label;
                        }
                    }
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "FormModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.FormModel")!;
        var first = (dynamic)Activator.CreateInstance(model)!;
        var posted = Based(page, (object)first, null, () => { first.Fields[2].Open = true; first.Drop("email", 1); });
        var second = (dynamic)Activator.CreateInstance(model)!;
        posted = Based(page, (object)second, posted, () => second.Drop("rating", second.Fields.Count));
        var third = (dynamic)Activator.CreateInstance(model)!;
        posted = Based(page, (object)third, posted, () => { third.Fields[0].Open = true; third.Rename("b", "Bee"); });
        var fourth = (dynamic)Activator.CreateInstance(model)!;
        Based(page, (object)fourth, posted, () => { });

        Assert.Empty(result.Diagnostics);
        Assert.Equal(["a", "f10", "b", "c", "f11"], ((IEnumerable<dynamic>)third.Fields).Select(static field => (string)field.Id));
        Assert.Equal(("f11", "Added rating"), ((string)third.Selected.Id, (string)third.Status));
        Assert.Equal((true, "Bee", "f11"), ((bool)fourth.Fields[0].Open, (string)fourth.Fields[2].Label, (string)fourth.Selected.Id));
    }

    [Fact]
    [Trait("AC", "GENERATOR-724")]
    public void StrataAListAHookBuildsWithDrawingsIsBuiltAgainNotRestored()
    {
        var result = new GeneratorHarness()
            .Source(ToolkitStubs.Avalonia)
            .Source(ToolkitStubs.Toolkit)
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using System.Collections.ObjectModel;
                using CommunityToolkit.Mvvm.ComponentModel;
                public sealed record Interval(int Metres);
                public sealed record ContourLevel(int Elevation, Avalonia.Media.SolidColorBrush Ink);
                public sealed partial class StrataModel : ObservableObject
                {
                    public StrataModel() => SelectedInterval = Intervals[1];
                    public IReadOnlyList<Interval> Intervals { get; } = [new(50), new(100), new(200)];
                    public ObservableCollection<ContourLevel> Contours { get; } = [];
                    [ObservableProperty] public partial Interval? SelectedInterval { get; set; }
                    partial void OnSelectedIntervalChanged(Interval? value)
                    {
                        Contours.Clear();
                        for (var level = 200; level <= 600; level += value?.Metres ?? 100) Contours.Add(new ContourLevel(level, new(default)));
                    }
                }
                """)
            .Generated("""
                namespace App.Models;
                public sealed partial class StrataModel
                {
                    public partial Interval? SelectedInterval { get => field; set { if (field != value) { field = value; OnSelectedIntervalChanged(value); OnPropertyChanged(nameof(SelectedInterval)); } } }
                    partial void OnSelectedIntervalChanged(Interval? value);
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "StrataModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.StrataModel")!;
        var (built, fresh) = ((dynamic)Activator.CreateInstance(model)!, (dynamic)Activator.CreateInstance(model)!);
        Carry(page, (object)built, () => built.SelectedInterval = At(built.Intervals, 0), (object)fresh);
        var contours = ((IEnumerable<dynamic>)fresh.Contours).ToList();

        Assert.Empty(result.Diagnostics);
        Assert.Same(At(fresh.Intervals, 0), fresh.SelectedInterval);
        Assert.Equal([200, 250, 300, 350, 400, 450, 500, 550, 600], contours.Select(static level => (int)level.Elevation));
        Assert.All(contours, static level => Assert.NotNull(level.Ink));
    }

    private static dynamic At(object list, int index) => ((IEnumerable<object>)list).ElementAt(index);
}
