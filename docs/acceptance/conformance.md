# Conformance matrix

The generated, per-control comparison of the desktop and the web (`tests/Aioros.Avalonia.Tests/Conformance`): every control the [controls page](../controls.md) marks done is written into small frames, one control in a controlled context, from a declared matrix (`matrix.json`), rendered by headless Avalonia and by Chromium, and compared element by element through the design render's source marks (`data-aioros-src`).

7 criteria. Each has an identifier and exactly one test.

## The gate

### CONFORMANCE-01: The gate's cases hold on both targets beyond their limits and open divergences

*Precedent: the compatibility bench's ratchet (`bench/compat/baselines`), which fails a page that falls below its baseline; here the unit is one element of one case, and the list of open divergences may only shrink.*

- **Given** the matrix's gate cases, one row per value of every factor (control, parent, width, content, value source and each property), and the past findings (`findings.json`), with the documented limits (`limits.json`) and the open divergences (`open.json`)
- **When** every case is rendered by Avalonia and by Chromium and compared element by element
- **Then** no case is a harness case (its values do not hold on the desktop, or its page does not render), every divergence is covered by a limit or named in `open.json`, and every divergence `open.json` names for a case that ran still diverges; otherwise the test fails, naming each new divergence and each open one that holds, and the report (`conformance.md`, `conformance.json`, `minimal.json`, `open.json`) is written.

### CONFORMANCE-02: The full matrix covers every pair of values and the gate every value

*Precedent: AETG and PICT's greedy pairwise generation (Cohen et al., "The AETG System", 1997; Microsoft PICT), which covers every pair of factor values in a number of rows that grows with the largest factors' product, not the product of all.*

- **Given** factors of 11, 2, 3, 5, 4, 4 and 3 values
- **When** the covering arrays are generated
- **Then** every pair of values of every two factors appears in a row of the pairwise array, the same array comes out on every run, its size is between five and ten times the largest factor, and the gate's array has as many rows as the largest factor with every value of every factor in a row.

### CONFORMANCE-07: A page is read once its script's modules have loaded, and a page whose modules do not load is a harness case

*Precedent: Playwright's web-first assertions and Cypress's retry-ability, which wait on the state the page reports and not on the requests the runner happened to see; a failed load is retried once, as Playwright's `retries` reruns a test before it reports it. Under load the harness saw a module's request after it had listed the ones to await (43 times in 8 gate runs, `fit.js` in 22), so a viewbox could be read before it was fitted.*

- **Given** a viewbox's case whose size holds only once the fit module (`fit.js`) has scaled its content (a `Viewbox` 260 px wide in a horizontal stack, with a long text), and the harness holding the module's answer until it starts waiting for the page's modules
- **When** the case runs
- **Then** the case holds: the page is read after the module the page itself counts (`aioros.modules()`, SSR-1016) has run, however late its request reached the harness.
- **Given** the same case and the fit module refused (HTTP 500) on the page's first read only
- **When** the case runs
- **Then** the page is read once more in a new tab and the case holds.
- **Given** the same case and the fit module refused on every read
- **When** the case runs
- **Then** the case is a harness case, with no divergence, its reason naming the modules that did not load (`the page's modules did not load: ../fit/...`), never a failing or passing comparison of the page drawn without them.

## Reporting

### CONFORMANCE-03: A divergence beyond its tolerance is reported with its path, values and repro

- **Given** a button's case, its desktop box 80 px wide, and a web box wider by the edge tolerance (2 px) and by half a pixel more
- **When** the two are compared
- **Then** the first comparison finds nothing, the second exactly one divergence, the button's `box`, desktop `10,10 80x32` and web `10,10 82.5x32`, and the case's repro is a XAML page holding the button.

### CONFORMANCE-06: A key point's color on a drawing's antialiased edge is compared with the pixels around it

