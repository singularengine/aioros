using System.Globalization;
using Aioros.Pages;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Tests.Pages;

public sealed class KeptMemberGeneratorTests
{
    private const string Models = """
        namespace App.Models;
        public enum Mode { Board, List }
        public sealed class Filters
        {
            public Mode? Status { get; set; }
            public string Search { get; set; } = "";
        }
        public sealed class ShellModel
        {
            public bool IsMenuOpen { get; set; }
        }
        public sealed class BoardModel
        {
            public string Text { get; set; } = "a";
            public string? Note { get; set; }
            public sbyte Tiny { get; set; } = 1;
            public byte Byte { get; set; } = 2;
            public short Short { get; set; } = 3;
            public ushort UShort { get; set; } = 4;
            public int Page { get; set; } = 5;
            public uint UInt { get; set; } = 6;
            public long Long { get; set; } = 7;
            public ulong ULong { get; set; } = 8;
            public float Float { get; set; } = 1.5f;
            public double Double { get; set; } = 0.1;
            public decimal Money { get; set; } = 12.34m;
            public bool Flag { get; set; } = true;
            public Mode Mode { get; set; } = Mode.List;
            public System.DateOnly Day { get; set; } = new(2026, 12, 13);
            public System.DateTime At { get; set; } = new(2026, 12, 13, 10, 30, 15, System.DateTimeKind.Utc);
            public System.DateTimeOffset Stamp { get; set; } = new(2026, 12, 13, 10, 30, 15, System.TimeSpan.FromHours(-5));
            public System.TimeOnly Time { get; set; } = new(10, 30, 15);
            public System.TimeSpan Span { get; set; } = System.TimeSpan.FromMinutes(90);
            public System.Guid Id { get; set; } = System.Guid.Parse("8b0c3f5e-0000-4000-8000-000000000001");
            public int? Selected { get; set; } = 3;
            public Mode? Chosen { get; set; }
            public string[] Tags { get; set; } = ["x", "y"];
            public System.Collections.Generic.List<int> Marked { get; set; } = [1, 2];
            public System.Collections.Generic.HashSet<System.Guid> Pinned { get; set; } = [System.Guid.Parse("8b0c3f5e-0000-4000-8000-000000000002")];
            public System.Collections.Generic.HashSet<string> Checked { get; } = ["SKU-1"];
            public System.Collections.Immutable.ImmutableArray<Mode> Modes { get; set; } = [Mode.Board];
            public Filters Filters { get; set; } = new();
        }
        """;

    private const string Members = "Text, Note, Tiny, Byte, Short, UShort, Page, UInt, Long, ULong, Float, Double, Money, Flag, Mode, Day, At, Stamp, Time, Span, Id, Selected, Chosen, Tags, Marked, Pinned, Checked, Modes";

