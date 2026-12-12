# Native renderer

The headless desktop composition run as a renderer for design tools (`src/Targets/Aioros.Targets.Desktop/Design`): it opens one window and one navigator per view a tool asks for, writes their frames to shared memory, takes their input, and shows edited sources and sample data. The frame ring and the tool's client live in `src/Aioros.Runtime/Design`, so a tool reads frames without Avalonia.

Precedents: Avalonia's headless platform (`HeadlessWindowExtensions`, `UseHeadless` with Skia); the Linux kernel's seqcount (`include/linux/seqlock.h`): a sequence number made odd before a write and even after it, so a reader that sees it odd or changed knows its copy is torn; Chromium's double-buffered shared-memory frames; the Chrome DevTools Protocol's screencast, which sends frames only while the page changes.

22 criteria. Each has an identifier and exactly one test.

## The frame ring

### RENDERER-01: A written frame is read back whole

- **Given** a frame ring file created with room for 64 × 32 BGRA pixels
- **When** a 64 × 32 frame is written, then read by a reader that opened the same file
- **Then** the reader gets sequence 1, width 64, height 32, stride 256 and the same pixels; a second, different frame is read as sequence 2 with its own pixels.

### RENDERER-02: A reader before any frame gets none

- **Given** a frame ring file just created
- **When** a reader reads it
- **Then** it answers `NoFrame` and copies nothing.

### RENDERER-03: A frame larger than the ring is refused

- **Given** a frame ring with room for 64 × 32 pixels holding frame 1
- **When** a 128 × 64 frame is written
- **Then** the write answers `TooLarge`, and the reader still reads frame 1 with its pixels.

### RENDERER-04: A frame identical to the last is not written

- **Given** a frame ring holding frame 1
- **When** the same pixels are written again
- **Then** the write answers `Unchanged` and the sequence stays 1.

### RENDERER-05: A torn read is detected

- **Given** a frame ring holding frame 1
- **When** a reader's copy of frame 1 overlaps a writer that started rewriting that buffer (its sequence odd), or finished doing so (its sequence changed)
- **Then** the read answers `Torn`, never a frame mixing the two.

### RENDERER-06: Writing and reading allocate nothing

- **Given** a frame ring and a reader, both warmed up
- **When** 100 different frames are written and each one read
- **Then** the writes and reads allocate 0 bytes.

## Views

### RENDERER-07: Each view has its own window and navigator

- **Given** a renderer over an app with pages `/a` and `/b`
- **When** a tool opens view `one` on `/a` at 320 × 200 and view `two` on `/b` at 400 × 300
- **Then** each has its own window of its size showing its page, a navigation in `one` leaves `two` on `/b`, and each view's first frame is in its own ring, of its own size.

### RENDERER-08: A view writes frames only while it is awake

- **Given** an open view whose page settled, with its last frame written
- **When** the view is woken with nothing changed, then a control on its page changes and it is woken again
- **Then** the first wake writes no frame, the sequence stays and it draws no more than the five frames that tell the page settled; the second writes the changed frame and stops after the five unchanged frames that follow it.

### RENDERER-09: The theme is the view's window's own

- **Given** an app whose application theme is Light, and two views of the same page
- **When** one view is switched to dark
- **Then** that view's window renders dark, the other stays light, and the application's requested theme is unchanged.

### RENDERER-10: Input reaches the view's page

- **Given** a view showing a page with a button that counts its clicks and a text box
- **When** the tool clicks the button at its position and types "hi" into the focused text box
- **Then** the count is 1 and the text box holds "hi", in that view only, and the view writes the changed frame.

### RENDERER-11: A pushed source is shown in every view, without an overlay

- **Given** two views showing pages built on the same source
- **When** the tool shows a new text for that source, then a text that does not parse
- **Then** the first answers no error and both views show the new text; the second answers its error with line and column, no fault overlay is added, and both views keep the last text that parsed; reverting reloads the file's text.

### RENDERER-33: A pushed text that fails in the view leaves it on the last text that loaded

- **Given** a view showing a pushed text
- **When** the tool shows a text that parses but holds a control that throws while it is measured
- **Then** the answer is that control's error, no fault overlay is added, and the view shows the last text that loaded again, as a text that does not parse leaves it ([#154](https://github.com/singularengine/aioros/issues/154)).

