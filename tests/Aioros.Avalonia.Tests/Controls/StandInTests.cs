using System.Reflection;
using Aioros.Avalonia.Plans;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls.Shapes;
using Avalonia.Media;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class StandInTests(EngineFixture fixture)
{
    private static string Traces(string type) => $$"""
        <ItemsControl ItemsSource="{Binding Traces}">
          <ItemsControl.ItemTemplate>
            <DataTemplate x:DataType="m:{{type}}">
              <StackPanel>
                <TextBlock Text="{Binding Name}" />
                <Canvas Width="40" Height="20"><Polyline Points="{Binding Line}" Stroke="Red" /></Canvas>
              </StackPanel>
            </DataTemplate>
          </ItemsControl.ItemTemplate>
        </ItemsControl>
        """;

    [Fact]
    [Trait("AC", "ENGINE-1010")]
    public async Task AnEmptyListWhoseItemsTakeAListInterfaceLearnsItsTemplateAsync()
    {
        var page = await fixture.PlansLikeAvaloniaAsync(Traces(nameof(LoadTrace)), new LoadBoard(), new LoadBoard { Traces = [new LoadTrace("CPU", [new Point(0, 10), new Point(40, 2)])] });

        Assert.True(page.Reusable, page.Failure);
    }

    [Fact]
    [Trait("AC", "ENGINE-1011")]
    public async Task AStandInTheTemplateCannotLayOutNamesTheCauseAsync()
    {
        var page = await fixture.CompileAsync(Traces(nameof(RawTrace)), new RawBoard());

        Assert.False(page.Reusable);
        Assert.Contains("the ItemsControl is empty as the page is compiled, so the plan lays it out with a stand-in RawTrace made of empty values to learn its item template, and that layout threw ArgumentNullException in Polyline.CreateDefiningGeometry (Value cannot be null. (Parameter 'collection'))", page.Failure, StringComparison.Ordinal);
        Assert.DoesNotContain("<polyline", EngineFixture.Body(page, new RawBoard()), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "ENGINE-1012")]
    public void TheMethodAFailureNamesDoesNotDependOnTheJit()
    {
        var error = Refused();
        MethodBase[] plumbing = [Constructor(typeof(List<Point>), typeof(IEnumerable<Point>)), Constructor(typeof(AvaloniaList<Point>), typeof(IEnumerable<Point>))];
        MethodBase[] control = [Method(typeof(Polyline), "CreateDefiningGeometry"), Method(typeof(global::Avalonia.Controls.Shapes.Shape), "MeasureOverride")];
        MethodBase[] geometry = [Constructor(typeof(Points), typeof(IEnumerable<Point>)), Constructor(typeof(PolylineGeometry), typeof(IEnumerable<Point>), typeof(bool), typeof(FillRule))];

        string[] named =
        [
            PlanCompileException.Thrown(error, [.. plumbing, .. geometry, .. control]),
            PlanCompileException.Thrown(error, [plumbing[0], .. control]),
            PlanCompileException.Thrown(error, plumbing),
            PlanCompileException.Thrown(error, [plumbing[0]]),
        ];

        Assert.Equal(
            [
                "ArgumentNullException in Polyline.CreateDefiningGeometry (Value cannot be null. (Parameter 'collection'))",
                "ArgumentNullException in Polyline.CreateDefiningGeometry (Value cannot be null. (Parameter 'collection'))",
                "ArgumentNullException in AvaloniaList`1..ctor (Value cannot be null. (Parameter 'collection'))",
                "ArgumentNullException in ArgumentNullException.Throw (Value cannot be null. (Parameter 'collection'))",
            ],
            named);
    }

    private static ConstructorInfo Constructor(Type type, params Type[] parameters) =>
        type.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, parameters) ?? throw new MissingMethodException(type.Name, ".ctor");

    private static MethodInfo Method(Type type, string name) =>
        type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).First(method => method.Name == name);

    private static ArgumentNullException Refused(IEnumerable<Point>? collection = null)
    {
        try
        {
            ArgumentNullException.ThrowIfNull(collection);
            throw new InvalidOperationException();
        }
        catch (ArgumentNullException error)
        {
            return error;
        }
    }
}
