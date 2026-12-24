using System.Globalization;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Tests.Pages;

public sealed class UnidentifiedListGeneratorTests
{
    private const string Sources = """
        namespace Avalonia.Controls
        {
            public class Control { }
            public class ItemsControl : Control { }
            public class ListBox : ItemsControl { }
            public class StackPanel : Control { }
            public class TextBlock : Control { }
            public class Button : Control { }
            public class CheckBox : Button { }
            public class TextBox : Control { }
        }
        namespace Shop.Models
        {
            public sealed class Line { public string Name { get; set; } = ""; }
            public sealed class Keyed { public int Id { get; set; } }
            public class Entity { public System.Guid Id { get; set; } }
            public sealed class Order : Entity { }
            public enum Size { Small, Large }
        }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-443")]
    public void AListWithFieldsInItsItemsAndNoIdentityIsReported()
    {
        var result = new GeneratorHarness()
            .Source(Sources)
            .Xaml("Pages/Page.axaml", """
                <StackPanel xmlns:m="using:Shop.Models">
                    <ItemsControl ItemsSource="{Binding Lines}">
                        <ItemsControl.ItemTemplate><DataTemplate x:DataType="m:Line"><StackPanel><TextBlock Text="{Binding Name}" /><Button Content="Remove" /></StackPanel></DataTemplate></ItemsControl.ItemTemplate>
                    </ItemsControl>
                    <ListBox ItemsSource="{Binding Path=Notes}">
                        <ListBox.ItemTemplate><DataTemplate x:DataType="m:Line"><CheckBox /></DataTemplate></ListBox.ItemTemplate>
                    </ListBox>
                    <ItemsControl ItemsSource="{Binding Lines}">
                        <ItemsControl.ItemTemplate><DataTemplate x:DataType="m:Line"><TextBlock Text="{Binding Name}" /></DataTemplate></ItemsControl.ItemTemplate>
                    </ItemsControl>
                    <ItemsControl ItemsSource="{Binding Lines}" a:Web.ItemKey="Name">
                        <ItemsControl.ItemTemplate><DataTemplate x:DataType="m:Line"><TextBox /></DataTemplate></ItemsControl.ItemTemplate>
                    </ItemsControl>
                    <ItemsControl ItemsSource="{Binding Keyed}">
                        <ItemsControl.ItemTemplate><DataTemplate x:DataType="m:Keyed"><Button /></DataTemplate></ItemsControl.ItemTemplate>
                    </ItemsControl>
                    <ItemsControl ItemsSource="{Binding Orders}">
                        <ItemsControl.ItemTemplate><DataTemplate x:DataType="m:Order"><Button /></DataTemplate></ItemsControl.ItemTemplate>
                    </ItemsControl>
                    <ItemsControl ItemsSource="{Binding Sizes}">
                        <ItemsControl.ItemTemplate><DataTemplate x:DataType="m:Size"><Button /></DataTemplate></ItemsControl.ItemTemplate>
                    </ItemsControl>
                </StackPanel>
                """)
            .Run();
        var warnings = result.Diagnostics.Where(diagnostic => diagnostic.Id == "AIOROS033")
            .Select(diagnostic => (Message: diagnostic.GetMessage(CultureInfo.InvariantCulture), diagnostic.Severity, Line: diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1, File: diagnostic.Location.GetLineSpan().Path))
            .OrderBy(warning => warning.Line)
            .ToList();

        Assert.Equal([4, 7], warnings.Select(warning => warning.Line));
        Assert.All(warnings, warning => Assert.Equal(DiagnosticSeverity.Warning, warning.Severity));
        Assert.All(warnings, warning => Assert.EndsWith("Page.axaml", warning.File, StringComparison.Ordinal));
        Assert.Contains("The list bound to 'Lines' has fields or buttons in its items and its items ('Line') have no identity", warnings[0].Message, StringComparison.Ordinal);
        Assert.Contains("give 'Line' an Id property or set a:Web.ItemKey on the list", warnings[0].Message, StringComparison.Ordinal);
        Assert.Contains("'Notes'", warnings[1].Message, StringComparison.Ordinal);
    }
}
