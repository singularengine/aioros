using Aioros.Avalonia.Tests.Hosting;

namespace Aioros.Avalonia.Tests.Conformance;

/// <summary>Content placement compared with Avalonia's render: a presenter's text by its content alignment, a layout transform control's size, and a stretched control under a bound maximum height.</summary>
public sealed class PlacementCaseTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "LAYOUT-316")]
    public Task AContentPresenterPlacesItsTextByItsContentAlignmentAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"HeaderedContentControl","parent":"grid","width":390,"content":"short","source":"bound","sets":["HorizontalContentAlignment=Right"]}""",
            """{"control":"HeaderedContentControl","parent":"grid-auto","width":390,"content":"long","source":"local","sets":["HorizontalContentAlignment=Center"]}""",
            """{"control":"ContentControl","parent":"grid","width":390,"content":"short","source":"query","sets":["HorizontalContentAlignment=Right"]}""",
        ]);

    [Fact]
    [Trait("AC", "LAYOUT-317")]
    public Task ALayoutTransformControlTakesItsOwnSizeWithinItsLimitsAndItsRoomAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"LayoutTransformControl","parent":"grid-auto","width":1600,"content":"short","source":"local","sets":["Width=150"]}""",
            """{"control":"LayoutTransformControl","parent":"stack-v","width":1600,"content":"long","source":"style","sets":["Height=40"]}""",
            """{"control":"LayoutTransformControl","parent":"canvas","width":1600,"content":"long","source":"style","sets":["Width=150"]}""",
            """{"control":"LayoutTransformControl","parent":"stack-v","width":390,"content":"long","source":"local"}""",
        ]);

    [Fact]
    [Trait("AC", "LAYOUT-318")]
    public Task AStretchedControlHeldBelowItsSlotByABoundMaximumHeightIsCenteredInItAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"HeaderedContentControl","parent":"dock","width":1600,"content":"long","source":"bound","sets":["MaxHeight=24"]}""",
            """{"control":"ContentControl","parent":"grid","width":1600,"content":"long","source":"bound","sets":["MaxHeight=24"]}""",
        ]);
}
