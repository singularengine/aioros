# Controls: buttons

Buttons, toggles and links (`src/Adapters/Aioros.Avalonia/Html/Families/ButtonsFamily.cs`).

81 criteria. Each has an identifier and exactly one test.

## Button controls

### BUTTONS-01: Buttons submit their command

- **Given** a `Button`
- **When** it is rendered
- **Then** it is a `<button type="submit" name="_btn">` whose value is its field id and command parameter, with its content inside, and `disabled` when it is not enabled.

### BUTTONS-02: Hyperlink buttons are links

- **Given** a `HyperlinkButton`
- **When** it is rendered
- **Then** it is an `<a>` whose `href` is its `NavigateUri` and whose text is its content, with the Fluent look: its foreground color, underlined as `TextBlock.TextDecorations` says, and its padding.

### BUTTONS-03: Check boxes are checkboxes

- **Given** a `CheckBox`
- **When** it is rendered
- **Then** it is a checkbox `<input>` inside a `<label>` with its content, `checked` when it is checked
- **When** a post omits it
- **Then** it becomes unchecked.

### BUTTONS-04: Popover buttons are not fields

- **Given** a `Button` with `a:Web.Toggles` or a flyout
- **When** it is rendered
- **Then** it is a `type="button"` that opens the target popover, is not a field, and a `MenuFlyout` is written as a popover menu of links.

### BUTTONS-131: A popover target is written only when it is a name

- **Given** buttons with a flyout whose `a:Web.Toggles` is `menu`, and one whose `a:Web.Toggles` holds a quote and an attribute
- **When** the page is rendered
- **Then** the first targets `menu` (`popovertarget="menu"`, `anchor-name:--menu`); the second targets a popover id of its own, as a button without the property does, and nothing of the value reaches its attributes (finding M3 of the 2026-12-12 full security audit).

### BUTTONS-05: Accent buttons have the accent look

- **Given** a `Button` with `Classes="accent"`
- **When** it is rendered
- **Then** its style carries the Fluent accent look: the `AccentButtonBackground` fill and the `AccentButtonForeground` text, and its hover state the `AccentButtonBackgroundPointerOver` fill.

### BUTTONS-06: Repeat buttons submit their command once

- **Given** a `RepeatButton` with a command
- **When** it is rendered
- **Then** it is a `<button type="submit" name="_btn">` like a `Button`, carrying its `Delay` and `Interval` in `data-aioros-repeat` (`300 100` by default)
- **When** a post presses it
- **Then** its command runs once.

### BUTTONS-330: A repeat button held in the browser repeats its command as Avalonia does

*Precedent: Avalonia's `RepeatButton` starts a timer of `Delay` as it is pressed, clicks at each tick, then every `Interval`, and clicks once more on release, as a `Button` does; a key's Space starts the same timer. Found in the lab's Tally, whose tip and backspace buttons ran once per press on the web.*

- **Given** a `RepeatButton` with `Delay` 400 and `Interval` 100 and a command that counts, in Chromium with its clock installed
- **When** the mouse presses it, the clock runs 700 ms and the mouse is released; then it presses it and is released after 200 ms
- **Then** the command runs 5 times for the first press, as Avalonia's timer clicks at 400, 500, 600 and 700 ms and on release, never two posts in flight at once, and once for the second.

### BUTTONS-07: Toggle buttons are hidden checkboxes in labels

- **Given** a `ToggleButton`
- **When** it is rendered
- **Then** it is a `<label>` with the Fluent toggle look holding a visually hidden checkbox `<input>` named by its field, `checked` when it is checked, and the Fluent checked look applies while the input is checked
- **When** a post omits it
- **Then** it becomes unchecked, and when a post sends it, then it becomes checked.

### BUTTONS-08: Radio buttons in a panel share one name

- **Given** `RadioButton`s without a `GroupName` in one panel
- **When** they are rendered
- **Then** each is a radio `<input>` in a `<label>` with its content, all sharing the field name of the first one, valued by their position in the group and `checked` when checked
- **When** a post sends a position
- **Then** that radio becomes checked and the others unchecked.

### BUTTONS-09: Radio button groups span panels

- **Given** `RadioButton`s with a `GroupName` spread over several panels
- **When** they are rendered
- **Then** the radios of one group share one field name across panels and a different group gets its own name
- **When** a post omits a group
- **Then** its radios keep their state.

### BUTTONS-10: Toggle switches are switch checkboxes

- **Given** a `ToggleSwitch`
- **When** it is rendered
- **Then** it is a `<label>` with its header content above a checkbox `<input role="switch">` drawn as the Fluent switch (track and knob, off and on fills), followed by its `OffContent` and `OnContent` of which only the one for the current state shows, `checked` when it is checked
- **When** a post omits it
- **Then** it becomes unchecked.

### BUTTONS-11: Drop down buttons open their flyout

- **Given** a `DropDownButton` with a flyout
- **When** it is rendered
- **Then** it is a `type="button"` with the Fluent button look, its content and a chevron, that opens its flyout as an anchored popover (a `MenuFlyout` as a menu of links, a `Flyout` as a panel with its content), and it is not a field.

### BUTTONS-12: Split buttons submit and open their flyout

- **Given** a `SplitButton` with a command and a flyout
- **When** it is rendered
- **Then**
  - It is a group of a primary `<button type="submit" name="_btn">` with its content that runs its command on post, and a secondary `type="button"` with a chevron that opens its flyout as an anchored popover
  - `disabled` when it is not enabled.

### BUTTONS-13: Toggle split buttons toggle and open their flyout

- **Given** a `ToggleSplitButton`
- **When** it is rendered
- **Then** its primary part is a `<label>` holding a visually hidden checkbox `<input>` named by its field, `checked` when it is checked, with the Fluent checked look while checked, and its secondary part opens its flyout
- **When** a post omits it
- **Then** it becomes unchecked.

### BUTTONS-14: Button spinners post their direction

- **Given** a `ButtonSpinner`
- **When** it is rendered
- **Then** it is a box with the Fluent text control look holding its content and an increase and a decrease `<button type="submit">`, both named by the spinner's one field, with the values `increase` and `decrease`, on the right or on the left after `ButtonSpinnerLocation`, `disabled` when spinning is not allowed in that direction and absent when `ShowButtonSpinner` is false
- **When** a post sends a direction
- **Then** its `Spin` event is raised with that direction, and when a post omits it, then no `Spin` event is raised.

### BUTTONS-15: Three state check boxes cycle through three radios

- **Given** a `CheckBox` with `IsThreeState`
- **When** it is rendered
- **Then** it is a group of three labels, each holding a visually hidden radio `<input>` for the next state in the cycle unchecked, checked, indeterminate, sharing its field name with the values `true`, `null` and `false`, the one for its current state `checked`, and only the label showing the current state (unchecked, checked or indeterminate glyph) is displayed
- **When** a post sends `null`
- **Then** it becomes indeterminate.

### BUTTONS-16: Buttons with bound text content are planned

- **Given** a `Button` whose `Content` is bound to text (in a page or an item template)
- **When** the page is compiled
- **Then** the plan is reusable and each render writes that model's text, encoded, inside the `<button>`; a `Button` whose `Content` is bound to a control still cannot be planned.

### BUTTONS-17: Buttons keep their own padding

- **Given** two `Button`s of the same type, classes and theme, one with its own `Padding` (`4`) and `Background` (`#ff0000`) and the other with others (`20,10` and `#0000ff`)
- **When** the page is compiled
- **Then** each `<button>` has the padding and the background Avalonia gives that button (`4px 4px 4px 4px` and `#ff0000`; `10px 20px 10px 20px` and `#0000ff`), whichever is written first: the theme look shared by the controls of one type and classes never carries one control's own values to another.

### BUTTONS-18: Check boxes have fluents box and height

