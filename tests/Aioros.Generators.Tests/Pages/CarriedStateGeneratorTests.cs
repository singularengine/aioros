using System.Globalization;
using System.Runtime.Loader;
using Aioros.Pages;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Tests.Pages;

public sealed class CarriedStateGeneratorTests
{
    private const string Toolkit = """
        namespace CommunityToolkit.Mvvm.ComponentModel
        {
            [System.AttributeUsage(System.AttributeTargets.Field | System.AttributeTargets.Property)]
            public sealed class ObservablePropertyAttribute : System.Attribute { }
        }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-460")]
    public void APagesViewModelStateIsCarriedWithoutWebKeep()
    {
        var result = new GeneratorHarness()
            .Source(Toolkit)
            .Source("""
                namespace App.Models;
                using CommunityToolkit.Mvvm.ComponentModel;
                public sealed class Clock { }
                public sealed class ShellModel { public bool IsMenuOpen { get; set; } }
                public sealed partial class StudyModel
                {
                    private readonly Clock _clock = new();
                    private int _seen = 2;
                    private int _built;
                    private string _hint = "";
                    public StudyModel() { _built = 3; Refresh = () => _hint = "shown"; Data = 4; }
                    public System.Action Refresh { get; }
                    public int Data { get; }
                    public string Code { get; init; } = "";
                    public int Page { get; set; } = 1;
                    public string Verdict { get; private set; } = "";
                    [ObservableProperty] public partial System.Collections.Generic.List<int> Grades { get; set; }
                    [ObservableProperty] private bool _isFlipped;
                    public int Streak { get; private set; }
                    public System.Collections.Generic.List<string> Log { get; } = [];
                    public string Title => "Card " + Page + _seen + _built + _clock;
                    public string Hint => _hint;
                    public void Check() { Say("Right"); Streak++; Log.Add("checked"); IsFlipped = true; }
                    private void Say(string text) => Verdict = text;
                }
                """, "Models/StudyModel.cs")
            .Generated("""
                namespace App.Models;
                public sealed partial class StudyModel
                {
                    public partial System.Collections.Generic.List<int> Grades { get => field ??= []; set => field = value; }
                    public bool IsFlipped { get => _isFlipped; set => _isFlipped = value; }
                }
                """)
            .Xaml("Pages/Layout.axaml", "<a:Outlet />", "ShellModel")
            .Xaml("Pages/study/Page.axaml", "<TextBlock Text=\"{Binding Title}\" />", "StudyModel")
            .Run();
        var page = result.Pages(out var assembly).Single(page => page.Route == "/study");
        var model = assembly.GetType("App.Models.StudyModel")!;
        var source = Activator.CreateInstance(model)!;
        model.GetProperty("Page")!.SetValue(source, 3);
        model.GetProperty("Grades")!.SetValue(source, new List<int> { 4, 2 });
        model.GetMethod("Check")!.Invoke(source, null);
        ((Action)model.GetProperty("Refresh")!.GetValue(source)!)();
        var target = Activator.CreateInstance(model)!;

        Assert.Empty(result.Diagnostics);
        Assert.Empty(result.WarningsAsErrors());
        Assert.Equal(["0:IsMenuOpen", "1:Page", "1:Verdict", "1:Grades", "1:Streak", "1:Log", "1:Hint", "1:IsFlipped"], page.Kept.Select(static member => member.Slot.ToString(CultureInfo.InvariantCulture) + ":" + member.Path));
        Assert.All(page.Kept.Where(static member => member.Slot == 1), member => Assert.True(member.Write(target, member.Read(source)), member.Path));
        Assert.Equal((3, "Right", 1, true, "shown"), ((int)model.GetProperty("Page")!.GetValue(target)!, (string)model.GetProperty("Verdict")!.GetValue(target)!, (int)model.GetProperty("Streak")!.GetValue(target)!, (bool)model.GetProperty("IsFlipped")!.GetValue(target)!, (string)model.GetProperty("Hint")!.GetValue(target)!));
        Assert.Equal([4, 2], (List<int>)model.GetProperty("Grades")!.GetValue(target)!);
        Assert.Equal(["checked"], (List<string>)model.GetProperty("Log")!.GetValue(target)!);
    }

    [Fact]
    [Trait("AC", "GENERATOR-461")]
    public void CarriedStateIsWrittenThroughItsStorageWithoutItsSetterOrChangeHooks()
    {
        var result = new GeneratorHarness()
            .Source(Toolkit)
            .Source("""
                namespace App.Models;
                using CommunityToolkit.Mvvm.ComponentModel;
                public sealed partial class DeckModel
                {
                    private string _name = "";
                    private int _odd;
                    public int Hooks { get; private set; }
                    public int Sets { get; private set; }
                    [ObservableProperty] public partial int DeckIndex { get; set; }
                    [ObservableProperty] public partial int CardIndex { get; set; }
                    [ObservableProperty] private int _level;
                    public string Name { get => _name; set { _name = value; Sets++; } }
                    public int Odd { get => _odd + Sets * 0; set { _odd = value; Sets++; } }
                    partial void OnDeckIndexChanged(int value) { Hooks++; CardIndex = 0; }
                    partial void OnLevelChanged(int value) => Hooks++;
                    public void Reset() { Hooks = 0; Sets = 0; }
                }
                """)
            .Generated("""
                namespace App.Models;
                public sealed partial class DeckModel
                {
                    public partial int DeckIndex { get => field; set { if (field != value) { field = value; OnDeckIndexChanged(value); } } }
                    public partial int CardIndex { get => field; set { if (field != value) { field = value; } } }
                    public int Level { get => _level; set { if (_level != value) { _level = value; OnLevelChanged(value); } } }
                    partial void OnDeckIndexChanged(int value);
                    partial void OnLevelChanged(int value);
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "DeckModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.DeckModel")!;
        var source = Activator.CreateInstance(model)!;
        model.GetProperty("DeckIndex")!.SetValue(source, 2);
        model.GetProperty("CardIndex")!.SetValue(source, 4);
        model.GetProperty("Level")!.SetValue(source, 7);
        model.GetProperty("Name")!.SetValue(source, "Feelings");
        model.GetProperty("Odd")!.SetValue(source, 9);
        var target = Activator.CreateInstance(model)!;
        var kept = page.Kept.ToDictionary(static member => member.Path);

