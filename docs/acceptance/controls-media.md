# Controls: media

Images, icons and shapes (`src/Adapters/Aioros.Avalonia/Html/Families/MediaFamily.cs`).

101 criteria. Each has an identifier and exactly one test.

### MEDIA-01: Canvases are SVG

- **Given** a `Canvas` of shapes
- **When** it is rendered
- **Then** it is a `div` box at the canvas size whose size its drawing never changes (`contain:size`), holding one `<svg>` in its flow over the canvas's area and what its children draw (here the canvas's area), with the canvas size as `width` and `height`, no margin and no view box, so its user units are CSS pixels as in Avalonia (a canvas never scales its children), with an element per visible shape, with its fill and stroke; a canvas with no visible child holds no `<svg>`; a canvas without a background lets the pointer through (`pointer-events:none`), as Avalonia hit-tests no panel without one (an empty overlay dialog host over a page), while one with a background keeps it.

### MEDIA-02: Paths are SVG paths

- **Given** a `Path` with fill, stroke, thickness, dash array, line cap and join
- **When** it is rendered
- **Then** it is an `<svg>` holding a `<path>` whose `d` is the geometry's path data, with `fill`, `stroke`, `stroke-width`, `stroke-dasharray` (the dashes times the thickness), `stroke-linecap`, `stroke-linejoin` and its fill rule; with no stretch it has no view box, its user units the box's pixels from its top left corner, as wide and tall as the geometry's far corner, and with `Stretch="Uniform"` and a size the view box is the geometry bounds, scaled with `preserveAspectRatio="xMinYMin meet"`.

### MEDIA-03: Path icons are inline SVG

- **Given** a `PathIcon`
- **When** it is rendered
- **Then** it is an inline `<svg>` of the theme icon size whose view box is the geometry bounds, filled with `currentColor`, with a `color` only when its foreground is set on it.

### MEDIA-04: Rectangles and ellipses are boxes

- **Given** a `Rectangle` and an `Ellipse` outside a `Canvas`
- **When** they are rendered
- **Then** each is a box with its size, its fill as background and its stroke as a border; the rectangle's corner radius is `RadiusX` plus half the stroke, the ellipse's is `50%`.

### MEDIA-05: Shapes outside canvases are SVG

- **Given** a `Line`, a `Polyline`, a `Polygon`, an `Arc` and a `Sector` outside a `Canvas`
- **When** they are rendered
- **Then** each is an `<svg>` with a `<path>` of its geometry (the arc and the sector laid out at their size), with its fill and stroke.

### MEDIA-06: Images of assets are shown from their address

*Precedent: Next.js's `next/image` and Blazor's static web assets reference an app's image by a URL the browser caches, never by its bytes in each page.*

- **Given** an `Image` of an `avares://` asset with `AutomationProperties.Name`, a width and `Stretch="UniformToFill"`
- **When** it is rendered
- **Then** it is an `<img>` whose source is the address the app serves the asset's file at, `/_aioros/images/{the first eight bytes of the file's SHA-256 in hexadecimal}/{assembly}/{path}` (SSR-533), whose `alt` is the name, whose `width` and `height` are the bitmap size, in a size container that has the width and the bitmap's size in its style (`--iw:2;--ih:2`) and that it covers (`width:100cqw;height:100cqh`, `object-fit:cover`, MEDIA-292); the page holds no data URI
- **Given** images of a 40×20 JPEG, GIF, WebP and BMP asset
- **Then** each is shown from its own file's address, with width 40 and height 20.

### MEDIA-07: Viewboxes scale their child

- **Given** a `Viewbox` with a size and a child
- **When** it is rendered
- **Then** it is an `<svg>` whose view box is the child's size as Avalonia measures it, scaled by `preserveAspectRatio` from its `Stretch`, with the child inside a `<foreignObject>`.

### MEDIA-08: Icons draw natively

- **Given** an `Icon` rendered by Avalonia itself (desktop, mobile, the compatibility bench)
- **When** it is drawn
- **Then** its glyph appears at its size with its foreground and stroke width, from the same paths the web writes; an unknown kind draws nothing.

### MEDIA-09: Images from URLs are lazy imgs

- **Given** an Avalonia `Image` whose source is the URL in AsyncImageLoader's `ImageLoader.Source` (the Avalonia community's loader for remote images) and whose `AutomationProperties.Name` is its description, both bound in an item template
- **When** the page is compiled and rendered for other items
- **Then** each item is an `<img>` with that item's `src` and `alt` (encoded), `loading="lazy"` and `decoding="async"`, filling its box (`width:100%` when no width is set) with `object-fit` from `Stretch` (`cover` for `UniformToFill`, `contain` for `Uniform`, `fill` for `Fill`); the plan stays reusable.

*Precedent: Next.js `<Image>`, lazy by default.*

### MEDIA-10: Icons take their stroke look from their class

- **Given** an `Icon` with a kind, a size, a stroke width and a foreground
- **When** it is rendered on the web
- **Then** it is an inline `<svg>` with the 24-unit view box, `aria-hidden="true"` and its size as `width` and `height`, holding the kind's glyph, and its stroke look (`fill:none`, `stroke:currentColor`, its stroke width, round caps and joins) and foreground are declarations of its class in the style sheet, written once for every icon of that look, not attributes repeated on each `<svg>`.

### MEDIA-11: Canvas children are placed as the canvas arranges them

- **Given** a `Canvas` with a `Rectangle` without `Canvas.Left` and `Canvas.Top`, one with both, one with `Canvas.Right` and `Canvas.Bottom` and one with `Canvas.Left` and `Canvas.Bottom`
- **When** it is rendered
- **Then** each is placed where the canvas arranges it, by `transform="translate(x y)"` (none at the origin): an unset side is 0, `Right` and `Bottom` place the child at the canvas size minus its size minus the offset, and no coordinate is `NaN`.

*Precedent: Avalonia's `Canvas.ArrangeChild`.*

### MEDIA-25: An unsized canvas draws its children

- **Given** a `Canvas` with no size stretched in a `Grid` cell before a text, holding a red `Ellipse` placed partly outside it (`Canvas.Left="-20"`, Motion Lab's background), and a `Canvas` with no size in a `StackPanel`, holding a blue one
- **When** Chromium paints the page
- **Then** the first canvas fills its cell (`width:100%;height:100%`), as Avalonia arranges it at the cell's size, and the second, which Avalonia gives no height, is a box with no height (`height:0`), so the layout around it is Avalonia's; each canvas's `<svg>` covers what its children draw (the page's layout sizes the first, so its area is its ellipse's), placed by its margins where that area starts, with a view box from there (the first `margin:10px 0 0 -20px`, view box `-20 10 100 100`, the second `margin:-100px 0 0 200px`, view box `200 -100 40 40`), since SVG draws nothing of an `<svg>` with no width or no height, and in the canvas's flow, so the page paints it in its order; each ellipse is painted where Avalonia draws it, the part outside the canvas too, and the text after the first canvas stays on top.

### MEDIA-26: A canvas with a background is hit on its box and its children only

- **Given** a `Canvas` 100 by 50 with a background, holding a `Rectangle` placed partly outside it (`Canvas.Left="80"`, 40 wide), beside a `Canvas` of the same size and child with no background
- **When** Chromium hit-tests the page at a point of the first canvas the rectangle does not cover, at a point of the rectangle outside the canvas, and at a point outside both inside the area its `<svg>` covers; then the second canvas at a point its rectangle does not cover and at a point of its rectangle
- **Then** the first point hits the canvas's box, the second the rectangle, the third neither (the page behind it), the fourth the page and the fifth the second rectangle, as Avalonia hit-tests a canvas on its bounds and each child on its own; the `<svg>` of the first canvas lets the pointer through and its children take it back, and the canvas without a background lets the pointer through its own box while its rectangle takes it back (MEDIA-01, ENGINE-571).

*Precedent: Avalonia's `Panel` is hit-tested on its bounds only with a background, and a child outside its parent's bounds keeps its own hit-testing unless the parent clips (`Visual.ClipToBounds`); an outer `<svg>` in HTML is hit on its whole box (Blink's `LayoutSVGRoot::NodeAtPoint`).*

### MEDIA-27: A canvas as an items panel places its items

- **Given** an `ItemsControl` bound to a board's pieces, with a `Canvas` as its `ItemsPanel`, a `ContentPresenter` style binding `Canvas.Left` and `Canvas.Top` to each piece's `X` and `Y` and easing both with a `DoubleTransition`, an item template of a red 40-pixel `Border`, and a lime `Border` after the items control, over one piece (a chess board's pieces)
- **When** the page is planned for one board, rendered for another, and Chromium paints it and moves a piece
- **Then** the canvas is a positioned box (`position:relative`) and each item a box placed in it (`position:absolute`, MEDIA-28) at its piece's `X` and `Y`, written in its inline style (`left:120px;top:60px`) from the piece the plan reads, so the plan is reusable and writes each board's positions as Avalonia renders them, each item keyed by its piece's `Id`; the items' class eases `left` and `top` as the transitions do (`transition:left 260ms …,top 260ms …`), so a piece whose position changes glides there; Chromium paints each piece where Avalonia draws it and the lime border over the piece it covers, as Avalonia paints the panel's children in their order.

*Precedent: Avalonia's `Canvas.ArrangeChild` places each child at `Canvas.Left` (else `Right`) and `Canvas.Top` (else `Bottom`), which CSS writes as an absolutely positioned box in a positioned container; Avalonia's `ItemsControl` gives each item's container the item as its data context, which a container style's bindings read.*

### MEDIA-28: A canvas of controls places each child in a box

- **Given** a `Canvas` 300 by 200 with a white background holding a red `Rectangle` at `Canvas.Left`/`Top`, a blue `Border` placed by `Canvas.Right` and `Canvas.Bottom`, an unsized `Canvas` at `Canvas.Left="100"` and `Canvas.Top="60"` holding a lime `Path`, a `TextBlock`, and a black `Border` with `ZIndex="-1"`
- **When** it is rendered and Chromium paints it
- **Then** the canvas, which holds controls, is a positioned box of its own layer (`position:relative;isolation:isolate`) and each child is written by its own writer, its box placed where the canvas arranges it (`position:absolute` with `left` and `top`, or `right:20px;bottom:20px`, and its `z-index`), with no `<foreignObject>`; the inner canvas, of shapes alone, is a drawing (MEDIA-01); Chromium paints each child where Avalonia draws it, the one with a negative `ZIndex` above the canvas's background as Avalonia draws it.

*Precedent: Avalonia's `Canvas.ArrangeChild`, and `Panel`'s rendering of its children in `ZIndex` order above its background; CSS places a child of a positioned box with `left`/`top` or `right`/`bottom`, and `isolation:isolate` keeps negative `z-index` children above the box's background.*

### MEDIA-29: Bound canvas places follow the model

- **Given** a `Canvas` holding a `Canvas` of a lime `Path` whose `Canvas.Left` is bound to the model (a far layer moving with a camera) and a red `Border` whose `Canvas.Left` and `Canvas.Top` are bound to the model, eased by a `DoubleTransition` on `Canvas.Left` (a player)
- **When** the page is planned for one model and rendered for another, and Chromium moves the border
- **Then** the plan is reusable and writes each model's places as Avalonia renders them, in each child's inline style (`left:-90px`, `left:150px;top:70px`); the border eases `left` as its transition does (`transition:left 34ms linear 0ms`), so it glides between pushes.

### MEDIA-12: Canvas shapes are their rendered geometry

- **Given** a `Canvas` with a `Path` from path markup, a stretched `Path` with a size, a `Path` whose data is a `GeometryGroup` of a `RectangleGeometry` and an `EllipseGeometry`, a stroked `Rectangle`, an `Ellipse`, a `Line` and a `Polygon`
- **When** it is rendered
- **Then** each is the element of the shape's rendered geometry as Avalonia lays it out: a `<path>` whose `d` is the path data as written, the stretched path scaled to its size and both geometries of the group, a `<rect>` and an `<ellipse>` inset by half their stroke within their size (what Skia draws for them, without the curves of their path data), and the polygon a `<polygon>` of its points, with the fill rule.

### MEDIA-13: Strokes keep avalonias pen

- **Given** stroked shapes in a `Canvas` and outside one, with the default join, a square cap with a dash array and offset, a round cap and join, a miter limit of 4 and a bevel join
- **When** they are rendered
- **Then** each stroke carries Avalonia's pen: `stroke-linecap` and `stroke-linejoin` only from `StrokeLineCap` and `StrokeJoin` (no round caps forced and no `vector-effect` in a canvas), the dashes and the offset times the thickness, and `stroke-miterlimit="10"` for a miter join (Avalonia's default `StrokeMiterLimit`, where SVG's is 4), omitted when the limit is 4.

### MEDIA-14: Linear gradient brushes on shapes are SVG gradients

- **Given** shapes whose fill or stroke is a `LinearGradientBrush` (relative points with an opacity and a translucent stop, absolute points with `SpreadMethod="Reflect"`, `Repeat`), in a `Canvas`, on a `Path` stretched with `Fill` and on an unstretched `Path`
- **When** they are rendered
- **Then** each paint is `url(#id)` of a `<linearGradient>` in the `<svg>`'s `<defs>` with `gradientUnits="userSpaceOnUse"`, placed as Avalonia's Skia renderer places it: the points on the geometry's bounds for a fill and on the bounds inflated by half the thickness for a stroke, absolute points as written, `spreadMethod` from the spread, each stop's `stop-color` and its alpha times the brush opacity as `stop-opacity`; a stretched path's gradient is placed on its rendered bounds and mapped back into its view box by `gradientTransform`, so its stripes stay perpendicular to the gradient line as Avalonia draws them.

### MEDIA-15: Radial gradient brushes on shapes are SVG gradients

- **Given** shapes whose fill is a `RadialGradientBrush` (a gradient origin off the center on a wide rectangle, `SpreadMethod="Reflect"` with smaller radii, a `ScaleTransform` about a relative `TransformOrigin`)
- **When** they are rendered
- **Then** each is a `<radialGradient>` in user space with `cx`, `cy` from the center, `r` from `RadiusX` on the target width, a `gradientTransform` scaling by `RadiusY / RadiusX` about the center, `fx`, `fy` from the gradient origin (its height scaled back as Avalonia does), `spreadMethod`, and the brush transform about its origin.

### MEDIA-16: Canvases place any child in their order with their look

- **Given** a `Canvas` with a gradient background and shapes with a `ZIndex`, an `Opacity` and a `RenderTransform`
- **When** it is rendered
- **Then** the background is the CSS gradient, the shapes are written in `ZIndex` order, the translucent shape has `opacity` and the transformed one has `transform="matrix(...)"` composing its render transform about `RenderTransformOrigin` with its position; what overflows the canvas stays visible (its `<svg>` is `overflow:visible` and its box does not clip), as Avalonia draws it, unless the canvas clips to its bounds (its box `overflow:clip`); a canvas in a control template writes its shapes but no other child, whose position the control's code sets at run time (Ursa's `Marquee` moves its content on a timer).

