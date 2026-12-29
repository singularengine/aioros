using System.Collections;
using System.Globalization;
using System.Runtime.Loader;
using static Aioros.Generators.Tests.Pages.Snapshots;

namespace Aioros.Generators.Tests.Pages;

public sealed class SnapshotGraphGeneratorTests
{
    private const string Relay = """
        namespace App.Models;
        public sealed class Relay : System.Windows.Input.ICommand
        {
            public event System.EventHandler? CanExecuteChanged { add { } remove { } }
            public bool CanExecute(object? parameter) => true;
            public void Execute(object? parameter) { }
        }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-700")]
    public void SharedObjectsAndCyclesStayOneObject()
    {
        var result = new GeneratorHarness()
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using System.Collections.ObjectModel;
                public sealed class Cell { public string Raw { get; set; } = ""; }
                public sealed class Row { public Cell[] Cells { get; } = [new(), new(), new()]; }
                public sealed class Item(string id) { public string Id => id; public int Quantity { get; set; } }
                public sealed class Player(string name) { public string Name => name; public bool IsCaptain { get; set; } }
                public sealed class Node { public Node? Parent { get; set; } public List<Node> Children { get; } = []; public string Name { get; set; } = ""; }
                public sealed class SharedModel
                {
                    public SharedModel()
                    {
                        Rows = [new(), new()];
                        Current = Rows[0].Cells[0];
                        All = [new("kale"), new("leek"), new("pear")];
                        Fruit = [All[2]];
                        Squad = [new("Noor"), new("Omar"), new("Maya")];
                        Lineup = [.. Squad];
                    }
                    public IReadOnlyList<Row> Rows { get; }
                    public Cell? Current { get; set; }
                    public IReadOnlyList<Item> All { get; }
                    public IReadOnlyList<Item> Fruit { get; }
                    public ObservableCollection<Item> Basket { get; } = [];
                    public IReadOnlyList<Player> Squad { get; }
                    public ObservableCollection<Player> Lineup { get; }
                    public Stack<(Item Item, int Before)> Undo { get; } = new();
                    public Node Root { get; } = new() { Name = "root" };
                    public void Run()
                    {
                        Current = Rows[1].Cells[2];
                        Current.Raw = "=1";
                        Basket.Add(All[1]);
                        Basket.Add(Fruit[0]);
                        Undo.Push((All[1], All[1].Quantity));
                        All[1].Quantity = 2;
                        Lineup.Move(0, 2);
                        Squad[1].IsCaptain = true;
                        Root.Children.Add(new Node { Name = "leaf", Parent = Root });
                    }
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "SharedModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.SharedModel")!;
        var (built, fresh) = ((dynamic)Activator.CreateInstance(model)!, (dynamic)Activator.CreateInstance(model)!);
        Carry(page, (object)built, () => built.Run(), (object)fresh);
        var current = page.Snapshot!.Types[page.Snapshot.Roots[0]!(fresh)].Fields.IndexOf("Current");

        Assert.Empty(result.Diagnostics);
        Assert.Same(At(At(fresh.Rows, 1).Cells, 2), fresh.Current);
        Assert.Equal(("=1", ""), ((string)fresh.Current.Raw, (string)At(At(fresh.Rows, 0).Cells, 0).Raw));
        Assert.Equal(new object[] { At(fresh.All, 1), At(fresh.All, 2) }, (IEnumerable<object>)fresh.Basket);
        Assert.Equal(2, (int)At(fresh.All, 1).Quantity);
        Assert.Equal(new object[] { At(fresh.Squad, 1), At(fresh.Squad, 2), At(fresh.Squad, 0) }, (IEnumerable<object>)fresh.Lineup);
        Assert.Equal([false, true, false], ((IEnumerable<dynamic>)fresh.Squad).Select(static player => (bool)player.IsCaptain));
        Assert.Same(At(fresh.All, 1), fresh.Undo.Peek().Item1);
        Assert.Same(fresh.Root, At(fresh.Root.Children, 0).Parent);
        Assert.NotNull(Restored(page, "[[\"0\",\"\",{\"" + current + "\":{\"r\":\"0.99\"}}]]", Activator.CreateInstance(model)));
    }

    [Fact]
    [Trait("AC", "GENERATOR-701")]
    public void AnObjectAPostCreatedIsCreatedAgainAndOneBuiltInItsPlaceIsFilled()
    {
        var result = new GeneratorHarness()
            .Source(Relay)
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using System.Linq;
                using System.Windows.Input;
                public sealed class Plain { public int N { get; set; } }
                public sealed class Hidden { private Hidden() { } public static Hidden Make(int n) => new() { N = n }; public int N { get; private set; } }
                public sealed class Tagged
                {
                    public static int Constructed;
                    private readonly int _rank;
                    public Tagged(string tag) { Tag = tag; _rank = tag.Length; Constructed++; }
                    public string Tag { get; }
                    public int Rank => _rank;
                }
                public sealed class Ticket { public required int Number { get; init; } public required string Note { get; init; } }
                public sealed class AddModel
                {
                    public List<Plain> Plains { get; } = [];
                    public List<Hidden> Hiddens { get; } = [];
                    public List<Tagged> Tags { get; } = [];
                    public List<Ticket> Tickets { get; } = [];
                    public void Run() { Plains.Add(new() { N = 1 }); Hiddens.Add(Hidden.Make(2)); Tags.Add(new("three")); Tickets.Add(new() { Number = 4, Note = "four" }); }
                }
                public sealed record Choice(int Id, bool On, ICommand Pick);
                public sealed class ChoiceModel
                {
                    public ChoiceModel() { Pick = new Relay(); Choices = [new(1, false, Pick), new(2, false, Pick)]; }
                    public ICommand Pick { get; }
                    public IReadOnlyList<Choice> Choices { get; private set; }
                    public void Flip() => Choices = [.. Choices.Select(static choice => choice with { On = true })];
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "AddModel")
            .Xaml("Pages/choices/Page.axaml", "<TextBlock />", "ChoiceModel")
            .Run();
        var pages = result.Pages(out var assembly);
        var (add, choices) = (assembly.GetType("App.Models.AddModel")!, assembly.GetType("App.Models.ChoiceModel")!);
        var (built, fresh) = ((dynamic)Activator.CreateInstance(add)!, (dynamic)Activator.CreateInstance(add)!);
        var (flipped, chosen) = ((dynamic)Activator.CreateInstance(choices)!, (dynamic)Activator.CreateInstance(choices)!);
        var made = (IList)chosen.Choices;
        Carry(pages.Single(static page => page.Route == "/"), (object)built, () => built.Run(), (object)fresh);
        var constructed = (int)assembly.GetType("App.Models.Tagged")!.GetField("Constructed")!.GetValue(null)!;
        Carry(pages.Single(static page => page.Route == "/choices"), (object)flipped, () => flipped.Flip(), (object)chosen);

        Assert.Empty(result.Diagnostics);
        Assert.Equal((1, 2, "three", 5, 4, "four"), ((int)fresh.Plains[0].N, (int)fresh.Hiddens[0].N, (string)fresh.Tags[0].Tag, (int)fresh.Tags[0].Rank, (int)fresh.Tickets[0].Number, (string)fresh.Tickets[0].Note));
        Assert.Equal(1, constructed);
        Assert.Equal([true, true], ((IEnumerable<dynamic>)chosen.Choices).Select(static choice => (bool)choice.On));
        Assert.NotSame(made[0], chosen.Choices[0]);
        Assert.False((bool)((dynamic)made[0]!).On);
        Assert.Same(chosen.Pick, chosen.Choices[1].Pick);
    }

    [Fact]
    [Trait("AC", "GENERATOR-702")]
    public void AValueOfAnAbstractTypeOrAnInterfaceTravelsAsItsConcreteType()
    {
        var result = new GeneratorHarness()
            .Library("Tiles", "namespace Tiles { public abstract class Tile { } public sealed class Stone : Tile { public int Weight { get; set; } } }")
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                public abstract class Field { public string Label { get; set; } = ""; }
                public sealed class TextField : Field { public string Value { get; set; } = ""; }
                public sealed class Rating : Field { public int Scale { get; set; } = 5; }
                public interface IShape { }
                public sealed class Circle : IShape { public double Radius { get; set; } }
                public sealed class Square : IShape { public double Side { get; set; } }
                public sealed class FormModel
                {
                    public List<Field> Fields { get; } = [new TextField(), new Rating()];
                    public IShape Shape { get; set; } = new Circle();
                    public Tiles.Tile? Tile { get; set; }
                    public object? Parent { get; set; }
                    public object Count { get; set; } = 1;
                    public void Run() { ((Rating)Fields[1]).Scale = 10; Shape = new Square { Side = 3 }; Tile = new Tiles.Stone { Weight = 4 }; Parent = Fields[0]; Count = 2; }
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "FormModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.FormModel")!;
        var (built, fresh) = ((dynamic)Activator.CreateInstance(model)!, (dynamic)Activator.CreateInstance(model)!);
        var rating = fresh.Fields[1];
        Carry(page, (object)built, () => built.Run(), (object)fresh);

        Assert.Empty(result.Diagnostics);
        Assert.Same(rating, fresh.Fields[1]);
        Assert.Equal(10, (int)fresh.Fields[1].Scale);
        Assert.Equal(("App.Models.Square", 3.0), (((object)fresh.Shape).GetType().FullName, (double)fresh.Shape.Side));
        Assert.Null(fresh.Tile);
        Assert.Same(fresh.Fields[0], fresh.Parent);
        Assert.Equal(1, (int)fresh.Count);
        Assert.NotNull(Restored(page, "[[\"0.9\",9999,[]]]", Activator.CreateInstance(model)));
    }

    [Fact]
    [Trait("AC", "GENERATOR-703")]
    public void WhatAModelIsGivenIsKeptAsTheModelBuiltAnewHoldsItUnlessAPageKeepsIt()
    {
        const string Models = """
            namespace App.Models;
            using System.Collections.Generic;
            public sealed class Clock { public int Ticks { get; set; } }
            public sealed class Beat { public int Count { get; set; } }
            public sealed class Store { public static Store Shared { get; } = new(); public int Count { get; set; } }
            public sealed record Issue(string Id) { public int Views { get; set; } }
            public sealed class Helper(Beat beat) { public void Tick() => beat.Count++; }
            public sealed class GivenModel
            {
                private readonly Clock _clock;
                private readonly Store _store = Store.Shared;
                private readonly List<int> _handed;
                public GivenModel(Clock clock, Beat beat, List<int> handed) { _clock = clock; _handed = handed; Helper = new(beat); }
                public Clock Clock => _clock;
                public Store Store => _store;
                public List<int> Handed => _handed;
                public Helper Helper { get; }
                public Issue? Data { get; private set; }
                public void Receive(Issue data) => Data = data;
                public void Run() { _clock.Ticks = 5; Helper.Tick(); _store.Count = 7; Data!.Views = 3; _handed.Add(9); }
            }
            """;
        var result = new GeneratorHarness()
            .Source(Models)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "GivenModel")
            .Xaml("Pages/kept/Page.axaml", "<TextBlock />", "GivenModel", " a:Web.Keep=\"Clock\"")
            .Run();
        var pages = result.Pages(out var assembly);
        dynamic Built()
        {
            var made = (dynamic)Activator.CreateInstance(assembly.GetType("App.Models.GivenModel")!, Activator.CreateInstance(assembly.GetType("App.Models.Clock")!), Activator.CreateInstance(assembly.GetType("App.Models.Beat")!), new List<int>())!;
            made.Receive((dynamic)Activator.CreateInstance(assembly.GetType("App.Models.Issue")!, "7")!);
            return made;
        }

        var (built, fresh, keptBuilt, kept) = (Built(), Built(), Built(), Built());
        var entries = Taken(pages.Single(static page => page.Route == "/"), [(object)built], () => built.Run());
        var keptEntries = Taken(pages.Single(static page => page.Route == "/kept"), [(object)keptBuilt], () => keptBuilt.Run());
        fresh.Store.Count = 1;

        Assert.Empty(result.Diagnostics);
        Assert.Null(Restored(pages.Single(static page => page.Route == "/"), entries, (object)fresh));
        Assert.Null(Restored(pages.Single(static page => page.Route == "/kept"), keptEntries, (object)kept));
        Assert.Equal((0, 1, 0), ((int)fresh.Clock.Ticks, (int)fresh.Store.Count, (int)fresh.Data.Views));
        Assert.Equal([9], (List<int>)fresh.Handed);
        Assert.Equal(5, (int)kept.Clock.Ticks);
    }

    [Fact]
    [Trait("AC", "GENERATOR-704")]
    public void WhatRunsTheModelIsNotSnapshottedAndNotReported()
    {
        var result = new GeneratorHarness()
            .Source(Relay)
            .Source(ToolkitStubs.Avalonia)
            .Source("""
                namespace App.Models;
                using System;
                using System.Threading;
                using System.Threading.Tasks;
                using System.Windows.Input;
                public sealed class RelayCommandAttribute : Attribute { }
                public sealed class BusyModel
                {
                    private CancellationTokenSource _cts = new();
                    public BusyModel() { Save = new Relay(); Changed += () => Raised++; }
                    public ICommand Save { get; private set; }
                    public Action? Done { get; set; }
                    public event Action? Changed;
                    public Task Work { get; private set; } = Task.CompletedTask;
                    public IObservable<int>? Stream { get; set; }
                    public Avalonia.Media.SolidColorBrush? Brush { get; set; }
                    public int Raised { get; private set; }
                    public CancellationTokenSource Cts => _cts;
                    [RelayCommand] private void Go() { }
                    public void Run() { Save = new Relay(); Done = () => { }; Work = Task.FromResult(1); _cts = new(); Brush = new(default); }
                    public void Fire() => Changed?.Invoke();
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "BusyModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.BusyModel")!;
        var (built, fresh) = ((dynamic)Activator.CreateInstance(model)!, (dynamic)Activator.CreateInstance(model)!);
        var (save, cts) = ((object)fresh.Save, (object)fresh.Cts);
        var entries = Carry(page, (object)built, () => built.Run(), (object)fresh);
        fresh.Fire();

