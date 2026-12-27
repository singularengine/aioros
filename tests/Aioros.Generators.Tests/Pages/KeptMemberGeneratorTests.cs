using System.Globalization;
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
        Assert.All(errors, error => Assert.Contains("already travels across web posts in its snapshot", error.Message, StringComparison.Ordinal));
        Assert.All(errors, error => Assert.Contains("delete the hand-written state property, the attached property and their round-trip tests", error.Message, StringComparison.Ordinal));
        Assert.All(errors.Where((_, index) => index != 1), error => Assert.Contains("a property it binds to its view model", error.Message, StringComparison.Ordinal));
        Assert.Contains("an attached property of this app", errors[1].Message, StringComparison.Ordinal);
    }

    private static List<(string Message, int Line)> Errors(GeneratorResult result, string id) =>
        [.. result.Diagnostics.Where(diagnostic => diagnostic.Id == id)
            .Select(diagnostic => (diagnostic.GetMessage(CultureInfo.InvariantCulture), diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1))
            .OrderBy(error => error.Item2)];
}