### RENDERER-34: A capture is compressed for speed

- **Given** a view open on a page
- **When** the tool asks for its capture
- **Then** the answer is a PNG of the view's size whose image data is compressed at zlib's fastest level, since the tool reads it once and keeps none, instead of the default level, which took most of a capture's time on a large page ([#154](https://github.com/singularengine/aioros/issues/154)).

### RENDERER-35: A push builds the pushed page once, in the view that shows it

- **Given** a view showing a page whose pushed text holds a control that counts how often it joins a window
- **When** the tool shows that text
- **Then** the answer is no error, the view shows the pushed text, and the control joined a window once, the view's, instead of a window of its own first to check it ([#154](https://github.com/singularengine/aioros/issues/154)).

### RENDERER-20: Opening and pushing answer on a page that never settles

- **Given** a page that changes on every frame, as a running animation does
- **When** the tool opens a view on it, then shows a new text for its source
- **Then** each answers after six frames, the most a page that changes once needs to settle, the push with the new text shown, instead of waiting for the wake's limit; the view stays awake and writes a frame on each tick after the answer, until the page settles or the wake reaches its limit. A navigation and an input answer the same way.

### RENDERER-22: A pushed page releases the page it replaced

- **Given** an open view showing a page in a layout whose style reaches every control below it, the controls a control draws without holding them as its content too (a `Viewbox`'s container)
- **When** the tool shows three new texts for the page's source, one after another
- **Then** once the view's window has taken its next compositor frame (sixty times a second in a renderer), after a full collection none of the controls the earlier texts built is still alive, so a renderer's memory does not grow with the number of pushes; until that frame the window's compositor still lists the replaced controls among those it has to update.

### RENDERER-12: A closed view refuses commands and stops its frames

- **Given** an open view that is awake, its page changing on every frame
- **When** the tool closes it, then sends it input
- **Then** its wake ends without writing after the close, its window is closed, its ring file is deleted, and the input answers `unknown-view`.

## Design data

### RENDERER-13: The default scenario's data comes before the page's services

- **Given** a page whose loader records each run, and whose `Page.scenarios.json` gives its `page` slot data under `default`
- **When** a view opens it under scenario `default`
- **Then** the page shows the scenario's data, read through the loader's generated reader, and the loader never ran; a slot the scenario does not name runs its loader.

### RENDERER-14: An unknown scenario is refused

- **Given** a page whose `Page.scenarios.json` has no scenario `empty`, and a page with no scenarios file
- **When** a tool opens a view under `empty` on each
- **Then** both answer `unknown-scenario` and no window opens; the page without a file opens under `default` with its loaders.

### RENDERER-23: A view opens on the design data source the web target takes

- **Given** a contract page with a `Page.scenarios.json` whose `empty` scenario gives its `page` slot, and a `[DesignData]` fake `EmptyFake`
- **When** a tool opens a view on the page with `source` `mock:empty`, then one with `fake:EmptyFake`, then one with `real`, then one with `scenario` `empty` and no `source`
- **Then** the first view shows the scenario's data, the second the fake's model and the third the real model, as the web target's `X-Aioros-Design` `source` does; `scenario` `empty` shows what `mock:empty` shows, and the page's loader never ran for the first, second and fourth.

### RENDERER-24: An unknown design data source is refused with the web target's codes

- **Given** the same page
- **When** a tool opens a view on it with `source` `fake:Missing`, `mock:crowded` and `live`
- **Then** they answer `unknown-fake` naming the page's fakes, `unknown-scenario` naming `crowded`, and `unknown-source`, and no window opens.

## The control channel

### RENDERER-15: The channel answers only the tool's token

- **Given** a renderer listening on a loopback port with a token
- **When** a client connects with a wrong token, then another with the right one opens a view
- **Then** the first is refused and disconnected without opening anything; the second gets `opened` and then a `frame` event naming the view and its sequence, which its reader reads from the ring.

### RENDERER-31: A client that does not present its token in time, or in a short line, is disconnected

- **Given** a renderer listening on a loopback port with a token
- **When** a client sends a first line longer than 4,096 characters, even one carrying the right token, and another client connects and sends nothing for 10 seconds
- **Then** the first is refused with `token-refused` and disconnected without being admitted; the second is disconnected once its 10 seconds have passed; neither counts as a connected tool, and the renderer keeps serving the tools it admitted.

*Precedent: Kestrel's `RequestHeadersTimeout` (30 seconds) and `MaxRequestHeadersTotalSize` (32 KB) bound what a client may send before it is known; the X server drops a client that does not complete its connection setup.*

### RENDERER-16: A tool that disconnects leaves nothing open

- **Given** a client that opened two views
- **When** its connection closes
- **Then** both views' windows are closed and their ring files deleted.

### RENDERER-25: A tool that disconnects during an open leaves the others served

- **Given** a renderer with two admitted tools, `A` and `B`
- **When** `A` sends an `open` and closes its connection without reading the answer
- **Then** the view `A` opened is closed once its open ends and its ring deleted; the renderer does not become idle, and `B` still opens a view and gets its frame.

### RENDERER-26: The renderer stays up until its last tool disconnects

- **Given** a renderer whose lifetime shuts the app down when it becomes idle, with two admitted tools
- **When** the first disconnects, then the second
- **Then** the renderer is still running after the first, with the second's views open; after the second it shuts down.

### RENDERER-27: A tool asks the renderer to shut down

- **Given** a renderer whose lifetime shuts the app down, with two admitted tools
- **When** one sends `{"op":"shutdown"}`
- **Then** it answers `ok` and the renderer shuts down, though the other tool is still connected.

### RENDERER-28: A tool admitted while the last one closes keeps the renderer up

- **Given** a renderer whose only tool disconnects, and whose lifetime's shutdown check, posted to the UI thread, has not run yet
- **When** another tool is admitted before it runs
- **Then** the renderer does not shut down, and it does once that tool disconnects.

## Starting the renderer

### RENDERER-17: A desktop app in renderer mode announces its port

- **Given** a desktop app's renderer started with a token and port `0`
- **When** it listens
- **Then** it writes one line `Renderer listening on: 127.0.0.1:<port>` naming the port it took, and a client with the token opens a view through it.

### RENDERER-18: The tool's native preview shows pushes on the previewed path

- **Given** the tool's native preview launching the app as a renderer whose process announces its port
- **When** a source is pushed with a frame on path `/about`, then a text that does not parse is pushed, then the preview is disposed
- **Then** the renderer process was started headless with the tool's token; it opened one view on `/about`, showed the first text and answered its captured PNG; the second answers the renderer's error with its line and column and no PNG; disposing stops the process and `Running` turns false.

### RENDERER-21: The tool's renderer uses the workstation collector

- **Given** the tool's native preview launching an app whose project selects the server collector, as every web project does
- **When** it starts the renderer process
- **Then** the process's environment sets `DOTNET_gcServer` to `0`, so the renderer, a window for one person, keeps one heap instead of one per processor; the same app run as a server keeps its own setting.

### RENDERER-19: A view opened with a design user loads its page as that user

- **Given** a renderer, and a page whose loader reads the request's user
- **When** a view is opened on the page with the user `ada; editor`, then another with no user
- **Then** the first view's loader runs as a signed-in user named `ada` in the role `editor`, and the same user is kept when the view navigates; the second view's loader sees a signed-out user, as before.

## Code edits

### RENDERER-29: A C# edit the runtime applies redraws every open view

- **Given** a renderer with two views open on a page whose model shows a property computed by code that an edit changes, and a view that was closed
- **When** the runtime reports an applied edit, then a second one
- **Then** both open views show what the edited code now returns, in the windows they had and from the models they had, which keep their state, and each writes a new frame; the closed view stays closed, and the reports stop being read once the renderer stops.

### RENDERER-30: An edit applied while views open and close leaves each in its place

- **Given** a renderer with two open views, while a third is still loading its page
- **When** an edit is applied during that load, and one of the open views is closed while the edit redraws it
- **Then** nothing throws; the view that was loading finishes its open once, on the edited code, without being reloaded mid-load; the other open view shows the edited code; the closed view stays closed, with its ring deleted, and no view is reopened.

### RENDERER-32: A pushed library control is shown in every open view

- **Given** a renderer with two open views whose pages place a library `UserControl`, and a third view opened after the push
- **When** the tool sends `{ "op": "show", "source": "../Library/Panel.axaml", "xaml": … }`, then a text that does not parse
- **Then** every view shows the pushed text, the third view opens with it, and the broken text answers its message, line and column and leaves the views on the last text that worked.
