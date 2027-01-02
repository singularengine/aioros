# Controls: ranges and dates

Sliders, progress bars, scroll bars, calendars and date and time pickers (`src/Adapters/Aioros.Avalonia/Html/Families/RangesFamily.cs`). Each control is the native element the web has for it (`<input type="range">`, `<progress>`, `<input type="date">`, `<input type="time">`) with the Fluent look read from the realized template. Fluent's calendar is a static table of the month Avalonia computed; a calendar of another theme is written through its template, its navigation, caption and days posting their clicks and its arrows moving the focus in the keyboard module.

43 criteria. Each has an identifier and exactly one test.

## Range controls

### RANGES-01: Sliders are range inputs

- **Given** a `Slider`
- **When** it is rendered
- **Then** it is an `<input type="range" name="f{id}">` with its `min`, `max` and `value` (a slot when `Value` is bound), `step="any"` (a slider snapping to ticks carries its `TickFrequency` as `data-aioros-tick`, RANGES-182), its value also as the `--v` property its fill is drawn from (which the framework's script follows while the thumb moves), and `disabled` when it is not enabled.

### RANGES-02: Posted numbers move sliders

- **Given** a `Slider`
- **When** a post carries its field as a number
- **Then** `Value` becomes that number read with the invariant culture
- **When** the field is missing or not a number
- **Then** `Value` is unchanged.

### RANGES-03: Sliders wear the fluent track and thumb

- **Given** a `Slider`
- **When** it is rendered
- **Then** its style sheet draws the track, the value fill and the round thumb with the colors and sizes of its realized Fluent template (the input as tall as Avalonia lays the slider out, 50 px; the track 2 px with its radius, filled from `--v` up to the thumb's center; the thumb 20 px), and a vertical slider is laid out vertically.

### RANGES-04: Progress bars are progress elements

- **Given** a `ProgressBar`
- **When** it is rendered
- **Then** it is a `<progress>` whose `max` is `Maximum - Minimum` and whose `value` is `Value - Minimum` (a slot when bound), and with `ShowProgressText` its text formatted by `ProgressTextFormat` is written over the bar; a bound value outside `Minimum` and `Maximum` is clamped to them in the bar and its text, as Avalonia's `RangeBase` coerces it (AdvancedToDoList's progress of -1 shows 0%).

### RANGES-05: Indeterminate progress bars animate

- **Given** an indeterminate `ProgressBar`
- **When** it is rendered
- **Then** it is a `<progress>` without a value and its style sheet animates the indicator with CSS.

### RANGES-06: Calendars are month tables

- **Given** a `Calendar` in month mode
- **When** it is rendered
- **Then** it is its month header followed by a `<table>` whose head row holds the day names and whose body holds the six weeks Avalonia computed, each day a posting button in its cell (RANGES-176), with the selected day's cell `aria-selected="true"`, days of other months marked inactive and today marked, and the year view a `<table hidden>` of its twelve buttons; a bound `SelectedDate` or `DisplayDate` makes the page render literally.

### RANGES-07: Year and decade calendars are tables of four

- **Given** a `Calendar` in year or decade mode
- **When** it is rendered
- **Then** it is its header (disabled in decade mode, as Avalonia's header button is) followed by a `<table>` of the months or years Avalonia computed as posting buttons, four per row, with the selected one's cell `aria-selected="true"`, and the month view a `<table hidden>`.

### RANGES-08: Calendar date pickers are date inputs

- **Given** a `CalendarDatePicker`
- **When** it is rendered
- **Then** it is an `<input type="date" name="f{id}">` whose value is `SelectedDate` as `yyyy-MM-dd` (a slot when bound) and whose `min` and `max` are `DisplayDateStart` and `DisplayDateEnd`.

### RANGES-09: Posted dates set calendar date pickers

- **Given** a `CalendarDatePicker`
- **When** a post carries its field
- **Then** a `yyyy-MM-dd` value sets `SelectedDate` and an empty value clears it
- **When** the field is missing or not a date
- **Then** `SelectedDate` is unchanged.

### RANGES-10: Date pickers are date inputs

- **Given** a `DatePicker`
- **When** it is rendered
- **Then** it is an `<input type="date" name="f{id}">` whose value is `SelectedDate` as `yyyy-MM-dd` (a slot when bound), limited to the years from `MinYear` to `MaxYear`.

### RANGES-11: Posted dates set date pickers

- **Given** a `DatePicker`
- **When** a post carries its field
- **Then** a `yyyy-MM-dd` value sets `SelectedDate` keeping its offset and an empty value clears it
- **When** the field is missing or not a date
- **Then** `SelectedDate` is unchanged.

### RANGES-12: Time pickers are time inputs

- **Given** a `TimePicker`
- **When** it is rendered
- **Then** it is an `<input type="time" name="f{id}">` whose value is `SelectedTime` as `HH:mm` (`HH:mm:ss` with `UseSeconds`, a slot when bound) and whose `step` is its `MinuteIncrement` in seconds (its `SecondIncrement` with `UseSeconds`); one bound two way carries `data-change` (RANGES-61).

### RANGES-13: Posted times set time pickers

- **Given** a `TimePicker`
- **When** a post carries its field
- **Then** an `HH:mm` or `HH:mm:ss` value sets `SelectedTime` and an empty value clears it
- **When** the field is missing or not a time
- **Then** `SelectedTime` is unchanged.

### RANGES-14: Scroll bars are the browsers

- **Given** a `ScrollBar` in either orientation
- **When** it is rendered
- **Then** nothing is written for it: the browser draws the scroll bars of the scrolling element, inside a `ScrollViewer` or anywhere else.

### RANGES-15: Slider ticks are drawn across the track

- **Given** a `Slider` with a `TickPlacement`
- **When** it is rendered
- **Then** its style sheet draws a tick every `TickFrequency` across the track on the placed sides, in the `TickBar` fill of its template.

### RANGES-16: Sliders draw their themes track and thumb

- **Given** a `Slider` whose control theme is 6 px high with a 6 px track rounded 3 px, filled `#171717` over `#f5f5f5`, and a 16 px white `Thumb` whose template border has a 1 px `#171717` border, an 8 px radius and a small shadow, which a `:pointerover` style and a class bound to the slider's `IsKeyboardFocusWithin` give a 4 px ring (Aioros.Cosmo's)
- **When** the page is rendered
- **Then**
  - Its range input is 6 px high with no overflow clipping, its track 6 px rounded 3 px with the two fills, its thumb 16 px with that border, radius and shadow (centered on the track, overflowing the input as Avalonia's does), and its `:hover` and `:focus-visible` rules give the thumb the ring, read with the thumb pointed at and the slider focused (really, or, where the page is written without a focusable window, with the thumb's classes bound to the slider's keyboard focus set as the binding would set them).
  - A two-thumb range is not written: Avalonia's `Slider` holds one `Value`.

### RANGES-30: Two sliders marked as a range share one panel

- **Given** a panel marked `a:Web.Range` holding two `Slider`s, the lower and the upper value of one range (as Aioros.Cosmo's `c:RangeSlider` template does)
- **When** it is rendered
- **Then** the panel is written with `data-aioros-range` and a hidden `_range` field naming the two sliders' fields in order, each input passes the pointer to its thumb only (`pointer-events:none` on the input, `auto` on its thumb) so either thumb can be dragged without the script, and the panel takes no touch scrolling (`touch-action:none`, Radix's `touch-none`); a panel without the hint, or marked but holding other than two sliders, is written as before.

*Precedent: the two overlaid native range inputs of the multi-thumb range without script, Radix Slider and the WAI-ARIA multi-thumb slider.*

### RANGES-32: A crossed range is bound in order

- **Given** a post that carries a range's two fields crossed (the lower at 900, the upper at 300, as two thumbs dragged past each other without the script) with its `_range` field
- **When** the post is bound
- **Then** the lower slider takes 300 and the upper 900, and the `_range` field reaches no control; with the values in order, or without the `_range` field, each field is bound as it came.

### RANGES-33: A band inset from the end leaves the end clear

- **Given** a `Slider` whose theme draws the band of its increase part inset from the track's end (a margin on the band, as Aioros.Cosmo's range draws its lower slider's band short of the end its upper slider's band covers)
- **When** it is rendered
- **Then** the track's fill leaves that end clear by the inset, so in Chromium, as on the desktop, a band drawn over it shows its own color alone at that end, with no antialiased edge of the band below; a band that reaches the end is written as before.

### RANGES-40: A progress bar's gradient foreground fills its value

*Precedent: Fluent's `ProgressBar` template draws its value as the indicator `Border` whose `Background` is the bar's `Foreground`, as wide as the value's share of the track, so a gradient spans the indicator, not the track; the `<progress>` element's value part (`::-webkit-progress-value`, `::-moz-progress-bar`) is that box.*

- **Given** a horizontal `ProgressBar` at 60% whose `Foreground` is a `LinearGradientBrush` from red to blue (Aurora's playback bar), and an indeterminate one with the same foreground, over a white page
- **When** the page is rendered and laid out in Chromium
- **Then** the bar's value part is painted with the gradient (`::-webkit-progress-value{background:linear-gradient(90deg,#ff0000 0%,#0000ff 100%)…}`), the indeterminate bar's moving part is the gradient, its text color the gradient's first stop, and the web's pixels are the desktop render's: at most 3% of the sampled pixels differ.

## Calendar theme

### RANGES-17: Themed calendars are written through their template

- **Given** a `Calendar` whose control themes are not Fluent's (a theme shaped as Aioros.Cosmo's: a padded border holding a `CalendarItem` whose template lays a 32 px header row of a previous button, a header button and a next button over a `PART_MonthView` of seven 32 px columns and a `PART_YearView`, day titles 12.8 px in a muted color, day buttons 32 px with a top margin of 8 whose template is a `PART_Band` border around a `PART_Root` border), showing June 2025 with 12 June selected
- **When** it is rendered
- **Then** it is written through its template: an element marked `data-aioros-calendar` with its border's background and padding, the previous and next buttons as posting buttons with their content and look, the header button with the caption Avalonia wrote, and the month as a `<table role="grid">` whose head row holds the seven day titles (`<th scope="col">`, each as wide as its grid column) in their template's font and color, followed by its weeks.

*Precedent: react-day-picker as shadcn/ui's `Calendar` renders it (a `nav` of previous and next buttons, a caption, a `table role="grid"` with a head row of weekdays); the WAI-ARIA date picker dialog's grid.*

### RANGES-18: Themed days take the look of their states

- **Given** the calendar of RANGES-17 with a blackout range from 1 to 10 June
- **When** it is rendered
- **Then** each of the 42 days of the month view is a `<button type="submit" name="_btn">` in a `<td role="gridcell">`, inside an element in the band's box (`PART_Band`: 32 px, 8 px above), the button in the look `PART_Root` takes in the day's states as Avalonia resolves them and holding the day's number as its own text (so a selector by the button's text, Playwright's `button:text-is('18')`, finds it): the selected day in its `:selected` look (`#171717` and `#fafafa`) with `aria-selected="true"` on its cell, the other months' days in their `:inactive` color, the blackout days in their `:blackout` color, the pointed-at look a rule under the button's `:hover`; a day outside `DisplayDateStart` and `DisplayDateEnd` is `disabled` at opacity 0, as Avalonia hides it; the Fluent calendar stays the table of RANGES-06.

### RANGES-19: Ranges keep the marks their library gives their days

- **Given** the calendar of RANGES-17 in `SingleRange` mode from 9 to 26 June, whose library code (shaped as Aioros.Cosmo's `CalendarDays`) marks its days `range-start`, `range-middle` and `range-end`, rounds a middle day only at the ends of its week and fills the `PART_Band` of the first and last days with the band's color rounded on their outer side
- **When** it is rendered
- **Then** those classes and values are written as Avalonia shows them: the middle days in the `range-middle` look (`#f5f5f5`), square inside a week and rounded on the outer side at its ends, the first and last days in the selected look over a band filled `#f5f5f5` and rounded on their outer side, and the grid `aria-multiselectable="true"`.

### RANGES-20: Hidden weeks and outside days keep their buttons

- **Given** the calendar of RANGES-17 whose library code hides the weeks that hold no day of the shown month (June 2025's first week, wholly in May) and, with its class `outside-hidden`, a theme that makes the other months' days not hit-testable with a transparent band
- **When** it is rendered
- **Then** a hidden week is a `<tr hidden>` whose seven buttons are still written, so every month numbers its buttons alike, and each other month's day is `tabindex="-1" aria-hidden="true"` at opacity 0 and without pointer events.

### RANGES-21: One day is the tab stop

- **Given** calendars of RANGES-17 with a selected day in the shown month, with a selected day in another month, and without a selection showing the current month
- **When** they are rendered
- **Then** exactly one day button of each is in the tab sequence and every other is `tabindex="-1"`: the selected day, else today, else the first day of the month, as the WAI-ARIA grid's roving tab stop.

*Precedent: the WAI-ARIA date picker dialog (one focusable day, the selected one or today); react-day-picker's `focused` day.*

### RANGES-22: Year and decade views are tables of their buttons

- **Given** the calendar of RANGES-17 in `Year` mode and in `Decade` mode
- **When** it is rendered
- **Then** its `PART_YearView` is a `<table role="grid">` of the twelve month or year buttons four per row, each in its theme's look with the selected one's, and the month view is still written as a `<table hidden>` without the grid role, its 42 buttons in it (as is the year view in month mode, so a query of the shown grid never reaches the hidden one), so the buttons after the calendar keep their numbers in every mode.

### RANGES-23: Calendars keep what they show in a hidden field

- **Given** the calendar of RANGES-17
- **When** it is rendered
- **Then** it holds a hidden field `<input type="hidden" name="f{id}">` whose value names the date it shows (`DisplayDate` in month mode, the shown year or decade otherwise) as `yyyy-MM-dd`, its display mode the first day of a tapped range still waiting for its last, the modifiers and the selected days (`2025-06-12|Month|||`, ENGINE-277); a calendar whose `SelectedDate` or an attached property of a library (`CalendarSelection.RangeStart`) is bound is planned with its field computed for each render (`{shown}|Month|||{selected days}`, RANGES-36), and a page with a calendar binds its posts through Avalonia, whose answer shows what the post changed.

### RANGES-34: Week texts are row headers before their days

- **Given** the calendar of RANGES-17 whose library code puts a text before each week's days and an empty one over the weekdays, in a column it inserts before the days (which it moves a column, as Aioros.Cosmo's `week-numbers` class shows react-day-picker's `showWeekNumber`)
- **When** it is rendered
- **Then** the head row starts with an empty `<th>` in that column's width before the seven weekdays and each shown week's row starts with a `<th scope="row">` holding its text before its seven days, and in Chromium every week text stands where Avalonia places it on the desktop, by the center its column's alignment fixes and its height against its row's days, within 1 px (its left edge follows the font's glyph widths, a pixel apart between Chromium builds, as LAYOUT-83 found)
- **When** the library leaves those texts hidden
- **Then** neither cell is written (the head row is the seven weekdays and each row the seven days, as RANGES-17).

*Precedent: react-day-picker 9's `WeekNumber` cell (`<th scope="row">` in each week's row, an empty `<th>` over the weekdays) and HTML's row headers in a data table.*

## Date picker theme

### RANGES-24: Themed pickers are written through their template

- **Given** a `CalendarDatePicker` whose control theme is not Fluent's (a theme shaped as Aioros.Cosmo's: an outline border holding a calendar icon and a text box that takes no input, a `PART_Button` covering it, a `PART_Popup` 4 px below its start holding a bordered calendar), with `SelectedDate` 12 June 2025 shown as `MMMM d, yyyy`
- **When** it is rendered
- **Then** it is written through its template: an element anchoring the popover with the border in its look and the text box showing `June 12, 2025`, `PART_Button` as a `<button type="button" popovertarget>` that opens the popover in the browser without a post, and the popover (`<div popover role="dialog">`) holding the popup's border and its calendar written as RANGES-17 writes calendars, placed below the picker's start 4 px away as Avalonia's positioner places it; a Fluent picker stays the `<input type="date">` of RANGES-08.

*Precedent: shadcn/ui's date picker (a `Popover` whose `PopoverTrigger` is an outline button with the date, its content a `Calendar`); HTML's popover attribute and CSS anchor positioning.*

### RANGES-25: Empty pickers show their placeholder

- **Given** the picker of RANGES-24 without a `SelectedDate`
- **When** it is rendered
- **Then** its text box shows the theme's placeholder (`Pick a date`) in the theme's placeholder color.

### RANGES-26: Input pickers are fields with an end button

- **Given** a picker in the theme's `input` variant (the text box takes input, a 24 px button at the field's end opens the popup, placed `BottomEdgeAlignedRight` with offsets 8 and 10), with `SelectedDate` 1 June 2025 shown as `MMMM dd, yyyy`
- **When** it is rendered
- **Then** the text box is a field (`<input name="f{id}" data-change>`, posted when it changes, as the picker parses its text when it loses the focus) holding `June 01, 2025`, the end button opens the popover, and the popover is placed below the picker's end as Avalonia places it.

### RANGES-27: Bound pickers render literally

- **Given** a themed picker whose `SelectedDate` is bound
- **When** the page is compiled
- **Then** the page renders literally (its plan fails naming the picker), and its posts are bound through Avalonia.

### RANGES-28: Literal pickers are planned

- **Given** themed pickers of RANGES-24 whose `SelectedDate` is a literal or unset (their calendar's `SelectedDate` bound to the picker through its template, as Aioros.Cosmo's theme binds it)
- **When** the page is compiled
- **Then** the plan is reusable and writes what Avalonia writes, popover and calendar included: a calendar's bindings to its templated parent read no model; a picker whose own date is bound still renders literally (RANGES-27).

### RANGES-29: Themed pickers take their parts looks when pointed at

- **Given** a themed picker of RANGES-24 whose theme gives its template's parts other looks while the picker is pointed at (its root border `#f5f5f5` under `:pointerover`, its icon `#2563eb`, as Semi.Avalonia's picker turns its field gray and its icon blue)
- **When** it is rendered
- **Then** the picker's element carries a class whose rules give those parts those looks under `:hover` (`#f5f5f5` on the root's element, `#2563eb` on the icon's), as Avalonia shows them, a part styled in two states (the root's border `#a3a3a3` under `:focus-within` too) keeping both rules' classes, and nothing else changes at rest; the same for `:active` and `:focus-within` where the theme styles `:pressed` and `:focus-within`.

