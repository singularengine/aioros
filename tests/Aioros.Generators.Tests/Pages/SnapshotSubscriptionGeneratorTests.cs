using System.Globalization;
using static Aioros.Generators.Tests.Pages.Snapshots;

namespace Aioros.Generators.Tests.Pages;

/// <summary>What becomes of the event handlers a model subscribes once the web restores it: the lab's Bough, control batch 9.</summary>
public sealed class SnapshotSubscriptionGeneratorTests
{
    private const string Models = """
        namespace App.Models;
        using System;
        using System.Collections.Generic;
        using System.Collections.ObjectModel;
        using System.ComponentModel;
        using System.Linq;
        using System.Windows.Input;
        public sealed class RelayCommandAttribute : Attribute { }
        public sealed class Relay(Action run) : ICommand
        {
            public event EventHandler? CanExecuteChanged { add { } remove { } }
            public bool CanExecute(object? parameter) => true;
            public void Execute(object? parameter) => run();
        }
        public sealed class Work : INotifyPropertyChanged
        {
            private bool _chosen;
            public string Name { get; set; } = "";
            public bool Chosen { get => _chosen; set { _chosen = value; PropertyChanged?.Invoke(this, new(nameof(Chosen))); } }
            public event PropertyChangedEventHandler? PropertyChanged;
        }
        public sealed class Tree
        {
            public Tree(string name) { Name = name; Works.Add(new Work { Name = name + " prune" }); }
            public string Name { get; set; }
            public ObservableCollection<Work> Works { get; } = [];
        }
        public sealed class BoughModel : INotifyPropertyChanged
        {
            private readonly Work _first = new();
            public BoughModel()
            {
                Add("Oak");
                _first.PropertyChanged += (_, _) => Seen++;
                Watcher = new Relay(() => PropertyChanged += (_, _) => Seen++);
            }
            public ObservableCollection<Tree> Trees { get; } = [];
            public int Done { get; private set; }
            public int Seen { get; private set; }
            public ICommand Watcher { get; }
            public event PropertyChangedEventHandler? PropertyChanged;
            public void AddTree() => Add("Elm");
            public void Attach(Avalonia.Controls.Control view) => view.Loaded += (_, _) => Seen++;
            [RelayCommand] private void Watch() => PropertyChanged += (_, _) => Seen++;
            [RelayCommand] private void Forget() => _first.PropertyChanged -= Count;
            private void Count(object? sender, PropertyChangedEventArgs e) => Seen++;
            private void Add(string name)
            {
                var tree = new Tree(name);
                foreach (var work in tree.Works)
                {
                    work.PropertyChanged += (_, _) => Refresh();
                }
                Trees.Add(tree);
            }
            private void Refresh() => Done = Trees.SelectMany(static tree => tree.Works).Count(static work => work.Chosen);
        }
        public sealed class Grove
        {
            public Grove(ListedModel owner) => owner.PropertyChanged += (_, _) => Seen++;
            public int Seen { get; set; }
        }
        public sealed class ListedModel : INotifyPropertyChanged
        {
            public ListedModel()
            {
                Trees.CollectionChanged += (_, change) =>
                {
                    foreach (var tree in change.NewItems?.OfType<Tree>() ?? [])
                    {
                        foreach (var work in tree.Works)
                        {
                            work.PropertyChanged += (_, _) => Refresh();
                        }
                    }
                };
                Trees.Add(new Tree("Oak"));
            }
            public ObservableCollection<Tree> Trees { get; } = [];
            public List<Grove> Groves { get; } = [];
            public int Done { get; private set; }
            public event PropertyChangedEventHandler? PropertyChanged;
            public void AddTree() { Trees.Add(new Tree("Elm")); Groves.Add(new Grove(this)); }
            private void Refresh() => Done = Trees.SelectMany(static tree => tree.Works).Count(static work => work.Chosen);
        }
        public sealed class OwnedWork
        {
            private readonly OwnedModel _owner;
            private bool _chosen;
            public OwnedWork(OwnedModel owner) => _owner = owner;
            public bool Chosen { get => _chosen; set { _chosen = value; _owner.Refresh(); } }
        }
        public sealed class OwnedTree
        {
            public OwnedTree(OwnedModel owner) => Works.Add(new OwnedWork(owner));
            public List<OwnedWork> Works { get; } = [];
        }
        public sealed class OwnedModel
        {
            public OwnedModel() => Trees.Add(new OwnedTree(this));
            public List<OwnedTree> Trees { get; } = [];
            public int Done { get; private set; }
            public void AddTree() => Trees.Add(new OwnedTree(this));
            public void Refresh() => Done = Trees.SelectMany(static tree => tree.Works).Count(static work => work.Chosen);
        }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-734")]
    public void AnEventHandlerTheModelSubscribesAfterItIsBuiltIsAIOROS107AtTheSubscription()
    {
        var result = new GeneratorHarness()
            .Source("namespace Avalonia.Controls { public class Control { public event System.EventHandler? Loaded { add { } remove { } } } }")
            .Source(Models, "Models/Models.cs")
            .Xaml("Pages/Page.axaml", "<TextBlock />", "BoughModel")
            .Xaml("Pages/listed/Page.axaml", "<TextBlock />", "ListedModel")
            .Xaml("Pages/owned/Page.axaml", "<TextBlock />", "OwnedModel")
            .Run();
        var warnings = result.Diagnostics.Where(static diagnostic => diagnostic.Id == "AIOROS107")
            .Select(static diagnostic => (Message: diagnostic.GetMessage(CultureInfo.InvariantCulture), Line: diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1)).ToList();
        var pages = result.Pages(out var assembly);
        var done = new List<int>();
        foreach (var (route, name) in new[] { ("/", "BoughModel"), ("/listed", "ListedModel"), ("/owned", "OwnedModel") })
        {
            var model = assembly.GetType("App.Models." + name)!;
            var (built, fresh) = ((dynamic)Activator.CreateInstance(model)!, (dynamic)Activator.CreateInstance(model)!);
            Carry(pages.Single(page => page.Route == route), (object)built, () => built.AddTree(), (object)fresh);
            Enumerable.ElementAt(fresh.Trees, 1).Works[0].Chosen = true;
            done.Add((int)fresh.Done);
        }

        var lines = Models.Split('\n');
        int Line(string text) => Array.FindIndex(lines, line => line.Contains(text, StringComparison.Ordinal)) + 1;
        Assert.Equal([Line("new Relay(() => PropertyChanged +="), Line("Watch() => PropertyChanged +="), Line("work.PropertyChanged += (_, _) => Refresh();"), Line("owner.PropertyChanged +=")], warnings.Select(static warning => warning.Line));
        Assert.Contains("'BoughModel.PropertyChanged' is subscribed in 'BoughModel.BoughModel'", warnings[0].Message, StringComparison.Ordinal);
        Assert.Contains("'BoughModel.PropertyChanged' is subscribed in 'BoughModel.Watch'", warnings[1].Message, StringComparison.Ordinal);
        Assert.Contains("'Work.PropertyChanged' is subscribed in 'BoughModel.Add'", warnings[2].Message, StringComparison.Ordinal);
        Assert.Contains("'ListedModel.PropertyChanged' is subscribed in 'Grove.Grove'", warnings[3].Message, StringComparison.Ordinal);
        Assert.All(warnings, warning => Assert.Contains("CollectionChanged", warning.Message, StringComparison.Ordinal));
        Assert.Equal([0, 1, 1], done);
    }
}
