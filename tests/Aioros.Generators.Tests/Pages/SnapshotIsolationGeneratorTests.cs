using System.Collections;
using System.ComponentModel.DataAnnotations;
using Aioros.Pages;
using static Aioros.Generators.Tests.Pages.Snapshots;

namespace Aioros.Generators.Tests.Pages;

public sealed class SnapshotIsolationGeneratorTests
{
    private const string Trial = """
        namespace App.Models;
        using System.Collections.Generic;
        public sealed class Run(string handler)
        {
            public string Handler { get; } = handler;
            public int Done { get; set; }
            public void Advance() => Done++;
        }
        public sealed class Trial
        {
            public static Trial Instance { get; } = new();
            public IReadOnlyList<Run> Runs { get; } = [new("Gwen Pryce"), new("Tom Ashworth"), new("Iona Kerr")];
            public Run First() => Runs[0];
        }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-728")]
    public void FoldARunTheModelPointsToInsideAServiceStaysTheServicesRun()
    {
        var result = new GeneratorHarness()
            .Source(Trial)
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                public sealed class FoldModel(Trial trial)
                {
                    public IReadOnlyList<Run> Runs => trial.Runs;
                    public Run Current { get; set; } = trial.Runs[0];
                    public void Pick(int index) => Current = trial.Runs[index];
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "FoldModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.FoldModel")!;
        var trial = Activator.CreateInstance(assembly.GetType("App.Models.Trial")!)!;
        var (first, next) = ((dynamic)Activator.CreateInstance(model, trial)!, (dynamic)Activator.CreateInstance(model, trial)!);
        var entries = Carry(page, (object)first, () => first.Pick(1), (object)next);
        var other = (dynamic)Activator.CreateInstance(model, trial)!;
        var runs = (IReadOnlyList<dynamic>)((dynamic)trial).Runs;

        Assert.Empty(result.Diagnostics);
        Assert.Equal([model], page.Models);
        Assert.Same(runs[1], next.Current);
        Assert.Equal(["Gwen Pryce", "Tom Ashworth", "Iona Kerr"], runs.Select(static run => (string)run.Handler));
        Assert.Same(runs[0], other.Current);
        Assert.Equal("Gwen Pryce", (string)other.Current.Handler);
        Assert.Equal(1, Entries(entries));
    }

    [Fact]
    [Trait("AC", "GENERATOR-729")]
    public void AnObjectTheRequestDidNotCreateIsRestoredIntoACopy()
    {
        var result = new GeneratorHarness()
            .Source(Trial)
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                public sealed class RingModel
                {
                    public List<Run> Runs { get; } = [.. Trial.Instance.Runs];
                    public Run Current { get; set; } = Trial.Instance.First();
                    public void Advance() => Current.Advance();
                    public void Again() => Current.Done = 0;
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "RingModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.RingModel")!;
        var shared = (dynamic)assembly.GetType("App.Models.Trial")!.GetProperty("Instance")!.GetValue(null)!;
        var gwen = ((IReadOnlyList<dynamic>)shared.Runs)[0];
        var visitor = (dynamic)Activator.CreateInstance(model)!;
        var posted = Posted(page, (object)visitor, null, () => { visitor.Advance(); visitor.Advance(); });
        var other = (dynamic)Activator.CreateInstance(model)!;
        Posted(page, (object)other, null, () => other.Again());
        var back = (dynamic)Activator.CreateInstance(model)!;
        Assert.Null(Restored(page, posted, (object)back));
        var later = (dynamic)Activator.CreateInstance(model)!;

        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, (int)back.Current.Done);
        Assert.NotSame(gwen, back.Current);
        Assert.Same(back.Runs[0], back.Current);
        Assert.Equal(("Gwen Pryce", 0), ((string)gwen.Handler, (int)gwen.Done));
        Assert.Same(gwen, later.Current);
        Assert.Equal(0, (int)later.Current.Done);
    }

    [Fact]
    [Trait("AC", "GENERATOR-730")]
    public void AFieldIsTheRequestsOwnOnlyWhenEveryValueItsCodePutsThereIsCreatedThere()
    {
        var result = new GeneratorHarness()
            .Source(Trial)
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using System.Collections.ObjectModel;
                using System.Linq;
                public sealed class Lane(string name) { public string Name { get; } = name; public bool Open { get; set; } }
                public sealed class Holder
                {
                    public Holder(Trial trial, List<Lane> given)
                    {
                        Given = given;
                        Wrapped = [.. trial.Runs];
                        Picked = trial.First();
                    }
                    public List<Lane> Built { get; } = [new("a"), new("b")];
                    public ObservableCollection<Lane> Added { get; } = [];
                    public List<Lane> Mapped { get; } = new[] { "c", "d" }.Select(static name => new Lane(name)).ToList();
                    public List<Lane> Given { get; }
                    public List<Run> Wrapped { get; }
                    public Run Picked { get; }
                    public Lane Settable { get; set; } = new("e");
                    public List<Lane> Leaked { get; } = [];
                    private readonly Lane _made = new("f");
                    public void Grow() { Added.Add(new Lane("g")); Leak(Leaked); }
                    private static void Leak(List<Lane> lanes) => lanes.Add(Shared);
                    private static readonly Lane Shared = new("h");
                    public Lane Made => _made;
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "Holder")
            .Run();
        var page = result.Pages(out _).Single();
        var holder = page.Snapshot!.Types.Single(static type => type.Name == "App.Models.Holder");
        var owns = holder.Fields.Select((name, index) => (name, index < holder.Owns.Length ? holder.Owns[index] : (byte)0)).ToDictionary(static pair => pair.name, static pair => pair.Item2);

        Assert.Empty(result.Diagnostics);
        Assert.Equal((2, 2, 2), (owns["Built"], owns["Added"], owns["Mapped"]));
        Assert.Equal((0, 1, 0), (owns["Given"], owns["Wrapped"], owns["Picked"]));
        Assert.Equal((0, 1, 1), (owns["Settable"], owns["Leaked"], owns["Made"]));
    }

    [Fact]
    [Trait("AC", "GENERATOR-732")]
    public void AMethodThatAlwaysReturnsObjectsItCreatesProvesItsResult()
    {
        var result = new GeneratorHarness()
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                public sealed class Lane(string name) { public string Name { get; } = name; public bool Open { get; set; } }
                public interface ILanes { List<Lane> Make(); }
                public sealed class Yard
                {
                    private List<Lane>? _kept;
                    private readonly List<Lane> _all = [new("w")];
                    public List<Lane> Seed()
                    {
                        Lane Make(string name) => new(name);
                        var made = new Lane("t");
                        made.Open = true;
                        return [made, Make("x"), new("y")];
                    }
                    public List<Lane> Filled()
                    {
                        var first = new Lane("v");
                        first.Open = true;
                        var shared = new Lane("u");
                        _all.Add(shared);
                        return [first, shared];
                    }
                    public List<Lane> Kept() => _kept = [new("z")];
                    public List<Lane> All() => _all;
                }
                public sealed class Holder
                {
                    public Holder(Yard yard, ILanes lanes)
                    {
                        Seeded = yard.Seed();
                        Filled = yard.Filled();
                        Kept = yard.Kept();
                        Shared = yard.All();
                        Faced = lanes.Make();
                    }
                    public List<Lane> Seeded { get; }
                    public List<Lane> Filled { get; }
                    public List<Lane> Kept { get; }
                    public List<Lane> Shared { get; }
                    public List<Lane> Faced { get; }
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "Holder")
            .Run();
        var page = result.Pages(out _).Single();
        var holder = page.Snapshot!.Types.Single(static type => type.Name == "App.Models.Holder");
        var owns = holder.Fields.Select((name, index) => (name, index < holder.Owns.Length ? holder.Owns[index] : (byte)0)).ToDictionary(static pair => pair.name, static pair => pair.Item2);

        Assert.Empty(result.Diagnostics);
        Assert.Equal((2, 1, 0, 0, 0), (owns["Seeded"], owns["Filled"], owns["Kept"], owns["Shared"], owns["Faced"]));
    }

    [Fact]
    [Trait("AC", "GENERATOR-731")]
    public void ALibraryBaseClassesStateOfAnObjectTheRequestDidNotCreateIsWrittenIntoACopy()
    {
        const string Toolkit = """
            namespace CommunityToolkit.Mvvm.ComponentModel
            {
                using System.Collections.Generic;
                using System.ComponentModel.DataAnnotations;
                using System.Linq;
                public abstract class ObservableValidator
                {
                    private readonly Dictionary<string, List<ValidationResult>> errors = new();
                    private int totalErrors;
                    public bool HasErrors => totalErrors > 0;
                    public System.Collections.IEnumerable GetErrors(string? propertyName) => propertyName is not null && errors.TryGetValue(propertyName, out var found) ? found : Enumerable.Empty<ValidationResult>();
                    protected void ValidateProperty(object? value, string propertyName)
                    {
                        if (!errors.TryGetValue(propertyName, out var list)) { list = []; errors[propertyName] = list; }
                        totalErrors -= list.Count;
                        list.Clear();
                        if (value is string { Length: 0 }) list.Add(new ValidationResult("The " + propertyName + " field is required.", [propertyName]));
                        totalErrors += list.Count;
                    }
                }
            }
            """;
        var result = new GeneratorHarness()
            .Library("CommunityToolkit.Mvvm", Toolkit, Libraries.Framework)
            .Source("""
                namespace App.Models;
                using CommunityToolkit.Mvvm.ComponentModel;
                public sealed class Donor : ObservableValidator
                {
                    private string _name = "Ada";
                    public string Name { get => _name; set { _name = value; ValidateProperty(value, nameof(Name)); } }
                }
                public sealed class Desk { public Donor Donor { get; } = new(); }
                public sealed class DonorModel(Desk desk)
                {
                    public Donor Donor { get; } = desk.Donor;
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "DonorModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.DonorModel")!;
        var desk = (dynamic)Activator.CreateInstance(assembly.GetType("App.Models.Desk")!)!;
        var visitor = (dynamic)Activator.CreateInstance(model, (object)desk)!;
        var posted = Posted(page, (object)visitor, null, () => visitor.Donor.Name = string.Empty);
        desk.Donor.Name = "Grace";
        var back = (dynamic)Activator.CreateInstance(model, (object)desk)!;
        Assert.Null(Restored(page, posted, (object)back));

