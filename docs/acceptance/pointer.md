# Pointer

The pointer's position declared in the markup a control writer or a library's slot renderer writes, run by a module of the framework's script (`src/Targets/Aioros.Targets.Ssr/Documents/PointerScript.cs`, loaded by `Scripts.cs` only where a page declares it): an element marked `data-aioros-pointer` carries the mouse's position as CSS custom properties, so a library places what follows the mouse (a chart's tooltip box) with CSS alone. The app never writes these attributes or any script; touch is covered by the focus that follows the finger (`data-aioros-follow`, [focus.md](focus.md)).

11 criteria. Each has an identifier and exactly one test.

### POINTER-01: The mouse position is written once per frame and removed on leave

- **Given** an element marked `data-aioros-pointer` in a page taller than the window
- **When** the mouse moves 60, 40 px inside its box and then 150, 120 px inside it
- **Then** after each animation frame its inline style holds `--aioros-pointer-x` and `--aioros-pointer-y` in px relative to its box (`60px`, `40px`, then `150px`, `120px`), read through one `getBoundingClientRect` for the whole movement
- **When** three moves arrive before one frame
- **Then** the frame writes each property once, with the last point
- **When** the page scrolls by 50 px and the mouse moves to 150, 150 px inside the box where it now is
- **Then** the box is read once more and the properties hold `150px` and `150px`
- **When** a mouse comes over the element without moving (the page scrolled under it, which Firefox reports with `pointerover` alone)
- **Then** the properties are set from that event
- **When** the mouse leaves the element
- **Then** both properties are removed, and a move already waiting for its frame writes nothing; a `touch` pointer moving over it sets nothing, and a mouse over an element without the attribute sets nothing.

### POINTER-02: An SVG can ask for its view box units

- **Given** an `<svg>` marked `data-aioros-pointer="viewbox"` with `viewBox="0 0 100 50"` drawn 400 by 200 px
- **When** the mouse moves to 200, 100 px inside its box
- **Then** the properties hold its viewBox units, `50px` and `25px` (a CSS length in an SVG's user space counts one px per unit)
- **When** the same view box drawn 400 by 100 px with the default `preserveAspectRatio` (`xMidYMid meet`: the drawing scaled by 2 and centred), when the mouse moves to 200, 50 px inside its box
- **Then** they hold `50px` and `25px` too.

### POINTER-03: A morph keeps the pointer properties

- **Given** the mouse resting over an element marked `data-aioros-pointer` whose properties are set
- **When** the framework's morph patches the element with the server's new markup (another attribute changed, no inline style in the markup)
- **Then** the properties keep their values without the mouse moving.

### POINTER-04: The pointer module loads only where pages declare it

- **Given** a page whose markup declares no `data-aioros-pointer`
- **When** it loads and posts
- **Then** the framework's pointer module is never requested
- **When** a page that declares one, when it loads, or when a client navigation leads to it
- **Then** the script requests `/_aioros/pointer/{hash}.js` once, answered as `text/javascript` with `Cache-Control: public, max-age=31536000, immutable`, and another name under `/_aioros/pointer/` answers `404`.

## Gestures a page's code handles

A long press, a swipe and a pull to refresh a page's own code handles (`Holding`, a `SwipeGestureRecognizer`'s `SwipeGesture` and `SwipeGestureEnded`, a `RefreshContainer`'s `RefreshRequested`) are recognized by the framework's `events` module as Avalonia's gestures recognize them, and posted as discrete events the engine raises on the page it renders, as the [handlers](handlers.md) of a tap are.

*Precedent: Avalonia's `Gestures` raises `Holding` after `IPlatformSettings.HoldWaitDuration` (300 ms) without the pointer leaving a 4 px box, a mouse only where `IsHoldWithMouseEnabled`, then `Completed` with `RightTapped` and no `Tapped` on release; its `SwipeGestureRecognizer` starts past half the touch tap size (5 px) on an allowed axis; its `RefreshVisualizer` refreshes past 0.8 of its 100 px. Phoenix LiveView leaves the motion of a gesture to a hook in the browser and pushes the event it ends with; the Pointer Events specification's `touch-action` and CSS's `overscroll-behavior` keep the browser's own pan and pull-to-reload off the element.*

### POINTER-10: Controls whose code handles a gesture are marked with what the browser recognizes

- **Given** a page whose code-behind handles `Holding` and `Tapped` on a border with `IsHoldWithMouseEnabled`, `SwipeGesture` and `SwipeGestureEnded` on a border with a `SwipeGestureRecognizer` (`CanHorizontallySwipe`, `IsMouseEnabled`), `SwipeGesture` on a border without one, and `RefreshRequested` on a `RefreshContainer`, with a `RepeatButton` of `Delay` 400 and `Interval` 100
- **When** the page is written
- **Then** the first border carries `data-aioros-events="tn"`, the swiped border `"s"` with `data-aioros-swiper="x m 5"`, the border without a recognizer no mark, the container `"f"` with `data-aioros-pull="down 80"` and `overscroll-behavior:contain` on its content's scroller, and the repeat button `data-aioros-repeat="400 100"`.

### POINTER-11: A posted hold runs Holding as Avalonia raises it

- **Given** that page
- **When** the browser posts the hold's start at a point of the border, then its end; the start and end at a point of a child of the border with a mouse; the start at that child with a touch, then its cancel
- **Then** `Holding` runs `Started` then `Completed` with the position relative to the border and the pointer's type, then `RightTapped`; the child pressed with a mouse holds nothing, since only the border allows it, and its end runs `Tapped`, as Avalonia taps a press that did not hold; the touch runs `Started` then `Canceled`.

### POINTER-12: A press held in the browser posts its hold and no tap

- **Given** that page in Chromium, its clock installed
- **When** the mouse presses the border and the clock runs 300 ms, then the mouse is released; then the mouse presses it and is released after 100 ms; then it presses, moves 8 px and is released after 400 ms
- **Then** the first press posts the hold's start and, on release, its end and no tap; the second posts one tap and no hold; the third posts nothing, its move having cancelled the hold before it started and gone past the 4 px a mouse's tap allows.

### POINTER-13: A posted swipe runs its steps and its end on the recognizer's element

- **Given** that page, whose `SwipeGesture` handler moves the swiped border by the delta and whose `SwipeGestureEnded` handler removes its item past −110 px
- **When** the browser posts the swipe's steps `30,0`, `50,0` and `45,0` with a velocity of `900,0`
- **Then** `SwipeGesture` runs three times with those deltas and one gesture id, `SwipeGestureEnded` runs once with the velocity and the same id, and the answer lists the items without the swiped one.

### POINTER-14: A swipe in the browser posts once at its release

- **Given** that page in Chromium
- **When** the mouse presses the swiped border, moves 4 px left, then 130 px left in steps, and is released; then presses it and moves 40 px down
- **Then** the first swipe posts one event with its steps after the 5 px the recognizer waits, and no tap; the vertical move posts nothing, the border's `touch-action` being `pan-y`.

### POINTER-15: A posted pull runs the refresh and answers once it completes

- **Given** that page, whose `RefreshRequested` handler takes a deferral, awaits the model's refresh and completes it
- **When** the browser posts the container's pull
- **Then** the handler runs once, the model's refresh has completed when the answer is written, and the answer shows the refreshed value.

### POINTER-16: A pull in the browser past 80 px posts the refresh, a shorter one does not

- **Given** that page in Chromium, emulating touch
- **When** a finger pulls the container's content down 50 px from its top and lifts, then 120 px, then pulls 120 px with the content scrolled
- **Then** only the second pull posts the refresh, and the page is not reloaded.