### MEDIA-17: Sized rectangles and ellipses with gradients are SVG

- **Given** a `Rectangle` with a size whose fill and stroke are gradients, an `Ellipse` with a size and a radial fill, and a `Rectangle` with a solid fill, outside a `Canvas`
- **When** they are rendered
- **Then** the first two are an `<svg>` at their size of their laid-out geometry (the stroke inside the size as Avalonia draws it) painted with the gradients on Avalonia's targets, while the solid one stays a CSS box.

### MEDIA-18: Viewboxed canvases of shapes are drawn like Avalonia

- **Given** a `Viewbox` with a size holding a `Canvas` 64 pixels square of a rounded `Rectangle` with a `LinearGradientBrush` fill and no `Canvas.Left` or `Canvas.Top`, a stroked `Path` with a size and path markup, and a placed `Rectangle` (an app icon as Pictor's Gallery draws it)
- **When** it is rendered
- **Then** the view box is the canvas size and the canvas inside is a box holding an `<svg>` of the three shapes, the gradient defined in its `<defs>` from corner to corner, the path with its round caps, and the rectangle at its position.

### MEDIA-19: Bound points in canvases follow the model

- **Given** a `Polyline` placed in a `Canvas` whose `Points` are bound to the model
- **When** the page is compiled and rendered for another model
- **Then** the plan is reusable and the polyline is a `<polyline>` at its position whose `points` are the other model's, with its stroke.

### MEDIA-20: Conic gradient fills are clipped CSS gradients

- **Given** an `Ellipse` placed in a `Canvas` and an unstretched `Path`, each filled with a `ConicGradientBrush` (the ellipse with a stroke)
- **When** they are rendered
- **Then** each fill is a `<foreignObject>` over the geometry's bounds holding a `div` whose background is the CSS `conic-gradient` (its angle, its center in pixels on those bounds), in a `<g>` placed as the shape and clipped by a `<clipPath>` of the geometry in the `<defs>`, since SVG has no conic paint; the ellipse's stroke is drawn over it by its own element with `fill="none"`, and a shape without a stroke has no other element.

### MEDIA-21: Icons a library registers are drawn

- **Given** icons a library registers with `IconSet.Register` (two kinds of its own in Lucide's 24-pixel stroke convention; a registered kind replaces a built-in one of the same name)
- **When** an `a:Icon` of each kind is rendered on the web and on the desktop
- **Then** the web writes each one's markup in the icon's `<svg>` and a bound kind written by the plan picks the registered markup too, the desktop draws the registered geometry, and the built-in icons stay as they were.

### MEDIA-22: Dashed rectangle strokes are dashed

- **Given** a `Rectangle` stretched over its panel with a 1 px `#e5e5e5` stroke, `StrokeDashArray="3,3"` and an 8 px radius (Aioros.Cosmo's outline empty state), a stretched one with a 2 px stroke and `StrokeDashArray="1,1"`, and a 40 by 20 `Rectangle` with a 1 px stroke and `StrokeDashArray="3,3"`
- **When** the page is rendered
- **Then** the first is a box whose border is `1px dashed #e5e5e5` with its radius, the second's border is `2px dotted`, and the sized one is an `<svg>` whose stroke has `stroke-dasharray="3 3"`, the dashes Avalonia draws (the array times the thickness), instead of a solid border.

### MEDIA-23: Stretched images fill their box

- **Given** an `Image` without a width or a height, stretched both ways in a panel over a cell, with `Stretch="UniformToFill"` (shadcn/ui's `absolute inset-0 h-full w-full object-cover`, Aioros.Cosmo's `login-04` and `signup-04` image column) and one with `Stretch="Fill"`, and one with `Stretch="UniformToFill"` in a vertical `StackPanel`
- **When** the page is rendered
- **Then** the first two fill their box as Avalonia arranges them, each bitmap as large as its slot (`width:100cqw;height:100cqh` with `object-fit:cover` and `object-fit:fill`) in a slot the panel stretches, while the one in the stack, which Avalonia measures with no height, is in a slot of its bitmap's ratio (`aspect-ratio:var(--iw)/var(--ih)`) that covers (MEDIA-292).

### MEDIA-24: An icon takes the size its parent gives icons

- **Given** a `Button` whose style sets `IconStyle.Size` to 12 (Aioros.Cosmo's `xs` and `icon-xs` buttons) holding an icon without its own size and one sized 20, and an icon outside it
- **When** the page is written and laid out
- **Then** the first icon is 12 px on the web (`width="12" height="12"`) and on the desktop, the sized one keeps 20 and the one outside keeps the default 16.

*Precedent: shadcn/ui's `[&_svg:not([class*='size-'])]:size-3` on its `xs` buttons; Avalonia's `TextElement.FontSize`, an attached property its text inherits unless it sets its own.*

### MEDIA-30: A bitmap that no asset decodes to is a data URI image

- **Given** an `Image` whose source is a bitmap its model draws in memory (a `WriteableBitmap`) and one whose source is an asset decoded at another width (`Bitmap.DecodeToWidth`)
- **When** they are rendered
- **Then** each is an `<img>` whose source is the bitmap as a PNG data URI, since no file the app serves holds those pixels.

### MEDIA-31: Image brushes fill boxes as Avalonia stretches and aligns them

*Precedent: Avalonia's `TileBrushCalculator` scales the bitmap by its `Stretch` into the destination and aligns it by `AlignmentX` and `AlignmentY` over the room left, which CSS `background-size` (`100% 100%`, `contain`, `cover`) and percentage `background-position` (the share of the room left, CSS Backgrounds 3) resolve the same way.*

- **Given** a 40×20 asset (left half red, right half blue) as the `ImageBrush` filling 60×60 rectangles with each `Stretch` (`Fill`, `Uniform`, `UniformToFill` and `None`, the last aligned left and bottom), a rectangle tiling it in a 20×10 destination (`TileMode="Tile"`), an `Ellipse` and a `Border`'s background
- **When** the page is rendered and laid out in Chromium
- **Then** each element's background is the asset's address with Avalonia's placement (`url(…) 50% 50%/100% 100% no-repeat`, `contain`, `cover`, `0% 100%/40px 20px`, `0px 0px/20px 10px repeat`), and the web's pixels are the desktop render's: at most 3% of the sampled pixels differ.

### MEDIA-32: Image brushes on drawn shapes are patterns

- **Given** a `Path` filled with an `ImageBrush` (`Stretch="UniformToFill"`) and a sized `Rectangle` whose image brush has `Opacity="0.5"`
- **When** the page is rendered and laid out in Chromium
- **Then** each is SVG filled with a `<pattern>` over the brush's destination holding an `<image>` of the asset's address placed as Avalonia scales and aligns it, the second's with `opacity="0.5"`, and the web's pixels are the desktop render's: at most 3% of the sampled pixels differ.

### MEDIA-33: A bound image brush source keeps the plan

- **Given** an `Ellipse` and a `Border`'s background whose `ImageBrush.Source` is bound through a converter that opens an asset by name with `AssetLoader` (Orrery's planet textures), shown for models naming two assets, and a `Path` whose image brush source is bound
- **When** the pages are compiled
- **Then** the ellipse's page is planned, its plan and the plan read back from a plans file write for every model what Avalonia's render writes, the address of that model's asset in the ellipse's and the border's inline background, which the border's class leaves out; the path's page, whose fill is drawn as SVG, is not planned, and its reason names `ImageBrush.Source`.

### MEDIA-34: An image brush's opacity fades its background as Avalonia draws it

*Precedent: Avalonia draws an image brush's bitmap with its `Opacity` (`DrawingContextImpl` paints the tile with the brush's alpha); CSS has no opacity for one background layer (`cross-fade()` is not in every engine), so the bitmap is served faded, as Next.js's image optimizer serves the variant its query names.*

- **Given** a `Border` and a `Panel` whose backgrounds are a 40×20 asset's `ImageBrush` with `Opacity="0.5"` (stretched to fill, and tiled in a 20×10 destination), over a white page
- **When** the page is rendered and laid out in Chromium
- **Then** each background is the asset's address with the query `?o=0.5`, placed as MEDIA-31 places it, and the web's pixels are the desktop render's: at most 3% of the sampled pixels differ.

### MEDIA-35: Flipped tiles are drawn as Avalonia mirrors them

*Precedent: Avalonia maps `TileMode` `FlipX`, `FlipY` and `FlipXY` to Skia's mirror tile mode, which repeats the tile mirrored every other column, row or both, starting from the destination.*

- **Given** rectangles filled with a 40×20 asset's `ImageBrush` in a 20×10 destination with `TileMode` `FlipX`, `FlipY` and `FlipXY`, and a `Path` filled with it with `FlipX`
- **When** the page is rendered and laid out in Chromium
- **Then** each box's background is the asset's address with the flip in its query (`?f=x`, `?f=y`, `?f=xy`) repeated over twice the tile along each flipped axis (`40px 10px`, `20px 20px`, `40px 20px`), the path's pattern is twice the tile wide and holds the tile and its mirror, and the web's pixels are the desktop render's: at most 3% of the sampled pixels differ.

### MEDIA-36: A bound image source keeps the plan

- **Given** an `Image` whose `Source` is bound through a converter that opens an asset by name, and one bound to a model's `Bitmap` property, each shown for models naming two assets
- **When** the pages are compiled
- **Then** each is planned, and its plan and the plan read back from a plans file write for every model what Avalonia's render writes: an `<img>` from the address of that model's asset with its bitmap's width and height.

### MEDIA-38: An image brush stretches and aligns its bitmap inside a smaller destination as Avalonia does

*Precedent: Avalonia's `TileBrushCalculator` draws the bitmap into the destination scaled by its `Stretch`, aligned by `AlignmentX` and `AlignmentY` over the room left and cut to the destination, then Skia repeats that tile from minus the destination's offset (`DrawingContextImpl.ConfigureTileBrush`); CSS sizes a background layer to its box, never to a tile inside it, so the tile is served drawn, as Next.js's image optimizer serves the variant its query names.*

- **Given** 60×60 borders whose backgrounds are a 40×20 asset's `ImageBrush` in a 40×40 destination at 10,10, not tiled, with `Stretch` `None` (aligned right and bottom), `Uniform` and `UniformToFill` (aligned left and top), the same asset tiled `Uniform` in a 30×30 destination at 5,5, tiled `UniformToFill` and flipped (`FlipX`) in a 20×20 destination, and tiled `Uniform` in a relative destination of half the box, over a white page, and a border whose image brush source is bound, shown for models naming two assets
- **When** the page is rendered and laid out in Chromium
- **Then** each background is the asset's address with the tile's query (`?t=40x40&s=u&a=cc`), placed at the destination when it does not tile and at minus its offset when it does, sized to the destination (twice its width when flipped), and the web's pixels are the desktop render's: at most 3% of the sampled pixels differ; the bound border is planned, its plan writing that model's asset with the tile's query, the tile drawn from the served file; the tile of the 40×20 asset `Uniform` in 40×40 is 40×40, transparent above and below the asset; an address with a tile that names no stretch, a size of 0 or over 4096, or values out of their canonical order is not found.

### MEDIA-37: A viewbox whose child shows the model's values keeps the plan, and the browser scales the child

*Precedent: Avalonia's `Viewbox` measures its child with unbounded room and scales it by `Stretch.CalculateScaling(finalSize, desiredSize, StretchDirection)`, its own bounds the scaled child's size within the slot, aligned by its alignment (`Layoutable.ArrangeCore`), and the child drawn from the box's corner where it overflows; on the web the size of text and of bound widths is only known once laid out, so the fit is computed client-side from the child's laid-out size, as `ResizeObserver`-driven fit libraries (fitty, react-textfit) do.*

- **Given** viewboxes whose child shows a bound width of the model (a bar of `{Binding Level}` beside a fixed square), with `Stretch` `Uniform` (the default), `Fill`, `UniformToFill` clipped, no size given, `StretchDirection="DownOnly"` aligned left and `Stretch="None"`, one whose child is a `TextBlock` bound to the model's name, and a viewbox whose child is a `Border` of a fixed size whose `Background` is bound
- **When** the page is compiled, and its plan renders models of different lengths and names, laid out in Chromium with the framework's fit module
- **Then** the page is planned and its plan writes for every model what Avalonia's render writes: the child at its own size in a box marked with its stretch, direction, the axes it is given and its alignment (`data-aioros-fit="u b wh 0.5 0.5"`); the browser scales it as Avalonia does, each model's render matching the desktop render within 1 % of its pixels; the fixed-size border still writes the view box of its size (`0 0 20 10`) and the model's color.

### MEDIA-39: An image brush that shows a part of its bitmap draws it as Avalonia does

*Precedent: Avalonia's `TileBrushCalculator` scales the bitmap by its `Stretch` from the source's size (`SourceRect.ToPixels(imageSize)`), moves it by minus the source's corner and clips it to the destination only, so the bitmap around the source shows where the source leaves room (`CalculateIntermediateTransform`); shapes already draw it so in their SVG pattern. CSS cannot cut a background image, so the tile is served drawn, as MEDIA-38's tiles are.*

- **Given** 60×60 borders whose backgrounds are a 40×20 asset's `ImageBrush` (its left half red, its right half blue) showing a part of it: its left square (`SourceRect="0,0,20,20"`) stretched `Fill`, its middle square (`10,0,20,20`) `Uniform`, its right half as a relative source (`50%,0%,50%,100%`) `None`, its left square `UniformToFill` in a 40×40 destination at 10,10, and its middle square `Fill` tiled in a 20×20 destination, over a white page, and a border whose image brush source is bound with a source, shown for models naming two assets
- **When** the page is rendered and laid out in Chromium
- **Then** each background is the asset's address with the tile's query naming the source (`?t=60x60&s=f&a=cc&r=a0,0,20,20`, `&r=r0.5,0,0.5,1` for the relative one), the whole box's tile at the box's corner and a smaller destination's tile placed as MEDIA-38 places it, and the web's pixels are the desktop render's: at most 3% of the sampled pixels differ; the bound border is planned, its plan writing that model's asset with the source in its query; the 40×40 tile of the left square stretched `Fill` is red throughout; an address whose source has no size, names no unit, or comes with `Fill` without a source is not found.

### MEDIA-40: A viewbox without a length is placed as Avalonia places it in every parent

*Precedent: Avalonia measures a viewbox with the room its parent gives it, unbounded along a stack panel's orientation, in a canvas, a viewbox, a scrolling presenter and a grid's automatic tracks (their `MeasureOverride`s), and `Layoutable.ArrangeCore` gives it the scaled child's size within its slot, centered where it is stretched and placed by its alignment otherwise.*

- **Given** viewboxes with neither `Width` nor `Height` whose child shows a bound width of the model, in a grid's star and automatic columns, in a horizontal stack panel stretched and aligned to the top, in a wrap panel, in a canvas, docked left and filling a dock panel aligned right, and in a border aligned left
- **When** the page is compiled, and its plan renders models of different lengths, laid out in Chromium with the framework's fit module
- **Then** the page is planned, each viewbox marked with how each axis gets its room (`f` unbounded, `r` its stretched slot, `a` its slot measured, `g` its own length: `data-aioros-fit="u b f r 0.5 0.5"` in the automatic column, `"u b a f 0.5 0.5"` in the wrap panel), and each model's render matches the desktop render within 1 % of its pixels.

### MEDIA-41: An image brush in a box without a length is drawn at the size layout gives

*Precedent: Avalonia's tile brush works out a relative destination and the tile from the box it fills (`RelativeRect.ToPixels(targetSize)` in `TileBrushCalculator`), a size a box without a length of its own only has once laid out; the web learns it the same way, from layout, as `ResizeObserver`-driven responsive images (`sizes="auto"`) do.*

- **Given** borders without a width or a height of their own, sized by the star cells of a grid, whose backgrounds are a 40×20 asset's `ImageBrush` showing a part of it (`SourceRect` in pixels stretched `Fill` and `Uniform`, a relative `SourceRect` unstretched), stretched `Uniform` into a relative destination, tiled and flipped (`FlipX`) in a relative destination, and tiled with a source and an `Opacity` in a relative destination, and a border without a length whose image brush source is bound with a relative source, shown for models naming two assets
- **When** the page is rendered and laid out in Chromium with the framework's tile module and its image addresses served
- **Then** each box is marked with its destination, whether it tiles, the variant and the tile's stretch, alignment and source (`data-aioros-tile="r0,0,1,1 0 - s=f&a=cc&r=a0,0,20,20"`, `"r0,0,0.5,0.5 1 o=0.5 s=f&a=cc&r=a10,0,20,20"`), the module sets each background to the served tile of the destination's laid-out size, and the web's pixels are the desktop render's: at most 3 % of the sampled pixels differ; the bound box is planned and carries the mark for every model.

### MEDIA-42: An unstretched viewbox is placed without the script

*Precedent: an unstretched viewbox scales its child by 1 (`Stretch.None` in `CalculateScaling`), so only its place depends on the child's size, which CSS flex alignment gives with `safe` keeping an overflowing child at the start, as Avalonia arranges it from its origin.*

- **Given** unstretched viewboxes whose child shows a bound width of the model: without a length in a stack panel, with a height aligned right and bottom, with a width and a height smaller than some models' child and clipped, and aligned right and top in a grid's star column
- **When** the page is compiled, and its plan renders models of different lengths, laid out in Chromium without the framework's script
- **Then** the page is planned, no viewbox carries the fit module's mark, and each model's render matches the desktop render within 1 % of its pixels.

### MEDIA-46: A stretched shape as wide as its slot keeps its height

*Precedent: Avalonia's `Shape.CalculateSizeAndTransform` scales a stretched geometry on each axis by the room it is given: `Fill` stretches each axis on its own, taking the geometry's own height when the height has no bound, and only `Uniform` and `UniformToFill` scale one axis by the other; a geometry with no extent on an axis is scaled to nothing there.*

- **Given** a 223 px wide `StackPanel` holding, between two texts, a `Polyline` with `Height="34"` and `Stretch="Fill"` (Mission Control's sparkline), a flat `Polyline` of the same height whose points all lie at 0, a `Path` with `Height="30"` and `Stretch="Fill"`, the same path with `Stretch="Uniform"`, and a `Line` with `Height="20"` and `Stretch="Fill"`
- **When** the page is rendered and laid out in Chromium
- **Then** each shape is as wide as the panel and as tall as its `Height` (`width:100%`, no `height:auto`), the flat polyline draws its line at its top with a view box of one unit high instead of none, the text after them sits where Avalonia lays it out, and the web's pixels are the desktop render's: at most 3% of the sampled pixels differ.

### MEDIA-47: An image with a height that fills or covers spans its slot's width

*Precedent: Avalonia's `Image.MeasureOverride` sizes the bitmap by `Stretch.CalculateSize` over the room it is given: `Fill` scales each axis to its room and `UniformToFill` by the larger scale, clipped to the room, so an image with only a height takes its slot's whole width when the slot has one; `Uniform` keeps the bitmap's ratio, and a row gives no width to fill.*

- **Given** a 300×200 panel holding a 40×20 asset's `Image` with `Stretch="Fill"`, `Height="80"` and `VerticalAlignment="Bottom"` (Skies' mountain ridges), one with `Stretch="UniformToFill"` and `Height="60"` at the top, a 300 px column holding one with `Stretch="Fill"`, `Height="30"` and a margin of 10 on each side, and a row holding one with `Stretch="Fill"` and `Height="30"`, over a white page
- **When** the page is rendered and laid out in Chromium
- **Then** the images in the panel and the column are as wide as their slot, the one with the margin 20 px narrower, the `Uniform` one fitted to its height in the middle of its slot, and the one in the row keeps the bitmap's ratio, the only slot sized by it (`aspect-ratio:var(--iw)/var(--ih)`, MEDIA-292); the web's pixels are the desktop render's: at most 3% of the sampled pixels differ.

## Effects and masks

### MEDIA-43: Blur and drop shadow effects are CSS filters drawn as Skia draws them

*Precedent: Avalonia's Skia renderer draws a `BlurEffect` as `SKImageFilter.CreateBlur` and a `DropShadowEffect` (and `DropShadowDirectionEffect`, whose direction and depth give its offsets) as `SKImageFilter.CreateDropShadow` with the color's alpha times the effect's opacity, both with a sigma of `0.288675 × radius + 0.5` (`DrawingContextImpl.SkBlurRadiusToSigma`); CSS's `blur()` takes that sigma as its standard deviation and `drop-shadow()` a blur radius of twice it (Filter Effects Level 1).*

- **Given** 60×60 boxes over a white page with a `BlurEffect` of radius 10, a `DropShadowEffect` offset by 6,8 with a blur radius of 10, a black color and an opacity of 0.8, a `DropShadowDirectionEffect` of depth 8 at 315° with a blur radius of 4, and a blur of radius 0
- **When** the page is rendered and laid out in Chromium
- **Then** the boxes are written `filter:blur(3.387px)`, `filter:drop-shadow(6px 8px 6.774px rgba(0,0,0,0.8))` and the direction's offsets as `drop-shadow(5.657px -5.657px 3.309px #000000)`, the blur of radius 0 has no filter, and the web's pixels are the desktop render's: at most 3% of the sampled pixels differ.

### MEDIA-44: An opacity mask is a CSS mask placed as Avalonia places the brush

*Precedent: Avalonia pushes a visual's `OpacityMask` over its bounds and keeps the alpha of the brush's pixels (`DrawingContext.PushOpacityMask`); CSS's `mask` with an image keeps its alpha (`mask-mode: match-source`), and takes the same layers as `background`, so a gradient is the CSS gradient Avalonia's backgrounds are written with and an image brush its placed image.*

- **Given** 60×60 boxes over a white page masked by a vertical `LinearGradientBrush` from black to transparent, by a horizontal gradient whose stops are half transparent, by a `RadialGradientBrush`, and by an opaque 40×20 asset's `ImageBrush` stretched `Uniform`, which leaves the box's top and bottom quarters out, and a panel masked by a gradient around two children
- **When** the page is rendered and laid out in Chromium
- **Then** each box is written with `mask:` and the brush's CSS paint (`mask:linear-gradient(180deg,#000000 0%,rgba(255,255,255,0) 100%)`, Avalonia's `Transparent` being transparent white), the panel's mask holds its children, and the web's pixels are the desktop render's: at most 3% of the sampled pixels differ.

### MEDIA-45: A 3D rotation is the projective matrix Avalonia draws

*Precedent: Avalonia's `Rotate3DTransform.Value` composes a translation to its center, the rotations about X, Y and Z, the translation back and a perspective of `-1 / Depth` as a `Matrix4x4`, and keeps its projective 3×3 part (`M11 M12 M14 / M21 M22 M24 / M41 M42 M44`); CSS's `matrix3d()` with that part in its x, y and w rows and columns draws the same projection with its perspective division.*

- **Given** 60×60 boxes over a white page rotated by `Rotate3DTransform` about Y by 50° at a depth of 300, about X by -40° with a center of 30,30,0 at a depth of 200, about all three axes without a depth, in a `TransformGroup` after a `ScaleTransform`, and with a `RenderTransformOrigin` of `0,0`
- **When** the page is rendered and laid out in Chromium
- **Then** each box with a depth is written `transform:matrix3d(…)` with the matrix's perspective terms in its fourth column (`matrix3d(0.643,0,0,0.002553,…)` for the first), the rotation without a depth, an affine projection, and a 2D transform stay `matrix(…)`, and the web's pixels are the desktop render's: at most 3% of the sampled pixels differ.

## Model-given drawings

### MEDIA-48: Gradient stops the model colors follow it

- **Given** a list's items each a rounded `Border` whose `LinearGradientBrush` stops take their colors from the item through a converter (`Color="{Binding From, Converter={StaticResource Hex}}"`, Neon's cards), and an `Ellipse` filled by a `RadialGradientBrush` whose stops take the model's accent with an alpha the converter's parameter gives (Aurora's glow)
- **When** the page is compiled for one model and rendered for another, also from the plans file
- **Then**
  - The plan is reusable and writes, byte for byte, what Avalonia's render of each model writes: a box's gradient in its inline style with a slot for each bound stop's color, an SVG gradient's bound stops as `stop-color` slots holding their alpha.
  - The second model's page matches its desktop render within 3% of its pixels.
- **Given** a bound stop in a gradient whose offsets are bound, whose spread repeats or reflects, or whose brush has an opacity
- **Then** the plan is not reusable, and its failure names `GradientStop.Color`.

*Precedent: Avalonia's `GradientStop` is an `AvaloniaObject` a binding colors like any brush; CSS gradients and SVG `<stop>` take any color, with alpha in `stop-color` (SVG 2).*

### MEDIA-49: Geometries the model gives follow it

- **Given** a bound `Polyline.Points`, unstretched and stretched to fill a 34 px row (Mission Control's sparklines), a bound `Path.Data` stretched uniformly in 22 px and unstretched (Neon's glyphs), and both in a list's item template beside a `Path.Data` converted from the item (Chess's pieces take their geometry from their kind), outside a canvas of shapes
- **When** the page is compiled for one model and rendered for another, also from the plans file
- **Then**
  - The plan is reusable and writes what Avalonia's render of each model writes: the `<svg>`'s size and view box computed from each value's bounds as `Shape.CalculateSizeAndTransform` sizes the shape (from the origin without a stretch, the bounds themselves with one), the points as a `<polyline>`, the path data written from the markup Avalonia parses or the geometry the converter gives, with its fill rule.
  - The second model's page matches its desktop render within 3% of its pixels.
