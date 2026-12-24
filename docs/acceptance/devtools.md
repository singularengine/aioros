# DevTools client

`Aioros.DevTools`: a small client of the Chrome DevTools protocol, over the pipe of the Chromium it launches or a browser's WebSocket, for tools that show an app's pages in a headless Chromium, stream their frames, take exact captures, read their layout trees and send them input. A **target** is one page in its own browser context; a **page connection** is either a session of the browser's connection (`Target.attachToTarget` with `flatten`) or the target's endpoint, which the tool serves itself on the loopback address (`ws://127.0.0.1:<port>/devtools/page/<id>?token=<token>`) and relays to that target alone, so another process the tool hands it to can attach to a target. Failures are `DevToolsException`s with a code.

The protocol is followed as Chromium defines it ([`Page.startScreencast`, `Page.screencastFrame`, `Page.screencastFrameAck`, `Page.captureScreenshot`](https://chromedevtools.github.io/devtools-protocol/tot/Page/), [`Target.createBrowserContext`, `Target.createTarget`](https://chromedevtools.github.io/devtools-protocol/tot/Target/), [`Input.dispatch*`](https://chromedevtools.github.io/devtools-protocol/tot/Input/), [`DOMSnapshot.captureSnapshot`](https://chromedevtools.github.io/devtools-protocol/tot/DOMSnapshot/)). Frames are acknowledged after the consumer took them, as Playwright's `CRPage._onScreencastFrame` does, and a session's pending commands fail when the session detaches or the connection closes, as Puppeteer's `CdpCDPSession.onClosed` does.

21 criteria. Each has an identifier and exactly one test.

## The browser

### DEVTOOLS-01: Chromium is started headless and ended with its profile

- **Given** a Chromium at the path `CHROMIUM` names
- **When** a tool launches it and then disposes it
- **Then**
  - it runs `--headless=new` with a fresh profile folder, driven over its pipe, and answers `Browser.getVersion`;
  - background throttling is off (`--disable-background-timer-throttling`, `--disable-renderer-backgrounding`, `--disable-backgrounding-occluded-windows`);
  - disposing it ends the process and deletes the profile folder.

### DEVTOOLS-17: No other process reaches the browser without the tool's token

- **Given** a Chromium a tool launched with a target open, and a local file of the user's
- **When** another process of the same user looks for the browser's DevTools socket (its `DevToolsActivePort`) to open that file in a page and read it, and connects to the target's endpoint without the token, with a wrong one, or with the right one from a web page (an `Origin` header)
- **Then** the browser has no DevTools port: the tool drives it over a pipe (`--remote-debugging-pipe`, never `--remote-debugging-port`) and the profile folder holds no `DevToolsActivePort`, so the other process reads nothing; the target's endpoint refuses each of those connections with `token-refused`.

*Precedent: Playwright and Puppeteer launch Chromium with `--remote-debugging-pipe`; the renderer's channel admits a tool by its token (RENDERER-15).*

### DEVTOOLS-18: Another process attaches to a target through the tool's endpoint, with its token

- **Given** a target the tool opened, and its endpoint as the tool gives it to another process (the tool's loopback address, the target's id and a token)
- **When** that process connects to the endpoint with the token, drives the page (navigates to an `http` address, captures a frame, sends input), then asks it to navigate to `file:///` or to open another target
- **Then** its commands reach that target alone, as a page's own socket would, and its events come back; `file:` and `chrome:` addresses and any `Target.*` or `Browser.*` command are refused with a protocol error, so an attached process cannot leave its target, and the target stays where it was; closing the target closes the attached connection, whose commands fail with `target-gone`.

### DEVTOOLS-19: A handshake too long or too slow is dropped

- **Given** the tool's endpoint for its targets
- **When** one connection sends nothing for the handshake budget (10 seconds) and another sends more than 8 KiB of headers without ending them
- **Then** the first is answered `408 Request Timeout` and the second `431 Request Header Fields Too Large`, each closed before anything reaches the browser.

*Precedent: RENDERER-31, the renderer's channel, which bounds its first line the same way.*

### DEVTOOLS-02: No Chromium is refused

- **Given** an executable path that does not exist, or neither `CHROMIUM` nor `chromium`, `chromium-browser`, `google-chrome` or `google-chrome-stable` on the path
- **When** a tool launches the browser
- **Then** it fails with `browser-unavailable`, naming where it looked, and no process is started.

## Targets

### DEVTOOLS-03: Each target has its own browser context

- **Given** a browser and a page server that sets a cookie
- **When** two targets are opened on the same origin and the first stores a cookie and a `localStorage` value
- **Then** the second sees neither; disposing the first target's context closes its target, and the second keeps working.

### DEVTOOLS-04: A target opens at its size, scale and color scheme, with its headers

- **Given** a browser and a page server that records its requests
- **When** a target is opened at 390 × 844 with a device scale of 2, the `dark` color scheme and the header `X-Aioros-Design: token=t; theme=dark`
- **Then**
  - the page sees `innerWidth` 390, `innerHeight` 844, `devicePixelRatio` 2 and `prefers-color-scheme: dark`;
  - the server received the header with the page's request;
  - `window.aiorosDesign` was defined before the page's own scripts ran;
  - a capture is 780 × 1688 pixels;
  - the answer names the target's id and its endpoint, and a page connection opened on that endpoint reads the same document at 390 CSS pixels wide and captures it; its captures are at its own device scale, since Chromium keeps emulation per session.

### DEVTOOLS-20: A target emulates a mobile device and switches back

- **Given** a browser and a page with `<meta name="viewport" content="width=600">`
- **When** a target is opened at 390 × 844 with a device scale of 3, `Mobile`, `Touch` and the user agent `Aioros-Phone/1.0 Mobile`, then its page is emulated as a desktop of 800 × 600 at a scale of 1 with no touch and no user agent, then asked for a width of 0, a height of 0 or a scale of 0
- **Then**
  - as a phone, the page honors its viewport tag: its layout is 600 CSS pixels wide on a screen of 390, at a `devicePixelRatio` of 3, with `(pointer: coarse)` and `(hover: none)` true, `navigator.maxTouchPoints` above 0 and `navigator.userAgent` `Aioros-Phone/1.0 Mobile`;
  - as a desktop, it ignores the tag: its layout and its screen are 800 pixels wide, at a `devicePixelRatio` of 1, with `(pointer: coarse)` false, `navigator.maxTouchPoints` 0 and the browser's own user agent again;
  - each size or scale of 0 or less is refused with `ArgumentOutOfRangeException` before anything is sent, and the page stays a desktop of 800 pixels.

*Precedent: Playwright's `CRPage` emulates a device with `Emulation.setDeviceMetricsOverride` (`mobile: isMobile`), `Emulation.setTouchEmulationEnabled` and `Emulation.setUserAgentOverride`, and its device descriptors pair `isMobile` with `hasTouch`.*

### DEVTOOLS-21: A target with allowed origins blocks every other origin and reports it

- **Given** a browser, the app's page server, a server on an allowed origin and a server on another origin, each serving an image
- **When** a target is opened on the app's page with the allowed origin as its only `AllowedOrigins`, and its page loads an image from each server, fetches the other origin's image (`mode: 'no-cors'`) and is navigated to the other origin; then it is navigated back to the app, every origin is allowed again (`AllowEveryOriginAsync`) and it loads the other origin's image once more; and a second target is opened with no `AllowedOrigins`
- **Then**
  - the app's own page and the allowed origin's image load; the other origin's image fails, its fetch rejects, and the navigation fails with `net::ERR_BLOCKED_BY_CLIENT`, so the other server receives none of those requests;
  - each refusal is read from the page's `Blocked` stream, in order, with its URL, its origin and its resource type: `Image`, `XHR` (as Chromium names a fetch paused at the request stage) and `Document`;
  - once every origin is allowed, the other origin's image loads, and the second target, which never restricted anything, loads it too and reports nothing.

*Precedent: Playwright's `route.abort()` answers `Fetch.requestPaused` with `Fetch.failRequest` and `BlockedByClient`, after `Fetch.enable` with a pattern for every URL at the request stage. `Fetch` pauses navigations and subresources alike and lets the tool decide on an allow-list; `Network.setBlockedURLs` only takes patterns to block and reports nothing of its own.*

### DEVTOOLS-22: The popups, iframes and workers a restricted target starts keep its allowed origins

- **Given** a browser, the app's page server, a server on an allowed origin reached as `localhost`, another site than the app's `127.0.0.1`, so its iframe runs in a process and a target of its own, and a server on another origin, each serving an image
- **When** a target is opened on the app's page with the allowed origin as its only `AllowedOrigins`, and its page opens a popup with `window.open` and another through a `target=_blank` link, each a page of the app's origin, embeds an iframe from the allowed origin, starts a dedicated worker and a shared worker, and registers a service worker that answers a request of the page; each popup and the iframe load an image from the allowed origin and one from the other origin, and each worker fetches the other origin's image (`mode: 'no-cors'`)
- **Then**
  - the popups, the iframe and the workers run, and their requests to the app's and the allowed origin load;
  - their requests to the other origin fail, so the other server receives none of them;
  - each refusal is read from the opening page's `Blocked` stream, in order, with its URL, its origin and its resource type: `Image` from each popup and from the iframe, then `XHR` for the dedicated worker's, the shared worker's and the service worker's fetch, as Chromium names a fetch paused at the request stage;
  - a target the browser starts that no restricted page started, such as a shared worker of a target that is not restricted, is resumed and runs unrestricted.

*Precedent: Playwright's `CRBrowser` and `CRPage` send `Target.setAutoAttach` with `autoAttach`, `waitForDebuggerOnStart` and `flatten` on the browser (popups and service workers, `CRServiceWorker`) and on each frame's session (out-of-process iframes), enable `Fetch` on every attached session its routes apply to, and send `Runtime.runIfWaitingForDebugger` with those commands, so the new target's first request is already paused; a target it does not take over is resumed and detached. WebSocket connections are not `Fetch` requests in Chromium.*

### DEVTOOLS-23: A target a restricted page started runs only once its Fetch is enabled

- **Given** a browser's connection and a page whose allowed origins are set
- **When** Chromium attaches an iframe of the page that waits to start, and answers the `Fetch.enable` sent on the iframe's session with a protocol error; then it attaches a second iframe and answers its `Fetch.enable` with success; then it attaches a dedicated worker of the page that waits to start
- **Then**
  - nothing else is sent on either iframe's session until its `Fetch.enable` is answered;
  - the first iframe is never resumed: no `Runtime.runIfWaitingForDebugger` is sent on its session, and `Target.closeTarget` with its target id is sent on the browser's session;
  - the second iframe gets `Target.setAutoAttach` and then `Runtime.runIfWaitingForDebugger` on its session, and nothing is closed;
  - the dedicated worker gets only `Runtime.runIfWaitingForDebugger`: Chromium has no `Fetch` domain on a dedicated worker's session and pauses its requests on the session of the frame that started it, which is restricted already (DEVTOOLS-22).

*Precedent: Chromium handles one session's commands in order but runs each whatever the previous one answered, so a resume queued with `Fetch.enable` would start a target whose requests are not paused; the guard waits for the answer as `AllowOriginsAsync` waits for the page's own `Fetch.enable`, and a target it cannot guard is closed rather than run.*

### DEVTOOLS-24: A browser-wide auto-attach that failed is sent again

- **Given** a browser's connection and a page on a session of its own
- **When** its allowed origins are set and Chromium answers the browser-wide `Target.setAutoAttach` with a protocol error; then they are set again, and Chromium answers it with success; then they are set a third time
- **Then**
  - the first call fails with a `DevToolsException`;
  - the second call sends the browser-wide `Target.setAutoAttach` again and completes;
  - the third call does not send it, since the connection already attaches every target.

*Precedent: Playwright's `CRBrowser` sends `Target.setAutoAttach` once per browser connection and awaits its answer before any page is used; a command that failed did not take effect, so it is sent again rather than taken as done.*

## Frames

### DEVTOOLS-05: A screencast streams JPEG frames at the target's size

- **Given** a page connection to a target opened at 400 × 300
- **When** a screencast starts with `maxWidth` 400 and `maxHeight` 300 and the page changes its content
- **Then** the consumer receives JPEG frames (`FF D8`) whose metadata names a device width of 400 and a device height of 300, and no frame after the screencast stopped.

### DEVTOOLS-06: A frame is acknowledged only after the consumer took it

- **Given** a page connection with a screencast running
- **When** a `Page.screencastFrame` arrives
- **Then** the consumer receives the decoded JPEG and the frame's metadata before any acknowledgment is sent, and then exactly one `Page.screencastFrameAck` is sent with the frame's `sessionId`, on the frame's session.

### DEVTOOLS-07: Receiving a frame allocates nothing

- **Given** a page connection with a screencast running, warmed by one frame
- **When** 1,000 more frames of the same size arrive and are delivered and acknowledged
- **Then** the receiving thread allocated 0 bytes for them.

### DEVTOOLS-08: The frame rate follows the target's state

- **Given** a page connection
- **When** its rate is set to live, then throttled, then live, then parked, then parked again, then live
- **Then**
  - live starts the screencast with `everyNthFrame` 1 and throttled with `everyNthFrame` 6, each with `maxFramesInFlight` 1, the screencast's last size and quality; moving a running screencast between live and throttled stops it (`Page.stopScreencast`) before starting it at the new rate, since Chromium refuses a `Page.startScreencast` while one is active ("Screencast is already active", [#129](https://github.com/singularengine/aioros/issues/129));
  - parked stops it (`Page.stopScreencast`), and a second park sends nothing;
  - setting the rate the screencast already has sends nothing.

### DEVTOOLS-09: An exact capture is a PNG at the target's size

- **Given** a target opened at 320 × 200 with a device scale of 2
- **When** a capture is taken
- **Then** it is a PNG of 640 × 400 pixels, taken with `Page.captureScreenshot` in `png`.

## Input

### DEVTOOLS-10: Pointer, wheel, touch, keys and text reach the page

- **Given** a target showing a text box, a scrollable list and a touch area, each recording its events
- **When** the tool clicks the text box, inserts `héllo`, presses Enter, scrolls the list by 120 pixels and taps the touch area
- **Then** the page recorded `mousedown`, `mouseup` and `click` on the text box at the given point, the box's value `héllo`, a `keydown` of `Enter`, the list scrolled to 120, and `touchstart` and `touchend` on the touch area.

## Layout trees

### DEVTOOLS-15: A target's layout tree gives every element's box and its place in the XAML

- **Given** a target showing a page whose elements sit at known places, two of them marked `data-aioros-src`, one hidden with `display: none`, and one with a `::before` pseudo-element
- **When** the tool asks for the page's layout tree (`DOMSnapshot.captureSnapshot` of the main document)
- **Then**
  - every element of the document is listed once, in document order, with its tag name in lower case and the index of its parent element (`-1` for `html`), while text and pseudo-elements are not listed;
  - each laid-out element has its border box in CSS pixels, at its known place;
  - the element hidden with `display: none` is listed with no box;
  - the two marked elements carry their `data-aioros-src` value as their source, and every other element none, so a page answered outside a design session gives a tree without sources.

## Refusals

### DEVTOOLS-11: A target that is gone refuses its commands

- **Given** a page connection to a target
- **When** the target is closed and a capture is then requested on that connection
- **Then** closing the target answers once its session detached, not when Chrome acknowledges the close, so the capture fails with `target-gone` at once, and so does every later command on it.

### DEVTOOLS-12: A detached session fails what is pending and takes no more frames

- **Given** a page connection with a command pending and a screencast running
- **When** Chromium reports the session detached (`Target.detachedFromTarget`), and then a frame for that session arrives
- **Then** the pending command fails with `target-gone`, the frame is neither delivered nor acknowledged, and other sessions of the connection keep working.

### DEVTOOLS-13: A browser that goes away fails everything

- **Given** a browser connection with a command pending
- **When** the connection closes
- **Then** the pending command fails with `browser-gone`, and a command sent afterwards fails with `browser-gone` without being written.

### DEVTOOLS-14: Protocol errors and failing consumers do not stop the connection

- **Given** a page connection with a screencast running
- **When** a command answers a protocol error, and the consumer throws on a frame
- **Then** the command fails with `protocol-error` and Chromium's message; the frame the consumer threw on is still acknowledged, and the next frame is delivered.

### DEVTOOLS-16: A target whose context was closed has no layout tree

- **Given** two targets, each in its own browser context
- **When** the first target's context is disposed and its layout tree is then asked for
- **Then** it fails with `target-gone` at once, and the second target still answers its layout tree.
