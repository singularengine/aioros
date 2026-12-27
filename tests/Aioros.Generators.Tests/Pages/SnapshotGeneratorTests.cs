using System.Collections;
using System.Collections.ObjectModel;
using System.Globalization;
using Microsoft.CodeAnalysis;
using static Aioros.Generators.Tests.Pages.Snapshots;

namespace Aioros.Generators.Tests.Pages;

public sealed class SnapshotGeneratorTests
{
    [Fact]
    [Trait("AC", "GENERATOR-697")]
    public void APagesWholeViewModelGraphIsSnapshottedWithNoWebKeep()
    {
        var result = new GeneratorHarness()
            .Source(ToolkitStubs.Toolkit)
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using System.Windows.Input;
                using CommunityToolkit.Mvvm.ComponentModel;
                public abstract class Counted { protected int _seen; public int Seen => _seen; }
                public sealed class Piece(int size) { public int Size => size; public void Grow() => size = 9; }
                public sealed partial class BoardModel : Counted
                {
                    private string _hidden = "";
                    private readonly List<string> _log = [];
                    public int Page { get; set; }
                    public string Title { get; private set; } = "";
                    public int Steps { get; private set; }
                    [ObservableProperty] public partial string Name { get; set; }
                    [ObservableProperty] public partial string Nick { get; set; } = "";
                    [ObservableProperty] private int _level;
                    public Piece Piece { get; } = new(1);
                    public string Hidden => _hidden;
                    public IReadOnlyList<string> Log => _log;
                    public string Summary => Title + Page;
                    public ICommand? Save { get; }
                    public void Run()
                    {
                        Page = 3; Rename("Moved"); Steps++; _hidden = "kept"; _log.Add("ran"); _seen = 4;
                        Name = "N"; Level = 2; Piece.Grow();
                    }
                    private void Rename(string title) => Title = title;
                }
                public sealed class ShellModel { public bool IsOpen { get; set; } }
                """)
            .Generated("""
                namespace App.Models;
                public sealed partial class BoardModel
                {
                    public partial string Name { get => field; set => field = value; }
                    public partial string Nick { get => field; set => field = value; }
                    public int Level { get => _level; set => _level = value; }
                }
                """)
            .Xaml("Pages/Layout.axaml", "<a:Outlet />", "ShellModel")
            .Xaml("Pages/Page.axaml", "<TextBlock />", "BoardModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var board = assembly.GetType("App.Models.BoardModel")!;
        var shell = assembly.GetType("App.Models.ShellModel")!;
        var (builtShell, builtBoard) = (Activator.CreateInstance(shell)!, Activator.CreateInstance(board)!);
        var entries = Taken(page, [builtShell, builtBoard], () => { Set(builtShell, "IsOpen", true); Call(builtBoard, "Run"); });
        var (freshShell, freshBoard) = (Activator.CreateInstance(shell)!, Activator.CreateInstance(board)!);

        Assert.Empty(result.Diagnostics);
        Assert.Null(Restored(page, entries, freshShell, freshBoard));
        Assert.Equal("App.Models.ShellModel", page.Snapshot!.Types[page.Snapshot.Roots[0]!(freshShell)].Name);
        Assert.Equal("App.Models.BoardModel", page.Snapshot.Types[page.Snapshot.Roots[1]!(freshBoard)].Name);
        Assert.True((bool)Get(freshShell, "IsOpen")!);
        Assert.Equal(
            (3, "Moved", 1, "kept", 4, "N", 2, 9, "Moved3"),
            ((int)Get(freshBoard, "Page")!, (string)Get(freshBoard, "Title")!, (int)Get(freshBoard, "Steps")!, (string)Get(freshBoard, "Hidden")!, (int)Get(freshBoard, "Seen")!, (string)Get(freshBoard, "Name")!, (int)Get(freshBoard, "Level")!, (int)Get(Get(freshBoard, "Piece")!, "Size")!, (string)Get(freshBoard, "Summary")!));
        Assert.Equal(["ran"], (IEnumerable<string>)Get(freshBoard, "Log")!);
        Assert.Single(page.Snapshot.Types[page.Snapshot.Roots[1]!(freshBoard)].Fields, static field => field == "Nick");
    }

    [Fact]
    [Trait("AC", "GENERATOR-698")]
    public void ASnapshotHoldsOnlyWhatChangedAndIsRestoredWithoutSettersOrHooks()
    {
        var result = new GeneratorHarness()
            .Source(ToolkitStubs.Toolkit)
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using System.Linq;
                using CommunityToolkit.Mvvm.ComponentModel;
                public sealed class Row { public int Value { get; set; } }
                public sealed partial class DeckModel : ObservableObject
                {
                    public static int Calls;
                    private string _name = "";
                    [ObservableProperty] public partial int DeckIndex { get; set; }
                    [ObservableProperty] public partial int CardIndex { get; set; }
                    [ObservableProperty] private int _level;
                    public string Name { get => _name; set { _name = value; Calls++; } }
                    public List<Row> Rows { get; } = [.. Enumerable.Range(0, 500).Select(static i => new Row { Value = i })];
                    partial void OnDeckIndexChanged(int value) { Calls++; CardIndex = 0; }
                    partial void OnLevelChanged(int value) => Calls++;
                    public void Run() { DeckIndex = 2; CardIndex = 4; Level = 7; Name = "Feelings"; Rows[3].Value = -1; }
                }
                """)
            .Generated("""
                namespace App.Models;
                public sealed partial class DeckModel
                {
                    public partial int DeckIndex { get => field; set { if (field != value) { field = value; OnDeckIndexChanged(value); } } }
                    public partial int CardIndex { get => field; set => field = value; }
                    public int Level { get => _level; set { if (_level != value) { _level = value; OnLevelChanged(value); } } }
                    partial void OnDeckIndexChanged(int value);
                    partial void OnLevelChanged(int value);
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "DeckModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.DeckModel")!;
        var built = Activator.CreateInstance(model)!;
        var entries = Taken(page, [built], () => Call(built, "Run"));
        var fresh = Activator.CreateInstance(model)!;
        model.GetField("Calls")!.SetValue(null, 0);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, Entries(entries));
        Assert.Null(Restored(page, entries, fresh));
        Assert.Equal((2, 4, 7, "Feelings", -1, 4), ((int)Get(fresh, "DeckIndex")!, (int)Get(fresh, "CardIndex")!, (int)Get(fresh, "Level")!, (string)Get(fresh, "Name")!, ((dynamic)((IList)Get(fresh, "Rows")!)[3]!).Value, ((dynamic)((IList)Get(fresh, "Rows")!)[4]!).Value));
        Assert.Equal(0, (int)model.GetField("Calls")!.GetValue(null)!);
    }

    [Fact]
    [Trait("AC", "GENERATOR-699")]
    public void ValuesOfEveryKindTravelAndAreRefusedWhenTheyDoNotParse()
    {
        var result = new GeneratorHarness()
            .Source("""
                namespace App.Models;
                using System;
                using System.Collections.Generic;
                using System.Collections.Immutable;
                using System.Collections.ObjectModel;
                public enum Mode { A, B, C }
                [Flags] public enum Marks { None = 0, X = 1, Y = 2 }
                public sealed record Line(int Id, string Name, decimal Price, int? Gift, Mode Mode);
                public readonly record struct Spot(int X, int Y);
                public struct Crate { public int Width; public string Tag; }
                public sealed class ValuesModel
                {
                    public Crate Crate;
                    public string Text { get; set; } = "a";
                    public sbyte Tiny { get; set; } = 1;
                    public byte Byte { get; set; } = 2;
                    public short Short { get; set; } = 3;
                    public ushort UShort { get; set; } = 4;
                    public int Int { get; set; } = 5;
                    public uint UInt { get; set; } = 6;
                    public long Long { get; set; } = 7;
                    public ulong ULong { get; set; } = 8;
                    public float Float { get; set; } = 1.5f;
                    public double Double { get; set; } = 0.5;
                    public char Char { get; set; } = 'a';
                    public decimal Money { get; set; } = 1m;
                    public bool Flag { get; set; }
                    public Mode Mode { get; set; }
                    public Marks Marks { get; set; }
                    public DateOnly Day { get; set; } = new(2026, 1, 1);
                    public DateTime At { get; set; } = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                    public DateTimeOffset Stamp { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
                    public TimeOnly Time { get; set; } = new(1, 0);
                    public TimeSpan Span { get; set; } = TimeSpan.FromMinutes(1);
                    public Guid Id { get; set; } = Guid.Empty;
                    public int? MaybeInt { get; set; } = 1;
                    public Mode? MaybeMode { get; set; } = Mode.A;
                    public Spot? MaybeSpot { get; set; } = new(1, 1);
                    public Line? Line { get; set; } = new(1, "a", 1m, null, Mode.A);
                    public Spot Spot { get; set; }
                    public (int Count, string Name) Pair { get; set; } = (1, "a");
                    public int[][] Jagged { get; set; } = [[1], [2, 3]];
                    public int[] Numbers { get; set; } = [1, 2];
                    public List<Line> Lines { get; } = [];
                    public HashSet<string> Tags { get; } = ["a"];
                    public SortedSet<int> Sorted { get; } = [3];
                    public LinkedList<string> Linked { get; } = new();
                    public Stack<int> Undo { get; } = new();
                    public Queue<string> Pending { get; } = new();
                    public ObservableCollection<string> Shown { get; } = [];
                    public Dictionary<string, string> Errors { get; } = new(StringComparer.OrdinalIgnoreCase);
                    public SortedDictionary<string, int> Scores { get; } = new();
                    public ImmutableArray<Mode> Modes { get; set; } = [Mode.A];
                    public ImmutableList<Line> Basket { get; set; } = [];
                    public ImmutableDictionary<string, int> Stock { get; set; } = ImmutableDictionary<string, int>.Empty;
                    public IReadOnlyList<int> Picks { get; set; } = [1];
                    public ReadOnlyCollection<string> Names { get; set; } = new(["a"]);
                    public List<int> Emptied { get; set; } = [1, 2];
                    public void Run()
                    {
                        Crate.Width = 7; Crate.Tag = "t";
                        Text = "é\"\n"; Tiny = sbyte.MinValue; Byte = byte.MaxValue; Short = short.MinValue; UShort = ushort.MaxValue; Int = int.MinValue; UInt = uint.MaxValue;
                        Long = long.MinValue; ULong = ulong.MaxValue; Float = 1.25f; Double = 0.1; Char = 'ß'; Money = 12.34m; Flag = true; Mode = Mode.C; Marks = Marks.X | Marks.Y;
                        Day = new(2026, 12, 27); At = new(2026, 12, 27, 10, 30, 15, DateTimeKind.Utc); Stamp = new(2026, 12, 27, 10, 30, 15, TimeSpan.FromHours(-5));
                        Time = new(10, 30, 15); Span = TimeSpan.FromMinutes(90); Id = Guid.Parse("8b0c3f5e-0000-4000-8000-000000000001");
                        MaybeInt = null; MaybeMode = null; MaybeSpot = null; Line = new(2, "b", 2.5m, 3, Mode.B); Spot = new(4, 5); Pair = (9, "z");
                        Jagged = [[4, 5], [], [6]]; Numbers = [7, 8, 9]; Lines.Add(new(3, "c", 3m, null, Mode.C)); Tags.Add("b"); Sorted.Add(1); Linked.AddLast("x"); Linked.AddFirst("w");
                        Undo.Push(1); Undo.Push(2); Undo.Push(3); Pending.Enqueue("a"); Pending.Enqueue("b"); Pending.Enqueue("c"); Shown.Add("s");
                        Errors["Name"] = "Required"; Scores["b"] = 2; Scores["a"] = 1; Modes = [Mode.B, Mode.C]; Basket = Basket.Add(new(4, "d", 4m, null, Mode.A));
                        Stock = Stock.Add("k", 3); Picks = [4, 5]; Names = new(["b", "c"]); Emptied = [];
                    }
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "ValuesModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.ValuesModel")!;
        var (built, fresh) = (Activator.CreateInstance(model)!, Activator.CreateInstance(model)!);
        var (errors, undo, pending) = (Get(fresh, "Errors"), Get(fresh, "Undo"), Get(fresh, "Pending"));
        Carry(page, built, () => Call(built, "Run"), fresh);
        var fields = page.Snapshot!.Types[page.Snapshot.Roots[0]!(fresh)].Fields;
        string? Malformed(string member, string part) => Restored(page, "[[\"0\",\"\",{\"" + fields.IndexOf(member) + "\":" + part + "}]]", Activator.CreateInstance(model));

        Assert.Empty(result.Diagnostics);
        Assert.All(model.GetProperties().Where(static property => property.Name is not ("Undo" or "Pending")), property => Assert.Equal(Text(property.GetValue(built)), Text(property.GetValue(fresh))));
        Assert.Equal(Text(model.GetField("Crate")!.GetValue(built)), Text(model.GetField("Crate")!.GetValue(fresh)));
        Assert.Equal(new object[] { 3, 2, 1 }, Drain((dynamic)Get(fresh, "Undo")!, "Pop"));
        Assert.Equal(new object[] { "a", "b", "c" }, Drain((dynamic)Get(fresh, "Pending")!, "Dequeue"));
        Assert.Same(errors, Get(fresh, "Errors"));
        Assert.Same(undo, Get(fresh, "Undo"));
        Assert.Same(pending, Get(fresh, "Pending"));
        Assert.Equal("Required", ((IDictionary<string, string>)Get(fresh, "Errors")!)["NAME"]);
        Assert.Contains("0." + fields.IndexOf("Int"), Malformed("Int", "\"x\""), StringComparison.Ordinal);
        Assert.Contains("0." + fields.IndexOf("Mode"), Malformed("Mode", "\"7\""), StringComparison.Ordinal);
        Assert.Contains("0." + fields.IndexOf("Day"), Malformed("Day", "\"2026-13-01\""), StringComparison.Ordinal);
        Assert.Contains("0." + fields.IndexOf("Spot"), Malformed("Spot", "\"4\""), StringComparison.Ordinal);
    }

    private const string Reactive = """
        namespace ReactiveUI
        {
            public static class WhenAnyMixin
            {
                public static System.IObservable<TRet> WhenAnyValue<TSender, TRet>(this TSender sender, System.Func<TSender, TRet> property) => null!;
            }
        }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-707")]
    public void AMemberWhoseHooksBuildWhatTheSnapshotDoesNotHoldIsRestoredThroughItsSetter()
    {
        var result = new GeneratorHarness()
            .Source(ToolkitStubs.Toolkit)
            .Source(Reactive)
            .Source("""
                namespace App.Models;
                using System;
                using System.Collections.Generic;
                using CommunityToolkit.Mvvm.ComponentModel;
                using ReactiveUI;
                public sealed partial class HookModel : ObservableObject
                {
                    public static int SizeCalls;
                    public HookModel()
                    {
                        _ = this.WhenAnyValue(static x => x.Search);
                        PropertyChanged += (_, e) => { if (e.PropertyName == nameof(Search)) Found = Search.ToUpperInvariant(); };
                    }
                    [ObservableProperty] public partial string Query { get; set; } = "";
                    [ObservableProperty] public partial string Hint { get; set; } = "";
                    [ObservableProperty] public partial int Band { get; set; }
                    [ObservableProperty] public partial string Search { get; set; } = "";
                    [ObservableProperty] public partial int Size { get; set; }
                    public Action? Done { get; private set; }
                    public string Found { get; private set; } = "";
                    public List<int> Picks { get; } = [];
                    public int Plain { get; set; }
                    partial void OnQueryChanged(string value) => Hint = "hint:" + value;
                    partial void OnBandChanged(int value) => Done = () => { };
                    partial void OnSizeChanged(int value) { SizeCalls++; Picks.Clear(); for (var i = 0; i < value; i++) Picks.Add(i); }
                    public void Run() { Query = "q"; Band = 2; Search = "s"; Size = 3; Plain = 4; }
                }
                """)
            .Generated("""
                namespace App.Models;
                public sealed partial class HookModel
                {
                    public partial string Query { get => field; set { if (field != value) { field = value; OnQueryChanged(value); OnPropertyChanged(); } } }
                    public partial string Hint { get => field; set { field = value; OnPropertyChanged(); } }
                    public partial int Band { get => field; set { if (field != value) { field = value; OnBandChanged(value); OnPropertyChanged(); } } }
                    public partial string Search { get => field; set { if (field != value) { field = value; OnPropertyChanged(nameof(Search)); } } }
                    public partial int Size { get => field; set { if (field != value) { field = value; OnSizeChanged(value); OnPropertyChanged(); } } }
                    partial void OnQueryChanged(string value);
                    partial void OnBandChanged(int value);
                    partial void OnSizeChanged(int value);
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "HookModel", " a:Web.Forget=\"Hint, Found\"")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.HookModel")!;
        var calls = model.GetField("SizeCalls")!;
        var (built, fresh) = ((dynamic)Activator.CreateInstance(model)!, (dynamic)Activator.CreateInstance(model)!);
        var snapshot = page.Snapshot!;
        var baseline = Aioros.Pages.ModelGraph.Capture(snapshot, [(object)built]);
        built.Run();
        var delta = Aioros.Pages.SnapshotDelta.Between(snapshot, baseline, Aioros.Pages.ModelGraph.Capture(snapshot, [(object)built]));
        calls.SetValue(null, 0);
        Assert.Null(Restored(page, delta.Json(), (object)fresh));
        var quiet = (int)calls.GetValue(null)!;
        var picks = "0." + snapshot.Types[snapshot.Roots[0]!((object)fresh)].Fields.IndexOf("Picks");
        delta.Drop(picks);
        var left = (dynamic)Activator.CreateInstance(model)!;
        calls.SetValue(null, 0);
        using var restore = Aioros.Pages.SnapshotRestore.Read(snapshot, System.Text.Encoding.UTF8.GetBytes(delta.Json()), [.. delta.Dropped], out _)!;

        Assert.Empty(result.Diagnostics);
        Assert.Equal(("q", "hint:q", 2, "s", "S", 3, 4), ((string)fresh.Query, (string)fresh.Hint, (int)fresh.Band, (string)fresh.Search, (string)fresh.Found, (int)fresh.Size, (int)fresh.Plain));
        Assert.NotNull(fresh.Done);
        Assert.Equal([0, 1, 2], (List<int>)fresh.Picks);
        Assert.Equal(0, quiet);
        Assert.True(restore.Apply([(object)left]), restore.Refusal);
        Assert.Equal(1, (int)calls.GetValue(null)!);
        Assert.Equal([0, 1, 2], (List<int>)left.Picks);
    }