*Precedent: the compatibility bench compares pixels with a channel tolerance and leaves glyph edges out (`PIXEL_TOLERANCE`, `GLYPH_SHIFT`), and the comparison takes a box within two pixels (`Tolerances.Edge`) because both engines round edges differently. A path icon's center falls on its triangle's diagonal, where Skia's scan converter in Avalonia covers the pixel by 38% (`#9f9f9f`) and Blink's analytic one by 50% (`#7f7f7f`): 31 of the matrix's 56 path icon cases failed on that pixel alone, with every other point the desktop's.*

- **Given** a button's case whose desktop render has a vertical edge through the button's center, white to its left, black to its right and `#9f9f9f` on the edge's pixel column, and a web render with `#7f7f7f` on that column; and a desktop render black from 5 px left of the center
- **When** each pair is compared
- **Then** the first comparison finds nothing, the web's gray being within the colors the desktop has a pixel around the point, and the second two divergences, the button's `color.center` and `color.top` on that column, each desktop `#000000` and web `#7f7f7f`.

### CONFORMANCE-04: A limit covers only the divergence it names and points at its document

- **Given** a limit naming the date picker's `text.missing`, and the shipped limits
- **When** a date picker's case diverges by a missing text and by its box
- **Then** the limit covers the missing text and not the box, and every shipped limit has a reason and names a document of the repository.

### CONFORMANCE-05: What an SVG draws scaled is clipped at the size it is drawn at

*Precedent: an element inside an SVG's `<foreignObject>` is laid out in the SVG's user units and drawn scaled by its view box, so its client rectangle is the drawn one while its offset width is the unscaled one, and a `<foreignObject>` has no offset width at all (CSSOM View, `offsetWidth` is defined on HTML elements only). The web reader clipped each element at its clipping ancestors' boxes scaled by their rectangle over their offset size, which a `<foreignObject>` does not have, so it took no scale for one and clipped a text a viewbox scales up at its unscaled size; it now takes the `<foreignObject>`'s client size.*

- **Given** a short text as a viewbox's child at 1600 px, which the viewbox scales up about seven times
- **When** the case is rendered by Avalonia and by Chromium and compared element by element
- **Then** the text is shown on both, with its box and its visible box as the desktop's.

### CONFORMANCE-08: A text area's text is read as the lines it wraps into

*Precedent: the web reader measured a field's text with a canvas's `measureText`, one line long, as an `<input>` draws it; a `<textarea>` wraps its value inside its content box (HTML, the `textarea` element's `wrap` attribute, soft by default), as Avalonia's `TextPresenter` wraps a box's text by its `TextWrapping`. A text area's text is now read by laying its value out at the text area's inner width with its computed font, spacing and wrapping, each word's rectangle taken and the union placed at the content box's corner.*

- **Given** a 150 px multi-line text box that wraps a text longer than its width, left in a stack at 390 px
- **When** the case is rendered by Avalonia and by Chromium and compared element by element
- **Then** the box's text is read as the desktop's wrapped lines, its box within 2 px of the desktop's.

### CONFORMANCE-09: A text's lines and box are those its own clip leaves drawn, without its spaces

*Precedent: the desktop reads a text block's lines from its text layout (`TextLayout.TextLines`), which stops before the first line its height would pass (Avalonia 12.2.1 `src/Avalonia.Base/Media/TextFormatting/TextLayout.cs:620-635`), and its box from the glyphs of those lines, without a line's trailing space. Chromium lays every line out and hides those past the element's clip, and a preserved space at a line's end has its own rectangle (CSS Text 3 §4.1.3, hanging white space), so the reader counted hidden lines and a space past the last glyph. A text's words are now measured alone, and a line below the text's own clip is neither counted nor measured.*

- **Given** a wrapping text block and a selectable text block held to 24 px in a vertical stack and a grid at 390 px, one 40 px high with its limits, trimmed with an ellipsis
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each text shows the desktop's number of lines, and its box is the desktop's within 2 px.