- **Given** a bound geometry whose fill or stroke is a gradient at an angle across its box or an image (a gradient written without the geometry follows it, MEDIA-56)
- **Then** the plan is not reusable and its failure names the bound property (`Polyline.Points is bound`).

*Precedent: Avalonia's `PathMarkupParser` and `IGeometryContext`, which the SVG path data is written through; SVG's `points` and `d` attributes.*

### MEDIA-50: Shapes the model places in a canvas follow it

- **Given** a canvas holding a dashed `Line` whose `Canvas.Left` is bound (Mission Control's chart cursor), a bound polyline and a placed text
- **When** the page is compiled for one model and rendered for another, also from the plans file
- **Then**
  - The plan is reusable, the line's `<svg>` takes its bound side in its inline style (`left:120px`), and the second model's page matches its desktop render within 3% of its pixels.
- **Given** a `Canvas.Left` bound on a control no canvas places
- **Then** the plan is not reusable and its failure names the attached property by its owner and the control it is set on: `Canvas.Left on a Border is bound`.

### MEDIA-51: Shapes the model shows in a drawing follow it

- **Given** a list's item template drawing a `Canvas` of shapes, two paths each shown by a bound `IsVisible` (`{Binding On}`, `{Binding !On}`, Skies' weather glyphs) beside a constant ellipse
- **When** the page is compiled for one model and rendered for another whose items show the other path, also from the plans file
- **Then**
  - The plan is reusable: the drawing's area is computed with the bound shapes shown for every model, and each bound shape is written inside a condition, so each item draws the path its value shows.
  - The second model's page matches its desktop render within 3% of its pixels.

