using System.Globalization;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Tests.Pages;

public sealed class CarriedVariantsGeneratorTests
{
    private const string Toolkit = """
        namespace CommunityToolkit.Mvvm.ComponentModel
        {
            [System.AttributeUsage(System.AttributeTargets.Field | System.AttributeTargets.Property)]
            public sealed class ObservablePropertyAttribute : System.Attribute { }
        }
        """;


    [Fact]
    [Trait("AC", "GENERATOR-470")]
    public void AValueOfAnAbstractClassOrAnInterfaceIsCarriedByItsConcreteType()
    {
        var result = new GeneratorHarness()
            .Source(Toolkit)
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using System.Collections.ObjectModel;
                using CommunityToolkit.Mvvm.ComponentModel;
                public sealed record FieldData(string Id, string Kind, string Label);
                public abstract partial class Field(FieldData data)
                {
                    public string Id { get; } = data.Id;
                    [ObservableProperty] public partial string Label { get; set; } = data.Label;
                    public static Field From(FieldData data) => data.Kind == "rating" ? new Rating(data) : new Text(data);
                }
                public sealed partial class Text(FieldData data) : Field(data)
                {
                    [ObservableProperty] public partial bool IsLong { get; set; }
                }
                public sealed partial class Rating(FieldData data) : Field(data)
                {
                    [ObservableProperty] public partial int Scale { get; set; } = 5;
                }
                public abstract class Shape { }
                public sealed class Circle : Shape { public int Radius { get; set; } = 1; }
                public sealed class Square : Shape { public int Side { get; set; } = 1; }
                public sealed partial class FormModel
                {
                    public FormModel() : this([new("a", "text", "Name"), new("b", "rating", "Mood")]) { }
                    private FormModel(IReadOnlyList<FieldData> data)
                    {
                        foreach (var field in data) Fields.Add(Field.From(field));
                    }
                    public ObservableCollection<Field> Fields { get; } = [];
                    [ObservableProperty] public partial Field? Selected { get; set; }
                    public Shape Shape { get; set; } = new Circle();
                    public static FormModel Swapped() => new([new("a", "text", "Name"), new("b", "text", "Mood")]);
                    public void Edit() { var rating = (Rating)Fields[1]; rating.Label = "Day"; rating.Scale = 10; Selected = rating; Shape = new Square { Side = 4 }; }
                }
                public abstract class Holder { }
                public sealed class Box<T> : Holder { public T? Value { get; set; } }
                public interface ILid { }
                public sealed class CrateModel
                {
                    public Holder Held { get; set; } = new Box<int>();
                    public ILid? Lid { get; set; }
                    public void Fill() { Held = new Box<int> { Value = 1 }; Lid = null; }
                }
                """, "Models/FormModel.cs")
            .Generated("""
                namespace App.Models;
                public abstract partial class Field { public partial string Label { get => field; set => field = value; } }
                public sealed partial class Text { public partial bool IsLong { get => field; set => field = value; } }
                public sealed partial class Rating { public partial int Scale { get => field; set => field = value; } }
                public sealed partial class FormModel { public partial Field? Selected { get => field; set => field = value; } }
                """)
            .Xaml("Pages/Page.axaml", """
                <ListBox ItemsSource="{Binding Fields}" SelectedItem="{Binding Selected}" />
                """, "FormModel")
            .Xaml("Pages/crate/Page.axaml", "<TextBlock />", "CrateModel")
            .Run();
        var pages = result.Pages(out var assembly).ToList();
        var model = assembly.GetType("App.Models.FormModel")!;
        var source = (dynamic)Activator.CreateInstance(model)!;
        source.Edit();
        var target = (dynamic)Activator.CreateInstance(model)!;
        var rating = ((IEnumerable<object>)target.Fields).ElementAt(1);
        var swapped = model.GetMethod("Swapped")!.Invoke(null, null)!;
        var kept = pages.Single(static page => page.Kept.Any(static member => member.Path == "Fields")).Kept.ToDictionary(static member => member.Path);
        var texts = kept.ToDictionary(static pair => pair.Key, pair => pair.Value.Read((object)source));
        var warnings = Warnings(result);

        Assert.Equal(["CrateModel.Held", "CrateModel.Lid"], warnings.Select(static warning => warning.Member));
        Assert.Contains("concrete type 'App.Models.Box<T>' is generic", warnings[0].Message, StringComparison.Ordinal);
        Assert.Contains("an interface no concrete type of this build derives from", warnings[1].Message, StringComparison.Ordinal);
        Assert.Equal(["Fields", "Shape", "Selected"], kept.Keys);
        Assert.All(kept, pair => Assert.True(pair.Value.Write((object)target, texts[pair.Key]), pair.Key));
        Assert.Same(rating, ((IEnumerable<object>)target.Fields).ElementAt(1));
        Assert.Equal(("Day", 10), ((string)((dynamic)rating).Label, (int)((dynamic)rating).Scale));
        Assert.Same(rating, (object)target.Selected);
        Assert.Equal(("Square", 4), (((object)target.Shape).GetType().Name, (int)target.Shape.Side));
        Assert.False(kept["Fields"].Write(swapped, texts["Fields"]));
        var floors = new GeneratorHarness()
            .Library("Tiles", "namespace Tiles { public abstract class Tile { } public sealed class Stone : Tile { } }", Libraries.Framework)
            .Source("""
                namespace App.Models;
                public sealed class Glass : Tiles.Tile { public int Tint { get; set; } }
                public sealed class FloorModel
                {
                    public Tiles.Tile Floor { get; set; } = new Tiles.Stone();
                    public void Pick() => Floor = new Glass { Tint = 3 };
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "FloorModel")
            .Run();
        var floor = floors.Pages(out var tiles).Single().Kept.Single();
        var floorModel = tiles.GetType("App.Models.FloorModel")!;
        var stoneFloor = (dynamic)Activator.CreateInstance(floorModel)!;
        var glassFloor = (dynamic)Activator.CreateInstance(floorModel)!;
        glassFloor.Pick();
        var laid = (dynamic)Activator.CreateInstance(floorModel)!;
        object stone = laid.Floor;

        Assert.Equal("Floor", floor.Path);
        Assert.True(floor.Write((object)laid, floor.Read((object)stoneFloor)));
        Assert.Same(stone, (object)laid.Floor);
        Assert.True(floor.Write((object)laid, floor.Read((object)glassFloor)));
        Assert.Equal(("Glass", 3), (((object)laid.Floor).GetType().Name, (int)laid.Floor.Tint));
    }