        foreach (var name in new[] { "DeckIndex", "CardIndex", "Level", "Name", "Odd" })
        {
            Assert.True(kept[name].Write(target, kept[name].Read(source)), name);
        }

        Assert.Equal((2, 4, 7, "Feelings", 9), ((int)model.GetProperty("DeckIndex")!.GetValue(target)!, (int)model.GetProperty("CardIndex")!.GetValue(target)!, (int)model.GetProperty("Level")!.GetValue(target)!, (string)model.GetProperty("Name")!.GetValue(target)!, (int)model.GetProperty("Odd")!.GetValue(target)!));
        Assert.Equal((0, 1), ((int)model.GetProperty("Hooks")!.GetValue(target)!, (int)model.GetProperty("Sets")!.GetValue(target)!));
    }

    [Fact]
    [Trait("AC", "GENERATOR-462")]
    public void RecordsClassesCollectionsAndDictionariesOfCarriedValuesAreCarried()
    {
        var result = new GeneratorHarness()
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using System.Collections.Immutable;
                using System.Collections.ObjectModel;
                public enum Mode { Board, List }
                [System.Flags] public enum Marks { None = 0, Bold = 1, Italic = 2 }
                public sealed record Price(decimal Amount, string Currency);
                public sealed record Line(int Id, string Name, Price Price, List<string> Tags, int? Gift);
                public readonly record struct Spot(int X, int Y);
                public sealed class Filter { public string Search { get; set; } = ""; public Mode Mode { get; set; } public List<int> Pages { get; set; } = []; }
                public struct Size { public int Width { get; set; } public int Height; }
                public sealed class ShopModel
                {
                    public string Text { get; set; } = "a, \"b\"";
                    public sbyte Tiny { get; set; } = -1;
                    public ulong Big { get; set; } = ulong.MaxValue;
                    public float Ratio { get; set; } = 1.5f;
                    public double Share { get; set; } = 0.1;
                    public char Letter { get; set; } = 'x';
                    public decimal Money { get; set; } = 12.34m;
                    public bool Flag { get; set; } = true;
                    public Mode Mode { get; set; } = Mode.List;
                    public Marks Marks { get; set; } = Marks.Bold | Marks.Italic;
                    public System.DateOnly Day { get; set; } = new(2026, 12, 13);
                    public System.DateTime At { get; set; } = new(2026, 12, 13, 10, 30, 15, System.DateTimeKind.Utc);
                    public System.DateTimeOffset Stamp { get; set; } = new(2026, 12, 13, 10, 30, 15, System.TimeSpan.FromHours(-5));
                    public System.TimeOnly Time { get; set; } = new(10, 30, 15);
                    public System.TimeSpan Span { get; set; } = System.TimeSpan.FromMinutes(90);
                    public System.Guid Id { get; set; } = System.Guid.Parse("8b0c3f5e-0000-4000-8000-000000000001");
                    public int? Chosen { get; set; } = 3;
                    public Mode? Maybe { get; set; }
                    public Line Picked { get; set; } = new(1, "Lamp", new(12.5m, "EUR"), ["warm", "x\"y"], null);
                    public Line? None { get; set; }
                    public Spot Spot { get; set; } = new(2, 3);
                    public Spot? Pin { get; set; } = new(4, 5);
                    public Filter Filter { get; set; } = new() { Search = "kettle", Mode = Mode.List, Pages = [1, 2] };
                    public Size Size { get; set; } = new() { Width = 3, Height = 4 };
                    public int[] Numbers { get; set; } = [1, 2];
                    public List<Line> Lines { get; set; } = [new(2, "Mug", new(8m, "EUR"), [], 4)];
                    public HashSet<System.Guid> Pinned { get; set; } = [System.Guid.Parse("8b0c3f5e-0000-4000-8000-000000000002")];
                    public ObservableCollection<Mode> Modes { get; set; } = [Mode.Board];
                    public ImmutableArray<Spot> Spots { get; set; } = [new(1, 1)];
                    public ImmutableList<Price> Prices { get; set; } = [new(1m, "USD")];
                    public IReadOnlyList<string> Names { get; set; } = ["ann"];
                    public Dictionary<string, int> Counts { get; set; } = new() { ["a"] = 1, ["b"] = 2 };
                    public ImmutableDictionary<Mode, Line> Best { get; set; } = ImmutableDictionary<Mode, Line>.Empty;
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "ShopModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.ShopModel")!;
        var source = Activator.CreateInstance(model)!;
        var kept = page.Kept.ToDictionary(static member => member.Path);
        Assert.Empty(result.Diagnostics);
        Assert.Empty(result.WarningsAsErrors());
        Assert.Equal(model.GetProperties().Select(static property => property.Name), page.Kept.Select(static member => member.Path));
        foreach (var member in page.Kept)
        {
            var target = Activator.CreateInstance(model)!;
            var nulled = Activator.CreateInstance(model)!;
            var text = member.Read(source);

            Assert.True(member.Write(nulled, member.Read(Blank(model))), member.Path);
            Assert.True(member.Write(target, text), member.Path);
            Assert.Equal(text, member.Read(target));
        }

        var fresh = Activator.CreateInstance(model)!;
        Assert.Equal("[\"Bold, Italic\"]", KeptValues.Join([kept["Marks"].Read(fresh)]));
        Assert.True(kept["None"].Write(fresh, null));
        Assert.Null(kept["None"].Read(fresh));
        Assert.True(kept["Lines"].Write(fresh, "[]"));
        Assert.Equal("[]", kept["Lines"].Read(fresh));
        Assert.False(kept["Tiny"].Write(fresh, "five"));
        Assert.False(kept["Mode"].Write(fresh, "Grid"));
        Assert.False(kept["Mode"].Write(fresh, "1"));
        Assert.False(kept["Marks"].Write(fresh, "3"));
        Assert.False(kept["Picked"].Write(fresh, "[\"1\",\"Lamp\"]"));
        Assert.False(kept["Counts"].Write(fresh, "[\"a\",\"1\",\"a\",\"2\"]"));
        Assert.False(kept["Numbers"].Write(fresh, KeptValues.Join(Enumerable.Range(0, KeptValues.MaxItems + 1).Select(static item => (string?)item.ToString(CultureInfo.InvariantCulture)))));
        Assert.True(kept["Numbers"].Write(fresh, KeptValues.Join(Enumerable.Range(0, KeptValues.MaxItems).Select(static item => (string?)item.ToString(CultureInfo.InvariantCulture)))));
    }

    [Fact]
    [Trait("AC", "GENERATOR-463")]
    public void TheViewModelsAPagesModelCreatesForItselfAreCarriedByPath()
    {
        const string Models = """
            namespace App.Models;
            public sealed class Clock { public int Ticks { get; set; } }
            public sealed class Board
            {
                public Board() { Clock = new Clock(); }
                public int Score { get; set; }
                public string Note { get; private set; } = "";
                public Clock Clock { get; }
                public void Write(string note) => Note = note;
            }
            public sealed class Shared { public int Count { get; set; } }
            public sealed class GameModel
            {
                public GameModel() : this(new Shared()) { }
                public GameModel(Shared shared) { Shared = shared; }
                public Board Board { get; } = new();
                public Shared Shared { get; }
            }
            """;
        var result = new GeneratorHarness().Source(Models).Xaml("Pages/Page.axaml", "<TextBlock />", "GameModel").Run();
        var kept = new GeneratorHarness().Source(Models).Xaml("Pages/Page.axaml", "<TextBlock />", "GameModel", " a:Web.Keep=\"Shared.Count\"").Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.GameModel")!;
        var source = Activator.CreateInstance(model)!;
        var board = model.GetProperty("Board")!.GetValue(source)!;
        board.GetType().GetProperty("Score")!.SetValue(board, 12);
        board.GetType().GetMethod("Write")!.Invoke(board, ["check"]);
        var clock = board.GetType().GetProperty("Clock")!.GetValue(board)!;
        clock.GetType().GetProperty("Ticks")!.SetValue(clock, 5);
        var target = Activator.CreateInstance(model)!;
        var targetBoard = model.GetProperty("Board")!.GetValue(target)!;

        Assert.Empty(result.Diagnostics);
        Assert.Equal(["Board.Score", "Board.Note", "Board.Clock.Ticks"], page.Kept.Select(static member => member.Path));
        Assert.All(page.Kept, member => Assert.True(member.Write(target, member.Read(source)), member.Path));
        Assert.Same(targetBoard, model.GetProperty("Board")!.GetValue(target));
        Assert.Equal((12, "check"), ((int)targetBoard.GetType().GetProperty("Score")!.GetValue(targetBoard)!, (string)targetBoard.GetType().GetProperty("Note")!.GetValue(targetBoard)!));
        Assert.Equal(["Board.Score", "Board.Note", "Board.Clock.Ticks", "Shared.Count"], kept.Pages(out _).Single().Kept.Select(static member => member.Path));
    }

    [Fact]
    [Trait("AC", "GENERATOR-464")]
    public void AListOfViewModelsKeepsItsInstancesAndASelectionRefersToItsItem()
    {
        var result = new GeneratorHarness()
            .Source("""
                namespace App.Models;
                using System.Collections.ObjectModel;
                public sealed class Tab
                {
                    public Tab() { }
                    public Tab(string path) { Path = path; }
                    public string Path { get; set; } = "";
                    public bool Dirty { get; set; }
                }
                public sealed class Row { public int Count { get; set; } }
                public sealed record Brush(string Kind, System.IO.Stream? Art);
                public sealed class Sort(string name)
                {
                    public static Sort ByName { get; } = new("name");
                    public static Sort ByDate { get; } = new("date");
                    public static Sort[] All { get; } = [ByName, ByDate];
                    public string Name => name;
                }
                public sealed class FilesModel
                {
                    public FilesModel() { Tabs.Add(new Tab("a.md")); Tabs.Add(new Tab("b.md")); Rows.Add(new Row()); Rows.Add(new Row()); }
                    public ObservableCollection<Tab> Tabs { get; } = [];
                    public System.Collections.Generic.List<Row> Rows { get; } = [];
                    public Tab? Current { get; set; }
                    public Sort Order { get; set; } = Sort.ByName;
                    public System.Collections.Generic.IReadOnlyList<Brush> Brushes { get; } = [new("pen", null), new("fill", null)];
                    public Brush? Tool { get; set; }
                }
                """)
            .Xaml("Pages/Page.axaml", """
                <StackPanel>
                    <ListBox ItemsSource="{Binding Brushes}" SelectedItem="{Binding Tool}" a:Web.ItemKey="Kind" />
                    <ListBox ItemsSource="{Binding Tabs}" SelectedItem="{Binding Current}" a:Web.ItemKey="Path" />
                    <ItemsControl ItemsSource="{Binding Rows}" />
                    <ComboBox ItemsSource="{x:Static vm:Sort.All}" SelectedItem="{Binding Order}" />
                </StackPanel>
                """, "FilesModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.FilesModel")!;
        var source = (dynamic)Activator.CreateInstance(model)!;
        source.Tabs[0].Dirty = true;
        source.Tabs.RemoveAt(1);
        source.Tabs.Insert(0, (dynamic)Activator.CreateInstance(assembly.GetType("App.Models.Tab")!, "c.md")!);
        source.Current = source.Tabs[0];
        source.Rows[1].Count = 5;
        var sorts = (object[])assembly.GetType("App.Models.Sort")!.GetProperty("All")!.GetValue(null)!;
        model.GetProperty("Order")!.SetValue((object)source, sorts[1]);
        source.Tool = ((IEnumerable<dynamic>)source.Brushes).ElementAt(1);
        var target = (dynamic)Activator.CreateInstance(model)!;
        var first = target.Tabs[0];
        var rows = new object[] { target.Rows[0], target.Rows[1] };

        Assert.Empty(result.Diagnostics);
        Assert.Equal(["Tabs", "Rows", "Current", "Order", "Tool"], page.Kept.Select(static member => member.Path));
        Assert.All(page.Kept, member => Assert.True(member.Write((object)target, member.Read((object)source)), member.Path));
        Assert.Equal(["c.md", "a.md"], ((IEnumerable<dynamic>)target.Tabs).Select(static tab => (string)tab.Path));
        Assert.Same(first, target.Tabs[1]);
        Assert.True((bool)target.Tabs[1].Dirty);
        Assert.Same(target.Tabs[0], target.Current);
        Assert.Same(rows[1], target.Rows[1]);
        Assert.Equal(5, (int)target.Rows[1].Count);
        Assert.Same(sorts[1], model.GetProperty("Order")!.GetValue((object)target));
        Assert.Same(((IEnumerable<object>)target.Brushes).ElementAt(1), (object)target.Tool);
    }

    [Fact]
    [Trait("AC", "GENERATOR-686")]
    public void AMemberHoldingAnItemOfAListInsideAListsItemsRefersToThatItem()
    {
        var result = new GeneratorHarness()
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using System.Linq;
                public sealed class Cell(int row, int column)
                {
                    public int Row { get; } = row;
                    public int Column { get; } = column;
                    public string Raw { get; set; } = "";
                }
                public sealed class Row
                {
                    public Row(int row) { Cells = [.. Enumerable.Range(0, 4).Select(c => new Cell(row, c))]; }
                    public Cell[] Cells { get; }
                }
                public sealed class SheetModel
                {
                    public SheetModel()
                    {
                        Rows = [.. Enumerable.Range(0, 3).Select(r => new Row(r))];
                        Rows[0].Cells[0].Raw = "4200";
                        Current = Rows[0].Cells[0];
                    }
                    public IReadOnlyList<Row> Rows { get; }
                    public Cell? Current { get; set; }
                    public void Pick(int row, int column) { Current = Rows[row].Cells[column]; Current.Raw = "2650"; }
                }
                public sealed class TwoModel
                {
                    public TwoModel() { Current = Left[0].Cells[0]; }
                    public IReadOnlyList<Row> Left { get; } = [new Row(0)];
                    public IReadOnlyList<Row> Right { get; } = [new Row(0)];
                    public Cell? Current { get; set; }
                    public void Pick() => Current = Right[0].Cells[1];
                }
                """)
            .Xaml("Pages/Page.axaml", """
                <ItemsControl ItemsSource="{Binding Rows}" />
                """, "SheetModel")
            .Xaml("Pages/two/Page.axaml", """
                <StackPanel><ItemsControl ItemsSource="{Binding Left}" /><ItemsControl ItemsSource="{Binding Right}" /></StackPanel>
                """, "TwoModel")
            .Run();
        var pages = result.Pages(out var assembly);
        var page = pages.Single(page => page.Route == "/");
        var model = assembly.GetType("App.Models.SheetModel")!;
        var source = (dynamic)Activator.CreateInstance(model)!;
        source.Pick(1, 2);
        var target = (dynamic)Activator.CreateInstance(model)!;
        var current = page.Kept.Single(member => member.Path == "Current");
        var text = current.Read((object)source);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(["Rows", "Current"], page.Kept.Select(static member => member.Path));
        Assert.All(page.Kept, member => Assert.True(member.Write((object)target, member.Read((object)source)), member.Path));
        Assert.Same(Cell(target, 1, 2), (object)target.Current);
        Assert.Equal("2650", (string)target.Current.Raw);
        Assert.Equal("4200", (string)Cell(target, 0, 0).Raw);
        Assert.False(current.Write(Activator.CreateInstance(model)!, "99"));
        Assert.Contains(pages.Single(page => page.Route == "/two").Kept, member => member.Path == "Current");
        Assert.NotNull(text);
        static dynamic Cell(dynamic sheet, int row, int column) =>
            ((IEnumerable<object>)((dynamic)((IEnumerable<object>)sheet.Rows).ElementAt(row)).Cells).ElementAt(column);
    }

    [Fact]
    [Trait("AC", "GENERATOR-468")]
    public void TheViewModelsInsideWhatAModelBuildsKeepTheirStateInPlace()
    {
        var result = new GeneratorHarness()
            .Source(Toolkit)
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using CommunityToolkit.Mvvm.ComponentModel;
                public sealed partial class Lamp
                {
                    public required string Name { get; init; }
                    public string Id => Name;
                    [ObservableProperty]
                    public partial bool IsOn { get; set; }
                    [ObservableProperty]
                    public partial int Level { get; set; } = 70;
                }
                public sealed record Room(string Name, IReadOnlyList<Lamp> Lamps)
                {
                    public string Count => Lamps.Count + " lights";
                }
                public sealed class HomeModel
                {
                    public HomeModel() : this(true) { }
                    private HomeModel(bool porch)
                    {
                        Rooms =
                        [
                            new("Kitchen", [new() { Name = "Island", IsOn = true }]),
                            new("Porch", porch ? [new() { Name = "Lantern", IsOn = true }, new() { Name = "Path", IsOn = true }] : [new() { Name = "Path", IsOn = true }]),
                        ];
                    }
                    public IReadOnlyList<Room> Rooms { get; }
                    public static HomeModel Fewer() => new(false);
                    public void Dim() { Rooms[1].Lamps[1].IsOn = false; Rooms[1].Lamps[1].Level = 20; }
                }
                """)
            .Generated("""
                namespace App.Models;
                public sealed partial class Lamp
                {
                    public partial bool IsOn { get => field; set => field = value; }
                    public partial int Level { get => field; set => field = value; }
                }
                """)
            .Xaml("Pages/Page.axaml", """
                <ItemsControl ItemsSource="{Binding Rooms}" />
                """, "HomeModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.HomeModel")!;
        var source = (dynamic)Activator.CreateInstance(model)!;
        source.Dim();
        var target = (dynamic)Activator.CreateInstance(model)!;
        object rooms = target.Rooms;
        var lamp = Lamp(target, 1, 1);
        var fewer = model.GetMethod("Fewer")!.Invoke(null, null)!;
        var member = page.Kept.Single();
        var text = member.Read((object)source);

        Assert.Empty(result.Diagnostics);
        Assert.Equal("Rooms", member.Path);
        Assert.True(member.Write((object)target, text));
        Assert.Same(rooms, target.Rooms);
        Assert.Same(lamp, Lamp(target, 1, 1));
        Assert.False((bool)lamp.IsOn);
        Assert.Equal(20, (int)lamp.Level);
        Assert.True((bool)Lamp(target, 1, 0).IsOn);
        Assert.True((bool)Lamp(target, 0, 0).IsOn);
        Assert.False(member.Write(fewer, text));
        static dynamic Lamp(dynamic home, int room, int lamp) =>
            ((IEnumerable<object>)((dynamic)((IEnumerable<object>)home.Rooms).ElementAt(room)).Lamps).ElementAt(lamp);
    }

    [Fact]
    [Trait("AC", "GENERATOR-469")]
    public void AMemberWhoseChangeHooksBuildWhatMayNotTravelIsReplayedThroughItsSetter()
    {
        var result = new GeneratorHarness()
            .Source(Toolkit)
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using System.Collections.ObjectModel;
                using System.ComponentModel;
                using CommunityToolkit.Mvvm.ComponentModel;
                public sealed class Facet : INotifyPropertyChanged
                {
                    public string Id { get; } = "a";
                    public bool IsChecked { get; set; }
                    public event PropertyChangedEventHandler? PropertyChanged;
                }
                public sealed partial class Node
                {
                    public string Id { get; } = "n";
                    [ObservableProperty] public partial bool IsOpen { get; set; }
                    public System.Action? Done { get; set; }
                    partial void OnIsOpenChanged(bool value) => Done = static () => { };
                }
                public sealed partial class SearchModel
                {
                    public SearchModel()
                    {
                        var facet = new Facet();
                        facet.PropertyChanged += (_, _) => Search();
                        Facets.Add(facet);
                        Nodes.Add(new Node());
                    }
                    [ObservableProperty] public partial string Query { get; set; } = "";
                    [ObservableProperty] public partial int Band { get; set; }
                    public List<string> Results { get; private set; } = [];
                    public string Hint { get; set; } = "";
                    public int Plain { get; set; }
                    public ObservableCollection<Facet> Facets { get; } = [];
                    public List<Node> Nodes { get; } = [];
                    partial void OnQueryChanged(string value) => Search();
                    public (int From, int To) Span { get; private set; }
                    partial void OnBandChanged(int value) { Hint = "band"; Span = (value, value + 1); }
                    private void Search() => Results = [Query];
                }
                """)
            .Generated("""
                namespace App.Models;
                public sealed partial class Node
                {
                    public partial bool IsOpen { get => field; set { if (field != value) { field = value; OnIsOpenChanged(value); } } }
                    partial void OnIsOpenChanged(bool value);
                }
                public sealed partial class SearchModel
                {
                    public partial string Query { get => field; set { if (field != value) { field = value; OnQueryChanged(value); } } }
                    public partial int Band { get => field; set { if (field != value) { field = value; OnBandChanged(value); } } }
                    partial void OnQueryChanged(string value);
                    partial void OnBandChanged(int value);
                }
                """)
            .Xaml("Pages/Page.axaml", """
                <StackPanel a:Web.Forget="Hint" />
                """, "SearchModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.SearchModel")!;
        var members = page.Kept.ToDictionary(static member => member.Path);
        var replayed = (dynamic)Activator.CreateInstance(model)!;
        var written = (dynamic)Activator.CreateInstance(model)!;
        var source = (dynamic)Activator.CreateInstance(model)!;
        source.Nodes[0].IsOpen = true;
        var opened = (dynamic)Activator.CreateInstance(model)!;

        Assert.Empty(result.Diagnostics);
        Assert.Equal((true, false, true), (members["Query"].Replay is not null, members["Query"].Replays, members["Query"].Builds.Contains("Results")));
        Assert.Equal((true, true), (members["Band"].Replay is not null, members["Band"].Replays));
        Assert.Equal((true, true), (members["Facets"].Replay is not null, members["Facets"].Builds.Contains("Results")));
        Assert.Null(members["Plain"].Replay);
        Assert.True(members["Query"].Replay!((object)replayed, "lamp"));
        Assert.True(members["Query"].Write((object)written, "lamp"));
        Assert.Equal(["lamp"], (IEnumerable<string>)replayed.Results);
        Assert.Empty((IEnumerable<string>)written.Results);
        Assert.True(members["Nodes"].Write((object)opened, members["Nodes"].Read((object)source)));
        Assert.NotNull(opened.Nodes[0].Done);
    }

    [Fact]
    [Trait("AC", "GENERATOR-693")]
    public void AStackAndAQueueTravelInTheOrderTheyHoldTheirItems()
    {
        var result = new GeneratorHarness()
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                public sealed class LineModel
                {
                    public Stack<int> Done { get; } = new();
                    public Queue<string> Waiting { get; } = new();
                    public void Push(int step) => Done.Push(step);
                    public int Pop() => Done.Pop();
                    public void Enqueue(string name) => Waiting.Enqueue(name);
                    public string Dequeue() => Waiting.Dequeue();
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "LineModel")
            .Run();
        var kept = result.Pages(out var assembly).Single().Kept;
        var type = assembly.GetType("App.Models.LineModel")!;
        var source = (dynamic)Activator.CreateInstance(type)!;
        foreach (var step in new[] { 1, 2, 3 })
        {
            source.Push(step);
        }

        foreach (var name in new[] { "a", "b", "c" })
        {
            source.Enqueue(name);
        }

        var texts = kept.Select(member => member.Read((object)source)).ToList();
        var target = (dynamic)Activator.CreateInstance(type)!;
        var restored = kept.Select((member, index) => member.Write((object)target, texts[index])).ToList();

        Assert.Empty(result.Diagnostics);
        Assert.All(restored, Assert.True);
        Assert.Equal([3, 2, 1], new[] { (int)target.Pop(), (int)target.Pop(), (int)target.Pop() });
        Assert.Equal(["a", "b", "c"], new[] { (string)target.Dequeue(), (string)target.Dequeue(), (string)target.Dequeue() });
        Assert.False(kept.Single(static member => member.Path == "Done").Write(Activator.CreateInstance(type)!, "seven"));
    }

    [Fact]
    [Trait("AC", "GENERATOR-695")]
    public void ACollectionTheModelsCodeChangesThatTheWebCannotCarryIsReported()
    {
        var result = new GeneratorHarness()
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                public sealed class TagModel
                {
                    public TagModel() => History.Enqueue("start");
                    public PriorityQueue<string, int> Tags { get; } = new();
                    public System.Collections.Concurrent.ConcurrentQueue<string> History { get; } = new();
                    public void Tag(string tag) => Tags.Enqueue(tag, 1);
                }
                """, "Models/TagModel.cs")
            .Xaml("Pages/Page.axaml", "<TextBlock />", "TagModel")
            .Run();
        var warnings = Warnings(result);

        Assert.Equal([(6, "TagModel.Tags")], warnings.Select(static warning => (warning.Line, warning.Member)));
        Assert.Contains("System.Collections.Generic.PriorityQueue<string, int>", warnings[0].Message, StringComparison.Ordinal);
        Assert.Contains("a list, a set, a dictionary, a stack, a queue or a linked list", warnings[0].Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "GENERATOR-696")]
    public void ADictionaryASortedSetAndALinkedListTheModelsCodeChangesTravelAndAreRefilledInPlace()
    {
        var result = new GeneratorHarness()
            .Source("""
                namespace App.Models;
                using System;
                using System.Collections.Generic;
                public sealed class FormModel
                {
                    public Dictionary<string, string> Refused { get; } = new(StringComparer.OrdinalIgnoreCase);
                    public SortedDictionary<string, int> Scores { get; } = new();
                    public SortedSet<string> Tags { get; } = new();
                    public LinkedList<string> Trail { get; } = new();
                    public void Refuse(string field, string why) { Refused.Clear(); Refused[field] = why; }
                    public void Score(string name, int score) => Scores[name] = score;
                    public void Tag(string tag) { Tags.Add(tag); Tags.Remove("none"); }
                    public void Walk(string step) { Trail.AddLast(step); Trail.Clear(); Trail.AddLast(step); Trail.AddFirst("start"); }
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "FormModel")
            .Run();
        var kept = result.Pages(out var assembly).Single().Kept;
        var type = assembly.GetType("App.Models.FormModel")!;
        var source = (dynamic)Activator.CreateInstance(type)!;
        source.Refuse("Email", "Not an address");
        source.Score("b", 2);
        source.Score("a", 1);
        source.Tag("wren");
        source.Tag("robin");
        source.Walk("garden");
        var texts = kept.Select(member => member.Read((object)source)).ToList();
        var target = (dynamic)Activator.CreateInstance(type)!;
        var built = new object[] { target.Refused, target.Scores, target.Tags, target.Trail };
        var restored = kept.Select((member, index) => member.Write((object)target, texts[index])).ToList();

        Assert.Empty(result.Diagnostics);
        Assert.Equal(["Refused", "Scores", "Tags", "Trail"], kept.Select(static member => member.Path).Order());
        Assert.All(restored, Assert.True);
        Assert.Equal(built, new object[] { target.Refused, target.Scores, target.Tags, target.Trail });
        Assert.Equal("Not an address", (string)target.Refused["EMAIL"]);
        Assert.Equal(["a", "b"], ((IEnumerable<KeyValuePair<string, int>>)target.Scores).Select(static pair => pair.Key));
        Assert.Equal(["robin", "wren"], (IEnumerable<string>)target.Tags);
        Assert.Equal(["start", "garden"], (IEnumerable<string>)target.Trail);
        Assert.All(kept, member => Assert.False(member.Write(Activator.CreateInstance(type)!, "seven")));
    }

    [Fact]
    [Trait("AC", "GENERATOR-465")]
    public void StateTheWebCannotCarryIsReportedAtItsDeclaration()
    {
        const string Models = """
            namespace App.Models;
            using System.Collections.Generic;
            public sealed class Fixed(string name) { public string Name => name; }
            public sealed record Job(string Name, System.Action Run);
            public interface IShape { }
            public sealed class Circle(int radius) : IShape { public int Radius => radius; }
            public sealed class SketchModel
            {
                private Fixed _last = new("a");
                private System.Threading.CancellationTokenSource _cts = new();
                public Fixed Chosen { get; set; } = new("x");
                public List<Job> Jobs { get; set; } = [];
                public IShape Shape { get; set; } = new Circle(1);
                public (int X, int Y) Spot { get; set; }
                public System.Action Done { get; set; } = static () => { };
                public System.Windows.Input.ICommand? Go { get; set; }
                public IReadOnlyList<Job> Feed { get; set; } = [];
                public string Label => _last.Name;
                public List<Job> Board { get; } = [];
                public void Pick() { _last = new Fixed("b"); _cts.Cancel(); _cts = new(); Chosen = new("y"); Jobs = [new("j", static () => { })]; Shape = new Circle(2); Spot = (1, 2); Done = static () => { }; Fill([]); }
                public void Receive(Job[] jobs) { Feed = jobs; Fill(jobs); }
                private void Fill(Job[] jobs) { Board.Clear(); Board.AddRange(jobs); }
            }
            """;
        var result = new GeneratorHarness().Source(Models, "Models/SketchModel.cs").Xaml("Pages/Page.axaml", "<TextBlock />", "SketchModel").Run();
        var forgotten = new GeneratorHarness().Source(Models, "Models/SketchModel.cs").Xaml("Pages/Page.axaml", "<TextBlock />", "SketchModel", " a:Web.Forget=\"Spot\"").Run();
        var compiled = new GeneratorHarness()
            .Library("Models", "namespace App.Models { public sealed class LoanModel { public (int Months, decimal Rate) Term { get; set; } public System.Collections.Generic.List<(int, int)> Terms { get; } = []; } }", Libraries.Framework)
            .Xaml("Pages/Page.axaml", "<ComboBox ItemsSource=\"{Binding Terms}\" SelectedItem=\"{Binding Term}\" />", "LoanModel")
            .Run();
        var warnings = Warnings(result);

        Assert.Equal([(11, "SketchModel.Chosen"), (12, "SketchModel.Jobs"), (13, "SketchModel.Shape"), (14, "SketchModel.Spot"), (9, "SketchModel._last")], warnings.Select(static warning => (warning.Line, warning.Member)));
        Assert.All(warnings, static warning => Assert.Equal("/app/Models/SketchModel.cs", warning.Path));
        Assert.All(warnings, static warning => Assert.Contains("a:Web.Forget=\"", warning.Message, StringComparison.Ordinal));
        Assert.Contains("no public parameterless constructor", warnings[0].Message, StringComparison.Ordinal);
        Assert.Contains("its field 'Run' cannot be carried: it is a delegate", warnings[1].Message, StringComparison.Ordinal);
        Assert.Contains("interface", warnings[2].Message, StringComparison.Ordinal);
        Assert.Contains("tuple", warnings[3].Message, StringComparison.Ordinal);
        Assert.Equal(["SketchModel.Chosen", "SketchModel.Jobs", "SketchModel.Shape", "SketchModel._last"], Warnings(forgotten).Select(static warning => warning.Member));
        var term = Assert.Single(Warnings(compiled));
        Assert.Equal(("LoanModel.Term", "/app/Pages/Page.axaml", 2), (term.Member, term.Path, term.Line));
    }

    [Fact]
    [Trait("AC", "GENERATOR-466")]
    public void WebForgetLeavesAMemberOut()
    {
        var result = new GeneratorHarness()
            .Source("""
                namespace App.Models;
                public sealed class Board { public int Score { get; set; } public string Note { get; set; } = ""; public int Level { get; set; } }
                public sealed class GameModel { public string Token { get; set; } = ""; public int Turn { get; set; } public Board Board { get; } = new(); }
                """)
            .Xaml("Pages/Page.axaml", "<StackPanel DataContext=\"{Binding Board}\" x:DataType=\"vm:Board\" a:Web.Forget=\"Score\" />", "GameModel", " a:Web.Forget=\"Token, Board.Note\"")
            .Run();

        Assert.Empty(result.Diagnostics);
        Assert.Equal(["Turn", "Board.Level"], result.Pages(out _).Single().Kept.Select(static member => member.Path));
    }

    [Fact]
    [Trait("AC", "GENERATOR-467")]
    public void AViewModelInAReferencedProjectIsCarriedFromItsSources()
    {
        const string Model = """
            using CommunityToolkit.Mvvm.ComponentModel;
            namespace App.Models
            {
                public sealed partial class LedgerModel : ObservableObject
                {
                    [ObservableProperty] private string _caption = "";
                    private int _entries;
                    private int _total;
                    public int Sets { get; private set; }
                    public int Entries => _entries;
                    public int Total { get => _total; set { _total = value; Sets++; } }
                    public void Add() => _entries++;
                }
            }
            """;
        const string Generated = """
            namespace App.Models
            {
                public sealed partial class LedgerModel
                {
                    public string Caption { get => _caption; set { _caption = value; Sets++; } }
                }
            }
            """;
        var result = ToolkitStubs.Project([Model, Generated])
            .ReferencedSource("LedgerModel.cs", Model)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "LedgerModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = AssemblyLoadContext.GetLoadContext(assembly)!.Assemblies.Select(static loaded => loaded.GetType("App.Models.LedgerModel")).OfType<Type>().Single();
        var source = (dynamic)Activator.CreateInstance(model)!;
        source.Caption = "June";
        source.Total = 40;
        source.Add();
        var target = (dynamic)Activator.CreateInstance(model)!;
        var kept = page.Kept.ToDictionary(static member => member.Path);

        Assert.Equal(["Sets", "Entries", "Total", "Caption"], kept.Keys);
        Assert.All(page.Kept, member => Assert.True(member.Write((object)target, member.Read((object)source)), member.Path));
        Assert.Equal(("June", 40, 1, 2), ((string)target.Caption, (int)target.Total, (int)target.Entries, (int)target.Sets));
    }

    private static object Blank(Type model)
    {
        var blank = Activator.CreateInstance(model)!;
        foreach (var property in model.GetProperties().Where(static property => !property.PropertyType.IsValueType || Nullable.GetUnderlyingType(property.PropertyType) is not null))
        {
            property.SetValue(blank, null);
        }

        return blank;
    }

    private static List<(string Member, string Path, int Line, string Message)> Warnings(GeneratorResult result) =>
        [.. result.Diagnostics.Where(static diagnostic => diagnostic.Id == "AIOROS044")
            .Select(static diagnostic => (Member(diagnostic), diagnostic.Location.GetLineSpan().Path, diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1, diagnostic.GetMessage(CultureInfo.InvariantCulture)))];

    private static string Member(Diagnostic diagnostic)
    {
        var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
        return message[1..message.IndexOf('\'', 1)];
    }
}
