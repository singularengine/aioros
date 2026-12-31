# Conformance matrix

The generated, per-control comparison of the desktop and the web (`tests/Aioros.Avalonia.Tests/Conformance`): every control the [controls page](../controls.md) marks done is written into small frames, one control in a controlled context, from a declared matrix (`matrix.json`), rendered by headless Avalonia and by Chromium, and compared element by element through the design render's source marks (`data-aioros-src`).

5 criteria. Each has an identifier and exactly one test.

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

## Reporting

### CONFORMANCE-03: A divergence beyond its tolerance is reported with its path, values and repro

- **Given** a button's case, its desktop box 80 px wide, and a web box wider by the edge tolerance (2 px) and by half a pixel more
- **When** the two are compared
- **Then** the first comparison finds nothing, the second exactly one divergence, the button's `box`, desktop `10,10 80x32` and web `10,10 82.5x32`, and the case's repro is a XAML page holding the button.

### CONFORMANCE-04: A limit covers only the divergence it names and points at its document

- **Given** a limit naming the date picker's `text.missing`, and the shipped limits
- **When** a date picker's case diverges by a missing text and by its box
- **Then** the limit covers the missing text and not the box, and every shipped limit has a reason and names a document of the repository.

### CONFORMANCE-05: What an SVG draws scaled is clipped at the size it is drawn at

*Precedent: an element inside an SVG's `<foreignObject>` is laid out in the SVG's user units and drawn scaled by its view box, so its client rectangle is the drawn one while its offset width is the unscaled one, and a `<foreignObject>` has no offset width at all (CSSOM View, `offsetWidth` is defined on HTML elements only). The web reader clipped each element at its clipping ancestors' boxes scaled by their rectangle over their offset size, which a `<foreignObject>` does not have, so it took no scale for one and clipped a text a viewbox scales up at its unscaled size; it now takes the `<foreignObject>`'s client size.*

- **Given** a short text as a viewbox's child at 1600 px, which the viewbox scales up about seven times
- **When** the case is rendered by Avalonia and by Chromium and compared element by element
- **Then** the text is shown on both, with its box and its visible box as the desktop's.