    [Fact]
    [Trait("AC", "GENERATOR-708")]
    public void AfterAMemberIsRestoredThroughItsSetterTheSnapshotsValuesWin()
    {
        var result = new GeneratorHarness()
            .Source(ToolkitStubs.Toolkit)
            .Source(Reactive)
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using System.Collections.ObjectModel;
                using CommunityToolkit.Mvvm.ComponentModel;
                using ReactiveUI;
                public sealed partial class TreeNode : ObservableObject
                {
                    public static int Calls;
                    public static readonly List<TreeNode> Made = [];
                    public TreeNode() => _ = this.WhenAnyValue(static x => x.IsExpanded);
                    [ObservableProperty] public partial bool IsExpanded { get; set; }
                    [ObservableProperty] public partial string Label { get; set; } = "";
                    public ObservableCollection<TreeNode> Children { get; } = [];
                    partial void OnIsExpandedChanged(bool value) { Calls++; Label = "reset"; Children.Clear(); for (var i = 0; i < 2; i++) { var child = new TreeNode(); Made.Add(child); Children.Add(child); } }
                }
                public sealed class KinModel { public List<TreeNode> Nodes { get; } = [new(), new()]; }
                """)
            .Generated("""
                namespace App.Models;
                public sealed partial class TreeNode
                {
                    public partial bool IsExpanded { get => field; set { if (field != value) { field = value; OnIsExpandedChanged(value); OnPropertyChanged(); } } }
                    public partial string Label { get => field; set { field = value; OnPropertyChanged(); } }
                    partial void OnIsExpandedChanged(bool value);
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "KinModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.KinModel")!;
        var calls = assembly.GetType("App.Models.TreeNode")!.GetField("Calls")!;
        var (built, fresh) = ((dynamic)Activator.CreateInstance(model)!, (dynamic)Activator.CreateInstance(model)!);
        var entries = Taken(page, [(object)built], () => { built.Nodes[0].IsExpanded = true; built.Nodes[0].Label = "mine"; });
        calls.SetValue(null, 0);
        var made = (IList)assembly.GetType("App.Models.TreeNode")!.GetField("Made")!.GetValue(null)!;
        made.Clear();

        Assert.Empty(result.Diagnostics);
        Assert.Null(Restored(page, entries, (object)fresh));
        Assert.Equal((true, 1, "mine", 2), ((bool)fresh.Nodes[0].IsExpanded, (int)calls.GetValue(null)!, (string)fresh.Nodes[0].Label, (int)fresh.Nodes[0].Children.Count));
        Assert.Equal(2, made.Count);
        Assert.DoesNotContain((IEnumerable<object>)fresh.Nodes[0].Children, made.Contains);
    }

    private static string Text(object? value) => value switch
    {
        null => "null",
        string text => text,
        IDictionary dictionary => string.Join(";", dictionary.Keys.Cast<object>().Select(key => Text(key) + "=" + Text(dictionary[key]))),
        IEnumerable items => "[" + string.Join(",", items.Cast<object?>().Select(Text)) + "]",
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ when value.GetType().IsValueType && value.GetType().GetFields().Length > 0 && !value.GetType().IsPrimitive => "{" + string.Join(",", value.GetType().GetFields().Select(field => Text(field.GetValue(value)))) + "}",
        _ => value.ToString() ?? "",
    };

    private static List<object> Drain(dynamic collection, string take)
    {
        var items = new List<object>();
        while ((int)collection.Count > 0)
        {
            items.Add(take == "Pop" ? collection.Pop() : collection.Dequeue());
        }

        return items;
    }
}
