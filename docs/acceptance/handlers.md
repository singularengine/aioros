# Handlers on the web

A page's own handlers of discrete input events (its code-behind, a control of the app's) run on the server: the browser sends the event and Avalonia's arguments for it, the engine raises it on the page instance it renders, so the same handler runs as on the desktop, and the page is answered and morphed as a command's post is (`src/Adapters/Aioros.Avalonia/Events`, the `events` script module). What a handler changes on its controls travels sealed with the page, so the next post's fresh page shows it too.

22 criteria. Each has an identifier and exactly one test.

## Marks

### HANDLERS-01: A control whose app code handles a discrete event is marked with its events and its token

- **Given** a page whose code-behind subscribes, in XAML attributes and in C#, to `PointerEntered`, `PointerExited`, `Tapped`, `DoubleTapped`, `ContextRequested` and `KeyUp` on one border, to `EffectiveViewportChanged` on another, and `PointerPressed` on a list row's grip whose row allows drops and whose page handles `DragDrop.DragEnter`, `DragOver`, `DragLeave` and `Drop`; a border with a `ContextMenu` and nothing else; a `TextBox`, on which Avalonia's input method client handles `Tapped`; and a plain border; with the handler sites the build names for it (GENERATOR-444)
- **When** the page is written
- **Then** the first border carries `data-aioros-events="extdck"`, the second `data-aioros-events="v"`, the grip `"g"` and the row `"oh"` (it takes drops, and the page handles a drag moving over it), each with a `data-aioros-event` token of its own; the border with the context menu, the text box and the plain border carry no `data-aioros-events`: only the controls the build names as the app's are marked, never one because Avalonia or Aioros handles an event on it.

## Raised events

### HANDLERS-02: A posted viewport change runs the control's viewport handler

- **Given** that page, whose code-behind adds the `shown` class to its section when its effective viewport overlaps it and then stops listening, as Neon's reveal does
- **When** the browser posts `_evt` with the section's token, `v` and a viewport of `0,-300,1280,800` in the section's coordinates
- **Then** the handler receives `EffectiveViewport` `0,-300,1280,800`, the answer writes the section with the `shown` class and without its `v` mark, and the answer carries the sealed `_se` field.

### HANDLERS-03: The pointer entering and leaving runs the handlers with Avalonia's pointer arguments

- **Given** that page
- **When** the browser posts `e` at `12.5,30,6,t` (shift and control, a touch) and then `x` at `0,0,0,m`
- **Then** `PointerEntered` and then `PointerExited` run on the border, each with the posted position relative to the border, `KeyModifiers` `Control, Shift` then `None`, and the pointer's type `Touch` then `Mouse`.

### HANDLERS-04: A tap, a double tap and a context request run their handlers with their positions

- **Given** that page
- **When** the browser posts `t` at `5,6,0,m`, `d` at `7,8,1,p` and `c` at `9,10,0,m`
- **Then** `Tapped` runs at `5,6` with a mouse, `DoubleTapped` at `7,8` with `Alt` and a pen, and `ContextRequested` with `TryGetPosition` giving `9,10` relative to the border.

### HANDLERS-05: A key's release runs the KeyUp handler with Avalonia's keys

- **Given** that page
- **When** the browser posts `k` with `4|KeyQ|Q` and then `0|ArrowLeft|ArrowLeft`
- **Then** `KeyUp` runs with `Key.Q`, `PhysicalKey.Q`, the symbol `Q` and `Shift`, then with `Key.Left`, `PhysicalKey.ArrowLeft`, no symbol and no modifier.

### HANDLERS-06: A drop runs the source's drag and the target's drop handlers once