        Assert.Empty(result.Diagnostics);
        Assert.NotSame(desk.Donor, back.Donor);
        Assert.Equal(("", true), ((string)back.Donor.Name, (bool)back.Donor.HasErrors));
        Assert.Equal("The Name field is required.", Assert.Single(((IEnumerable)back.Donor.GetErrors("Name")).Cast<ValidationResult>()).ErrorMessage);
        Assert.Equal(("Grace", false), ((string)desk.Donor.Name, (bool)desk.Donor.HasErrors));
        Assert.Empty((IEnumerable)desk.Donor.GetErrors("Name"));
    }

    [Fact]
    [Trait("AC", "GENERATOR-738")]
    public void WhatAModelIsGivenIsLeftOutWhenItsStateIsCarriedOntoAModelGivenAnew()
    {
        var result = new GeneratorHarness()
            .Source("""
                namespace App.Models;
                using System.Linq;
                public sealed record Chat(string Id, double Cost);
                public sealed record View(string Title, Chat[] Chats)
                {
                    public static View Make(string title, int count) => new(title, [.. Enumerable.Range(0, count).Select(index => new Chat("s" + index, index))]);
                }
                public sealed class PhoneModel(View view)
                {
                    private View _view = view;
                    public string Title => _view.Title;
                    public string Tab { get; set; } = "chats";
                    public Chat? Picked { get; set; }
                    public void Select(string tab) => Tab = tab;
                    public void Receive(View next) => _view = next;
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "PhoneModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.PhoneModel")!;
        var view = assembly.GetType("App.Models.View")!;
        var later = view.GetMethod("Make")!.Invoke(null, ["Later", 2])!;
        var held = (dynamic)Activator.CreateInstance(model, view.GetMethod("Make")!.Invoke(null, ["Earlier", 1]))!;
        var fresh = (dynamic)Activator.CreateInstance(model, later)!;
        held.Select("today");
        var snapshot = page.Snapshot!;
        var entries = SnapshotDelta.Between(snapshot, ModelGraph.Capture(snapshot, [(object)fresh]), ModelGraph.Capture(snapshot, [(object)held])).Json();
        using var restore = SnapshotRestore.Read(snapshot, System.Text.Encoding.UTF8.GetBytes(entries), [], out var why);

        Assert.Empty(result.Diagnostics);
        Assert.Null(why);
        Assert.True(restore!.Apply([(object)fresh]), restore.Refusal);
        Assert.Equal("today", (string)fresh.Tab);
        Assert.Same(later, Field(fresh, "_view"));
    }
}
