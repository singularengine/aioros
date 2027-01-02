using Aioros.Avalonia.Tests.Hosting;

namespace Aioros.Avalonia.Tests.Conformance;

/// <summary>Calendars and date and time pickers compared with Avalonia's render, their native fields' text within the shipped limits: centered tables, themes based on Fluent's, heights, widths and padding.</summary>
public sealed class DateCaseTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "RANGES-185")]
    public Task ACalendarsTableIsCenteredOverASlotNarrowerThanItAsync() =>
        CaseHolds.HoldsAsync(fixture, [
            """{"control":"Calendar","parent":"grid","width":390,"content":"short","source":"style","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Left","VerticalAlignment=Top","Margin=10,4","ClipToBounds=True"]}""",
            """{"control":"Calendar","parent":"stack-v","width":390,"content":"short","source":"bound","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Stretch","VerticalAlignment=Bottom","Margin=10,4","ClipToBounds=True"]}""",
            """{"control":"Calendar","parent":"dock","width":390,"content":"short","source":"bound","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Center","VerticalAlignment=Stretch","Margin=10,4","ClipToBounds=False"]}""",
            """{"control":"Calendar","parent":"scroll","width":390,"content":"short","source":"query","sets":["HorizontalAlignment=Stretch","VerticalAlignment=Bottom","ClipToBounds=False"]}""",
            """{"control":"Calendar","parent":"border","width":1600,"content":"short","source":"bound","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Center","VerticalAlignment=Top","Margin=10,4","ClipToBounds=False"]}""",
            """{"control":"Calendar","parent":"grid-auto","width":390,"content":"short","source":"query","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Stretch","VerticalAlignment=Top","Margin=10,4","ClipToBounds=False"]}""",
        ]);

    [Fact]
    [Trait("AC", "RANGES-186")]
    public Task ACalendarThemeBasedOnFluentsKeepsFluentsLayoutAsync() =>
        CaseHolds.HoldsWithinLimitsAsync(fixture, [
            """{"control":"Calendar","parent":"stack-left-max","width":1600,"content":"short","source":"theme","sets":["VerticalAlignment=Top","Margin=10,4","ClipToBounds=True"]}""",
            """{"control":"Calendar","parent":"wrap","width":1600,"content":"short","source":"theme","sets":["VerticalAlignment=Bottom","ClipToBounds=False"]}""",
            """{"control":"Calendar","parent":"canvas","width":1600,"content":"short","source":"theme","sets":["HorizontalAlignment=Right","VerticalAlignment=Stretch"]}""",
            """{"control":"CalendarDatePicker","parent":"stack-left-max","width":1600,"content":"short","source":"theme","sets":["VerticalAlignment=Top","Margin=10,4","ClipToBounds=True"]}""",
            """{"control":"CalendarDatePicker","parent":"wrap","width":1600,"content":"short","source":"theme","sets":["VerticalAlignment=Bottom","ClipToBounds=False","Padding=14,6"]}""",
            """{"control":"CalendarDatePicker","parent":"canvas","width":1600,"content":"short","source":"theme","sets":["HorizontalAlignment=Right","VerticalAlignment=Stretch"]}""",
        ]);

    [Fact]
    [Trait("AC", "RANGES-187")]
    public Task APickersHeightFollowsItsMinimumAndMaximumHeightsAsync() =>
        CaseHolds.HoldsWithinLimitsAsync(fixture, [
            """{"control":"DatePicker","parent":"grid","width":390,"content":"short","source":"style","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Left","VerticalAlignment=Top","Margin=10,4","ClipToBounds=True"]}""",
            """{"control":"DatePicker","parent":"grid","width":390,"content":"short","source":"bound","sets":["Height=40","MaxWidth=90","MaxHeight=24","HorizontalAlignment=Right","VerticalAlignment=Bottom","ClipToBounds=False"]}""",
            """{"control":"DatePicker","parent":"grid-auto","width":1600,"content":"short","source":"style","sets":["MaxWidth=90","MinHeight=70","HorizontalAlignment=Stretch","VerticalAlignment=Top","ClipToBounds=True"]}""",
            """{"control":"TimePicker","parent":"grid-auto","width":390,"content":"short","source":"theme","sets":["MaxWidth=90","MaxHeight=24","HorizontalAlignment=Center","VerticalAlignment=Center"]}""",
            """{"control":"TimePicker","parent":"stack-v","width":1600,"content":"short","source":"theme","sets":["Height=40","MinWidth=260","MaxHeight=24","HorizontalAlignment=Left","VerticalAlignment=Center","ClipToBounds=True"]}""",
            """{"control":"TimePicker","parent":"stack-h","width":390,"content":"short","source":"query","sets":["Width=150","Height=40","MinWidth=260","MaxWidth=90","MinHeight=70","MaxHeight=24","HorizontalAlignment=Stretch","VerticalAlignment=Bottom","Margin=10,4","ClipToBounds=False"]}""",
            """{"control":"CalendarDatePicker","parent":"viewbox","width":1600,"content":"short","source":"local","sets":["Width=150","MinWidth=260","MinHeight=70","HorizontalAlignment=Stretch","Margin=10,4","ClipToBounds=True","Padding=14,6"]}""",
        ]);

    [Fact]
    [Trait("AC", "RANGES-188")]
    public Task AStretchedDateOrTimePickerInAWrapPanelKeepsItsOwnWidthAsync() =>
        CaseHolds.HoldsWithinLimitsAsync(fixture, [
            """{"control":"DatePicker","parent":"wrap","width":1600,"content":"short","source":"local","sets":["HorizontalAlignment=Stretch","ClipToBounds=True"]}""",
            """{"control":"TimePicker","parent":"wrap","width":1600,"content":"short","source":"local","sets":["HorizontalAlignment=Stretch","ClipToBounds=True"]}""",
        ]);

    [Fact]
    [Trait("AC", "RANGES-189")]
    public Task ACalendarDatePickersPaddingInsetsItsTextAsync() =>
        CaseHolds.HoldsWithinLimitsAsync(fixture, [
            """{"control":"CalendarDatePicker","parent":"grid-auto","width":1600,"content":"short","source":"bound","sets":["Width=150","MinHeight=70","HorizontalAlignment=Left","VerticalAlignment=Bottom","Margin=10,4","Padding=14,6"]}""",
            """{"control":"CalendarDatePicker","parent":"stack-v","width":390,"content":"short","source":"style","sets":["Width=150","HorizontalAlignment=Right","VerticalAlignment=Top","Margin=10,4","Padding=14,6"]}""",
            """{"control":"CalendarDatePicker","parent":"stack-left-max","width":1600,"content":"short","source":"local","sets":["HorizontalAlignment=Left","VerticalAlignment=Stretch","Padding=14,6"]}""",
            """{"control":"CalendarDatePicker","parent":"dock","width":1600,"content":"short","source":"style","sets":["VerticalAlignment=Bottom","ClipToBounds=False","Padding=14,6"]}""",
            """{"control":"CalendarDatePicker","parent":"canvas","width":1600,"content":"short","source":"local","sets":["HorizontalAlignment=Stretch","ClipToBounds=True","Padding=14,6"]}""",
            """{"control":"CalendarDatePicker","parent":"grid","width":390,"content":"short","source":"bound","sets":["Height=40","MaxWidth=90","MaxHeight=24","HorizontalAlignment=Right","VerticalAlignment=Bottom","ClipToBounds=False","Padding=14,6"]}""",
        ]);

    [Fact]
    [Trait("AC", "RANGES-191")]
    public Task ACalendarDatePickerDrawsFluentsCalendarGlyphWithTodaysDayAsync() =>
        CaseHolds.HoldsWithinLimitsAsync(fixture, [
            """{"control":"CalendarDatePicker","parent":"grid","width":1600,"content":"short","source":"local","sets":["HorizontalAlignment=Left","VerticalAlignment=Top"]}""",
            """{"control":"CalendarDatePicker","parent":"grid-auto","width":1600,"content":"short","source":"bound","sets":["Width=150","MinHeight=70","HorizontalAlignment=Left","VerticalAlignment=Bottom","Margin=10,4","Padding=14,6"]}""",
            """{"control":"CalendarDatePicker","parent":"stack-v","width":390,"content":"short","source":"style","sets":["HorizontalAlignment=Stretch","Padding=14,6"]}""",
            """{"control":"CalendarDatePicker","parent":"viewbox","width":1600,"content":"short","source":"local","sets":["ClipToBounds=False","Padding=14,6"]}""",
        ]);
}