### RANGES-35: A post from a pickers select keeps it open

- **Given** a themed picker (RANGES-24) whose template's popup holds a `ComboBox` above its calendar (shaped as Aioros.Cosmo's presets)
- **When** a post comes from that combo box's change (`_chg` naming its field)
- **Then** the answer writes the picker's popover open (`data-aioros-open`), as a post from its month buttons does
- **When** a post selects a day
- **Then** it is written closed, as Avalonia closes the picker on a day.

## Range script

### RANGES-31: A range takes the pointer and the keys as radix does

Given that range in Chromium with the framework's script, the sliders from 0 to 1000 by 10 at 200 and 800, when the pointer presses the panel at 700 and drags to 750, presses at 100, drags the lower thumb past the upper one, and when Right, Shift+Right, PageUp and PageDown, Home and End are pressed on a thumb and the lower one is stepped past the upper one, then, as Radix Slider does, a press moves the closest thumb and drags it, the values stay ordered (a thumb moved past the other becomes the upper and keeps the focus), Right moves by one step, Shift with an arrow and the page keys by ten, Home moves the lower thumb to the minimum and End the upper to the maximum, every value snaps to the step, and each change fires the inputs' `input` and `change` events so their fills and the form follow.

## Calendar plan

### RANGES-36: Bound calendars are planned for every month and day

