using Aioros.Avalonia.Tests.Controls;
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

    [Fact]
    [Trait("AC", "RANGES-192")]
    public async Task ARightToLeftCalendarDatePickerMirrorsItsGlyphAndItsDateAsync()
    {
        const string Body = """
            <StackPanel Margin="10" Spacing="20" HorizontalAlignment="Left">
              <CalendarDatePicker Width="220" SelectedDate="2027-01-16" />
              <CalendarDatePicker Width="220" SelectedDate="2027-01-16" FlowDirection="RightToLeft" />
            </StackPanel>
            """;
        var page = await fixture.CompileAsync(Body);
        var desktop = await fixture.CaptureAsync(Body, width: 260, height: 120);
        var web = await BrowserLayout.ScreenshotAsync(page, 260, 120);

        foreach (var (top, mirrored) in new[] { (14, false), (68, true) })
        {
            var (shown, expected) = (Edges(web, top, mirrored), Edges(desktop, top, mirrored));
            Assert.True(Math.Abs(shown.Glyph - expected.Glyph) <= 3 && Math.Abs(shown.Date - expected.Date) <= 3, $"row {top}: web {shown}, desktop {expected}");
        }
    }

    /// <summary>The left edge of a picker row's glyph and the edge its date is aligned to, from the runs of dark columns inside its border: the glyph's run is the last one and the date's left edge the first's, or, where the row is mirrored, the glyph's the first and the date's right edge the last's.</summary>
    private static (int Glyph, int Date) Edges(byte[] png, int top, bool mirrored)
    {
        var dark = Enumerable.Range(14, 212).Where(x => Enumerable.Range(top, 26).Any(y => Controls.Pixels.At(png, x, y).R < 110)).ToList();
        var runs = new List<(int First, int Last)>();
        foreach (var x in dark)
        {
            if (runs.Count > 0 && x - runs[^1].Last <= 12)
            {
                runs[^1] = (runs[^1].First, x);
            }
            else
            {
                runs.Add((x, x));
            }
        }

        return mirrored ? (runs[0].First, runs[^1].Last) : (runs[^1].First, runs[0].First);
    }
}
