using System.Text.Json;
using Aioros.Avalonia.Tests.Hosting;

namespace Aioros.Avalonia.Tests.Conformance;

/// <summary>Images compared with Avalonia's render: the room an image is measured and arranged in, and how its bitmap is fitted there.</summary>
public sealed class ImageCaseTests(EngineFixture fixture)
{
    private static readonly string[] Stretches = ["None", "Fill", "Uniform", "UniformToFill"];

    private static readonly string[] Directions = ["Both", "DownOnly", "UpOnly"];

    private static readonly (string Parent, int Width, string[] Sets)[] Places =
    [
        ("grid", 1600, []),
        ("border", 390, ["HorizontalAlignment=Left", "VerticalAlignment=Top"]),
        ("grid-auto", 390, ["MaxWidth=90", "MaxHeight=24"]),
        ("grid", 390, ["Width=30", "Height=10"]),
    ];

    [Fact]
    [Trait("AC", "MEDIA-292")]
    public Task AnImageTakesTheRoomAvaloniaMeasuresAndArrangesItInAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"Image","parent":"grid","width":1600}""",
            """{"control":"Image","parent":"grid","width":1600,"sets":["Width=150","MinWidth=260","MinHeight=70","HorizontalAlignment=Center","VerticalAlignment=Center"]}""",
            """{"control":"Image","parent":"stack-v","width":390,"sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","Margin=10,4"]}""",
            """{"control":"Image","parent":"grid-auto","width":1600,"sets":["MaxWidth=90","MaxHeight=24"]}""",
            """{"control":"Image","parent":"canvas","width":1600}""",
            """{"control":"Image","parent":"stack-v","width":1600}""",
            """{"control":"Image","parent":"stack-h","width":390}""",
            """{"control":"Image","parent":"wrap","width":390}""",
            """{"control":"Image","parent":"dock","width":390}""",
            """{"control":"Image","parent":"scroll","width":390,"sets":["MaxHeight=24"]}""",
            """{"control":"Image","parent":"viewbox","width":390}""",
            """{"control":"Image","parent":"stack-left-max","width":1600}""",
        ]);

    [Fact]
    [Trait("AC", "MEDIA-293")]
    public Task EveryStretchAndStretchDirectionFitsTheBitmapAsAvaloniaDoesAsync() =>
        CaseHolds.HoldsAsync(fixture,
            from stretch in Stretches
            from direction in Directions
            from place in Places
            select JsonSerializer.Serialize(new
            {
                control = "Image",
                parent = place.Parent,
                width = place.Width,
                sets = place.Sets,
                xaml = $"<Image{{a}} Stretch=\"{stretch}\" StretchDirection=\"{direction}\" Source=\"avares://Aioros.Avalonia.Tests/Assets/halves.png\" />",
            }));
}