    [Fact]
    [Trait("AC", "GENERATOR-412")]
    public void KeptMembersAreResolvedAgainstTheDataType()
    {
        var result = new GeneratorHarness()
            .Source(Models)
            .Xaml("Pages/Layout.axaml", "<a:Outlet />", "ShellModel", " a:Web.Keep=\"IsMenuOpen\"")
            .Xaml("Pages/board/Page.axaml", "<StackPanel DataContext=\"{Binding Filters}\" x:DataType=\"vm:Filters\" a:Web.Keep=\"Status, Search\" />", "BoardModel", $" a:Web.Keep=\"{Members}\"")
            .Xaml("Pages/plain/Page.axaml", "<TextBlock />", "ShellModel")
            .Run();
        var pages = result.Pages(out var assembly);
        var board = pages.Single(page => page.Route == "/board");
        var model = assembly.GetType("App.Models.BoardModel")!;

        Assert.Empty(result.Diagnostics);
        Assert.Empty(result.WarningsAsErrors());
        Assert.Equal(["0:IsMenuOpen"], pages.Single(page => page.Route == "/plain").Kept.Select(member => member.Slot.ToString(CultureInfo.InvariantCulture) + ":" + member.Path));
        Assert.Equal(
            ["0:IsMenuOpen", .. Members.Split(", ").Select(member => "1:" + member), "1:Filters.Status", "1:Filters.Search"],
            board.Kept.Select(member => member.Slot.ToString(CultureInfo.InvariantCulture) + ":" + member.Path));
        foreach (var member in board.Kept.Where(member => member.Slot == 1))
        {
            var source = Activator.CreateInstance(model)!;
            var target = Activator.CreateInstance(model)!;
            Assert.True(member.Write(target, member.Read(source)), member.Path);
            Assert.Equal(member.Read(source), member.Read(target));
        }

        var kept = board.Kept.ToDictionary(member => member.Path);
        var fresh = Activator.CreateInstance(model)!;
        Assert.Equal("2026-12-13T10:30:15.0000000Z", kept["At"].Read(fresh));
        Assert.Equal("List", kept["Mode"].Read(fresh));
        Assert.Equal("[\"x\",\"y\"]", kept["Tags"].Read(fresh));
        Assert.True(kept["Selected"].Write(fresh, null));
        Assert.Null(kept["Selected"].Read(fresh));
        Assert.True(kept["Modes"].Write(fresh, "[]"));
        Assert.Equal("[]", kept["Modes"].Read(fresh));
        Assert.True(kept["Checked"].Write(fresh, "[\"SKU-2\",\"SKU-3\"]"));
        Assert.Equal("[\"SKU-2\",\"SKU-3\"]", kept["Checked"].Read(fresh));
        Assert.False(kept["Page"].Write(fresh, "five"));
        Assert.False(kept["Mode"].Write(fresh, "Grid"));
        Assert.False(kept["Mode"].Write(fresh, "1"));
        Assert.False(kept["Flag"].Write(fresh, "yes"));
        Assert.False(kept["Marked"].Write(fresh, "[\"1\",\"x\"]"));
        Assert.False(kept["Marked"].Write(fresh, KeptValues.Join(Enumerable.Range(0, KeptValues.MaxItems + 1).Select(item => item.ToString(CultureInfo.InvariantCulture)))));
        Assert.True(kept["Marked"].Write(fresh, KeptValues.Join(Enumerable.Range(0, KeptValues.MaxItems).Select(item => item.ToString(CultureInfo.InvariantCulture)))));
    }