- **Given** that page, whose grip's `PointerPressed` handler starts `DragDrop.DoDragDropAsync` with the row item's id as text and `Move`, and whose page's `Drop` handler finds the row under the drop and moves the dragged item to it through the model's command
- **When** the browser posts one `_evt` with the third row's grip token, `g`, the press at `4,4,0,m`, the first row's token and `10,12`
- **Then** the press handler runs with a left-button press, `DragEnter`, `DragOver` and `Drop` run from the element under the pointer in the first row (its grip, the events' `Source`) up to the page with the item's text, the position `10,12` relative to the row and `Move` allowed, the model's command moves the third item to index 0, the answer lists the items in their new order, and the press handler's `DoDragDropAsync` completes with `Move`.

### HANDLERS-07: A press whose handler starts no drag drops nothing

- **Given** that page, whose grip handler starts no drag for an item it does not move
- **When** the browser posts a drop from that item's grip on another row
- **Then** the press handler runs, no drag event runs on the row, the items keep their order and the post is answered.

### HANDLERS-08: An event a control does not handle is refused

- **Given** that page
- **When** the browser posts `_evt` naming the plain border's token, the section's token with `t`, or a malformed position
- **Then** each post is refused with a conflict and no handler runs.

### HANDLERS-14: A tap is raised on the element under the pointer and bubbles to its ancestors

- **Given** a page whose code-behind handles `Tapped` on an outer border (300 by 120) and on an inner border (100 by 40, holding a text block named `Label`) at the outer border's top left, logging the event's position and `Source`
- **When** the browser posts `t` on the inner border at `10,10` with its size `100,40`, on the outer border at `150,20` with its size `300,120`, and on the outer border at `50,20` with a size of `600,240` (the browser laid it out twice as large)
- **Then** the first runs the inner handler and then the outer one, both with `Source` the text block, at `10,10`; the second runs only the outer handler with `Source` the outer border at `150,20`; the third is scaled to the server's layout, `25,10`, and runs the inner and the outer handlers with `Source` the text block, as Avalonia's gestures raise a tap on the element under the pointer and route it up.

### HANDLERS-15: A key's release is raised on the focused element and bubbles

- **Given** that page, whose outer border's `KeyUp` handler logs the key and the event's `Source`, and which holds a `TextBox` named `Field`
- **When** the browser posts `k` on the outer border with `0|KeyA|a` and the center of the focused text box in the outer border with the border's size
- **Then** the handler runs once with `Key.A` and `Source` the text box, as Avalonia raises a key on the focused element.

### HANDLERS-16: A TextBox the app's code handles a tap on is marked, a plain one is not

- **Given** that page, with a `TextBox` whose `Tapped` the code-behind handles and a plain `TextBox`, both of which Avalonia's input method client handles `Tapped` on
- **When** the page is written and a tap posted on the first
- **Then** the first carries `data-aioros-events="t"`, the plain one and the text box inside the outer border carry no `data-aioros-events`, and the posted tap runs the code-behind's handler.

### HANDLERS-17: A drag moving between targets raises the drag leaving one and entering the other

- **Given** the drag page, whose page handles `DragEnter`, `DragOver` (logging the event's `Source`) and `DragLeave`
- **When** the browser posts `h` with the third row's grip token and press, the first row's token and the place it left it at, and the second row's token and the place `30,10` it entered it at; then `h` leaving the second row onto no target
- **Then** the first runs the press handler, `DragLeave` on the first row, `DragEnter` and `DragOver` on the second at `30,10` with `Source` the row's text block, and the drag is cancelled, so the press handler's `DoDragDropAsync` completes with `None`, as the desktop's Escape does; the second runs `DragLeave` on the second row only; the items keep their order and neither answer carries `_se`, since a hover changes nothing that is kept.

### HANDLERS-18: The page's first answer runs no viewport handler

- **Given** the reveal page, whose code-behind subscribes the sections' `EffectiveViewportChanged` when it is loaded, and the handlers page, which logs every viewport it receives
- **When** each page is written
- **Then** no viewport handler runs on the server (the handlers page logs no viewport, no section has the `shown` class), and each section is still marked `v`: the server's window is never shown, so its layout raises a viewport no desktop window raises; the browser's first observation of a section raises the viewport it shows (HANDLERS-02).

## What handlers change

### HANDLERS-09: What a handler changed is kept on the next post

- **Given** the answer to the viewport post, which carries the sealed `_se` field
- **When** the browser posts the page's button, carrying `_se`
- **Then** the new page instance writes the section with the `shown` class and without its `v` mark, though its code-behind subscribed again, and the answer carries `_se` again.

### HANDLERS-10: A page with handlers keeps its plan until a handler changes it

- **Given** an app's planned page whose code-behind handles `Tapped`, served
- **When** the page is fetched, its button pressed, then a tap posted, then its button pressed again carrying the answer's `_se`
- **Then** the fetch and the first press are answered by the plan, and the tap and the second press by the engine, recorded as plan misses with the reason `code-behind`.

### HANDLERS-13: What handlers changed travels sealed

- **Given** a served page whose code-behind adds a class on a tap, with the server's state seal (SSR-275)
- **When** a tap is posted, and then a post carries `_se` as the answer wrote it, or forged in plain text
- **Then** the answer's `_se` is sealed (it does not show the change in plain text) and the post carrying it is answered `200`; the forged one binds and runs nothing and is answered `409`, as a forged travelling state is.

### HANDLERS-20: The focus and the scroll to the end a page's code gives as it loads are written

- **Given** a page whose code-behind focuses its text box `Composer` when it loads and scrolls its `ScrollViewer` `Scroller` to its end when it loads and when a message is added, with the handler sites the build names for it (GENERATOR-448), and a second text box it does not focus; and a page that focuses a named border as it loads
- **When** each page is written
- **Then** `Composer`'s input carries `autofocus` and the other input does not, `Scroller`'s element follows its end as `a:Web.FollowsEnd` writes it (`data-aioros-follow` and its `column-reverse` class), with no `data-aioros-events` on either; the second page's border, a box the browser does not focus by itself, carries `tabindex="-1" autofocus`.

### HANDLERS-23: A viewer the page's code keeps at another's offset follows it in the browser

*Precedent: GENERATOR-687; the desktop runs the leader's `ScrollChanged` as its bound `Offset` scrolls it on load and on every scroll after, so both stand at the same offset.*

- **Given** a served page with a 120 px gutter viewer and a 120 px strand viewer of 40 lines each, the strand's `Offset` bound two way to the model at `0,200`, the gutter kept at the strand's vertical offset by its `ScrollChanged` handler, with the sites the build names for them (GENERATOR-687)
- **When** the page loads in Chromium, and then the visitor scrolls the strand to 400 px
- **Then** the strand and the gutter stand at 200 px on load and both at 400 px after the scroll, the gutter's horizontal offset untouched.

### HANDLERS-22: What a handler changed stays with the control it changed when the page's tree moves

*Precedent: React keeps a component's state with the component the element at a place renders and moves it with its key, never with an index alone ("Preserving and Resetting State"; an index as a key gives an inserted row the state of the row it pushed down). Found in the lab's Forge, whose drop handler added a field to the sheet and whose next Undo took one away: the travelling changes were named by place only, so the sheet's controls took each other's local values (a card the `Remove` button's name, a panel another's spacing).*

- **Given** a page whose tile's tap handler lights the tile (adds the class `lit`) and adds a note to the list above it, and whose button's command takes a note away
- **When** a tap is posted, then the button is pressed carrying the answer's `_se`, then pressed again carrying that answer's `_se`
- **Then** each answer writes the tile lit and the button and the caption below it unchanged, and each `_se` names one change: the tile's class. The notes the list box holds do not move the tile's name, and a control in an item of a list without keys travels no change.

### HANDLERS-24: What a button's click handler changed is kept on the next post

*Precedent: Avalonia keeps a local value a handler sets until something sets it again (`AvaloniaObject.SetValue` at `BindingPriority.LocalValue`, Avalonia 12.2.1 `src/Avalonia.Base/AvaloniaObject.cs:313`), so a button whose `Click` renames it keeps its new name through every later input; the text a content presenter shows for content that is no control is built anew from the content whenever the presenter is attached again or the content changes (`src/Avalonia.Controls/Presenters/ContentPresenter.cs:475-481`, `:591-595`, `:774-787`), so it is the content that is the button's name. A tab control hosts its selected content presenter, so the selected tab's content is a logical child of both the tab and the tab control (`src/Avalonia.Controls/TabControl.cs:184`, `ContentPresenter.cs:587-588`) and is named once. A press posts the button rather than an event (`_btn`), and only a raised event's changes travelled; a button with no command is pressed only for its handlers. Found in the lab's Dojo, whose "Lights off" button read "Lights on" after its press and "Lights off" again once a row of its grid was picked, and in Tailor, whose "Lights" press, above a tab control, failed while the change was in review.*

- **Given** a page whose "Lights" button, with no command, has a `Click` handler that renames it "Lights on", and whose "Dock" button's `Click` handler logs and moves "Lights" into another panel, above a tab control whose tabs hold text; the build names no handler site for a button's click (GENERATOR-454)
- **When** "Lights" is pressed, then "Dock" is pressed carrying the answer's `_se`
- **Then** the first answer carries `_se` holding the button's new content, and the second runs the dock handler and still writes "Lights on".

### HANDLERS-25: A value a multi-binding shows is not kept as a handler's change

*Precedent: a binding at `LocalValue` priority stays the property's source when a value is set over it, so the next value the binding produces replaces the one set (Avalonia 12.2.1 `src/Avalonia.Base/PropertyStore/ValueStore.cs:162-189`, `:202-232`), and a multi-binding's expression is a `MultiBindingExpression` (`src/Avalonia.Base/Data/Core/MultiBindingExpression.cs:11`), not the `BindingExpression` the plan follows; what a handler changed is what no binding gives. Found in the lab's Hall, whose calendar day press recorded the title its `MultiBinding` showed ("Tuesday 9 March · Evening") as a change of the press, so a later post that ran the page's code-behind (the lights switch) put it back over the session picked in between.*

- **Given** a page whose title is a `MultiBinding` of the model's day and session, a "Tuesday" button with no command whose `Click` handler sets the day, and an "Afternoon" button whose command sets the session; the engine answers every post
- **When** "Tuesday" is pressed, then "Afternoon", then "Tuesday" again, each post carrying the answer's `_se`
- **Then** the answers show "Tuesday · Evening", "Tuesday · Afternoon" and "Tuesday · Afternoon", and the last carries no `_se` entry: the title's text is never recorded.

## Script

### HANDLERS-11: Sections a page's code reveals become visible as they scroll into view

- **Given** a served page with three tall sections below the fold whose code-behind adds `shown` (which styles them visible) when their viewport overlaps them and then stops listening, as Neon's reveal does
- **When** the browser scrolls to each section in turn
- **Then** each section gets the `shown` class once it is in view, the page posts at most one viewport post per crossing while a post is answered, and once all three are shown no element is marked `v` and scrolling posts nothing.

### HANDLERS-12: A drag reorder of a list posts once and reorders on the server

- **Given** a served page whose rows' grips start a drag in code-behind and whose page reorders on drop, as Aurora's queue does
- **When** the browser drags the third row's grip onto the first row
- **Then** exactly one post is sent, carrying `_evt` with the grip's token and the first row's token, and the answered page lists the third item first.

### HANDLERS-19: A drag posts once each time the target under the pointer changes

- **Given** the served drag page, whose page handles the drag entering, moving over and leaving its rows
- **When** the browser drags the third row's grip over the second row and onto the first, moving the pointer in many small steps
- **Then** the page posts `h` only when the row under the pointer changes (never two in a row for the same row, never more than the rows crossed) and one `g` for the drop, which waits for an answer in flight, and the answered page lists the third item first.

### HANDLERS-21: A page reached by the navigation script focuses its autofocus element

- **Given** a served page whose text box carries `autofocus`, which the browser focuses as it loads (so it focuses no later `autofocus` by itself), with a link to a second page whose text box carries `autofocus`, and a button on that second page whose post answers it in place
- **When** the visitor follows the link, then focuses the page's other button and presses it
- **Then** the text box has the focus once the second page is shown, as a page loaded by the browser gets it, and after the post's answer the focus stays on the pressed button: only a page shown anew takes its autofocus.

*Precedent: Blazor Server sends the browser's events to the server, runs the component's handler there and diffs the answer into the page; Phoenix LiveView does the same for its `phx-click`, `phx-keyup`, `phx-viewport-top`/`phx-viewport-bottom` bindings and its hooks, and keeps high-frequency events in the browser (`phx-throttle`); htmx's `revealed` and `intersect` triggers send an element entering the viewport with an `IntersectionObserver`.*