*Precedent: ENGINE-03, a bound visibility as a condition around the control; found in Skies, whose self-check failed at the first glyph.*

### MEDIA-52: A viewbox in a stacked grid is scaled by its width

*Precedent: Avalonia's `StackPanel` measures its children with an infinite height, and `Viewbox.MeasureOverride` then scales its child by the width alone (`MediaExtensions.CalculateScaling` with an unbounded axis), so a stage in a star row of a grid that stacks as a column keeps its proportions; `a:Web.StackBelow` stacks the grid's cells as such a column below its width (`grid-template-rows:none`), where its star rows have no height of their own (Aurora's phone layout, whose cover stage collapsed to 12 px).*

- **Given** a grid of two columns stacked below 1000 px (`a:Web.StackBelow="1000"`) whose first cell is a grid of `Auto,*,Auto` rows holding a title, a `Viewbox` with `StretchDirection="DownOnly"` around a 1040 × 520 stage that shows the model's values, and a caption, its second a box 80 px high
- **When** the plan is rendered for three models and laid out in Chromium at 390 px and at 1200 px with the framework's fit module
- **Then** the viewbox's fit mark names the room its height gets below the breakpoint (`data-aioros-fit="u d r r 0.5 0.5 1000 f"`): none, so at 390 px the stage is scaled by the width (0.375) and the viewbox is as high as the scaled stage, the stacked cells taking their own heights from the top as a stack's children do (`align-content:start`); the web's pixels at 390 px are the desktop render's of the same cells in a vertical `StackPanel`, and at 1200 px the desktop render's of the grid itself: at most 1% of the sampled pixels differ.

### MEDIA-53: Paints the model gives shapes drawn as SVG follow it

*Precedent: found in Atelier, Prism and Pulse, whose shaded faces (`Polygon` items in a `Canvas` panel with bound `Points`, `Fill` and `Stroke`), color swatches and avatars (`Ellipse.Fill` through a converter) sent each page to the engine; Avalonia draws a solid brush the same whatever the geometry, so its color alone is the SVG paint (`fill`, `stroke`) as the engine writes it.*

- **Given** an `ItemsControl` with a `Canvas` panel whose items are `Polygon`s with bound `Points`, `Fill` (a color text) and `Stroke`, a `Canvas` holding a `Polygon` of constant points and an `Ellipse` whose fills are bound through a converter to a brush, and an `Ellipse` drawn as a box whose fill is bound through that converter
- **When** the page is compiled for one model and rendered for another, also from the plans file
- **Then** the plan is reusable and writes each paint as a slot (`fill="#00aa00"`, `stroke="#00aa00"`, `none` for no brush), the same HTML as a page compiled with that model, and the second model's page matches its desktop render within 3% of its pixels; a gradient written without the geometry is followed too (MEDIA-56), and a bound paint whose brush depends on the geometry keeps failing the plan with its property named (ENGINE-509).

### MEDIA-54: Effects on shapes a canvas draws are SVG filters

*Precedent: found in Atelier, whose soft floor shadow (`Polygon` with a `BlurEffect` of radius 26 in a `Canvas`) was a hard black polygon; a canvas of shapes is one `<svg>`, whose elements take an SVG `filter` (Filter Effects Level 1's `feGaussianBlur` and `feDropShadow`) with the deviation MEDIA-43 gives the CSS filter of a box, over a region in the shape's own space that holds the whole blur.*

- **Given** a `Canvas` holding a `Polygon` whose points the model gives with a `BlurEffect` of radius 26, a `Rectangle` with a `DropShadowEffect`, and an `Ellipse` with no effect
- **When** the page is compiled for one model and rendered for another, also from the plans file, and laid out in Chromium
- **Then** the plan is reusable and the polygon is written `filter="url(#vf…)"` referring to a `<filter>` of `<feGaussianBlur stdDeviation="8.006"/>` in sRGB, the rectangle to one of `<feDropShadow>`, the ellipse with none, the same HTML as a page compiled with that model, and the second model's page matches its desktop render within 3% of its pixels.

### MEDIA-55: A shrinking viewbox in a centered stack keeps its child's size

*Precedent: found in Neon, whose `Viewbox StretchDirection="DownOnly"` headline in a centered hero stack was drawn at the width of the sub line under it. Avalonia measures the stack's children with the stack's room, so the viewbox, which only shrinks, keeps its child's size where it fits and the stack is as wide as the headline; a box whose width is a percentage of a stack sized by its content contributes no width to it (CSS Sizing 3, cyclic percentages), where its own width capped by its room (`max-width:100%`) does.*

- **Given** a `StackPanel` centered in the page holding a `Viewbox` with `StretchDirection="DownOnly"` around a 48 px headline, and a narrower 14 px text under it
- **When** the page is laid out in Chromium 600 px wide, and 300 px wide
- **Then** at 600 px the web's pixels are the desktop render's, at most 3% of them differing, the viewbox written at its child's width (`width:…px;max-width:100%`); at 300 px, narrower than the headline, the viewbox shrinks to the page's 300 px.

### MEDIA-56: Gradients the model gives shapes in a list follow it without their geometry

*Precedent: found in Atelier, whose turntable faces are `Polygon`s in an items control with a `Canvas` panel, each filled by the model with an `ImmutableLinearGradientBrush` (its knit's stripes, from 0,0 to 3,3 in absolute units, `GradientSpreadMethod.Repeat`). Skia places a gradient's absolute points in the geometry's own coordinates, SVG's `gradientUnits="userSpaceOnUse"`, and its relative points on the geometry's bounds, as `objectBoundingBox` does; the box's scale keeps a linear gradient along one axis and a radial one with equal relative radii where Skia draws them, while one at an angle tilts. So each model's gradient is a definition beside its shape and a reference to it, with no geometry to compute, and a brush that needs the geometry is a plan miss naming it, as Next.js bails out of a static render on what it could not know.*

- **Given** an items control with a `Canvas` panel whose items are `Polygon`s with bound `Points` and `Fill`, one model giving an item a repeating gradient in absolute units and another a solid brush, the other model a radial gradient in relative units, and a `Polygon` with bound points and a constant vertical relative gradient
- **When** the page is compiled for one model and rendered for both, also from the plans file
- **Then** the plan is reusable and writes each gradient as `fill="url(#vb…)"` with its `<defs><linearGradient gradientUnits="userSpaceOnUse" … spreadMethod="repeat">` (or `<radialGradient>`) beside the shape and the solid one as its color, the same HTML as a page compiled with that model, and each model's page matches its desktop render within 3% of its pixels.
- **Given** the list's model giving its second item a gradient at an angle across its box
- **When** the page is compiled
- **Then** the plan is not reusable and its failure says the shape's fill is a brush whose SVG paint depends on the shape's geometry, naming the kinds, not only where the bytes part.

## Right-to-left flow

### MEDIA-57: Images and drawings mirror in right-to-left flow

- **Given** an `Image`, a `Path`, a `PathIcon` and a `TextBlock` inside a panel with `FlowDirection="RightToLeft"`, and the same image and path left to right, open in Chromium
- **When** the page is shown
- **Then** the right-to-left image, path and icon are mirrored (`scale: -1 1`), the text and the left-to-right image and path are not, as Avalonia mirrors every visual of a right-to-left subtree but its text.

*Precedent: Avalonia's `Visual.HasMirrorTransform`, set where a visual's flow direction differs from its parent's unless it bypasses the flow policies (`TextBlock`, `TextPresenter`); CSS's `:dir()`, which follows the inherited `dir` of the element; found in the lab's Babel, whose arrows and photos stayed unmirrored in Arabic.*

## Images in lists

### MEDIA-58: An image bound through a converter is planned in a list that is empty at warm-up

- **Given** an `ItemsControl` bound to a basket's lines, each an `Image` whose `Source` a converter makes a bitmap from the line's asset name, compiled while the basket is empty, and the converter failing on the stand-in item the plan learns the template from
- **When** the plan is compiled and filled for the empty basket and for one holding two lines
- **Then** the plan is reusable, and it writes for each basket what the engine writes for it: nothing for the empty one, and an `<img>` with each line's address for the other.

*Precedent: MEDIA-36, a source bound to a bitmap through a converter is planned; found in the lab's Catalog, whose empty basket kept its page off the plan with "Image.Source is bound to a value that is not a bitmap".*

## Lab drawings

### MEDIA-59: A drawing image is written as its vector drawing

*Precedent: a `DrawingImage` is vector, drawn by Avalonia from its `Drawing` at the image's size; an inline `<svg>` data address draws it the same in an `<img>`, as icon sets ship SVG; found in the lab's Mise, whose icons and dish illustrations were missing on the web.*

- **Given** an `Image` 30 px square whose `Source` is a `DrawingImage` of a red ellipse geometry
- **When** it is rendered
- **Then** it is an `<img>` whose source is an SVG data address holding the ellipse as a red path, translated so the drawing's bounds start at its corner.

### MEDIA-60: A cropped bitmap is served cropped

*Precedent: Avalonia's `CroppedBitmap` draws the `SourceRect` of its source; the framework's image address already serves a resized variant of an app's bitmap, so the crop is one more variant (`c=x,y,w,h`), applied before the resize; found in the lab's Darkroom, whose photo and crop thumbnails were missing.*

- **Given** an `Image` whose `Source` is a `CroppedBitmap` of an app's 40×20 asset with `SourceRect="10,5,20,10"`
- **When** it is rendered and its address is read
- **Then** its `<img>` address carries `c=10,5,20,10` and the served image is the 20×10 region of the asset.

### MEDIA-61: A source a converter makes into a drawing is learned for each value

*Precedent: MEDIA-36 plans a source bound to a bitmap through a converter; a drawing the converter looks up by the model's value is learned the same, once for each value the plan meets, as LearnedValues learns other converted values; found in the lab's Mise, whose dish illustrations kept its page off the plan.*

- **Given** an `ItemsControl` of dishes whose `Image.Source` binds the dish's art name through a converter that returns a `DrawingImage` for "sun" and "leaf"
- **When** the page is compiled for dishes of both arts and rendered for another order of them
- **Then** the plan is reusable and writes what the engine writes for it; a source bound to a drawing without a converter fails the plan with `Image.Source is bound to a value that is not a bitmap, without a converter from a value the plan can learn it by`.

### MEDIA-257: An arc whose angle the model gives keeps the plan

*Precedent: Avalonia's `Arc` builds its geometry from `StartAngle`, `SweepAngle`, its laid-out size and its stroke thickness (`Arc.CreateDefiningGeometry`: a whole ring is an ellipse, a zero sweep an empty geometry, any other one clockwise arc from the lesser angle to the greater, which its Skia backend draws with `SKPath.ArcTo`), so its element is a function of the bound angle, as a bound polyline's points are; found in the lab's Tidewater, whose tide ring and four gauges kept its page on the engine and answered a station click 0.6 s later than the desktop.*

- **Given** a 120 px arc with a 12 px stroke starting at -90° whose `SweepAngle` the model binds, a 60×40 arc sweeping 200° whose `StartAngle` the model binds, an arc in an 88 px grid with a round cap whose sweep the model binds, and a 204 px arc with a 14 px round-capped stroke whose linear gradient runs from its box's corner to the opposite one (Tidewater's tide ring), whose sweep the model binds
- **When** the page is compiled for a 120° sweep and written by its plan, and by its plan read back from a plans file, for sweeps of 0°, 270° from 10°, 360°, -45° and 200.5°
- **Then** the plan is reusable and writes, for each, what Avalonia's geometry gives: an empty path for 0°, an ellipse inset by half the stroke for 360°, the clockwise arc's Skia path otherwise; the gradient's points move with the geometry's bounds, widened by half the stroke, as Skia lays a stroke's relative gradient.

### MEDIA-258: A polyline whose points a converter gives keeps the plan

*Precedent: the plan already converts a bound value through the app's converter for each model (`BoundConverters`) and draws bound points for any value; a point list a converter gives is drawn as bound points are; found in the lab's Waypoint, whose routes parse their points from the model's text and kept its page off the plan.*

- **Given** an `ItemsControl` of routes on a canvas whose item template's `Polyline.Points` binds the route's text through a converter that parses it into points
- **When** the page is compiled and written by its plan, and by its plan read back from a plans file, for two routes, an empty route and no routes
- **Then** the plan is reusable and writes what the engine writes for each.

### MEDIA-259: A geometry the plan learns through a converter keeps its gradient fill

*Precedent: the plan learns a geometry a converter gives per value (`LearnedValues`, Ursa's menu icons), so the page's own render must write it as the constant geometry the plan writes, not as a geometry slot (`BoundGeometry`); found in the lab's Tidewater, whose tide chart parses its area from the model's text and fills it with a vertical gradient.*

- **Given** a canvas in a `Viewbox` whose `Path.Data` binds the model's text through a converter that parses a geometry, filled with a vertical linear gradient relative to the shape, the same geometry stroked with round caps and no fill, beside an ellipse the model places
- **When** the page is compiled and written by its plan, and by its plan read back from a plans file, for two models with the same text and different places
- **Then** the plan is reusable and writes both paths as the engine writes them: the engine writes a geometry a converter gives as the constant geometry the plan learns, the gradient laid on its bounds and no fill rule on the unfilled path.

### MEDIA-62: A visual brush paints its visual

*Precedent: Avalonia's `VisualBrush` renders its `Visual` and tiles it as a tile brush (`TileMode`, `DestinationRect`, `Stretch`); the visual rendered into a bitmap and placed as an image brush is (`background-image`, `background-size`, `background-repeat`) paints the same; found in the lab's Pulsar, whose oscilloscope grid and waveform were missing.*

- **Given** a border 600×150 whose background is a `VisualBrush` with `TileMode="Tile"`, `DestinationRect="0,0,240,150"` and `Stretch="None"` of a 240×150 canvas holding a red rectangle from 100 to 140 px across
- **When** it is laid out in Chromium
- **Then** its background is an image of the rendered canvas, 240×150 and repeated (`0px 0px/240px 150px repeat`), so the rectangle is red at 120, 360 and 590 px across.

### MEDIA-63: A clip geometry clips

*Precedent: Avalonia's `Visual.Clip` clips a control to a geometry in its own coordinates; CSS's `clip-path` takes `ellipse()` and `path()` in the element's box the same; found in the lab's Haven (round avatars, `EllipseGeometry`) and Darkroom (a before/after split, a `MultiBinding` of the split and the frame's bounds).*

- **Given** a border with `Clip` an `EllipseGeometry` of center 40,40 and radius 40, a border with `Clip` the path `M0,0 L80,0 L40,80 Z`, and a 200 px border whose `Clip` a `MultiBinding` of the model's split and width builds through a multi-value converter
- **When** the page is compiled and rendered for another model
- **Then** the first carries `clip-path:ellipse(40px 40px at 40px 40px)`, the second `clip-path:path(evenodd,'M0 0L80 0L40 80L0 0Z')`, and the third's inline style the clip the converter builds for each render's values (`clip-path:path('M50 0L200 0L200 100L50 100L50 0Z')` for a split at 25), the plan reusable.

### MEDIA-64: An opacity mask fades a shape in a canvas

*Precedent: Avalonia's `OpacityMask` multiplies a visual by its brush's alpha; an SVG `<mask>` of `mask-type:alpha` filled with the brush does the same; found in the lab's Reef, whose light rays ended in a hard edge on the web.*

- **Given** a canvas holding a polygon whose `OpacityMask` is a vertical gradient from black to transparent
- **When** it is rendered
- **Then** the polygon carries a `mask` whose definition is a `mask-type:alpha` mask over the polygon's box, filled with the gradient.

### MEDIA-65: A control whose render fails is drawn empty and reported

*Precedent: Avalonia's renderer lets a `Render` exception reach the dispatcher; on the web one failing drawing would cost every request of the page a 500, so the drawing is written empty at its size and the failure is warned, as React's error boundaries keep the rest of a tree; found in the lab's Vital, whose heart chart threw at a size it was never drawn at on the desktop.*

- **Given** a page holding a text and a control whose `Render` throws
- **When** it is rendered
- **Then** the page is written with the text, the control is an empty `<svg>` at its size, and the plan warns `Fragile.Render threw InvalidOperationException (…), so the web draws it empty at its size`.

### MEDIA-66: A blur's bound radius is followed

*Precedent: a `BlurEffect` is a CSS `blur()` of Skia's deviation (MEDIA effects); its radius bound to the model is a slot of a custom property the filter reads, as a bound opacity is; found in the lab's Darkroom, whose blur slider kept the page off the plan.*

- **Given** a border whose `Effect` is a `BlurEffect` with `Radius` bound to the model
- **When** the page is compiled for a radius of 4 and rendered for one of 10
- **Then** the plan is reusable, the border's class reads `filter:blur(var(--aioros-blur))`, its inline style sets `--aioros-blur` to the deviation of 10, and the plan writes what the engine writes.

## Lab renders, fourth batch

### MEDIA-127: An unsized dashed ellipse is drawn with its marching dashes

*Precedent: Avalonia's `Ellipse` with no size of its own takes the size its cell arranges it at (`Shape.MeasureOverride` of an `Ellipse` is its `DefiningGeometry` over its final bounds), and its dashes are its pen's `DashStyle`, scaled by the stroke thickness; SVG's `stroke-dasharray` and the inherited `stroke-dashoffset` draw the same dashes. Found in the lab's Tidewater, whose 240 px tide ring, dashed and animated, was a plain bordered box with no dashes.*

- **Given** an `Ellipse` with no size in a 240 × 240 `Grid`, a 2 px stroke dashed `0.5,6` with round caps, and a style animation of its `StrokeDashOffset` from 0 to 65 over 9 s
- **When** the page is rendered
- **Then** it is a 240 × 240 `<svg>` holding an `<ellipse>` centred at 120,120 with radii 119, `stroke-dasharray="1 12"`, and the svg runs the animation (`9000ms`) whose keyframes take `stroke-dashoffset` from `0px` to `130px`, the dashes marching as on the desktop.

### MEDIA-128: A rectangle as thin as its stroke is drawn as its line

*Precedent: Avalonia draws a `Rectangle` whose height is its stroke thickness as the stroke of a rectangle of no height, a line (Skia strokes a degenerate rectangle's outline); SVG's `<rect>` with a zero height is not rendered at all (SVG 2, 10.2 "A computed value of zero for either dimension disables rendering"), where a path of the same outline is stroked. Found in the lab's Tidewater, whose 3 px dashed tide marks vanished.*

- **Given** a dashed `Rectangle` 18 px wide and 3 px high with a 3 px stroke
- **When** the page is rendered
- **Then** it is drawn as the closed path of its outline, `<path d="M1.5 1.5H16.5V1.5H1.5Z"` with its stroke and its dashes (`stroke-dasharray="3.6 2.4"`), and no `<rect>`.

### MEDIA-129: A gradient a converter gives is the bound background

*Precedent: Avalonia paints a `Border.Background` with whatever brush its binding's converter returns, a `LinearGradientBrush` as well as a solid colour (`Border.Render`); CSS's `background` takes the gradient as `linear-gradient`. Found in the lab's Wavelength, whose episode tiles, coloured by a converter of each episode, were transparent.*

- **Given** an items control whose item template is a 40 × 40 `Border` whose `Background` is bound to the item through a converter returning a diagonal red-to-blue gradient for one item and red-to-green for the other
- **When** the page is rendered with its model
- **Then** each border's inline style is its own gradient, `background:linear-gradient(135deg,#ff0000 0%,#0000ff 100%)` and `background:linear-gradient(135deg,#ff0000 0%,#008000 100%)`, laid out at the border's size.

### MEDIA-130: A border that clips to its bounds clips its shadow

*Precedent: Avalonia's `ClipToBounds` clips everything a visual draws to its bounds, its own `BoxShadow` included (the clip is pushed before `Border.Render` draws the shadow); CSS's `overflow:hidden` clips a box's children but never its own `box-shadow`, which `clip-path:inset(0 round …)` does. Found in the lab's Wavelength, whose clipped cover art cast a shadow the desktop does not draw.*

- **Given** a 100 × 100 `Border` with a 24 px corner radius, a `BoxShadow` and `ClipToBounds="True"`, and the same border without the clip
- **When** the page is rendered
- **Then** the first border's class has `overflow:clip;clip-path:inset(0 round 24px 24px 24px 24px);`, so its shadow is not drawn, and the second has no `clip-path`.

### MEDIA-131: An image sampled without interpolation is pixelated

*Precedent: Avalonia's `RenderOptions.BitmapInterpolationMode`, inherited from an ancestor's render options, set to `None` draws a scaled bitmap with nearest-neighbour sampling (`RenderOptions.GetBitmapInterpolationMode`); CSS's `image-rendering:pixelated` asks the browser for the same. Found in the lab's Atrium, whose pixel-art sprites were blurred.*

- **Given** a 216 × 216 `Image` of a 2 × 2 bitmap inside a `Border` whose `BitmapInterpolationMode` is `None`, and the same image outside it
- **When** the page is rendered
- **Then** the first image's class has `image-rendering:pixelated;` and the second has no `image-rendering`.

### MEDIA-132: A viewbox takes the size its model binds

*Precedent: Avalonia's `Viewbox` is measured at its own `Width` and `Height`, bound or not (`Layoutable.MeasureCore`), and scales its child into that box. Found in the lab's Waypoint, whose map, a `Viewbox` whose size follows the zoom, kept its child's natural 1200 × 800 size.*

- **Given** a `Viewbox` whose `Width` and `Height` are bound to the model's 300 and 200, holding a 1200 × 800 canvas
- **When** the page is rendered with its model
- **Then** its box carries the bound size in its inline style, `style="height:200px;width:300px"`, and is fitted in the browser into both lengths (`data-aioros-fit="u b g g 0.5 0.5"`, MEDIA-289), where the plan writes each model's size.

### MEDIA-133: Connectors bound to the bounds of other controls are drawn

*Precedent: Avalonia updates a binding to `#Name.Bounds` as layout arranges the named control, so a `MultiBinding` of two controls' bounds through an `IMultiValueConverter` gives a polyline its points once the page is laid out (ENGINE-588 leaves such a page to the engine, whose render must then lay the page out). Found in the lab's Kinship, whose pedigree's eight connector lines were missing.*

- **Given** a 400 × 300 `Grid` holding a `Canvas` with a `Polyline` whose `Points` is a `MultiBinding` of `#Parent.Bounds` and `#Child.Bounds` through a converter that joins the bottom centre of the first to the top centre of the second with an elbow, and the two 80 × 40 borders, one at the top left and one at the bottom right with a 20 px margin
- **When** the page is rendered
- **Then** the canvas draws a 400 × 300 `<svg>` holding `<polyline points="60,60 60,150 340,150 340,240"` with its 2 px black stroke.

### MEDIA-134: A geometry's own transform is applied once

*Precedent: Avalonia's `Geometry.Transform` is applied by the geometry's platform implementation (`Geometry.PlatformImpl` wraps it in a `TransformedGeometryImpl`), so its path, and the bounds a `Path` is laid out with, are already transformed. Found in the lab's Strata, whose contour lines, a `StreamGeometry` scaled ten times, were scaled a hundred times on the web.*

- **Given** a `Path` in a 1000 × 600 `Panel` whose `Data` is bound to a `StreamGeometry` from 10,10 to 90,50 whose `Transform` scales it ten times
- **When** the page is rendered with its model
- **Then** the path is `<path d="M100 100L900 500"`, scaled once.

### MEDIA-135: An unstretched path in a panel is drawn at its own coordinates

*Precedent: Avalonia draws a shape whose `Stretch` is `None` at its geometry's coordinates whatever slot its panel arranges it in (`Shape.CalculateSizeAndTransform` leaves the transform the identity); an `<svg>` whose box grows in a flex column scales and centres its view box. Found in the lab's Strata, whose summit tints sat up to 182 px below their peaks, and in Conductor, whose connectors missed their ports.*

- **Given** a 960 × 600 `Panel` holding an items control whose items panel is a `Panel` and whose item is a `Path` with no size filled by an `EllipseGeometry` whose centre and radii the item binds
- **When** the page is rendered with its model
- **Then** the path's `<svg>` has `flex:0 0 auto;` in its class, so its box keeps the geometry's size and the drawing stays at its coordinates.

### MEDIA-136: A path of its own size views its own box

*Precedent: Avalonia draws a `Path` with a `Width` and `Height` and `Stretch="None"` at its geometry's coordinates inside that box (`Shape.CalculateSizeAndTransform`), so its view is the box from the origin at its own size, not the geometry's bounds. Found in the lab's Forge, whose 24 × 24 icons, viewed at their geometry's 20 × 21 bounds, were stretched unevenly.*

- **Given** a 24 × 24 `Path` with a 2 px blue stroke from 2,3 to 20,21
- **When** the page is rendered
- **Then** it is `<svg width="24" height="24" overflow="visible"`, with no view box, its line where the desktop draws it.

### MEDIA-260: A fitted viewbox keeps the size its model binds

*Precedent: as MEDIA-132, Avalonia measures a `Viewbox` at its own bound `Width` and `Height` (`Layoutable.MeasureCore`); a viewbox whose child reads the model is scaled by the fit module, which must keep the bound size written in its inline style and clear only a height it set itself. Found in the lab's Waypoint, whose harbour map, a viewbox bound to the zoom holding texts and items, was scaled to nothing.*

- **Given** a `Viewbox` whose `Width` and `Height` are bound to the model's 300 and 200, holding a 1200 × 800 canvas with a text bound to the model at (600, 400), and a text below it
- **When** the page is laid out in Chromium with the fit module, beside Avalonia's own layout of it
- **Then** the bound text stands where Avalonia scales it to (150, 100) and the text below the viewbox 200 px down, within 2 px of the desktop's places.

## Lab plan misses

### MEDIA-270: An ellipse the model places is drawn from each model's center and radii

*Precedent: Avalonia's `EllipseGeometry` builds its ellipse from `Center` less and plus `RadiusX` and `RadiusY` when it has no `Rect`, and `Shape.CalculateSizeAndTransform` sizes an unstretched path to its geometry's bounds from the origin; a bound path's data is already drawn from each model's value (`BoundGeometry`), and SVG's `<ellipse>` is what Skia draws for one. Found in the lab's Strata, whose summit tints (`<EllipseGeometry Center="{Binding Center}" RadiusX="{Binding Spread}" RadiusY="{Binding Spread}"/>` in an item template) sent the page to the engine: the plan wrote the compiled summit's `<svg>` size for every summit.*

- **Given** an items control of summits in a `Panel`, each a `Path` with a relative radial gradient fill whose `Data` is an `EllipseGeometry` with its `Center` and both radii bound to the item
- **When** the page is compiled for two summits and rendered for three others, also from the plans file
- **Then** the plan is reusable; the summit at 50,50 with a radius of 30 is `<svg width="80" height="80" viewBox="0 0 80 80"` holding `<ellipse cx="50" cy="50" rx="30" ry="30"`, and the page matches its desktop render within 3% of its pixels.
- **Given** the same ellipse with its `Rect` bound instead
- **Then** the plan is not reusable and its failure names `EllipseGeometry.Rect`.

### MEDIA-271: A render transform a converter gives follows the model

*Precedent: Avalonia's binding runs its converter and sets the `RenderTransform` it returns, a `TransformOperations` or a `Transform`; the plan's `convert` slot runs a rebuildable converter for every render as it does for a plain value (`BoundConverters`), and a bound render transform is written as the matrix Avalonia renders. Found in the lab's Patchwork, whose patches turn by `RenderTransform="{Binding Turn, Converter={StaticResource Turn}}"`.*

- **Given** an items control of patches, each a 40 × 20 panel whose `RenderTransform` is bound to its turn through a converter with no settings that returns `rotate(<turn>deg)` as `TransformOperations`
- **When** the page is compiled for turns of 0 and 90 degrees and rendered for 180, 270 and 45, also from the plans file
- **Then** the plan is reusable, the half-turned patch is written with `transform:matrix(-1,0,0,-1,0,0)`, and the page matches its desktop render within 3% of its pixels.
- **Given** the same transform through a converter with a setting (`Step="2"`), which a plans file cannot rebuild
- **Then** the plan is not reusable and its failure says `Panel.RenderTransform is bound through a converter (ScaledTurns)`.

### MEDIA-272: Connectors overlaid in a panel keep their height

*Precedent: Avalonia draws an unstretched `Path` at its geometry's coordinates whatever slot it is arranged in (`Shape.CalculateSizeAndTransform`, MEDIA-135); an `<svg>` whose flex basis is 0% and that does not grow is laid out 0 px tall in a column, and its view box then draws nothing. Found in the lab's Conductor, whose Bézier connectors (`PathFigure.StartPoint` and `BezierSegment` points bound) vanished from the web's graph.*

- **Given** a 180 × 110 `Panel` holding an items control whose items panel is a `Panel` and whose item is a 4 px `Path` with a `PathGeometry` whose start and Bézier points the item binds
- **When** the page is compiled and rendered for two links
- **Then** the plan is reusable, the first link is `<path d="M20 80C60 80 60 20 100 20"`, and the page matches its desktop render within 3% of its pixels.
- **Given** the same connector drawn with an `ArcSegment` whose `Point` the item binds, which the plan does not follow
- **Then** the plan is not reusable and its failure names the first point it does not follow, `PathFigure.StartPoint is bound, and the plan does not follow it`.

### MEDIA-273: A path whose data the model gives keeps the plan in a canvas of shapes

*Precedent: Avalonia's `Shape.CalculateSizeAndTransform` (`Shapes/Shape.cs`) draws an unstretched path at its geometry's own coordinates, so the data is the only thing that changes per value, as BoundGeometry writes a bound geometry outside a canvas (MEDIA-133). Found in the lab's Trailhead, whose route is two `Path`s bound to the trail's `Route` in a `Canvas` inside a `Viewbox`.*

- **Given** a `Viewbox` around a sized `Canvas` holding two `Path`s whose `Data` the model gives as path markup, one dashed
- **When** the page is compiled and its plan written for two trails
- **Then** the plan is reusable and writes, for each, what Avalonia renders, the canvas's drawing over its own area with the paths' data as slots.

### MEDIA-274: A stroke's relative gradient follows the geometry the model gives

*Precedent: a stroke's relative brush spans the geometry's bounds widened by half the stroke (`ShapePaint`, as Skia paints a pen over the pen's bounds), a box that moves with each geometry. Found in the lab's Kiln, whose firing curve is a `Polyline` with bound points and a vertical gradient stroke.*

- **Given** a polyline whose points the model gives and whose stroke is a vertical `LinearGradientBrush` in relative units, alone in a canvas of shapes, and again beside a `TextBlock` and a `Line` in a canvas of controls
- **When** each page is compiled and its plan written for two curves
- **Then** both plans are reusable and write what Avalonia renders, the gradient in `userSpaceOnUse` at each curve's widened bounds (`x1="-1.5" y1="211.5" x2="-1.5" y2="8.5"` for points from `0,210` to `620,10` stroked 3 px).

## Lab layouts, control batch 1

### MEDIA-275: A horizontal or vertical line is drawn

*Precedent: Avalonia's `Shape.CalculateSizeAndTransform` (`Shapes/Shape.cs`) gives an unstretched shape the geometry's right and bottom as its size, 0 on the side a horizontal or vertical line has none, and `Shape.Render` strokes the pen past that box; SVG renders nothing in a viewport or a view box of zero width or height (SVG 2, the `viewBox` attribute). Found in the lab's Kiln, whose dashed peak line (`StartPoint="0,0" EndPoint="620,0"`) was a 0 px high `<svg>`.*

- **Given** a white 300 × 60 canvas holding a text and a 4 px red `Line` from `0,0` to `300,0` at `Canvas.Top="30"`
- **When** the page is laid out by Avalonia and in Chromium at 320 × 80
- **Then** the pixels on the line and 10 px below it are Avalonia's, and the line's `<svg>` is 300 px wide and takes no height from the layout (1 px tall, its `margin-bottom:-1px`).

### MEDIA-276: A shrinking viewbox in a wrapped card shrinks at a narrow width

*Precedent: Avalonia's `Viewbox.MeasureOverride` measures its child at infinity and scales it by `Stretch.CalculateSize` with its `StretchDirection`, so a `DownOnly` viewbox takes no more than the room its parent gives and never asks its parent for its child's natural width; a `WrapPanel` arranges a child no wider than its line. A box whose width is set to the natural width, even with `max-width:100%`, gives that width as its min-content contribution, so its card and the stack around it would not shrink below it. Found in the lab's Kiln and Trailhead, whose 620 px firing curve and 600 px profile overflowed their cards at 390 px.*

- **Given** a scroll viewer with a left-aligned stack capped at 1080 px holding a wrap panel of a card capped at 666 px and a 260 px box, the card's stack holding a `*,Auto` title row and a `Viewbox Stretch="Uniform" StretchDirection="DownOnly"` around a 620 × 230 canvas with a line whose `Canvas.Top` the model gives
- **When** the page is written from its plan and laid out with the fit module, run for two frames, in Chromium at 390 × 400 and at 900 × 400
- **Then** both match Avalonia's render within 1% of their pixels: at 390 px the chart is scaled down into the card, at 900 px it keeps its size; the fit module keeps the box's natural width in a replaced spacer of `max-width:100%` rather than in the box's own width.

### MEDIA-277: A viewbox clips what its child draws past its edges

*Precedent: Avalonia's `Viewbox` clips by default (`ClipToBoundsProperty.OverrideDefaultValue<Viewbox>(true)`, `Viewbox.cs`), at the bounds it arranges, the child's size scaled. Found in the lab's Dockside, whose river `Path` ends in a round cap past the map's right edge, which the desktop clips.*

- **Given** a 300 × 100 `Viewbox` around a 200 × 100 canvas holding a box whose width the model gives and a 40 px blue path from `0,50` to `200,50` with round caps
- **When** the page is written from its plan and laid out with the fit module in Chromium at 400 × 160
- **Then** it matches Avalonia's render within 1% of its pixels: the caps past the canvas are clipped with it.

### MEDIA-278: A uniformly stretched path with a margin fits the slot inside its margin

*Precedent: Avalonia's `Layoutable.ArrangeCore` deflates a control's slot by its margin before it arranges it, and `Shape.CalculateSizeAndTransform` scales the geometry into that size, drawn from its top left (`Shape.cs`). Found in the lab's Marquee, whose logo `Path` with `Stretch="Uniform"` and `Margin="10"` in a 42 px tile ran past the tile's right edge on the web.*

- **Given** a 42 × 42 `Border` holding a `Path` with `Stretch="Uniform"`, `Margin="10"`, no size, and an 18 × 12 rectangle for data
- **When** the page is written and laid out in Chromium at 400 × 300
- **Then** the path is drawn at 10, 10 and 22 × 15, the 22 px slot inside the margin scaled uniformly, not at the box's full 42 px width.

## Lab drawings, control batch 8

### MEDIA-279: A stroke the fill shows through insets the fill by half its thickness

*Precedent: Avalonia fills a box shape's geometry inset by half its stroke (Avalonia 12.2.1 `src/Avalonia.Controls/Shapes/Ellipse.cs:14` and `Rectangle.cs:48`, `new Rect(Bounds.Size).Deflate(StrokeThickness / 2)`) and centers the pen on that edge, so a transparent stroke still takes its thickness and the fill reaches only half way under it. Found in the lab's Jack, whose 22 px bowls with a 3 px `Transparent` stroke were filled 19 px wide on the desktop and 22 px on the web, where a transparent stroke wrote no border.*

- **Given** a red 22 × 22 `Ellipse` and a red 40 × 40 `Rectangle`, each with a `Transparent` stroke 3 and 4 px thick, and a red 40 × 40 `Rectangle` with a half-transparent blue 8 px stroke, on white
- **When** the page is written and laid out in Chromium beside Avalonia's render
- **Then** each shape's red area is the desktop's within 4%: the fill is inset by half the stroke, the inner half of a translucent stroke drawn over it and its outer half over the page.

## Lab drawings, control batch 10

### MEDIA-280: A box shape drawn as SVG follows the size a style gives it

*Precedent: an `Ellipse` or a `Rectangle` builds its geometry from its arranged size (Avalonia 12.2.1 `src/Avalonia.Controls/Shapes/Ellipse.cs:12` and `Rectangle.cs:46`, `CreateDefiningGeometry` from `Bounds`), so a style or a container query that changes its `Width` and `Height` redraws it at the new size, its gradient's relative points over the new bounds. The web wrote the shape as an `<svg>` of the compiled model's size, which a container query's size never reached. Found in the lab's Burner, whose gradient ellipse sized 120 by 130 by a style stayed so where its container query gives 70 by 80.*

- **Given** a container whose query below 500 px gives the shapes classed `s` 70 by 80 instead of the style's 120 by 130: an ellipse with a radial gradient, a stroked rectangle with a diagonal gradient, an ellipse with a dashed stroke and a rectangle with a gradient stroke
- **When** the page is planned and laid out in Chromium at 400 and at 600 px beside Avalonia's renders
- **Then** the plan is reusable and the web's pixels are the desktop's within 2% at both widths.

### MEDIA-281: An opacity mask on a box that draws nothing around a text fades over the text

*Precedent: Avalonia pushes a visual's opacity mask over its subtree's bounds (Avalonia 12.2.1 `src/Avalonia.Base/Rendering/Composition/Server/ServerCompositionVisual/ServerCompositionVisual.Render.cs:164-165`, `_subTreeBounds`), the union of what the visual draws and its children's bounds (`ServerCompositionVisual.Update.cs:170-194`); a `Border` with no background, border or padding draws nothing, so a mask on it maps its relative points to its text's lines, not to its box. CSS's `mask` maps to the element's border box (MDN "mask-origin"). The mask moves to the text, sized to its lines; a box that draws nothing around anything else is reported. Found in the lab's Rummage, whose 76 px notes faded over their one or two lines on the desktop and over the empty box on the web.*

- **Given** two 76 px tall `Border`s with no background, each masked by a vertical gradient from black at 55% to transparent and holding a wrapped text of two lines and of one line, a masked border with a background around a short text, and, on another page, the same mask on a border holding a red rectangle in a stack
- **When** the first page is planned and laid out in Chromium beside Avalonia's render, and the second is planned
- **Then** on both renders the two-line text's second line keeps less than 30% of its first line's ink and the one-line text's lower half less than 1.4 times its upper half's, the first page plans with no warning, and the second warns that its mask is mapped to its box rather than to what its children draw.

### MEDIA-282: A viewbox is fitted to its room without the scrollbar its unscaled child would cause

*Precedent: Avalonia's `Viewbox` measures its child at infinity and scales it into the room its parent gives it (Avalonia 12.2.1 `src/Avalonia.Controls/Viewbox.cs:128-160`, `MeasureOverride` and `ArrangeOverride`), a measure that never draws the child unscaled. The fit module set the child's transform to `none` to measure it, so a page that fits only once the child is scaled grew a scrollbar for that moment, and the room it read was the scrollbar's width narrower (15 px in Chromium); a transform of `scale(0)` keeps the child's layout size, which transforms never change (MDN "transform"), and adds no overflow. Found in the lab's Tether, whose wind trace was scaled by 0.698 at 390 px on the web and by 0.728 on the desktop.*

- **Given** a 180 px tall border above a `DownOnly` `Viewbox` around a 460 by 130 canvas that shows a value of the model, on a page 390 by 300, with scrollbars shown
- **When** the page is laid out with the fit module in Chromium beside Avalonia's render
- **Then** the page has no scrollbar, the canvas is drawn 389 to 390 px wide, and it is as tall as on the desktop within 1 px.

### MEDIA-283: A box shape filled by the model's diagonal gradient is planned as Avalonia draws it

*Precedent: Skia places a brush's relative points on the geometry's bounds, widened by half the pen's thickness for a stroke (Avalonia 12.2.1 `src/Skia/Avalonia.Skia/DrawingContextImpl.cs:298-306` and `:555-562`, the fill's paint created on the bounds and the stroke's on them inflated by half its thickness), so a diagonal gradient's lines stay perpendicular to its axis; SVG's `objectBoundingBox` units skew them over a box that is not square, which is why the plan left a gradient at an angle to the engine. A rectangle or an ellipse drawn at its own size has its target rect in its SVG's user space, where a gradient in `userSpaceOnUse` units is placed as Skia places it. Found in the lab's Chisel, whose stone sample, a rectangle filled by a converter's diagonal gradient, took the page off its plan (`Pages/Page.axaml(60,18)`). Its canvas is in a `Viewbox`, which scales a child the plan cannot measure; a bound paint leaves the child's size as Avalonia measured it, as a bound color does.*

- **Given** a 160 by 50 rectangle filled, and a 100 by 40 ellipse stroked 8 px wide, by a converter's diagonal gradient that differs for each model, on a canvas in a `Viewbox` that only shrinks
- **When** the page is planned with one model and written from the plan for both, beside Avalonia's renders
- **Then** the plan is reusable and writes what Avalonia writes for both models, and the web's pixels are the desktop's within 1% for each.

### MEDIA-284: A rounded rectangle painted as SVG follows the size a style gives it

*Precedent: a `Rectangle` builds its rounded geometry from its arranged size, its radii in pixels (Avalonia 12.2.1 `src/Avalonia.Controls/Shapes/Rectangle.cs:46`, `CreateDefiningGeometry`), so a container query's size redraws it with the same corners. MEDIA-280 drew a square box shape at a style's size by stretching a 100 by 100 drawing over its box, which would stretch a rounded rectangle's corners; the rounded one stayed an `<svg>` of the compiled size. Its corners are now the box's border radius, which clips the stretched fill, and its solid stroke the box's border, as a box shape draws them; a gradient or dashed stroke on such a rectangle has no stretched drawing, and is reported with its place. Found in the review of the lab's Burner and Chisel fixes.*

- **Given** a container whose query below 500 px gives the rectangles classed `s` 70 by 80 instead of the style's 120 by 130: one with radii of 14, a vertical gradient fill and a 3 px black stroke, one with radii of 10 by 20 and a radial gradient fill; and, on another page, one with radii of 14 and a gradient stroke
- **When** the pages are planned and the first laid out in Chromium at 400 and at 600 px beside Avalonia's renders
- **Then** the first plan is reusable without a warning and the web's pixels are the desktop's within 2% at both widths; the second page warns, at the rectangle's file and line, that a rounded rectangle whose size a style gives is drawn at its compiled size.

### MEDIA-285: A hidden shape's effect is defined in its drawing as the plan defines it

*Precedent: found in the lab's Cpanel, whose routes canvas (`Path`s with a `DropShadowEffect`, each shown by the flight's target) left `/reparto` to the engine at some warm-ups: the plan writes a shape whose visibility is bound inside a condition and its paints' definitions in the drawing's `<defs>` for every model, while the engine left the hidden shape out with its definitions, so the two differed whenever the live flight hid every shape with an effect. An unused SVG definition draws nothing (SVG 2, the `defs` element), so the engine defines what a hidden shape's paints need as the plan does.*

- **Given** a `Canvas` holding a `Rectangle` and a `Path` with a `DropShadowEffect` whose visibility is bound to `Show`
- **When** the page is planned with `Show` true and rendered with it false, and planned with it false
- **Then** each plan is reusable and writes the engine's HTML for both values: the shadow's `feDropShadow` filter in the drawing's `<defs>` for both, and the path, referencing it, only while `Show` is true.

## Viewbox boxes

### MEDIA-286: A stretched viewbox is as large as its scaled child, centered in its slot

*Precedent: Avalonia's `Viewbox` measures its child with infinite room and returns, from its arrange, the child's size times the scale it gives for the room it is arranged in (Avalonia 12.2.1 `src/Avalonia.Controls/Viewbox.cs:128-153`, `MeasureOverride` and `ArrangeOverride`, `return childSize * scale`), and `Layoutable.ArrangeCore` centers an arranged size smaller than a stretched control's slot (`src/Avalonia.Base/Layout/Layoutable.cs:716-738`); the scale is `MediaExtensions.CalculateScaling`, the other axis's scale where one axis has no room and 1 where neither has (`src/Avalonia.Base/Media/MediaExtensions.cs:19`). The web stretched the `<svg>` over its whole slot and let `preserveAspectRatio` place the child inside it, so the conformance matrix found every viewbox's box the slot's on the web and the scaled child's on the desktop, 305 of the 305 cases a viewbox holds. An `<svg>` with a view box and no `width` or `height` attribute is a replaced element with a ratio, which CSS sizes within its maximums by that ratio when its width and height are `auto` (CSS 2.1 §10.4, the table for replaced elements), and a length on one axis gives the other its length by the ratio (§10.3.2, §10.6.2).*

- **Given** a viewbox around a short text in a grid cell at 1600 px, around a long text in a horizontal stack at 1600 px, and around a long text on a canvas at 1600 px, each from the matrix's cases
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each viewbox and its text hold the desktop's boxes: the scaled text's size, centered in a stretched slot, the text's size in a stack or a canvas that measures it with infinite room.

### MEDIA-287: A viewbox's own length or limit is its room, and its desired size its footprint

*Precedent: `Layoutable.MeasureCore` makes a control's desired size its own length, or what it measures, clamped by its limits, the minimum winning over the maximum (Avalonia 12.2.1 `src/Avalonia.Base/Layout/Layoutable.cs:544`, through `MinMax`), and the viewbox is arranged within that length at its scaled child's size, aligned by its alignment in its slot (`Layoutable.cs:716-738`); a stack gives it its desired height, the room the box is centered in. The web gave the `<svg>` its own length, so a 40 px tall viewbox around a 9 px tall scaled text was 40 px tall on the web; the box is now the scaled child, and margins make up the rest of its desired size.*

- **Given** viewboxes around a long text in a vertical stack at 1600 px with a `Height` of 40 from a style, around a short text in a vertical stack at 390 px with a `MaxWidth` of 90 from a control theme, and around a long text in a wrap panel at 1600 px with a local `MinHeight` of 70
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each viewbox and its text hold the desktop's boxes: the text scaled into the viewbox's own length or limit, the box as large as the scaled text and placed where Avalonia places it in its desired size.

### MEDIA-288: A viewbox's child is laid out at its own size whatever its alignment, margins and limits

*Precedent: `Viewbox.ArrangeOverride` arranges its child at the child's own desired size (Avalonia 12.2.1 `src/Avalonia.Controls/Viewbox.cs:151`, `child.Arrange(new Rect(childSize))`) after measuring it with infinite room (`:128-140`), so the child's alignment never moves it, its `MaxWidth` never centers it in a slot and it never overhangs one. The web wrote the child as any single child, which a flex column stretches or centers by auto margins and a maximum width centers by its margins.*

- **Given** a button with a local margin of 10 and 4 around a long label, a text with a local `MinHeight` of 70 around a long text, and a border around a short text from a control theme, each as a viewbox's child at 390 px
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each child and its text hold the desktop's boxes, the child at its own size with its margins, scaled with its viewbox.

### MEDIA-289: A viewbox the model sizes or a container query restyles is fitted as Avalonia arranges it

*Precedent: a length the model binds is written per model by the plan, and a container query's state changes a viewbox's lengths, limits and alignment in CSS only, so neither size is known when the page is written; the fit module reads them from the box's computed style, where a custom property under each `@container` gives the state's fit (MDN "Using CSS custom properties"), and scales the child into them as `Viewbox.ArrangeOverride` does. A box with a length of its own is drawn at its scaled child's size, aligned in that length, by the box's `scale` and `translate` properties, which leave its footprint as it is (CSS Transforms 2, individual transform properties), as Avalonia's desired size stays the viewbox's length. The fit runs again when its child's content or attributes change and when the page's fonts load (MDN `MutationObserver`, `FontFaceSet.loadingdone`), since text measured before its font loads is narrower.*

- **Given** a viewbox around a long text in a stack aligned left at 1600 px whose lengths of 150 by 40, minimums of 260 by 70, maximums of 90 by 24 and margin of 10 and 4 are bound, a viewbox in a dock at 1600 px around a long text, under a container query, and a viewbox in a fixed border at 1600 px aligned to the top by a container query
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each viewbox and its text hold the desktop's boxes, with the text scaled into the length or limit the model or the query's state gives.

### MEDIA-290: A fitted viewbox docked to a side takes its scaled child's length along that side

*Precedent: `DockPanel.MeasureOverride` measures a child docked to the top or bottom with the height its earlier children leave, and `ArrangeOverride` arranges it at its desired height (Avalonia 12.2.1 `src/Avalonia.Controls/DockPanel.cs`), so a viewbox scaled down only keeps its child's height there. The web's dock track on that side is sized by its content, and a fitted viewbox's child is drawn out of flow, so the fit module read a height of nothing and scaled the child to nothing (found in the lab's Chisel, whose plot under a container query vanished once fitted), and a static viewbox docked to the right, `auto` within a percentage maximum of its auto track, which is cyclic, left that track empty. The viewbox now takes its scaled child's length along the docked axis (CSS Sizing 3 §5.2.1, cyclic percentages).*

- **Given** a dock panel at 800 by 500 px that is a container, with a title docked at the top, a viewbox scaled down only docked at the bottom, aligned left, around a 420 by 90 canvas with a text the model binds (so it is fitted), a viewbox scaled down only docked at the right, aligned to the top, around a 120 by 200 canvas with a fixed text, and a text filling the rest
- **When** the page is laid out in Chromium with the fit module and beside Avalonia's render
- **Then** the four texts are where the desktop draws them, within 2 px: both canvases keep their own size.

## Conformance, content

### MEDIA-291: A transitioning content control's text takes the control's font

*Precedent: Avalonia's `TransitioningContentControl` shows its content in the `ContentPresenter`s of its template (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/TransitioningContentControl.xaml`), and a `ContentPresenter` showing a text draws it with the control's inherited font, 14 px under Fluent (`ControlContentThemeFontSize`). The web wrote the text with no font of its own, so it took the page's 16 px and every box sized by it was larger. Content that is not a control now carries the control's font size and weight, as a content control's does.*

- **Given** a transitioning content control with a short text in a grid cell at 1600 px set locally, and on a canvas at 1600 px under a container query, each from the matrix's cases
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** the control and its text are where the desktop draws them, the text 14 px high in its line.

## Conformance, images

### MEDIA-292: An image takes the room Avalonia measures and arranges it in

*Precedent: `Image.MeasureOverride` desires its source fitted by `Stretch.CalculateSize` to the room it is measured with, and `Image.ArrangeOverride` fits the source again to the room it is arranged in, which `Layoutable.ArrangeCore` gives as the image's slot, or what it desired where it is aligned, clamped by its own limits, and centers in the slot where it stretches (Avalonia 12.2.1 `src/Avalonia.Controls/Image.cs:125-153`, `src/Avalonia.Base/Layout/Layoutable.cs:544-740`). The web wrote the bitmap at its own size beside `object-fit`, so a uniform image never grew to its room, and its own `Width` and `MinWidth` boxed the bitmap rather than the slot it is fitted in. The image is now a size container carrying its box (CSS Containment 3 container units), its room on an axis Avalonia measures without room the source's size or ratio (CSS Sizing 4 `aspect-ratio`, CSS Containment 2 `contain-intrinsic-size`), and the bitmap a fitted box aligned in it.*

- **Given** the matrix's image, a 40 by 20 px bitmap, in a grid cell at 1600 px; with `Width=150`, `MinWidth=260` and `MinHeight=70` centered; with every size and limit in a stack at 390 px; in a grid cell sized by its content under `MaxWidth=90` and `MaxHeight=24`; on a canvas; in a vertical and a horizontal stack; in a wrap panel; docked; in a scroll viewer with `MaxHeight=24`; in a viewbox; in a stack under a maximum width
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each image's box and the colors it draws are where the desktop has them, within 2 px: a stretched one grown to its slot at its source's ratio, one aligned or in a panel sized by its content at its desired size, one with a minimum larger than its width boxed at the minimum and the bitmap fitted inside it.

### MEDIA-293: Every stretch and stretch direction fits the bitmap as Avalonia does

*Precedent: `MediaExtensions.CalculateScaling` scales the source to the room only for `Uniform`, `UniformToFill` and `Fill` with room on an axis, the least of the two scales for `Uniform`, the largest for `UniformToFill`, each axis's own for `Fill`, the scale of the axis with room for the other, and clamps it to at least 1 for `UpOnly` and at most 1 for `DownOnly`; `None` keeps the source's size (`src/Avalonia.Base/Media/MediaExtensions.cs:19-118`); `Image.Render` draws the scaled source centered in the image's bounds and clipped to them (`Image.cs:96-118`). The bitmap's pixels follow `object-fit` (`contain`, `cover`, `fill`, `none`, `scale-down`), with `object-view-box` cutting a source that may only grow to its box where it is larger (CSS Images 5), padding holding a filled one that may only shrink at its size, and a container query showing a covering one that may only shrink at its own size in a larger slot.*

- **Given** an image of each `Stretch` (`None`, `Fill`, `Uniform`, `UniformToFill`) with each `StretchDirection` (`Both`, `DownOnly`, `UpOnly`), each in a grid cell at 1600 px, in a border at 390 px aligned to its top left, in a grid cell sized by its content under `MaxWidth=90` and `MaxHeight=24`, and 30 by 10 px in a grid cell
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each image's box and the colors of its bitmap are where the desktop draws them, within 2 px.

### MEDIA-294: A bound image source or frame keeps one plan for every size

- **Given** a uniform image 100 px wide whose source is bound to a model's bitmap, and a covering image that may only shrink whose source is bound, and a covering image in a border whose width and height are bound to the model
- **When** the pages are compiled and rendered for a 40 by 20 px bitmap and for a 2 by 2 px one, and the framed one for both borders
- **Then** the first page's plan is kept and writes the source's size in the slot's style (`--iw:40;--ih:20` and `--iw:2;--ih:2`) under the same classes; the framed image's plan is kept for an 80 px and a 120 px border under the same classes; the covering page's plan is not kept and says that `an Image that covers its box only while it shrinks (Stretch UniformToFill, StretchDirection DownOnly) is bound to a bitmap, whose size decides how it fills its box`, and the engine writes it for each bitmap.

### MEDIA-295: A viewbox's child is laid out in whole pixels before it is scaled

*Precedent: Avalonia lays a viewbox's child out at its own size and draws it scaled (Avalonia 12.2.1 `src/Avalonia.Controls/Viewbox.cs:128-153`, `child.Measure(Size.Infinity)`, then `InternalTransform = Matrix.CreateScale(...)`), and every control's measure rounds its desired size up to a whole pixel of the root's scaling, not the viewbox's (`src/Avalonia.Base/Layout/Layoutable.cs:603` and `:712`, `LayoutHelper.RoundLayoutSizeUp`, `src/Avalonia.Base/Layout/LayoutHelper.cs:138`, `GetLayoutScale` reads the root's `LayoutScaling`, `:154-164`). So a 32.2 px text is 33 px wide in the child and 33 times the scale on the screen, where the web kept 32.2: a fraction of a pixel that no comparison sees at scale 1 grew past the 2 px tolerance under the matrix's scales (7 times for a 17 px line in a 120 px row). CSS Values 5 `calc-size(auto, round(up, size, 1px))` rounds an element's automatic width up the same way and leaves a stretched one at its slot's width.*

- **Given** a grid, a wrap panel, a dock panel and a relative panel of short texts and a drop-down button with no padding, each centered in a viewbox at 390 px, from the matrix's theme cases
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each text, panel and button holds the desktop's box, within 2 px: its width rounded up to a whole pixel, then scaled, where a viewbox drawing the 7 px wider text grew it by 7 times its fraction.

### MEDIA-296: A path icon whose limits give it another box draws at its own size in the middle

*Precedent: Fluent's `PathIcon` template draws its geometry in a `Viewbox` of the icon's own `Width` and `Height`, inside a `Border` that is the icon's box (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/PathIcon.xaml`, `<Viewbox Height="{TemplateBinding Height}" Width="{TemplateBinding Width}">`), and `Layoutable.ArrangeCore` centers a child of a size of its own in a larger slot (`src/Avalonia.Base/Layout/Layoutable.cs:716-738`). A minimum above the icon's size makes the box larger and leaves the drawing at its size in the middle; the web's `<svg>` scaled its view box to the whole box, so the conformance matrix found a 70 px drawing where the desktop draws 20 px. A nested `<svg>` at `x="50%" y="50%"` moved back by half its size is the drawing of its own size in the middle of the outer one.*

- **Given** the matrix's path icon with a width of 150, a minimum width of 260 and a minimum height of 70 set by a style in a grid cell at 390 px, bound to the model in a wrap panel at 390 px, and set on the icon in a horizontal stack at 1600 px
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each icon's box is the desktop's and its drawing is in the middle of the box at the icon's own width and height: the key points' colors are the desktop's.

## Plan coverage, remote images

### MEDIA-297: An image's bound address is a slot wherever it stands

*Precedent: MEDIA-09 writes AsyncImageLoader's `ImageLoader.Source` as the `src` of an `<img>` through an encoded slot, as Next.js's `<Image>` takes any `src` the page gives it. ENGINE-871 (#302) learned an app's or library's attached property bound on one of Avalonia's controls by value, for the changed handler that app code runs; the loader's is not app code the page depends on, since the framework writes the address itself, so learning it left `/games/lab` and `/games/library` without a plan ("Image.Source is bound in the item of a list empty as the page is compiled") and made `/games` and the Gallery's `/parity/{family}` leave their plans at run time for an address the compiled page did not hold (the 0.1.0-preview.19 release's off-plan crawl). The delta security audit before 0.1.0-preview.19 reads every value that reaches HTML: the address stays an escaped attribute value.*

- **Given** an `Image` whose `ImageLoader.Source` and `AutomationProperties.Name` are bound to a featured poster, beside a list whose item template holds the same image, compiled for a model whose list is empty
- **When** the plan renders models whose featured poster and items hold addresses the compiled page did not hold, one of them `/art/2.png?a=1&b="x"<`
- **Then** the page is reusable, the plan renders every model without a miss and writes what Avalonia's render writes for it: each `<img>` with its own address, `&`, `"` and `<` encoded (`/art/2.png?a=1&amp;b=&quot;x&quot;&lt;`).

## Conformance, shapes

### MEDIA-298: A shape is stretched across the slot its parent arranges it in

*Precedent: `Shape.ArrangeOverride` keeps the size its slot gives (Avalonia 12.2.1 `src/Avalonia.Controls/Shapes/Shape.cs:318-335`), and `Layoutable.ArrangeCore` arranges a stretched control without a size of its own at its slot less its margins (`src/Avalonia.Base/Layout/Layoutable.cs:690-737`), so a line, path or polygon in a grid, a dock panel or a stack is as wide as its slot, its geometry drawn from its top left corner. The web's `<svg>` kept its geometry's size. It now takes its slot's width and height where its parent measures it with room and it is stretched, as a `Border` is; a shape in a column sized by its content is not centered by its `MaxWidth`, as the column is as wide as its geometry.*

- **Given** the matrix's line in a grid, path in a horizontal stack (bound) and polygon in a dock panel, at 1600 px
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each shape's box is the desktop's within 2 px.