- **Given** the themed calendar of RANGES-17 in `SingleDate` mode whose `DisplayDate` and `SelectedDate` are bound to the model
- **When** the page is compiled
- **Then** its plan is reusable and, for models showing June 2025, February 2026 and December 2024 with the selected day in the shown month, on a day of another month shown, unset and on today, writes the bytes Avalonia writes for each, as does the plan read back from a plans file: the caption, the six weeks (another month's days, today, the selected day, the tab stop), the buttons numbered alike and the hidden field; with only `SelectedDate` bound, the plan shows the month of the day it renders, as Avalonia shows today's.

### RANGES-37: Bound ranges and days are planned with their librarys marks

- **Given** the themed calendar with its library's marks (RANGES-19: weeks without a day of the month hidden, a range's days marked `range-start`, `range-middle` and `range-end`, its band rounded at each week's ends) in `SingleRange` mode with the library's attached `RangeStart` and `RangeEnd` bound, and in `MultipleRange` mode with its `Dates` bound
- **When** each page is compiled
- **Then** the plan is reusable and writes Avalonia's bytes for ranges within a week, across weeks and months, starting and ending on a week's ends, of one day, with `RangeEnd` unset and empty, and for several days, consecutive or not, in and out of the shown month.

### RANGES-38: Bound calendars are planned in each culture with their week numbers

- **Given** the bound calendar of RANGES-36 with its library's week numbers (RANGES-34), compiled from an `en-US` caller and from an `fr-FR` caller (weeks from Monday, French names)
- **When** each plan renders December 2025, January 2026, December 2020 and January 2021
- **Then** it writes what Avalonia writes in its culture (the caption, `janvier 2026` in French, the day titles, each week's number in the library's rule), and in Chromium the planned January places its days and week numbers within 2 px of where Avalonia places them on the desktop.

### RANGES-39: Bound calendars are planned with their caption selects

- **Given** a bound themed calendar whose template's caption is a month select and a year select bound to a library's attached properties (shaped as Aioros.Cosmo's `CalendarCaption`: the culture's abbreviated month names and the years from a hundred before today to today, widened to the shown year)
- **When** the page is compiled
- **Then** the plan is reusable and writes Avalonia's bytes for June 2025, for January of this year, for a year 120 years ago and for one three years ahead: the shown month and year selected among the years computed for the render; with the library's `plain` class, which shows the caption's label and hides the selects (as Aioros.Cosmo's calendars without `dropdown`), the plan writes the label computed for each render and learns nothing from the hidden selects.