    [Fact]
    [Trait("AC", "GENERATOR-471")]
    public void ARecordHoldingACommandKeepsTheCommandItsModelBuilt()
    {
        var result = new GeneratorHarness()
            .Source(Toolkit)
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using System.Linq;
                using System.Windows.Input;
                using CommunityToolkit.Mvvm.ComponentModel;
                public sealed class Go : ICommand
                {
                    public event System.EventHandler? CanExecuteChanged { add { } remove { } }
                    public bool CanExecute(object? parameter) => true;
                    public void Execute(object? parameter) { }
                }
                public sealed record Choice(int Id, string Kind, bool IsWhite, ICommand Choose);
                public sealed record Coin(int Id, ICommand Spend);
                public sealed record Card(int Id, ICommand Play);
                public sealed partial class PlayModel
                {
                    public PlayModel() : this(4) { }
                    private PlayModel(int count) => Choices = [.. new[] { "Q", "R", "B", "N" }.Take(count).Select((kind, index) => new Choice(index, kind, true, Promote))];
                    public ICommand Promote { get; } = new Go();
                    [ObservableProperty] public partial IReadOnlyList<Choice> Choices { get; private set; }
                    public static PlayModel Fewer() => new(2);
                    public void Turn() => Choices = [.. Choices.Select(static choice => choice with { IsWhite = false })];
                }
                public sealed partial class MintModel
                {
                    public List<Coin> Minted { get; set; } = [];
                    public void Mint() => Minted = [new Coin(0, new Go())];
                }
                public sealed partial class SwapModel
                {
                    public List<Card> Swapped { get; set; } = [];
                    public void Swap() => Swapped = [.. Swapped.Select(static card => card with { Play = new Go() })];
                }
                """, "Models/PlayModel.cs")
            .Generated("""
                namespace App.Models;
                public sealed partial class PlayModel { public partial System.Collections.Generic.IReadOnlyList<Choice> Choices { get => field; private set => field = value; } }
                """)
            .Xaml("Pages/Page.axaml", "<ItemsControl ItemsSource=\"{Binding Choices}\" />", "PlayModel")
            .Xaml("Pages/mint/Page.axaml", "<TextBlock />", "MintModel")
            .Xaml("Pages/swap/Page.axaml", "<TextBlock />", "SwapModel")
            .Run();
        var pages = result.Pages(out var assembly).ToList();
        var model = assembly.GetType("App.Models.PlayModel")!;
        var source = (dynamic)Activator.CreateInstance(model)!;
        source.Turn();
        var target = (dynamic)Activator.CreateInstance(model)!;
        var fewer = model.GetMethod("Fewer")!.Invoke(null, null)!;
        var member = pages.SelectMany(static page => page.Kept).Single(static member => member.Path == "Choices");
        var text = member.Read((object)source);
        var warnings = Warnings(result);

        Assert.Equal([(26, "MintModel.Minted"), (31, "SwapModel.Swapped")], warnings.Select(static warning => (warning.Line, warning.Member)));
        Assert.Contains("creates it outside a constructor (line 27 of PlayModel.cs)", warnings[0].Message, StringComparison.Ordinal);
        Assert.Contains("sets its behavior in a copy (line 32 of PlayModel.cs)", warnings[1].Message, StringComparison.Ordinal);
        Assert.True(member.Write((object)target, text));
        Assert.All((IEnumerable<dynamic>)target.Choices, choice => Assert.False((bool)choice.IsWhite));
        Assert.All((IEnumerable<dynamic>)target.Choices, choice => Assert.Same((object)target.Promote, (object)choice.Choose));
        Assert.Equal(["Q", "R", "B", "N"], ((IEnumerable<dynamic>)target.Choices).Select(static choice => (string)choice.Kind));
        Assert.False(member.Write(fewer, text));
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
