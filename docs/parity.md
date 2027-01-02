# Parity

Parity means the same XAML looks and behaves the same when rendered natively and on the web. This page lists every XAML construct and how close the web is to the native render. The unit is the construct, not the app: a control, one of its states, a layout property or a selector.

The list is not chosen by hand. `tests/Aioros.ArchitectureTests/Parity/ParityInventory.cs` reads it from Avalonia's own assemblies, and the build fails if a construct has no row here, or if a row claims something its evidence does not support.

## Contents

- [Statuses](#statuses)
- [How it is measured](#how-it-is-measured)
- [Known differences](#known-differences)
- [Summary](#summary)
- [The inventory](#controls-control)
- [Events](#events-event)

## Statuses

| Status | Meaning |
| --- | --- |
| `equal` | A criterion shows the web carries the native value one to one, or the bench measured it equal |
| `different` | Measured and different, with the reason |
| `unmeasured` | Written on the web, but not yet measured against the native render |
| `not supported` | Not written on the web yet |
| `n/a` | Has no meaning on the web, such as window chrome |

Most styling is resolved by Avalonia itself. Each page is laid out with its styles, themes and resources applied, and the web receives the computed result. So a selector or a style works for what the page contains, whichever form it was written in.

## How it is measured

`bench/compat/run.sh <app> [--check | --update]` starts a sample and renders every page natively and in Chromium, in both themes and four interaction states: normal, pointer over, pressed and focus. It then compares four things:

| Metric | What is compared | Equal when |
| --- | --- | --- |
| Texts | The native render's visible texts, found in the browser | The text is shown |
| Layout | The box of each matched text | Every edge is within 1 px |
| Colors | Each matched text's background and ink | Background within 3 per channel, ink within 48 |
| Pixels | Content pixels | Glyphs within 40 in luminance, the rest within 8 in color |

A baseline per app is kept in `bench/compat/baselines`. With `--check`, a metric that falls below its baseline fails, and CI runs both the Gallery and ControlCatalog this way.

The Control Gallery shows these numbers itself at `/parity`, with both renders side by side.

Below the pages, the conformance matrix compares each control alone (`eng/conformance.sh`): every control marked done in [controls](controls.md), in each parent, width, content and value source the matrix declares, with the layout properties combined pairwise, and every element its XAML declares compared on both renders by box, visible box, visibility, text lines and trimming, text boxes and colors. Each tolerance states its reason (an edge within 2 px for Avalonia's layout rounding, a wrapped line within one space). CI runs the gate, one case per value; a divergence the web cannot remove is a limit with its reason, and one the framework has yet to fix is listed in `tests/Aioros.Avalonia.Tests/Conformance/open.json`, which may only shrink; an entry is added only when a fix lets a case that failed for another reason reach a divergence its sibling cases already list, as the 7 of the bound box values fix (ENGINE-1003) and the 3 of the templates' texts and separators (LAYOUT-309) did.

## Known differences

- **Glyph edges.** Skia and Chromium antialias text differently, so thin dark text can differ slightly in light themes.
- **Width rounding.** Avalonia rounds each control's width up to a whole pixel, while the browser keeps fractions. Items in a row can drift by up to 0.6 px each.
- **Shrink-wrapped wrapping.** A centered `WrapPanel` with a `MaxWidth`, and a tab strip's or a tab control's wrapped tabs under one, is as wide as its widest row natively, but CSS cannot shrink-wrap wrapped content.
- **A tab line held below its tabs.** A tab strip or tab control held by a `MaxHeight` below its 48 px tabs centers each tab over the shorter line on the desktop (`Layoutable.ArrangeCore` centers a child larger than its slot); a CSS flex line is never shorter than its tallest item, so the web's tabs start at the strip's top, a few pixels higher.
- **Focus.** The browser draws an outline under `:focus-visible`, while Avalonia's focus adorner appears only with real keyboard focus.
- **A layout one element reads from another.** A binding of another element's `Bounds` (`#Frame.Bounds` in a multi-binding: the lab's Kinship connectors, Darkroom's split clip) gets what Avalonia's layout gives that element, which only the engine computes, at the page's size; such a page is answered by the engine, correctly at that size. A browser could measure the element (`ResizeObserver`) and post it, as a self-drawn control's width is posted (LAYOUT-129), but the binding's converter then runs on a post the browser starts after every resize, and the page's first answer would still be the engine's; it is kept with the engine (see the [architecture](architecture.md#decisions)).
- **A layout of the app's in a bound repeater.** An `ItemsRepeater` laid out by the app's own `VirtualizingLayout` (the lab's Patchwork `SashedGridLayout`) is placed where the layout's `ArrangeOverride` puts each element, code the browser cannot run; the web writes those places as absolute positions at the page's size (LAYOUT-142, with a warning when they do not follow another width), and a bound list's places change with its items, so the page is answered by the engine, which runs the layout for each render.
- **A page transition of the app's.** A custom `IPageTransition` animates the desktop's visuals from its own `Start`; the browser plays a cross-fade instead, and the build says so (`AIOROS073`), naming `CrossFade`, `PageSlide` and `Rotate3DTransition`, which it plays as declared (the lab's Arcade Hub).
- **A bound layout transform around a child of no fixed size.** A `LayoutTransformControl` whose `LayoutTransform` the model gives is laid out as Avalonia lays it out when its child has a fixed `Width` and `Height` (LAYOUT-207); around any other child the box depends on the child's measured size, which only the engine computes, so the page is answered by the engine, its warm-up naming the control's file and line.
- **An event handler subscribed after the view model is built.** The web builds a page's view model again for every post and restores its graph as data, so a handler a command subscribes (`work.PropertyChanged += (_, _) => Refresh();`) is not subscribed on the next post while the desktop keeps it, and what it updates goes stale. The build says so at the `+=` (`AIOROS107`), offering the two ways that work on both: subscribe in a handler the constructor attaches to the list's `CollectionChanged`, which runs again as the restore adds the items back, or let the item call its owner from its own change hook (the lab's Bough).
- **An opacity mask on a box that draws nothing around several children.** Avalonia maps a mask's relative points to the bounds of what the masked visual and its children draw (MEDIA-281), which the browser cannot know before it lays them out; the web maps them to the box. A box that draws nothing around one text moves the mask to the text, sized to its lines, and a box with a background or a child that covers it maps both alike; any other such mask is a build warning naming the control, which suggests a background or masking what it holds (the lab's Rummage).
- **A layout transform that rotates in a larger slot.** A `LayoutTransformControl` that rotates or skews its child and stretches is arranged by Avalonia in the largest rectangle its transform fits in the slot, which the browser cannot compute; the web draws the child at the corner of its transformed bounds and the build warns at the control's place. A scale is placed as Avalonia places it (LAYOUT-251).
- **A rounded rectangle with a gradient or dashed stroke at a style's size.** It is drawn at its compiled size and the build warns at its place; with no stroke or a solid one it follows the style's size (MEDIA-284).
- **The segments of a native date or time field.** A `DatePicker`, `TimePicker` or `CalendarDatePicker` is the browser's date or time input, which draws its day, month, hour and minute in its own shadow tree and in the visitor's locale, where Avalonia draws its own texts; the value is the same, the segments' text and places are the browser's (the conformance matrix's `native-date-fields` limits). A calendar date picker's calendar glyph and today's day in it are not the browser's: they are drawn over the input's end as Fluent draws them, at its left where the picker flows right to left, so its limit covers the date's text only.
- **Generic font families.** A family list ending in `monospace` or `serif` resolves to the visitor's font of that kind on the web; Avalonia has no generic families and falls back to its default sans (the lab's Ticker), so the web is the closer one here.

## Summary

| Kind | Constructs | equal | different | unmeasured | not supported | n/a |
| --- | --- | --- | --- | --- | --- | --- |
| Controls | 139 | 16 | 3 | 98 | 0 | 22 |
| States | 75 | 6 | 4 | 29 | 13 | 23 |
| Panels and layout properties | 112 | 20 | 0 | 61 | 22 | 9 |
| Text | 38 | 4 | 0 | 24 | 10 | 0 |
| Selectors | 13 | 0 | 0 | 13 | 0 | 0 |
| Styles, themes and resources | 11 | 0 | 1 | 10 | 0 | 0 |
| Bindings | 14 | 8 | 0 | 6 | 0 | 0 |
| Templates | 10 | 1 | 0 | 7 | 1 | 1 |
| Transitions and animations | 63 | 0 | 0 | 54 | 9 | 0 |
| Markup extensions | 8 | 1 | 0 | 5 | 2 | 0 |
| Brushes, effects and transforms | 29 | 16 | 0 | 6 | 2 | 5 |
| Events | 38 | 0 | 1 | 14 | 22 | 1 |
| **Total** | **550** | **72** | **9** | **327** | **81** | **61** |

## Controls (`control`)

Every public control of `Avalonia.Controls`, with its states checked by the bench. The web column of `docs/controls.md` says how each is written.

| Construct | Status | Reason | Criteria and evidence |
| --- | --- | --- | --- |
| `Avalonia.Controls.AutoCompleteBox` | unmeasured | `<input>` with pattern, `type=number` or a `<datalist>` | TEXT-14, TEXT-15 |
| `Avalonia.Controls.Border` | equal | Flex and CSS grid, borders (a thickness keeps its width without a brush; a rounded gradient border around no fill a `::before` ring masked to the border band), scrolling | LAYOUT-04, LAYOUT-21, LAYOUT-22, LAYOUT-27, LAYOUT-52, bench:/border |
| `Avalonia.Controls.Button` | unmeasured | `<button type=submit>` running the command on post; content that is not bound takes its typed data template; its content's looks in the button's states (`Button.link:pointerover TextBlock`) are rules under its `:hover` and `:active` | BUTTONS-01, BUTTONS-04, BUTTONS-05, BUTTONS-21, BUTTONS-132, MOTION-04, BUTTONS-134, BUTTONS-208, TEXT-175 |
| `Avalonia.Controls.ButtonSpinner` | unmeasured | Box with its content and increase and decrease submit buttons raising `Spin` on post | BUTTONS-14 |
| `Avalonia.Controls.Calendar` | unmeasured | Static month, year or decade table of the dates Avalonia computed | RANGES-06, RANGES-07 |
| `Avalonia.Controls.CalendarDatePicker` | unmeasured | `<input type=date>` bound to `SelectedDate`, posted as it changes when bound two way; the browser writes the date in the visitor's language, not in `CurrentCulture` (`1/8/2027` on the desktop in English, `8/1/2027` in Spanish; the same field in the browser's own order in both) | RANGES-08, RANGES-09, RANGES-61 |
| `Avalonia.Controls.Canvas` | equal | A box at the size Avalonia arranges it at (`contain:size`, none on a side an unsized canvas is given none; filling its cell otherwise) holding one `<svg>` in its flow over what the canvas and its children draw, placed by its margins where that area starts with a view box from there, so user units are the canvas's pixels: each shape where the canvas arranges it, in `ZIndex` order, as its rendered geometry, a shape its styles animate or ease in a `<g>` with its class; with a background, only its box and its children take the pointer. A canvas holding controls, shapes placed by a binding, or an items control's items (`ItemsPanel`) is a positioned box (`isolation:isolate`) whose children are each written by their own writer as an absolutely positioned box at `Canvas.Left`/`Top` (else `Right`/`Bottom`) with its `z-index`, a bound place, the child's or its container style's, in its inline style, its `DoubleTransition`s on those properties as CSS transitions; the bench's vectors page matches 99.3% of content pixels (antialiased edges) | MEDIA-01, MEDIA-11, MEDIA-16, MEDIA-18, MEDIA-19, MEDIA-25, MEDIA-26, MEDIA-27, MEDIA-28, MEDIA-29, MOTION-39, bench:/controls/vectors, MEDIA-50, MEDIA-51 |
| `Avalonia.Controls.Carousel` | unmeasured | Horizontal scroll-snap slides; the selected slide is the initial scroll target | ITEMS-08 |
| `Avalonia.Controls.CarouselPage` | unmeasured | A horizontal scroll-snap strip of pages starting at the selected one | NAVIGATION-19 |
| `Avalonia.Controls.CheckBox` | equal | `<input type=checkbox>` (Fluent's 20 px box) in a `<label>` at least `MinHeight` tall, the disabled foreground when disabled; three-state as three cycling radios | BUTTONS-03, BUTTONS-15, BUTTONS-18, BUTTONS-19 |
| `Avalonia.Controls.ComboBox` | equal | `<select>` with `<option>`s keyed by index and the selected item matched as Avalonia matches it, as tall as Avalonia lays it out; a two-way selection posts when it changes | ITEMS-01, ITEMS-13, ITEMS-16, ITEMS-18, BUTTONS-209 |
| `Avalonia.Controls.ComboBoxItem` | unmeasured | Part of `ComboBox` (`<option>`) | ITEMS-01 |
| `Avalonia.Controls.CommandBar` | unmeasured | `<menu>` toolbar; secondary commands in a "more" popover menu | NAVIGATION-10 |
| `Avalonia.Controls.CommandBarButton` | equal | Submitting `<button>` with icon (at its own size) and label | NAVIGATION-10, NAVIGATION-22 |
| `Avalonia.Controls.CommandBarSeparator` | unmeasured | `<li role="separator">` in the toolbar, `<hr>` in the overflow menu | NAVIGATION-10 |
| `Avalonia.Controls.CommandBarToggleButton` | unmeasured | `<label>` with a checkbox field | NAVIGATION-11 |
| `Avalonia.Controls.ContentControl` | unmeasured | Flex and CSS grid, borders, scrolling | LAYOUT-06 |
| `Avalonia.Controls.ContentPage` | equal | `<section>` with its top bar, content (inset by its theme template's margins) and bottom bar | NAVIGATION-15, NAVIGATION-23, bench:/border |
| `Avalonia.Controls.ContextMenu` | n/a | Opens on right click or long press, which no HTML or CSS mechanism can bind to a popover without script; the browser keeps its own context menu. Put the commands in a `MenuFlyout` on a button |  |
| `Avalonia.Controls.Control` | unmeasured | Its template; a self-drawn control is an inline SVG recorded from its `Render` (solid fills, strokes, glyph outlines, transforms, geometry clips, opacity), or a PNG of its Avalonia render otherwise | LAYOUT-20, LAYOUT-23, LAYOUT-25, LAYOUT-26 |
| `Avalonia.Controls.DataValidationErrors` | unmeasured | Error messages in `<div role="alert">` after the field, rendered after a post | NAVIGATION-13 |
| `Avalonia.Controls.DatePicker` | unmeasured | `<input type=date>` bound to `SelectedDate`, posted as it changes when bound two way; the browser writes the date in the visitor's language, not in `CurrentCulture` | RANGES-10, RANGES-11, RANGES-61 |
| `Avalonia.Controls.DatePickerPresenter` | n/a | Flyout of `DatePicker`; the browser's native date picker replaces it |  |
| `Avalonia.Controls.Decorator` | unmeasured | Flex and CSS grid, borders, scrolling | LAYOUT-06 |
| `Avalonia.Controls.DockPanel` | unmeasured | CSS grid with a track per docked child | LAYOUT-08 |
| `Avalonia.Controls.DrawerPage` | unmeasured | `<aside popover>` drawer with a toggle button; inline above `DrawerBreakpointLength` | NAVIGATION-18 |
| `Avalonia.Controls.DropDownButton` | unmeasured | `<button type=button>` with a chevron opening its flyout popover | BUTTONS-11 |
| `Avalonia.Controls.Embedding.EmbeddableControlRoot` | n/a | Native embedding |  |
| `Avalonia.Controls.Expander` | unmeasured | `<details>`/`<summary>`; a `CrossFade` content transition fades `::details-content` | NAVIGATION-02, MOTION-112 |
| `Avalonia.Controls.Expander` | unmeasured | `<details>`/`<summary>`; Fluent's theme expanding down is drawn from its template (48 px header, trailing chevron turned while open, bordered content), the other directions keep a leading chevron | NAVIGATION-02, NAVIGATION-129 |
| `Avalonia.Controls.ExperimentalAcrylicBorder` | unmeasured | Its tint over its luminosity color at the material's opacity, as Skia draws it | LAYOUT-18 |
| `Avalonia.Controls.FlexPanel` | unmeasured | A CSS flexbox with the panel's direction, wrapping, alignments and gaps, and each child's `Flex` order, grow, shrink, basis and alignment | LAYOUT-103 |
| `Avalonia.Controls.FlyoutPresenter` | unmeasured | Anchored `<div popover class="fly">` with the presenter look | NAVIGATION-07 |
| `Avalonia.Controls.Grid` | unmeasured | Flex and CSS grid, borders, scrolling | LAYOUT-02 |
| `Avalonia.Controls.GridSplitter` | unmeasured | A static `role="separator"`; resizing needs script | LAYOUT-11 |
| `Avalonia.Controls.GroupBox` | unmeasured | `<fieldset>` with a `<legend>` | LAYOUT-15 |
| `Avalonia.Controls.HyperlinkButton` | unmeasured | `<a href>` | BUTTONS-02 |
| `Avalonia.Controls.Image` | unmeasured | `<img>` from the address the app serves its image file at, a PNG data URI for a bitmap no file decodes to, or a lazy `<img src>` for a URL in AsyncImageLoader's `ImageLoader.Source`; `alt` from the automation name, `object-fit` from `Stretch`; a `Source` bound to a bitmap, through a converter or not, is planned, its address and size slots; `RenderOptions.BitmapInterpolationMode="None"` as `image-rendering:pixelated` | MEDIA-06, MEDIA-09, MEDIA-30, MEDIA-36, MEDIA-47, MEDIA-59, MEDIA-60, MEDIA-61, MEDIA-131 |
| `Avalonia.Controls.InputPaneAwareDecorator` | unmeasured | Its child, as a `Decorator`; a page has no input pane | LAYOUT-06 |
| `Avalonia.Controls.ItemsControl` | unmeasured | The items panel, with the item template as a repeat slot | ENGINE-04, ITEMS-150 |
| `Avalonia.Controls.Label` | unmeasured | Text element; `Label` is a `<label>` for its target; a target without `a:Web.Id` gets an id the label names with `for`, beside its `accesskey` | TEXT-07, TEXT-176 |
| `Avalonia.Controls.LayoutTransformControl` | unmeasured | A box of the transformed size with the child transformed inside | LAYOUT-13 |
| `Avalonia.Controls.ListBox` | unmeasured | Hidden radios (single) or checkboxes (multiple) in `<label>`s with the Fluent selected look; a two-way selection posts when it changes | ITEMS-02, ITEMS-03, ITEMS-04, ITEMS-18 |
| `Avalonia.Controls.ListBoxItem` | unmeasured | A `<label>` with a hidden radio or checkbox, selected look under `:has(:checked)`; clipped as Fluent clips it | ITEMS-02, ITEMS-03, ITEMS-04, LAYOUT-190 |
| `Avalonia.Controls.ListBox` | unmeasured | Hidden radios (single) or checkboxes (multiple) in `<label>`s with the Fluent selected look; a two-way selection posts when it changes; the selected item is scrolled into view as Avalonia's `AutoScrollToSelectedItem` does; a selection by value (`SelectedValueBinding` and a bound `SelectedValue`) is planned and posted through the plan | ITEMS-02, ITEMS-03, ITEMS-04, ITEMS-18, LAYOUT-131, ITEMS-332 |
| `Avalonia.Controls.ListBoxItem` | unmeasured | A `<label>` with a hidden radio or checkbox, selected look under `:has(:checked)` | ITEMS-02, ITEMS-03, ITEMS-04 |
| `Avalonia.Controls.MaskedTextBox` | unmeasured | `<input>` with pattern, `type=number` or a `<datalist>` | TEXT-10, TEXT-11 |
| `Avalonia.Controls.Menu` | unmeasured | `<menu>` toolbar whose items open anchored popover menus | NAVIGATION-03, NAVIGATION-06 |
| `Avalonia.Controls.MenuFlyoutPresenter` | unmeasured | Anchored `<div popover class="menu">` of menu items | NAVIGATION-04 |
| `Avalonia.Controls.MenuItem` | unmeasured | Submitting `<button>`, `<a>` link or a button opening a nested popover; icon, gesture, check, separators | NAVIGATION-04, NAVIGATION-05, NAVIGATION-06 |
| `Avalonia.Controls.NativeControlHost` | n/a | Hosts a native OS control |  |
| `Avalonia.Controls.NativeMenuBar` | n/a | Native OS menu bar |  |
| `Avalonia.Controls.NavigationPage` | unmeasured | `<header>` bar with the current page title and a back link (`a:Web.Href`); the stack is the browser history | NAVIGATION-16 |
| `Avalonia.Controls.Notifications.NotificationCard` | unmeasured | `<div role="status">` card with the type color bar | NAVIGATION-09 |
| `Avalonia.Controls.Notifications.WindowNotificationManager` | unmeasured | The cards a post showed, in a manual popover at the manager's corner; cards render through NotificationCard | ENGINE-147, SSR-155 |
| `Avalonia.Controls.NumericUpDown` | unmeasured | `<input>` with pattern, `type=number` or a `<datalist>` | TEXT-12, TEXT-13 |
| `Avalonia.Controls.PageNavigationHost` | unmeasured | Its page in its place | NAVIGATION-20 |
| `Avalonia.Controls.Panel` | unmeasured | One-cell CSS grid overlaying its children; the children of a panel holding one with a render transform are lifted to its layer (`z-index:var(--aioros-focus)`, 0 at rest), so the browser paints them in their order as Avalonia does, and the one that is or holds the focused element takes 1, so its focus ring stays visible | LAYOUT-07, LAYOUT-104, LAYOUT-105 |
| `Avalonia.Controls.PathIcon` | unmeasured | Inline `<svg>` filled with `currentColor` | MEDIA-03 |
| `Avalonia.Controls.PipsPager` | unmeasured | Hidden radios as pips, previous and next as submit buttons | ITEMS-10 |
| `Avalonia.Controls.Presenters.ContentPresenter` | n/a | Template plumbing: its content is written in its place |  |
| `Avalonia.Controls.Presenters.ItemsPresenter` | n/a | Template plumbing: its panel is written in its place |  |
| `Avalonia.Controls.Presenters.ScrollContentPresenter` | n/a | Template plumbing of ScrollViewer |  |
| `Avalonia.Controls.Presenters.TableViewCellsPresenter` | n/a | Template plumbing of TableView |  |
| `Avalonia.Controls.Presenters.TableViewColumnHeadersPresenter` | n/a | Template plumbing of TableView |  |
| `Avalonia.Controls.Presenters.TextPresenter` | n/a | Template plumbing of TextBox |  |
| `Avalonia.Controls.Primitives.AccessText` | unmeasured | Text element; `Label` is a `<label>` for its target; its mnemonic is its button's `accesskey`, the marker hidden | TEXT-06, TEXT-175 |
| `Avalonia.Controls.Primitives.AdornerLayer` | unmeasured | An element's adorner as a box laid over it with CSS anchor positioning | LAYOUT-128 |
| `Avalonia.Controls.Primitives.CalendarButton` | unmeasured | Part of `Calendar`: a month or year cell of its table | RANGES-07 |
| `Avalonia.Controls.Primitives.CalendarDayButton` | unmeasured | Part of `Calendar`: a day cell of its table | RANGES-06 |
| `Avalonia.Controls.Primitives.CalendarItem` | unmeasured | Part of `Calendar`: its header and table | RANGES-06, RANGES-07 |
| `Avalonia.Controls.Primitives.DateTimePickerPanel` | n/a | Scrolling column of the date and time flyouts; the browser's native pickers replace it |  |
| `Avalonia.Controls.Primitives.HeaderedContentControl` | unmeasured | Its Fluent template (header row above content), or its own template, inside a flyout too | LAYOUT-16, NAVIGATION-26 |
| `Avalonia.Controls.Primitives.HeaderedItemsControl` | unmeasured | No theme in Fluent: generic template path | ITEMS-11 |
| `Avalonia.Controls.Primitives.HeaderedSelectingItemsControl` | unmeasured | No theme in Fluent: generic template path | ITEMS-11 |
| `Avalonia.Controls.Primitives.OverlayLayer` | n/a | Internal overlay layer |  |
| `Avalonia.Controls.Primitives.OverlayPopupHost` | n/a | Internal popup host |  |
| `Avalonia.Controls.Primitives.Popup` | equal | A popup the page declares is an anchored popover on its `PlacementTarget` (else the control that holds it), placed as Avalonia places it, open in every answer while `IsOpen` and light dismissed only when the popup is; a template's popup is written by the control that owns it (flyouts, menus, tool tips, pickers); a bound `IsOpen` is planned open and closed | NAVIGATION-130, NAVIGATION-140 |
| `Avalonia.Controls.Primitives.PopupRoot` | n/a | Native popup window |  |
| `Avalonia.Controls.Primitives.ScrollBar` | unmeasured | Nothing: the browser draws the scroll bars | RANGES-14 |
| `Avalonia.Controls.Primitives.SelectingItemsControl` | unmeasured | No theme in Fluent: generic template path | ITEMS-11 |
| `Avalonia.Controls.Primitives.TabStrip` | unmeasured | CSS-only tabs: hidden radios in tab `<label>`s; a two-way selection posts when it changes | ITEMS-06, ITEMS-18 |
| `Avalonia.Controls.Primitives.TabStripItem` | unmeasured | A tab `<label>` with a hidden radio and the Fluent pipe | ITEMS-06 |
| `Avalonia.Controls.Primitives.TemplatedControl` | unmeasured | Any control: its template is rendered; an app's control in a bound list's items is learned by the values its items take (flags, keyed values, brushes and geometries by what the page writes of them; a text its template shows is a slot), from every item the model holds, a tab's lists included; a value no item held as the page was compiled (a string the control maps to pseudo-classes in its own code) is answered by the engine, correct but off the plan: an enum names every value | LAYOUT-20, ITEMS-330, ITEMS-331 |
| `Avalonia.Controls.Primitives.TextSelectionHandle` | n/a | Touch text selection handle |  |
| `Avalonia.Controls.Primitives.TextSelectorLayer` | n/a | Touch text selection layer |  |
| `Avalonia.Controls.Primitives.Thumb` | unmeasured | Part of `Slider`: the range input's thumb, styled in CSS | RANGES-03 |
| `Avalonia.Controls.Primitives.ToggleButton` | unmeasured | `<label>` with a hidden checkbox and the checked look by `:has(:checked)` | BUTTONS-07 |
| `Avalonia.Controls.Primitives.Track` | unmeasured | Part of `Slider`: the range input's track and fill, styled in CSS | RANGES-03 |
| `Avalonia.Controls.Primitives.UniformGrid` | unmeasured | Flex and CSS grid, borders, scrolling | LAYOUT-03 |
| `Avalonia.Controls.Primitives.VisualLayerManager` | n/a | Internal layer manager |  |
| `Avalonia.Controls.ProgressBar` | unmeasured | `<progress>`, determinate or indeterminate, with its text; a color the model gives, also through a converter, in its inline `--pf` | RANGES-04, RANGES-05, RANGES-40, RANGES-41, RANGES-170, RANGES-171 |
| `Avalonia.Controls.RadioButton` | unmeasured | `<input type=radio>` in a `<label>`, one name per group; a text content bound to an item (`Content="{Binding}"`) is a slot, as for a check box and a switch | BUTTONS-08, BUTTONS-09, BUTTONS-320 |
| `Avalonia.Controls.RefreshContainer` | unmeasured | Its content only, in a box that takes the container's place: pull to refresh is the browser's reload, which renders the page again, unless the page's code handles `RefreshRequested`: then a finger's pull from the content's edge (a mouse's where `IsMouseEnabled`) past 80 px, 0.8 of the visualizer's 100, posts it and the server raises it with its deferral, as `RequestRefresh` does from code; the browser's own pull is kept off the content, and the visualizer is not drawn | NAVIGATION-14, POINTER-15, POINTER-16 |
| `Avalonia.Controls.RefreshVisualizer` | n/a | Pull-to-refresh indicator: the browser draws its own when the page is pulled to reload |  |
| `Avalonia.Controls.RelativePanel` | different | Absolute positioning with CSS anchors, centered with auto margins; on ControlCatalog's RelativePanel page every box now sits where its references sit (chained `Below`, `Above` and `AlignRightWith` included), but the whole panel is 57.5 px higher than in Avalonia, whose `ScrollViewer` centers the fixed-height panel in its viewport (see `ScrollViewer`) | LAYOUT-09, bench:/relativepanel |
| `Avalonia.Controls.RepeatButton` | unmeasured | `<button type=submit>` the browser presses again after `Delay` and then every `Interval` while the pointer or Space holds it, and once more on release, as Avalonia's timer clicks, one post at a time with the presses made meanwhile sent in turn | BUTTONS-06, BUTTONS-330 |
| `Avalonia.Controls.ReversibleStackPanel` | unmeasured | Flex with a reversed direction | LAYOUT-10 |
| `Avalonia.Controls.ScrollViewer` | different | Flex and CSS grid, borders, scrolling (a `Hidden` bar's axis scrolls with no bar, `scrollbar-width:none`); a child smaller than the viewport is arranged in the viewport by Avalonia (a fixed-height child is centered vertically), while the web keeps it at the top | LAYOUT-05, LAYOUT-80, bench:/relativepanel |
| `Avalonia.Controls.SelectableTextBlock` | unmeasured | Text element; `Label` is a `<label>` for its target; `Inlines` a converter builds from the model are a slot, rebuilt by the converter for each render, as for a `TextBlock` | TEXT-05, TEXT-200 |
| `Avalonia.Controls.Separator` | unmeasured | `<hr>` with the theme stroke | LAYOUT-14 |
| `Avalonia.Controls.Shapes.Arc` | unmeasured | Inline `<svg>` path of its geometry laid out at its size; its rendered geometry inside a `Canvas`; a bound start or sweep angle is followed by the plan, its element computed as Avalonia's `CreateDefiningGeometry` and Skia's `ArcTo` give it | MEDIA-05, MEDIA-12, MEDIA-257 |
| `Avalonia.Controls.Shapes.Ellipse` | equal | A CSS box with `border-radius:50%` (a gradient stroke without a fill masked to its border band, as a border image would be square); an `<svg>` `<ellipse>` inset by half its stroke inside a `Canvas` or with a size and a gradient | MEDIA-04, MEDIA-12, MEDIA-15, MEDIA-17, MEDIA-20, LAYOUT-52, bench:/controls/vectors, MEDIA-127 |
| `Avalonia.Controls.Shapes.Line` | equal | Inline `<svg>` path of its geometry with Avalonia's pen (miter limit 10, caps, dashes) | MEDIA-05, MEDIA-12, MEDIA-13, bench:/controls/vectors, MEDIA-46, MEDIA-50 |
| `Avalonia.Controls.Shapes.Path` | equal | Inline `<svg>` path from the Skia geometry, view box from `Stretch`; its rendered geometry inside a `Canvas`; gradients on Avalonia's targets; `Stretch="None"` at its own coordinates, its own box as its view; a geometry a converter gives learned per value, its gradient laid on its bounds; bound data followed inside a `Canvas` of shapes too, the canvas drawn over its own area | MEDIA-02, MEDIA-12, MEDIA-13, MEDIA-14, MEDIA-18, bench:/controls/vectors, MEDIA-46, MEDIA-49, MEDIA-51, MEDIA-134, MEDIA-135, MEDIA-136, MEDIA-259, MEDIA-273 |
| `Avalonia.Controls.Shapes.Polygon` | equal | Inline `<svg>` path of its geometry; a `<polygon>` of its points (bound points followed) inside a `Canvas` | MEDIA-05, MEDIA-12, bench:/controls/vectors |
| `Avalonia.Controls.Shapes.Polyline` | equal | Inline `<svg>` path of its geometry; a `<polyline>` of its points (bound points followed, through a converter too) inside a `Canvas`; points bound to other controls' bounds drawn once the page is laid out; a relative gradient stroke over bound points spans each geometry's widened bounds | MEDIA-05, MEDIA-13, MEDIA-19, bench:/controls/vectors, MEDIA-46, MEDIA-49, MEDIA-133, MEDIA-258, MEDIA-274 |
| `Avalonia.Controls.Shapes.Rectangle` | equal | A CSS box (fill, stroke as border, radius; a gradient stroke as a gradient layer under the fill); an `<svg>` `<rect>` inset by half its stroke inside a `Canvas` or with a size and a gradient; one as thin as its stroke as the path of its outline | MEDIA-04, MEDIA-11, MEDIA-12, MEDIA-14, MEDIA-17, LAYOUT-52, bench:/controls/vectors, MEDIA-128 |
| `Avalonia.Controls.Shapes.Sector` | unmeasured | Inline `<svg>` path of its geometry laid out at its size; its rendered geometry inside a `Canvas` | MEDIA-05, MEDIA-12 |
| `Avalonia.Controls.Slider` | unmeasured | `<input type=range>` bound to `Value` on post, with the Fluent track and thumb | RANGES-01, RANGES-02, RANGES-03 |
| `Avalonia.Controls.SplitButton` | unmeasured | Submit button plus a chevron button opening its flyout popover | BUTTONS-12 |
| `Avalonia.Controls.SplitView` | equal | The pane as Avalonia lays it out at every width, or above `a:Web.CollapseBelow` when the app sets it, in each display mode, open or closed, on the left, the right, the top or the bottom, an overlay pane closed by a click outside it and by an Escape from inside the split view; `IsPaneOpen` bound plain or negated, one way or two way (written back when an overlay pane closes); below that breakpoint, a popover drawer | NAVIGATION-01, NAVIGATION-144, NAVIGATION-111, NAVIGATION-112, NAVIGATION-113, NAVIGATION-116, NAVIGATION-117, SSR-534 |
| `Avalonia.Controls.StackPanel` | unmeasured | Flex and CSS grid, borders, scrolling | LAYOUT-01, LAYOUT-24, LAYOUT-107 |
| `Avalonia.Controls.TabControl` | unmeasured | CSS-only tabs: radio labels, the checked label's panel shown; bound tabs take each tab's own look and panel; a two-way selection posts when it changes | ITEMS-05, ITEMS-15, ITEMS-17, ITEMS-18 |
| `Avalonia.Controls.TabItem` | unmeasured | A tab `<label>` and its `.tp` panel | ITEMS-05 |
| `Avalonia.Controls.TabbedPage` | unmeasured | CSS-only tabs: radio buttons of one field, the checked one shows its page | NAVIGATION-17 |
| `Avalonia.Controls.TableView` | unmeasured | `<table>` with `<colgroup>`, `<thead>` and a row repeat | ITEMS-09 |
| `Avalonia.Controls.TableViewCell` | unmeasured | `<td>` | ITEMS-09 |
| `Avalonia.Controls.TableViewColumnHeader` | unmeasured | `<th>` | ITEMS-09 |
| `Avalonia.Controls.TableViewRow` | unmeasured | `<tr>` with the Fluent row look | ITEMS-09 |
| `Avalonia.Controls.TextBlock` | equal | Text element (`div`, `h1`, `h2` by class) with Avalonia's line height and font; inlines as spans | TEXT-01, TEXT-16, TEXT-17, bench:/controls/text |
| `Avalonia.Controls.TextBox` | unmeasured | `<input>` or `<textarea>`, as wide as its text without a width (`field-sizing`); a box that wraps without accepting returns is a `<textarea>` kept to one line by the page's script; two-way bound on post | TEXT-02, TEXT-03, TEXT-107 |
| `Avalonia.Controls.ThemeVariantScope` | unmeasured | Its subtree resolved in its variant, with `color-scheme` | LAYOUT-17, LAYOUT-108 |
| `Avalonia.Controls.TickBar` | unmeasured | Part of `Slider`: ticks drawn as a CSS gradient across the track | RANGES-15 |
| `Avalonia.Controls.TimePicker` | unmeasured | `<input type=time>` bound to `SelectedTime`, posted as it changes when bound two way; on `ClockIdentifier="24HourClock"` a 24-hour text field (`HH:mm`), since the browser's time input follows the visitor's locale | RANGES-12, RANGES-13, RANGES-61, RANGES-62 |
| `Avalonia.Controls.TimePickerPresenter` | n/a | Flyout of `TimePicker`; the browser's native time picker replaces it |  |
| `Avalonia.Controls.ToggleSplitButton` | unmeasured | Toggle label plus a chevron button opening its flyout popover | BUTTONS-13 |
| `Avalonia.Controls.ToggleSwitch` | unmeasured | `<input type=checkbox role=switch>` drawn as the Fluent switch | BUTTONS-10 |
| `Avalonia.Controls.ToolTip` | unmeasured | `<span role="tooltip">` shown by CSS on hover and focus, anchored to the control | NAVIGATION-08 |
| `Avalonia.Controls.TransitioningContentControl` | unmeasured | Its content in an element naming its `PageTransition`; when an answer changes the content, the browser cross-fades or slides the old content out and the new one in with the transition's duration and easings, a composite transition's parts at once, and nothing for the first content, the same content or reduced motion; a bound content is planned like a content control's | NAVIGATION-12, NAVIGATION-114, NAVIGATION-115, NAVIGATION-118, LAYOUT-106, LAYOUT-125, ENGINE-586 |
| `Avalonia.Controls.TreeView` | unmeasured | Nested `<ul>` with `<details>`/`<summary>`; a bound tree is planned to any depth, each row indented by its depth; a click on a branch's header selects it and its chevron toggles it, as on the desktop; the selected item posts when bound two way or handled, and a bound tree whose items' `IsExpanded` is bound two way posts each toggle and is answered by the engine; a bound `SelectedItem` is planned, each row selected while it is the model's item | ITEMS-07, ITEMS-70, ITEMS-208, ITEMS-209, ITEMS-334 |
| `Avalonia.Controls.TreeViewItem` | unmeasured | `<li>`: `<details open>` when expanded, a row for leaves | ITEMS-07 |
| `Avalonia.Controls.UserControl` | unmeasured | Flex and CSS grid, borders, scrolling | LAYOUT-06 |
| `Avalonia.Controls.Viewbox` | equal | `<svg>` view box scaling its child in a `<foreignObject>`; a canvas of shapes inside draws as Avalonia draws it (Pictor's icon: 0.5% of pixels off in Chromium, 1.7% in Firefox, against its SVG); a child that shows the model's values keeps the plan: it is written at its own size and the fit module scales it in the browser by Avalonia's `CalculateScaling` from its laid-out size, each axis getting its room as Avalonia measures it there (unbounded along a stack, in a canvas or a grid's automatic track, its stretched slot, or its slot measured), within 1% of the desktop render's pixels in every parent for models of different lengths; an unstretched one (`Stretch="None"`) needs no script, its child placed by flex alignment with `safe` keeping an overflowing child at its origin. A stretched one cannot be fitted by CSS alone, so without JavaScript its child shows unscaled: the scale is the room divided by the child's own size, and CSS has no value for an element's content size that a transform, `scale` or `zoom` can take. Container query units give a container's size, but a size container cannot take its content's size; `anchor-size()` measures an element but is only valid in sizing, inset and margin properties; and dividing one length by another (typed arithmetic) ships in Chromium only and would still need that content size as a value | MEDIA-07, MEDIA-18, MEDIA-37, MEDIA-40, MEDIA-42, bench:/controls/vectors, MEDIA-132 |
| `Avalonia.Controls.VirtualizingCarouselPanel` | unmeasured | Written by its `Carousel` as scroll-snap slides | ITEMS-08 |
| `Avalonia.Controls.VirtualizingStackPanel` | unmeasured | Every item realized, as a flex stack | LAYOUT-19 |
| `Avalonia.Controls.Window` | n/a | The host window; the page is its content |  |
| `Avalonia.Controls.WindowBase` | n/a | Base of windows |  |
| `Avalonia.Controls.WrapPanel` | different | Flex wrap; a centered `WrapPanel` is as wide as its widest row in Avalonia, but CSS cannot shrink-wrap wrapped content, so with a `MaxWidth` it takes the whole `MaxWidth` (ControlCatalog's TextBlock page: 680 px against 660, texts 10 px to the left) | LAYOUT-03, bench:/textblock |

## States (`state`)

Pseudo-classes declared with `[PseudoClasses]` on Avalonia's public types.

| Construct | Status | Reason | Criteria and evidence |
| --- | --- | --- | --- |
| `:blackout` | not supported | Blackout dates of a `Calendar` are not marked |  |
| `:bottom` | equal | The split view's pane below the content, its length as its height, as Avalonia's `:bottom` template lays it out in each display mode | NAVIGATION-117 |
| `:bottomcenter` | n/a | Position of a window notification host; cards render through `NotificationCard` |  |
| `:bottomleft` | n/a | Position of a window notification host; cards render through `NotificationCard` |  |
| `:bottomright` | n/a | Position of a window notification host; cards render through `NotificationCard` |  |
| `:btnfocused` | n/a | Keyboard focus inside Avalonia's calendar; the web calendar is a static table |  |
| `:calendardisabled` | not supported | A disabled `Calendar`'s look is not written |  |
| `:checked` | unmeasured | The checked look follows a hidden input through `:has(:checked)` | BUTTONS-07, BUTTONS-13, NAVIGATION-11 |
| `:closed` | unmeasured | The closed pane is the popover drawer's default | NAVIGATION-01 |
| `:compactinline` | equal | The pane keeps its compact column while closed, as Avalonia lays it out | NAVIGATION-111 |
| `:compactoverlay` | equal | The compact column beside the content, the open pane over it | NAVIGATION-111 |
| `:dayfocused` | n/a | Keyboard focus inside Avalonia's calendar; the web calendar is a static table |  |
| `:detail-is-navpage` | not supported | DrawerPage with a NavigationPage detail is written as its parts only |  |
| `:disabled` | unmeasured | The disabled look is Avalonia's at compile time; the element carries `disabled`, and no state look applies to it | ENGINE-28, ENGINE-57, BUTTONS-01, BUTTONS-19, TEXT-08 |
| `:down` | unmeasured | The expand direction is Avalonia's look at compile time | NAVIGATION-02 |
| `:dragging` | n/a | Dragging a `ToggleSwitch` knob; the browser toggles the checkbox on click |  |
| `:dropdownopen` | n/a | The browser draws the open `<select>` list or `<datalist>` suggestions |  |
| `:empty` | unmeasured | Empty content or lists are written as Avalonia renders them; a `TextBox` placeholder is `::placeholder` | ENGINE-19 |
| `:error` | unmeasured | Validation errors after a post; error notification cards | NAVIGATION-13, NAVIGATION-09 |
| `:expanded` | unmeasured | `<details open>` | NAVIGATION-02 |
| `:first-page` | unmeasured | The previous button is hidden on the first page | ITEMS-10 |
| `:flyout-open` | not supported | The button's look while its popover is open is not written |  |
| `:focus` | different | Text boxes carry Fluent's focused look under `:focus`; other controls keep the browser's focus ring, which Avalonia's capture never draws (its focus adorner needs real keyboard focus), so with focus forced on every enabled element the Gallery's text colors match 84.3% (90.8% in the normal state) and content pixels 91.7% (98.0%) | TEXT-09, ENGINE-55, ENGINE-57, bench:/controls/text |
| `:focus-visible` | different | Some looks are written under `:focus-visible`; Avalonia's focus adorner is not drawn, and the browser draws its own outline (measured with `:focus` in the bench's focus state) | ENGINE-55, bench:/controls/buttons |
| `:focus-within` | unmeasured | Used for tool tips shown on keyboard focus | NAVIGATION-08 |
| `:fullscreen` | n/a | Window chrome drawn by Avalonia; on the web the browser draws the window |  |
| `:has-border` | n/a | Window chrome drawn by Avalonia; on the web the browser draws the window |  |
| `:has-close` | n/a | Window chrome drawn by Avalonia; on the web the browser draws the window |  |
| `:has-fullscreen` | n/a | Window chrome drawn by Avalonia; on the web the browser draws the window |  |
| `:has-maximize` | n/a | Window chrome drawn by Avalonia; on the web the browser draws the window |  |
| `:has-minimize` | n/a | Window chrome drawn by Avalonia; on the web the browser draws the window |  |
| `:has-shadow` | n/a | Window chrome drawn by Avalonia; on the web the browser draws the window |  |
| `:has-title` | n/a | Window chrome drawn by Avalonia; on the web the browser draws the window |  |
| `:has-titlebar` | n/a | Window chrome drawn by Avalonia; on the web the browser draws the window |  |
| `:hasnodate` | unmeasured | An empty `<input type=date>` shows the browser's own placeholder | RANGES-10 |
| `:hasnotime` | unmeasured | An empty `<input type=time>` shows the browser's own placeholder | RANGES-12 |
| `:hasweeknumbers` | not supported | A calendar's week numbers (Avalonia 12.2) are not written |  |
| `:horizontal` | unmeasured |  | RANGES-03, ITEMS-10 |
| `:icon` | unmeasured | Menu item with an icon | NAVIGATION-05 |
| `:inactive` | unmeasured | Days of other months marked inactive | RANGES-06 |
| `:indeterminate` | unmeasured |  | BUTTONS-15, RANGES-05 |
| `:information` | unmeasured | Card color bar by notification type | NAVIGATION-09 |
| `:inline` | equal | Inline pane above the breakpoint, its column closed to no width | NAVIGATION-01, NAVIGATION-111 |
| `:last-page` | not supported | The next button is not hidden on the last page |  |
| `:left` | unmeasured | Expand direction, spinner location or split view pane placement, as Avalonia lays it out | NAVIGATION-02, BUTTONS-14, NAVIGATION-111 |
| `:lightDismiss` | unmeasured | Light dismiss is the popover's own behavior; an open overlay pane closes on a click outside it, under its light-dismiss fill, and on Escape | NAVIGATION-01, NAVIGATION-113, NAVIGATION-116 |
| `:maximized` | n/a | Window chrome drawn by Avalonia; on the web the browser draws the window |  |
| `:nav-bar-compact` | not supported | NavigationPage bar modes are not written |  |
| `:nav-bar-inset` | not supported | NavigationPage bar modes are not written |  |
| `:normal` | n/a | Window chrome drawn by Avalonia; on the web the browser draws the window |  |
| `:open` | unmeasured | Popovers open in the browser; the open look of the opener is not written | NAVIGATION-01, NAVIGATION-06, NAVIGATION-08 |
| `:overlay` | equal | The open pane over the content above the breakpoint, a popover drawer below it | NAVIGATION-01, NAVIGATION-111 |
| `:placement-bottom` | not supported | DrawerPage placement other than the default is not written |  |
| `:placement-right` | not supported | DrawerPage placement other than the default is not written |  |
| `:placement-top` | not supported | DrawerPage placement other than the default is not written |  |
| `:pointerover` | different | Written as `:hover` rules computed by Avalonia with the pseudo-class set, for containers, links and items with state styles; with pointer-over forced on every enabled element the Gallery's text colors match 89.6% against 90.8% in the normal state; the rest is a top-level `MenuItem`, whose highlight follows `:selected` in Avalonia | MOTION-04, TEXT-09, BUTTONS-20, ENGINE-55, ENGINE-57, bench:/controls/buttons |
| `:pressed` | different | Written as `:active` rules computed by Avalonia with the pseudo-class set, selected items included; forced with pointer-over, the Gallery's text colors match 89.8% and content pixels 97.2% (90.8% and 98.0% normal) | MOTION-04, BUTTONS-20, ITEMS-14, ENGINE-55, bench:/controls/items |
| `:radio` | not supported | Radio menu items are written as toggles |  |
| `:right` | unmeasured | Expand direction, spinner location or split view pane placement, as Avalonia lays it out | NAVIGATION-02, BUTTONS-14, NAVIGATION-111 |
| `:selected` | unmeasured | Follows a hidden radio or checkbox, or `aria-selected` on calendar cells | ITEMS-02, ITEMS-05, ITEMS-07, RANGES-06 |
| `:separator` | unmeasured | Menu separators | NAVIGATION-05 |
| `:singleitem` | n/a | Internal marker of Avalonia's items control template |  |
| `:success` | unmeasured | Card color bar by notification type | NAVIGATION-09 |
| `:today` | unmeasured |  | RANGES-06 |
| `:toggle` | unmeasured | Menu item toggle | NAVIGATION-05 |
| `:top` | equal | The split view's pane above the content, its length as its height, as Avalonia's `:top` template lays it out in each display mode | NAVIGATION-117 |
| `:topcenter` | n/a | Position of a window notification host; cards render through `NotificationCard` |  |
| `:topleft` | n/a | Position of a window notification host; cards render through `NotificationCard` |  |
| `:topright` | n/a | Position of a window notification host; cards render through `NotificationCard` |  |
| `:touch-mode` | n/a | Touch-specific `TextBox` look; the browser handles touch input |  |
| `:unchecked` | unmeasured | The unchecked look is the look without `:checked` | BUTTONS-07 |
| `:up` | unmeasured | The expand direction is Avalonia's look at compile time | NAVIGATION-02 |
| `:vertical` | unmeasured | A vertical slider is laid out vertically | RANGES-03 |
| `:visited` | not supported | `HyperlinkButton` visited look is not written as `:visited` |  |
| `:warning` | unmeasured | Card color bar by notification type | NAVIGATION-09 |

## Panels and layout properties (`layout`)

Settable styled and attached properties of the layout types.

| Construct | Status | Reason | Criteria and evidence |
| --- | --- | --- | --- |
| `Border.Background` | equal | `background` with the same color; bound on a border, a panel or a control whose element is its frame (buttons, text boxes, combo boxes), its inline style | LAYOUT-04, LAYOUT-17, ENGINE-159 |
| `Border.BackgroundSizing` | not supported | Always the CSS default (`background-clip:border-box`) |  |
| `Border.BorderBrush` | equal | `border-color` | LAYOUT-04 |
| `Border.BorderThickness` | equal | `border-width` | LAYOUT-04 |
| `Border.BoxShadow` | unmeasured | `box-shadow`; blur radii are defined differently by Skia and CSS | LAYOUT-04, ENGINE-32, MEDIA-130 |
| `Border.CornerRadius` | equal | `border-radius` | LAYOUT-04, ENGINE-36, ENGINE-159 |
| `Canvas.Bottom` | equal | The child is placed at the canvas height minus its height minus the offset, as Avalonia arranges it | MEDIA-11 |
| `Canvas.Left` | equal | The child is placed at its offset; unset means 0 (or `Canvas.Right`) | MEDIA-01, MEDIA-11 |
| `Canvas.Right` | equal | The child is placed at the canvas width minus its width minus the offset, as Avalonia arranges it | MEDIA-11 |
| `Canvas.Top` | equal | The child is placed at its offset; unset means 0 (or `Canvas.Bottom`) | MEDIA-01, MEDIA-11 |
| `ColumnDefinition.MaxWidth` | not supported | Tracks are written from `Width` only (would be `minmax()`) |  |
| `ColumnDefinition.MinWidth` | not supported | Tracks are written from `Width` only (would be `minmax()`) |  |
| `ColumnDefinition.Width` | unmeasured | Pixels, `Auto` as `max-content` (Avalonia measures an `Auto` column with an infinite width; a wrapping text keeps CSS's width of its unwrapped line, where Avalonia takes its widest wrapped line), stars as `minmax(0,Nfr)` | LAYOUT-02, LAYOUT-134 |
| `Decorator.Child` | unmeasured |  | LAYOUT-06 |
| `Decorator.Padding` | unmeasured | `padding` | LAYOUT-04, ENGINE-36, ENGINE-159 |
| `DefinitionBase.SharedSizeGroup` | unmeasured | Each grid is its own CSS grid; a shared column is written at the width Avalonia lays its group out at, never narrower than its content (`minmax(max-content, …)`); in a scope a bound list holds members in, the share module sets each group's widest track, as the browser lays the members out, on the scope (`--aioros-share-<group>`), and the page keeps its plan | LAYOUT-135, LAYOUT-205 |
| `DockPanel.Dock` | unmeasured |  | LAYOUT-08 |
| `DockPanel.HorizontalSpacing` | unmeasured |  | LAYOUT-08 |
| `DockPanel.LastChildFill` | unmeasured |  | LAYOUT-08 |
| `DockPanel.VerticalSpacing` | unmeasured |  | LAYOUT-08 |
| `Grid.Column` | unmeasured |  | LAYOUT-02, ENGINE-31 |
| `Grid.ColumnSpacing` | unmeasured | Written as `column-gap`; no criterion yet |  |
| `Grid.ColumnSpan` | unmeasured |  | LAYOUT-02, ENGINE-31 |
| `Grid.IsSharedSizeScope` | unmeasured | The scope whose groups' widest members size their columns (see `DefinitionBase.SharedSizeGroup`) | LAYOUT-135, LAYOUT-205 |
| `Grid.Row` | unmeasured |  | LAYOUT-02, ENGINE-31 |
| `Grid.RowSpacing` | unmeasured | Written as `row-gap`; no criterion yet |  |
| `Grid.RowSpan` | unmeasured |  | LAYOUT-02, ENGINE-31 |
| `Grid.ShowGridLines` | n/a | Debugging aid of Avalonia's grid |  |
| `InputElement.Cursor` | not supported | The pointer's cursor is the browser's for the element written (would be `cursor`) |  |
| `InputElement.Focusable` | not supported | What takes focus is the element written (a native input, a button, a link); `Focusable` is not written (would be `tabindex`) |  |
| `InputElement.IsEnabled` | equal | `disabled` on the native element with the `:disabled` look Avalonia computes, bound to the model plain, negated (`!Path`) or doubly negated (`!!Path`), and a disabled press refused | ENGINE-28, ENGINE-505, ENGINE-545 |
| `InputElement.IsHitTestVisible` | equal | `pointer-events:none` on the element and, with `!important`, on its descendants, as Avalonia's hit test skips the whole subtree; static or bound to the model, plain or negated | ENGINE-543, ENGINE-544 |
| `InputElement.IsHoldWithMouseEnabled` | unmeasured | Read on the element under the pointer as a posted hold is raised: a mouse holds only where it is set, and its press is a tap elsewhere | POINTER-11 |
| `InputElement.IsHoldingEnabled` | unmeasured | Read on the element under the pointer as a posted hold is raised: where it is off the press is a tap; a long press on a control whose code handles no `Holding` does what the browser does | POINTER-11 |
| `InputElement.IsTabStop` | not supported | The tab order is the document's; `IsTabStop` is not written (would be `tabindex="-1"`), but on a data grid |  |
| `InputElement.TabIndex` | unmeasured | `tabindex` one higher than the `TabIndex` a page sets on a focusable control, so those come first in its order as Avalonia orders them; in a `KeyboardNavigation.TabNavigation="Once"` container only the first tab stop is one, in a `None` one none is; the other modes are the document's order | FOCUS-54 |
| `LayoutTransformControl.LayoutTransform` | unmeasured | Bound: its box and placement per value, around a child of fixed size | LAYOUT-13, LAYOUT-207 |
| `LayoutTransformControl.UseRenderTransform` | not supported | Always written as a layout transform |  |
| `Layoutable.Height` | unmeasured | `height`; a bound height is the inline style of containers, text and controls written with the shared root writer | LAYOUT-24, ENGINE-158, BUTTONS-132 |
| `Layoutable.HorizontalAlignment` | unmeasured | Flex or grid self-alignment | LAYOUT-07, LAYOUT-24, ENGINE-31 |
| `Layoutable.Margin` | unmeasured | `margin` | ENGINE-32, ENGINE-158 |
| `Layoutable.MaxHeight` | not supported | Written only for list boxes, not for any control |  |
| `Layoutable.MaxWidth` | unmeasured | Written as `max-width`, centered when stretched; no criterion yet |  |
| `Layoutable.MinHeight` | not supported | Written only in some control looks, not for any control |  |
| `Layoutable.MinWidth` | unmeasured | Written as `min-width`; no criterion yet |  |
| `Layoutable.UseLayoutRounding` | unmeasured | Avalonia rounds to device pixels; the browser lays out in fractions and snaps at paint |  |
| `Layoutable.VerticalAlignment` | unmeasured | Flex or grid self-alignment | LAYOUT-07, LAYOUT-24, ENGINE-31 |
| `Layoutable.Width` | unmeasured | `width`; a bound width is the inline style of containers, text and controls written with the shared root writer | LAYOUT-24, ENGINE-158 |
| `Panel.Background` | unmeasured | `background` | LAYOUT-07 |
| `RelativePanel.Above` | unmeasured | CSS anchor positioning | LAYOUT-09 |
| `RelativePanel.AlignBottomWith` | unmeasured | CSS anchor positioning | LAYOUT-09 |
| `RelativePanel.AlignBottomWithPanel` | unmeasured | CSS anchor positioning | LAYOUT-09 |
| `RelativePanel.AlignHorizontalCenterWith` | unmeasured | CSS anchor positioning | LAYOUT-09 |
| `RelativePanel.AlignHorizontalCenterWithPanel` | unmeasured | CSS anchor positioning | LAYOUT-09 |
| `RelativePanel.AlignLeftWith` | unmeasured | CSS anchor positioning | LAYOUT-09 |
| `RelativePanel.AlignLeftWithPanel` | unmeasured | CSS anchor positioning | LAYOUT-09 |
| `RelativePanel.AlignRightWith` | unmeasured | CSS anchor positioning | LAYOUT-09 |
| `RelativePanel.AlignRightWithPanel` | unmeasured | CSS anchor positioning | LAYOUT-09 |
| `RelativePanel.AlignTopWith` | unmeasured | CSS anchor positioning | LAYOUT-09 |
| `RelativePanel.AlignTopWithPanel` | unmeasured | CSS anchor positioning | LAYOUT-09 |
| `RelativePanel.AlignVerticalCenterWith` | unmeasured | CSS anchor positioning | LAYOUT-09 |
| `RelativePanel.AlignVerticalCenterWithPanel` | unmeasured | CSS anchor positioning | LAYOUT-09 |
| `RelativePanel.Below` | unmeasured | CSS anchor positioning | LAYOUT-09 |
| `RelativePanel.LeftOf` | unmeasured | CSS anchor positioning | LAYOUT-09 |
| `RelativePanel.RightOf` | unmeasured | CSS anchor positioning | LAYOUT-09 |
| `RowDefinition.Height` | unmeasured | Pixels, `auto`, stars as `minmax(0,Nfr)` | LAYOUT-02 |
| `RowDefinition.MaxHeight` | not supported | Tracks are written from `Height` only (would be `minmax()`) |  |
| `RowDefinition.MinHeight` | not supported | Tracks are written from `Height` only (would be `minmax()`) |  |
| `ScrollViewer.AllowAutoHide` | n/a | The browser decides how its scroll bars hide |  |
| `ScrollViewer.BringIntoViewOnFocusChange` | n/a | The browser scrolls focused elements into view |  |
| `ScrollViewer.HorizontalScrollBarVisibility` | unmeasured | `overflow-x:auto`; the browser draws the scroll bar (RANGES-14) | LAYOUT-05 |
| `ScrollViewer.HorizontalSnapPointsAlignment` | unmeasured | `scroll-snap-align` (`start`, `center`, `end`) on the children of the stack panel the viewer holds | LAYOUT-132 |
| `ScrollViewer.HorizontalSnapPointsType` | unmeasured | `scroll-snap-type:x mandatory` on the viewer; `MandatorySingle` adds `scroll-snap-stop:always` on the snap points | LAYOUT-132 |
| `ScrollViewer.IsDeferredScrollingEnabled` | n/a | Scrolling behavior of the browser |  |
| `ScrollViewer.IsScrollChainingEnabled` | n/a | Scrolling behavior of the browser (`overscroll-behavior`) |  |
| `ScrollViewer.IsScrollInertiaEnabled` | n/a | Scrolling behavior of the browser |  |
| `ScrollViewer.Offset` | unmeasured | A bound offset, or one the page's code sets as the page loads, is the viewer's first position (`data-aioros-offset`); an offset a `ScrollChanged` handler keeps at another viewer's is followed in the browser (`data-aioros-follows`) | LAYOUT-120, GENERATOR-687, HANDLERS-23 |
| `ScrollViewer.VerticalScrollBarVisibility` | unmeasured | `overflow-y:auto`, or `hidden` for `Disabled`; a viewer given the window's height (a page whose root is a `ScrollViewer`, or one at the end of a chain of stretched parents) is the scroll container itself (`div.vf.vs`, `overflow:hidden auto`, the form as high as the viewport), not the document | LAYOUT-05, LAYOUT-54 |
| `ScrollViewer.VerticalSnapPointsAlignment` | unmeasured | `scroll-snap-align` on the children of the stack panel the viewer holds | LAYOUT-132 |
| `ScrollViewer.VerticalSnapPointsType` | unmeasured | `scroll-snap-type:y mandatory` on the viewer; `MandatorySingle` adds `scroll-snap-stop:always` | LAYOUT-132 |
| `StackPanel.AreHorizontalSnapPointsRegular` | n/a | Scroll snapping hint of Avalonia's scroll viewer |  |
| `StackPanel.AreVerticalSnapPointsRegular` | n/a | Scroll snapping hint of Avalonia's scroll viewer |  |
| `StackPanel.Orientation` | unmeasured |  | LAYOUT-01 |
| `StackPanel.Spacing` | unmeasured |  | LAYOUT-01 |
| `UniformGrid.ColumnSpacing` | unmeasured | Written as `column-gap`; no criterion yet |  |
| `UniformGrid.Columns` | unmeasured |  | LAYOUT-03 |
| `UniformGrid.FirstColumn` | not supported | Leading empty cells are not written |  |
| `UniformGrid.RowSpacing` | unmeasured | Written as `row-gap`; no criterion yet |  |
| `UniformGrid.Rows` | unmeasured | One row is written as a single row of columns; other row counts follow the columns | LAYOUT-03 |
| `Viewbox.Child` | equal |  | MEDIA-07, MEDIA-18, bench:/controls/vectors |
| `Viewbox.Stretch` | equal | `preserveAspectRatio` | MEDIA-07, bench:/controls/vectors |
| `Viewbox.StretchDirection` | unmeasured | Written as minimum or maximum sizes; no criterion yet |  |
| `Visual.BackdropEffect` | not supported | Backdrop effects are not written (would be `backdrop-filter`) |  |
| `Visual.BackdropEffectBoundsSource` | not supported | Backdrop effects are not written |  |
| `Visual.BackdropEffectCache` | not supported | Backdrop effects are not written |  |
| `Visual.CacheMode` | n/a | Compositor bitmap cache; nothing to draw |  |
| `Visual.Clip` | not supported | Geometry clips are not written (would be `clip-path`) |  |
| `Visual.ClipToBounds` | equal | `overflow:hidden`; a border's own shadow clipped with `clip-path:inset` | LAYOUT-22, MEDIA-130 |
| `Visual.Effect` | equal | A CSS `filter`: `blur()` with Skia's sigma for its radius, `drop-shadow()` with its offsets, twice the sigma and the color faded by the effect's opacity; key frames and an `EffectTransition` move the filter | MEDIA-43, MOTION-45 |
| `Visual.FlowDirection` | not supported | Right-to-left is not written (would be `dir=rtl`) |  |
| `Visual.IsVisible` | equal | Invisible elements are not written | ENGINE-03 |
| `Visual.Opacity` | equal | `opacity` | LAYOUT-22, ENGINE-32, ENGINE-158 |
| `Visual.OpacityMask` | equal | A CSS `mask` of the brush placed on the box as its background would be (a gradient, an image brush, a solid color) | MEDIA-44 |
| `Visual.RenderTransform` | equal | `transform:matrix()` with Avalonia's matrix | LAYOUT-12, ENGINE-37, ENGINE-158 |
| `Visual.RenderTransformOrigin` | equal | `transform-origin` | LAYOUT-12 |
| `Visual.ZIndex` | equal | `z-index`; the children of a panel holding one with a render transform take `z-index:var(--aioros-focus)` (0, or 1 for the one holding focus), since CSS paints a transformed element over later siblings that are not positioned | LAYOUT-22, LAYOUT-104, LAYOUT-105 |
| `WrapPanel.ItemHeight` | not supported | Uniform item sizes are not written |  |
| `WrapPanel.ItemSpacing` | unmeasured |  | LAYOUT-03 |
| `WrapPanel.ItemWidth` | not supported | Uniform item sizes are not written |  |
| `WrapPanel.ItemsAlignment` | not supported | Line alignment is not written (would be `justify-content`) |  |
| `WrapPanel.LineSpacing` | unmeasured |  | LAYOUT-03 |
| `WrapPanel.Orientation` | not supported | Only the horizontal wrap is written |  |

## Text (`text`)

Settable properties of `TextBlock` and `TextElement`, and every inline.

| Construct | Status | Reason | Criteria and evidence |
| --- | --- | --- | --- |
| `Avalonia.Controls.Documents.Bold` | unmeasured | `<b>` | TEXT-04 |
| `Avalonia.Controls.Documents.InlineUIContainer` | unmeasured | Its child written in place | TEXT-04 |
| `Avalonia.Controls.Documents.Italic` | unmeasured | `<i>` | TEXT-04 |
| `Avalonia.Controls.Documents.LineBreak` | unmeasured | `<br>` | TEXT-04 |
| `Avalonia.Controls.Documents.Run` | unmeasured |  | TEXT-04 |
| `Avalonia.Controls.Documents.Span` | unmeasured | `<span>` | TEXT-04 |
| `Avalonia.Controls.Documents.Underline` | unmeasured | `<u>` | TEXT-04 |
| `TextBlock.Background` | equal | `background` over the text's box, its padding included, as `TextBlock.Render` fills its bounds; a bound one in its inline style | TEXT-100 |
| `TextBlock.BaselineOffset` | not supported | Not written |  |
| `TextBlock.FontFamily` | unmeasured | `font-family` with Avalonia's default, Inter, as the fallback; the font files of a resource family (`avares://`) are served and declared as `@font-face` | TEXT-30 |
| `TextBlock.FontFeatures` | unmeasured | `font-feature-settings` | TEXT-57 |
| `TextBlock.FontSize` | equal | `font-size`, with Avalonia's line height for it rounded up to a pixel | TEXT-01, TEXT-16, ENGINE-32 |
| `TextBlock.FontStretch` | not supported | Not written (would be `font-stretch`) |  |
| `TextBlock.FontStyle` | not supported | Written for inlines only, not on the text block |  |
| `TextBlock.FontVariations` | not supported | Not written (would be `font-variation-settings`) |  |
| `TextBlock.FontWeight` | unmeasured |  | TEXT-01 |
| `TextBlock.Foreground` | unmeasured |  | TEXT-01 |
| `TextBlock.Inlines` | unmeasured |  | TEXT-04 |
| `TextBlock.LetterSpacing` | not supported | Not written (would be `letter-spacing`) |  |
| `TextBlock.LineHeight` | unmeasured | Written as `line-height`; no criterion yet |  |
| `TextBlock.LineSpacing` | not supported | Not written |  |
| `TextBlock.MaxLines` | not supported | Not written (would be `line-clamp`) |  |
| `TextBlock.Padding` | equal | `padding` on the text element | TEXT-17 |
| `TextBlock.Text` | equal | The same Inter files as Avalonia, so the same advances (widths within 0.02 px); glyphs are rasterized by each engine and the bench tolerates antialiasing | TEXT-01, RENDERING-02, SSR-18, bench:/controls/text |
| `TextBlock.TextAlignment` | unmeasured | Left, center and right; `Justify` is not written | TEXT-01 |
| `TextBlock.TextDecorations` | unmeasured | Written for hyperlinks and inlines; not on a plain text block | BUTTONS-02 |
| `TextBlock.TextTrimming` | unmeasured | `text-overflow:ellipsis` for every trimming mode | TEXT-01 |
| `TextBlock.TextWrapping` | unmeasured | `white-space:pre` or `pre-wrap`; line breaking rules differ between engines | TEXT-01 |
| `TextElement.Background` | unmeasured | Set on spans | TEXT-04 |
| `TextElement.FontFamily` | unmeasured | `font-family` where it changes, inherited as Avalonia's; resource families declared as `@font-face` | TEXT-30 |
| `TextElement.FontFeatures` | unmeasured | `font-feature-settings` | TEXT-57 |
| `TextElement.FontSize` | unmeasured | Inherited and set on spans; bound on a text or on a control with text content, its inline style | TEXT-04, ENGINE-158 |
| `TextElement.FontStretch` | not supported | Not written |  |
| `TextElement.FontStyle` | unmeasured | Set on spans | TEXT-04 |
| `TextElement.FontVariations` | not supported | Not written |  |
| `TextElement.FontWeight` | unmeasured | Inherited and set on spans | TEXT-04 |
| `TextElement.Foreground` | unmeasured | Inherited and set on spans; bound on a text or on a control with text content, its inline style | TEXT-04, ENGINE-158 |
| `TextElement.LetterSpacing` | not supported | Not written |  |

## Selectors (`selector`)

The selector operators of `Avalonia.Styling.Selectors`.

| Construct | Status | Reason | Criteria and evidence |
| --- | --- | --- | --- |
| `Selectors.Child` | unmeasured | Applied by Avalonia's styling when the page is compiled; the web gets the computed look | ENGINE-16 |
| `Selectors.Class` | unmeasured | Applied by Avalonia's styling when the page is compiled; the web gets the computed look; bound classes are switched by the plan | ENGINE-24, MOTION-01 |
| `Selectors.Descendant` | unmeasured | Applied by Avalonia's styling when the page is compiled; the web gets the computed look | MOTION-04, ENGINE-24 |
| `Selectors.Is` | unmeasured | Applied by Avalonia's styling when the page is compiled; the web gets the computed look | ENGINE-16 |
| `Selectors.Name` | unmeasured | Applied by Avalonia's styling when the page is compiled; the web gets the computed look | ENGINE-16 |
| `Selectors.Nesting` | unmeasured | Applied by Avalonia's styling when the page is compiled; the web gets the computed look | ENGINE-39 |
| `Selectors.Not` | unmeasured | Applied by Avalonia's styling when the page is compiled; the web gets the computed look | ENGINE-16 |
| `Selectors.NthChild` | unmeasured | Applied by Avalonia's styling when the page is compiled; the web gets the computed look; in a repeated list the page is rendered literally when items differ | ENGINE-16 |
| `Selectors.NthLastChild` | unmeasured | Applied by Avalonia's styling when the page is compiled; the web gets the computed look; in a repeated list the page is rendered literally when items differ | ENGINE-16 |
| `Selectors.OfType` | unmeasured | Applied by Avalonia's styling when the page is compiled; the web gets the computed look | MOTION-01, ENGINE-18 |
| `Selectors.Or` | unmeasured | Applied by Avalonia's styling when the page is compiled; the web gets the computed look | ENGINE-16 |
| `Selectors.PropertyEquals` | unmeasured | Applied by Avalonia's styling when the page is compiled; the web gets the computed look; a bound `Tag` read by selectors is switched by the plan | ENGINE-39 |
| `Selectors.Template` | unmeasured | Applied by Avalonia's styling when the page is compiled; the web gets the computed look; Fluent's looks reach template parts this way | LAYOUT-20, BUTTONS-05 |

## Styles, themes and resources (`styling`)

Styles, control themes, resource dictionaries and includes, and the theme variants.

| Construct | Status | Reason | Criteria and evidence |
| --- | --- | --- | --- |
| `Avalonia.Controls.ResourceDictionary` | unmeasured | Resolved by Avalonia per theme; one plan per theme | LAYOUT-17, CHARTS-06 |
| `Avalonia.Markup.Xaml.Styling.MergeResourceInclude` | unmeasured | Resolved by Avalonia per theme | LAYOUT-17 |
| `Avalonia.Markup.Xaml.Styling.ResourceInclude` | unmeasured | Resolved by Avalonia per theme | LAYOUT-17 |
| `Avalonia.Markup.Xaml.Styling.StyleInclude` | unmeasured | Applied by Avalonia's styling when the page is compiled; the web gets the computed look | ENGINE-16 |
| `Avalonia.Styling.ContainerQuery` | different | Width queries written as CSS `@container` on an inline-size container, each state traced at the width it asks for, widths less the container's padding and border; height queries evaluated once at the compile width; a container in a horizontal stack, which Avalonia measures at its content's width, collapses under CSS inline-size containment | LAYOUT-81, LAYOUT-82, LAYOUT-83 |
| `Avalonia.Styling.ControlTheme` | unmeasured | Applied by Avalonia's styling when the page is compiled; the web gets the computed look | ENGINE-18, LAYOUT-20 |
| `Avalonia.Styling.Style` | unmeasured | Applied by Avalonia's styling when the page is compiled; the web gets the computed look | ENGINE-16, MOTION-01 |
| `Avalonia.Styling.Styles` | unmeasured | Applied by Avalonia's styling when the page is compiled; the web gets the computed look | ENGINE-16 |
| `ThemeVariant.Dark` | unmeasured | One plan per theme, with `color-scheme:dark` | ENGINE-05, LAYOUT-17 |
| `ThemeVariant.Default` | unmeasured | The page is rendered in the light or the dark theme chosen by the visitor | ENGINE-05 |
| `ThemeVariant.Light` | unmeasured | One plan per theme | ENGINE-05, LAYOUT-17 |

## Bindings (`binding`)

Binding kinds, modes and relative sources.

| Construct | Status | Reason | Criteria and evidence |
| --- | --- | --- | --- |
| `Avalonia.Data.Binding` | equal | The plan writes what Avalonia's binding writes for each model; an explicit `Source` that is not the page's data is written as rendered, as a resource is; a text's `FallbackValue` where its path reaches no value and its `TargetNullValue` where it reaches null, both unformatted | ENGINE-01, ENGINE-20, ENGINE-25, ENGINE-60, ENGINE-61, ENGINE-852 |
| `Avalonia.Data.CompiledBinding` | equal | The plan writes what Avalonia's binding writes for each model; a `Command` bound to a method runs it as Avalonia's `MethodToCommandConverter` does, and one bound to a method of another element (`$parent[IClearControl].Clear`) posts through the Avalonia engine; the stream operator (`Title^`) shows an observable's latest value or a task's result as the page is written, and nothing it gives later (warning `AIOROS093`), unless the page is marked `a:Web.Live`, whose connection follows each stream its plan reads and pushes every value it gives; a text bound to a stream that has given nothing yet writes its `FallbackValue`, and a live page the engine answers pushes no stream's values | ENGINE-01, ENGINE-30, ENGINE-63, ENGINE-120, ENGINE-121, ENGINE-850, GENERATOR-654, SSR-920, SSR-921 |
| `Avalonia.Data.MultiBinding` | equal | A binding of it with an `x:Static` source is a constant argument, kept in the plans file when it is a number, a text or a flag | ENGINE-27, ENGINE-851 |
| `Avalonia.Data.ReflectionBinding` | unmeasured | Read through the same binding expressions; reflection is not used on the request path once planned | ENGINE-01 |
| `Avalonia.Data.TemplateBinding` | unmeasured | Resolved by Avalonia when the template is applied; a `MultiBinding` of `TemplateBinding`s of properties the page sets (an item declared in the XAML included) is written as rendered | LAYOUT-20, ENGINE-98 |
| `BindingMode.Default` | equal |  | ENGINE-01 |
| `BindingMode.OneTime` | unmeasured | Every render reads the current value; no criterion yet |  |
| `BindingMode.OneWay` | equal |  | ENGINE-01 |
| `BindingMode.OneWayToSource` | unmeasured | Written back on post like two-way; no criterion yet |  |
| `BindingMode.TwoWay` | equal | Read on render, written back on post; a negated or doubly negated path (`!Path`, `!!Path`) on a check, a switch, a toggle, a radio, a menu item, an expansion, an overlay's or a panel's flag is written back as Avalonia's logical not writes it, only when the state changes | ENGINE-07, TEXT-03, ENGINE-547, ENGINE-548, ENGINE-549, ENGINE-550 |
| `RelativeSourceMode.DataContext` | equal |  | ENGINE-01, ENGINE-29 |
| `RelativeSourceMode.FindAncestor` | equal |  | ENGINE-30, ENGINE-34 |
| `RelativeSourceMode.Self` | unmeasured | Resolved by Avalonia; no criterion yet |  |
| `RelativeSourceMode.TemplatedParent` | unmeasured | Resolved by Avalonia when the template is applied; a property the page sets on the templated control is written as rendered | LAYOUT-20, ENGINE-98 |

## Templates (`template`)

Data, control and panel templates.

An app's own template selector (a class implementing `IDataTemplate`, Avalonia's `DataTemplateSelector` pattern) has no row, since the inventory lists Avalonia's types, but it is equal: content with an enum or a `bool` is learned once per value whatever its `Build` runs, and a selector that holds templates (a dictionary by key, a default template) is rebuilt by generated code that runs its own `Match` and `Build` on each item.

A selector that builds controls in code for other content, or that cannot be rebuilt, leaves its page to the engine with a reason naming it; an item its `Match` refuses writes nothing, where Avalonia falls back to the hosts' templates.

| Construct | Status | Reason | Criteria and evidence |
| --- | --- | --- | --- |
| `Avalonia.Controls.Templates.FuncControlTemplate` | unmeasured | Realized by Avalonia like a XAML control template; no criterion yet |  |
| `Avalonia.Controls.Templates.FuncDataTemplate` | unmeasured | Realized by Avalonia like a XAML data template; no criterion yet |  |
| `Avalonia.Controls.Templates.FuncTreeDataTemplate` | unmeasured | Realized by Avalonia; no criterion yet |  |
| `Avalonia.Markup.Xaml.Templates.ControlTemplate` | unmeasured | A template a style sets on a radio button, a toggle or a progress bar is drawn as its parts, its states' looks under the native input's state; measured for the bar's indicator | LAYOUT-20, BUTTONS-300, RANGES-156 |
| `Avalonia.Markup.Xaml.Templates.DataTemplate` | equal | The plan repeats the template Avalonia realized | ENGINE-04, ENGINE-26, ENGINE-132, ITEMS-17, BUTTONS-21 |
| `Avalonia.Markup.Xaml.Templates.FocusAdornerTemplate` | not supported | Avalonia's focus adorner is not drawn; the browser draws its focus ring |  |
| `Avalonia.Markup.Xaml.Templates.ItemsPanelTemplate` | unmeasured |  | LAYOUT-19 |
| `Avalonia.Markup.Xaml.Templates.Template` | unmeasured | Realized by Avalonia; no criterion yet |  |
| `Avalonia.Markup.Xaml.Templates.TreeDataTemplate` | unmeasured |  | ITEMS-07 |
| `Avalonia.Markup.Xaml.Templates.WindowDrawnDecorationsTemplate` | n/a | Window chrome drawn by Avalonia; on the web the browser draws the window |  |

## Transitions and animations (`animation`)

Transitions, key-frame animations, easings and page transitions.

| Construct | Status | Reason | Criteria and evidence |
| --- | --- | --- | --- |
| `Avalonia.Animation.Animation` | unmeasured | CSS `@keyframes` animation | MOTION-01, MOTION-02 |
| `Avalonia.Animation.BoolTransition` | not supported | Not written as a CSS transition |  |
| `Avalonia.Animation.BoxShadowsTransition` | unmeasured | `box-shadow` | MOTION-05, MOTION-38 |
| `Avalonia.Animation.BrushTransition` | unmeasured | Background, foreground and border brush | MOTION-03 |
| `Avalonia.Animation.ColorTransition` | not supported | Not written as a CSS transition |  |
| `Avalonia.Animation.CompositePageTransition` | unmeasured | Its fade and slide combined | NAVIGATION-12 |
| `Avalonia.Animation.CornerRadiusTransition` | unmeasured | `border-radius` | MOTION-38 |
| `Avalonia.Animation.CrossFade` | unmeasured | CSS enter animation | NAVIGATION-12 |
| `Avalonia.Animation.DoubleTransition` | unmeasured | Opacity, width and height | MOTION-03 |
| `Avalonia.Animation.Easings.BackEaseIn` | unmeasured | Its CSS `cubic-bezier(…)` curve | MOTION-06 |
| `Avalonia.Animation.Easings.BackEaseInOut` | unmeasured | Its CSS `cubic-bezier(…)` curve | MOTION-06 |
| `Avalonia.Animation.Easings.BackEaseOut` | unmeasured | Its CSS `cubic-bezier(…)` curve | MOTION-06 |
| `Avalonia.Animation.Easings.BounceEaseIn` | unmeasured | A CSS `linear(…)` sampled from the easing itself | MOTION-06 |
| `Avalonia.Animation.Easings.BounceEaseInOut` | unmeasured | A CSS `linear(…)` sampled from the easing itself | MOTION-06 |
| `Avalonia.Animation.Easings.BounceEaseOut` | unmeasured | A CSS `linear(…)` sampled from the easing itself | MOTION-06 |
| `Avalonia.Animation.Easings.CircularEaseIn` | unmeasured | Its CSS `cubic-bezier(…)` curve | MOTION-06 |
| `Avalonia.Animation.Easings.CircularEaseInOut` | unmeasured | Its CSS `cubic-bezier(…)` curve | MOTION-06 |
| `Avalonia.Animation.Easings.CircularEaseOut` | unmeasured | Its CSS `cubic-bezier(…)` curve | MOTION-06 |
| `Avalonia.Animation.Easings.CubicEaseIn` | unmeasured | The same cubic Bezier curve in CSS | MOTION-01, MOTION-03 |
| `Avalonia.Animation.Easings.CubicEaseInOut` | unmeasured | The same cubic Bezier curve in CSS | MOTION-01, MOTION-03 |
| `Avalonia.Animation.Easings.CubicEaseOut` | unmeasured | The same cubic Bezier curve in CSS | MOTION-01, MOTION-03 |
| `Avalonia.Animation.Easings.ElasticEaseIn` | unmeasured | A CSS `linear(…)` sampled from the easing itself | MOTION-06 |
| `Avalonia.Animation.Easings.ElasticEaseInOut` | unmeasured | A CSS `linear(…)` sampled from the easing itself | MOTION-06 |
| `Avalonia.Animation.Easings.ElasticEaseOut` | unmeasured | A CSS `linear(…)` sampled from the easing itself | MOTION-06 |
| `Avalonia.Animation.Easings.ExponentialEaseIn` | unmeasured | Its CSS `cubic-bezier(…)` curve | MOTION-06 |
| `Avalonia.Animation.Easings.ExponentialEaseInOut` | unmeasured | Its CSS `cubic-bezier(…)` curve | MOTION-06 |
| `Avalonia.Animation.Easings.ExponentialEaseOut` | unmeasured | Its CSS `cubic-bezier(…)` curve | MOTION-06 |
| `Avalonia.Animation.Easings.LinearEasing` | unmeasured | The same cubic Bezier curve in CSS | MOTION-01, MOTION-03 |
| `Avalonia.Animation.Easings.QuadraticEaseIn` | unmeasured | Its CSS `cubic-bezier(…)` curve | MOTION-06 |
| `Avalonia.Animation.Easings.QuadraticEaseInOut` | unmeasured | Its CSS `cubic-bezier(…)` curve | MOTION-06 |
| `Avalonia.Animation.Easings.QuadraticEaseOut` | unmeasured | The same cubic Bezier curve in CSS | MOTION-01, MOTION-03 |
| `Avalonia.Animation.Easings.QuarticEaseIn` | unmeasured | Its CSS `cubic-bezier(…)` curve | MOTION-06 |
| `Avalonia.Animation.Easings.QuarticEaseInOut` | unmeasured | Its CSS `cubic-bezier(…)` curve | MOTION-06 |
| `Avalonia.Animation.Easings.QuarticEaseOut` | unmeasured | Its CSS `cubic-bezier(…)` curve | MOTION-06 |
| `Avalonia.Animation.Easings.QuinticEaseIn` | unmeasured | Its CSS `cubic-bezier(…)` curve | MOTION-06 |
| `Avalonia.Animation.Easings.QuinticEaseInOut` | unmeasured | Its CSS `cubic-bezier(…)` curve | MOTION-06 |
| `Avalonia.Animation.Easings.QuinticEaseOut` | unmeasured | Its CSS `cubic-bezier(…)` curve | MOTION-06 |
| `Avalonia.Animation.Easings.SineEaseIn` | unmeasured | Its CSS `cubic-bezier(…)` curve | MOTION-06 |
| `Avalonia.Animation.Easings.SineEaseInOut` | unmeasured | The same cubic Bezier curve in CSS | MOTION-01, MOTION-03 |
| `Avalonia.Animation.Easings.SineEaseOut` | unmeasured | Its CSS `cubic-bezier(…)` curve | MOTION-06 |
| `Avalonia.Animation.Easings.SplineEasing` | unmeasured | The same cubic Bezier curve in CSS, from its control points | MOTION-06 |
| `Avalonia.Animation.Easings.SpringEasing` | unmeasured | A CSS `linear(…)` sampled from the easing itself | MOTION-06 |
| `Avalonia.Animation.EffectTransition` | unmeasured | A CSS transition of `filter` | MOTION-45 |
| `Avalonia.Animation.FloatTransition` | not supported | Not written as a CSS transition |  |
| `Avalonia.Animation.FontVariationSettingsTransition` | not supported | Not written as a CSS transition |  |
| `Avalonia.Animation.IntegerTransition` | not supported | Not written as a CSS transition |  |
| `Avalonia.Animation.KeyFrame` | unmeasured |  | MOTION-01, MOTION-111 |
| `Avalonia.Animation.PageSlide` | unmeasured | CSS enter animation | NAVIGATION-12 |
| `Avalonia.Animation.PointTransition` | not supported | Not written as a CSS transition |  |
| `Avalonia.Animation.RelativePointTransition` | not supported | Not written as a CSS transition |  |
| `Avalonia.Animation.Rotate3DTransition` | unmeasured | CSS 3D animation of both pages as faces of a cube (`perspective() translateZ() rotateY()` or `rotateX()`), Avalonia's angles, easings and depth, unclipped | NAVIGATION-119 |
| `Avalonia.Animation.SizeTransition` | not supported | Not written as a CSS transition |  |
| `Avalonia.Animation.ThicknessTransition` | unmeasured | Padding, margin and border thickness | MOTION-38 |
| `Avalonia.Animation.TransformOperationsTransition` | unmeasured | Render transform | MOTION-03, MOTION-113 |
| `Avalonia.Animation.VectorTransition` | not supported | Not written as a CSS transition |  |
| `FillMode.Backward` | unmeasured |  | MOTION-01 |
| `FillMode.Both` | unmeasured |  | MOTION-01 |
| `FillMode.Forward` | unmeasured |  | MOTION-01 |
| `FillMode.None` | unmeasured |  | MOTION-01 |
| `PlaybackDirection.Alternate` | unmeasured |  | MOTION-01 |
| `PlaybackDirection.AlternateReverse` | unmeasured |  | MOTION-01 |
| `PlaybackDirection.Normal` | unmeasured |  | MOTION-01 |
| `PlaybackDirection.Reverse` | unmeasured |  | MOTION-01 |

## Markup extensions (`markup`)

Avalonia's markup extensions. XAML intrinsics (`x:Static`, `x:Type`, `x:Null`) are resolved by the XAML compiler before Aioros sees the controls.

| Construct | Status | Reason | Criteria and evidence |
| --- | --- | --- | --- |
| `Avalonia.Markup.Xaml.MarkupExtensions.CompiledBindingExtension` | equal | See `CompiledBinding` | ENGINE-01, ENGINE-30 |
| `Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension` | unmeasured | Resolved by Avalonia per theme; one plan per theme | LAYOUT-17, CHARTS-06 |
| `Avalonia.Markup.Xaml.MarkupExtensions.OnFormFactorExtension` | unmeasured | Answered for the visitor's form factor, read from `Sec-CH-UA-Mobile` or the user agent as Avalonia's browser target reads it, each page rendered and cached per form factor; information `AIOROS092`, with a `ContainerQuery` to size for the visitor's width | GENERATOR-653, GENERATOR-682, ENGINE-840, SSR-940, SSR-941 |
| `Avalonia.Markup.Xaml.MarkupExtensions.OnPlatformExtension` | not supported | Avalonia's XAML compiler turns each option into a direct call of `OperatingSystem.IsWindows()` and its siblings, which the server answers for its own system and nothing can answer for a visitor; Avalonia's own browser target gives every visitor its `Browser` option for the same reason. Warning `AIOROS030` at each use; `a:OnPlatform` has the same options and a `Web` value | NATIVE-06 |
| `Avalonia.Markup.Xaml.MarkupExtensions.ReflectionBindingExtension` | unmeasured | See `ReflectionBinding` | ENGINE-01 |
| `Avalonia.Markup.Xaml.MarkupExtensions.RelativeSourceExtension` | unmeasured |  | ENGINE-30 |
| `Avalonia.Markup.Xaml.MarkupExtensions.ResolveByNameExtension` | unmeasured | `#name` references: a property bound to the model is followed, one of an element that reads no model data is written as rendered | ENGINE-34, ENGINE-96 |
| `Avalonia.Markup.Xaml.MarkupExtensions.StaticResourceExtension` | unmeasured | Resolved by Avalonia when the XAML loads; no criterion yet |  |

## Brushes, effects and transforms (`visual`)

Brushes, effects and transforms.

| Construct | Status | Reason | Criteria and evidence |
| --- | --- | --- | --- |
| `Avalonia.Media.BlurEffect` | equal | `filter:blur()` with Skia's sigma for its radius (`0.288675 × radius + 0.5`) | MEDIA-43 |
| `Avalonia.Media.ConicGradientBrush` | unmeasured | `conic-gradient`; on a shape's fill, the CSS gradient in a `<foreignObject>` clipped to the geometry (SVG has no conic paint); not on a stroke or in a self-drawn control, which stays a PNG | LAYOUT-21, LAYOUT-26, MEDIA-20 |
| `Avalonia.Media.DrawingBrush` | not supported | Not written |  |
| `Avalonia.Media.DropShadowDirectionEffect` | equal | `filter:drop-shadow()` offset by its direction and depth | MEDIA-43 |
| `Avalonia.Media.DropShadowEffect` | equal | `filter:drop-shadow()` with its offsets, twice Skia's sigma as its blur and the color faded by its opacity | MEDIA-43 |
| `Avalonia.Media.ImageBrush` | unmeasured | A CSS background from the image's address, its size and position from `Stretch`, `AlignmentX`, `AlignmentY` and `DestinationRect`, repeated when `TileMode` tiles; a destination smaller than the box that the bitmap does not fill is the served tile (`?t=40x40&s=u&a=cc`: the bitmap stretched, aligned and cut inside it), at the destination or, tiled, from minus its offset as Skia repeats it; its `Opacity` and a flipping tile (`FlipX`, `FlipY`, `FlipXY`) are the served image's variant (`?o=0.5&f=x`: the bitmap faded, beside its mirror), repeated over twice the tile along each flipped axis; on SVG shapes, and on sized box shapes with a brush `Opacity`, an SVG `<pattern>` placed as Avalonia's tile brush places it, with `SourceRect`, `Opacity` and the tile mirrored inside the pattern; a `SourceRect` on a CSS background is the served tile too (`&r=a10,0,20,20`), the bitmap scaled from the source's size and moved by minus its corner, over the whole box or a smaller destination; in a box without a length of its own, where the tile depends on a size only layout gives, the tile module measures the box and sets the served tile of its destination (without JavaScript the bitmap is drawn whole there); a bound `Source` is planned on a box's fill and background | MEDIA-31, MEDIA-32, MEDIA-33, MEDIA-34, MEDIA-35, MEDIA-38, MEDIA-39, MEDIA-41 |
| `Avalonia.Media.Immutable.ImmutableConicGradientBrush` | unmeasured | `conic-gradient` | LAYOUT-21, MEDIA-20 |
| `Avalonia.Media.Immutable.ImmutableLinearGradientBrush` | equal | `linear-gradient` placed on the box in pixels; an SVG `<linearGradient>` on shapes and drawings | LAYOUT-21, LAYOUT-50, MEDIA-14, LAYOUT-53 |
| `Avalonia.Media.Immutable.ImmutableRadialGradientBrush` | equal | `radial-gradient`; an SVG `<radialGradient>` on shapes and drawings | LAYOUT-21, MEDIA-15, LAYOUT-53 |
| `Avalonia.Media.Immutable.ImmutableSolidColorBrush` | equal | Theme brushes; the same color as hex or `rgba()` | LAYOUT-17 |
| `Avalonia.Media.ImmutableBlurEffect` | unmeasured | The same `filter:blur()` as its mutable effect, read through its interface | MEDIA-43 |
| `Avalonia.Media.ImmutableDropShadowDirectionEffect` | unmeasured | The same `filter:drop-shadow()` as its mutable effect, read through its interface | MEDIA-43 |
| `Avalonia.Media.ImmutableDropShadowEffect` | unmeasured | The same `filter:drop-shadow()` as its mutable effect, read through its interface | MEDIA-43 |
| `Avalonia.Media.LinearGradientBrush` | equal | `linear-gradient` placed on the box in pixels as Avalonia places it (backgrounds of borders and panels, border brushes, reflected and repeated spreads); an SVG `<linearGradient>` in user space on Avalonia's targets for shapes and self-drawn controls | LAYOUT-21, LAYOUT-50, LAYOUT-51, LAYOUT-52, LAYOUT-53, MEDIA-14, MEDIA-17, MEDIA-18, bench:/controls/vectors, MEDIA-48 |
| `Avalonia.Media.MatrixTransform` | equal | `transform:matrix()` with Avalonia's matrix | LAYOUT-12, ENGINE-37 |
| `Avalonia.Media.RadialGradientBrush` | equal | `radial-gradient` (its gradient origin is not expressible in CSS); an SVG `<radialGradient>` with its radii, origin, spread and transform for shapes and self-drawn controls | LAYOUT-21, LAYOUT-50, LAYOUT-53, MEDIA-15, MEDIA-17, bench:/controls/vectors, MEDIA-48 |
| `Avalonia.Media.Rotate3DTransform` | equal | `transform:matrix3d()` with Avalonia's projective matrix, its perspective in the fourth column; bound members are planned as `perspective() rotateZ() rotateY() rotateX()` | MEDIA-45, MOTION-40 |
| `Avalonia.Media.RotateTransform` | equal | `transform:matrix()` with Avalonia's matrix | LAYOUT-12, MOTION-40 |
| `Avalonia.Media.ScaleTransform` | equal | `transform:matrix()` with Avalonia's matrix | LAYOUT-12, MOTION-40 |
| `Avalonia.Media.SkewTransform` | equal | `transform:matrix()` with Avalonia's matrix | ENGINE-37, MOTION-40 |
| `Avalonia.Media.SolidColorBrush` | equal | The same color as hex or `rgba()` | LAYOUT-04, LAYOUT-17 |
| `Avalonia.Media.TransformGroup` | equal | One matrix for the whole group | LAYOUT-12, ENGINE-553 |
| `Avalonia.Media.TranslateTransform` | equal | `transform:matrix()` with Avalonia's matrix | LAYOUT-12, MOTION-40, MOTION-41 |
| `Avalonia.Media.VisualBrush` | not supported | Not written |  |
| `Avalonia.Rendering.Composition.CompositionBrush` | n/a | A composition-layer brush, set from code on composition visuals, never in XAML |  |
| `Avalonia.Rendering.Composition.CompositionConicGradientBrush` | n/a | A composition-layer brush, set from code on composition visuals, never in XAML |  |
| `Avalonia.Rendering.Composition.CompositionLinearGradientBrush` | n/a | A composition-layer brush, set from code on composition visuals, never in XAML |  |
| `Avalonia.Rendering.Composition.CompositionRadialGradientBrush` | n/a | A composition-layer brush, set from code on composition visuals, never in XAML |  |
| `Avalonia.Rendering.Composition.CompositionSolidColorBrush` | n/a | A composition-layer brush, set from code on composition visuals, never in XAML |  |

## Events (`event`)

Input events a page's own code handles (code-behind, a control of the app's, an `EventTriggerBehavior` in its XAML): the discrete ones are sent and raised on the server's page (decision "Events a page's code handles"); the build warns about a handler of any other (`AIOROS066`) and about one on a control it cannot name (`AIOROS067`).

| Construct | Status | Reason | Criteria and evidence |
| --- | --- | --- | --- |
| `DragDrop.DragEnter` | unmeasured | Raised on the element under the pointer in a drop target, bubbling, with the drag's data, the position and the allowed effects: when the pointer moves onto the target (one post per change of target) and before a drop | HANDLERS-06, HANDLERS-17, HANDLERS-19 |
| `DragDrop.DragLeave` | unmeasured | Raised on the element the pointer was over when it moves onto another target or off every target, one post per change of target | HANDLERS-17, HANDLERS-19 |
| `DragDrop.DragOver` | unmeasured | Raised with DragEnter when the pointer moves onto a target and before the drop, with the drag's data, the position and the allowed effects; not per pixel | HANDLERS-06, HANDLERS-17 |
| `DragDrop.Drop` | unmeasured | HTML drag and drop, or the pointer on a touch screen, posts once; Avalonia's in-process drag releases on the target, raising Drop and completing DoDragDropAsync with its effect | HANDLERS-06, HANDLERS-07, HANDLERS-12 |
| `InputElement.ContextCanceled` | not supported | Not sent to the server |  |
| `InputElement.ContextRequested` | unmeasured | The browser's contextmenu, its default prevented, raises it on the element under the pointer, bubbling, with the position on the control | HANDLERS-04 |
| `InputElement.DoubleTapped` | unmeasured | The browser's dblclick raises it with the position, the modifiers and the pointer's type | HANDLERS-04 |
| `InputElement.GettingFocus` | not supported | Focus stays in the browser, which does not send it |  |
| `InputElement.GotFocus` | not supported | Focus stays in the browser, which does not send it |  |
| `InputElement.Holding` | unmeasured | A press the browser holds 300 ms without leaving 4 px posts `Started` and, on release, `Completed` followed by `RightTapped` and no `Tapped`; a move past 4 px posts `Canceled`; raised on the element under the pointer with its position and pointer type, only on controls the app's code handles it on | POINTER-11, POINTER-12, GENERATOR-680 |
| `InputElement.KeyDown` | not supported | Key bindings run on the web (a KeyBinding's command); a handler of KeyDown does not, KeyUp is sent instead; the build reports one in a page's code or an app's own XAML behavior (`AIOROS066`) | GENERATOR-442, GENERATOR-624 |
| `InputElement.KeyUp` | unmeasured | The browser's keyup raises it on the focused control, bubbling, with Avalonia's key, physical key, symbol and modifiers | HANDLERS-05, HANDLERS-15 |
| `InputElement.LosingFocus` | not supported | Focus stays in the browser, which does not send it |  |
| `InputElement.LostFocus` | not supported | Focus stays in the browser, which does not send it |  |
| `InputElement.Pinch` | not supported | Continuous: one server round trip per step |  |
| `InputElement.PinchEnded` | not supported | Not sent to the server |  |
| `InputElement.PointerCaptureLost` | not supported | Not sent to the server |  |
| `InputElement.PointerEntered` | unmeasured | The browser's pointerenter raises it with the position, the modifiers and the pointer's type | HANDLERS-03 |
| `InputElement.PointerExited` | unmeasured | The browser's pointerleave raises it with the position, the modifiers and the pointer's type | HANDLERS-03 |
| `InputElement.PointerMoved` | not supported | Continuous: one server round trip per pointer move; styles (:pointerover, transitions) and a:Web motion run in the browser |  |
| `InputElement.PointerPressed` | unmeasured | Sent only when its handler starts a drag (DoDragDropAsync), replayed with a left-button press when the drag is dropped | HANDLERS-06, HANDLERS-07 |
| `InputElement.PointerReleased` | not supported | Not sent to the server |  |
| `InputElement.PointerTouchPadGestureMagnify` | not supported | Continuous: one server round trip per step |  |
| `InputElement.PointerTouchPadGestureRotate` | not supported | Continuous: one server round trip per step |  |
| `InputElement.PointerTouchPadGestureSwipe` | not supported | Continuous: one server round trip per step |  |
| `InputElement.PointerWheelChanged` | not supported | Continuous: one server round trip per wheel step |  |
| `InputElement.PullGesture` | not supported | Continuous: one server round trip per step |  |
| `InputElement.PullGestureEnded` | not supported | Not sent to the server |  |
| `InputElement.RightTapped` | not supported | Not sent; the context request a right click raises is, and a posted hold raises it as it completes, as Avalonia does |  |
| `InputElement.ScrollGesture` | not supported | Continuous: one server round trip per step |  |
| `InputElement.ScrollGestureEnded` | not supported | Not sent to the server |  |
| `InputElement.ScrollGestureInertiaStarting` | not supported | Not sent to the server |  |
| `InputElement.SwipeGesture` | different | Recognized in the browser past the recognizer's threshold on its axes and posted once as the swipe is let go: its handler runs for each step the browser saw, before `SwipeGestureEnded`, so the page ends as on the desktop, but what it moves does not follow the pointer during the swipe, as that would cost one round trip per move; warning `AIOROS105` | POINTER-13, POINTER-14, GENERATOR-681 |
| `InputElement.SwipeGestureEnded` | unmeasured | Posted as a swipe of an element with a `SwipeGestureRecognizer` is let go, after its steps, with its velocity and the steps' gesture id; a mouse swipes only where the recognizer's `IsMouseEnabled` | POINTER-13, POINTER-14, GENERATOR-680 |
| `InputElement.Tapped` | unmeasured | The browser's click raises it on the element under the pointer (its `Source`), bubbling to the parents' handlers, with the position, the modifiers and the pointer's type; only on controls the app's code handles it on (an `AddHandler` on an element's name, an `EventTriggerBehavior` of Avalonia's XAML behaviors among them), a text box included | HANDLERS-04, HANDLERS-14, HANDLERS-16, GENERATOR-622, GENERATOR-623 |
| `InputElement.TextInput` | not supported | Text fields bind their posted value; typing stays in the browser |  |
| `InputElement.TextInputMethodClientRequested` | n/a | The platform's input method; the browser's own input method runs |  |
| `Layoutable.EffectiveViewportChanged` | unmeasured | An IntersectionObserver posts the viewport in the control's coordinates when the control first shows and at each tenth of its visibility, one post at a time, until the handler stops listening; the server's layout never raises it | HANDLERS-02, HANDLERS-09, HANDLERS-11, HANDLERS-18 |