## Ranges the model sizes

### RANGES-41: Bound maximums follow the model

- **Given** a `ProgressBar` with `Minimum="0"`, a bound `Maximum` and a bound `Value` (Aurora's track position over its duration)
- **When** the page is compiled for a 200 long track and rendered for an 80 long one, also from the plans file
- **Then** the plan is reusable, its `<progress>` writes each model's range (`max="80" value="60"`), and the second model's page matches its desktop render within 3% of its pixels; a bar showing its progress text, whose text reads the range, keeps failing the plan with its maximum named.

## Ranges bound two way

### RANGES-60: A slider and a number box bound two way post as they change

- **Given** a `Slider` whose `Value` is bound two way, a `Slider` whose `Value` is bound one way, and a `NumericUpDown` whose `Value` is bound two way, beside a text that reads the first slider's value
- **When** the page is written, and the first slider's field is posted with `180`
- **Then** the two-way slider's `<input type="range">` carries `data-change data-throttle="100"`, the number box's `<input type="number">` carries `data-change`, the one-way slider carries neither; the post sets the model's value to 180 and its answer shows `Facing 180`.

*Precedent: BUTTONS-129, as a two-way toggle posts; Avalonia's slider updates its source as the thumb moves, and LiveView's `phx-throttle` limits a range's events while it is dragged; found in the lab's Atelier and Prism, whose sliders snapped back at the next live push.*

### RANGES-61: Date and time pickers bound two way post as they change

- **Given** a `CalendarDatePicker`, a `DatePicker` and a `TimePicker` whose selections are bound two way (their default), and a `CalendarDatePicker` bound one way
- **When** the page is written, and the first picker's field is posted alone as the changed field with `2027-02-10`
- **Then** the three two-way pickers' inputs carry `data-change`, so the browser posts them as they change, the one-way picker's does not, and the post sets the model's date to 10 February 2027, which a text reading it shows in the answer (`2027-02-10`), as Avalonia updates the source the moment a date is picked.

*Precedent: RANGES-60, as a slider and a number box bound two way post; Avalonia's `SelectedDate` and `SelectedTime` bind two way by default; found in the lab's Calendar, whose jump picker did nothing until another control posted.*

### RANGES-62: A time picker on the 24-hour clock is a 24-hour field

- **Given** a `TimePicker` with `ClockIdentifier="24HourClock"` and `MinuteIncrement="15"` bound to 22:30, and one on the default 12-hour clock
- **When** the page is written, and `14:45` is posted to the first
- **Then** the first is an `<input type="text" inputmode="numeric">` holding `22:30`, whose `pattern` takes the hours 00 to 23 and only the minutes 00, 15, 30 and 45 (`placeholder="HH:mm"`), the second stays an `<input type="time">`; the post sets the first picker's time to 14:45.

*Precedent: Avalonia's `TimePicker`, whose flyout shows the hours of its `ClockIdentifier` and the minutes of its `MinuteIncrement`; HTML's `<input type="time">`, which the browser draws on its own locale's clock with no attribute to choose one, so the field writes the clock as text, as react-aria's `TimeField` writes its `hourCycle`.*

### RANGES-63: A slider fills from its start edge in right-to-left flow

- **Given** a horizontal `Slider` from 60 to 200 at 100 inside a panel with `FlowDirection="RightToLeft"`, and the same slider left to right, open in Chromium
- **When** the page is shown
- **Then** the right-to-left slider's track is filled from its right edge to the thumb (its band drawn at 270 degrees) and the left-to-right one from its left edge (90 degrees), as Avalonia mirrors the slider's track with the flow.

## Dates the model limits

### RANGES-42: A date picker's display range the model gives follows it

*Precedent: found in Ledger, whose account page went to the engine for `CalendarDatePicker DisplayDateStart="{Binding FirstDate}" DisplayDateEnd="{Binding LastDate}"`; the date input's `min` and `max` limit the browser's picker as the display range limits Avalonia's calendar, and an empty `min` sets no limit, as a null range does.*

- **Given** a `CalendarDatePicker` whose `SelectedDate`, `DisplayDateStart` and `DisplayDateEnd` are bound to the model, the end null in one model
- **When** the page is compiled for one model and rendered for another, also from the plans file
- **Then** the plan is reusable and writes the dates as slots of the input's `min` and `max` (`min="2026-04-01"`, `max=""` for none), the same HTML as a page compiled with that model.

## Range parts the page styles

### RANGES-64: A gradient a style gives a slider's decrease part fills the track up to the thumb

- **Given** a `Slider` of class `warmth` and a style `Slider.warmth /template/ RepeatButton#PART_DecreaseButton` whose `Background` is a horizontal `LinearGradientBrush` from `#2A6BFF` to `#FF8A2A` (Darkroom's warmth slider), beside a plain slider
- **When** the page is rendered
- **Then** the warmth slider's range input fills its track from its start to the thumb with that gradient, stretched over the filled length as Avalonia stretches it over the decrease part (`linear-gradient(90deg,#2a6bff 0%,#ff8a2a 100%)` sized `var(--p)`), the rest of the track keeping the theme's fill, instead of leaving the filled part transparent; the plain slider keeps its solid accent fill.

### RANGES-65: An app's own range control is a range input over its template

- **Given** an app's control deriving from `RangeBase` (a knob, `Minimum` 60, `Maximum` 180, `SmallChange` 5, templated by a `ControlTheme` that draws a disc and its label, its input handled by overrides of `OnPointerPressed`, `OnPointerMoved`, `OnPointerWheelChanged` and `OnKeyDown`, which run only on the desktop), its `Value` bound two way to the model's `Tempo` (Pulsar's knobs)
- **When** the page is rendered and a post gives its field 150
- **Then** it is written as its template's parts in a box holding a transparent `<input type="range" min="60" max="180" step="5">` over them with the bound value, which posts as it changes, so the visitor drags it or moves it with the arrows and Page Up and Down as a browser's range input lets them; the post sets `Tempo` to 150 through the engine and through the plan alike.

*Precedent: `Slider` is written as a range input drawn as its template draws it (RANGES-01); HTML's `<input type="range">` is the native control for a value in a range, with the keyboard and the pointer it gives (MDN), and Avalonia's `RangeBase` is that value whatever a subclass draws.*

### RANGES-173: An app's own range control places its template's root as Avalonia places it

*Precedent: Avalonia arranges a templated control's template root in the control's whole box (`Layoutable.ArrangeOverride` gives each visual child the final size, and `Layoutable.ArrangeCore` applies the child's alignment), as RANGES-172 places a templated progress bar's root; a knob whose template is a disc that stretches to the size the page gives the knob is drawn at that size.*

- **Given** two of an app's controls deriving from `RangeBase`, each 120 by 40 px: one templated by a `ControlTheme` whose root is a `#202030` border that stretches, around a centered label; the other by one whose root is a 10 px tall border centered vertically
- **When** the page is rendered and laid out in Chromium
- **Then** the first control's root is 120 by 40 px at its top, and the second's is 120 by 10 px, 15 px below its top; each control's transparent range input still covers its whole 120 by 40 px box.


## Ranges the app's templates draw

### RANGES-156: A progress bar whose template a style sets is drawn as its template

*Precedent: Avalonia draws a `ProgressBar` with the template a style's `Template` setter gives it and sizes its `PART_Indicator` to the value's share of the bar (`ProgressBar.UpdateIndicator`); WAI-ARIA's `progressbar` role names the value of a drawn bar. Found in the lab's Wavelength, whose episode bar (a gradient fill over a track with six ticks) was a native `<progress>` on the web.*

- **Given** a 300 px wide `ProgressBar` with the class `episode`, `Value` `30` of `0` to `100`, a style setting its `Template` to a `#2C2535` border around a panel of a border named `PART_Indicator` aligned left with a gradient fill and a uniform grid of six 2 px ticks
- **When** the page is rendered and laid out in Chromium, and rendered again for `Value` `75`
- **Then** no `<progress>` is written; the bar is a `role="progressbar"` element with `aria-valuenow="30"` holding the template's parts, its indicator 90 px wide and 10 px tall, and the six ticks; at `75` the indicator is 225 px wide and 10 px tall and the parts' classes are the same.

### RANGES-172: A templated progress bar places its template's root as Avalonia places it

*Precedent: Avalonia arranges a templated control's template root in the control's whole box (`Layoutable.ArrangeOverride` gives each visual child the final size, and `Layoutable.ArrangeCore` applies the child's alignment), so a root that stretches is as tall as the bar and a root of its own height takes its vertical alignment; the writers of a themed date picker's and a carousel's template root write it in a `c` column box, where a stretching root is `flex:1 1 0%`. Found in the lab's Wavelength, whose episode bar was written with a block box, so its track, indicator and ticks were 0 px tall and the bar was not drawn at all on the web.*

- **Given** two 300 px wide `ProgressBar`s whose style sets `Height` and `MinHeight` to `10` and their `Template`: one a `#2C2535` border that stretches, around a `PART_Indicator` and a uniform grid of six ticks that is not hit-test visible, `Value` `7.4` (Wavelength's episode bar); the other a 4 px tall border centered vertically around its `PART_Indicator`, `Value` `50`
- **When** the page is rendered and laid out in Chromium
- **Then** the first bar's track is 300 by 10 px, its indicator 22 px wide (7.4% of 300, rounded) and 10 px tall and each tick 10 px tall; the second bar's track is 4 px tall, 3 px below the bar's top, and its indicator 150 px wide and 4 px tall.

## Ranges the model colors

### RANGES-170: A progress bar's color the model gives follows the model

*Precedent: Avalonia's Fluent `ProgressBar` template paints `PART_Indicator` with the bar's `Foreground` (`{TemplateBinding Foreground}`); a CSS custom property inherits to the `<progress>` element's value pseudo-elements, so every bar shares one class and its inline style carries its color, as RANGES-156's bars carry their value in `--v`. Found in the lab's Waypoint, whose vessels' legs each take their vessel's color (`Foreground="{Binding Color}"`), which sent the page to the engine.*

- **Given** an items control of legs, each a `ProgressBar` whose `Value` and `Foreground` are bound to the item
- **When** the page is compiled for two legs and rendered for three others, also from the plans file
- **Then** the plan is reusable, every bar has the same class, each carries its color in its inline style (`--pf:#ffc914`), and the page matches its desktop render within 3% of its pixels.

### RANGES-171: A progress bar's color a converter gives from the model follows the model

*Precedent: Avalonia's Fluent `ProgressBar` paints `PART_Indicator` with the bar's `Foreground`, which a binding's converter gives from the model's value (`Foreground="{Binding Color, Converter={x:Static v:Paint.Brush}}"`); the plan rebuilds a converter referenced through `x:Static` as it does for a bound background (ENGINE-60) and writes its brush in the bar's `--pf`, as RANGES-170 writes a bound one. Found in the lab's Quorum, whose seat bars take their party's color through a converter, which sent its page to the engine.*

- **Given** an items control of legs, each a `ProgressBar` whose `Value` is bound to the item and whose `Foreground` is bound to the item's hex color through a `FuncValueConverter` from text to brush, referenced through `x:Static`
- **When** the page is compiled for two legs and rendered for three others, also from the plans file
- **Then** the plan is reusable, every bar has the same class, each carries its converted color in its inline style (`--pf:#ffc914`), and the page matches its desktop render within 3% of its pixels.

### RANGES-174: A slider carries the steps of its arrow and page keys

*Precedent: Avalonia's `Slider` moves by `SmallChange` on an arrow key and by `LargeChange` on Page Up and Page Down, and only snaps a drag to its ticks with `IsSnapToTickEnabled`; a range input's `step` sets both how far its keys move and how a drag snaps, so the steps travel apart from it for the framework's script (SSR-946). Found in the lab's Trailhead, whose distance slider moved by 1 on the web and by 5 on the desktop.*

- **Given** a `Slider` from 0 to 100 with `SmallChange="5"` and `LargeChange="20"`, one with the default changes (1 and 10), and one snapping to ticks every 10
- **When** they are rendered
- **Then** the first keeps `step="any"` and carries `data-aioros-small="5"` and `data-aioros-large="20"`; the second carries neither; the snapping one keeps `step="any"` and carries its ticks and changes (`data-aioros-tick="10"`, `data-aioros-small="5"`, `data-aioros-large="10"`), which its keys step through as on the desktop (RANGES-182).

## Lab layouts, control batch 1

### RANGES-175: A progress bar's own height wins over its theme's

*Precedent: Avalonia's layout gives `Height` precedence over `MinHeight` only where `Height` is larger, and a style setting a bar's `Height` to 8 makes it 8 px tall over Fluent's `ProgressBarThemeMinHeight` of 4 (`Layoutable.MeasureCore`); the native bar's look rule was written after the bar's box rule in some pages and set its height back to the minimum. Found in the lab's Parcel, whose 8 px trip bars were 4 px on the web.*

- **Given** two progress bars in `*,Auto` grids, both given `Height="8"` by a class style, one also colored by a second class
- **When** the page is written from its plan and laid out in Chromium
- **Then** both bars are 8 px tall: the look's size is under `:where()`.

## Lab interactions, control batch 2

### RANGES-176: A Fluent calendar's days, navigation and header post their clicks

*Precedent: Avalonia's Fluent `CalendarItem` template (`Avalonia.Themes.Fluent/Controls/CalendarItem.xaml`) lays a `PART_HeaderButton`, a `PART_PreviousButton` and a `PART_NextButton` over `PART_MonthView`'s 42 `CalendarDayButton`s and `PART_YearView`'s 12 `CalendarButton`s, and `CalendarItem.Cell_MouseLeftButtonUp` selects the released day in `SingleDate` mode (moving the shown month when it belongs to another); the WAI-ARIA date picker dialog's grid of day buttons; the themed calendar's posts (RANGES-23, ENGINE-246). Found in the lab's Etude, whose practice calendar wrote bare `<td>` cells, so a click on a day did nothing.*

- **Given** a Fluent `Calendar` in `SingleDate` mode showing March 2025, its `SelectedDate` bound to a model's day (18 March)
- **When** it is rendered
- **Then** it is an element marked `data-aioros-calendar` holding the hidden field that names what it shows (`2025-03-01|Month|||2025-03-18`, as RANGES-23), its header, previous and next buttons and each of the 42 days a `<button type="submit" name="_btn">` (a day's in its `<td>`, with its number as its text), the selected day the one tab stop, and the year view a `<table hidden>` of its 12 buttons, so the 57 buttons are numbered alike in every mode.
- **When** a post presses the button of 11 March, and a post from that answer presses the next button
- **Then** the model's day is 11 March and the answer marks that day `aria-selected="true"`, and the next answer shows April 2025 with 11 March still the model's day, as the same clicks do on the desktop.

### RANGES-177: A day click on a Fluent calendar with a bound month and day is answered by the plan

*Precedent: ASP.NET Web Forms raised a calendar's `SelectionChanged` only for a post whose view state named the month it showed, and LiveView binds a `phx-click` only against the assigns it rendered; Avalonia's `CalendarItem.Cell_MouseLeftButtonUp` selects the released day in `SingleDate` mode and `Calendar.OnDayClick` moves the shown month to the first of the day's month when the day belongs to another (RANGES-176). Found in the lab's Etude: the plan wrote the calendar's hidden field (#308) with no description, so every post on the page, a tempo button's as much as a day's, went to the engine.*

- **Given** a Fluent `Calendar` in `SingleDate` mode whose `DisplayDate` and `SelectedDate` are bound two way to a model showing March 2025 with 18 March selected, planned for each render (ENGINE-965)
- **When** a post carrying the hidden field as the plan wrote it presses the button of 11 March, and another presses the button of 2 April, a day of the next month the grid shows
- **Then** the plan answers both (`Rendered`) and leaves the model as the engine's answers to the same posts leave it: 11 March selected in March, then 2 April selected with April 2025 shown, the planned answer marking that day `aria-selected="true"`.
- **When** a post carries a hidden field that names another view than the one the plan writes for the model (the year view after a header click, or a day clicked with Ctrl held)
- **Then** the plan leaves it to the engine, naming the calendar's field as one whose posted state it does not write, and the model is left as it was; a press of the header button is left to the engine too, as a button the plan holds no command of.

### RANGES-178: The previous and next buttons of a Fluent calendar with a bound month and day are answered by the plan

*Precedent: Avalonia's `Calendar.OnPreviousClick` and `Calendar.OnNextClick` in month mode set `DisplayDate` to the first of the shown month moved by one month with a `GregorianCalendar` (`DateTimeHelper.DiscardDayTime`, `DateTimeHelper.AddMonths`), leaving the selected day alone and the date unchanged when the move leaves the calendar's range; ASP.NET Web Forms' calendar raised `VisibleMonthChanged` from the same view state as its selection (RANGES-177). Month navigation is the calendar's most common press after a day's.*

- **Given** a Fluent `Calendar` in `SingleDate` mode whose `DisplayDate` and `SelectedDate` are bound two way to a model showing 31 January 2025 with 18 January selected, planned for each render (ENGINE-965)
- **When** a post carrying the hidden field as the plan wrote it presses the next button, and another, from a model showing March 2025, presses the previous button
- **Then** the plan answers both (`Rendered`) and leaves the model as the engine's answers to the same posts leave it: 1 February 2025 shown, then 1 February 2025 shown from March, each a date of no kind, the selected day unchanged, the planned answer showing that month's caption.
- **When** a post presses the next button with a hidden field naming another month than the one the plan writes for the model
- **Then** the plan leaves it to the engine, naming the calendar's field as one whose posted state it does not write, and the model is left as it was.

## Lab layouts, control batch 3

### RANGES-179: A calendar leaves the days outside its display range blank

*Precedent: Avalonia's `CalendarItem.SetMonthModeCalendarDayButtons` disables a day before `DisplayDateStart` or after `DisplayDateEnd` and sets its button's `Opacity` to 0 (`CalendarItem.cs`, Avalonia 12.2.1). Found in the lab's Lanes, whose calendar showed 22 to 28 February as ordinary days on the web and leaves them blank on the desktop.*

- **Given** a Fluent `Calendar` showing February 2027 with `DisplayDateStart` on the 1st and `DisplayDateEnd` on the 21st
- **When** the page is written and shown in Chromium
- **Then** the 1st and the 21st are visible and the 22nd and the 28th are hidden, their cells still showing the calendar's background behind them as the desktop shows it behind a transparent button.

## Lab plans, control batch 3

### RANGES-180: A Fluent calendar with a bound month, day and display range is planned for each render

*Precedent: Avalonia's `CalendarItem.SetButtonState` disables a day outside `DisplayDateRangeStart` and `DisplayDateRangeEnd`, clears its today and selected states and sets its `Opacity` to 0, leaving its other states as they were; `SetMonthModePreviousButton` enables the previous button only when the range starts before the shown month's first day, and `SetMonthModeNextButton` the next button only when it ends on or after the next month's first day; `Calendar.UpdateDisplayDate` keeps a shown date set after the range inside it, while a range set after the shown date moves it only when it is of an earlier or later month (`CompareYearMonth`), and a selected day outside it widens the range (`OnDisplayDateStartChanged`, `OnDisplayDateEndChanged`, Avalonia 12.2.1). Found in the lab's Lanes, whose calendar binds its range to the bookable weeks and was answered by the engine on every request.*

- **Given** a Fluent `Calendar` whose `DisplayDate`, `SelectedDate`, `DisplayDateStart` and `DisplayDateEnd` are bound, to a model showing 1 March 2026 with 14 March selected in a range from 2 March to 30 April 2026, and to one showing April 2026 with 10 April selected in the same range
- **When** the page is compiled
- **Then** the plan is reusable and writes each model as Avalonia renders it: for March, the shown date left on the 1st, of the range's first month, and its 1st blank; for April, the days of May blank and disabled (`class="z"`) and the next button disabled, the previous one enabled; a blank day carries no other state, whichever states its button held before.

## Lab layouts, control batch 4

### RANGES-181: A progress bar wider than its stack is centered on it

*Precedent: Avalonia clamps a control's desired size to the size it is measured in (Avalonia 12.2.1 `src/Avalonia.Base/Layout/Layoutable.cs:609-610`), so a vertical stack arranges a child whose `MinWidth` exceeds the stack at the stack's width (`src/Avalonia.Controls/StackPanel.cs:338`), and the child's arrange centers its minimum on that slot (`src/Avalonia.Base/Layout/Layoutable.cs:708`, `:720-722`), overhanging both sides as LAYOUT-139 does in a grid. Found in the lab's Platen, whose stage bars (Fluent's 200 px `MinWidth`) in a 170 px column started at the cell's edge and read 50% at 50 on the desktop, and started at the stack's margin and read 63% on the web.*

A stack sized by its content (in an `Auto` grid column, aligned, or in a horizontal stack, a wrap panel or a canvas) is measured with an infinite width, so it is as wide as the bar and nothing overhangs.

- **Given** a data grid whose 170 px template column holds a stack with `12,0` margins of a text and a red progress bar at 50, and a grid of `Auto` columns whose first holds a stack of a text and a red progress bar at 50
- **When** Avalonia renders each at 400 × 240 and the page is written and shown in Chromium at the same size
- **Then** the visible red fill of each is the desktop's within 5%: the grid's bar overhangs its stack by 27 px on each side, and the bar in the `Auto` column starts at the column's left edge as on the desktop.

## Lab interactions, control batch 5

### RANGES-182: A snapping slider keeps a value off its ticks until the visitor moves it

*Precedent: Avalonia's `Slider` snaps only what the visitor's input gives it, a press or drag on its track (`MoveToPoint`, Avalonia 12.2.1 `src/Avalonia.Controls/Slider.cs:393`) and its arrow and page keys, which move to the next tick (`MoveToNextTick`, `:288-341`), through `SnapToTick` (`:434-476`), which picks the nearer of the ticks around the value and the upper one on a tie; a value its binding sets stays where it is, between ticks. A range input whose `step` is the tick frequency sanitizes its value to the nearest step at once (HTML's value sanitization of `input type=range`), so the first post wrote the snapped value into the model. Found in the lab's Winch, whose wind slider bound to 12 knots with ticks every 5 read 10 knots after a tab click.*

- **Given** a `Slider` from 0 to 30 with `TickFrequency="5"` and `IsSnapToTickEnabled`, bound to a speed of 12, and the same slider set to 12 in the XAML
- **When** they are rendered, and the second is shown in Chromium, where the visitor presses the right arrow, the left arrow twice and Page Up, and drags its thumb to 12.4, to 12.5 and to 29
- **Then** the first input is written `step="any"`, its value 12, with `data-aioros-tick="5"`, `data-aioros-small="1"` and `data-aioros-large="10"`; the browser keeps the second at 12, so a post sends the value the model holds; the keys move it to 15, 10, 5 and 15, and the drags snap it to 10, 15 and 30.

## Lab layouts, control batch 7

### RANGES-183: A stretched progress bar keeps its margins inside its cell

*Precedent: Avalonia's `Layoutable.ArrangeCore` arranges a stretched control in its slot less its margins (`Layoutable.cs:685-693`). Found in the lab's Rind, whose ripeness bar with `Margin="10,0"` in a 160 px grid cell is 140 px on the desktop and overflowed the cell by 20 px on the web, its `<progress>` 100% wide plus its margins.*

- **Given** a grid's 160 px column holding a progress bar with `MinWidth="100"` and `Margin="10,0"`
- **When** the page is written and laid out in Chromium
- **Then** the bar starts 10 px into the cell and is 140 px wide.

## Conformance, ranges

### RANGES-184: A slider's track is where Avalonia arranges its template in the slider's box

*Precedent: Fluent's horizontal `Slider` template is a grid whose middle row holds the track, with a `MinHeight` of its own (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/Slider.xaml`), and `Layoutable.ArrangeCore` arranges a control larger than its slot from the slot's start (`src/Avalonia.Base/Layout/Layoutable.cs`), so a slider held below its template by a `MaxHeight` of 24 draws its track and thumb lower than its box's middle, and one taller than its template places them where its rows put them. Chromium centers a range input's track in the input's height. The writer now reads the track's middle as Avalonia arranges the slider and moves the track and the thumb by what it differs from the input's middle (`translate` on the track and thumb pseudo-elements). Found by the conformance matrix, whose gate compared a slider's colors once LAYOUT-291 gave it the desktop's width.*

- **Given** a slider 40 px high with a `MaxWidth` of 90 and a `MaxHeight` of 24 centered in a vertical stack at 390 px, the same aligned right in a scroll viewer from a style, and a centered slider with a `MinHeight` of 70 in a grid cell at 1600 px, each from the matrix's cases
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each slider's box and the colors at its left, top and middle are the desktop's: the page's background where the desktop draws no track or thumb, the track's fill where it does.

### RANGES-185: A calendar's table is centered over a slot narrower than it

*Precedent: Fluent's calendar lays its month out in a stack panel centered in the control and clipped to it (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/Calendar.xaml:22-30`), holding a calendar item whose grid has a `MinWidth` of 294 (`CalendarItem.xaml:76-85`); a child larger than its slot is centered over it and overflows both sides (`src/Avalonia.Base/Layout/Layoutable.cs:690-740`), so a calendar held to 260 px draws its header 17 px further left than a table starting at the box's left. The web started the table at the box's left and drew the fill on the box; the calendar is now a column that centers a layer holding the fill and a grid of at least 294 px, clipped at the box.*

- **Given** the matrix's calendar narrowed to 260 px or less in a grid, a vertical and a horizontal stack, a dock, a scroll viewer, a border and an automatic column, from a style, a binding, a local value and a container query
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** the month's caption is where the desktop draws it within 2 px.

### RANGES-186: A calendar theme based on Fluent's keeps Fluent's layout

*Precedent: a control theme `BasedOn` Fluent's takes its template and setters unless it sets its own (Avalonia 12.2.1 `src/Avalonia.Base/Styling/ControlTheme.cs:32`), so the matrix's theme, which only sets the case's values, lays a calendar and a calendar date picker out as Fluent does. The web took such a theme for another theme and wrote it through its template's writer, which drew a calendar 2 px wide; the Fluent writer is kept when the theme's chain reaches Fluent's.*

- **Given** the matrix's calendar and calendar date picker from a theme based on Fluent's, in a left-aligned stack, a wrap panel and a canvas
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each control's box and its parent's box are the desktop's within 2 px, the native fields' text within its shipped limit.

### RANGES-187: A date, time or calendar date picker's height follows its minimum and maximum heights

*Precedent: a date or time picker has no height of its own in Fluent's theme but its presenter's (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/DatePicker.xaml:82-97`, `TimePicker.xaml`), and `Layoutable.MeasureCore` clamps its desired height between its `MinHeight` and its `MaxHeight`, the minimum winning (`src/Avalonia.Base/Layout/Layoutable.cs:560-613`), so a picker with a `MinHeight` of 70 is 70 px high and one held by a `MaxHeight` of 24 is 24 px. The web's picker carried a fixed `min-height` of 28 px that overrode both; its least height is now its natural height held by its maximum and raised by its minimum, and none when its height is set or bound. A calendar date picker's least height counted its border on top of its own `MinHeight`, which a viewbox's scale made 3 px; it is now the height its text box gives it, held by its `MinHeight` (RANGES-190).*

- **Given** the matrix's date and time pickers with a `MinHeight` of 70, a `MaxHeight` of 24, or both, in a grid, an automatic column, a vertical and a horizontal stack, from a style, a binding and a theme, and a calendar date picker with a `MinHeight` of 70 in a viewbox
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each picker's box is the desktop's within 2 px, the native fields' text within its shipped limit.

### RANGES-188: A stretched date or time picker in a wrap panel keeps its own width

*Precedent: a wrap panel measures its children with an infinite width along its lines (Avalonia 12.2.1 `src/Avalonia.Controls/WrapPanel.cs:215-260`), so a stretched picker there is its desired width, Fluent's `MinWidth` of 296 for a date picker and 242 for a time picker (`src/Avalonia.Themes.Fluent/Controls/DatePicker.xaml:34-35`), not its `MaxWidth` of 456. The web stretched it to its maximum; the input is `width:auto` in a wrap panel.*

- **Given** a stretched date picker and time picker in a wrap panel at 1600 px, from a local value
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each picker is as wide as the desktop draws it, within 2 px.

### RANGES-189: A calendar date picker's padding insets its text

*Precedent: Fluent's calendar date picker passes its `Padding` to its text box (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/CalendarDatePicker.xaml:75-95`), which insets the text and keeps the box's own color at its edge; the control measures to its text box and its button. The web's input dropped the padding, so the text sat at the box's edge; the input now carries the padding, a bound one as a slot, and its intrinsic width is its natural width less the padding so the box stays as wide.*

- **Given** the matrix's calendar date picker with a `Padding` of 14,6 in an automatic column, a vertical stack, a left-aligned stack, a dock, a canvas and a grid, from a binding, a style, a local value and a container query
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each picker's box and the color at its left are the desktop's, the native fields' text within its shipped limit.

### RANGES-190: A calendar date picker is as high as its text box and its border

*Precedent: Fluent's calendar date picker draws its text box inside its border, with the border's thickness as the text box's margin (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/CalendarDatePicker.xaml:82-95`), and the text box's `MinHeight` of 32 (`src/Avalonia.Themes.Fluent/Controls/TextBox.xaml:105`, `Accents/BaseResources.xaml:99`) makes the picker 34 px high, above its own `MinHeight` of 32; a larger `MinHeight` wins, as `Layoutable.MeasureCore` clamps the desired height (`src/Avalonia.Base/Layout/Layoutable.cs:560-613`). The web's input took only the picker's `MinHeight`, 2 px short of the desktop's, which the lab's Calendar app showed in a stretched picker.*

- **Given** a calendar date picker with Fluent's heights and one with a `MinHeight` of 70 in a vertical stack
- **When** each is rendered by Avalonia and by Chromium
- **Then** the rows of each picker's top and bottom borders are the desktop's.

### RANGES-191: A calendar date picker draws Fluent's calendar glyph with today's day

*Precedent: Fluent's calendar date picker draws its drop-down button as a calendar glyph, a 20 by 24 grid with a bordered header row, a dot and a body holding today's day (`{Binding Source={x:Static sys:DateTime.Today}, Path=Day}`), in the button's column at the end of the box with margins of 2 and 4 (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/CalendarDatePicker.xaml:14-61`, `:123-126`). The web showed the browser's own picker icon, and the conformance matrix's native date field limit covered the missing day as if it were one of the input's segments. The glyph is now written over the input's end, its day today's at each render, and the browser's picker button, transparent, lies under it so a press on the glyph opens the browser's calendar; the limit covers the date's own text only. The input's intrinsic width is the desktop's natural width less the padding, the glyph's room and the border, which the input's box adds back; it had kept the border, 2 px too wide and 7 px under a viewbox's scale.*

- **Given** the matrix's calendar date picker with Fluent's values and with a `Padding` of 14,6, in a grid, an automatic column, a vertical stack and a viewbox, from a local value, a style and a binding
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each picker's box and the glyph's day are where the desktop draws them, within 2 px, and only the date's text is left to its limit.

### RANGES-192: A right-to-left calendar date picker mirrors its glyph and its date

*Precedent: Avalonia mirrors a right-to-left control's template (Avalonia 12.2.1 `src/Avalonia.Base/Visual.cs`, `FlowDirection`), so Fluent's calendar date picker draws its glyph's column at its left and its text box's left content alignment becomes a right one (`src/Avalonia.Themes.Fluent/Controls/CalendarDatePicker.xaml:73`, `:87-126`). The glyph written after the input took its parent's direction, not the picker's, and the browser keeps a date input's text at its left whatever its direction; the glyph now takes the picker's `dir`, and the date is aligned to the right of a right-to-left input.*

- **Given** a calendar date picker 220 px wide with a date, once left to right and once with a `FlowDirection` of `RightToLeft`
- **When** the page is rendered by Avalonia and by Chromium
- **Then** in each the glyph's left edge and the edge the date is aligned to (its left edge left to right, its right edge right to left) are the desktop's, within 3 px.

## Plan coverage, calendars

### RANGES-193: An unbound calendar's month and day are the page's own state

*Precedent: ASP.NET Web Forms keeps a calendar's visible month and selected dates in its view state, not in the page's data, and the plan already keeps an unbound input's value as the page's own state (ENGINE-317, decision "Guaranteed scope, closed per control type"). The off-plan crawl of the 0.1.0-preview.19 release found the Gallery's ranges page sending 20 posts to the engine: the unbound month calendar, whose days #308 made buttons, had every press left to the engine as a button the plan held no command of, where RANGES-177 and RANGES-178 plan the same presses for a bound calendar.*

- **Given** a Fluent `Calendar` in `SingleDate` mode showing 14 March 2026 with that day selected, neither date bound, planned
- **When** a post carrying the hidden field as the page wrote it presses the button of 20 March, and another, whose hidden field shows April with 20 March selected as the engine's answer left it, presses the next button
- **Then** its hidden field is the one field over the page's own state (`calendar-local`, the shown month and the selected day), the plan answers both (`Rendered`) and its answers render the page byte for byte as the engine's answers to the same posts: 20 March selected, then May 2026 shown with 20 March still selected.
- **When** a post's hidden field names the year view, or a day clicked with Ctrl held, or a post presses the header button
- **Then** the plan leaves it to the engine: the first two as fields whose posted state it does not write, the header as a button it holds no command of.

## Conformance, progress bars

### RANGES-194: A progress bar's padding insets its indicator

*Precedent: Fluent's `ProgressBar` template gives its `PART_Indicator` the bar's `Padding` as its margin (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/ProgressBar.xaml:52-56`) and aligns it left (`:96-98`); `ProgressBar.UpdateIndicator` sizes it to the bar's width less that margin times the value's share (`src/Avalonia.Controls/ProgressBar.cs:345-390`), and the template's root measures the margin, so a bar with a 14,6 padding is 12 px tall. The web's `<progress>` ignored the padding and drew its value from the bar's edge. The padding is now the element's own, set or bound, whose content box the value fills.*

- **Given** the matrix's progress bar at 40 with a `Padding` of `14,6` in a grid, a left-aligned stack, a canvas and, bound, in an automatic column with a 70 px minimum height, at 1600 px
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** the bar's box is the desktop's within 2 px and the point 1 px inside its left edge shows the track's color, as the desktop's does.