- **Given** a Fluent `CheckBox` and one with `MinHeight="40"`
- **When** they are rendered
- **Then** each `<label>` is at least as tall as its `MinHeight` (Fluent's 32 px, and 40 px) with its content centered, and its checkbox `<input>` is 20 px square as Fluent's box, so the content starts 28 px from the left edge (the box and the 8 px gap) as in Avalonia's layout, and within half a pixel of the height where Avalonia lays it out (8 and 12 px down, the centered offset rounded to whole pixels), as a `RadioButton` does.

### BUTTONS-133: A check box's look does not take another check box's content

- **Given** a page whose `CheckBox` holds an `Image` without a source (content that takes no width), compiled first, and then the page of BUTTONS-18
- **When** the second page is compiled
- **Then** its check boxes have the look BUTTONS-18 gives them, the 8 px gap between the box and the text included, and not the look of a box with no content beside it: the look of a check box whose content is not a text is resolved for that box, never kept for others of the same type, classes and size.

*Found when the generators' page of seed 18 of ENGINE-331 (`<CheckBox FontStyle="Italic"><Image /></CheckBox>`) ran before BUTTONS-18 and left its look to every later check box.*

### BUTTONS-19: Disabled check boxes look disabled

- **Given** a disabled `CheckBox`, unchecked and checked
- **When** it is rendered
- **Then** its checkbox `<input>` is `disabled` and its `<label>` has Fluent's disabled foreground for its state (`CheckBoxForegroundUncheckedDisabled` or `CheckBoxForegroundCheckedDisabled`, `rgba(0,0,0,0.4)` for both in the light theme), as a disabled `RadioButton` does, instead of the enabled black.

### BUTTONS-129: A toggle bound two way posts as it changes

- **Given** a form whose `CheckBox`, `ToggleSwitch`, `ToggleButton`, three-state `CheckBox`, `ToggleSplitButton` and two `RadioButton`s each bind `IsChecked` two way to a member of the model (the switch's `Yearly`, which a computed price follows, as Neon's pricing switch), beside a check box bound one way and one bound to nothing
- **When** the page is rendered, and the switch is posted on
- **Then** every input of a two-way toggle carries `data-change` (the three radios of the three-state box, each radio button's), so the browser posts it as it changes, as Avalonia updates the source at once; the one-way and the unbound boxes carry none and wait for the form's post; and the answer to the post writes the price the model computes from the switch, as Avalonia renders it.

*Precedent: Avalonia's `ToggleButton.IsChecked`, bound two way by default, writes its source as soon as it is toggled; a two-way selection posts as it changes (ITEMS-18); an `Expander` bound two way posts as it changes (`ExpanderWriters`); Phoenix LiveView's `phx-change` on a form whose state other parts render.*

### BUTTONS-20: Hyperlink buttons have their state looks

- **Given** a `HyperlinkButton` in the dark theme
- **When** it is rendered
- **Then** its `<a>` carries the looks Avalonia gives its content presenter with `:pointerover` and with `:pressed` as `:hover` and `:active` rules (Fluent's subtle fills, `rgba(255,255,255,0.059)` and `rgba(255,255,255,0.039)`, with the foreground where the state changes it), as a `Button` does, instead of keeping its normal look in those states.

### BUTTONS-21: Unbound content takes its typed template

- **Given** a `Button` whose content is an object that is neither a control nor bound (a `StreamGeometry`) and a `DataTemplate` for its type in scope
- **When** the page is compiled
- **Then** the plan is reusable and the button holds what the template builds (the `PathIcon`'s `<svg>` with the geometry's path) instead of the object's type name, as Avalonia's content presenter applies the template; a button with text content still holds the text.

### BUTTONS-42: Radio buttons checked through a converter

- **Given** radio buttons whose `IsChecked` is bound through a converter with an enum parameter (as AdvancedToDoList's priority radios use `EnumEqualsToIsCheckedConverter` with `{x:Static Priority.High}`)
- **When** the page is compiled
- **Then** the plan is reusable and checks the radio whose converter answers true, as Avalonia renders it for any model, also after the plans file; the radios' field is not described, so a post goes through the Avalonia engine and its converter.

### BUTTONS-77: Buttons take the theme a style sets

- **Given** buttons whose `ControlTheme` a page style sets (`<Style Selector="Button"><Setter Property="Theme" Value="{DynamicResource Flat}" /></Style>`, as Ursa's toast and notification pages set Semi's `SolidButton`)
- **When** the page is rendered
- **Then** each button is written with its theme's look as Avalonia shows it (the theme's light font weight, not the default theme's), and the plan is reusable and writes the same bytes, and a button whose own template sets a pseudo-class its style reads (a button without content marked `:bare` in `OnApplyTemplate`, which a style gives a minimum width, as Ursa's `IconButton` takes `:empty-content` in `ThemeToggleButton`) is written with that minimum width; every control is styled, and every button templated, before the page is written.

### BUTTONS-92: Bound link addresses are planned per item

- **Given** a `HyperlinkButton` whose `a:Web.Href` is `/` and, in the `ItemTemplate` of an `ItemsControl` bound to the model's crumbs, `HyperlinkButton`s and `Border`s whose content and `a:Web.Href` are bound to each crumb (as a breadcrumb of the model's pages)
- **When** the page is compiled and rendered for other models and the request path `/docs/b`
- **Then** the plan is reusable, writing what Avalonia's render writes for every model and after the plans file; each link is an `<a>` whose `href` is its `a:Web.Href` (encoded as an attribute, `&amp;` for `&`), followed by `data-nav` (a `HyperlinkButton` without `a:Web.Href` keeps its `NavigateUri`, BUTTONS-02); and the link whose address is the request path's (or its prefix up to a `/`) is marked `aria-current="page"` per item at request time (NAVIGATION-21), the others not.

### BUTTONS-96: Hot keys are written as shortcuts

- **Given** a `Button` with `HotKey="Ctrl+S"` and a command, a `Button` with `HotKey="Ctrl+K"` that opens a flyout, and a `Button` with `HotKey="Shift+F1"`
- **When** the page is rendered
- **Then** each `<button>` carries `data-aioros-key` naming its gesture by the browser's key codes (`ctrl+KeyS`, `ctrl+KeyK`, `shift+F1`) and `aria-keyshortcuts` in WAI-ARIA's form (`Control+S`, `Control+K`, `Shift+F1`), which the keyboard module runs (FOCUS-08); a button without a hot key carries neither; and the page plans, with no hidden key button for the window binding Avalonia's `HotKeyManager` registers for each hot key (its own command wrapper, the button already carrying the key).

*Precedent: Avalonia's `HotKeyManager.HotKey` (`Button.HotKey`), registered on the window; WAI-ARIA's `aria-keyshortcuts`.*

### BUTTONS-112: Links write their control content

- **Given** a `HyperlinkButton` whose content is a `TextBlock` (`Text="Read the docs"`, wrapping)
- **When** the page is rendered
- **Then** its `<a>` holds the text block written through its writer as a button's content is (the wrapping text block's `<div>` with its text), not the control's type name (`Avalonia.Controls.TextBlock`); a link of text content keeps its text.

### BUTTONS-116: Choice hot keys are written as shortcuts

- **Given** a `RadioButton` with `HotKey="B"`, a card `RadioButton` of BUTTONS-114 with `HotKey="C"` and a `CheckBox` with `HotKey="Ctrl+D"`
- **When** the page is rendered
- **Then** each `<input>` carries its key as a page shortcut (`data-aioros-key="KeyB"`, `"KeyC"`, `"ctrl+KeyD"`) and as WAI-ARIA's `aria-keyshortcuts`, as a button's hot key does (need 59's shortcuts click the input, which checks it).

### BUTTONS-121: A button waiting for an answer is marked

- **Given** a panel marked `a:Web.Answers` holding a radio button, a disabled button marked `a:Web.NeedsAnswer` and another button
- **When** the page is rendered
- **Then** the panel carries `data-aioros-answers` and the marked button `data-aioros-needs-answer`, which the framework's script follows (SSR-254), and the other button no mark.

*Precedent: shadcn/ui's `QuestionnaireNavigationState` example.*

### BUTTONS-122: A key scopes buttons are marked with their keys

- **Given** a panel marked `a:Web.KeyScope` holding a button with `a:Web.Keys` `Ctrl+Enter Right`, a button whose keys are `Nope Left` and a button with none
- **When** the page is rendered
- **Then** the panel carries `data-aioros-keyscope`, the first button `data-aioros-keys="ctrl+Enter ArrowRight"`, the second `data-aioros-keys="ArrowLeft"` (a key Avalonia's gestures do not name left out), the third no mark, and the page loads the keyboard module, which follows them (SSR-255).

*Precedent: shadcn/ui's questionnaire (`@shadcn/react` 0.3.1's root `onKeyDown`: Ctrl or Meta and Enter, the arrows, Enter on an answer), Avalonia's `KeyGesture.Parse`, WAI-ARIA's `aria-keyshortcuts`.*

### BUTTONS-365: A wrapper keeps its key scope and answers marks

- **Given** a `UserControl` marked `a:Web.KeyScope` around a grid holding a text box and a button with `a:Web.Keys` `Enter` (Moontide's message box, a view of its own), a `Border` with no looks marked `a:Web.Answers` around a panel of choices, and a `UserControl` with no mark around a text
- **When** the page is rendered
- **Then** the user control is an element of its own carrying `data-aioros-keyscope` around the grid's element, so Enter in the field presses the button (SSR-255), and the border one carrying `data-aioros-answers`; the unmarked user control still adds no element, its text written in its place, as a wrapper with nothing of its own is.

*Precedent: found in Moontide, whose `KeyScope` on its message box's `UserControl` was written nowhere, since a wrapper that adds no box is written in its child's place and the mark was not among what keeps one; a mark is a box of its own, as `a:Web.Id` and `a:Web.Tag` are.*

### BUTTONS-123: Stacked lines in a button start at its left

- **Given** a button whose content stacks a short and a long line of text (a name above an e-mail address, as the user menu at the foot of Aioros.Cosmo's sidebar, a button that opens a flyout)
- **When** it is rendered in the browser
- **Then** both lines start at the same left edge as Avalonia lays them out on the desktop, where a `TextBlock`'s alignment is its own (`Left` by default) and never inherited from the button: the browser's style for a `<button>` centers its text (`text-align:center`), so a `<button>` Aioros writes starts it at its start edge (`text-align:start`), a button that opens a flyout too (it was written without it), and only a `TextBlock` whose `TextAlignment` says otherwise centers or ends its lines.

### BUTTONS-124: Buttons with an address are links

- **Given** a button with no command and `a:Web.Href` (a sidebar's menu button, `/docs`, or one bound to its model's address)
- **When** the page is written
- **Then**
  - It is a link (`<a href="/docs">`) with the button's look and content, as a `HyperlinkButton` is, so following it navigates; a button with a command and an `a:Web.Href` stays a button that posts its command.
  - Its content is centered as the button centers it: a `<button>` centers its content itself, the link by `display:inline-flex` with its items and content centered.

### BUTTONS-125: Radio groups are answered from the plan as the engine answers them

- **Given** a radio group of three `RadioButton`s each bound two way to a `bool` of the model, and one of three bound two way to one enum through a converter with a parameter per radio (the usual Avalonia pattern)
- **When** the page is compiled for the web
- **Then** its plan is reusable and describes the group's field, so the page's posts are answered from the plan
- **When** a post picks the third radio through the plan
- **Then** the models are what the engine leaves for the same post: the three `bool`s `false`, `false`, `true`, and the enum `Large` (the converter's `ConvertBack` of the third radio's parameter), and the answer writes the third radio checked.

### BUTTONS-126: A link places its content as its alignment says

- **Given** a `HyperlinkButton` stretched across a 300 px panel with `HorizontalContentAlignment="Center"`, and one with `HorizontalContentAlignment="Right"`
- **When** the page is laid out in a browser
- **Then** each text sits where Avalonia places it, the first centered and the second at the right: a link does not center its content by itself, as a `<button>` does.

### BUTTONS-144: A check box with a command runs it as it is clicked

*Precedent: Avalonia's `CheckBox` is a `ToggleButton`, so a click toggles it and runs its `Command` with its `CommandParameter`, as a button's does; found in the lab's Board, whose subtask check boxes (`IsChecked` bound one way, a `ToggleCommand`) ticked in the browser and posted nothing.*

- **Given** a `CheckBox` whose `IsChecked` is bound one way to the model's `Done` and whose `Command` is bound with the parameter `s1`
- **When** the page is rendered, and a post presses the check box's button
- **Then** the check box's input is followed by a hidden submit button posting the command's id and `s1`, marked `data-aioros-presses`, and the input carries no `data-change`; the post runs the command with `s1`, and the answer writes the check box checked as the model's `Done` now is.

## File picker

### BUTTONS-63: File pickers are file inputs in a label

- **Given** an `a:FilePicker` whose `File` is bound two-way and whose `FileTypes` hold Avalonia's `FilePickerFileTypes.ImageAll` and a type with the pattern `*.pdf` and the MIME type `application/pdf`
- **When** it is rendered
- **Then** it is a `<label>` with the button's look holding its content and a visually hidden `<input type="file" name="f{id}">` without `multiple`, whose `accept` lists each pattern as an extension (`*.png` as `.png`) and each MIME type once, `disabled` when the picker is not enabled, and `data-empty` while its bound `File` is null, read from the model by the plan (SSR-655); the page is marked as taking uploads, and its plan is reusable while its field is not described to plans, so its posts go through the engine.

### BUTTONS-64: File pickers of a list take several files

- **Given** an `a:FilePicker` whose `Files` is bound to a list and whose `FileTypes` include `*.*`
- **When** it is rendered
- **Then** its file input carries `multiple` and no `accept`.

### BUTTONS-65: A posted file is a storage file

- **Given** an `a:FilePicker` whose `File` is bound two-way
- **When** a post carries a file for its field
- **Then** the bound property is Avalonia's own `IStorageFile` for the upload's temporary file (from the window's `StorageProvider`, since Avalonia's storage interfaces cannot be implemented outside it), named as the uploaded file, whose `OpenReadAsync` reads the posted bytes and whose `GetBasicPropertiesAsync` gives their size, and the pressed button's command reads it
- **When** a post carries no file for the field
- **Then** the property keeps its value.

### BUTTONS-66: Several posted files are a list

- **Given** an `a:FilePicker` whose `Files` is bound two-way to an `IReadOnlyList<IStorageFile>`
- **When** a post carries two files for its field
- **Then** the list holds both, in the order posted, each reading its own bytes.

### BUTTONS-67: Clicking opens the storage provider

- **Given** an `a:FilePicker` in a window
- **When** it is clicked
- **Then** it opens its top level's `StorageProvider` file picker (`OpenFilePickerAsync`) titled with its text content, with `AllowMultiple` only when `Files` is bound and its `FileTypes` as the filter, and the chosen file becomes `File` (all chosen files `Files`)
- **When** the picker is cancelled
- **Then** `File` keeps its value.

### BUTTONS-117: A themed file picker is written through its template

- **Given** an `a:FilePicker` with a library's control theme (Aioros.Cosmo's file input: a 36 px high picker whose `PART_Root` `Border` takes its 1 px `#e5e5e5` border, 6 px radius and `12,4` padding, holding a left-aligned row of a medium "Choose File" text and a `PART_FileName` text showing the chosen file's name, or "No file chosen")
- **When** the page is rendered
- **Then** it is still a `<label>` holding its hidden file input, its class carries the root's border, radius and padding, it holds the template's two texts, the name text marked `data-aioros-file-name`, the first text where Avalonia places it and the second its 8 px after on the same line, as on the desktop (SSR-251 writes the chosen name in it).

*Precedent: shadcn/ui's `<Input type="file">` (the `file:` button styles beside the chosen name), Aioros's library buttons written through their template (BUTTONS-91).*

### BUTTONS-118: A themed file picker names its choice on the desktop

- **Given** an `a:FilePicker` themed with a `PART_FileName` text reading "No file chosen" on the desktop
- **When** the user picks `photo.png`
- **Then** the text reads `photo.png`; when a picker of several picks `a.pdf` and `b.pdf`, it reads `a.pdf, b.pdf`; and when the model clears the file, it reads "No file chosen" again, as Chromium's file input names its choice (SSR-251 does the same on the web).

### BUTTONS-119: An implicit file picker theme is taken by its style key

- **Given** resources holding a `ControlTheme` keyed by `a:FilePicker`'s type (a library's implicit file input theme)
- **When** an `a:FilePicker` with no `Theme` of its own is shown
- **Then** it takes that theme (its template's `PART_FileName` is found), and an `a:FilePicker` under resources without one takes the `Button` theme, as Avalonia picks a control's implicit theme by its style key.

### BUTTONS-127: A themed empty text follows its binding

- **Given** an `a:FilePicker` whose theme's `PART_FileName` binds its text with a `TemplateBinding` (a translated empty text)
- **When** the bound value changes from `A` to `B` while no file is chosen
- **Then** the text reads `B`; when the user picks `photo.png`, it reads `photo.png`; when the file is cleared and the value has changed to `C` meanwhile, it reads `C`, the theme's binding being in charge again as it was.

### BUTTONS-128: Links and invoker buttons keep their minimum height

- **Given** a `HyperlinkButton` with `a:Web.Href`, `MinHeight="44"` and `MinWidth="45"`, a `Button` with `a:Web.Closes="True"` and `MinHeight="46"`, and a `HyperlinkButton` given `MinHeight="47"` by a style under a container query
- **When** the page is written for the web
- **Then** the link carries `min-height:44px` and `min-width:45px`, the closing button `min-height:46px`, and the container rule `min-height:47px`, as Avalonia lays them out on the desktop and as a posting button already carries its own; so an app can give its links a touch target of 44 px without fixing their `Height`.

## Button theme

### BUTTONS-132: A button keeps its set height when its content overflows

- **Given** a column 200 px wide holding three buttons, each followed by a text: two buttons `Height="48"` whose control theme's template is a panel around a `PART_Border` with `ClipToBounds="True"` and a padding of 8, its content presenter centering vertically (Aioros.Cosmo's `c:SidebarMenuButton` with `lg`), holding an icon beside a title that wraps to two lines above a version line, the first with a `Flyout` (the sidebar's header) and the second without; and a Fluent button `Height="40"` with `HorizontalContentAlignment="Left"` holding two lines
- **When** the page is laid out natively and in Chromium
- **Then**
  - On both, each text after a button starts at the button's top plus its `Height`: the web honors the set height and the button never grows with its content.
  - On both, the first line of each button's content starts at the button's top padding, as Avalonia arranges content taller than its slot from its start (a centered child is clamped to its slot); the web aligns content with `safe` alignment, and a template's root fills the button, as Avalonia arranges it in the button's box, so the template's clipping border clips what overflows instead of the content centered and spilling above and below the button.

*Precedent: Avalonia's `Layoutable.ArrangeCore`, which clamps an arranged size to the slot before aligning it, and WPF's layout, which does the same; the CSS Box Alignment module's `safe` overflow alignment, which falls back to `start` when the content overflows, as Chromium's own `<button>` centers its content. Issue #220.*

### BUTTONS-78: Focus visible looks of the theme are written

- **Given** a `Button` whose control theme sets, under `^:focus-visible /template/ ContentPresenter#PART_ContentPresenter`, the presenter's `BorderBrush` (`#999999`) and `BoxShadow` (`0 0 0 3 #80999999`), as shadcn/ui's focus ring in Aioros.Cosmo
- **When** the page is rendered
- **Then** the `<button>` carries a `:focus-visible` rule with `border-color:#999999` and `box-shadow:0px 0px 0px 3px rgba(153,153,153,0.502)`, as Avalonia gives the keyboard-focused button, and since the theme sets `FocusAdorner` to null the browser's own focus outline is off (`outline:none`), as Avalonia draws no focus adorner; a Fluent button, whose theme has no `:focus-visible` style and whose focus adorner Fluent draws, gets no `:focus-visible` rule and keeps the browser's outline.

### BUTTONS-79: Template part shadows are written

- **Given** a `Button` whose control theme gives its content presenter a `BoxShadow` of two shadows, one inset with a spread and colors with alpha (`0 1 2 0 #0d000000, inset 0 0 0 1 #33ff0000`)
- **When** the page is rendered
- **Then** the button's style carries `box-shadow:0px 1px 2px 0px rgba(0,0,0,0.051),inset 0px 0px 0px 1px rgba(255,0,0,0.2)`, and a `:pointerover` style that changes the shadow writes the new shadow in the `:hover` rule.

### BUTTONS-80: Pressed looks compose with pointer over

- **Given** a `Button` whose control theme has a `^:pointerover` style (background `#333333`) and no `:pressed` style
- **When** the page is rendered
- **Then** its `:hover` rule sets `#333333` and no `:active` rule brings back the rest background, since Avalonia's pressed button is also pointed; a theme with a `^:pressed` style (background `#555555`) gets an `:active` rule with it after the `:hover` rule, and a `^:pointerover:pressed` style that differs from both (background `#777777`) gets a `:hover:active` rule.

### BUTTONS-81: Disabled buttons have no state rules

- **Given** an enabled and a disabled `Button` of a theme with `:pointerover` and `:pressed` styles
- **When** the page is rendered
- **Then** the enabled button's state rules apply only while it is not `:disabled` (`:not(:disabled):hover`, `:not(:disabled):active`) and the disabled button has no state rules, as Avalonia never points at or presses a disabled control.

### BUTTONS-82: Hyperlink buttons follow their theme

- **Given** a `HyperlinkButton` whose control theme is based on a button theme with a border brush (`#e5e5e5`, 1 px) and no text decorations
- **When** the page is rendered
- **Then** its `<a>` has `border-color:#e5e5e5` and no underline at rest or on hover, as its theme says; a Fluent `HyperlinkButton` stays underlined as its theme's `TextDecorations` say.

### BUTTONS-83: Pointer over styles set text decorations

- **Given** a `Button` whose control theme sets `TextBlock.TextDecorations` to `Underline` in a `^:pointerover` style (shadcn/ui's `link` variant)
- **When** the page is rendered
- **Then** the `<button>` has `text-decoration:none` at rest and its `:hover` rule sets `text-decoration:underline`.

### BUTTONS-84: Content line height of the template is written

- **Given** a `Button` whose template sets `TextBlock.LineHeight="20"` on its content presenter
- **When** the page is rendered
- **Then** the `<button>` has `line-height:20px`, so its text content is laid on Avalonia's line; a Fluent button keeps the line height of its font.

### BUTTONS-85: Bound object content takes its template

- **Given** a `Button` whose `Content` is bound to a model object, one with an explicit `ContentTemplate` and one with a typed `DataTemplate` in scope (each a `TextBlock` bound to the object's `Name`)
- **When** the page is compiled
- **Then** the plan is reusable and each render writes inside each `<button>` what the template builds for that model's object (its name), as Avalonia renders it, instead of the object's `ToString`.

### BUTTONS-91: Template parts around the content are written

- **Given** a `Button` whose control theme's template is a `PART_Root` `Border` (transparent, its padding `12,0` from the button's, `#f5f5f5` under `:pointerover`, a `BoxShadow` under `:focus-visible`) holding a row of a 16 px chevron `Path` in a `Viewbox` and the content presenter, as Aioros.Cosmo's `c:PaginationPrevious`, and a button of the same template that opens a `Flyout`, as `c:NavigationMenuTrigger`
- **When** the page is rendered
- **Then** each is still a native `<button>` (a submit with its `_btn` value, the flyout's a `popovertarget` toggle) whose class has the root part's box (`padding:0 12px`) and whose state rules give it the root's `:hover` background and `:focus-visible` shadow, and inside it the template's parts are written in order: the row with the chevron's `<svg>` and the text; a `Content` bound to the model plans reusable, writing each model's text after the chevron as Avalonia's render does; a button whose template's root is the content presenter (Fluent's) is written as before, its content alone.

### BUTTONS-95: Zero padding of the theme is written

- **Given** a `Button` whose control theme sets `Padding="0"` and a transparent background that its template's `PART_ContentPresenter` takes (Aioros.Cosmo's breadcrumb trigger), and a `Button` of a theme with `Padding="16,0"`
- **When** the page is rendered
- **Then** the first `<button>`'s style has `padding:0` and no background of its own (the document's base style gives every button `background:none`), so neither the browser's own `padding:1px 6px` nor its button face shows, and the second has `padding:0px 16px 0px 16px`.

### BUTTONS-99: Content alignment of the template is written

- **Given** a `Button` whose template is its `PART_ContentPresenter` with `HorizontalContentAlignment="Stretch"` and the presenter's default vertical alignment (Aioros.Cosmo's navigation menu link, a title and a description in a `StackPanel`), a `Button` of that theme with `HorizontalContentAlignment="Right"` and `VerticalContentAlignment="Bottom"`, a `Button` of that theme centering its content both ways, and a Fluent `Button` (whose presenter stretches its content, as Avalonia's Fluent theme leaves it)
- **When** the page is rendered
- **Then** the first button lays its content out from its start as Avalonia's presenter does (`display:grid;justify-items:stretch;align-items:stretch;text-align:start`, so the browser's centering of a button's content does not apply), the second `justify-items:end;align-items:end;text-align:end`, the centered one none of them (the browser's own alignment), and the Fluent button `justify-items:stretch;align-items:stretch;text-align:start`.

### BUTTONS-100: Open flyout looks of the theme are written

- **Given** a `Button` with a `Flyout` whose control theme gives it a background and a foreground under `:flyout-open`, another background under `:flyout-open:pointerover`, and turns a template part (a chevron `Viewbox`) by 180° under `:flyout-open` (Aioros.Cosmo's navigation menu trigger)
- **When** the page is rendered
- **Then** the button's look under `:flyout-open` is a rule under `:has(+:popover-open)` (its popover is open; Radix's `data-state=open`), the combined state a rule under `:hover:has(+:popover-open)`, and the chevron carries a class turning it by 180° while its button's popover is open (`[popovertarget]:has(+:popover-open) .name{transform:…}`).

### BUTTONS-111: Buttons of parts lay their content out as their template does

- **Given** a `Button` whose template's root is a named border around its `PART_ContentPresenter` aligned left and centered down, one of that theme centering its content both ways, and a `Button` whose template's root is a panel of parts (a named border around a dock panel holding the presenter, as Aioros.Cosmo's sidebar header, footer and sub-menu buttons)
- **When** the page is rendered
- **Then** the first lays its content out as its presenter aligns it (`display:grid;justify-items:start;align-items:center;text-align:start`) instead of the browser centering it, as BUTTONS-99 does for a template that is its presenter; the centered one keeps the browser's own alignment; and the panel's button lays its parts out over its whole box with its texts from their start (`display:grid;justify-items:stretch;align-items:stretch;text-align:start`), as Avalonia stretches a template's root.

### BUTTONS-113: Copying buttons copy in the browser

- **Given** a button marked `a:Web.Copies` with a text holding a quote and an angle bracket, whose template overlays a copy icon and a check icon at opacity 0 and whose theme swaps their opacities under `:copied` (Aioros.Cosmo's `c:CodeBlockCopyButton`), a button whose `a:Web.Copies` is bound to the model's `Command`, and a plain button after them
- **When** the page is planned
- **Then**
  - The plan is reusable and writes what Avalonia renders; each copying button is a `<button type="button" data-aioros-copies="…">` holding its text escaped (the bound one the model's, for each model), not a field of the form (the plain button keeps `value="0|"`), and its class gives its template's parts their `:copied` looks under `[data-copied]` (the copy icon `opacity:0`, the check `opacity:1`).
  - The native targets ignore the hint: the button's own code copies.
  - Precedent: shadcn/ui's `CodeBlockCopyButton` (`navigator.clipboard.writeText`, then its check for 2000 ms).

### BUTTONS-120: A link themed with more than its content is written through its template

- **Given** a `HyperlinkButton` whose theme's template is a named `Border` holding an icon beside its `PART_ContentPresenter` (a library's link with an icon, Aioros.Cosmo's marker link), a `:pointerover` style on that border, a `:pressed` style setting the link's foreground, a style underlining its content presenter, and a plain `HyperlinkButton`
- **When** the page is rendered
- **Then** the themed link is one `<a href>` whose look is the border's (its background, its hover background in a `:hover` rule, and `text-decoration:none`, so the browser's own underline of a link does not show) and which holds the template's parts, the icon and then the content, its text underlined as the presenter gives it and taking its color from the link, so the link's pressed color (an `:active` rule) colors it as Avalonia's inherited foreground does; the plain link stays its content alone in `<a href>`.

*Precedent: Avalonia's `HyperlinkButton` (a `Button` whose template a theme replaces), Semi.Avalonia's and shadcn/ui's links with an icon (`MarkerLinkButton` with `asChild`), HTML's `<a>` holding flow content.*

## Toggle theme

### BUTTONS-86: Check boxes draw their themes mark

- **Given** a `CheckBox` whose control theme draws a 16 px `PART_Border` (border `#e5e5e5`, 1 px, radius 4, a `BoxShadow`) holding a stroked check `Path` shown under `:checked` with the border's background `#171717`, a `:focus-visible` shadow, a content presenter 12 px from the box with `TextBlock.LineHeight="14"` and `FocusAdorner` null (Aioros.Cosmo's), and a Fluent `CheckBox`
- **When** the page is rendered
- **Then** each checkbox `<input>` is drawn with `appearance:none` as its theme draws the mark: the themed one 16 px square with that border, radius, shadow and a transparent fill at rest, `#171717` and the check glyph as an SVG background from the template's own path (stroke `#fafafa`) while checked, the focus shadow while focused from the keyboard and no browser outline, its `<label>` laying the content 12 px from the box on a 14 px line; the Fluent one 20 px square with an 8 px gap, as Fluent's `NormalRectangle` and padding say.

### BUTTONS-87: Radio buttons draw their themes circle

- **Given** a `RadioButton` whose control theme draws a 16 px round `PART_Border` (border `#e5e5e5`) holding an 8 px `Ellipse` dot shown under `:checked`, with its content 12 px away
- **When** the page is rendered
- **Then** its radio `<input>` (with no class of its own) is drawn with `appearance:none` 16 px square with that border and an 8 px radius, the dot as an SVG background (fill `#171717`) while checked, and its `<label>` lays the content 12 px from the circle.

### BUTTONS-88: Toggle switches draw their themes track and knob

- **Given** a `ToggleSwitch` whose control theme draws a 32 by 18 px `OuterBorder` (`#e5e5e5`, `#171717` when checked) with a 16 px knob `Ellipse` in `PART_MovingKnobs` on a 14 px `PART_SwitchKnob` canvas 1 px from the left, its content to the right 8 px away, no on and off contents and a 150 ms knob transition
- **When** the page is rendered
- **Then** its `<input role="switch">` is drawn 32 by 18 px with the track's fill and radius, the knob as an SVG background at `1px 1px` (`15px 1px`, the canvas's width further, while checked) with `transition:background-position 150ms cubic-bezier(0.4,0,0.2,1) 0ms`, and the `<label>` holds the switch then its content in a row 8 px apart, with no on and off spans.

### BUTTONS-89: Toggle button states follow the theme per class

- **Given** two `ToggleButton`s of one control theme, one checked and one with the `outline` class whose `:pointerover` style sets another foreground (`#262626` where the default's is `#737373`)
- **When** the page is rendered
- **Then** each `<label>` has its theme's unchecked look at rest (transparent, `#0a0a0a`) whatever its current state, the `:checked` look under `:has(>input:checked)`, and its own class's `:hover` look, as Avalonia's styles resolve them per control, instead of one set of Fluent keys for every toggle.

### BUTTONS-130: A toggle's content controls take its checked color

- **Given** under the Fluent theme a `ToggleButton` holding a `TextBlock`, one holding a `TableViewCell` with a text, one holding a `StackPanel` with a `TextBlock`, one holding a `TextBlock` whose `Foreground` is red, and a `ToggleSplitButton` holding a `TextBlock`
- **When** each is rendered unchecked and checked, by the plan from the page's own state and by Avalonia
- **Then** the plan's render of each state is byte for byte Avalonia's: a text that sets no foreground of its own is written without a color, so it takes the toggle's color, white under `:has(>input:checked)`, as Avalonia's inherited foreground gives it the checked foreground; the red text keeps its own color in both states ([#158](https://github.com/singularengine/aioros/issues/158)).

*Precedent: Fluent's `ToggleButton` theme, which sets `ToggleButtonForegroundChecked` on its `PART_ContentPresenter` and lets the content inherit it; Aioros writes an item's content inside the element that carries the item's look the same way (`HtmlContext.WriteInItem`).*

### BUTTONS-90: Three state check boxes draw their themes mark

- **Given** a three-state `CheckBox` of the theme of BUTTONS-86 whose `:indeterminate` style fills the box `#525252`
- **When** the page is rendered
- **Then** each of its three labels draws its `.box` as the theme's 16 px box with radius 4, the checked label (`c3`) with `#171717` and the indeterminate one (`i3`) with `#525252`, as the theme draws each state.

### BUTTONS-114: Card radio buttons hold their templates parts

- **Given** `RadioButton`s whose control theme (not Fluent's) is a card: a named root border (`PART_Card`, a 1 px `#e5e5e5` border, an 18 px radius, 16 by 12 px padding) around a grid of a 16 px round indicator holding an 8 px dot shown under `:checked`, a stack of the content presenter and a description text, and a 20 px shortcut border holding a text; the card filled `#f0f0f0` and bordered `#171717` under `:checked` (Aioros.Cosmo's questionnaire choice); and a Fluent `RadioButton` beside them
- **When** the page is rendered
- **Then** each themed radio is a `<label>` that takes the card's look (its border, radius and padding at rest, its fill and border `:has(input:checked)`, its fill under `:hover`) and holds the template's parts laid out as the grid lays them: the indicator written as the radio `<input>` itself, drawn as the theme draws the indicator (`appearance:none`, 16 px, the dot as an SVG background while checked), the content, the description and the shortcut's text; the radios share one field as BUTTONS-08 says; a disabled checked card, whose state cannot change, is written in its checked look; a radio whose theme's root is a named border with no frame around only its mark and its content (Semi.Avalonia's) and the Fluent radio are written as before (BUTTONS-87, BUTTONS-08).

### BUTTONS-115: Card check boxes hold their templates parts

- **Given** a `CheckBox` whose control theme (not Fluent's) is the card of BUTTONS-114 with a 16 px square indicator holding a check `Path` shown under `:checked`
- **When** the page is rendered
- **Then** it is a `<label>` taking the card's look with its checked look `:has(input:checked)`, holding its checkbox `<input>` drawn as the indicator (the check as an SVG background while checked) among the template's other parts, and a post that omits it unchecks it as BUTTONS-03 says.

### BUTTONS-145: A toggle button drawn by its own template holds its template's parts

- **Given** a `ToggleButton` whose control theme (not Fluent's) draws a pill: a named root border (`PART_Frame`, radius 999, 14 by 7 px padding, a `#14FFFFFF` fill and a 1 px `#22FFFFFF` border) around a row of an 8 px `Ellipse` dot (`#5B6070`) and its content presenter, its `:checked` styles turning the foreground white, the dot `#2BD18B` (`^:checked /template/ Ellipse#PART_Dot`) and the frame's border `#552BD18B` (Arcade Hub's friends pill), checked, and the same toggle unchecked
- **When** the page is rendered
- **Then** each is a `<label>` that takes the frame's look and holds its checkbox `<input>` (posting `on` as BUTTONS-03 says) and the template's parts: the dot an 8 px circle filled `#5B6070` at rest, the checked fill, border and foreground written under `:has(input:checked)`, the same classes for both toggles, and no Fluent accent fill (`#0078d4`-like `ToggleButtonBackgroundChecked`) anywhere.

*Precedent: Avalonia's `ToggleButton` is drawn by whatever template its theme gives (`ControlTheme`, `TargetType="ToggleButton"`); Aioros writes a choice whose theme is a card the same way (BUTTONS-114), its native input keeping the form and the keyboard.*

### BUTTONS-146: A themed button's bound content shown by its template's presenter is planned

- **Given** a `Button` whose control theme's template shows its content through an unnamed `ContentPresenter` (`Content="{TemplateBinding Content}"`) inside a named border, its `Content` bound with `StringFormat='{}{0} played'`, in the `ContentTemplate` of a `TransitioningContentControl` (Arcade Hub's ghost button), compiled for Earth
- **When** the plan writes the page for Jupiter
- **Then** the page keeps its plan and the button reads `Jupiter played`, with no `Earth`.

*Precedent: Avalonia's `ContentPresenter` shows whatever its `Content` is bound to, named `PART_ContentPresenter` or not; a template's presenter bound to the button's `Content` shows it as the Fluent one does (BUTTONS-16).*

## Key binding

### BUTTONS-97: Key bindings are written as hidden command buttons

- **Given** a page whose root `UserControl` has a `KeyBinding` for Ctrl+S bound to a method command (`SayHello`, enabled by `CanSayHello`) and a `StackPanel` with a `KeyBinding` for Ctrl+Shift+A bound to `ArchiveAsync` with `CommandParameter="30"`
- **When** the page is rendered
- **Then** each binding is a hidden `<button type="submit" name="_btn">` numbered with the page's buttons (`0|`, `1|30`) and carrying `data-aioros-key` and `aria-keyshortcuts` as a hot key does (BUTTONS-96): the root's (and its window's) first in the page and document-level, the panel's right before the panel's element and marked `data-aioros-scope`; the Ctrl+S button is `disabled` while `CanSayHello` is false and enabled once it is true, and the plan writes what Avalonia renders in both states; a `KeyBinding` whose command is not bound to the model (set in code) leaves the page to the Avalonia engine with the reason `KeyBinding.Command`.

*Precedent: Avalonia's `KeyboardDevice`, which tries the `KeyBindings` of the focused element and then of each ancestor up to the top level, and `KeyBinding.TryHandle`, which runs the command only when it can execute.*

### BUTTONS-98: Key bindings run their commands when posted

- **Given** the page of BUTTONS-97
- **When** a post names the panel's key binding with `1|30`
- **Then** `ArchiveAsync(30)` runs, through the plan and through the Avalonia engine
- **When** a post names the root's binding while `CanSayHello` is false
- **Then** nothing runs
- **When** a post names a key binding with a parameter it was not written with (`1|31`)
- **Then** the post is a conflict (`409`) and nothing runs.

*Precedent: Avalonia's `KeyBinding.TryHandle` (`CanExecute`, then `Execute(CommandParameter)`); "Buttons verified after binding".*

## Shell

### BUTTONS-110: Buttons whose parts have no border reset the browsers

- **Given** a templated button whose template's root is a panel holding a 2 px line (no border and no content presenter at its root: Aioros.Cosmo's sidebar rail, a 16 px strip), and a button whose template's root is a named border with a 1 px border
- **When** they are rendered
- **Then** the first button's element resets the browser's button border and padding (`border-width:0;padding:0;`), so only its parts show, and the second, whose border's look is its own, is not reset.

## Focus the model sets

### BUTTONS-134: Buttons the model makes unfocusable leave the tab order

- **Given** a button whose `Focusable` is bound, one with `Focusable="False"` and one without, and a list whose item buttons bind `Focusable` to the item (Aurora's covers)
- **When** the page is compiled for one model and rendered for another, also from the plans file
- **Then** the plan is reusable, each button Avalonia cannot focus in the model is written `tabindex="-1"` (still clicked, as Avalonia still clicks it), the others are not, and the second model's page matches its desktop render within 3% of its pixels; a theme's or a type's default focusability is left to the part's own writer (a list's options rove their own tab index).

*Precedent: HTML's `tabindex="-1"`, which removes an element from sequential focus navigation and keeps it clickable, as Avalonia's `Focusable="False"` takes a control out of the tab order.*

## Default buttons

### BUTTONS-140: A default button is marked for the keyboard script

- **Given** a `Button` with `IsDefault="True"` and one without
- **When** the page is rendered
- **Then** the first button's element carries `data-aioros-default` and the second's does not.

*Precedent: FOCUS-21; Avalonia's `Button.IsDefault`.*

### BUTTONS-141: A button bound to an item posts the item's digest, not its text

- **Given** an items control of records (an id, a text and the names of who reacted) whose template holds a `Button` with `CommandParameter="{Binding}"` and a command of the page's that takes the record, beside a button whose parameter is the text `7`
- **When** the page is written by the engine and by its plan (read back from a plans file), and the second item's button is posted to the engine and to the plan
- **Then** each item's button value is its token, `|`, `#` and sixteen hex digits, the same in both, with neither the record's text nor its names in the page; the text parameter is still `7`; both posts run the command with the second record.

*Precedent: React's keys and LiveView's `phx-value-id`, which carry an item's identity rather than the item; found in the lab's Pulse, whose reply and reaction buttons wrote each message's whole `ToString()` (its text and everyone who reacted) into every button.*

## Contents the model gives

### BUTTONS-135: A toggle button's text the model gives follows it

*Precedent: found in Atlas, whose place page went to the engine for `ToggleButton Content="{Binding FavoriteText}"`; Avalonia's presenter shows a text content as a text block, as it does for a `Button`, whose bound text the plan already follows.*

- **Given** a `ToggleButton` whose `Content` is bound to a text of the model, beside one with a constant text
- **When** the page is compiled for one model and rendered for another, also from the plans file
- **Then** the plan is reusable and writes the model's text in the toggle's label as a slot ("Saved"), the same HTML as a page compiled with that model, and the second model's page matches its desktop render within 3% of its pixels; a toggle whose bound content is a control keeps being written from its control.

### BUTTONS-136: A toggle button inside a list item is no label inside a label

*Precedent: found in Atlas, whose favourite star (`ToggleButton` in a `ListBox` item template) was a `<label>` inside the item's `<label>`, which HTML's content model forbids (a label has no label descendants); a press on interactive content inside a label does not run the label's activation (HTML's label activation behavior), so the star's own check box, covering it, takes the press as Avalonia's inner toggle does.*

- **Given** a `ListBox` whose item template holds a `ToggleButton` beside the item's text, the toggle's `IsChecked` bound to the item
- **When** the page is rendered and the second item's toggle is clicked in Chromium
- **Then** no `<label>` holds another (the toggle is a `<span>` whose check box covers it, `class="vh vc"`), the click checks the toggle's box and leaves the item unselected, and a click on the item's text selects the item.

### BUTTONS-142: A toggle a state transforms in a list keeps its rest look in its class

*Precedent: the side finding of LAYOUT-114, a `ToggleButton.star:checked` setting `RenderTransform` on a toggle whose `IsChecked` an item binds, as Atlas's favourite star could. Fluent's `ToggleButton` theme transitions `RenderTransform` (75 ms, for its pressed scale), so taking `:checked` away to read the toggle at rest started a transition and read its start, the checked scale, into the class the plan learned from a checked item. Avalonia's look at rest is the value once the transition ends, as `StateLooks.Resolve` already reads it with transitions held off.*

- **Given** an items control whose items' template holds a `ToggleButton` with the class `star`, its `IsChecked` bound one way to the item, a style `ToggleButton.star:checked` setting `RenderTransform` to `scale(1.2)`, the first item checked and the second not
- **When** the page is compiled for one model and rendered for another, also from the plans file
- **Then** the plan is reusable and writes the same HTML as a page compiled with each model: each toggle's class holds no `transform`, and the checked state's rule (`:has(>input:checked)`) holds `transform:matrix(1.2,0,0,1.2,0,0)`.

### BUTTONS-143: A button clips content wider than itself

*Precedent: Avalonia arranges a button's content in the button's box and its content presenter clips what overflows it, as the desktop render shows; CSS's `overflow:clip`; found in the lab's Calendar, whose month cells (buttons of event chips) spilled their long titles into the next day on the web.*

- **Given** an 80 px wide `Button` whose content is a horizontal stack of a 200 px red border, over a white page
- **When** the page is rendered on the desktop and laid out in Chromium
- **Then** both leave the page white 40 px right of the button and paint red inside it.

### BUTTONS-147: A check box holding a switch draws only its own mark

*Precedent: Avalonia's check box draws its mark from its own template's parts, and what its content presenter holds is drawn by that content; found by the generated pages' check (ENGINE-331) on a `CheckBox` whose content is a `ToggleSwitch`, whose mark took the switch's knob, so its look changed with the switch's state.*

- **Given** a `CheckBox` whose content is a `ToggleSwitch` that is on, and the same with the switch off
- **When** both are rendered
- **Then** the check box's mark is the same in both, and its look draws no knob of the switch (no `background-position` of the switch's knob layer).

## Lab renders, fourth batch

### BUTTONS-208: A panel a button centers is centered as Avalonia centers it

*Precedent: Avalonia's `ContentPresenter` arranges its child at its desired size, aligned by `HorizontalContentAlignment` and `VerticalContentAlignment` (`ContentPresenter.ArrangeOverride`), Avalonia 12.2.1; the browser centers only a button's inline content (`text-align:center` in the UA style sheet), and a block child, as a panel is written, takes the button's whole width. Found in the lab's Wavelength, whose back button's icon, a `Path` inside a `Grid`, sat 6 px left of the centre of the 44 px round button.*

- **Given** a 44 px button centering its content both ways whose content is a `Grid` holding a 16 × 17 `Path`, and one whose content is the `Path` itself
- **When** they are rendered
- **Then** the first button is a grid that centers its item both ways (`display:grid;justify-items:center;align-items:center;`), so the panel is as wide as its path and in the middle of the button; the second has no grid of its own, its drawing centered as the browser centers a button's inline content.

### BUTTONS-209: A combo box's placeholder is faded as Fluent fades it

*Precedent: Avalonia's Fluent `ComboBox` template shows its `PlaceholderText` in a `TextBlock` named `PlaceholderTextBlock` with `Opacity="0.5"` over the placeholder foreground (`ComboBox.xaml`, Avalonia 12.2.1), so the text is drawn at half its colour's alpha. Found in the lab's Forge, whose placeholder "Bread and grains" was full black on the web.*

- **Given** a 200 px `ComboBox` with `PlaceholderText` and no selection
- **When** the page is rendered
- **Then** its `<select>` has a class whose rule colours it while its placeholder option is chosen, `:has(>option[value=""]:checked){color:rgba(0,0,0,0.498)}`, the black foreground at the part's opacity.
## Choices the app's styles draw

### BUTTONS-300: A choice whose template a style sets is drawn as its template

*Precedent: Avalonia draws a `RadioButton` or a `ToggleButton` with the `ControlTemplate` a style's `Template` setter gives it, in place of its theme's, and its states' styles restyle that template (`RadioButton.tab:checked`); the HTML pattern of a styled choice is a label around a native input it covers, as the card choices of BUTTONS-86 are. Found in the lab's Gridlock, whose sheet tabs (a flat border with a rounded bottom, green when checked) were native radio circles on the web.*

- **Given** two `RadioButton`s of one group with the class `tab`, a style `RadioButton.tab` setting a `Template` whose root is a border named `bd` (padding `10,4`, radius `0,0,6,6`, `#EEEEEE`) around a content presenter, and `RadioButton.tab:checked /template/ Border#bd` setting `#22AA55`, the first checked; and the same with `ToggleButton`s, the template's border taking `{TemplateBinding Background}` and `ToggleButton.tab:checked` setting `Background`
- **When** the page is rendered
- **Then** each choice is a `<label>` holding its native input (`type="radio"` of the group, or `type="checkbox"`) laid over it and its content, with no native radio circle (no `rb` look class); the label's own look holds `border-radius:0px 0px 6px 6px`, `padding:4px 10px 4px 10px` and the unchecked fill, and its rules hold the checked fill under `:has(input:checked)` (`#22aa55`, and `#eef7f2` for the toggles), not in the label's own look.

### BUTTONS-301: A style's frame on a radio button or a check box draws on its label

*Precedent: Fluent's `RadioButton` and `CheckBox` templates draw their `RootBorder` with the control's `Background`, `BorderBrush`, `BorderThickness` and `CornerRadius`, and place the content at the control's `Padding`; CSS draws the same frame on the label that holds the input. Found in the lab's Nimbus, whose fare choices (outlined cards, the checked one tinted) were bare radios on the web.*

- **Given** a `RadioButton` in a border with the class `fare`, a style `Border.fare > RadioButton` setting `Padding` `12`, `CornerRadius` `8`, `BorderBrush` `#888888` and `BorderThickness` `1`, and `Border.fare > RadioButton:checked` setting `Background` `#DDEEFF`; and a plain `RadioButton` beside it
- **When** the page is rendered
- **Then** the styled radio's label class holds `border-width:1px 1px 1px 1px`, `border-style:solid`, `border-color:#888888`, `border-radius:8px 8px 8px 8px` and `padding:12px 12px 12px 0`, and its rules give `background:#ddeeff` under `:has(>input:checked)`; the plain radio's label class holds no `border-width` and no `padding`.

### BUTTONS-302: A toggle's content shows and hides the parts its states' styles show and hide

*Precedent: Avalonia applies `ToggleButton.play:checked Path.pause` to the toggle's content as its state changes, showing a part a style hides at rest (`IsVisible` `False`) and hiding another, as a play button swaps its triangle for its pause bars; CSS shows a part under the checked input's state with `:has(>input:checked)`. Found in the lab's Wavelength, whose play button never drew its pause bars on the web.*

- **Given** a `ToggleButton` with the class `play` whose content is a panel of a `Path` with the class `tri` and a `Path` with the class `pause`, a style `Path.pause` setting `IsVisible` `False`, `ToggleButton.play:checked Path.pause` setting it `True` and `ToggleButton.play:checked Path.tri` setting it `False`
- **When** the page is rendered and laid out in Chromium, before and after the toggle is clicked
- **Then** both paths are written; before the click the triangle is shown and the pause bars are not displayed, and after it the pause bars are shown and the triangle is not displayed, as the desktop shows them.

### BUTTONS-303: A toggle with a command runs it when it is pressed

*Precedent: Avalonia's `ToggleButton.OnClick` flips the toggle's state, then raises `Click` and runs its `Command` with its `CommandParameter`, so a state bound one way follows the model the command changes; a button's press posts its command on the web (BUTTONS-01). Found in the lab's Docket, whose theme switches ticked a checkbox in the browser and never switched the theme.*

- **Given** two `ToggleButton`s, `Light` and `Dark`, each with `IsChecked` bound one way to the model's `IsLight` and `IsDark`, `Command` bound to the model's `UseThemeCommand` and `CommandParameter` `light` and `dark`, the model's theme light
- **When** the page is rendered, and the press of `Dark` is posted
- **Then** each toggle is written with a submit button (`name="_btn"`) over it and its checked state on an input the visitor does not reach (`tabindex="-1"`), `Light`'s checked and pressed (`aria-pressed="true"`); the post runs the command once with `dark`, and the answer shows `Dark` checked and `Light` not.

## Lab plan reach, fourth batch


### BUTTONS-332: A radio button with a command runs it when it is pressed

*Precedent: Avalonia's `RadioButton` is a `ToggleButton` whose `Toggle` only checks it, then raises `Click` and runs its `Command` with its `CommandParameter`, so a group whose `IsChecked` is bound one way follows the model the command changes, as a toggle does (BUTTONS-303). Found in the lab's Kiln, whose kiln picker checked "Test kiln" in the browser and never switched kilns.*

- **Given** two `RadioButton`s of one group, `Light` and `Dark`, each with `IsChecked` bound one way to the model's `IsLight` and `IsDark`, `Command` bound to the model's `UseThemeCommand` and `CommandParameter` `light` and `dark`, the model's theme light
- **When** the page is rendered, and the press of `Dark` is posted, then the press of `Light` while it is checked
- **Then** each radio is written with a submit button (`name="_btn"`, `role="radio"`) over it and its checked state on a radio the visitor does not reach (`tabindex="-1"`), `Light`'s checked (`aria-checked="true"`); the first post runs the command once with `dark` and the answer shows `Dark` checked and `Light` not; pressing the checked `Light` keeps it checked and runs the command with `light`.
### BUTTONS-334: A radio button with a command is pressed through the plan

*Precedent: BUTTONS-332 writes a radio button with a command as a submit button over its checked state; Avalonia's `RadioButton.Toggle` checks it and its `Command` runs, so a checked state bound one way follows the model the command changed. The plan described the button with its group's radio field instead of its command, found no command for the press and answered it 409, which the lab's Kiln met once its theme switch let its posts be planned (ENGINE-887): its kiln radios sent the page back as stale.*

- **Given** BUTTONS-332's two radio buttons, `Light` and `Dark`, their `IsChecked` bound one way and their `Command` bound with `light` and `dark`
- **When** the press of `Dark` is posted through the plan and through the engine
- **Then** the plan answers it (rendered), runs the command once with `dark`, and writes what the engine writes for the same post.

### BUTTONS-304: Radios of one group across a list's items keep the plan

*Precedent: Avalonia groups radio buttons by `GroupName` across the whole visual root (`RadioButton`'s group manager), so the radios of an items control's items, one per item, are one group, which its render names after its first member and numbers in order; the HTML radio group is the set of inputs of one `name` in a form. Found in the lab's Gridlock, whose sheet tabs sent its page to the engine: the plan, which writes an item template once, gave each item's radio a field of its own and its stand-in's position.*

- **Given** an `ItemsControl` of sheet names whose item template is a `RadioButton` of the class `tab`, which a style templates as a tab, with `GroupName="sheets"`, checked for the name `Plan` through `ObjectConverters.Equal` once, in a panel Tab enters once (`KeyboardNavigation.TabNavigation="Once"`)
- **When** the page is planned and written for `Plan`, `Suppliers`, `Rota` and for `Rota`, `Plan`
- **Then** the plan is reusable, also read back from a plans file, and writes byte for byte what Avalonia renders: the three radios share one name and carry the values `0`, `1` and `2`, and only the first is a tab stop, the others written `tabindex="-1"` (FOCUS-54).

## Lab web limits

### BUTTONS-320: A toggle showing its item follows the items

*Precedent: Avalonia's `ContentPresenter` shows a text content as a `TextBlock`, which the plan writes as the slot of its binding (TEXT-01); the same holds for a toggle's own content. Found in the lab's fourth batch, where a plain `RadioButton Content="{Binding}"` in an item template was not followed by the plan.*

- **Given** an items control of names whose item template holds a `RadioButton`, a `CheckBox` and a `ToggleSwitch`, each with `Content="{Binding}"` and no template of the app's
- **When** the page is compiled for three names and written from its plan for two others
- **Then** the page keeps its plan, also read back from a plans file, and each toggle shows its own item's name (`>Saver<`), none of the compiled page's.

## Lab audit plans

### BUTTONS-331: A split or drop-down button's bound text follows the model

*Precedent: Avalonia's `SplitButton` and `DropDownButton` show their content through the `ContentPresenter` of their primary part, which shows a text content as a `TextBlock`, as a `Button`'s does (TEXT-01). Found in the lab's Wavelength, whose download `SplitButton Content="{Binding DownloadText}"` sent its page to the engine.*

- **Given** a `SplitButton` with a command, a flyout and `Content="{Binding Label}"`, and a `DropDownButton` with a flyout and `Content="{Binding Label}"`
- **When** the page is compiled for "Download" and written from its plan for "Downloaded · 42 MB"
- **Then** the page keeps its plan, also read back from a plans file, writes what Avalonia renders for both, and both buttons show `Downloaded · 42 MB`, none of them `Download`.

## Lab interactions, control batch 2

### BUTTONS-333: A button holding interactive content is written without a button in a button

*Precedent: Avalonia lets a `Button`'s content hold other buttons, each handling its own press (`Button.OnPointerPressed` marks the event handled, so the outer button never sees it) while a press anywhere else presses the outer one; HTML's content model allows no interactive content inside a `<button>` (HTML Standard, "The button element": "there must be no interactive content descendant"), and the parser closes the outer one at the first inner `<button>`. The web's answer is the card whose whole surface is one control under the controls it holds (Inclusive Components' "Cards", Bootstrap's `stretched-link`): a real button stretched under the content. Found in the lab's Bakehouse, whose bake cards with `RepeatButton` steppers spilled out of their cards over the page.*

- **Given** a `Button` with a command and a parameter whose content holds a text and two `RepeatButton`s with commands of their own, beside an ordinary button
- **When** the page is written and laid out in Chromium
- **Then** the card is a `<div>` holding no `<button>` around another: its press is a `<button type="submit" name="_btn">` with the card's value stretched under its content (named by that content through `aria-labelledby`), its steppers are buttons of their own inside the content, the ordinary button is still a `<button>`, and the parsed document keeps the steppers inside the card.
- **When** the visitor clicks the card's text, and then a stepper
- **Then** the first click posts the card's button and the second the stepper's, never the card's, as the same clicks do on the desktop.

## Lab layouts, control batch 3

### BUTTONS-335: A toggle switch is as wide as the wider of its on and off contents

*Precedent: Fluent's `ToggleSwitch` template lays `PART_OffContentPresenter` and `PART_OnContentPresenter` in the same `Auto` grid column and hides the inactive one with `Opacity="0"` (`ToggleSwitch.xaml`, Avalonia 12.2.1), so the column keeps the wider one's width. Found in the lab's Setlist, whose `Auto` header column was narrower on the web, sized for the shown "Encore" only, and let the summary run under the switch.*

- **Given** a horizontal stack holding a checked `ToggleSwitch` whose `OnContent` is `Encore` and whose `OffContent` is `No encore at all`, then a text `After`
- **When** Avalonia renders it at 500 × 200 and the page is written and laid out in Chromium at the same size
- **Then** `After` starts at the same place on both: the hidden off content keeps its room.

### BUTTONS-336: A link's long text stays on one line in a narrow column

*Precedent: a `HyperlinkButton`'s string content is shown by its `ContentPresenter` in a `TextBlock` that does not wrap and clips to its bounds (`ClipToBoundsProperty.OverrideDefaultValue<TextBlock>(true)`, Avalonia 12.2.1). Found in the lab's Jury, whose entry titles wrapped onto two lines on the web at 390 px and are cut on one line on the desktop.*

- **Given** a 120 px wide stack holding a `HyperlinkButton` whose content is `A pendulum that keeps time`, then a text `Below`
- **When** Avalonia renders it at 400 × 200 and the page is written and laid out in Chromium at the same size
- **Then** the link is one line no wider than the stack, and `Below` starts at the same height on both.

## Lab interactions, control batch 4

### BUTTONS-337: A toggle whose click the page's code handles posts its press

*Precedent: Avalonia's `ToggleButton.OnClick` flips the toggle and then raises `Click` (Avalonia 12.2.1 `src/Avalonia.Controls/Primitives/ToggleButton.cs:73-81`, `src/Avalonia.Controls/Button.cs:352-367`), so a handler in the page's code-behind reads the new state, as a menu item's `Click` does (NAVIGATION-125); the code-behind decision posts a discrete event to the server's handler, as Blazor Server's `@onclick` and LiveView's `phx-click` do. Found in the lab's Pitch, whose "Night" toggle, with no binding and no command and a code-behind `Click` setting the theme, was written as a check box kept in the browser (`data-aioros-local`), so the web never turned dark.*

- **Given** a page whose code-behind handles `Click` on a `ToggleButton` (`Night`), a `CheckBox` (`Wrap`) and a `RadioButton` (`Wide`), none bound and none with a command, each handler logging the control's name and `IsChecked`
- **When** the page is rendered, then a post presses `Night`, a second post presses it with its checked field posted as the first answer left it, a post presses `Wide`, and two posts press `Wrap` as the browser does, with its field ticked, then unticked
- **Then** no control is marked `data-aioros-local`; each is written with a submit button that posts its press (the toggle and the radio button over the control, the check box's after it, pressed as it changes); the handler logs `Night True` then `Night False`, flipping from the state the post carried, `Wide True`, and `Wrap True` then `Wrap False`, the check box keeping the state the browser's click gave it.

## Lab layouts, control batch 5

### BUTTONS-338: A button spinner's content takes the room its template leaves it

*Precedent: Fluent's `ButtonSpinner` docks its two 34 px repeat buttons in a `DockPanel` and gives the rest of its box to the `ContentPresenter`, which stretches its content across it (`HorizontalContentAlignment` `Stretch`, Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/ButtonSpinner.xaml:83`, `:95-137`), and a text block clips to the box it is arranged in (`ClipToBoundsProperty.OverrideDefaultValue<TextBlock>(true)`, `src/Avalonia.Controls/TextBlock.cs:179`); the web's content box took its content's own width, so a text wider than the room was shown whole. Found in the lab's Press, whose 120 px crates spinner clips its number to a sliver on the desktop.*

- **Given** a `ButtonSpinner` 120 px wide holding a bold 18 px text block "12800" with `12,4` margins, a second as wide holding a centered text, and a third with no width
- **When** Avalonia renders them at 260 × 170 and the page is written and shown in Chromium at the same size
- **Then** the web's pixels are the desktop's within 2%: the first number clipped to the room its margins leave, its repeat buttons whole, the second centered in its room and the third shown whole.

## Lab layouts, control batch 7

### BUTTONS-339: A button's text stays on one line in a narrow box

*Precedent: Avalonia's `ContentPresenter` shows a button's string content as a `TextBlock` it builds (`ContentPresenter.cs:646-670`) with the presenter's `TextWrapping`, `NoWrap` unless a theme sets it, so a button narrower than its text clips it on one line. Found in the lab's Trestle, whose "Seat here" button with a `Flyout` wrapped onto two lines at 390 px; LAYOUT-211 had kept a horizontal stack's buttons at their width, but every button-like control still wrapped in a narrow column.*

- **Given** a 90 px column holding a button, a button with a `Flyout`, a drop-down button, a split button, a toggle button and a repeat button whose texts are wider than the column, and a text after them
- **When** the page is written and laid out in Chromium beside the desktop render
- **Then** every text starts where the desktop draws it, within 3 px: no button's text wraps.

### BUTTONS-340: A drop-down button's content keeps Fluent's padding

*Precedent: Fluent's `DropDownButton` pads its content presenter by the button's `Padding` and places its 12 px glyph 10 px from the right edge (`DropDownButton.xaml:46-60`). Found in the lab's Hall, whose drop-down's text touched its left edge on the web, which wrote only `padding-right:10px`.*

- **Given** a `DropDownButton` with the content "Afternoon"
- **When** the page is written and laid out in Chromium beside the desktop render
- **Then** its text starts where the desktop draws it, within 1 px across and 2 px down.

## Lab interactions, control batch 8

### BUTTONS-341: A disabled button that opens a flyout or a link does nothing

*Precedent: a disabled control takes no press and no focus (Avalonia 12.2.1 `src/Avalonia.Base/Input/InputElement.cs:515`, `IsEffectivelyEnabled`, which hit testing and focus read), so `Button.OnClick` does nothing (`src/Avalonia.Controls/Button.cs:352-354`) and its flyout never opens (`OpenFlyout`, `:382`); a disabled `HyperlinkButton` is a button too and never navigates. Found in the lab's Claim, whose "Hand over…" button, disabled until a name and a date were filled, opened its flyout on the web: the button that opens a popover carried the disabled look but no `disabled` attribute.*

- **Given** a `Button` with a `Flyout` whose `IsEnabled` is bound to a model's `false`, and a `HyperlinkButton` with `IsEnabled="False"` and an address
- **When** the page is written from its plan and the button is clicked in Chromium
- **Then** the button is written `disabled` and its popover stays closed, and the link is written with `aria-disabled="true"` and no `href`.

## Lab looks, control batch 9

### BUTTONS-342: A split button draws its open look while its flyout is open

*Precedent: Avalonia's `SplitButton` sets `:flyout-open` while its flyout is open (Avalonia 12.2.1 `src/Avalonia.Controls/SplitButton/SplitButton.cs:165-170`), and Fluent gives both of its template's buttons the `flyout-open` tag then, drawn with the pressed background, border and foreground, and the checked pressed ones for a checked toggle split button (`src/Avalonia.Themes.Fluent/Controls/SplitButton.xaml:81-85`, `:113-117`, `:194-204`); a button with a flyout already draws `:flyout-open` while its popover, written right after it, is open (`has(+:popover-open)`). Found in the lab's Tumbler, whose open "Fire" menu left the split button at rest on the web.*

- **Given** a `SplitButton` with a `MenuFlyout`, a `ToggleSplitButton` with `IsChecked="True"` and a `MenuFlyout`, and a `DropDownButton` whose page style gives `DropDownButton:flyout-open` a red background
- **When** each is written and laid out in Chromium and its chevron is clicked
- **Then** with the flyout open, both parts of the split button have the theme's `SplitButtonBackgroundPressed`, `SplitButtonBorderBrushPressed` and `SplitButtonForegroundPressed`, both parts of the checked toggle split button the `CheckedPressed` ones, and the drop-down button is red; with it closed, the parts are back at rest and the drop-down button is not red.

### BUTTONS-343: Content aligned in a button is never wider than the button

*Precedent: a content presenter that does not stretch its content arranges it at the smaller of its own size and the content's desired size (Avalonia 12.2.1 `src/Avalonia.Controls/Presenters/ContentPresenter.cs:714-724`), and a text block measured in that room trims (`TextTrimming`), so a 82 px button with `HorizontalContentAlignment="Left"` shows "Kids' club…"; a start-justified grid item and a flex item are as wide as their content's minimum, a line of text that does not wrap (CSS Grid 1, `fit-content` sizing of an item that is not stretched; CSS Flexbox 1, automatic minimum size), unless the track and the item are bounded. Found in the lab's Splice, whose left-aligned venue buttons never trimmed on the web.*

- **Given** buttons 82 px wide with `HorizontalContentAlignment` `Left`, `Center` and `Right`, a `ToggleButton` 82 px wide with `HorizontalContentAlignment="Left"`, each holding a `StackPanel` with a trimmed `TextBlock` "Kids' club: Origami", and a left-aligned button holding a `Border` 120 px wide
- **When** the page is written and laid out in Chromium beside Avalonia's render
- **Then** each text is cut with an ellipsis within its button, its box no wider than the button's content box, starting where the desktop draws it within 2 px for the left-aligned ones and within 6 px for the centred and right-aligned ones, where Avalonia aligns the trimmed text's own width, shorter than the box by the part of a character that did not fit, which CSS does not measure; the 120 px border keeps its width, as Avalonia keeps a content's own width.

## Lab looks, control batch 10

### BUTTONS-344: A one-line text wider than its control starts at its content box and is clipped there

*Precedent: a `ContentPresenter` arranges its content at its desired size when it is wider than the slot only up to the slot (Avalonia 12.2.1 `src/Avalonia.Controls/Presenters/ContentPresenter.cs:717-753`, `ArrangeOverrideImpl` takes the smaller of the desired size and the slot, then aligns it in what is left, which is never negative), so a centered text wider than the content area starts at its left, and the presenter's text, a `TextBlock`, clips at its bounds (`src/Avalonia.Controls/TextBlock.cs:179`); CSS centers an overflowing box both ways, into the paddings, unless the alignment is `safe` (MDN "align-items", overflow alignment). Found in the lab's Thatch and Grit, whose fixed-width buttons drew their long labels into their paddings on the web.*

- **Given** buttons, a toggle button and a repeat button 110 px wide, centered, right-aligned or left, with a 12 px label of 17 characters, a content control, a list item and a label with the same text, and a button holding the text in its own `TextBlock`
- **When** the page is written and laid out in Chromium beside Avalonia's render
- **Then** every text starts where the desktop draws it, within 1 px, and no button draws ink in its right padding, as on the desktop.

## Effective values

### BUTTONS-350: A button disabled by its own value stays disabled whatever its command answers

*Precedent: a button is enabled only while its `IsEnabled` is true and its command can execute (Avalonia 12.2.1 `src/Avalonia.Controls/Button.cs:205`, `IsEnabledCore` is the base value and the command's `CanExecute`), whatever gives `IsEnabled` its value; the plan wrote a button whose command it follows enabled and disabled by the command unless a style disabled it (ENGINE-994), so a button with `IsEnabled="False"` showed enabled while its command could run.*

- **Given** a button with `IsEnabled="False"` whose command can execute, beside one with the same command and no `IsEnabled`
- **When** the page is planned and written for the model
- **Then** the plan is kept, the first button is written disabled and the second enabled.

### BUTTONS-351: A button a style makes unfocusable is out of the tab order

*Precedent: Avalonia's keyboard navigation skips an element whose `Focusable` is false (`src/Avalonia.Base/Input/Navigation/TabNavigation.cs:653` takes an element as a tab stop only while its `Focusable` is true), whatever gives it the value; the web took a button out of the tab order only for its own `Focusable="False"`, so a style's left it a tab stop.*

- **Given** a button a style sets `Focusable="False"` on, beside one that keeps its default
- **When** the page is written
- **Then** the first button is written `tabindex="-1"` and the second with no `tabindex`.

## Conformance matrix

### BUTTONS-352: A check box or radio button taller than its mark's row keeps its mark at the top

*Precedent: Fluent's `CheckBox` and `RadioButton` templates hold the mark in a 32 px tall grid aligned to the top, and center only the content presenter (Avalonia 12 `Themes.Fluent/Controls/CheckBox.xaml`, `RadioButton.xaml`); the web centered the mark with the content.*

- **Given** a check box with a long label 150 px wide in a vertical stack, and a radio button with a `MinHeight` of 70 in an auto grid cell
- **When** the page is written and laid out in Chromium beside Avalonia's render
- **Then** the mark sits 6 px from the control's top as on the desktop, so the color inside the control's left edge at its middle is the desktop's, and the boxes and texts are where Avalonia places them, within 2 px.

### BUTTONS-353: A narrow drop-down, split or link button clips its one-line text at its content box

*Precedent: Fluent's `DropDownButton` template holds its content in a star column before the chevron's auto column, `SplitButton` its primary button in a star column before the secondary, and a `TextBlock` clips to its own bounds (`ClipToBoundsProperty.OverrideDefaultValue<TextBlock>(true)`), as BUTTONS-344 does for a button; a bare text in a flex box is an item no narrower than its text.*

- **Given** a hyperlink button, a drop-down button, a split button and a toggle split button 150 px wide, each with a text wider than that
- **When** the page is written and laid out in Chromium beside Avalonia's render
- **Then** each text stays on one line and is cut where Avalonia cuts it (the content box, before the chevron or the secondary part), so the chevron stays in view, within 2 px.

### BUTTONS-354: A toggle switch's header stays on one line

*Precedent: Fluent's `ToggleSwitch` header is a `ContentPresenter` that does not wrap, so a text header wider than the switch is one line clipped at its width; the web wrapped it, making the switch taller.*

- **Given** a toggle switch 150 px wide in a vertical stack, and one with a `MaxWidth` of 90 in an auto grid column, each with a long header
- **When** the page is written and laid out in Chromium beside Avalonia's render
- **Then** the header is one line as wide as the switch, the switch is 55 px tall, and the on text sits where Avalonia places it, within 2 px.

### BUTTONS-355: A toggle switch's on and off texts are centered on its track

*Precedent: Fluent's `ToggleSwitch` template centers the knob's track and the on and off content presenters in the same 32 px row; the web centered the texts on the track's margin box, which is taller below.*

- **Given** a toggle switch with a short header in a vertical stack
- **When** the page is written and laid out in Chromium beside Avalonia's render
- **Then** the on text's top is 31 px below the switch's top, as on the desktop, within 2 px.

### BUTTONS-356: A toggle switch without a header keeps its track centered on its on and off texts

*Precedent: Fluent's `ToggleSwitch` template holds the track and the on and off content presenters in one grid aligned to the top, its rows 6 px, the track's and 6 px, with the presenters spanning all three (Avalonia 12 `Themes.Fluent/Controls/ToggleSwitch.xaml`), so the whole row is held at the top and the texts stay centered on the track; BUTTONS-352 holds only a mark whose top-aligned part leaves the content outside, as `CheckBox.xaml` and `RadioButton.xaml` do. The lab's Muster and Hail showed the track 3 px below its text.*

- **Given** a checked toggle switch with on and off texts and no header, in an auto grid cell and in a vertical stack
- **When** the page is written and laid out in Chromium beside Avalonia's render
- **Then** each track's filled rows are the rows Avalonia fills, within 1 px, so the track stays centered on its on text, and the texts are where Avalonia places them, within 2 px.


### BUTTONS-357: A check box and a radio button place their content by its content alignment

*Precedent: Fluent's `CheckBox` and `RadioButton` templates hold the mark in a 32 px row at the top and give the content presenter the control's `VerticalContentAlignment` as its own `VerticalAlignment`, over the control's whole height less its padding (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/CheckBox.xaml:39-67`, `RadioButton.xaml:35-72`); `Layoutable.ArrangeCore` puts a presenter aligned `Top`, `Center` or `Bottom` there at its desired height, and one that stretches shows its text at its top (`src/Avalonia.Base/Layout/Layoutable.cs:708-737`). The web centered the content whatever its alignment.*

- **Given** check boxes, a three-state check box and radio buttons 60 px tall, with their content aligned `Top`, `Bottom`, `Stretch` and `Center`, and a check box aligned `Top` whose control theme pads its content `14,6`
- **When** the page is written and laid out in Chromium beside Avalonia's render
- **Then** every label is where Avalonia places it, within 2 px: at the control's top for `Top` and `Stretch`, at its bottom for `Bottom`, in its middle for `Center`, and below its padding for the padded one, whose mark stays in the top row, as the template keeps the mark outside the presenter's margin.

### BUTTONS-358: A toggle switch places its on and off texts by its content alignment

*Precedent: Fluent's `ToggleSwitch` template spans the on and off presenters over the switch's three rows, 6 px, the track's 20 px and 6 px, each aligned by the switch's `VerticalContentAlignment` (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/ToggleSwitch.xaml:50-91`), so a text aligned `Top` starts 6 px above the track, under a header too, where the header's margin and the first row make the gap. The web centered the texts on the track.*

- **Given** checked toggle switches with on texts aligned `Top`, `Bottom` and `Stretch`, with a header and without one
- **When** the page is written and laid out in Chromium beside Avalonia's render
- **Then** every on text and header is where Avalonia places it, within 2 px.

### BUTTONS-359: A link button places its content by its content alignment

*Precedent: Fluent's `HyperlinkButton` template is a `ContentPresenter` given the button's `VerticalContentAlignment`, which the theme leaves at `ContentControl`'s default, `Stretch` (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/HyperlinkButton.xaml:15-47`), and a stretched text shows at its top; `ContentPresenter.ArrangeOverride` places a content aligned `Center` or `Bottom` there. The web centered a link's text in a taller box.*

- **Given** link buttons 40 px tall at their default content alignment and aligned `Center` and `Bottom`, and one with a `MinHeight` of 70
- **When** the page is written and laid out in Chromium beside Avalonia's render
- **Then** every link's text is where Avalonia places it, within 2 px: at the top less the padding by default.

### BUTTONS-360: Drop-down, split and toggle split buttons and a button spinner place their content by its content alignment

*Precedent: Fluent's `DropDownButton` gives its content presenter the button's `VerticalContentAlignment` beside a chevron centered on its own (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/DropDownButton.xaml:46-64`), `SplitButton` gives it to its primary button, whose presenter places the content, beside a centered secondary one (`SplitButton.xaml:45-56`, `:143-163`), and `ButtonSpinner` to its content presenter beside its spin buttons (`ButtonSpinner.xaml:132-138`, `Center` by its theme, `:84`). The web centered the buttons' content whatever its alignment, and drew the spinner's content at its top.*

- **Given** a drop-down button, a split button and a toggle split button 40 px tall, aligned `Top`, `Bottom` and `Stretch`, and button spinners 60 px tall at their theme's alignment and aligned `Bottom`
- **When** the page is written and laid out in Chromium beside Avalonia's render
- **Then** every text is where Avalonia places it, within 2 px.

### BUTTONS-361: A button spinner places its content across by its content alignment and keeps a text on one line

*Precedent: `ButtonSpinner`'s content presenter takes the spinner's `HorizontalContentAlignment` too (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/ButtonSpinner.xaml:132-138`), and shows a text content in a `TextBlock` that does not wrap, cut at the presenter's box by the clip every templated control draws inside. The web drew the content at the start and let a long text wrap below its line.*

- **Given** button spinners 200 px wide whose text is aligned `Center` and `Right`, and one 150 px wide and 60 px tall whose text is longer than its width
- **When** the page is written and laid out in Chromium beside Avalonia's render
- **Then** every text starts where Avalonia places it, within 2 px, the long one on one line in the middle of the spinner.

### BUTTONS-366: A split button's part with no padding draws none

*Precedent: Fluent's `SplitButton` gives its primary button the split button's `Padding` and its secondary button none (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/SplitButton.xaml:160`, `:180`), each part's content presenter drawing exactly that. The web's parts are `<button>`s, whose user agent padding (1 px by 6 px in Chromium) stayed where the part's padding was zero, so a split button with `Padding="0"` was 12 px wider than on the desktop. A part with no padding now writes `padding:0`.*

- **Given** the matrix's split button with a `Padding` of `0` in an automatic column (style), a horizontal stack (bound) and a left-aligned stack (style), at 1600 px
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** the split button's box and its text are where the desktop draws them, within 2 px.

### BUTTONS-367: A drop-down button's content presenter carries its padding and alignment

*Precedent: Fluent's `DropDownButton` template puts the button's `Padding` on its `PART_ContentPresenter`, which places the content by the button's content alignment, and its chevron in a `PathIcon` with a right margin of 10 px beside it (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/DropDownButton.xaml:44-62`). The web wrote the padding on the button with the chevron's 10 px in place of its right side, so a bound padding, written inline over the class, replaced the chevron's margin, and its text took the button's centered alignment from the user agent style. The text's box now carries the padding, set or bound, and the content alignment; the button keeps only the chevron's margin.*

- **Given** the matrix's drop-down button 150 px wide with a bound `Padding` of `14,6` aligned right in a grid and 150 px wide in an automatic column at 390 px, 150 px wide with a `Padding` of `0` in an automatic column and with a bound `Padding` of `0` in a horizontal stack at 1600 px, and with a bound `Padding` of `14,6` in a dock panel at 1600 px, stretched and not
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** the button's box and its text are where the desktop draws them, within 2 px.