    [Fact]
    [Trait("AC", "GENERATOR-413")]
    public void AnUnknownKeptMemberIsABuildError()
    {
        var result = new GeneratorHarness()
            .Source(Models)
            .Xaml("Pages/board/Page.axaml", """
                <StackPanel>
                    <ItemsControl><ItemsControl.ItemTemplate><DataTemplate><TextBlock a:Web.Keep="Text" /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>
                    <StackPanel DataContext="{Binding $parent.Tag}" a:Web.Keep="Page" />
                </StackPanel>
                """, "BoardModel", " a:Web.Keep=\"Pages, Filters.Missing, Missing.Status\"")
            .Run();
        var errors = Errors(result, "AIOROS041");

        Assert.Equal(5, errors.Count);
        Assert.Contains(errors, error => error.Message.Contains("'Pages'", StringComparison.Ordinal) && error.Message.Contains("App.Models.BoardModel", StringComparison.Ordinal) && error.Line == 2);
        Assert.Contains(errors, error => error.Message.Contains("'Filters.Missing'", StringComparison.Ordinal) && error.Message.Contains("App.Models.Filters", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.Message.Contains("'Missing.Status'", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.Message.Contains("'Text'", StringComparison.Ordinal) && error.Message.Contains("template", StringComparison.Ordinal) && error.Line == 4);
        Assert.Contains(errors, error => error.Message.Contains("'Page'", StringComparison.Ordinal) && error.Message.Contains("data context", StringComparison.Ordinal) && error.Line == 5);
    }

    [Fact]
    [Trait("AC", "GENERATOR-414")]
    public void AReadOnlyKeptMemberIsABuildError()
    {
        var result = new GeneratorHarness()
            .Source("""
                namespace App.Models;
                public sealed class BoardModel
                {
                    public int Count { get; } = 1;
                    public string Name { get; init; } = "";
                    public int[] Fixed { get; } = [];
                }
                """)
            .Xaml("Pages/board/Page.axaml", "<TextBlock />", "BoardModel", " a:Web.Keep=\"Count, Name, Fixed\"")
            .Run();
        var errors = Errors(result, "AIOROS042");

        Assert.Equal(3, errors.Count);
        Assert.All(errors, error => Assert.Contains("cannot be set", error.Message, StringComparison.Ordinal));
        Assert.All(errors, error => Assert.Equal(2, error.Line));
    }

    [Fact]
    [Trait("AC", "GENERATOR-415")]
    public void AKeptMemberOfAnUnsupportedTypeIsABuildError()
    {
        var result = new GeneratorHarness()
            .Source("""
                namespace App.Models;
                public sealed record Row(string Name, System.Collections.Generic.Dictionary<string, int> Counts);
                public sealed class Plain { public string Name { get; set; } = ""; }
                public sealed class BoardModel
                {
                    public Row Selected { get; set; } = new("a", []);
                    public System.Collections.Generic.List<Row> Rows { get; set; } = [];
                    public Plain Other { get; set; } = new();
                    public System.Collections.Generic.Dictionary<string, int> Counts { get; set; } = [];
                }
                """)
            .Xaml("Pages/board/Page.axaml", "<TextBlock />", "BoardModel", " a:Web.Keep=\"Selected, Rows, Other, Counts\"")
            .Run();
        var errors = Errors(result, "AIOROS043");

        Assert.Equal(4, errors.Count);
        Assert.Contains(errors, error => error.Message.Contains("App.Models.Row'", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.Message.Contains("List<App.Models.Row>", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.Message.Contains("App.Models.Plain'", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.Message.Contains("Dictionary<string, int>", StringComparison.Ordinal));
        Assert.All(errors, error => Assert.Contains("DateOnly", error.Message, StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "GENERATOR-451")]
    public void AKeptMemberMayBeARecordOfKeptValuesOrACollectionOfRecords()
    {
        var result = new GeneratorHarness()
            .Source("""
                namespace App.Models;
                using System.Collections.Immutable;
                public enum Mode { Board, List }
                public sealed record Line(int Id, string Name, decimal Price, int? Gift, Mode Mode)
                {
                    public string Label => Name + " x" + Id;
                }
                public sealed class BoardModel
                {
                    public Line Picked { get; set; } = new(1, "Lamp, \"ember\"", 12.5m, null, Mode.List);
                    public Line? Maybe { get; set; }
                    public ImmutableList<Line> Cart { get; set; } = [new(2, "Kettle", 30m, 4, Mode.Board), new(3, "Mug", 8.25m, null, Mode.List)];
                    public System.Collections.Generic.List<Line> Saved { get; set; } = [];
                    public ImmutableList<int> Seen { get; set; } = [4, 5];
                }
                """)
            .Xaml("Pages/board/Page.axaml", "<TextBlock />", "BoardModel", " a:Web.Keep=\"Picked, Maybe, Cart, Saved, Seen\"")
            .Run();
        var board = result.Pages(out var assembly).Single(page => page.Route == "/board");
        var model = assembly.GetType("App.Models.BoardModel")!;
        var kept = board.Kept.ToDictionary(member => member.Path);

        Assert.Empty(result.Diagnostics);
        Assert.Empty(result.WarningsAsErrors());
        foreach (var member in board.Kept)
        {
            var source = Activator.CreateInstance(model)!;
            var target = Activator.CreateInstance(model)!;
            Assert.True(member.Write(target, member.Read(source)), member.Path);
            Assert.Equal(member.Read(source), member.Read(target));
        }

        var fresh = Activator.CreateInstance(model)!;
        Assert.Equal("[\"1\",\"Lamp, \\u0022ember\\u0022\",\"12.5\",null,\"List\"]", kept["Picked"].Read(fresh));
        Assert.Null(kept["Maybe"].Read(fresh));
        Assert.Equal(KeptValues.Join(["[\"2\",\"Kettle\",\"30\",\"4\",\"Board\"]", "[\"3\",\"Mug\",\"8.25\",null,\"List\"]"]), kept["Cart"].Read(fresh));
        Assert.True(kept["Saved"].Write(fresh, kept["Cart"].Read(fresh)));
        Assert.Equal(kept["Cart"].Read(fresh), kept["Saved"].Read(fresh));
        Assert.True(kept["Cart"].Write(fresh, "[]"));
        Assert.Equal("[]", kept["Cart"].Read(fresh));
        Assert.False(kept["Picked"].Write(fresh, "[\"1\",\"Lamp\"]"));
        Assert.False(kept["Picked"].Write(fresh, "[\"one\",\"Lamp\",\"1\",null,\"List\"]"));
        Assert.False(kept["Cart"].Write(fresh, KeptValues.Join(["[\"2\",\"Kettle\",\"30\",\"4\",\"Grid\"]"])));
    }

    [Fact]
    [Trait("AC", "GENERATOR-416")]
    public void PageStateCarriedThroughWebStateIsABuildError()
    {
        var result = new GeneratorHarness()
            .Source("""
                namespace App.Models;
                public sealed class BoardModel
                {
                    public string WebState { get; set; } = "";
                    public string Name { get; set; } = "";
                }
                """)
            .Source("""
                namespace App.Shared;
                public static class ViewState
                {
                    public static readonly object StateProperty = new();
                }
                """)
            .Xaml("Pages/board/Page.axaml", """
                <StackPanel xmlns:s="using:App.Shared">
                    <StackPanel s:ViewState.State="{Binding WebState, Mode=TwoWay}" a:Web.State="ViewState.State" />
                    <StackPanel s:ViewState.State="kept" a:Web.State="ViewState.State" />
                    <TextBox Text="{Binding Name}" a:Web.State="CaretIndex" />
                    <TextBox Text="{Binding Mode=TwoWay, Path=WebState}" a:Web.State="Text" />
                    <TextBox Text="{ReflectionBinding WebState, Mode=TwoWay}" a:Web.State="Text" />
                    <TextBox IsVisible="False" Text="{Binding WebState}" a:Web.State="Text" />
                    <TextBox a:Web.State="Text">
                        <TextBox.Text>
                            <Binding Path="WebState" Mode="TwoWay" />
                        </TextBox.Text>
                    </TextBox>
                    <StackPanel.Styles>
                        <Style Selector="TextBox.kept">
                            <Setter Property="a:Web.State" Value="Text" />
                            <Setter Property="Text" Value="{Binding WebState}" />
                        </Style>
                    </StackPanel.Styles>
                </StackPanel>
                """, "BoardModel")
            .Run();
        var errors = Errors(result, "AIOROS040");

        Assert.Equal([4, 5, 7, 8, 9, 10, 17], errors.Select(error => error.Line));
        Assert.All(errors, error => Assert.Contains("a:Web.Keep=\"Category, Page, SelectedSku\"", error.Message, StringComparison.Ordinal));
        Assert.All(errors, error => Assert.Contains("delete the hand-written state property, the attached property and their round-trip tests", error.Message, StringComparison.Ordinal));
        Assert.All(errors.Where((_, index) => index != 1), error => Assert.Contains("a property it binds to its view model", error.Message, StringComparison.Ordinal));
        Assert.Contains("an attached property of this app", errors[1].Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "GENERATOR-452")]
    public void ACommandThatChangesACollectionItsPageShowsAndDoesNotKeepIsReported()
    {
        const string Board = """
            namespace App.Models
            {
            using System.Collections.ObjectModel;
            public sealed record Row(string Path);
            public sealed class BoardModel
            {
                public ObservableCollection<Row> Tabs { get; } = [];
                public System.Collections.Generic.List<int> Marked { get; set; } = [];
                public System.Collections.Generic.List<int> Log { get; } = [];
                public System.Threading.Tasks.Task OpenAsync(string path) { Tabs.Add(new Row(path)); return System.Threading.Tasks.Task.CompletedTask; }
                public void Close(Row row) => this.Tabs.Remove(row);
                public void Mark() => Marked.Add(1);
                public void Note() => Log.Add(1);
            }
            }
            """;
        const string Body = """
            <StackPanel>
                <ItemsControl ItemsSource="{Binding Tabs}" /><TextBlock Text="{Binding Marked.Count}" />
                <Button Command="{Binding OpenAsync}" /><Button Command="{Binding Close}" /><Button Command="{Binding Mark}" /><Button Command="{Binding Note}" />
            </StackPanel>
            """;
        var result = new GeneratorHarness()
            .Source(Board, "Models/BoardModel.cs")
            .Xaml("Pages/board/Page.axaml", Body, "BoardModel", " a:Web.Keep=\"Marked\"")
            .Run();
        var live = new GeneratorHarness()
            .Source(Board, "Models/BoardModel.cs")
            .Xaml("Pages/board/Page.axaml", Body, "BoardModel", " a:Web.Keep=\"Marked\" a:Web.Live=\"True\"")
            .Run();
        var warnings = result.Diagnostics.Where(diagnostic => diagnostic.Id == "AIOROS070").OrderBy(diagnostic => diagnostic.Location.GetLineSpan().StartLinePosition.Line).ToList();

        Assert.Equal(2, warnings.Count);
        Assert.All(warnings, warning => Assert.Equal(DiagnosticSeverity.Warning, warning.Severity));
        Assert.Contains("'OpenAsync' changes 'Tabs' (Tabs.Add)", warnings[0].GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Contains("'Close' changes 'Tabs' (Tabs.Remove)", warnings[1].GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.All(warnings, warning => Assert.Contains("a:Web.Keep", warning.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal));
        Assert.Equal(9, warnings[0].Location.GetLineSpan().StartLinePosition.Line);
        Assert.DoesNotContain(live.Diagnostics, diagnostic => diagnostic.Id == "AIOROS070");
    }

    [Fact]
    [Trait("AC", "GENERATOR-417")]
    public void ACommandsStateThePageDoesNotKeepIsReported()
    {
        const string Toolkit = """
            namespace CommunityToolkit.Mvvm.Input
            {
                [System.AttributeUsage(System.AttributeTargets.Method)]
                public sealed class RelayCommandAttribute : System.Attribute { }
            }
            """;
        const string Board = """
            namespace App.Models
            {
            using CommunityToolkit.Mvvm.Input;
            public sealed class BoardModel
            {
                public int Page { get; set; } = 1;
                public bool IsSheetOpen { get; set; }
                public string Query { get; set; } = "";
                public bool Hidden { get; set; }
                public string Message { get; set; } = "";
                [RelayCommand] private void Next() => Page++;
                [RelayCommand] private void OpenSheet() => IsSheetOpen = true;
                [RelayCommand] private void Clear() => Query = "";
                [RelayCommand] private void Hide() => Hidden = true;
                [RelayCommand] private void Save() => Message = "Saved";
            }
            }
            """;
        const string Body = """
            <StackPanel>
                <TextBlock Text="{Binding Page}" /><Border IsVisible="{Binding IsSheetOpen}" /><TextBox Text="{Binding Query}" /><TextBlock Text="{Binding Message}" />
                <Button Command="{Binding NextCommand}" /><Button Command="{Binding OpenSheetCommand}" /><Button Command="{Binding ClearCommand}" /><Button Command="{Binding HideCommand}" /><Button Command="{Binding SaveCommand}" />
            </StackPanel>
            """;
        var result = new GeneratorHarness()
            .Source(Toolkit)
            .Source(Board, "Models/BoardModel.cs")
            .Xaml("Pages/board/Page.axaml", Body, "BoardModel", " a:Web.Keep=\"IsSheetOpen\"")
            .Run();
        var compiled = new GeneratorHarness()
            .Library("Models", Toolkit + "\n" + Board)
            .Xaml("Pages/board/Page.axaml", Body, "BoardModel")
            .Run();
        var warnings = result.Diagnostics.Where(diagnostic => diagnostic.Id == "AIOROS044").ToList();

        var warning = Assert.Single(warnings);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Contains("'Next' sets 'Page'", warning.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Contains("a:Web.Keep=\"Page\"", warning.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Equal("/app/Models/BoardModel.cs", warning.Location.GetLineSpan().Path);
        Assert.DoesNotContain(compiled.Diagnostics, diagnostic => diagnostic.Id == "AIOROS044");
    }

    private const string ObservableToolkits = """
        namespace CommunityToolkit.Mvvm.ComponentModel
        {
            [System.AttributeUsage(System.AttributeTargets.Field | System.AttributeTargets.Property)]
            public sealed class ObservablePropertyAttribute : System.Attribute { }
        }

        namespace CommunityToolkit.Mvvm.Input
        {
            [System.AttributeUsage(System.AttributeTargets.Method)]
            public sealed class RelayCommandAttribute : System.Attribute { }
        }

        namespace ReactiveUI.SourceGenerators
        {
            public enum AccessModifier { Public, Protected, Internal, Private, InternalProtected, PrivateProtected, Init }

            [System.AttributeUsage(System.AttributeTargets.Field)]
            public sealed class ReactiveAttribute : System.Attribute { public AccessModifier SetModifier { get; set; } }
        }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-440")]
    public void AKeptMemberMayBeThePropertyOfAnObservableField()
    {
        const string Model = """
            namespace App.Models;
            using CommunityToolkit.Mvvm.ComponentModel;
            using ReactiveUI.SourceGenerators;
            public sealed record Row(string Name, System.Collections.Generic.Dictionary<string, int> Counts);
            public sealed partial class SystemModel
            {
                [ObservableProperty] private string _selectedName = "Earth";
                [ObservableProperty] private bool m_zoomed;
                [ObservableProperty] private int count = 2;
                [Reactive(SetModifier = AccessModifier.Private)] private int _locked;
                [ObservableProperty] private Row _row = new("a", []);
            }
            """;
        const string Generated = """
            namespace App.Models;
            public sealed partial class SystemModel
            {
                public string SelectedName { get => _selectedName; set => _selectedName = value; }
                public bool Zoomed { get => m_zoomed; set => m_zoomed = value; }
                public int Count { get => count; set => count = value; }
                public int Locked { get => _locked; private set => _locked = value; }
                public Row Row { get => _row; set => _row = value; }
            }
            """;
        var kept = new GeneratorHarness()
            .Source(ObservableToolkits)
            .Source(Model)
            .Generated(Generated)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "SystemModel", " a:Web.Keep=\"SelectedName, Zoomed, Count\"")
            .Run();
        var rejected = new GeneratorHarness()
            .Source(ObservableToolkits)
            .Source(Model)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "SystemModel", " a:Web.Keep=\"Locked, _selectedName, Row\"")
            .Run();
        var page = kept.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.SystemModel")!;
        var source = Activator.CreateInstance(model)!;
        model.GetProperty("SelectedName")!.SetValue(source, "Mars");
        model.GetProperty("Zoomed")!.SetValue(source, true);
        model.GetProperty("Count")!.SetValue(source, 7);
        var target = Activator.CreateInstance(model)!;

        Assert.Empty(kept.Diagnostics);
        Assert.Equal(["SelectedName", "Zoomed", "Count"], page.Kept.Select(member => member.Path));
        Assert.All(page.Kept, member => Assert.True(member.Write(target, member.Read(source)), member.Path));
        Assert.Equal(("Mars", true, 7), ((string)model.GetProperty("SelectedName")!.GetValue(target)!, (bool)model.GetProperty("Zoomed")!.GetValue(target)!, (int)model.GetProperty("Count")!.GetValue(target)!));
        Assert.Single(Errors(rejected, "AIOROS042"), error => error.Message.Contains("'Locked'", StringComparison.Ordinal));
        Assert.Single(Errors(rejected, "AIOROS041"), error => error.Message.Contains("'_selectedName'", StringComparison.Ordinal) && error.Message.Contains("App.Models.SystemModel", StringComparison.Ordinal));
        Assert.Single(Errors(rejected, "AIOROS043"), error => error.Message.Contains("App.Models.Row'", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "GENERATOR-441")]
    public void ACommandsUnkeptStateOnAnObservableFieldsPropertyIsReported()
    {
        const string Board = """
            namespace App.Models
            {
            using CommunityToolkit.Mvvm.ComponentModel;
            using CommunityToolkit.Mvvm.Input;
            public sealed partial class BoardModel
            {
                [ObservableProperty] private int _page = 1;
                [ObservableProperty] private bool _isSheetOpen;
                [RelayCommand] private void Next() => Page++;
                [RelayCommand] private void OpenSheet() => IsSheetOpen = true;
            }
            }
            """;
        var result = new GeneratorHarness()
            .Source(ObservableToolkits)
            .Source(Board, "Models/BoardModel.cs")
            .Xaml("Pages/board/Page.axaml", """
                <StackPanel>
                    <TextBlock Text="{Binding Page}" /><Border IsVisible="{Binding IsSheetOpen}" />
                    <Button Command="{Binding NextCommand}" /><Button Command="{Binding OpenSheetCommand}" />
                </StackPanel>
                """, "BoardModel", " a:Web.Keep=\"IsSheetOpen\"")
            .Run();

        var warning = Assert.Single(result.Diagnostics, diagnostic => diagnostic.Id == "AIOROS044");
        Assert.Contains("'Next' sets 'Page'", warning.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Contains("a:Web.Keep=\"Page\"", warning.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Equal("/app/Models/BoardModel.cs", warning.Location.GetLineSpan().Path);
    }

    private static List<(string Message, int Line)> Errors(GeneratorResult result, string id) =>
        [.. result.Diagnostics.Where(diagnostic => diagnostic.Id == id)
            .Select(diagnostic => (diagnostic.GetMessage(CultureInfo.InvariantCulture), diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1))
            .OrderBy(error => error.Item2)];
}
