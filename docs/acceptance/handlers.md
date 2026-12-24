# Handlers on the web

A page's own handlers of discrete input events (its code-behind, a control of the app's) run on the server: the browser sends the event and Avalonia's arguments for it, the engine raises it on the page instance it renders, so the same handler runs as on the desktop, and the page is answered and morphed as a command's post is (`src/Adapters/Aioros.Avalonia/Events`, the `events` script module). What a handler changes on its controls travels sealed with the page, so the next post's fresh page shows it too.

13 criteria. Each has an identifier and exactly one test.

## Marks

### HANDLERS-01: A control whose app code handles a discrete event is marked with its events and its token

- **Given** a page whose code-behind subscribes, in XAML attributes and in C#, to `PointerEntered`, `PointerExited`, `Tapped`, `DoubleTapped`, `ContextRequested` and `KeyUp` on one border, to `EffectiveViewportChanged` on another, and `PointerPressed` on a list row's grip whose row allows drops and whose page handles `DragDrop.Drop`; a border with a `ContextMenu` and nothing else; a `TextBox`, on which Avalonia's input method client handles `Tapped`; and a plain border
- **When** the page is written
- **Then** the first border carries `data-aioros-events="extdck"`, the second `data-aioros-events="v"`, the grip `"g"` and the row `"o"`, each with a `data-aioros-event` token of its own; the border with the context menu, the text box and the plain border carry no `data-aioros-events`: Avalonia's and Aioros's own handlers (read from the control's event route) are not the app's.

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
- **Then** the press handler runs with a left-button press, `DragEnter`, `DragOver` and `Drop` run on the first row with the item's text, the position `10,12` relative to the row and `Move` allowed, the model's command moves the third item to index 0, the answer lists the items in their new order, and the press handler's `DoDragDropAsync` completes with `Move`.

### HANDLERS-07: A press whose handler starts no drag drops nothing

- **Given** that page, whose grip handler starts no drag for an item it does not move
- **When** the browser posts a drop from that item's grip on another row
- **Then** the press handler runs, no drag event runs on the row, the items keep their order and the post is answered.

### HANDLERS-08: An event a control does not handle is refused

- **Given** that page
- **When** the browser posts `_evt` naming the plain border's token, the section's token with `t`, or a malformed position
- **Then** each post is refused with a conflict and no handler runs.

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

## Script

### HANDLERS-11: Sections a page's code reveals become visible as they scroll into view

- **Given** a served page with three tall sections below the fold whose code-behind adds `shown` (which styles them visible) when their viewport overlaps them and then stops listening, as Neon's reveal does
- **When** the browser scrolls to each section in turn
- **Then** each section gets the `shown` class once it is in view, the page posts at most one viewport post per crossing while a post is answered, and once all three are shown no element is marked `v` and scrolling posts nothing.

### HANDLERS-12: A drag reorder of a list posts once and reorders on the server

- **Given** a served page whose rows' grips start a drag in code-behind and whose page reorders on drop, as Aurora's queue does
- **When** the browser drags the third row's grip onto the first row
- **Then** exactly one post is sent, carrying `_evt` with the grip's token and the first row's token, and the answered page lists the third item first.

*Precedent: Blazor Server sends the browser's events to the server, runs the component's handler there and diffs the answer into the page; Phoenix LiveView does the same for its `phx-click`, `phx-keyup`, `phx-viewport-top`/`phx-viewport-bottom` bindings and its hooks, and keeps high-frequency events in the browser (`phx-throttle`); htmx's `revealed` and `intersect` triggers send an element entering the viewport with an `IntersectionObserver`.*