        Assert.Equal(["AIOROS106"], result.Diagnostics.Select(static diagnostic => diagnostic.Id));
        Assert.True(Entries(entries) == 0, entries);
        Assert.Same(save, fresh.Save);
        Assert.Same(cts, fresh.Cts);
        Assert.Null(fresh.Done);
        Assert.Null(fresh.Brush);
        Assert.Equal(1, (int)fresh.Raised);
    }

    [Fact]
    [Trait("AC", "GENERATOR-705")]
    public void StateTheSnapshotCannotHoldIsAIOROS044AtItsDeclaration()
    {
        const string Models = """
            namespace App.Models;
            public sealed class Box<T> { public T? Value { get; set; } }
            public sealed class Outer { private sealed class Secret { } private Secret? _secret; public void Hide() => _secret = new(); }
            public sealed class LostModel
            {
                public Box<int> Boxed { get; set; } = new();
                public int[,] Grid { get; set; } = new int[2, 2];
                public System.Collections.Generic.List<Box<int>> Boxes { get; set; } = [];
                public int[,] Other { get; set; } = new int[1, 1];
                public Outer Outer { get; } = new();
                public void Run() { Boxed = new(); Grid = new int[3, 3]; Boxes = []; Other = new int[2, 2]; Outer.Hide(); }
            }
            public sealed class BuiltModel
            {
                public BuiltModel() { Boxed = new(); Boxes = []; }
                public Box<int> Boxed { get; }
                public System.Collections.Generic.List<Box<int>> Boxes { get; }
            }
            """;
        var result = new GeneratorHarness()
            .Library("Compiled", "namespace Compiled { public sealed class CompiledModel { public System.Collections.Generic.Dictionary<int, object> Cache { get; set; } = new(); } }")
            .Source(Models, "Models/Models.cs")
            .Xaml("Pages/Page.axaml", "<TextBlock />", "LostModel", " a:Web.Forget=\"Other\"")
            .Xaml("Pages/forgets/Page.axaml", "<TextBlock />", "LostModel", " a:Web.Forget=\"Grid, Other\"")
            .Xaml("Pages/built/Page.axaml", "<TextBlock />", "BuiltModel")
            .Xaml("Pages/compiled/Page.axaml", "<TextBlock />", "Compiled.CompiledModel")
            .Run();
        var warnings = result.Diagnostics.Where(static diagnostic => diagnostic.Id == "AIOROS044")
            .Select(static diagnostic => (Message: diagnostic.GetMessage(CultureInfo.InvariantCulture), Line: diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1, diagnostic.Location.GetLineSpan().Path)).OrderBy(static warning => warning.Line).ToList();

        Assert.Equal([3, 6, 7, 8], warnings.Select(static warning => warning.Line));
        Assert.All(warnings, warning => Assert.EndsWith("Models/Models.cs", warning.Path, StringComparison.Ordinal));
        Assert.Contains("'Outer._secret'", warnings[0].Message, StringComparison.Ordinal);
        Assert.Contains("'LostModel.Boxed'", warnings[1].Message, StringComparison.Ordinal);
        Assert.Contains("generic", warnings[1].Message, StringComparison.Ordinal);
        Assert.Contains("a:Web.Forget=\"Grid\"", warnings[2].Message, StringComparison.Ordinal);
        Assert.Contains("its items", warnings[3].Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "GENERATOR-706")]
    public void WebForgetLeavesFieldsOutOfTheSnapshot()
    {
        var result = new GeneratorHarness()
            .Source("""
                namespace App.Models;
                public sealed class Board { public string Note { get; set; } = ""; public int Score { get; set; } }
                public sealed class ForgetModel
                {
                    public string Token { get; set; } = "";
                    public Board Board { get; } = new();
                    public int Count { get; set; }
                    public void Run() { Token = "t"; Board.Note = "n"; Board.Score = 3; Count = 4; }
                }
                """)
            .Xaml("Pages/Page.axaml", """<StackPanel DataContext="{Binding Board}" a:Web.Forget="Score" />""", "ForgetModel", " a:Web.Forget=\"Token, Board.Note\"")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.ForgetModel")!;
        var (built, fresh) = ((dynamic)Activator.CreateInstance(model)!, (dynamic)Activator.CreateInstance(model)!);
        Carry(page, (object)built, () => built.Run(), (object)fresh);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(("", "", 0, 4), ((string)fresh.Token, (string)fresh.Board.Note, (int)fresh.Board.Score, (int)fresh.Count));
    }

    [Fact]
    [Trait("AC", "GENERATOR-709")]
    public void AViewModelInAReferencedProjectIsSnapshottedFromItsSources()
    {
        const string Model = """
            using CommunityToolkit.Mvvm.ComponentModel;
            namespace App.Models
            {
                public sealed class Entry { private Entry() { } public static Entry Of(int amount) => new() { Amount = amount }; public int Amount { get; private set; } }
                public sealed partial class LedgerModel : ObservableObject
                {
                    [ObservableProperty] private string _caption = "";
                    private int _entries;
                    private int _total;
                    public int Sets { get; private set; }
                    public int Entries => _entries;
                    public int Total { get => _total; set { _total = value; Sets++; } }
                    public System.Collections.Generic.List<Entry> Lines { get; } = [];
                    public void Add() { _entries++; Lines.Add(Entry.Of(12)); }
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
        var (built, fresh) = ((dynamic)Activator.CreateInstance(model)!, (dynamic)Activator.CreateInstance(model)!);
        Carry(page, (object)built, () => { built.Caption = "June"; built.Total = 40; built.Add(); }, (object)fresh);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(("June", 40, 1, 2, 12), ((string)fresh.Caption, (int)fresh.Total, (int)fresh.Entries, (int)fresh.Sets, (int)fresh.Lines[0].Amount));
    }

    [Fact]
    [Trait("AC", "GENERATOR-733")]
    public void AReferencedProjectsLibraryCollectionsKeepTheirRuntimeTypesWhateverSymbolsItsCompilationBinds()
    {
        const string Model = """
            namespace App.Models
            {
                public sealed record Shift(string Name, System.Collections.Generic.IReadOnlyList<string> Crew, System.Collections.Generic.IReadOnlyDictionary<string, string> Notes);
                public sealed class RosterModel
                {
                    public Shift Current { get; private set; } = new("none", [], new System.Collections.Generic.Dictionary<string, string>());
                    public System.Collections.Generic.IReadOnlyList<string> Tags { get; private set; } = [];
                    public System.Collections.Generic.Queue<string> Waiting { get; private set; } = new();
                    public void Plan() { Current = new("night", ["ana", "bo"], new System.Collections.Generic.Dictionary<string, string> { ["ana"] = "lead" }); Tags = new System.Collections.Generic.List<string> { "late" }; Waiting = new(["cy"]); }
                }
            }
            """;
        var result = new GeneratorHarness()
            .Library("Shop.Modules", Model)
            .ReferencedSource("RosterModel.cs", Model)
            .ApartFromReferencedProjects()
            .Xaml("Pages/Page.axaml", "<TextBlock />", "RosterModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = AssemblyLoadContext.GetLoadContext(assembly)!.Assemblies.Select(static loaded => loaded.GetType("App.Models.RosterModel")).OfType<Type>().Single();
        var (built, fresh) = ((dynamic)Activator.CreateInstance(model)!, (dynamic)Activator.CreateInstance(model)!);
        Carry(page, (object)built, () => built.Plan(), (object)fresh);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(("night", "ana,bo", "lead", "late", "cy"), ((string)fresh.Current.Name, string.Join(",", (IEnumerable<string>)fresh.Current.Crew), (string)fresh.Current.Notes["ana"], string.Join(",", (IEnumerable<string>)fresh.Tags), string.Join(",", (IEnumerable<string>)fresh.Waiting)));
    }

    private static dynamic At(object list, int index) => ((IEnumerable<object>)list).ElementAt(index);
}
