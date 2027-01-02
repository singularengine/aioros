# Controls: layout

Panels, borders and wrappers (`src/Adapters/Aioros.Avalonia/Html/Families/LayoutFamily.cs` and the tree writer).

190 criteria. Each has an identifier and exactly one test.

## Layout controls

### LAYOUT-01: Stack panels are flex

- **Given** a `StackPanel`
- **When** it is rendered
- **Then** it is a flex container in its orientation with its spacing as the gap.

### LAYOUT-02: Grids are CSS grids

- **Given** a `Grid` with column and row definitions
- **When** it is rendered
- **Then** it is a CSS grid whose tracks follow the definitions (pixels, `auto`, stars as `fr`) and whose children are placed by row, column and span.

### LAYOUT-03: Wrap panels wrap and uniform grids share columns

- **Given** a `WrapPanel` and a `UniformGrid`
- **When** they are rendered
- **Then** the first wraps its row with its item and line spacing, and the second is a grid of equal columns.

### LAYOUT-103: Flex panels are CSS flexboxes

- **Given** a `FlexPanel` with a direction, wrapping, justification, alignment of items and lines, and column and row spacing, whose children set `Flex.Order`, `Flex.Grow`, `Flex.Shrink`, `Flex.Basis` (in pixels, a percentage or `auto`) and `Flex.AlignSelf`
- **When** it is rendered
- **Then** it is a CSS flexbox with the same direction, `flex-wrap`, `justify-content`, `align-items`, `align-content` and gaps, and each child carries its `order`, `flex` (grow, shrink and basis) and `align-self`, as Avalonia 12.2's `FlexPanel` follows the CSS flexible box model.

### LAYOUT-04: Borders become boxes

- **Given** a `Border` with background, border, corner radius, padding and shadow
- **When** it is rendered
- **Then** each becomes the matching CSS property.

### LAYOUT-05: Horizontal scroll viewers scroll

- **Given** a `ScrollViewer` that scrolls horizontally
- **When** it is rendered
- **Then** its element scrolls horizontally with `overflow-x:auto`.

### LAYOUT-06: Plain wrappers add no element

- **Given** wrappers with no look of their own (`ContentControl`, `UserControl`, `Decorator`, and `InputPaneAwareDecorator`, whose input pane a page does not have)
- **When** they are rendered
- **Then** they add no element and their child takes their place.

### LAYOUT-07: Panels overlay their children

- **Given** a `Panel` with several children
- **When** it is rendered
- **Then** it is a one-cell CSS grid (`grid-template:minmax(0,1fr)/minmax(0,1fr)`) where every child sits in `grid-area:1/1`, overlaid, with its alignment as self-alignment, and, beside a sibling, `isolation:isolate`, so it paints in the order Avalonia draws the children (LAYOUT-118).

### LAYOUT-08: Dock panels dock in order around the last child

- **Given** a `DockPanel` with children docked to the top, left, right and bottom, then a last child
- **When** it is rendered
- **Then** it is a CSS grid with an `auto` track per docked child around a `minmax(0,1fr)` center and its spacings as gaps, each docked child spans the area left when it docks (`grid-area`), and the last child fills the center; with `LastChildFill="False"` the last child docks too.

### LAYOUT-09: Relative panels position with anchors

- **Given** a `RelativePanel` whose children align with the panel and with named siblings
- **When** it is rendered
- **Then**
  - The panel is `position:relative` with `anchor-scope:all` and the height Avalonia measures as `min-height`, each child is absolutely positioned, a sibling something refers to is an anchor (`anchor-name:--Name`), and the attached properties become insets: `RightOf` is `left:anchor(--A right)`, `AlignTopWith` is `top:anchor(--A top)`, `Below` is `top:anchor(--A bottom)`, `AlignRightWithPanel` is `right:0`, `AlignBottomWithPanel` is `bottom:0`, and `AlignHorizontalCenterWithPanel` centers with `left:0;right:0;margin-inline:auto` (and `AlignVerticalCenterWithPanel` with `top:0;bottom:0;margin-block:auto`), with `fit-content` on an axis without its own size, and never with a translation, which CSS anchors ignore, so a sibling placed relative to a centered child (`Above` it, `AlignRightWith` it) lands where Avalonia puts it.
  - A sibling must be declared before the children that refer to it (CSS anchors precede their positioned elements).

### LAYOUT-10: Reversible stack panels reverse their flow

- **Given** a `ReversibleStackPanel` with `ReverseOrder="True"`
- **When** it is rendered
- **Then** it is a flex container whose direction is `column-reverse`, or `row-reverse` when it is horizontal, packed with `justify-content:flex-end` so the reversed items start where Avalonia starts them.

### LAYOUT-11: Grid splitters are focusable separators

- **Given** a Fluent `GridSplitter` between two star columns (`*,Auto,*`) and one with `ResizeDirection="Rows"` between two star rows
- **When** they are rendered
- **Then** each is a focusable `<div role="separator" tabindex="0">` in its grid cell with the theme background and minimum size, `touch-action:none` and the resize cursor, and no children (Fluent's template is a childless border): the first `aria-orientation="vertical"` with `aria-valuenow="50"`, `aria-valuemin="0"` and `aria-valuemax="100"` (the track before it as a percentage of the grid's star tracks, within the definitions' limits), `data-aioros-split="c 0 2"` (its axis and the tracks it resizes), `data-aioros-tracks="s a s"` (star, auto or fixed tracks) and `data-aioros-step="10px"` (its `KeyboardIncrement`), the second `aria-orientation="horizontal"` and `data-aioros-split="r 0 2"`; the split module resizes them (LAYOUT-62).

*Precedent: Avalonia's `GridSplitter` (the definitions on either side by its `ResizeBehavior`, the arrows by `KeyboardIncrement`).*

### LAYOUT-12: Render transforms become CSS transforms

- **Given** controls with a `RenderTransform` (a rotation, or a group of scale and translation) and a `RenderTransformOrigin`
- **When** they are rendered
- **Then** each element has `transform:matrix(a,b,c,d,e,f)` with the transform's matrix and `transform-origin` from the origin (in percent when relative, in pixels when absolute, omitted at the default center).

### LAYOUT-13: Layout transforms take the transformed size

- **Given** a `LayoutTransformControl` rotating its child by 90 degrees
- **When** it is rendered
- **Then** its box has the size of the transformed child as Avalonia measures it, and the child keeps its own size and is rotated once about its corner and moved into the box as Avalonia arranges it, with `transform-origin:0 0` and `transform:matrix(0,1,-1,0,10,0)` (the render transform Avalonia puts on the child for the layout transform is not written again).

### LAYOUT-14: Separators are rules

- **Given** a `Separator`
- **When** it is rendered
- **Then** it is an `<hr>` with no border, its theme height and margin, centered down the page it is alone in (`margin-top:auto;margin-bottom:auto`, its equal margins kept by the centering), as Avalonia centers a control of a fixed height in its slot, its margin again as its inline padding (`padding-inline:12px 12px`) and the theme stroke drawn as a line over the room its template's border takes (`background:linear-gradient(rgba(0,0,0,0.4),rgba(0,0,0,0.4)) 0 round(down,50%,1px)/100% min(100%,1px) no-repeat`).

### LAYOUT-15: Group boxes are fieldsets

- **Given** a `GroupBox` with a header
- **When** it is rendered
- **Then** it is a `<fieldset>` laid out as the grid of Fluent's template (`grid-template-columns:6px auto minmax(0,1fr) 6px;grid-template-rows:auto auto minmax(0,1fr) 6px`), whose `<legend>` holds the header in the theme font size over the header's column, its frame drawn by three hidden parts in the theme border and corner radius that leave the top line open across the header, and its content in the content's cell inside the theme padding.

### LAYOUT-16: Headered content controls write their template

- **Given** a `HeaderedContentControl`
- **When** it is rendered
- **Then** its Fluent template is written: a box with the theme padding holding a grid whose first row is the header and whose second row is the content.

### LAYOUT-17: Theme variant scopes resolve their variant

- **Given** a dark `ThemeVariantScope` inside a light page
- **When** it is rendered
- **Then** its element sets `color-scheme:dark` and the scope's foreground, and the resources inside it resolve to the dark variant (a `Border` whose background is `SystemControlBackgroundAltHighBrush` is `#000000`).

### LAYOUT-18: Acrylic borders tint what lies under them as the desktop draws them

- **Given** an `ExperimentalAcrylicBorder` with a material whose tint is blue at 0.5 and whose material opacity is 0.6
- **When** it is rendered
- **Then** its background is the material's effective tint (`rgba(0,0,255,0.224)`) layered over its luminosity color at the material's opacity (`rgba(165,165,165,0.6)`), as Skia draws it in a window without transparency, so what lies under the border shows through, with no backdrop blur, which Skia does not draw either, and its corner radius.

*Precedent: Avalonia 12.2.1's `DrawingContextImpl.CreateAcrylicPaint` composes the effective tint over the luminosity color and a 2% noise, with no blur, and `ExperimentalAcrylicMaterial.GetLuminosityColor` gives the luminosity color the material's opacity when the window compensates nothing; measured on the lab's Arcade Hub (`TintColor="#12121E" TintOpacity="0.7" MaterialOpacity="0.55"`), whose desktop bar is rgb(64,70,72) over its dark scene, which this composition gives within a few levels, where the opaque luminosity color painted a flat grey.*

### LAYOUT-19: Virtualizing panels write their items

- **Given** an `ItemsControl` whose items panel is a horizontal `VirtualizingStackPanel`
- **When** it is rendered
- **Then**
  - Every item is realized and written in a `row` flex stack.
  - A `Carousel`, whose panel is a `VirtualizingCarouselPanel`, writes all its items as scroll-snap slides (ITEMS-08).

### LAYOUT-20: Templated controls write their template

- **Given** a custom `TemplatedControl` with a `ControlTheme`
- **When** it is rendered
- **Then** the elements of its template are written with their template bindings resolved.

### LAYOUT-21: Gradient brushes become CSS gradients

- **Given** borders whose backgrounds are a `LinearGradientBrush`, a `RadialGradientBrush` and a `ConicGradientBrush`
- **When** they are rendered
- **Then** each background is the matching CSS gradient: `linear-gradient` at the angle from its start to its end point with its stops placed along that line, `radial-gradient(ellipse ...)` with its radii and center, and `conic-gradient(from ...)` with its angle and center.

### LAYOUT-22: Opacity clipping and stacking are CSS

- **Given** a control with `Opacity`, `ClipToBounds` and `ZIndex`
- **When** it is rendered
- **Then** its element has `opacity`, `overflow:clip` and `z-index`.

### LAYOUT-23: Self drawn controls are SVG of their render

- **Given** a custom `Control` that draws itself by overriding `Render` with a solid fill
- **When** it is rendered
- **Then** it is an inline `<svg>` at its size (`width`, `height` and `viewBox` from its layout, `aria-hidden` without an automation name) whose `<path>` is the filled geometry with its color, recorded from its `Render` through a `DrawingGroup`'s drawing context instead of a PNG.

### LAYOUT-24: Sized stretched children are centered

- **Given** children with an explicit width or height and a stretch alignment in a vertical stack, a horizontal stack and a grid cell
- **When** they are rendered
- **Then** each is centered on that axis (`align-self:center`, or `justify-self:center` in the grid), as Avalonia centers a sized child in its slot.

### LAYOUT-25: Self drawn strokes transforms and text are SVG

- **Given** a self-drawn control with an automation name that strokes a line with a dashed, round-capped pen, pushes a transform and an opacity, and draws text
- **When** it is rendered
- **Then** its `<svg>` has `role="img"` and the name as `aria-label`, the line as a path with `fill="none"`, its stroke color, `stroke-width`, `stroke-dasharray` scaled by the thickness and `stroke-linecap="round"`, a `<g>` with the pushed `transform="matrix(...)"` and `opacity`, and the text as a filled path of its glyph outlines.

### LAYOUT-26: Unrecordable drawings stay images of their render

- **Given** a self-drawn control whose drawing SVG would not reproduce here (a conic gradient brush, which SVG has no paint for) and one that the recording context refuses (a custom draw operation)
- **When** they are rendered
- **Then** each is still an `<img>` whose source is Avalonia's own drawing as a PNG data URI at its size.

### LAYOUT-27: Border thickness keeps its width without a brush

- **Given** a `Border` with `BorderThickness="3"` and no `BorderBrush`, and a Fluent `Button` (whose theme gives a 1 px border with a transparent brush)
- **When** they are rendered
- **Then** each keeps its border width with a transparent color (`border-color:transparent;border-width:3px 3px 3px 3px` and `1px 1px 1px 1px`), as Avalonia lays a border's thickness out whatever its brush, so the `Button` is 30 px tall as in Fluent, never 2 px shorter.

### LAYOUT-37: Bitmaps and rounded clips stay images of their render

- **Given** a self-drawn control that draws a bitmap and one that pushes a rounded clip, which the recording drawing context refuses with `NotImplementedException` (Ursa's `ImageViewer` and `QRCode`)
- **When** they are rendered
- **Then** each is an `<img>` whose source is Avalonia's own drawing as a PNG data URI at its size, and the page renders instead of answering 500.

### LAYOUT-38: Greedy drawings are measured against the viewport

- **Given** a self-drawn control without a size whose measure asks for all the space it is offered (Ursa's `Clock`)
- **When** it is rendered
- **Then** it is measured against the page's viewport (its window's 1280 by 800), as Avalonia's top level offers its client size to its content, and it is drawn at that finite size instead of failing with "Invalid size returned for Measure".

### LAYOUT-48: Controls carry their ID name and responsive classes

- **Given** controls written by their own writer (a `CheckBox`, a `RadioButton`, a `ToggleSwitch`, a `ComboBox`, a `Slider`, a `ProgressBar`, a `DatePicker`, a `ColorPicker`) each with `a:Web.Id`, `AutomationProperties.Name` and `a:Web.HideBelow`
- **When** they are rendered
- **Then** each carries the id and the name as `aria-label` on the element that takes its input (the native `<input>`, `<select>` or `<progress>`) and the hide-below class on its outer element, as containers carry them, through one shared root writer.

### LAYOUT-49: Stacked grids reach the cells of wrappers without a box

- **Given** a `Grid` with `a:Web.StackBelow="600"` and two columns, whose cells are placed elements and wrappers that add no box of their own (a composable view's or a page region's `display:contents` element, nested one or two deep)
- **When** the viewport is narrower than 600 px
- **Then** every element that takes a cell, a wrapped one included, spans the single column and flows in rows (`grid-column:1/-1;grid-row:auto`), so wrapped views stack as plain children do without wrapping them in a `Panel`.

*Precedent: CSS Display Level 3 (`display:contents` makes the element's children the grid's items, so the rule must reach them); Tailwind's responsive utilities applied to the items themselves.*

### LAYOUT-50: CSS gradients are placed on the box like Avalonia

- **Given** borders 200 by 100 pixels whose backgrounds are a `LinearGradientBrush` from corner to corner, one with absolute points, one with `SpreadMethod="Reflect"`, one with `Repeat` whose stops do not reach the ends, and a `RadialGradientBrush` with `Reflect`
- **When** they are rendered
- **Then** each CSS gradient is placed on the box as Avalonia places it, in pixels: the angle of the line from the start to the end point on the box (`116.565deg` corner to corner, not `135deg`) with each stop at its projection on that line, absolute points as pixels on the box, a reflected spread as a repeating gradient with its stops mirrored over twice the length, a repeated one with its first and last colors held to the ends of the period.

### LAYOUT-51: Gradient backgrounds of panels and plain borders are kept

- **Given** a `Grid` with a gradient background and a `Border` whose only look is a gradient background
- **When** they are rendered
- **Then** each is an element with its CSS gradient as background: the panel's gradient is written as a border's is, and the border is not dropped as a wrapper.

### LAYOUT-52: Gradient border brushes and strokes are CSS gradients

- **Given** a `Border` with a background, a corner radius and a `LinearGradientBrush` border brush, one with a gradient border brush and no background, one with a corner radius, a gradient border brush, no background and a text, a `Rectangle` without a size with a fill and a gradient stroke, and an `Ellipse` and a rounded `Rectangle` without a size, stroked with a gradient and without a fill (Motion Lab's orbit ring)
- **When** they are rendered
- **Then** each border is transparent and shows the gradient: under a fill, as a background layer on the border box below the fill clipped to the padding box (`linear-gradient(#ffffff,#ffffff) padding-box,linear-gradient(...) border-box`, keeping the corner radii), and without one as `border-image` with a slice of 1 while its corners are square; a rounded one without a fill keeps its corner radii, inside and out, which CSS drops from a border image: the ellipse and the rectangle are their gradient on the border box masked to the border band (`mask:linear-gradient(#000 0 0) padding-box exclude,linear-gradient(#000 0 0)`), and the border, whose children a mask would hide, is `position:relative` under a `::before` layer as large as its border box with its corner radii, the gradient masked to the band; Chromium draws the ellipse round and leaves each rounded corner empty outside its curve, as Avalonia does.

### LAYOUT-53: Self drawn gradients are SVG gradients

- **Given** a self-drawn control that fills a rectangle with a `LinearGradientBrush` and strokes an ellipse with a `RadialGradientBrush` pen
- **When** it is rendered
- **Then** it is an inline `<svg>` (not a PNG) whose `<defs>` hold the two gradients in user space on Avalonia's targets (the rectangle's bounds; the ellipse's bounds inflated by half the pen's thickness), referenced by the path's `fill` and the stroked path's `stroke`.

### LAYOUT-54: Window filling scroll viewers make a viewport shell

- **Given** a window-filling shell, a `DockPanel` with a header docked at the top, a navigation `ScrollViewer` docked at the left and a content `ScrollViewer` filling the rest
- **When** the page is rendered
- **Then** the document becomes a viewport shell as Avalonia lays the window out: the form takes the viewport's height (`height:100dvh`, `overflow:hidden`), every element from the shell to each `ScrollViewer` fills its parent (`vf`, `min-height:0`, `flex:1 1 0` in a column) and each `ScrollViewer` is a scroll container (`vs`: `overflow:hidden auto`, its content as wide as the viewer as Avalonia's disabled horizontal scroll bar gives it; `vsx`, scrolling both ways, for a viewer whose horizontal scroll bar is `Auto` or `Visible`), so the header and the navigation stay while the content scrolls; a `ScrollViewer` inside a vertical `StackPanel`, which Avalonia measures with an infinite height, makes no shell; and a client navigation scrolls back to the top the shell's scroll container that holds the page.

### LAYOUT-55: Items in a grid panel take their cells

- **Given** an `ItemsControl` whose `ItemsPanel` is a `Grid` with three columns (`Auto,*,Auto`) and whose items sit in `Grid.Column` 0, 1 and 2 (Aioros.Cosmo's input group and its addons)
- **When** the page is rendered
- **Then** each item is placed in its own column (`grid-column:1`, `2` and `3`), read from the panel that holds it (its visual parent), as Avalonia's grid places it, instead of every item in the first cell.

### LAYOUT-56: Content presenters write their own box

- **Given** a `ContentControl` with `Padding="12,6,0,6"`, whose template gives its content presenter that padding (as a library control written through its template, Aioros.Cosmo's input group addon, does), and one without
- **When** the page is rendered
- **Then** the padded one's presenter is a box with `padding:6px 0px 6px 12px` around its content, as Avalonia lays it out, instead of a wrapper the web drops; the plain one's content is written alone.

### LAYOUT-57: Rounded template parts clip their content

- **Given** a templated control whose template's `Border` part has `ClipToBounds="True"` and the control's `CornerRadius` of 16 and holds an `Image` (Aioros.Cosmo's `c:Avatar`), and a templated control whose part does not clip
- **When** the page is rendered
- **Then** the clipping part's element has `overflow:clip` with `border-radius:16px 16px 16px 16px`, so its content is cut at the rounded corners as Avalonia clips a border's children to its rounded bounds, and the other part has no `overflow:hidden`.

### LAYOUT-58: Stretched controls keep their margins within their max width

- **Given** a `Border` stretched horizontally with `MaxWidth="512"` and `Margin="16"` (Aioros.Cosmo's `c:DialogSurface`) and one with `MaxWidth="200"` and `Margin="8,0,24,0"`
- **When** the page is rendered
- **Then** the first is `margin:16px auto 16px auto;width:calc(100% - 32px)` and the second `margin:0px auto 0px max(8px,calc((100% - 216px) / 2))` with `width:calc(100% - 32px)`, as Avalonia's layout gives a stretched control the slot less its margins, no wider than its `MaxWidth`, centered in that slot, so a 390 px viewport keeps 16 px on each side of the first.

### LAYOUT-60: A themed scroll viewer scrolls inside its frame

- **Given** a `ScrollViewer` 384 px wide whose own control theme (not Fluent's) frames its `ScrollContentPresenter` in a `Border` with the viewer's 1 px `#e5e5e5` border and 6 px radius and thin bars whose thumb is `#e5e5e5` (Aioros.Cosmo's scroll area, Radix's), scrolling horizontally (`Auto`) and not vertically (`Disabled`), holding a horizontal stack of two 300 px boxes, and a Fluent `ScrollViewer`
- **When** the page is rendered
- **Then** the themed viewer is one element with the frame's border and radius that scrolls (`overflow-x:auto;overflow-y:hidden`) with `scrollbar-width:thin` and `scrollbar-color:#e5e5e5 transparent`, its content written directly in it at its own width (`min-width:max-content`, so the boxes keep 300 px as the scroll content presenter measures them), and the Fluent viewer is written as before.

### LAYOUT-59: Themed grid splitters write their template and limits

- **Given** a `GridSplitter` whose template is more than a border (a panel holding a line and a 12 by 16 grip box), with `a:Web.ResizeStep="5"` and `a:Web.CollapsedSize="0"`, between the columns `25*,Auto,75*` whose first has `a:Web.MinSize="10"` and `MinWidth="40"` and last `a:Web.MinSize="25"`
- **When** it is rendered
- **Then** the separator holds its template's parts (the grip box), carries `data-aioros-step="5%"`, `data-aioros-collapse="0"` and `data-aioros-px="40 Infinity 0 Infinity"` (the two definitions' limits in pixels, which the split module adds to the percentages), and `aria-valuenow="25"`, `aria-valuemin="10"` and `aria-valuemax="75"` (the first column's share of the star tracks, its minimum, and all but the last's minimum).

*Precedent: react-resizable-panels 4.5.8 (`keyboardResizeBy` as a percentage, `collapsedSize`, `minSize`, `maxSize`), whose sizes are percentages of the group.*

### LAYOUT-66: A stretched child of a fixed size is centered in its border

- **Given** a 32 px `Border` holding a 16 px `Viewbox` with its default alignments (stretched, of a fixed size, as the toggle of Aioros.Cosmo's collapsible holds its icon), and the same border holding a 16 px box with a 4 px margin
- **When** the page is rendered
- **Then** the viewbox is centered across and down its border (`align-self:center`, `margin-top:auto;margin-bottom:auto`), as Avalonia centers a stretched control of a fixed size in its slot, where it sat at the top; the box with a margin keeps its side margins and is centered down as well, its equal margins giving the same place (LAYOUT-212).

### LAYOUT-67: A stretched only child takes its parents height

- **Given** a `Border` 120 px high holding, stretched and without a height, a `Border` with a background around a `ScrollViewer` over a 400 px column (Aioros.Cosmo's message scroller filling the card under its header)
- **When** the page is rendered
- **Then** the stretched only child is written `flex:1 1 0%;min-height:0` (Tailwind's `flex-1 min-h-0`): in a parent of a definite height it takes that height without growing past it, as Avalonia arranges a stretched child in its slot, so the viewer scrolls, and in a parent with no height the percentage basis is its content, as Avalonia measures it; the scroll viewer's own content, which Avalonia measures with no height, keeps `flex:1 0 auto`.

### LAYOUT-68: Viewers follow their end and buttons scroll there

- **Given** a `ScrollViewer` with `a:Web.FollowsEnd="True"` 100 px high over a 400 px column, and a button with `a:Web.ScrollsToEnd` naming it in their name scope (Aioros.Cosmo's `c:MessageScroller` and its scroll-to-end button)
- **When** the page is rendered
- **Then** the viewer is a scroll container that starts at its end (`flex-direction:column-reverse`, a spacer before its content keeping a content shorter than the viewer at its top, `data-aioros-follow`), and the button carries `data-aioros-scrolls` with the viewer's name, which the viewer carries as `data-aioros-scroll-name`.

*Precedent: `@shadcn/react`'s `MessageScroller`, CSS's `column-reverse` scroll origin.*

### LAYOUT-315: A posting button naming a viewer scrolls it after its answer

- **Given** the viewer of LAYOUT-68, a button with a command marked `a:Web.ScrollsToEnd` naming it (a chat's send button) and a button without a command naming it too
- **When** the page is rendered
- **Then** the button with a command carries `data-aioros-scrolls-after` with the viewer's name and no `data-aioros-scrolls`, so the scroll module neither holds its press back nor hides it while the viewer is at its end, and the page's script scrolls the viewer to its end once the post's answer is shown (SSR-1022); the button without a command keeps LAYOUT-68's `data-aioros-scrolls`; the plan writes both as Avalonia's render does.

*Precedent: found in Moontide, whose send button, marked to scroll its transcript, stopped sending (its click was prevented as a scroll-to-end button's is) and vanished while the transcript was at its end; a scroll is what the press leads to, never a replacement of it, as Slack and Discord scroll to the message just sent.*

### LAYOUT-69: A scroll viewers own template keeps its contents height

- **Given** a `ScrollViewer` 200 px square whose own template is a `Grid` holding its `ScrollContentPresenter` and its bars (Semi.Avalonia's, not framed in a border) over a `UniformGrid` 300 px square
- **When** the page is rendered
- **Then** the template's parts written inside the viewer's element keep their content's height (`flex:1 0 auto`, not the `flex:1 1 0%;min-height:0` of LAYOUT-67), since the viewer's element is what scrolls on the web, so the grid keeps its 300 px rows of 150 px as Avalonia lays them out.

### LAYOUT-86: A grid splitters position travels and is applied as a drag

- **Given** a grid of 25* and 75* columns around a `GridSplitter` whose `DragCompleted` reads the first column's laid-out width, one splitter with `a:Web.Delay` 150 and one without
- **When** the page is written and when a post carries the first splitter's field as 40
- **Then** each separator holds a hidden field with its value (`<input type="hidden" name="f0" value="25">`), the delayed one marked `data-change data-delay="150"`; and the post resizes the two columns as Avalonia's `GridSplitter` ends a drag (40* and 60*, the grid laid out again) and raises its `DragCompleted`, which reads the first column 40% of the width its stars share (158 of 395 px beside Fluent's 6 px splitter); a field that names the value already shown changes nothing and raises nothing.

*Precedent: Avalonia's `GridSplitter` (the definitions resized in star units, `DragCompleted` at the end of a drag), react-resizable-panels' `onLayout` after a drag, the "selections that post on change" decision.*

### LAYOUT-88: A scroll viewers max height caps its box

- **Given** a Fluent scroll viewer and a scroll viewer whose own theme frames its content in a border, each with `MaxHeight` 120 over a panel 300 px tall, and a third without `MaxHeight`
- **When** the page is written
- **Then** each of the first two scrolling boxes carries `max-height:120px` (Avalonia's measure caps the viewport at its `MaxHeight` and scrolls the rest), and the third carries no `max-height`.

*Precedent: shadcn's `CommandList` (`max-h-[300px] overflow-y-auto`).*

### LAYOUT-89: A flow direction is written where it changes

- **Given** a panel whose `FlowDirection` is `RightToLeft` holding a text that inherits it and a horizontal panel set back to `LeftToRight`, and a text outside it
- **When** the page is rendered
- **Then** the right-to-left panel carries `dir="rtl"`, the panel set back carries `dir="ltr"`, and no other element carries `dir`, so the browser lays the panel's flex rows, grid columns, logical alignments and bidirectional text out mirrored where Avalonia mirrors them.

*Precedent: Avalonia's `Visual.FlowDirection` (inherited, a control mirrored where its direction differs from its parent's, `HasMirrorTransform`), HTML's `dir` attribute (inherited, CSS Writing Modes 4's `direction`), shadcn/ui's RTL examples setting `dir` on a wrapper.*

### LAYOUT-90: A scroll fade is written as shadcns utility

- **Given** scroll viewers marked `a:Web.ScrollFade` `y`, `x`, `b` and an unknown value
- **When** the page is rendered
- **Then** the first three carry the classes `sfy`, `sfx` and `sfb` and the fourth none; the style sheet holds once the registered `--sf-t`, `--sf-b`, `--sf-s` and `--sf-e` lengths and their keyframes, and for each class shadcn/ui's `scroll-fade` utility: a mask gradient transparent at its edges and opaque between `var(--sf-t)` and `calc(100% - var(--sf-b))` (the start and the end for `x`, turned `to left` in a right-to-left element, one edge for `b`), each edge's length animated from 0 to `min(12%, 40px)` over the first or last 96 px of the scroll along its axis (`y` or `inline`) where the browser has scroll timelines, and the whole length where it has none.

*Precedent: the shadcn package 4.21.5's `scroll-fade-y`, `scroll-fade-x` and `scroll-fade-b` utilities (`dist/tailwind.css`), CSS Masking's `mask-image`, Scroll-driven Animations' `scroll` timelines.*

### LAYOUT-91: Height limits are written

- **Given** a `ContentControl` with a `MaxHeight` of 192 holding a scroll viewer of taller content, a `Grid` with a `MinHeight` of 240 holding a button at its bottom, and a `Border` with no limit
- **When** the page is rendered
- **Then** the content control's element carries `max-height:192px`, the grid's `min-height:240px` and the border's neither, so the scroll viewer scrolls within 192 px and the button stands 240 px down as Avalonia lays them out.

*Precedent: Avalonia's `Layoutable.MinHeight` and `MaxHeight` (the measure clamped between them), CSS's `min-height` and `max-height`, Tailwind's `max-h-*` and `min-h-*` on shadcn/ui's code block (`max-h-48`) and chat examples (`min-h-72`).*

### LAYOUT-92: A templates parts take their state looks

- **Given** a `ContentControl` whose own theme's template holds a box and a hidden part, a `:pointerover` style showing the part and a `:focus-within` style tinting the box
- **When** the page is rendered
- **Then** the control's element carries a state class whose rules give the part `opacity:1` under `:hover` and the box its tint under `:focus-within`, as Avalonia shows them.

*Precedent: Avalonia's control themes (`^:pointerover /template/ Part` styles), shadcn/ui's `group-hover` and `group-focus-within` (the code block's floating actions), Aioros's themed date picker parts (the same registration).*

### LAYOUT-93: A scroll fade on a viewer following its end is reversed

- **Given** a scroll viewer marked `a:Web.ScrollFade` `y` that follows its end (`a:Web.FollowsEnd`) and one that does not
- **When** the page is rendered
- **Then** the first carries the class `sfyr` whose top fade shrinks from `min(12%, 40px)` to 0 over the last 96 px of its scroll timeline and whose bottom fade grows from 0 over the first 96 px (`asftr`, `asfbr`), as its element is written from its end and its timeline starts at its bottom, so the bottom stays opaque while it rests at its end; the second keeps `sfy`.

*Precedent: shadcn/ui's message scroller (`scroll-fade-b` hidden at the end), CSS Flexbox's `column-reverse` (the scroll origin at the end), Scroll-driven Animations' `scroll` progress from the scroll origin.*

### LAYOUT-96: Library shells and outlets pass the viewports height

- **Given** the window-filling shell of LAYOUT-54 built from a library's controls, as Aioros.Cosmo's dashboard is: a library panel written as a dock (`a:Web.Layout="Dock"`, its side docked at the left and the rest filling), a library content control that gives its content its own height (`a:Web.Layout="Fill"`, as Cosmo's `c:SidebarInset`), and a layout's `a:Outlet` holding the page's `ScrollViewer`
- **When** the page is rendered
- **Then** the document is a viewport shell as in LAYOUT-54: each of those elements fills its parent (`vf`) and the page's `ScrollViewer` is the scroll container (`vs`), so the sidebar stays as tall as the window while the page scrolls, as Avalonia lays them out on the desktop; the same library content control without `a:Web.Layout="Fill"` breaks the chain (its template is its own, so its height is not known to pass) and makes no shell.

### LAYOUT-97: Stacked uniform grids flow their items in one column

- **Given** a `UniformGrid` with `Columns="4"` and `a:Web.StackBelow="900"` as an `ItemsControl`'s panel, and one with `Rows="1"` and `a:Web.StackBelow="600"`
- **When** the page is written for the web
- **Then** each grid carries its stack class (`sb900`, `sb600`) as a `Grid` with the hint does, and below that width its items take the single column and flow in rows (`grid-auto-flow:row`), the one-row grid included

*Precedent: LAYOUT-49's rule for `Grid`; Tailwind's `grid-cols-1` below a breakpoint.*

### LAYOUT-98: Stacked grids keep a gap between their cells

- **Given** a `Grid` with two columns, `a:Web.StackBelow="640"` and `ColumnSpacing="16"` and no `RowSpacing`, one with `RowSpacing="8"` as well, and one with neither
- **When** each is laid out in a browser 400 px wide
- **Then** the second cell follows the first with a gap of 16 px, 8 px and 0 px respectively: below the width the columns are stacked into, the column spacing separates the stacked cells unless the grid sets a row spacing, which it keeps (LAYOUT-49).

*Precedent: a CSS grid's `gap`, which holds both axes and keeps separating items when a media query leaves one column.*

### LAYOUT-99: A width hint puts its boundary on the wide side

- **Given** a text with `a:Web.HideBelow="768"`, a text with `a:Web.HideAbove="768"`, a two-column `Grid` with `a:Web.StackBelow="768"`, and a `SplitView` with `a:Web.CollapseBelow="768"`
- **When** the page is laid out in a browser 768 px wide, and 767 px wide
- **Then**
  - At 768 px the first text is shown and the second hidden, and the grid keeps its columns; at 767 px the reverse, and the grid is stacked.
  - Each hint reads "narrower than" as its documentation says: `HideAbove` hides at `min-width:768px`, and `HideBelow`, `StackBelow` and `CollapseBelow` act at `max-width:767.98px`, the split view's pane docked at `min-width:768px`; so exactly one side of each applies at every width, and a `DrawerPage`'s menu button (hidden above its breakpoint) shows exactly when its pane is an overlay.

*Precedent: Tailwind's breakpoints (`md:` is `min-width:768px`, `max-md:` is `max-width:767.98px`); Bootstrap's `media-breakpoint-down` subtracting 0.02 px.*

### LAYOUT-104: Later siblings paint over a transformed sibling

- **Given** a `Panel` holding a red `Border` whose style sets `RenderTransform="translateX(0px)"` and eases it with a `TransformOperationsTransition` (Motion Lab's tab pill), then a smaller blue `Border` over it, and a `StackPanel` whose first child, a red border, is moved down over its second, a blue one, by `RenderTransform="translateY(10px)"`
- **When** Chromium paints the page
- **Then** each blue border paints over the red one, as Avalonia paints a panel's children in their order: the children of a panel holding one with a render transform (its own, or one its styles set or animate) are lifted to the layer CSS paints a transformed element in (`z-index:0` in a panel or grid, whose children overlap, `z-index:var(--aioros-focus)`, 0 at rest, in a row or column, LAYOUT-111), where the browser paints them in document order; the children of a panel without one, a panel whose children only ease a transform their states set (a Fluent button's press), are not lifted.

*Precedent: CSS 2.1 Appendix E (a transformed element paints with the positioned descendants, after the in-flow blocks), CSS Grid and Flexbox (`z-index` applies to an item without `position`), Avalonia's `Visual.ZIndex` (children painted in order within one `ZIndex`).*

### LAYOUT-312: A panel weighs lifting its children once per write

- **Given** a `StackPanel` holding 40 `Border` children, and the same panel holding 160, none with a render transform, a layer or an effect
- **When** the engine writes each page, after writing it once already
- **Then** the write of 160 children allocates less than eight times what the write of 40 allocates, as the answer to whether the panel lifts its children (LAYOUT-104) is the panel's and is taken once for all of them in a write, where asking it again for every child walked every sibling against every style in scope (the app's and the theme's), growing with the square of the children's count: 14 MB of the 24 MB the engine's writes allocated on the Showcase crawl; neither page lifts a child.

*Precedent: Avalonia keeps on the parent, not on each child, whether its children paint out of their order (`Visual.HasNonUniformZIndexChildren`, updated when a child's `ZIndex` changes, read once when its children are sorted, `SortByZIndex`); the work is counted by what the write allocates rather than timed, as RENDERING-25 counts it, since a test may not wait on time (AGENTS.md).*

### LAYOUT-105: A focused control's ring is not covered by a later sibling

- **Given** a row holding a `Button` with `RenderTransform="scale(1)"` (Motion Lab's primary button) and, right after it, a lime `Border` as tall as the row that overlaps the button's last 6 px (`Margin="-6,0,0,0"`)
- **When** the button is focused from the keyboard in Chromium
- **Then** its focus ring, drawn inside the button's edge (FOCUS-60), is painted over the border that overlaps it, as Avalonia draws focus in its adorner layer above the panel's children: a lifted child that is or holds the focused element (`:focus-visible`, `:has(:focus-visible)`) takes the registered `--aioros-focus` property's 1 instead of 0 (`@property` without inheritance, so its siblings keep 0), and the page writes that rule once.

*Precedent: WCAG 2.2 2.4.11 Focus Not Obscured, Avalonia's `AdornerLayer` (the focus adorner over the visual tree), CSS Properties and Values API (`@property` with `inherits: false`).*

### LAYOUT-106: Later siblings paint over a box that paints with positioned elements

- **Given** a `Panel` holding a `TransitioningContentControl` with a `CrossFade` whose template draws a scaled red border and an ellipse (Aurora's backdrop), then a half transparent blue border and a text over it, and a `Panel` holding a blurred red border, then a blue border over it
- **When** Chromium paints the page
- **Then** the blue borders and the text paint over the red ones, as Avalonia paints a panel's children in their order: a child whose own element paints with the positioned elements (the transitioning control's `position:relative` box, a `filter` or a `mask`) lifts its siblings and itself to the layer LAYOUT-104 lifts a transformed child's to (`z-index:0` among overlapping children), so the lifted box is a stacking context that keeps the lifted elements of its template inside it; the web's pixels are the desktop render's: at most 3% of the sampled pixels differ.

*Precedent: CSS 2.1 Appendix E (positioned elements with `z-index: auto` and elements that form stacking contexts, as `filter` and `mask` do, paint after the in-flow blocks), CSS Grid and Flexbox (`z-index` makes an item a stacking context without `position`).*

### LAYOUT-107: The viewport is a page's available size

*Precedent: Avalonia arranges a window's content to the window's client size, so a root grid's star rows share the window's height and what they hold is clipped or overflows inside them, and a `StackPanel` measures its children with an unbounded height, so a stack bounded by its slot lets them overflow instead of shrinking them; the web's viewport is the window (`height:100dvh`, the dynamic viewport that follows a mobile browser's toolbars, as an app shell's `h-dvh` does), and an element overflowing it scrolls the document, as `overflow:visible` content extends the viewport's scrollable area.*

- **Given** a 300×300 page whose root is a `Grid` with two columns and no `RowDefinitions`, stacked below 200 px (`a:Web.StackBelow`), whose first column is a `Grid` with `RowDefinitions="Auto,*,Auto"` (Aurora's page): a header, a star row holding a `Panel` with `ClipToBounds="True"` whose stack of eight 40 px lines is taller than the row (Aurora's lyrics), and a 40 px transport; and a page whose root `StackPanel` holds a text and a 3000 px border
- **When** each page is served and laid out in Chromium
- **Then** the form holding the page is as high as the viewport (`height:100vh;height:100dvh`), a grid without row definitions has its one star row (`grid-template-rows:minmax(0,1fr)`, reset to content-sized rows where it stacks, so a page stacked below its breakpoint scrolls the document: at 150 px wide, with an 80 px border in its second column, the document is more than 500 px high), the inner grid's star row takes what the header and the transport leave, so the transport sits at the viewport's bottom and the lines are clipped by their panel, and the web's pixels are the desktop render's: at most 3% of the sampled pixels differ; the stack's border keeps its 3000 px (the stack's class `ks` keeps its children at their height, and the base styles keep what the body holds directly at its height, `:where(.aioros-body>*){flex-shrink:0}`, the root's own `flex` winning over it) and the document scrolls over it.

## Split script

### LAYOUT-62: Separators resize their tracks with the pointer and the keys

- **Given** a grid of three star columns with a separator as LAYOUT-59 writes it (step 5%, collapsing to 0, from 10% to 75%) and a second with a 10 px step
- **When** the first is dragged with the pointer by 40 px
- **Then** the first column grows by 40 px, the second shrinks by as much and `aria-valuenow` follows; dragged far it stops at 75%; then ArrowLeft moves it by 5%, ArrowUp moves nothing, Home and End move it to 10% and 75%, Enter collapses the first column to 0% and Enter again restores it, F6 moves the focus to the second separator and Shift+F6 back (wrapping), and ArrowRight on the second moves it by 10 px.

*Precedent: the WAI-ARIA window splitter pattern (arrows, Home and End, Enter to collapse and restore); react-resizable-panels 4.5.8 (pointer capture, F6 to the next separator of the group); Avalonia's `GridSplitter` drag.*

### LAYOUT-61: Moved separators keep their sizes across an answer

- **Given** a page whose separator was moved in the browser
- **When** a post's answer morphs the page
- **Then** the grid keeps its new tracks and the separator its `aria-valuenow`, rather than the rendered ones; the sizes are not posted (Avalonia's `GridSplitter` writes the definitions' lengths, but neither a definition bound to the model nor a library's size property is followed by the plan).

*Precedent: react-resizable-panels' layout kept by the client between renders (its `autoSaveId` storage); LiveView's `phx-update="ignore"` for client-owned attributes.*

### LAYOUT-87: A delayed separator posts its position once after a drag

- **Given** a separator marked `data-change data-delay="150"` holding its hidden field and a second separator holding one without
- **When** the visitor drags the first with the pointer and moves the second with an arrow key
- **Then** each field reads its separator's new `aria-valuenow`, the first is posted as a change (`_chg`) once, 150 ms after the drag ends, and the second waits for the form's next post.

*Precedent: the delayed text box (`data-delay`, LiveView's `phx-debounce`); the WAI-ARIA window splitter.*

## Shell

### LAYOUT-63: Library panels docked on the web

- **Given** a library's panel that arranges its children in its own code (Aioros.Cosmo's `c:SidebarProvider`: its sidebar at one side at its own width, the rest beside it) marked `a:Web.Layout="Dock"`, holding a 240 px side docked `Left` and a main area, and a second such panel whose side is docked `Right`, and a third without the hint
- **When** they are rendered
- **Then** the first two are written as a `DockPanel` is (LAYOUT-08): a grid of `auto minmax(0,1fr)` columns (`minmax(0,1fr) auto` for the right side) with the side in its own column at its width and the main area in the filling one, so neither covers the other; the third, whose own code arranges its children, places each where Avalonia arranged it (LAYOUT-121), the side at `left:0px` and 240 px wide.

### LAYOUT-64: Fixed widths in a row do not shrink

- **Given** a horizontal `StackPanel` inside a 32 px wide border that clips, holding a `Viewbox` 16 px wide and a text
- **When** it is rendered
- **Then** the viewbox's element keeps its 16 px (`flex-shrink:0`), as Avalonia's horizontal `StackPanel` measures its children with an unbounded width and never shrinks one with a width of its own; the text, with no width of its own, keeps its natural width as well, by its stack's rule rather than a style of its own (LAYOUT-71, LAYOUT-72), and is clipped by the border, as Avalonia clips it.

### LAYOUT-65: A scroll viewers thumb is its own

- **Given** a scroll viewer of its own theme (LAYOUT-60) whose bars' thumb is `#e5e5e5`, holding a Fluent scroll viewer of its own with a visible bar before its own bars in the visual tree (Aioros.Cosmo's Workspace inset holding its data table)
- **When** it is rendered
- **Then** its `scrollbar-color` is its own thumb's (`#e5e5e5 transparent`), never the nested viewer's, so the written look does not depend on which bars a nested list happened to realize first.

### LAYOUT-85: Bars hidden at rest show under the pointer and hide after their delay

- **Given** a scroll viewer of its own theme (LAYOUT-60) whose bars are hidden at rest (`Opacity` 0, shown while the viewer is under the pointer, as Aioros.Cosmo's scroll area and Radix's `type="hover"`) with `a:Web.ScrollbarHideDelay="600"`, a second such viewer without the hint, and a third whose bars show at rest
- **When** the page is rendered
- **Then** the first's thin bars are transparent at rest with a `scrollbar-color` transition delayed 600 ms and show the thumb's color under `:hover` at once (`transition-delay:0s`), the second's hide with no delay, and the third keeps the thumb's color at rest with no hover rule; in Chromium the first's computed `scrollbar-color` is transparent at rest and the thumb's under the pointer.

*Precedent: Radix ScrollArea's `type="hover"` and `scrollHideDelay` (600 ms), CSS Scrollbars' `scrollbar-color`, which Chromium transitions with a delay.*

## Slot layout

### LAYOUT-70: An aligned box is never wider than its slot

- **Given** a page 390 px wide holding a left-aligned `StackPanel` with `MaxWidth="880"` and a centered `StackPanel` with a 12 px margin on each side, each over a wrapping `TextBlock` of a sentence longer than the page and a `TextBlock` 560 px wide whose text is aligned right (Aioros.Cosmo's Gallery page column over a demo wider than a phone)
- **When** the page is laid out in the browser and by Avalonia
- **Then** each column is no wider than its slot, as Avalonia's `Layoutable.ArrangeCore` arranges an aligned element at the smaller of its slot and its desired size (written `max-width:min(880px,100%)`, less its margins): both sentences wrap inside the page (the centered one inside its margins), and the 560 px blocks keep their width, centered on their column and overflowing it on both sides as Avalonia arranges a stretched block of a fixed width (their text ending at 475 px), where a column grown to its widest child would end them at 560 and 572 px. A box of a fixed width, and the content of a scroll viewer, which Avalonia arranges at its extent, are left as they were.

## Row layout

### LAYOUT-71: A horizontal stacks children keep their width

- **Given** a page 300 px wide holding a horizontal `StackPanel`, stretched across it, of seven bordered items with 4 px between them, the first holding "<" and "Previous" and the last "Next" and ">" in horizontal stacks of their own (Aioros.Cosmo's pagination on a phone), together wider than the page
- **When** the page is laid out in the browser and by Avalonia
- **Then** every item keeps its natural width and no text runs into the next (at least 3 px between them), as Avalonia's `StackPanel` arranges each child of a horizontal stack at its desired width whatever the room (`StackPanel.ArrangeOverride`, 12.1.3), written `flex-shrink:0` for the stack's children by one rule of the stack (LAYOUT-72), where the browser would shrink them and let their text overlap.

### LAYOUT-72: A horizontal stack keeps its children widths without wrappers

- **Given** an `ItemsControl` whose items panel is a horizontal `StackPanel` with 4 px between its items, over two strings shown by a template of a bordered text (Lumen's label pills on `/projects`)
- **When** the page is rendered
- **Then**
  - The stack carries the shared class `hs`, whose one rule keeps its children at their width (`.c.hs>*` and the children of its `display:contents` items, `flex-shrink:0`, LAYOUT-71), and each item is written as before that rule: the item's border is its element, with no element for the item's content presenter.
  - Writing `flex-shrink:0` on each child instead gave every content presenter an element of its own, which made Lumen's `/projects` 2.4 KB larger and 9% slower (CI bench run 240).

## Scroll layout

### LAYOUT-80: A scroll viewer with a hidden bar scrolls without it

- **Given** a `ScrollViewer` 384 px wide whose horizontal bar is `Hidden` and vertical bar `Disabled` (Avalonia scrolls a hidden bar's axis without showing the bar, as `CanHorizontallyScroll` is true for every visibility but `Disabled`; Aioros.Cosmo's attachment group, shadcn/ui's `overflow-x-auto scrollbar-none`), holding a horizontal stack of three 300 px boxes, of Fluent's theme and of a library's own theme that frames its presenter in a `Border`, and a third viewer whose horizontal bar is `Hidden` and vertical bar `Auto`
- **When** they are rendered
- **Then** the first two scroll horizontally (`overflow-x:auto`) with no bar (`scrollbar-width:none`), and in Chromium their content keeps its 932 px and scrolls to its end; the third scrolls horizontally too and keeps its bars, since one of its scrolling axes shows a bar.

## Container query

### LAYOUT-81: A container query is written as a container rule

- **Given** a `Border` named as a container (`Container.Name="card"`, `Container.Sizing="Width"`) with 16 px of padding, holding a text hidden and a text given a 24 px left margin by a `ContainerQuery Name="card" Query="max-width:500"` in its styles
- **When** the page is written at the compile width and laid out at 400, 490, 510 and 800 px
- **Then** its element is an inline-size container named for it, the query's looks are written under `@container` with the query's width less the container's padding and border (`max-width:468px`, as CSS measures a container's content box and Avalonia its whole box), and Chromium shows the same texts at the same places as Avalonia at each width.

### LAYOUT-82: Combined queries and queries holding when written follow the container

- **Given** a container whose `ContainerQuery` combines widths (`min-width:600 and max-width:900, max-width:300`) and shows a text hidden outside it, and a second query holding at the compile width (`min-width:1000`) that hides another
- **When** the page is written and laid out at 250, 450, 700, 950 and 1100 px
- **Then** the text hidden at the compile width is written hidden and shown under the query, the query that holds at the compile width is written as `not (…)` around the looks it does not give, and Chromium shows the same texts at the same places as Avalonia at each width.

### LAYOUT-83: An aligned container takes its slot

- **Given** a container aligned left with a 500 px `MaxWidth` holding a right-aligned text and a query without a name (`max-width:450`, the nearest container's, as Avalonia's)
- **When** the page is laid out at 400 and 800 px
- **Then** the container takes its whole slot up to its `MaxWidth`, as Avalonia measures a container at its available width, rather than its content's width, and Chromium ends the text at the same place as Avalonia at each width (its end, which the alignment fixes, rather than its start, which also depends on the font's metrics).

### LAYOUT-84: A nested container follows the queries around it

- **Given** a container named `block` whose `max-width:450` query sets the margin of a container nested in it (named `inner`, as Aioros.Cosmo's `c:FieldGroup` inside its blocks' frame), and the nested container's own `min-width:300` query giving a text inside it a left margin and setting the nested container's own padding
- **When** the page is laid out at 300, 400 and 800 px (the outer query holding with the inner one failing, both holding, the outer failing)
- **Then** the nested container's margin follows only the outer query and its padding never changes, since a container query selects the nearest ancestor container and never the element itself (Avalonia's `ContainerQueryActivatorBase.GetContainer` walks `GetVisualAncestors`; CSS Containment 3's query container selection excludes the element), the text's margin follows the inner query in each state of the outer one, and Chromium shows the texts at the same places as Avalonia at each width.

### LAYOUT-100: A container query switches between two lists

- **Given** a container named `cards` (`Container.Sizing="Width"`) whose styles hide `ItemsControl.narrow` outside any query and, under `ContainerQuery Name="cards" Query="max-width:560"`, show `ItemsControl.narrow` and hide `ItemsControl.wide`, holding both lists in one `Grid` cell
- **When** the page is laid out at 400, 550, 570 and 800 px
- **Then** one list shows at a time, the narrow one only while the container is at most 560 px wide, and Chromium shows the same texts at the same places as Avalonia at each width.

### LAYOUT-101: A bound class under a container query takes each class's look

- **Given** a container named `heat` whose `ContainerQuery Name="heat" Query="max-width:520"` hides `TextBlock.older`, holding a text whose `Classes.older` binds a flag of the model
- **When** the plan is compiled with the flag set and rendered with it set and unset, and compiled with it unset and rendered both ways
- **Then** the plan and the plans file write what Avalonia renders for each model: the text with the class carries the rule hiding it under `@container`, and the text without it does not, whichever value the plan was compiled with (found in [#42](https://github.com/singularengine/aioros/issues/42)).

### LAYOUT-102: An empty list's item takes the looks of the container query around it

- **Given** a container named `heat` whose `ContainerQuery Name="heat" Query="max-width:520"` hides `TextBlock.full`, holding a list bound to the model whose item template shows its name in a `TextBlock.full`
- **When** the plan is compiled from a model whose list is empty and rendered for a model whose list holds two lines
- **Then** the plan and the plans file write what Avalonia renders: each line's text carries the rule hiding it under `@container`, as the stand-in item the plan learned the template from is traced in each state of the query and written as the same control (found in [#42](https://github.com/singularengine/aioros/issues/42)).

### LAYOUT-252: A rule a container query changes is written under the query's container rule

*Precedent: CSS Containment Level 3 evaluates every `@container` rule against the container's current size (§ 6.1, "Container Queries"), and Avalonia's `ContainerQuery` applies its setters whenever the container's arranged width meets the query (Avalonia 12.2.1 `src/Avalonia.Base/Styling/ContainerQuery.cs`), so every output a setter changes must follow the width, not only the root's look. The traces recorded only the style text `Root` writes; a writer's rule (`AddRule`), keyed by a name of its own, stayed at the compile width, as a split view's pane length and display mode (NAVIGATION-147, NAVIGATION-154) did before they were moved into the look one by one. Every control's output is now recorded in each state of the queries around it and compared with its final write.*

- **Given** a width container named `card` whose style gives a `SelectableTextBlock.s` a blue selection brush and whose `ContainerQuery Name="card" Query="max-width:500"` gives it a red one
- **When** the page is planned and laid out in Chromium at 400 and at 800 px
- **Then** the plan is reusable without a warning, the text's element carries a class of its own (`q…`) in place of the selection rule's, written under `@container a-card (max-width:500px)` with the red background and under `@container a-card not (max-width:500px)` with the blue one, and Chromium's `::selection` background of the text is red at 400 px and blue at 800 px.

### LAYOUT-253: A drawing whose size alone a container query changes takes each size from a rule

*Precedent: CSS sizes an `<svg>` by its `width` and `height` properties over its presentation attributes (SVG 2 § 8.2, "The width and height properties"), and a drawing stretched over its viewBox (`preserveAspectRatio="none"`) scales with them, as Avalonia's `Path` with `Stretch="Fill"` stretches its geometry over the size a setter gives it (`src/Avalonia.Controls/Shapes/Shape.cs`, `CalculateSizeAndTransform`). Found in the review of the lab's Burner, whose drawings kept their compile-width size on the web.*

- **Given** a width container whose style gives a `Path.s` stretched to fill, 40 px high, a width of 120 px, and whose query below 500 px gives it 70 px
- **When** the page is planned and laid out in Chromium at 400 and at 800 px, beside Avalonia's renders
- **Then** the plan is reusable without a warning, the drawing's `<svg>` carries a class written under the query's `@container` rules with each state's size, and its width is 70 px at 400 px and 120 px at 800 px on both targets.

### LAYOUT-254: An attribute a container query changes is reported at its element

*Precedent: CSS cannot change an element's attributes under `@container` (CSS Containment Level 3 § 6, which queries style rules only), so what a writer writes as an attribute in one state only cannot follow the container's width on the web; the build says so where the XAML can be changed, as Razor and the XAML compilers name the element they reject (ENGINE-996).*

- **Given** a width container whose style gives a rounded `Rectangle.s` with a gradient stroke 120 by 130 and whose query below 500 px gives it 70 by 80, drawn as SVG with the geometry of its size
- **When** the page is planned
- **Then** its warnings hold `AIOROS108` with the rectangle's file, line and column, naming the query (`max-width:500`), the container (`card`), the first attribute that differs (`viewBox`) and the `Rectangle`, and saying that the web keeps what it writes at the compile width.

### LAYOUT-255: A text a container query changes is reported at its element

- **Given** a width container whose style gives a `ToggleSwitch` the on content `Yes` and whose query below 500 px gives it `Y`
- **When** the page is planned
- **Then** its warnings hold `AIOROS108` with the toggle switch's file, line and column, naming the query and saying that it changes the text the `ToggleSwitch` writes.

### LAYOUT-256: Elements a container query changes are reported at their element

- **Given** a width container whose style gives a `ContentControl.s` a content template of one text and whose query below 500 px gives it a template of a panel of two texts
- **When** the page is planned
- **Then** its warnings hold `AIOROS108` with the content control's file, line and column, naming the query and saying that it changes the elements the `ContentControl` writes.

### LAYOUT-257: A wrapper a container query gives a box keeps its element at every width

*Precedent: a wrapper that adds nothing to its only child is written as the child alone (`ContainerWriter.PassThrough`), so a `Border` whose padding only a container query gives was an element in the query's state and nothing at the compile width, and the web, which writes the compile width's elements, lost the padding where the query holds. An empty box adds nothing to its child, as CSS lays out a block with no padding, border or margin around it, so the wrapper keeps its element in every state once any state gives it a box. Found by the container query comparison of the lab's Jury, whose page frame's padding comes from a query.*

- **Given** a width container whose query below 700 px gives a `Border.frame` holding one text a padding of 40, which it has none of otherwise
- **When** the page is planned and laid out in Chromium at 500 and at 900 px, beside Avalonia's renders
- **Then** the plan is reusable without a warning, the border is an element at both widths, and the text starts 40 px in at 500 px and at 0 at 900 px on both targets.

### LAYOUT-258: A text a container query sizes by its content takes its widest line at that width

*Precedent: the fit module narrows a wrapping text in a box sized by its content to its widest line, as Avalonia's `TextBlock` desires it (LAYOUT-235), by a mark the writer gives the text where its box is sized by its content. A container query that sizes the box by its content at one width only gave the mark in that state alone, an attribute CSS cannot vary under `@container`. The fit module lets a marked text stretch again to the room its box takes (LAYOUT-235), so the mark is written in every state once one state gives it. Found by the container query comparison of the lab's Bothy, whose booking form is sized by its text below 600 px only.*

- **Given** a width container whose query below 700 px resets the width of a left-aligned bordered card, 300 px otherwise, to `NaN`, the card holding a text wrapping at 200 px and a right-aligned text "End" under it, and a second card the other way round, sized by its content above 700 px and 300 px wide below, ending in "Close"
- **When** the page is planned and laid out with the fit module in Chromium at 500 and at 900 px, beside Avalonia's renders
- **Then** the plan is reusable without a warning, and "End" and "Close" end where the desktop ends them at both widths, within 2 px.

### LAYOUT-259: A field a container query sizes by its text takes its text's width at that width

*Precedent: a text field without a width of its own is sized to its text by a class (`fs`, `field-sizing:content`), as Avalonia measures a text box by its text (TEXT-237), a width the field's class sets winning over it. A container query that resets a field's width at one width only gave the class in that state alone, which CSS cannot vary under `@container`; as a width of the field's own overrides the class, the class is written in every state once one state gives it. Found by the container query comparison of the lab's Claim, whose claimant field is 280 px wide above 600 px and sized by its text below.*

- **Given** a width container whose query below 700 px resets a text box's width, 280 px otherwise, to `NaN`, the box holding "Ada" in a horizontal stack before a text "After"
- **When** the page is planned and laid out in Chromium at 500 and at 900 px, beside Avalonia's renders
- **Then** the plan is reusable without a warning, and "After" starts where the desktop starts it at both widths, within 2 px.

### LAYOUT-260: A stack a container query turns keeps its children at their size either way

*Precedent: a stack panel's children keep their size along its orientation, as Avalonia's `StackPanel` measures each with an unbounded length, by a class of the stack's orientation (`hs` across, `ks` down) whose rule was kept under another name, so the comparison saw a class with no rule of its own change between the states. Named after its class, as the sheet's other rules are, the class is a rule the query varies like any other. Found by the container query comparison of the lab's Jack, whose choices turn from a row to a column below 600 px.*

- **Given** a width container whose query below 700 px turns a horizontal stack of "One" and "Two" vertical
- **When** the page is planned and laid out in Chromium at 500 and at 900 px, beside Avalonia's renders
- **Then** the plan is reusable without a warning, and "Two" is where the desktop places it at both widths, within 2 px: under "One" at 500 px, beside it at 900 px.

### LAYOUT-261: A row a container query recycles is compared for its own item

*Precedent: a data grid recycles its row containers for other items as it lays its rows out again (Avalonia's `DataGridRowsPresenter` reuses a row the viewport no longer shows), and the writer lays a grid out tall enough for its rows on each write (`DataGridWriters.Realized`), so a trace at another width, whose rows wrap their details to other heights, can give an item another row container than the final write gives it, and the two writes of one container differ in their item, not in the query. A list's item containers are named by their index while a panel around is written, so a trace and the final write meet an item's controls under one name; the grid's rows are named by their index the same way. Found by the container query comparison of the lab's Piste, whose rows were seen swapping their text between widths.*

- **Given** a width container whose query below 900 px resets the width of a data grid, 640 px otherwise, that lists thirty bottles without a binding, each row's details a text that wraps when the grid is narrow
- **When** the page is planned
- **Then** no AIOROS108 warning is reported, and the grid writes its thirtieth bottle.

### LAYOUT-264: A value read again as a new instance is the same case

*Precedent: a case is compared by the values it is written for, and a binding reads a value again on each render: a flag a class is bound to (`Classes.urgent`) is boxed again, so two reads of one value are two instances, and a case compared by reference took the same item's write in two query states for two cases, leaving its texts and marks unmatched. Values are compared by `Equals`, as Avalonia compares a property's old and new value before raising its change. Found by the container query comparison of the lab's Tumbler, whose call-outs, bordered by a class bound to their urgency, kept their page on the engine at 390 px.*

- **Given** a width container whose query below 900 px resets the width of a page that holds a list of two call-outs, each bordered by a class bound to its urgency, with a link to its customer and a wrapping text of its problem
- **When** the page is planned
- **Then** the plan reproduces Avalonia's render without a warning.

### LAYOUT-263: A value a plan writes a control for is compared for that value

*Precedent: the plan writes a control once per value of a binding it learns (`LearnedValues`, a brush a converter gives a wine's style), the values gathered from the controls in the order the visual tree holds them, which a recycled grid orders otherwise in a trace at another width. Matched by the order of its writes, a control's write for one value met another value's, and the comparison saw a brush change that only the order of the values did. Each write is matched by the case the plan's expansions write it for, each expanded property with its value, as the plan picks a case by its value on each render. Found by the container query comparison of the lab's Cellar, whose wine dots and detail border, coloured by a style converter, were reported at 390 px where the web matched the desktop.*

- **Given** a width container whose query below 900 px resets the width of a sortable data grid of thirty bottles in a collection view grouped by style, the first selected, with details under the selected row, each row's dot and a detail border above coloured through a converter of the bottle's style
- **When** the page is planned
- **Then** the plan is reusable without a warning.

### LAYOUT-262: A popover after one a container query hides keeps its own name

*Precedent: the plan names each popover, menu and tooltip by its place in the page (`m1`, `m2`), and a control that refers to its popover writes that name (`popovertarget`, `aria-describedby`, `anchor-name`). A popover a container query hides in one state is not written there, so the popovers after it are numbered from another place in that state, and the comparison saw the control's names change, which only the plan's numbering does. Each state's names are left out of the comparison, and the web keeps the final write's names, which its popovers carry. Found by the container query comparison of the lab's Rota, whose split button and "Pass it on" tooltip follow a list of people hidden below 760 px.*

- **Given** a width container whose query below 700 px hides a border with a tooltip, followed by a button with a tooltip
- **When** the page is planned
- **Then** the plan is reusable without a warning, and the button names the tooltip written after it.

## Aspect ratio

### LAYOUT-94: An aligned ratio takes its slot up to its max width

Given, in a 510 px column, borders with `a:Web.AspectRatio="1.7778"` and no width of their own (a library panel that keeps a ratio in its own layout, Aioros.Cosmo's `c:AspectRatio` as sidebar-13's tiles), one aligned left with a `MaxWidth` of 768 and one aligned left with a `MaxWidth` of 300, when the page is rendered, then each is as wide as its slot up to its `MaxWidth` (`width:100%` beside its `max-width`), at its start, so Chromium lays them out 510 by 287 px and 300 by 169 px as Avalonia does, never collapsing to the width of its empty content.

*Precedent: Radix's `AspectRatio` (a `width:100%` wrapper), Avalonia's `ArrangeCore` (a left-aligned control arranged at its desired size, which a ratio panel measures as its slot).*

## Dock spacing

### LAYOUT-95: A dock panel without a filling child has no spacing after its last

- **Given** a `DockPanel` with `VerticalSpacing="8"`, `HorizontalSpacing="8"` and `LastChildFill="False"` holding two 20 px borders docked at the top and one docked at the bottom, sized by its content, and the same panel 200 px tall, and a row of the same kind with two 20 px borders docked left and one right
- **When** Chromium lays them out
- **Then** the first is 76 px tall with its bottom border at 56 px (one spacing between neighbours, none after the last, as Avalonia measures a dock panel without a filling child), the second keeps its tops at 0 and 28 px and its bottom border at 180 px, and the row is 76 px wide.

*Precedent: Avalonia's `DockPanel.MeasureOverride` (the spacing after the last docked child taken off when no child fills).*

## Themes the model chooses

### LAYOUT-108: Theme scopes switched through a converter follow the model

- **Given** a `ThemeVariantScope` whose `RequestedThemeVariant` is bound to a `bool` through a converter giving the light or the dark variant (Mission Control's theme switch), around a border painted by a theme resource, a text and a button
- **When** the page is compiled for the dark model and rendered for the light one, also from the plans file
- **Then**
  - The plan is reusable: it learns one body for each value of the binding's source (true, false and null for a `bool`, every value of an enum), each written with the variant the converter gives it, so each render writes the scope's variant, and the light page matches its desktop render within 3% of its pixels.
- **Given** the same scope bound from a text through a converter the plans file cannot rebuild (one with a setting)
- **Then** the plan is not reusable and its failure says its source is not a bool or an enum, whose values the plan cannot list, and the plans file cannot rebuild its converter (a text whose converter can be rebuilt is LAYOUT-200).

*Precedent: the learned variants of a bound `ThemeVariant` (LearnedValues), which take the app's declared variants; a converter's domain is its source's.*

### LAYOUT-109: A layout transform's scale the model gives is laid out as Avalonia lays it out

*Precedent: found in Atlas, whose zoomed map landed off its slot (`transform-origin` at the child's center in a box centering it) and sent the page to the engine for its bound `ScaleTransform`; Avalonia's `LayoutTransformControl` measures the transformed child's bounds and arranges the child at its own size with its transform about its corner (`TransformRoot.RenderTransformOrigin` 0,0), moved to the corner of those bounds.*

- **Given** a `LayoutTransformControl` whose `ScaleTransform` takes `ScaleX` and `ScaleY` from the model around a 200 × 100 child, followed by a box, and one scaling its child by a constant 0.5
- **When** the page is compiled for one model and rendered for another, also from the plans file
- **Then** the plan is reusable and writes the box's size as the child's size times each scale (`width:calc(200px*0.75)`) and the child's `transform:scale(0.75,0.75)` about its corner as slots, the same HTML as a page compiled with that model, and the second model's page matches its desktop render within 3% of its pixels, the child at the box's corner and the following box right after it; around a child with no fixed size the bound scale keeps failing the plan with the reason named.

### LAYOUT-110: A scroll viewer's offset the model gives scrolls the browser's viewer

*Precedent: found in Atlas, whose map stayed at its top left after the model scrolled it to a place, and whose page went to the engine for `ScrollViewer Offset="{Binding Offset}"`; Avalonia's `Offset` binds one way by default (`ScrollViewer.OffsetProperty` registered `BindingMode.OneWay`), scrolls when the value changes and coerces it to the extent, as the browser clamps `scrollLeft` and `scrollTop`.*

- **Given** a 100 × 80 `ScrollViewer` around a larger box whose `Offset` is bound to the model
- **When** the page is compiled for one model and rendered for another, also from the plans file, and laid out in Chromium with the framework's scroll module
- **Then** the plan is reusable and writes the offset as a slot of the viewer's scrolling element (`data-aioros-offset="40,30"`), the same HTML as a page compiled with that model; the module scrolls the element there (`scrollLeft` 40, `scrollTop` 30), and leaves the visitor's own scrolling alone while the offset it carries does not change.

### LAYOUT-111: Children that overlap paint in their order whatever they hold or focus

*Precedent: found in Ledger, whose focused field's scroll viewer rose over its confirmation mask (the layer LAYOUT-105 gives a focused lifted child), in Pulse, whose room pills painted over the thread panel after them at 390 px, and in Aurora, whose transformed backdrop covered the page after it: CSS paints positioned boxes and stacking contexts after the boxes that are not positioned (CSS 2.2 Appendix E), where Avalonia paints a panel's children, and all they hold, in their order, `ZIndex` ordering siblings only. A `z-index:0` on each child of a grid or panel makes each a stacking context of the same layer, painted in their order.*

- **Given** a grid holding a row with a `Button` whose `RenderTransform` is `scale(1)` beside a lime `Border`, and after the row, in the same cell, a red `Border` over it
- **When** the button is focused from the keyboard in Chromium
- **Then** the red border still covers the button, as on the desktop: the grid's children, one of which holds a transformed box, are written `z-index:0` without the focus's rise, which the row's children beside each other keep.

### LAYOUT-112: A page stacked below its breakpoint is a document that scrolls

*Precedent: found in Atelier, whose `Auto,*,Auto` page drew its saved looks over its stacked stage at 390 px, and in Atlas, whose stacked map started under the viewport with no way to scroll to it. A stacked page on the web is a document that scrolls, as an app shell's `h-dvh` becomes the content's height on a phone (shadcn/ui's sidebar blocks: `h-svh` from `md`, `min-h-svh` below); the panel of a shell's own scroll container keeps a screen's height, as a map or a feed does when a mobile layout stacks it (`h-dvh` on the stacked panel). Avalonia has no breakpoints, so the decision is the web's (see the architecture's decisions).*

- **Given** a page whose root grid has rows `Auto,*,Auto`, its star row holding a grid of two columns stacked below 600 px, each column a 300 px border, and its last row a 40 px red border; and a page whose root grid of columns `200,*`, stacked below 600 px, holds a 600 px border and a panel with a `ScrollViewer` of 2000 px of content
- **When** Chromium lays the pages out 390 px wide and 500 px high, and the first 800 px wide
- **Then** at 390 px the red border starts where the stacked second column ends (640 px) and the document scrolls to 680 px, as the grids holding the stacked grid take their content's height; at 800 px the red border ends at the viewport's bottom (500 px), the star row unchanged; and the stacked scroll viewer starts at 600 px, 500 px high (the viewport's), in a document 1100 px high.

### LAYOUT-113: A shell's scroll viewer overlays its bar as Avalonia's hiding one does

*Precedent: found in Prism, whose root `ScrollViewer` lost a classic scroll bar's 15 px on the web and wrapped the fourth of four KPI cards that fit one row on the desktop. Fluent's `ScrollViewer` hides its bars (`AllowAutoHide`, true by default) and draws them over the content, a thin thumb that shows while the pointer moves over it; the web's overlay scroll bars (macOS, iOS, Android) take no width either, and on a classic one the viewer draws its own thumb, moved by its scroll timeline (`animation-timeline:scroll()`, Scroll-driven Animations), as Fluent's thin indicator. A viewer with `AllowAutoHide="False"`, whose bar takes its width on the desktop, keeps the browser's.*

- **Given** a page whose root `ScrollViewer` holds four 100 px cards in a `WrapPanel` over 1200 px of content, and the same page with `AllowAutoHide="False"`
- **When** Chromium lays the pages out 400 px wide with classic scroll bars, scrolls the first to its end and moves the pointer over it
- **Then** the first viewer is 400 px wide inside (`vo`: `scrollbar-width:none`) and its cards fit one row, its thumb is drawn at the viewer's right edge by its bottom and not by its top, and the second viewer keeps the browser's bar, its cards wrapping; the rules that hide the bar and draw the thumb hold only under `@supports (animation-timeline:scroll())`, so a browser without scroll timelines keeps its own bar, which moves with the viewer, where a thumb it could not move would be wrong. A shell's viewer that follows its end (`a:Web.FollowsEnd`, `ff`) keeps its `::before` as the spacer that holds short content at its top (`flex-grow:1`) and draws the thumb as its `::after`, at its bottom while it is at its end and at its top once scrolled to its start. Dragging the thumb and pressing its track is SSR-650.

### LAYOUT-114: Items a list holds in an overlapping cell paint in their list's turn

*Precedent: LAYOUT-111 judged a list by its panel alone, so a transformed or filtered item of a list in a grid's cell painted over the cell's later siblings; Avalonia paints the list, and every item it holds, in the list's turn (CSS 2.2 Appendix E's layer of positioned boxes, as LAYOUT-111). Only what an item's template sets counts, not a look a state gives it, which differs between the item the plan learns the template from and the model's items.*

- **Given** a grid holding an items control whose item template holds a border the model colors with `RenderTransform="rotate(10deg)"`, and after it, in the same cell, a lime `Border` over it
- **When** the page is compiled for one model and rendered for another, also from the plans file, and laid out in Chromium
- **Then** the plan is reusable, the same HTML as a page compiled with that model, the grid's children are written `z-index:0`, and the lime border covers the turned item, as on the desktop.

### LAYOUT-115: A list lifts its overlapping siblings by its template, whatever items the model gives

*Precedent: found in Atlas, whose map page lost its plan at warm-up: its place list's thumbs had a transform only in one of the two compiles the self-check makes. Avalonia's transform animator gives every control of the type a style's key frames animate (`Border`, for its pins) a `TransformGroup` of its own when the style attaches, at rest, and LAYOUT-114 read the list's realized items, so the lift followed when that happened and how many items the model gave (none in an empty list). Avalonia paints the list and all it holds in its own turn whatever its items; the plan is the template's, so whether the list's siblings are lifted is read from its item templates, each built on its own, as React keys a list's layout by its component rather than its rows. Neon's plans showed the same inside an item: its featured plan's button takes `Button.cta`, whose style sets a transform, by a bound class.*

- **Given** a grid whose second row is an items control whose item template holds a border set to `rotate(10deg)`, under a border holding a text in its first row, and a model with two items and one with none
- **When** the page is compiled for the first model and rendered for both, also from the plans file
- **Then** the plan is reusable and writes the same HTML as a page compiled with each model, the grid's children lifted (`z-index:0`) for both, the empty list's included.
- **Given** the same grid whose item template's border sets no transform, beside a `Border.pin` a style animates with key frames on `RotateTransform.Angle`, which gives the grid's first border the animator's group at rest
- **When** the page is compiled for the first model and rendered for both
- **Then** the plan is reusable, the same HTML as a page compiled with each model, and no child of the grid is lifted: the animator's group at rest moves nothing.
- **Given** an items control whose item template is a panel holding a border and a button whose class `cta` the item binds (`Classes.cta="{Binding On}"`), which a style `Button.cta` gives `RenderTransform`, the first item's class on and the second's off (Neon's featured plan)
- **When** the page is compiled for one model and rendered for another
- **Then** the plan is reusable, the same HTML as a page compiled with each model, and the border is lifted in every item: a style a bound class would apply counts for every item, whichever value its model gives.
- **Given** an items control whose item template is a grid of a border and a text, the border holding a `Panel` whose class `live` the item binds (`Classes.live="{Binding On}"`) and, in it, an `Ellipse.ping` that `Panel > Ellipse.ping` hides and `Panel.live > Ellipse.ping` shows and scales with key frames, the first item's class on and the second's off (Cpanel's session dots)
- **When** the page is compiled for one model and rendered for another
- **Then** the plan is reusable, the same HTML as a page compiled with each model, and the grid's children are lifted (`z-index:0`) in every item: an element a style a bound class would apply shows counts as shown for every item, whichever value its model gives.
- **Given** an items control whose item template is a grid of an `Ellipse.hd` and a text, the ellipse's class `on` bound to the item (`Classes.on="{Binding On}"`) and `Ellipse.hd.on` giving it a `DropShadowEffect`, the first item's class on and the second's off (Cpanel's handoff rows)
- **When** the page is compiled for one model and rendered for another
- **Then** the plan is reusable, the same HTML as a page compiled with each model, and the grid's children are lifted (`z-index:0`) in every item: an effect or an opacity mask a style a bound class would apply counts for every item, as a transform does.

### LAYOUT-116: A header stacked below its breakpoint only grows taller

*Precedent: Avalonia's `DockPanel` gives the room left by its docked edges to its last child whatever an edge's height; LAYOUT-112 makes the page a document only when the stacked grid holds the page; found in the lab's Calendar, whose page went black below 760 px.*

- **Given** a `DockPanel` whose top edge is a grid of a title and a button with `a:Web.StackBelow="760"`, filled by a blue border
- **When** it is laid out in Chromium at 700×600 and at 900×600
- **Then** at 700 px the button sits below the title and the blue border fills from the header's bottom to 600 px, the document not scrolling; at 900 px the button sits beside the title and the border fills the rest the same way.

### LAYOUT-117: A uniform grid's rows are equal

*Precedent: Avalonia's `UniformGrid` measures every cell at the size of its largest child and arranges `Rows` rows of equal height; CSS Grid's `1fr` rows in a grid of indefinite height each take the largest row's content height; found in the lab's Calendar, whose month rows were 118 to 185 px on the web and all 146 px on the desktop.*

- **Given** a `UniformGrid` with two columns and three rows in a stack, one cell 80 px tall and the others 20 px, and one 300 px tall with `Rows="3"` and two children
- **When** they are laid out in Chromium
- **Then** each row of the first is 80 px tall, and each row of the second 100 px, its empty third row kept.

### LAYOUT-118: A later child of a panel covers what an earlier one positions

*Precedent: Avalonia draws a panel's children in order, each over the ones before it, whatever they hold; CSS paints a positioned descendant (a sticky split view pane) over later unpositioned siblings unless each child is its own stacking context (CSS 2's Appendix E, `isolation`); found in the lab's StudioShell, whose About scrim left the pane and the menu bright.*

- **Given** a `Panel` holding a shell (a dock panel of a 33 px menu over a split view whose pane is open inline) and a half-transparent border after it holding a centered "Scrim" text
- **When** it is laid out in Chromium at 1200×800
- **Then** the topmost element over the pane, over the menu and over the content is the scrim.

### LAYOUT-119: A scroll viewer in a box of fixed height scrolls inside it

*Precedent: Avalonia measures a scroll viewer with the finite height its ancestors hand down and scrolls what is taller, clipping it; CSS needs `overflow:auto` on the box for the same (shadcn's `ScrollArea` in a sized container); found in the lab's Folio, whose export preview spilled over the dialog's buttons.*

- **Given** a dialog's vertical stack holding a border `Height="200"` around a Fluent scroll viewer of a long wrapped text, followed by a button, and, in the same stack, a scroll viewer around a short text with no bounded ancestor below the stack
- **When** the page is laid out in the browser
- **Then** the first viewer's box scrolls vertically (`overflow-y:auto`, its scroll height above its client height) and the border stays 200 px tall, so the button below it is what the pointer finds; the second viewer does not scroll (`overflow-y:clip`, the clip every templated control has, LAYOUT-265), as Avalonia measures it with an infinite height.

### LAYOUT-120: A scroll viewer's offset the page's code sets as it loads scrolls the browser's viewer

*Precedent: found in the lab's Calendar, whose day opened at 01:00 on the web and at 08:00 on the desktop, its code setting the hours viewer's `Offset` in its `Loaded` handler; Avalonia raises `Loaded` after the first layout (`DispatcherPriority.Loaded` runs after the layout pass), so the offset is coerced to a real extent, and the value set before an extent exists is coerced again as the extent changes (`ScrollViewer.OnPropertyChanged` calls `CoerceValue(OffsetProperty)` on `Extent` and `Viewport`), Avalonia 12.2.1; a load-time `ScrollToEnd` is followed the same way (GENERATOR-448).*

- **Given** a page whose code-behind sets a 200 px `ScrollViewer`'s `Offset` to `0,700` in the viewer's `Loaded` handler, around a 2000 px box, and a second viewer of the same size whose offset nothing sets
- **When** the page is rendered
- **Then** the first viewer's scrolling element carries `data-aioros-offset="0,700"`, which the scroll module scrolls it to as for a bound offset (LAYOUT-110), and the second carries no offset.

## Lab layouts

### LAYOUT-121: A panel of the app's that arranges its children in its own code is written where it places them

*Precedent: Avalonia lays a panel's children out by its `MeasureOverride` and `ArrangeOverride`, code the browser cannot run; the page is laid out on the server at its viewport before it is written, so the arranged bounds are known, as React Native Web and Flutter's HTML renderer place what their own layout computed with absolute positions; found in the lab's Mise, whose masonry of recipe cards was one stacked cell on the web.*

- **Given** an app's `Panel` 300 px wide whose `ArrangeOverride` places four children of 40, 60, 50 and 30 px in two columns, each in the shorter one
- **When** it is rendered
- **Then** its element is `position:relative` at its arranged height of 90 px, and each child's element is `position:absolute` at the left, top, width and height the arrange gave it (the fourth at `left:150px;top:60px;width:150px;height:30px`); the same panel without a width of its own warns that the web places its children where Avalonia arranges them at the page's size and `they do not follow another width`; and as the items panel of a list bound to the model it fails the plan with `places the items of a bound list in its ArrangeOverride`, so the engine writes each render's items where the panel places them.

### LAYOUT-122: A control that draws itself is drawn at the size Avalonia arranges it

*Precedent: a control with only `Render` and no `MeasureOverride` desires nothing, and Avalonia draws it at the size its parent arranges it (its cell, its stretched width); found in the lab's Vital (rings in a 380 px panel drawn 0×0), Darkroom (a histogram 110 px high drawn 0 px wide in a 290 px panel) and Ticker (a chart in a `*` row drawn at the window's 1280×800).*

- **Given** a self-drawn control with no size in a 380×380 panel, one with `Height="110"` stretched in a 300 px wide stack, one in the `*` row of a 500×300 grid under a 20 px `Auto` row, and one 40 px high stretched across the page
- **When** they are rendered
- **Then** their drawings are 380×380, 300×110 and 500×280 (`<svg width height viewBox>`), each `overflow="visible"` as Avalonia does not clip a control's drawing to its bounds unless it sets `ClipToBounds`, the stretched ones carry `max-width:100%;height:auto` so they follow a narrower viewport, and the one no fixed width holds is `width:100%;height:auto` and marked with the event its width is posted in (`data-aioros-events="w"`, LAYOUT-129), without a warning.

### LAYOUT-123: A list item's width and margin from a style are written

*Precedent: Avalonia's `ListBoxItem` is a box like any other, its `Width`, `MinWidth`, `MaxWidth` and `Margin` set by the app's styles; found in the lab's Pulsar (a 46 px wide pad item drawn full width) and Darkroom (thumbnails in a `UniformGrid` without their 8 px gaps).*

- **Given** a `ListBox` whose items a style gives `Width="46"`, `MinWidth="40"`, `MaxWidth="60"` and `Margin="0,0,8,8"`
- **When** it is rendered
- **Then** each item's element carries `width:46px`, `min-width:40px`, `max-width:60px` and `margin:0px 8px 8px 0px`.

### LAYOUT-124: A toggle's content alignment places its content

*Precedent: Avalonia's `ContentPresenter` arranges the content at `HorizontalContentAlignment` and `VerticalContentAlignment`, filling the toggle where they are `Stretch`; found in the lab's Pulsar, whose step lights stretched over the pad on the desktop and stood as a dot in its corner on the web.*

- **Given** a `ToggleButton` 56 px square with both content alignments `Stretch` holding a border without a size, and one with `Right` and `Bottom`
- **When** they are rendered
- **Then** the first is `display:inline-grid;justify-items:stretch;align-items:stretch`, so its border fills its content box, and the second is a flex box with `justify-content:flex-end;align-items:flex-end`.

### LAYOUT-125: A transitioning content control's padding is written

*Precedent: `TransitioningContentControl` is a `ContentControl`, whose template insets its presenters by `Padding`; found in the lab's Arcade Hub, whose hero lost its 28 px inset on the web.*

- **Given** a `TransitioningContentControl` with `Padding="28,20"` around a text
- **When** it is rendered
- **Then** its element carries `padding:20px 28px 20px 28px`.

### LAYOUT-126: A grid of fixed and automatic tracks packs them at its start

*Precedent: Avalonia's `Grid` gives `Auto` and pixel tracks their size and leaves what is left over after the last one when no track is `*`; CSS Grid stretches `auto` tracks over the free space (`align-content:normal`), which `align-content:start` and `justify-content:start` turn off; found in the lab's Intake, whose form rows grew to fill the card.*

- **Given** a grid of two `Auto` rows and `*,24,*` columns, holding text boxes, in a panel stretched to a scroll viewer's height, and a grid whose columns are all `Auto`
- **When** they are rendered
- **Then** the first grid carries `align-content:start` and no `justify-content`, the second `justify-content:start`, and a grid with a `*` row carries neither on its rows.

### LAYOUT-127: A field with a margin stays inside its cell

*Precedent: Avalonia arranges a control in its slot less its margin; a field's `width:100%` puts its margins outside its cell, which `width:stretch` (`-moz-available`) keeps inside; found in the lab's Darkroom, whose split slider with `Margin="16,0"` ran 32 px over the "After" label.*

- **Given** a grid of `Auto,*,Auto` columns, 720 px wide, holding a text, a slider with `Margin="16,0"` and a text
- **When** it is laid out in Chromium
- **Then** the slider's box starts 16 px after the first text and ends 16 px before the last.

### LAYOUT-128: An element's adorner is laid over it

*Precedent: Avalonia's `AdornerLayer.Adorner` puts a control in the window's adorner layer, arranged to its element's bounds and drawn above it; CSS anchor positioning (`anchor-name`, `position-anchor`, `anchor()`, `anchor-size()`) places a box on another wherever the layout puts it; found in the lab's Haven, whose rooms' dimension tags were missing on the web.*

- **Given** a 120×80 border holding an `AdornerLayer.Adorner` panel of a tag at its top center and one at its right, and a list whose items are adorned borders
- **When** they are rendered, the list compiled for two items and rendered for three
- **Then** the border's element carries an `anchor-name`, and right after it a box with that `position-anchor`, `top:anchor(top);left:anchor(left);width:anchor-size(width);height:anchor-size(height)` holds the adorner's tags, written as its panel lays them out; the list's plan is reusable and writes what the engine writes, every item named alike.

### LAYOUT-129: A control that draws itself across the page is drawn again at the browser's width

*Precedent: Avalonia runs a control's `Render` again whenever its parent arranges it at another width, so a chart keeps its axis 34 px in, its strokes and its labels at their size at any width; no scaling of one recording does that (`preserveAspectRatio="none"` stretches the labels and the margins). The browser lays the control out at its own width and posts it where it differs from the drawing's, as it posts the viewport a page's code watches and as Phoenix LiveView's hooks push a measured size for the server to render; the server draws it again at that width, and the width travels with the page's later posts (`_se`). Found in the lab's Vital, whose heart chart kept the server's 460 px on a 390 px phone and on a 1600 px window.*

- **Given** a page whose 20 px margin holds a 40 px high self-drawn chart stretched across it, which draws an axis from 34 px to 10 px before its right end and a 10 px mark at its right end
- **When** the browser shows it 390 px and 1600 px wide
- **Then** each time the drawing settles at the width the browser gives it, 350 and 1560 px, with its axis from 34 px to 340 and 1550 px and its mark from 340 and 1550 px to its end, as Avalonia draws it at those widths.

## Lab renders, fourth batch

### LAYOUT-190: A list item clips its content as Fluent's does

*Precedent: Avalonia's Fluent `ListBoxItem` theme sets `ClipToBounds="True"` (`ListBoxItem.xaml`, Avalonia 12.2.1), so a card's shadow is cut at the item's box. Found in the lab's Hearth, whose lamp cards' glow ran past the items on the web.*

- **Given** a `ListBox` whose item holds a border with a 20 px red `BoxShadow`
- **When** the page is rendered
- **Then** the item's `<label>` has `overflow:clip` in its classes, so the glow is cut at the item.

### LAYOUT-191: A text with a maximum width in a row stays at its start

*Precedent: Avalonia's `StackPanel` arranges a horizontal row's child at its desired width from where the previous one ends, so a `MaxWidth` limits the child without moving it (`StackPanel.ArrangeOverride`); a stretched child with a `MaxWidth` is centred only in a column, where its slot is wider than its maximum (`Layoutable.ArrangeCore`). Found in the lab's Relay, whose ticket titles were centred in their cells, pushing the icon after them out of place.*

- **Given** a horizontal `StackPanel` holding a `TextBlock` with `MaxWidth="300"` and a 14 px border, and a `TextBlock` with the same maximum in the vertical panel around it
- **When** the page is rendered
- **Then** the text in the row has `max-width:300px` and no `margin:0px auto`, and the text in the column keeps `margin:0px auto 0px auto;`, centred in its wider slot as Avalonia centres it.
## Lab layouts, fourth batch

### LAYOUT-130: An element the page's code brings into view is brought into the browser's view

*Precedent: Avalonia's `BringIntoView` raises `RequestBringIntoView`, which the nearest `ScrollContentPresenter` handles by the least scroll that shows the element (`ComputeScrollOffsetWithMinimalScroll`: its start when it is above and smaller than the viewport, its end when it is below), as the browser's `scrollIntoView({block:"nearest"})` and Chromium's `ScrollRectToVisible` do. The engine lays its window out at its own size, 1280 px wide, so an offset it computed is not the browser's; on the web engine the request is handled where it is raised, before any presenter moves, and its target's element is marked (`data-aioros-into-view`) for the scroll module to bring into view by Avalonia's rule in the browser's viewport. Found in the lab's Atrium, whose hall stopped 320 px short of the picked work and could not scroll back to the first one, and Docket, whose outline never moved the document.*

- **Given** a page whose code-behind calls `BringIntoView` on the work its thumbnail list selects (`SelectionChanged`), the works eight 300 px borders in a horizontal scroll viewer stretched across a 600 px window
- **When** the visitor picks the last work, then the first, then the third
- **Then** the viewer scrolls to 1800 px (the last work flush with its right edge), back to 0, then to 300 px (the third work's end at the viewer's right edge), the browser's 600 px viewport rather than the engine's.


### LAYOUT-208: A slider whose focused look is read is not brought into view

*Precedent: Avalonia's `ScrollViewer` brings a control into view when it takes the focus (`BringIntoViewOnFocusChange`); the writer focuses a slider for a moment to read its keyboard-focused look, which no code of the page asked for, and the desktop opens the page at its top. Found in the lab's Trailhead, which opened 183 px down at 390 px, scrolled to its progress slider.*

- **Given** a panel sized as a container (`Container.Sizing="Width"`, which lays the window out so a control can take the focus) holding a scroll viewer with a 900 px tall border, then a `Slider`
- **When** the page is rendered
- **Then** the slider is written and no element carries `data-aioros-into-view`.
### LAYOUT-204: What the page's code brings into view in a snapping viewer stays where Avalonia's least scroll puts it

*Precedent: Avalonia's `ScrollContentPresenter` snaps only the offsets of the visitor's own scrolls, the wheel and a scroll gesture (`SnapOffset` in `OnPointerWheelChanged`, `OnScrollGestureEnded`, `OnScrollGestureInertiaStarting`); `BringDescendantIntoView` and an offset set by code stand where they are put. A wheel snaps only along an axis it moves (`SnapOffset` with `snapToNext` skips an axis whose delta is zero). A browser snaps a programmatic scroll of a mandatory snap container too (CSS Scroll Snap, "re-snapping"), and again when its snapping comes back, so the scroll module lifts the viewer's snapping (`data-aioros-unsnapped`) for its own scroll, keeps it lifted across answers, and gives it back when the visitor touches or keys the viewer or wheels it along its snapping axis. Found in the lab's Atrium, whose hall, snapping to the centered painting, pulled the picked work back out of view.*

- **Given** the page of LAYOUT-130 with its viewer snapping to the centered work (`HorizontalSnapPointsType="MandatorySingle"`, `HorizontalSnapPointsAlignment="Center"`), in a 600 px wide browser
- **When** the visitor picks the last work, then the first, then the third, then wheels down over the viewer, then wheels it 100 px to the right
- **Then** the viewer stops at 1800, 0 and 300 px (the third work's end at its right edge, not the centered snap at 450 px) and stays at 300 px after the wheel down, and the wheel to the right snaps it again, to a work's center.

### LAYOUT-131: A list scrolls its selected item into view

*Precedent: Avalonia's `SelectingItemsControl.AutoScrollToSelectedItem`, true by default, scrolls the selected container into view as the list is shown and whenever the selection moves (`ScrollIntoView`), by the same least scroll; found in the lab's Atrium, whose desktop window opened at its thumbnail strip while the web opened at the top.*

- **Given** two 200 px high lists of twenty 40 px items, the 13th selected, the second with `AutoScrollToSelectedItem="False"`
- **When** they are shown in Chromium, and the visitor selects the third item of the first
- **Then** the first list carries `data-aioros-autoscroll` and opens scrolled to 320 px (the 13th item's end at its bottom), the second stays at 0, and selecting the third item scrolls the first to 80 px (its start at the top); each item keeps its 40 px.

### LAYOUT-132: A scroll viewer's snap points are the browser's

*Precedent: Avalonia's `ScrollViewer.HorizontalSnapPointsType` and `VerticalSnapPointsType` stop a scroll at the snap points of the stack panel it holds, aligned by `HorizontalSnapPointsAlignment`; CSS scroll snapping states the same (`scroll-snap-type` on the scroller, `scroll-snap-align` on its children, `scroll-snap-stop:always` for a single snap per gesture), as the carousel writer already does. Found in the lab's Atrium, whose hall stopped between paintings on the web.*

- **Given** a 300 px wide horizontal scroll viewer with `HorizontalSnapPointsType="MandatorySingle"` and `HorizontalSnapPointsAlignment="Center"` around a horizontal stack of four 200 px borders
- **When** it is laid out in Chromium and scrolled to 170 px
- **Then** the viewer carries `scroll-snap-type:x mandatory`, the stack `data-aioros-snap="center always"`, whose children take `scroll-snap-align:center;scroll-snap-stop:always`, and the scroll settles at 150 px, the second border centered.

### LAYOUT-133: An items panel's own size is written

*Precedent: Avalonia lays a list's items panel out at the `Width` and `Height` it sets (`<WrapPanel Width="292" />`), centered across the list when the panel is stretched, as any sized control; found in the lab's Nimbus, whose seat map wrapped at the cabin's full width instead of six seats a row.*

- **Given** a list 600 px wide whose items panel is a `WrapPanel Width="292"` holding twelve 40 px seats
- **When** it is laid out in Chromium
- **Then** the seats wrap six to a row, the first and last of each row where the desktop places them.

### LAYOUT-134: An Auto column is as wide as its content

*Precedent: Avalonia's `Grid` measures an `Auto` column with an infinite width, so its content takes the width it wants, beyond the grid's own; CSS's `auto` track caps it at the grid's free space and wraps the content, `max-content` does not. A wrapping text keeps CSS's width of its longest line before wrapping, where Avalonia takes the widest wrapped line (parity). Found in the lab's Atrium, whose text with `MaxWidth="520"` wrapped inside its 390 px card on the web and overflowed it on the desktop.*

- **Given** a 390 px card holding a grid of two `Auto` columns, the first a wrapping text with `MaxWidth="520"` wider than the card on one line, the second a text
- **When** it is laid out in Chromium
- **Then** the second text starts where the desktop puts it, after the first text's full line.

### LAYOUT-135: Columns that share a size group line up

*Precedent: WPF's and Avalonia's `Grid.IsSharedSizeScope` with `ColumnDefinition.SharedSizeGroup` sizes every column of a group in the scope to its widest member, across grids no CSS grid holds together (`subgrid` needs one parent grid); each shared column is written at the width Avalonia laid the group out at, never narrower than its own content. Found in the lab's Quorum, whose header's "Seats" and "Vote" sat 10 to 18 px off the numbers under them.*

- **Given** a shared-size scope of three grids, a star column and two `Auto` columns in the groups `Seats` and `Vote`, holding texts of different widths
- **When** they are laid out in Chromium
- **Then** each group's texts start where the desktop puts them, lined up from row to row.

### LAYOUT-136: A relative panel aligns with a placed sibling and its margin

*Precedent: Avalonia's `RelativePanel` places a child after the siblings it names, aligned with their margin boxes (`AlignRightWith`, `AlignLeftWith`) less its own margin; CSS anchor positioning resolves `anchor()` only against an anchor earlier in the tree, so children are written in the order the panel places them and stacked back in their own order (`z-index`). Found in the lab's Kinship, whose mother's parents were drawn over the father's.*

- **Given** a 900 × 640 relative panel whose centered "Self" has a father and a mother above it, each with two parents placed above them by `AlignRightWith` and `AlignLeftWith` with margins, the parents written before the siblings they name
- **When** it is laid out in Chromium
- **Then** every name starts where the desktop puts it.

### LAYOUT-137: A centered content wider than its scroll viewer starts at its left edge

*Precedent: Avalonia's scroll content presenter arranges its child at least as wide as the child wants, so a centered child wider than the viewer starts at the extent's left edge and scrolls; CSS centers it over both edges and cuts its left part, which `align-self:safe center` prevents. Found in the lab's Kinship, whose zoomed family tree (a centered `LayoutTransformControl`) lost its left side.*

- **Given** a 390 px scroll viewer with a horizontal scroll bar around a centered layout transform holding a 900 px grid with a text at its left and one at its right
- **When** it is laid out in Chromium
- **Then** both texts start where the desktop puts them, the left one at the viewer's left edge.

### LAYOUT-138: A wrap panel packs its lines at its top

*Precedent: Avalonia's `WrapPanel` arranges its lines from its top, whatever height it is given; a wrapping flex box spreads them over its height (`align-content:normal`), which `align-content:flex-start` turns off. Found in the lab's Tally, whose dish tiles started 313 px down an empty band.*

- **Given** a dock panel holding a header text and a scroll viewer whose items control's panel is a `WrapPanel` with spacing, holding three tiles
- **When** it is laid out in Chromium
- **Then** each tile's text starts where the desktop puts it, under the header.

### LAYOUT-139: A stretched control wider than its cell is centered on it

*Precedent: Avalonia's `Layoutable.ArrangeCore` centers a stretched child whose minimum size is larger than its slot, overhanging it by half the difference on each side; CSS puts the overflow after the start, which a negative inline margin of half the difference (`min(0px, (100% - W) / 2)`) gives back. Found in the lab's Chorus, whose progress bars (Fluent's 200 px `MinWidth`) ran under the counts of their 187 px column.*

- **Given** a grid of `18,*,40` columns 245 px wide holding a `ProgressBar` in its star column and a count in the last
- **When** it is laid out in Chromium
- **Then** the bar spans 12 to 212 px, 6.5 px over each side of its 187 px cell, as the desktop draws it.

### LAYOUT-140: Two width queries on one container apply each at its width

*Precedent: Avalonia applies each `ContainerQuery` of a container on its own; the trace of a query met inside another's must start from the width the outer trace probes and keep the other queries in the state they have there, or the inner query's setters land under the outer one's condition. Found in the lab's Helpdesk, whose 700 px setters applied from 1100 px down and whose rail never hid.*

- **Given** a dock panel named `desk`, a query at `max-width:1100` narrowing its rail and one at `max-width:700` hiding it, docking the list at the top and setting the conversation's margin
- **When** it is laid out in Chromium 1200, 900 and 600 px wide
- **Then** the list's and the conversation's texts start where the desktop puts them at each width.

### LAYOUT-141: A dock a width query moves its panel's child to is the browser's

*Precedent: CSS container queries style a container's descendants, never the container, so a dock panel a query restyles (a child's `DockPanel.Dock` changes its tracks) writes its tracks on an element inside it, traced under each query as a descendant is. Found in the lab's Strata, whose side panel covered the map at 390 px, and Helpdesk, whose list did not move to the top.*

- **Given** the dock panel of LAYOUT-140
- **When** it is written, and laid out in Chromium 600 px wide
- **Then** under the 700 px query its tracks element has the tracks of the list docked at the top (`auto` and `minmax(0,1fr)` rows, `auto` and `minmax(0,1fr)` columns), and both texts start where the desktop puts them.

### LAYOUT-206: A stretched control no taller than its MaxHeight is centered in its cell

*Precedent: Avalonia's `Layoutable.ArrangeCore` gives a vertically stretched control its slot less its margins, clamps it to its `MaxHeight` and centers it in that slot (the `Stretch` case falls through to `Center`), as LAYOUT-58 does across; a CSS grid item stretched under a `max-height` stays at the start of its area. Found in the lab's Helpdesk, whose ticket list, given `MaxHeight="420"` by its 700 px container query and docked left, stood in the middle of the desktop's 844 px window and at the top of the browser's.*

- **Given** a dock panel 700 px tall holding a left-docked border with `MaxHeight="200"` and a `0,10,0,30` margin, a second left-docked border with `MaxHeight="900"`, a third with `MaxHeight="200"` aligned `Top`, and, under a container query of the panel at `max-width:700`, a fourth whose style gives it `MaxHeight="300"` there
- **When** it is laid out in Chromium 600 and 900 px wide
- **Then** each border's text starts where the desktop puts it: the first at 240 px from the top, the second and third at the top, the fourth at 200 px at 600 px and at the top at 900 px.

### LAYOUT-212: A control with a height and margins is centered in its scroll viewer's height

*Precedent: Avalonia's scroll content presenter arranges its child at least as tall as the viewport (`ScrollContentPresenter.ArrangeWithAnchoring`, `Math.Max(desiredSize.Height, finalSize.Height)`), and `Layoutable.ArrangeCore` centers a vertically stretched or centered control with a height of its own in that slot less its margins (`originY = margin.Top + (slot - margins - height) / 2`); CSS's `margin-top:auto;margin-bottom:auto` replace the margins, which gives the same place only for equal margins in a slot that does not grow, so for margins that differ, or any in a scroll viewer (LAYOUT-213), the parent centers the child's margin box with `justify-content:safe center` instead. Found by the compatibility bench on the ControlCatalog's RelativePanel page, whose 700 px panel with a 32 px margin stood 58 px higher in the browser than on the desktop.*

- **Given** a 500 px scroll viewer holding a scroll viewer with a horizontal scroll bar around a 200 px tall border with a `32,40,32,8` margin and a text at its top, and a second 500 px scroll viewer around a 200 px tall border aligned `Center` with a `0,60,0,0` margin and a text at its top
- **When** it is laid out in Chromium
- **Then** each text starts where the desktop puts it: the first 166 px from its viewer's top, the second 180 px.

### LAYOUT-213: A control with margins taller than its scroll viewer keeps its top margin

*Precedent: Avalonia's scroll content presenter arranges a child taller than the viewport at its desired height, its margins included, so the child starts at its top margin and the extent ends past its bottom margin (LAYOUT-212); CSS's auto margins would drop to nothing there, and `safe` centering starts the margin box at the top.*

- **Given** a 300 px scroll viewer around a 600 px tall border with a `0,40,0,40` margin and a text at its top
- **When** it is laid out in Chromium
- **Then** the text starts where the desktop puts it, 40 px from the viewer's top, and the viewer scrolls 680 px, both margins included.

### LAYOUT-214: A centered control with margins that differ stands where Avalonia puts it, at the page's root too

*Precedent: `Layoutable.ArrangeCore` puts a centered control at `margin.Top + (slot - margins - height) / 2` (LAYOUT-212), half the difference of its margins below the place auto margins give. A page's root sits in the document's `display:contents` wrapper, which a parent's `justify-content` cannot reach, so outside a scroll viewer the control keeps its auto margins and moves itself by that half with `position:relative;top`, which leaves the layout of what follows alone.*

- **Given** a 500 × 400 page whose root is a 200 × 100 border aligned `Center` with a `0,80,0,0` margin and a text at its top
- **When** it is laid out in Chromium
- **Then** the text starts where the desktop puts it, 190 px from the top.

### LAYOUT-215: A relative panel clips its children to its bounds

*Precedent: Avalonia's `RelativePanel` clips to its bounds by default (`ClipToBoundsProperty.OverrideDefaultValue<RelativePanel>(true)` in its static constructor), so a child placed left of a centered one and wider than the room there is cut at the panel's left edge. Found by the compatibility bench on the ControlCatalog's RelativePanel page, whose Rect15 the web drew 27 px past the panel.*

- **Given** a 300 × 100 relative panel with a 60 px margin, a 50 px box centered in it and a red border left of the box, wider than the 125 px left of it, and the same panel with `ClipToBounds="False"`
- **When** they are laid out in Chromium
- **Then** the first panel is written with `overflow:clip` and the second without, and the page matches the desktop render within 1% of its pixels.

### LAYOUT-142: A repeater with a layout of its own is written where the layout places its items

*Precedent: LAYOUT-121 writes a panel of the app's that arranges its children where Avalonia arranged them; a repeater laid out by the app's own `VirtualizingLayout` is the same. Found in the lab's Patchwork, whose 10-column quilt became a single column of 100 patches.*

- **Given** a 300 px repeater whose layout of the app's places three items in two columns 40 px high, bound to a list, and one without a width
- **When** they are compiled
- **Then** the first is 80 px high and places its items at 0,0, 150,0 and 0,40, each 150 × 40; its plan is not reusable, its reason naming the layout; the second warns, naming the layout, that its places do not follow another width.

### LAYOUT-143: A flyout button's stretched content fills it

*Precedent: Avalonia's `Button` arranges a content with `HorizontalContentAlignment="Stretch"` across its whole width; a button with a flyout is written as a popover toggle whose content box must stretch as well. Found in the lab's Conductor, whose "Recent pipelines" chevron sat right after its text.*

- **Given** a 300 px stretched button with a `MenuFlyout` and `HorizontalContentAlignment="Stretch"`, its content a dock panel with a chevron docked right and a text
- **When** it is laid out in Chromium
- **Then** the text and the chevron start where the desktop puts them, the chevron at the button's right edge.

### LAYOUT-144: A viewbox scales by the smaller of its ratios, its maximum height included

*Precedent: Avalonia's `Viewbox` measures its child against its own constraints, `MaxHeight` and `MaxWidth` included, and scales by the smaller ratio for `Uniform`; found in the lab's Quorum, whose hemicycle, limited by a style's `MaxHeight`, scaled by its width alone and spilled over the card.*

- **Given** a 600 px stack holding a `Uniform` viewbox of a 400 × 214 canvas with `MaxHeight="100"` from a style, and a text after it
- **When** it is laid out in Chromium
- **Then** the text starts where the desktop puts it, 100 px and the stack's spacing down.

### LAYOUT-145: A viewbox that only shrinks keeps a content that fits at its size

*Precedent: Avalonia's `StretchDirection="DownOnly"` scales a child down only when it is larger than the viewbox's room, so in a centered stack, which measures it with its natural size, it stays at 1; found in the lab's Lexicon, whose 68 px word showed about 20 px high.*

- **Given** a centered stack in a 580 × 300 border holding a text, a `DownOnly` viewbox of a 68 px word and a text
- **When** it is laid out in Chromium
- **Then** the three texts start where the desktop puts them, the word at its full size.

## Lab plan misses

### LAYOUT-200: Theme scopes switched from a text through a converter follow the model

*Precedent: LAYOUT-108's learned variants, which take the variants the app declares; the plan's `convert` slot runs a binding's converter as Avalonia's binding does (`BoundConverters`), so the variant a render shows is the one the converter gives its model's value. Found in the lab's Docket, whose `ThemeVariantScope` takes `Themes.Variant`, a `FuncValueConverter<string, ThemeVariant>` turning `light`, `dark` or `contrast` into a variant, and sent the page to the engine.*

- **Given** a `ThemeVariantScope` whose `RequestedThemeVariant` is bound to a text through a static `FuncValueConverter` giving the dark variant for `dark`, a `Sepia` variant the app does not declare for `sepia` and the light one otherwise, around a border painted by a theme resource, a text and a button
- **When** the page is compiled for `dark` and rendered for `light`, also from the plans file
- **Then**
  - The plan is reusable: it learns one body for each variant the app declares, and each render writes the body of the variant the converter gives the model's text, so the light page writes the light scheme and matches its desktop render within 3% of its pixels, and the dark page does not.
  - A model whose text the converter turns into a variant the app does not declare is a plan miss, so the engine renders it as Avalonia does.

### LAYOUT-201: A viewbox whose size the model gives scales its child to that size

*Precedent: Avalonia's `Viewbox` scales its child into its own `Width` and `Height` whatever sets them (`Viewbox.MeasureOverride`); the fit module scales a fitted viewbox into its own length (`g`) and cleared the inline height on every fit, which dropped a bound height and scaled the child by 0. Found in the lab's Waypoint, whose harbour map (a `Viewbox` with `Width` and `Height` bound to the zoom) vanished on the web.*

- **Given** a viewbox with `Width` and `Height` bound to the model around a 120 × 80 canvas whose marker the model places, and a viewbox with only its `Width` bound around a 60 × 20 border
- **When** the page is compiled for 120 × 80, rendered for 180 × 120, also from the plans file, and laid out in Chromium with the fit module
- **Then** both boxes are written with the model's width (`width:180px`), the first with its height, the map is scaled to fill its box, and the page matches its desktop render within 3% of its pixels.

### LAYOUT-202: A kept page the model zooms is answered again

*Precedent: Avalonia's `Grid` creates its definitions when they are first read (`Grid.ColumnDefinitions`) and builds its cells in `MeasureOverride`; a grid whose definitions were read after its last measure, as the writers read a child's grid, throws in `ArrangeOverride` when it is arranged again without being measured, so every grid without rows or columns is measured again before the engine lays the page out. Found in the lab's Kinship, whose "+" (a zoom bound to a `LayoutTransformControl` holding a 900 × 640 grid) answered "Something went wrong" from the second answer on.*

- **Given** a kept page whose `LayoutTransformControl` scales a grid without rows or columns by the model's zoom, holding a canvas whose `Polyline` joins two named boxes through their `Bounds`
- **When** the engine answers the page, the zoom grows from 1 to 1.1, and the engine answers the page again
- **Then** the second answer is written, its line `<polyline points="225,320 675,320"`, instead of throwing a `NullReferenceException` from `Grid.ArrangeOverride`.

### LAYOUT-203: A viewbox fitted while its card turns keeps its laid out size

*Precedent: Avalonia fits a `Viewbox`'s child from the layout's sizes, which a render transform on an ancestor (a card's flip) does not change; the browser's `getBoundingClientRect` reports the box as an ancestor's transform draws it, and a resize observer does not run when only a transform changes, so the fitting script measures the box and its content at their laid out sizes (`getComputedStyle`). Found in the lab's Lexicon, whose next card's word, fitted in the middle of the flip, stayed at a scale of 0.*

- **Given** a viewbox with `StretchDirection="DownOnly"` over a 56 px word in a 300 × 160 card
- **When** the fitting script runs while the card is turned edge on (`rotateY(90deg)`) for two frames, and the card then turns back
- **Then** the viewbox keeps the word's width as its own and a scale of 1 (`scale(1, 1)`), and the word is drawn at that width.


## Lab plans, Quorum

### LAYOUT-205: Columns that share a size group across a bound list keep the plan

*Precedent: Avalonia's `DefinitionBase.SharedSizeState` sizes every column of a group to the widest of its members and lays the scope out again whenever a member's size changes, so a list's rows and the header above them stay lined up for any items; CSS's `subgrid` shares tracks only along one grid's descendants that are grids themselves, which a list's items and the header beside it are not, so the plan writes each shared column as `minmax(max-content, var(--aioros-share-<group>, 0px))` and the share module measures the members' tracks (`getComputedStyle(grid).gridTemplateColumns`, as the fit module measures used sizes) and sets each group's widest on its scope, again whenever a member changes size, as a resize observer reports. Found in the lab's Quorum, whose seats table sent its page to the engine.*

- **Given** a shared-size scope holding a header grid ("Party", "Seats", "Vote") and an items control bound to the model's parties, each item a grid of a star column and the `Auto` columns `Seats` and `Vote` sharing the header's groups
- **When** the page is compiled for two parties and rendered, also from the plans file, for three others whose numbers are wider, and laid out in Chromium with the share module
- **Then** the plan is reusable and writes what Avalonia renders for each model; the scope is marked `data-aioros-share`, its member grids name their groups, and each group's texts start where the desktop puts them, within 2 px, from the header down to the last row.

## Lab audit plans

### LAYOUT-207: A layout transform a converter gives from the model is laid out as Avalonia lays it out

*Precedent: Avalonia's `LayoutTransformControl` sizes its box to the bounds of the child's size under the transform's matrix (`Rect.TransformToAABB`) and arranges the child at its own size, transformed about its corner and moved by those bounds' corner, whatever transform it holds (LAYOUT-109 for a bound scale); a converter named by a static member is run by the plan as Avalonia's binding runs it (`BoundConverters`), as a bound `RenderTransform` is. Found in the lab's Kinship, whose zoom (`LayoutTransform="{Binding Zoom, Converter={x:Static v:ZoomTransform.Scale}}"`, a `FuncValueConverter<double, ITransform>`) was a plan miss.*

- **Given** a `LayoutTransformControl` whose `LayoutTransform` is the model's zoom through a static converter to a `ScaleTransform`, around a 200 × 100 child and followed by a box, and one whose `LayoutTransform` is the model's angle through a static converter to a `RotateTransform`, around a 120 × 40 child
- **When** the page is compiled for a zoom of 1 and an angle of 0 and written from its plan for a zoom of 0.75 and an angle of 90, also from the plans file
- **Then** the plan is reusable, writes the same HTML as a page compiled with that model, the scaled box `width:150px;height:75px` and the turned box `width:40px;height:120px` as slots, and the second model's page matches its desktop render within 3% of its pixels
- **Given** the same converter around a child with no fixed size
- **Then** the plan is not reusable, and its failure says the child has no fixed Width and Height.

## Lab layouts, control batch 1

### LAYOUT-209: A fractional border is rounded as Avalonia rounds it

*Precedent: Avalonia's `Border.LayoutThickness` rounds the border with `LayoutHelper.RoundLayoutThickness` when `UseLayoutRounding` is on (the default), and `LayoutHelper.RoundLayoutValue` rounds half to even at a scale of 1 (`Math.Round`), so a 0.5 px side is drawn as nothing and a 1.5 px side as 2 px; at a higher scale the value is rounded to the device pixel. Found in the lab's Stitch, whose 22 px chart cells have `BorderThickness="0.5"`: no grid lines on the desktop, a hairline round every cell on the web.*

- **Given** three 22 px borders side by side, of 0.5, 1.5 and 1 px
- **When** the page is written from its plan and laid out in Chromium at a scale of 1
- **Then** their border widths are `0px`, `2px` and `1px` and the page matches Avalonia's render within 1% of its pixels; at a higher resolution a fractional side keeps its width (`--aioros-1x` cleared by the base styles).

### LAYOUT-210: A star column's text is clipped to its cell

*Precedent: Avalonia clips a text block by default (`ClipToBoundsProperty.OverrideDefaultValue<TextBlock>(true)`, `TextBlock.cs`), so a line that does not wrap ends at its box; a browser lets it run on over its neighbours. Found in the lab's Dockside, Shelf, Roster and Stitch, whose star column titles ran under the badges and buttons of their `Auto` columns at 390 px.*

- **Given** a 220 px grid of `*,Auto` columns, a long 16 px text in the first and a 60 px box in the second
- **When** the page is laid out by Avalonia and in Chromium
- **Then** neither draws ink in the second column's cell, and both draw the text up to it (`overflow-x:clip` on a text that does not wrap and does not trim).

### LAYOUT-211: A button with a tooltip in a horizontal stack keeps its width

*Precedent: Avalonia's `StackPanel` measures each child with an unbounded width along a horizontal stack, so a child is never narrower than it asks, and a button's string content is a text that does not wrap; a tooltip changes nothing of the button's layout. Found in the lab's Rota, whose "Pass it on" button, which has a tooltip, wrapped onto two lines on the web at 390 px where the desktop keeps one line clipped by its panel.*

- **Given** a split button and a button with a `ToolTip.Tip` in a horizontal stack inside a panel narrower than both
- **When** the page is written from its plan and laid out in Chromium
- **Then** the button keeps its text on one line, its width its content's: the stack's rule keeps the children of its `.tip` hosts, written `display:contents`, at their width.

## Lab layouts, control batch 2

### LAYOUT-230: A centered control taller than its cell starts at the cell's top

*Precedent: `Layoutable.ArrangeCore` arranges a centered control without a height of its own at the smaller of its slot and its desired height (`Math.Min(size.Height, DesiredSize.Height - margins)`), so one taller than its slot fills it from the top and its content overflows at the bottom; a control with a height of its own keeps it and is centered over both edges. CSS's `align-self:center` centers an overflowing grid item over both edges, which `safe center` prevents. Found in the lab's Ferry, whose deck text, a centered stack taller than its 170 px carousel slot at 390 px, lost its name at the top.*

- **Given** three 100 px tall cells: one holding a centered stack of three 50 px texts, one a centered stack of one 50 px text, and one a centered 150 px tall stack of three 50 px texts
- **When** it is laid out in Chromium
- **Then** each text starts where the desktop puts it: the first stack's first text at its cell's top, the lone text 25 px down, and the 150 px stack's first text 25 px above its cell.

## Lab layouts, control batch 3

### LAYOUT-231: A star column measured wider than its grid is arranged keeps its content's width

*Precedent: Avalonia's `Grid.MeasureOverride` measures a star column's cells at their share of the width it is measured with and records each desired width as the column's minimum (`DefinitionBase.UpdateMinSize` in `MeasureCellsGroup`), the grid desires the sum of those minimums (`CalculateDesiredSize`), and `SetFinalSize` shares the width the grid is arranged at by the stars without taking a column below its minimum (`MinSizeForArrange`), as WPF's grid does (`Grid.cs`, Avalonia 12.2.1). Found in the lab's Tailor, whose `*,*` form split unequally on the desktop, the masked mobile field taking more, and in halves on the web.*

- **Given** a left-aligned stack holding a 240 px wide bar and a `*,*` grid with 14 px column spacing whose first cell is `Short` and whose second is `A much longer label here`
- **When** Avalonia renders it at 500 × 200 and the page is written and laid out in Chromium at the same size
- **Then** the stack is 240 px wide on both, and the second text starts where the desktop starts it, the long text keeping its width and the short column taking what is left, not at the middle of the grid.

### LAYOUT-232: A star column's slider gives a content-sized card no more width than on the desktop

*Precedent: the same measure as LAYOUT-231: a `Slider` in a star column desires only its template's minimum, which is what the column adds to the grid's desired width (`Grid.CalculateDesiredSize`), while a range input's default width is about 130 px. Found in the lab's Jury, whose score cards, sized by their content, stayed wider on the web once the comment's placeholder no longer set their width.*

- **Given** a left-aligned stack holding a padded border whose stack holds a `140,*,40` grid with a label, a `Slider` and a value, a text, and a right-aligned text `End`
- **When** Avalonia renders it at 600 × 300 and the page is written and laid out in Chromium at the same size
- **Then** `End` starts at the same place on both, within a pixel: the slider's column adds no more width than it does on the desktop.

### LAYOUT-233: A star grid written after a canvas leaves the page's layout as the engine found it

*Precedent: `Layoutable.ArrangeCore` arranges a stretched control at the whole width its parent gives it, so a grid that no control from it to the page sizes to its content is never arranged narrower than it was measured, and LAYOUT-231's measure has nothing to find there. Laying the page out for a grid while the page was written changed what a canvas written before it drew on the next render, so a grid that may be arranged narrower has the page laid out when its window settles, as `PageWindows.Settle` already lays out a page whose scroll viewer the app's code scrolls. Found in the lab's Reef and Neon, whose page lost its plan: its light rays' canvas came before a `*,*` grid of buttons in a stretched side bar, and the plan drew the canvas over the laid-out tank while Avalonia's render had drawn it unlaid.*

- **Given** a `*,380` grid with a class bound to the model, whose first column holds a canvas of polygons reaching from x = 160 to x = 1260 that the class restyles, and whose second holds a stack with a `*,*` grid of a button and a toggle switch and a wrapping text, the stack stretched or aligned left
- **When** the page is compiled
- **Then** the plan is reusable either way: its canvas draws what Avalonia's render draws, the page laid out before it is written when the left-aligned stack's grid needs its layout.

### LAYOUT-234: A scroll viewer in a box a container query bounds scrolls inside it

*Precedent: Avalonia's `ScrollContentPresenter.MeasureOverride` measures the content with an unbounded height along a scrolling axis and the viewer shows it in its own box (Avalonia 12.2.1), so a viewer in a border whose `MaxHeight` a container query sets scrolls inside the border once the query holds. The viewer's overflow was a class given once for the whole page, read in the state the page's first element was written in, so a bound that only a query gives was never written and the content ran out of the border. Found in the lab's Fern, whose plant detail at 390 px drew its watering log over the page below the card.*

- **Given** a container whose query at 600 px gives a right-docked border `MaxHeight="120"`, holding a scroll viewer of nine lines, inside a border written before the container
- **When** the page is laid out in Chromium 400 px and 800 px wide
- **Then** at 400 px the border is 120 px tall and the viewer scrolls its lines, and at 800 px the border takes the lines' height and nothing scrolls.

### LAYOUT-235: A box sized by a wrapped text takes the text's widest line

*Precedent: Avalonia's `TextBlock.MeasureOverride` desires the width of its text layout, the widest line once the text wraps (`WidthIncludingTrailingWhitespace`, Avalonia 12.2.1), so a centered stack holding a wrapped text in a docked card shrinks the card to that line; CSS gives a box of wrapped text the whole room it wrapped in and cannot shrink it to its widest line, so the fit module narrows a wrapping text in a box sized by its content (`data-aioros-shrink`) to that line, and lets it stretch to the room its box takes from wider content, as Avalonia arranges it. Found in the lab's Jury, whose score card at 390 px, its `Width` reset to `NaN` by a container query, was 195 px on the desktop and 240 px on the web.*

- **Given** a left-docked border holding a centered stack of a 100 px block and the text "Recommended for the regional final" wrapping at `MaxWidth="200"`, beside a stack of a text "Abstract" and a left-aligned text wrapping at `MaxWidth="120"`
- **When** the page is laid out in Chromium 400 px wide with the fit module
- **Then** "Abstract" starts where it starts on the desktop, under 200 px from the left, within 2 px, and the left-aligned text keeps within its 120 px: a text is never widened past the width it wrapped in.

## Lab layouts, control batch 4

### LAYOUT-236: An aligned panel in a vertical scroll viewer is held to its width

*Precedent: a scroll viewer's horizontal bar is `Disabled` by default (Avalonia 12.2.1 `src/Avalonia.Controls/ScrollViewer.cs:72-75`), and its `ScrollContentPresenter` measures its child with an infinite width only where it scrolls across, with the viewport's width otherwise (`src/Avalonia.Controls/Presenters/ScrollContentPresenter.cs:432-434`); a control that does not stretch is arranged no wider than its slot (`src/Avalonia.Base/Layout/Layoutable.cs:698-700`). Found in the lab's Bib, Rinse and Allot, whose left-aligned pages with a `MaxWidth` grew past a 390 px window on the web, where the desktop keeps them to the window and wraps and scrolls what is inside.*

- **Given** a 300 px wide scroll viewer holding a left-aligned stack panel with a `MaxWidth` of 980 and 14 px side margins, whose children are a 600 px border, a long wrapping text and `Below`
- **When** Avalonia renders it at 400 × 300 and the page is written and laid out in Chromium at the same size
- **Then** the text wraps within the viewport on both, so `Below` starts at the same height on both, below 50 px.

### LAYOUT-237: A stretched control held below its star column is centered in it

*Precedent: Avalonia arranges a stretched control that its limits keep narrower than its slot in the slot's middle, as a centered one (Avalonia 12.2.1 `src/Avalonia.Base/Layout/Layoutable.cs:720-722`, after `LayoutHelper.ApplyLayoutConstraints` at `:708`); LAYOUT-139 already centers one wider than its slot. Found in the lab's Shed, whose search box (`MaxWidth="360"` and `HorizontalAlignment="Stretch"` from a style, with Fluent's `MinWidth` of 64) sat at its column's left edge on the web, where the desktop centers it.*

- **Given** a 760 px grid of a star column and an `Auto` one, whose star column holds a text box given `MaxWidth="360"` and `HorizontalAlignment="Stretch"` by a style, with Fluent's `MinWidth`
- **When** Avalonia renders it at 800 × 200 and the page is written and laid out in Chromium at the same size
- **Then** the text box's text starts where the desktop's placeholder starts, within 2 px, over 100 px from the left: its minimum's centering margins no longer cancel the centering its maximum asks for.

### LAYOUT-238: A scroll viewer filling a tab item scrolls inside the window

*Precedent: Fluent's tab control template docks its strip and fills the rest of the control with a panel holding the selected item's `ContentPresenter` (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/TabControl.xaml:34-49`), so a window-filling tab control hands its item's content a bounded height, and a scroll viewer that fills it scrolls in that height (`src/Avalonia.Controls/Presenters/ScrollContentPresenter.cs:432-436`). Found in the lab's Shed, whose catalogue grew the document past the window on the web.*

- **Given** a window-filling dock panel with a 40 px top bar and a tab control whose selected item holds a dock panel of a top text and a scroll viewer over 800 px of content ending in `Last`
- **When** the page is written and laid out in Chromium at 600 × 400
- **Then** the document is 400 px tall and the viewer around `Last` scrolls its content, overflowing its own height, while the tabs keep their own widths in the strip (no tab grows).

### LAYOUT-239: A left-aligned grid's star column takes its content's width

*Precedent: a carousel showing one page at a time measures only its selected item (Avalonia 12.2.1 `src/Avalonia.Controls/VirtualizingCarouselPanel.cs:451-465`, `MeasureSinglePageOverride`), so a left-aligned grid whose star column holds it desires that item's width and arranges the column at it (`src/Avalonia.Base/Layout/Layoutable.cs:698-700`); a strip of slides each `flex:0 0 100%` gives a box sized by its content the sum of every slide's width. Found in the lab's Cipher, whose room card, a carousel in the star column of a left-aligned `*,320` grid with a `MaxWidth`, was its selected room's width on the desktop and much wider on the web, pushing the booking card right.*

- **Given** a scroll viewer holding a left-aligned `*,320` grid with a `MaxWidth` of 1100, whose star column holds a card with a carousel of a wide first slide and a narrow second one, and whose second column holds `Booking`
- **When** Avalonia renders it at 1400 × 400 and the page is written and laid out in Chromium at the same size
- **Then** `Booking` starts within 2 px of where the desktop draws it, under 900 px: the slides not shown add nothing to the carousel's width.

## Lab looks, control batch 5

### LAYOUT-240: A translucent control blends its content over its own dimmed fill

*Precedent: Avalonia's Skia renderer applies a visual's opacity to each thing it draws, multiplying it into the paint, and draws no layer for it unless `SkiaOptions.UseOpacitySaveLayer` is set (Avalonia 12.2.1 `src/Skia/Avalonia.Skia/DrawingContextImpl.cs:719-748`, `SkiaOptions.cs:26`), so a dimmed control's content is drawn translucent over its dimmed fill; CSS `opacity` composites the element as one group, so the content hid the fill under it before the group was dimmed. The web writes a translucent control whose content is written as elements with its own fill and border dimmed and the opacity on its content, each state's opacity included. Found in the lab's Peal, whose absent ringers' badges, inside a toggle at `Opacity="0.55"`, were nearly white on the web and the toggle's grey on the desktop.*

- **Given** a toggle button at `Opacity="0.55"`, `1` while checked, holding a light badge, unchecked, a second one checked, a border at `Opacity="0.5"` with no child, and a slider at 80 of 100 below them
- **When** Avalonia renders them at 300 × 220 and the page is written and shown in Chromium at the same size
- **Then** the two toggles' elements carry the `ao` class and the childless border keeps its plain `opacity:0.5`; the web's pixels are the desktop's within 3%, and the middle of the unchecked badge is the dimmed toggle's grey and the slider's track is filled up to its thumb, each channel within 4 of the desktop's: the dimming's own CSS properties leave the other controls' properties alone (found in the lab's Wavelength, whose speed slider lost its fill while the change was in review).

## Lab layouts, control batch 6

### LAYOUT-241: A layout transform's scale grows the box it is the only child of

*Precedent: Avalonia's `LayoutTransformControl.MeasureOverride` returns the bounds of its transformed child as its desired size (Avalonia 12.2.1 `Avalonia.Controls` `LayoutTransformControl.cs:127-139`, decompiled with ILSpy), so a `Border` holding it measures to the scaled size, and its `ArrangeOverride` never arranges the child smaller than its desired size (`:99-120`); a `RenderTransform` is applied after arrange (`Visual.RenderTransform`, drawn by the compositor) and changes no size, as a CSS `transform` changes no box. The web wrote the scaled box's size but also the stretched only child's `flex:1 1 0%;min-height:0`, whose zero basis sizes it by its content, which a CSS transform does not grow. Found in the lab's Easel, whose 125% sketch was cut at the paper's unscaled 260 px.*

- **Given** a border with 10 px of padding around a `LayoutTransformControl` whose `ScaleTransform` takes `ScaleX` and `ScaleY` from the model's 1.25, around a 220 × 260 canvas, and beside it a border around the same canvas scaled by a `RenderTransform` of 1.25
- **When** the page is laid out in Chromium
- **Then** the first border is 345 px tall (260 × 1.25 and its padding), as on the desktop, and the second stays 280 px tall.

## Lab layouts, control batch 7

### LAYOUT-242: An empty items control keeps its minimum height

*Precedent: Avalonia's `Layoutable.MeasureCore` clamps a control's desired size to its `MinHeight` (`Layoutable.cs:580-581`), so an items control with no items still takes that room. Found in the lab's Quiver, whose empty arrows row (`MinHeight="36"`) kept a 36 px gap on the desktop and collapsed on the web, where the items control was written through as a wrapper whose box the check read without its minimum height.*

- **Given** a stack holding a text, an `ItemsControl` with no items and `MinHeight="36"` and another text
- **When** the page is written and laid out in Chromium beside the desktop render
- **Then** the second text starts where the desktop draws it, within 2 px: the items control keeps a box with `min-height:36px`.

## Lab layouts, control batch 8

### LAYOUT-243: A border whose brush draws nothing insets its background by half its thickness

*Precedent: Avalonia's `Border` draws its background as its bounds deflated by half a uniform thickness (Avalonia 12.2.1 `src/Avalonia.Controls/Utils/BorderRenderHelper.cs:33-35` and `:138-146`, `BackgroundSizing.CenterBorder` being the default, `src/Avalonia.Controls/Border.cs:26-29`), whatever its brush, so a transparent or absent brush leaves the outer half of the border empty; CSS paints the background under a transparent border to the box's edge. Found while checking the lab's Jack (control batch 8) for the gap a transparent shape stroke had.*

- **Given** a red 60 × 60 `Border` with `BorderThickness="4"` and a `Transparent` brush and a red 60 × 60 `Border` with `BorderThickness="6"` and no brush, on white
- **When** the page is written and laid out in Chromium beside Avalonia's render
- **Then** each border's red area is the desktop's within 4%: 56 and 54 px squares, not 60.

### LAYOUT-244: A wrap panel in a box sized by its content is as wide as its widest line

*Precedent: Avalonia's `WrapPanel` desires the length of its longest line (Avalonia 12.2.1 `src/Avalonia.Controls/WrapPanel.cs:254-280`, `MeasureOverride` keeps the widest line's `U`), unless it stretches or justifies its items (`:236-237`, `:272-274`), so a left-aligned stack holding a list of wrapped chips is as wide as the chips' lines and the controls stretched beside them take that width. CSS gives a box of wrapped items the room it wrapped in, as it does a wrapped text, which the fit module narrows to its widest line (LAYOUT-235). Found in the lab's Claim, whose left-aligned stack of category chips was 276 px wide at 390 px on the desktop and 366 px on the web.*

- **Given** a left-aligned stack holding a `ListBox` whose `WrapPanel` wraps five 70 px items, each with an 8 px right and bottom margin, on a 390 px window, and a right-aligned text under it
- **When** the page is written and laid out with the fit module in Chromium beside Avalonia's render
- **Then** the text ends where the desktop ends it, within 2 px: the stack is as wide as the list's widest line, not the window.

## Lab layouts, control batch 9

### LAYOUT-245: A uniform grid is as wide as the room it is given

*Precedent: `UniformGridLayout`'s extent, which the repeater desires, is the available width when its items stretch to fill it, and otherwise as many columns as fit that width, never fewer because there are few items (Avalonia.Controls.ItemsRepeater `src/Avalonia.Controls.ItemsRepeater/Layout/UniformGridLayout.cs:353-368`); only an infinite width counts the items. A CSS grid that fills its columns (`repeat(auto-fill, …)`) adds one column to the width of a box sized by its content, so a left-aligned panel holding it shrank to its other children and the grid wrapped its cards into fewer columns. Found in the lab's Gather once its combo box showed its course's name rather than the record's text (ITEMS-388): its six session cards were four to a row on the desktop and two on the web.*

- **Given** a left-aligned `StackPanel` with a `MaxWidth` of 900 holding a short text and an `ItemsRepeater` of six items in a `UniformGridLayout` with a `MinItemWidth` of 200, stretched to fill, a repeater with a `Margin` of 32,0 in the page's vertical `StackPanel`, with a `MinItemWidth` of 250 and a `MinColumnSpacing` of 14, and the first repeater again in a horizontal `StackPanel`, which gives it an infinite width
- **When** the page is laid out at 1200 pixels in Chromium and on the desktop
- **Then** the first repeater is 900 pixels wide with four items to a row on both, the second fills the width less its margins, 1136 pixels with four items to a row, and the third lays its six items out in one row on both.

## Lab layouts, control batch 10

### LAYOUT-246: A relative panel with no size takes the room its parent gives it

*Precedent: `RelativePanel.MeasureOverride` sizes itself to its children only on an axis it is aligned on and has no size (Avalonia 12.2.1 `src/Avalonia.Controls/RelativePanel.cs:57-60`, `calcWidth` and `calcHeight`), and otherwise desires the whole available length (`:512-527`, `GetBoundingSize`); a `DockPanel` measures a docked child with the room left to it (`src/Avalonia.Controls/DockPanel.cs:125-143`), so a stretched panel docked at the top takes the window's height and its bottom-aligned children sit at its bottom. CSS sizes a box of absolutely placed children by nothing, and the web drew the panel as tall as its children. Found in the lab's Thatch, whose top bar, a `RelativePanel` with no height, was 972 px tall on the desktop and 44 px on the web.*

- **Given** a `RelativePanel` with no size in a `Border` docked at the top of a `DockPanel`, a text aligned with the panel's bottom right and a text under the bar; the same panel docked at the left; and a left-aligned panel in a `StackPanel`, its right-aligned text below a wide label, with a text under it
- **When** each page is written and laid out in Chromium at 500 by 300 beside Avalonia's render
- **Then** every text inside the window is where the desktop draws it, within 2 px: the top-docked panel fills the height, the left-docked one the width, and the left-aligned one is as wide as its widest child.

### LAYOUT-247: A later child sharing a grid cell covers what an earlier one draws transformed

*Precedent: Avalonia renders a panel's children in their order, each with everything it draws (Avalonia 12.2.1 `src/Avalonia.Base/Rendering/Composition/Server/ServerCompositionVisual/ServerCompositionVisual.Render.cs`, which draws each visual's subtree whole before its next sibling), so a later child of a grid cell covers an earlier one wholly. CSS paints a transformed or positioned box in a later layer than the boxes that are not (CSS 2.1 Appendix E, MDN "Stacking context"), so a tree's expanded chevron, rotated by a transform, painted over the box after the tree. Found in the lab's Quire, whose chevrons showed through the detail panel sharing their cell.*

- **Given** a `Grid` of two star columns holding a white `Border` spanning both with an expanded `TreeView`, its rows' chevrons rotated, and a navy `Border` in the first column after it
- **When** the page is written and laid out in Chromium beside Avalonia's render
- **Then** the web's pixels are the desktop's: no chevron shows over the navy border.

### LAYOUT-248: A control whose type clips by default clips on the web

*Precedent: `TemplatedControl`, `LayoutTransformControl` and `TextBlock` override the default of `ClipToBounds` to true (Avalonia 12.2.1 `src/Avalonia.Controls/Primitives/TemplatedControl.cs:133`, `src/Avalonia.Controls/LayoutTransformControl.cs:25`, `src/Avalonia.Controls/TextBlock.cs:179`), as `RelativePanel`, `Viewbox` and `ScrollContentPresenter` do; the web clipped only where a page set `ClipToBounds`, so a child's shadow or a content wider than the control showed past its edge. CSS's `overflow:clip` clips without making a scroll container (MDN "overflow"). Found in the lab's Chisel, whose shadowed card in a `LayoutTransformControl` showed its shadow only on the web.*

- **Given** a sized `LayoutTransformControl` and a scaled one around shadowed gold borders, a sized `Viewbox` and a sized `ContentControl` around shadowed borders, a sized `UserControl` around a wider border, a 14 px tall wrapped `TextBlock` of several lines, and a `LayoutTransformControl` with `ClipToBounds="False"`
- **When** the page is written and laid out in Chromium at 300 by 560 beside Avalonia's render
- **Then** the web's pixels are the desktop's within 1%: each control clips its child at its edge, but the last, whose shadow shows.

### LAYOUT-249: A separator beside a fixed track resizes that track in pixels

*Precedent: a `GridSplitter` between two star definitions splits their stars, and between a fixed and a star one resizes the first fixed one alone, in pixels, within its minimum and maximum (Avalonia 12.2.1 `src/Avalonia.Controls/GridSplitter.cs:307-319`, `SplitBehavior.Resize1` and `Resize2`, and `SetLengths` at `:655-694`); the split module rewrote only star tracks and wrote the fixed one back as it was, so the separator did not move. Found in the lab's Chisel (`340,6,*`) and earlier in Kennel (`*,6,360`, control batch 2).*

- **Given** a grid `340px auto 1fr` and a grid `1fr auto 360px`, each 806 px wide with a separator between its tracks
- **When** the first separator is dragged 50 px right and pressed End, and the second is pressed Right four times and Home
- **Then** the first fixed track is 380 then 430 px wide, the star track the rest, its separator's hidden field holding 380 after the keys (LAYOUT-250), and End takes the fixed track to 800 px; the second fixed track grows to 480 px as its separator moves left, and Home gives it the whole 800 px.

### LAYOUT-250: A separator beside a fixed track posts that track's width

*Precedent: Avalonia's `GridSplitter` ends a drag with the fixed definition's new pixel `Width` (Avalonia 12.2.1 `src/Avalonia.Controls/GridSplitter.cs:655-694`, `SetLengths`), which the page's later layout and commands read. The web's engine builds the page again for every post, so a width only the browser holds is lost to the server: a later answer the engine renders whole, a navigation back to the page or a command that reads the column gets the XAML's width. Between two star tracks the separator posts its share (LAYOUT-86); beside a fixed track it now posts that track's pixels.*

- **Given** a 806 px wide grid `340,6,*` whose separator raises its drag's end into the model, and the same grid `*,6,360`
- **When** each page is written, a post gives the first separator's field `420` and the second's `300`, and another post gives each the width the page shows
- **Then** each separator holds a hidden field with its fixed track's width, `340` and `360`; the posts set the fixed definition to 420 and to 300 pixels, the star track keeping the rest, and raise the drag's end once each; the answers write the new widths in the grid's tracks; a post of the width already shown changes nothing and raises nothing.

### LAYOUT-251: A layout transform that scales places its child as Avalonia arranges it in a larger slot

*Precedent: `LayoutTransformControl.ArrangeOverride` arranges its child in the largest rectangle whose transform fits the slot and centers the transformed rectangle in it (Avalonia 12.2.1 `src/Avalonia.Controls/LayoutTransformControl.cs:62-91`, `ComputeLargestTransformedSize` and `finalRect`), and the child's render transform is about its own corner (`:201-202`); for a scale the rectangle is the slot over the scale, so a child of a fixed size sits at its alignment's offset in that room, unscaled, and is drawn scaled from there, and a child that stretches fills the slot. The web drew the scaled child at the box's top left at its own size. A rotation or a skew needs the largest rectangle the browser cannot compute, and is reported.*

- **Given** three 400 by 160 grids each holding a stretched layout transform: one scaling a 100 by 50 border by 1.5, one the same with the border aligned right and bottom, one scaling a border with no size and a 10 px margin by 2 across and 0.5 down; and, on another page, one rotating a 120 by 40 border by 90 degrees
- **When** the pages are written and the first laid out in Chromium beside Avalonia's render
- **Then** the web's pixels are the desktop's within 1% and the first page has no warning: the first border sits 83 px from the left and 28 px from the top, the second 167 px and 57 px, the third fills its slot; the rotated page warns, with the control's place, that it rotates its child and stretches in its slot.

## Effective values

### LAYOUT-265: A templated control clips what its template draws at its bounds, whatever its size

*Precedent: `TemplatedControl` overrides the default of `ClipToBounds` to true (Avalonia 12.2.1 `src/Avalonia.Controls/Primitives/TemplatedControl.cs:133`), and the compositor clips a visual to its rectangle from its effective value (`src/Avalonia.Base/Visual.Composition.cs:141`, `ServerCompositionVisual.Render.cs:113`), whatever gives it. The web clipped a templated control only where the page set `ClipToBounds`, or where a content host had a size of its own (LAYOUT-248), so a content-sized control showed its child's shadow and a control in a narrow column showed its wider content past its edge.*

- **Given** a content control sized by its content around a shadowed border of a fixed size, a user control and a content control in 120 px columns around 200 px wide borders, a content control around a shadowed border that fills it (the wrapper writes no element, its child's carries the clip), and a content control with `ClipToBounds="False"` around a shadowed border
- **When** the page is written and laid out in Chromium at 300 by 440 beside Avalonia's render
- **Then** the web's pixels are the desktop's within 1%: each control cuts its child at its edge, but the last, whose shadow shows.

### LAYOUT-266: A box that clips never scrolls what it clips into view

*Precedent: Avalonia's clip is not a viewport: `ClipToBounds` only clips what a visual draws (`ServerCompositionVisual.Render.cs:113`), and only a scroll viewer brings a focused element into view (`ScrollContentPresenter.BringDescendantIntoView`), so a button below a clipping border's edge stays hidden when it takes the focus. CSS's `overflow:hidden` makes the box a scroll container, which the browser scrolls to show a focused element (CSSOM View, "scroll an element into view"); `overflow:clip` clips without making one (CSS Overflow 3, "clip").*

- **Given** a 40 px tall border with `ClipToBounds="True"` and a 40 px tall content control, which clips by default, each holding a 40 px text and, below its edge, a button
- **When** the visitor presses Tab twice in Chromium, the focus moving to each button
- **Then** no element of the page has scrolled: every `scrollTop` and `scrollLeft` is 0.

### LAYOUT-267: A translucent template part blends its content over its own dimmed fill

*Precedent: Avalonia's Skia renderer multiplies a visual's opacity into each thing it draws, whatever gives the opacity (Avalonia 12.2.1 `src/Skia/Avalonia.Skia/DrawingContextImpl.cs:719-748`, LAYOUT-240), and the compositor copies the effective `Opacity` (`src/Avalonia.Base/Visual.Composition.cs:141`). The web spread a control's opacity over its content only where its own value or a style set it, so a template's part at `Opacity="0.5"` was dimmed as one CSS group, its child hiding its fill.*

- **Given** a content control whose theme's template is a red border at `Opacity="0.5"` holding a blue border inset by 10 px
- **When** Avalonia renders it at 140 by 140 and the page is written and shown in Chromium at the same size
- **Then** the red border's element carries the `ao` class, the middle of the blue border is the desktop's color within 4 on each channel, and at most 1% of the pixels differ.

### LAYOUT-268: A repeater or panel laid out by the app's own code keeps the size it arranged inside a padded border

*Precedent: `ItemsRepeater` clips its items at its bounds (Avalonia.Controls.ItemsRepeater 12.0.0 overrides `ClipToBoundsProperty`'s default), and Avalonia gives it the height its layout's `MeasureOverride` returns, whatever its parent. The web wrote that height, but a border's stretched child also took `flex:1 1 0%;min-height:0`, so in a parent sized by its content the repeater collapsed to 0 px and, once it clipped (LAYOUT-265), hid every item; the Patchwork quilt in the lab showed only its sashing. A panel that arranges its children in its own `ArrangeOverride` (LAYOUT-121) collapsed the same way, and a stretched one with no width collapsed across in a parent sized by its content (the quilt's border was half its width).*

- **Given** a stack holding a border with a 10 px padding around a 300 px wide repeater laid out by a two-column layout of the app's, bound to three items, a second such border around a 300 px wide masonry panel of the app's holding a 40, a 60 and a 50 px tall border, the first and third with a text, a horizontal stack holding a third such border around a stretched repeater with no width and that layout, and a text after it, and a text below all three
- **When** the page is written and laid out in Chromium at 400 by 400 beside Avalonia's render
- **Then** the first and third items' texts, the panel's two texts, the text after the third border and the text below sit where Avalonia places them, within 2 px.

### LAYOUT-269: A scroll viewer that does not scroll down holds its content to its own height

*Precedent: Avalonia's `ScrollContentPresenter.MeasureOverride` measures its child with the viewport's height where `CanVerticallyScroll` is false, which a `VerticalScrollBarVisibility` of `Disabled` makes it (Avalonia 12.2.1 `src/Avalonia.Controls/Presenters/ScrollContentPresenter.cs`), as LAYOUT-236 does across. The web grew such a viewer's content to its own height (`flex:1 0 auto`), so a page in a viewer that does not scroll down was taller than the window; once the viewer clipped (LAYOUT-265), what lay below the window was cut and an inner viewer never scrolled (Wavelength's transcript in the lab).*

- **Given** a scroll viewer whose vertical bar is `Disabled`, holding a dock panel with a text docked at the bottom and, filling the rest, a scroll viewer around a 600 px tall border
- **When** the page is written and laid out in Chromium at 400 by 300 beside Avalonia's render
- **Then** the docked text sits where Avalonia places it, at the window's bottom, within 2 px, the inner viewer is the page's only element that scrolls (`overflow-y:auto`, its scroll height above its client height), and the document does not scroll.

## Conformance matrix

What the generated per-control comparison found in the box of a control (`tests/Aioros.Avalonia.Tests/Conformance`, [conformance](conformance.md)); each test is one of its cases.

### LAYOUT-270: Any control's minimum height holds its box

*Precedent: Avalonia's `Layoutable.MeasureCore` clamps every control's desired size between its `MinHeight` and `MaxHeight`; the web wrote `min-height` only from the writers of a few controls, and a text's own one-line floor replaced it.*

- **Given** a text with a `MinHeight` of 70 in an auto grid cell
- **When** the page is written and laid out in Chromium at 1600 px beside Avalonia's render
- **Then** the text's box is 70 px tall on both, within 2 px.

### LAYOUT-271: Bound size limits hold the box as the model gives them

*Precedent: a bound `Width` and `Height` are inline slots the plan fills (`BoundStyles.Slots`); a bound `MinWidth`, `MaxWidth`, `MinHeight` or `MaxHeight` had none, and the class kept the value of the render it was compiled from or nothing.*

- **Given** a button in a vertical stack whose `MaxHeight` of 24 is bound, and a border in a left-aligned stack whose `MinHeight` of 70 is bound
- **When** the page is written and laid out in Chromium at 1600 px beside Avalonia's render
- **Then** the button is 24 px tall and the border 70 px, as on the desktop, within 2 px.

### LAYOUT-272: A panel's minimum width wins over its width

*Precedent: Avalonia's `Layoutable.MeasureCore` takes the larger of `MinWidth` and the clamped `Width`, as CSS 2's `min-width` wins over `width` (CSS 2.1 §10.4); the panels' layouts wrote `min-width:0` after the box, which dropped the control's own.*

- **Given** a grid with a `Width` of 150 and a `MinWidth` of 260 from a style, in a vertical stack
- **When** the page is written and laid out in Chromium at 1600 px beside Avalonia's render
- **Then** the grid is 260 px wide and centered as on the desktop, within 2 px.

### LAYOUT-273: A stretched control held below its row by its maximum height is centered in it

*Precedent: Avalonia's `Layoutable.ArrangeCore` centers a stretched control its size limits keep smaller than its slot, as LAYOUT-206 does in a grid cell; in a horizontal stack the web left it at the row's top.*

- **Given** a long text with a `MaxHeight` of 24 from a theme, in a horizontal stack 120 px tall
- **When** the page is written and laid out in Chromium at 1600 px beside Avalonia's render
- **Then** the text is 24 px tall and 48 px from the stack's top on both, within 2 px.

### LAYOUT-274: A decorator's padding insets its child

*Precedent: Avalonia's `Decorator.MeasureOverride` and `ArrangeOverride` deflate the child's slot by `Padding`; the web wrote a decorator with only a padding as its child alone and dropped the padding.*

- **Given** a decorator with a `Padding` of 14,6 around a long text, from a theme in a grid cell and from a style in a vertical stack
- **When** the page is written and laid out in Chromium at 1600 px beside Avalonia's render
- **Then** the decorator's box and the text's sit where Avalonia places them, the text 14 px from the left and 6 px from the top, within 2 px.

### LAYOUT-275: An aligned control taller than its cell is held to the cell

*Precedent: Avalonia's `Layoutable.ArrangeCore` arranges a control that is not stretched at the smaller of its desired size and its slot, and only its own `Height` makes it taller (`LayoutHelper.ApplyLayoutConstraints`); its content past the slot is drawn over or clipped, as LAYOUT-230 places it. A grid item in CSS grows to its content.*

- **Given** a centered stack of three 50 px texts in a 100 px tall grid, and a check box with a long wrapped label and a `MaxWidth` of 90 from a theme in a 120 px tall cell
- **When** the page is written and laid out in Chromium beside Avalonia's render
- **Then** the stack's box and the check box's are as tall as their cells, and every text sits where Avalonia places it, within 2 px.

### LAYOUT-276: A minimum height wins over a maximum below it in a control that sizes its own height

*Precedent: Avalonia's `Layoutable.MeasureCore` applies `MaxHeight` and then `MinHeight`, so the minimum wins, as CSS 2's `min-height` wins over `max-height` (CSS 2.1 §10.7); a combo box's writer sizes its height itself and wrote no minimum, so a `MaxHeight` below Fluent's 32 px shrank it.*

- **Given** a combo box with a `MaxHeight` of 24, set locally in an auto grid cell and from a style in a grid cell at 390 px
- **When** the page is written and laid out in Chromium beside Avalonia's render
- **Then** the combo box is 32 px tall and its text sits where Avalonia places it, within 2 px.

### LAYOUT-277: A stretched control with a maximum width keeps its margins in an auto column

*Precedent: Avalonia's `Grid` sizes an auto column to its child's desired width, margins included (`Layoutable.MeasureCore` adds them), and `ArrangeCore` centers a stretched control its `MaxWidth` keeps narrower than the slot; a CSS grid item's `auto` margins add nothing to an auto track (CSS Grid §6.1, §11.5), so the track held only the maximum and the control lost its margins from its width.*

- **Given** a text with a `MaxWidth` of 90 and a `Margin` of `10,4` in a grid's auto column, set locally and bound
- **When** the page is written and laid out in Chromium beside Avalonia's render
- **Then** the text is 90 px wide, 10 px from the column's left edge, within 2 px.

### LAYOUT-278: A control with its own width is centered by its alignment, not by its maximum width

*Precedent: `Layoutable.ArrangeCore` arranges a stretched control at its size clamped by `MinMax`, where the width of its own wins over the maximum and the minimum over both (Avalonia 12.2.1 `src/Avalonia.Base/Layout/Layoutable.cs:708`), then centers it in the slot inside its margins (`:718-727`). The web centered every stretched control with a finite `MaxWidth` by auto margins computed from that maximum, so a control with a width of its own, or whose minimum wins over the maximum, lost its margins in a parent sized by its content (a stack aligned left, a canvas) and was placed by a maximum Avalonia never used; found by the conformance matrix while fixing viewboxes.*

- **Given** a border in a stack aligned left at 1600 px whose width of 150, height of 40, minimums of 260 by 70, maximums of 90 by 24 and margin of 10 and 4 are bound, a text of 20 px on a canvas at 390 px given the same lengths and limits by a container query, and a rectangle in an auto grid cell at 390 px given them by a container query
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each control holds the desktop's box: its minimum width, at its left margin in the stack and on the canvas, and centered in the cell.


### LAYOUT-279: A centered or stretched control taller than its parent's room overhangs both of its edges

*Precedent: Avalonia's `Layoutable.ArrangeCore` arranges a control at its slot less its margins, its `MinMax` limits applied after, so a `Height` or `MinHeight` larger than the slot makes it taller than the slot, and then centers it there when it is stretched or centered (`originY += (availableSizeMinusMargins.Height - size.Height) / 2`, Avalonia 12.2.1 `src/Avalonia.Base/Layout/Layoutable.cs:708-733`), so it overhangs the top and the bottom equally. The web centered an only child with auto margins or grew it with `flex:1 1 0%`, and a flex container treats auto margins as 0 when its free space is negative, so the child started at the top and overhung only the bottom (CSS Flexible Box Layout 1, §8.1, "auto margins"). The parent's `justify-content:center` aligns that negative free space as Avalonia does: it does not move a child that fits, since auto margins or growth take all the free space first (§9.5, step 12), and it centers the margin box, which is Avalonia's place for equal margins and, with the relative shift that replaces margins that differ (LAYOUT-214), for any. Found by the conformance matrix: 98 of its 3,780 cases, two in each of 55 controls, in the 220 × 64 border whose room is 50 px tall.*

- **Given** the matrix's 220 × 64 border with a padding of 6 holding, at 390 px, a button centered by a control theme with every length and limit of the matrix (70 px tall from its `MinHeight`) and a `Margin` of `10,4`, a stack panel stretched with the same lengths and limits bound from the model, and a polygon with them set locally
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each control's box and its texts are where the desktop puts them: the box 3 px above the border's top edge and overhanging its bottom by as much, within 2 px.

### LAYOUT-280: A control aligned to the bottom and taller than its parent's room overhangs its top

*Precedent: `Layoutable.ArrangeCore` puts a control aligned `Bottom` at `availableSizeMinusMargins.Height - size.Height` below its slot's top, a negative offset when the control is taller (Avalonia 12.2.1 `src/Avalonia.Base/Layout/Layoutable.cs:735-737`); the web's `margin-top:auto` is 0 when the free space is negative (CSS Flexible Box Layout 1, §8.1), so the control started at the top. The parent's `justify-content:flex-end` ends the margin box at the bottom instead.*

- **Given** the matrix's 220 × 64 border holding a border with a `MinHeight` of 70 aligned `Bottom`, set locally, and a text with a `MinHeight` of 70 and a `Margin` of `10,4` aligned `Bottom` by a style
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each control ends where the desktop ends it, at the bottom of the border's room less its bottom margin, and overhangs the top, within 2 px.

### LAYOUT-281: A centered control whose content alone is taller than its parent's room keeps its top

*Precedent: without a `Height` or a `MinHeight` of its own, a control is never taller than its slot in Avalonia: `Layoutable.MeasureCore` clamps its desired size to the room it is measured in (`src/Avalonia.Base/Layout/Layoutable.cs:609-610`) and `ArrangeCore` arranges it at the smaller of that and the slot, so it starts at the slot's top and its content runs past the bottom. Only a control with a length or a minimum of its own has its parent align its overhang (LAYOUT-279); the web's box of such a content is as tall as the content, and centering it would lift the content above the slot.*

- **Given** a 200 × 60 border holding a stack of six texts aligned `Center`, 102 px tall, with no height or minimum of its own
- **When** the page is laid out in Chromium beside Avalonia's render
- **Then** every text stands where the desktop puts it, the first at the border's top, within 2 px.

### LAYOUT-282: A wrap panel's child is never wider than the panel's room

*Precedent: Avalonia's `WrapPanel` measures every child with its own room (`childConstraint`, Avalonia 12.2.1 `src/Avalonia.Controls/WrapPanel.cs:239-247`) and arranges it at its desired size, and `Layoutable.MeasureCore` never desires more than the room it is measured in (`src/Avalonia.Base/Layout/Layoutable.cs:609-613`), so a text on one line longer than the panel is a box as wide as the panel, its text cut at its edge. A flex item's automatic minimum is its min-content width (CSS Flexible Box Layout 1, §4.5), which for a text on one line is its whole length, so the web's item was as long as its text and ran past the panel. `max-width:stretch` holds the item to its container's room less its margins (CSS Box Sizing 4, §3.1, "stretch-fit size"), and a definite maximum also caps the automatic minimum (§4.5). Found by the conformance matrix: 29 of its cases, the wrap panel's own.*

- **Given** a wrap panel holding a text longer than its room, 150 px wide from a style in a vertical stack at 1600 px, 90 px at most from a control theme in a grid at 1600 px, and 150 px wide from a container query in a wrap panel at 390 px
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** the text's box is as wide as the panel, its text cut there, and its sibling is on the next line, as the desktop draws them.

### LAYOUT-283: A dock panel's docked child is never wider than the room left to it

*Precedent: Avalonia's `DockPanel` measures each docked child with the room the children before it left (`src/Avalonia.Controls/DockPanel.cs:139-143`) and arranges it at the smaller of its desired size and that room (`:235`, `:243`, `:251`, `:259`), so a child docked left whose text is longer than the panel takes the panel's width and the filling child gets none. The web's side track was `auto`, whose minimum is its item's min-content width (CSS Grid Layout 1, §11.5), so the track grew past the panel. A side track of `minmax(0,max-content)` keeps the child's width where it fits and gives it the free space up to its width where it does not (§11.6, "maximize tracks").*

- **Given** a dock panel holding a text docked left that is longer than its room and a filling text, 150 px wide from a style in a vertical stack at 1600 px, 90 px at most from a control theme in a grid at 1600 px, and 150 px wide from a container query in a wrap panel at 390 px
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** the docked text's box is as wide as the panel and the filling text has no room, as the desktop draws them.

### LAYOUT-284: A relative panel's child is never wider than the room its place leaves it

*Precedent: Avalonia's `RelativePanel` measures each child with the panel's room less the offsets its references give it (`src/Avalonia.Controls/RelativePanel.cs:386`) and arranges it in that rectangle (`:123`), so a text longer than the panel is as wide as the panel and a text placed right of it has no room. An absolutely positioned box's width is its shrink-to-fit width, which is never less than its min-content width (CSS 2.1, §10.3.7), so the web's text ran past the panel. `max-width:stretch` holds the box to its inset-modified containing block less its margins (CSS Box Sizing 4, §3.1; CSS Positioned Layout 3, §4.1), the room past an anchored edge included.*

- **Given** a relative panel holding a text longer than its room and a text placed right of it, 150 px wide from a style in a vertical stack at 1600 px, 90 px at most from a control theme in a grid at 1600 px, and 150 px wide from a container query in a vertical stack at 390 px
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** the first text's box is as wide as the panel, its text cut there, as the desktop draws it.

### LAYOUT-285: A box held below its border and padding takes no more room than its limit

*Precedent: Avalonia's `Layoutable.MeasureCore` clamps a control's whole desired size, border and padding included, to its `MinMax` limits (Avalonia 12.2.1 `src/Avalonia.Base/Layout/Layoutable.cs:580-581`) and `ArrangeCore` arranges it at that size (`:708`), so a border with a padding of 14 and a `MaxHeight` of 0 takes no room and draws nothing outside its bounds. CSS never makes a border box smaller than its border and padding (CSS Box Sizing 3, §4, `box-sizing: border-box`: "the content width and height cannot be negative"), so the web's box kept 30 px. Found in the lab's CpanelProof, whose card leaving the Today page by `MaxHeight` 0 kept its padding on the web.*

- **Given** a stack holding a border with a padding of `16,14` and a border of 1 whose `MaxHeight` is 0, one whose `Height` is 10, and one a style holds at a `MaxHeight` of 0 through a class, each holding a text, then a text "Below"
- **When** the page is laid out in Chromium beside Avalonia's render
- **Then** "Below" stands where the desktop puts it, 10 px below the stack's top, within 2 px.

### LAYOUT-286: A box the fit module narrows keeps the maximum width the model gives it

*Precedent: a bound `MaxWidth` is written on the element's own inline style (LAYOUT-271), and Avalonia's `Layoutable.MeasureCore` measures the control within that maximum (`src/Avalonia.Base/Layout/Layoutable.cs:562-566`), so a wrap panel or a wrapping text in an `Auto` column, whose maximum the model sets to 90, is 90 px wide. The fit module narrows such a box to its widest line (LAYOUT-235, LAYOUT-244) by its inline `max-width`, and cleared it first, the model's maximum with it, so the web's box took its whole content's width. Found by the conformance matrix while clamping wrap panels' children (LAYOUT-282).*

- **Given** a wrap panel holding a text longer than its room and a wrapping text, each in a grid's `Auto` column at 1600 px with a `MaxWidth` of 90 bound from the model
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each box is 90 px wide as the desktop draws it, the panel's second text on the next line and the wrapping text on seven lines.

### LAYOUT-287: A stretched relative panel takes its whole room in a parent sized by its content

*Precedent: `RelativePanel.MeasureOverride` desires its whole available length on an axis where it stretches and has no length (Avalonia 12.2.1 `src/Avalonia.Controls/RelativePanel.cs:57-60`, `:523-527`, LAYOUT-246), so in a left-aligned stack 300 px wide at most it makes the stack 300 px wide, and in a wrap panel, which measures it with the panel's own room (`src/Avalonia.Controls/WrapPanel.cs:239-247`), it fills the panel's width, or its line's height. The web's panel, whose children are absolutely positioned, contributed no width to a parent sized by its content (CSS 2.1, §10.3.7), so the left-aligned stack had no width and hid the panel, and a wrap panel's item was as wide and as tall as the panel's children. An infinite width held by `max-width:stretch` is as wide as the parent's room once the parent is laid out and makes a parent sized by its content as wide as its own room (CSS Values 4, §10.7.1, `infinity`; CSS Box Sizing 4, §3.1); a wrap panel's line is as tall as the panel's definite height through `height:100%`.*

- **Given** a stretched relative panel with no length, holding a text and a text placed right of it, in a stack aligned left with a `MaxWidth` of 300 at 1600 px from a style, in a wrap panel aligned `Center` at 1600 px, and in a wrap panel aligned `Top` at 1600 px set locally
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each panel and its texts are where the desktop draws them: 300 px wide in the stack, as tall as the wrap panel when centered and as wide as it when aligned to the top.

### LAYOUT-288: A relative panel's child placed left of a sibling may reach past the panel's left edge

*Precedent: before it measures a child, Avalonia's `RelativePanel` gives its left edge an offset from `AlignLeftWithPanel`, `AlignLeftWith` or `RightOf`, and its right edge one from `AlignRightWithPanel` or `AlignRightWith`, but none from `LeftOf` or `AlignHorizontalCenterWith`, which it places only after the measure (Avalonia 12.2.1 `src/Avalonia.Controls/RelativePanel.cs:300-386`, `:389-392`); so a child left of a sibling is measured with the panel's whole width and, wider than the room left of that sibling, reaches past the panel's left edge. The box's inset-modified containing block ends at the anchor, so `max-width:stretch` (LAYOUT-284) would hold it to that room; such a child is held to the panel's width less its margins instead. Found by the compatibility bench's ControlCatalog `RelativePanel` page, whose "Rect15 (LeftOf Rect2, AlignTopWith Rect9)" reaches past the panel.*

- **Given** a relative panel 300 px wide holding a 50 px box centered in it and, left of that box, a border whose text with its padding is 180 px long
- **When** the page is laid out in Chromium beside Avalonia's render
- **Then** the text stands where the desktop puts it, starting left of the panel's left edge, within 2 px.

### LAYOUT-289: A relative panel on a carousel's page keeps one plan whatever its texts

*Precedent: a scroll presenter whose content scrolls itself measures it within its own room instead of an unbounded one (Avalonia 12.2.1 `src/Avalonia.Controls/Presenters/ScrollContentPresenter.cs:422-427`, `:870-872`); a carousel's panel scrolls itself (`src/Avalonia.Controls/VirtualizingCarouselPanel.cs:22`, `:108`) through its items presenter (`src/Avalonia.Controls/Presenters/ItemsPresenter.cs:83`, `:116`) and measures each slide within the carousel's room (`VirtualizingCarouselPanel.MeasureOverride`), where the writer realizes the slides in a horizontal stack. So a stretched relative panel on a carousel's page is as wide as the carousel, not as wide as its texts. Found by the lab's Jess app, whose birds' page stopped keeping a plan when the panel's width came from its texts.*

- **Given** a carousel 300 px wide whose page is a relative panel holding a text the model gives
- **When** the page is compiled with one model and answered with another
- **Then** its plan is kept and writes for each model what Avalonia's render writes.

### LAYOUT-290: A canvas's child is as wide as its content

*Precedent: Avalonia's `Canvas.MeasureOverride` measures every child with infinite room (Avalonia 12.2.1 `src/Avalonia.Controls/Canvas.cs:147-157`) and arranges it at its desired size, so a child without a width of its own is as wide as its content whatever the canvas's width. The web's child is absolutely positioned, and CSS gives such a box with an automatic width the smaller of its content's preferred width and its containing block's (CSS 2.1 §10.3.7, shrink-to-fit), so a relative panel or a layout transform on a canvas, whose children are themselves placed out of flow or scaled, took the canvas's whole width, 390 or 1600 px. A canvas's child with no width of its own is now `width:max-content`.*

- **Given** a relative panel on a canvas at 390 px centered from the theme, a stretched relative panel on a canvas at 1600 px bound to the model, and a stretched layout transform control on a canvas at 1600 px, each from the matrix's cases
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each control and its texts are where the desktop draws them: the panel as wide as its two texts, not as the canvas.

### LAYOUT-291: A native element's natural width is the width Avalonia measures its control at

*Precedent: in a horizontal stack, a wrap, a canvas or an automatic column Avalonia measures a control with infinite room and keeps its desired size: a slider desires its thumb, 20 px under Fluent (Avalonia 12.2.1 `src/Avalonia.Controls/Primitives/Track.cs:188-210`, `src/Avalonia.Themes.Fluent/Controls/Slider.xaml:43`, `:175`), a horizontal progress bar its template's `MinWidth` of 200 px (`ProgressBar.xaml:104-107`), a data grid its columns' widths and its row headers, a calendar date picker its text box and its 20 px button with their margins (`CalendarDatePicker.xaml`). Chromium gives a range input 129 px, a `<progress>` 100% of its parent (1600 px in a stack), a table its percentage width and a date input its own field width, and none of them stretches only where Avalonia does. A data grid's natural width is written only where its columns have fixed widths: an automatic column is as wide as the rows the model gives, which a page's plan does not hold. A native element now carries size containment with Avalonia's width as its intrinsic width (CSS Containment 2 §3.3, `contain:inline-size` with `contain-intrinsic-inline-size`) and an automatic width, so it is that wide where its slot is sized by it and still stretches in a stretched slot.*

- **Given** a slider in a horizontal stack at 390 px, a slider on a canvas at 1600 px, a slider centered in a grid cell at 1600 px, a progress bar aligned left in a horizontal stack at 1600 px, a stretched progress bar in a wrap at 1600 px, a data grid with two columns 100 and 90 px wide in a horizontal stack at 1600 px and a calendar date picker in a horizontal stack at 1600 px, each from the matrix's cases
- **When** each case is rendered by Avalonia and by Chromium and compared element by element, within the recorded limits
- **Then** each control is as wide as the desktop draws it: the slider 20 px, the progress bar 200 px, the stretched ones as wide as their slot.

### LAYOUT-292: A dock panel gives its docked children their room in order

*Precedent: `DockPanel.MeasureOverride` and `ArrangeOverride` give each docked child the smaller of its desired length and the room the children before it left (Avalonia 12.2.1 `src/Avalonia.Controls/DockPanel.cs:125-207`, `:215-273`), so in a 300 px panel two children 200 px wide docked to the left take 200 and 100 px and the filling child nothing. CSS Grid resolves content-sized tracks together and shares the room they lack among them (CSS Grid 1 §12.5, §12.6), so the web drew both 150 px wide. The fit module, which already narrows wrapped texts (LAYOUT-286), writes the tracks Avalonia arranges for a dock panel with two children or more docked on one axis (`data-aioros-dock`), only where they do not fit, on each load, answer and resize.*

- **Given** a dock panel 300 by 60 px with two 200 px borders docked to the left and a filling border, the same with the second docked to the right, a dock panel 300 by 100 px with a 70 px border docked to the top and another to the bottom, a dock panel 390 px wide with two long texts docked to the left and a filling text, and a dock panel 300 px wide whose 100 px borders docked to the left and right fit
- **When** each case is rendered by Avalonia and by Chromium with the fit module and compared element by element
- **Then** each child is where the desktop draws it: the first docked child at its whole length, the second with what is left, the filling child with nothing where nothing is left, and the panel that fits unchanged.

### LAYOUT-293: A relative panel laid out larger than its children grows their rectangles as Avalonia does

*Precedent: `RelativePanel.MeasureOverride` measures the children within their bounds and `ArrangeOverride` arranges each in the rectangle from the offsets the measure found to the panel's far edge less the far offset (Avalonia 12.2.1 `src/Avalonia.Controls/RelativePanel.cs:60-71`, `:123`), so in a panel laid out larger than its children, by a `MinHeight` or `MinWidth` above them or by a scroll viewer that arranges it at its viewport, a stretched child grows into the gained room, a child with a length of its own is centered in its rectangle, one aligned to the far side sits at the panel's far edge, and a sibling placed right of or below it keeps its measured offset. The web's children, absolutely placed at their near edge and anchored to their siblings' boxes, kept their own size or followed a grown sibling's edge. On an axis where the panel gains room the writer now places each child by both offsets, read by arranging the panel at its desired size, and aligns it in that rectangle (CSS Box Alignment 3, `justify-self` and `align-self` on absolutely positioned boxes); a panel whose children's lengths or texts follow the model keeps its anchors, as offsets read from one model would not hold for the next; the panel's own lengths only decide the room it gains.*

- **Given** a relative panel with a minimum of 300 by 200 px aligned to the top left, holding a 60 px border, a 40 px border below it and a text right of it aligned right; a scroll viewer at 390 by 300 px holding a relative panel with a text, a 20 px border right of it and a text aligned right with the first and below it; the matrix's relative panels in a stack at 390 px with a `MinHeight` of 70 under a container query and in a scroll viewer at 1600 px aligned to the top; and a panel whose texts the model gives, which keeps its anchors so its plan holds for every model
- **When** each case is rendered by Avalonia and by Chromium and compared element by element, and the last is planned
- **Then** each child is where the desktop draws it: the 60 px border centered in its rectangle, the stretched texts and borders filling theirs, and each sibling at its measured offset; and the panel whose texts the model gives is compiled with one model and answered with another with its plan kept, writing what Avalonia's render writes for each.

### LAYOUT-294: An aligned control in an automatic column keeps its own maximum width, not its slot's

*Precedent: an automatic grid column measures its children with infinite width and is as wide as the widest of them (Avalonia 12.2.1 `src/Avalonia.Controls/Grid.cs`, `MeasureCell`), and `Layoutable.MeasureCore` lets a `MinWidth` win over a smaller `MaxWidth` (`src/Avalonia.Base/Layout/Layoutable.cs:580-581`), so a control aligned right with a `MinWidth` of 260 and a `MaxWidth` of 90 makes its column 280 px wide with its margins and sits at its left. The writer holds an aligned control's maximum to its slot (`min(90px, calc(100% - 20px))`) where its slot may be narrower than it, and in an automatic column that percentage made the item's contribution to the column depend on the column itself, which CSS resolves from the content alone (CSS Sizing 3 §5.2.1, cyclic percentages), so the column was as wide as the text and the control overflowed to the right. A control measured with unbounded room on that axis now keeps only its own maximum.*

- **Given** a button, a text and an auto complete box with a long text, each with a `MinWidth` of 260, a `MaxWidth` of 90, a `Margin` of 10,4 and aligned right, in an automatic column at 390 px under a container query, from the matrix's cases
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each control starts 10 px into the column and is 260 px wide, as on the desktop.

### LAYOUT-295: A control's padding and margin are mirrored in a right-to-left flow, a text's padding is not

*Precedent: Avalonia draws a control whose flow direction differs from its parent's mirrored, its box flipped across its width (Avalonia 12.2.1 `src/Avalonia.Base/Visual.cs:840-861`, `InvalidateMirrorTransform`, drawn through `new Matrix(-1, 0, 0, 1, width, 0)` in `src/Avalonia.Base/Rendering/ImmediateRenderer.cs:56`), and a `Thickness` is laid out physically before that flip, so a `Padding` of 10 on the left of a text box sits at its right in a right-to-left page, and so does a `Margin`. A `TextBlock`, a `TextPresenter` and an `Image` bypass the mirror (`TextBlock.cs:394`, `Presenters/TextPresenter.cs:369`, `Image.cs:90`), so a text's own padding stays where it is set. CSS keeps a physical padding in place under `dir="rtl"`; its inline sides (CSS Logical Properties 1 §4.4) follow the flow. A control's uneven padding and margin are now also written as `padding-inline` and `margin-inline`, the same sides in a left-to-right page, bound ones too, and a number box's spin room is added at the inline end after it (TEXT-247). Found in the lab's Babel, whose Arabic booking form drew its fields' text 4 px off the desktop's.*

- **Given** a right-to-left horizontal stack holding a text box with Fluent's padding (10,6,6,5), a number box with Fluent's padding, a border with a padding of 20 on its left around a text, a text with a padding of 20 on its left, and a border with a margin of 30 on its left
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each control and its text are where the desktop draws them: the text box's and the number box's text 10 px from their right edge, the border's text 20 px from its right edge, the text 20 px from its own left edge, the margined border 30 px from the panel's right edge.

## Right-to-left placement

*Precedent for this section: Avalonia draws a right-to-left subtree through one mirror matrix, `new Matrix(-1, 0, 0, 1, width, 0)`, at the visual where the flow changes (Avalonia 12.2.1 `src/Avalonia.Base/Visual.cs:840-861`, `InvalidateMirrorTransform`), composed before that visual's own render transform (`src/Avalonia.Base/Visual.Composition.cs:165-178`, `src/Avalonia.Base/Rendering/ImmediateRenderer.cs:56`, `src/Avalonia.Base/VisualTree/VisualExtensions.cs:271-287`). So a control's offset in its parent (its canvas place, its relative panel anchors, its margin) and its render transform are taken in its parent's space, mirrored when the parent flows right to left, whatever the control's own direction, while its padding and content are in its own. CSS keeps `left`, `right`, `anchor()` sides and `transform` physical under `dir="rtl"` (CSS Writing Modes 4 §2.1 leaves physical properties alone) and maps an inline inset or margin by the element's own direction (CSS Logical Properties 1 §4; measured in Chromium: `inset-inline-start:20px` on a `dir="ltr"` child of a `dir="rtl"` box lands at the left), so the web mirrors these where the page is written, by the parent's flow: the sides swapped, a transform conjugated by the mirror (`scale(-1,1) T scale(-1,1)` with its origin mirrored across the box). Found while measuring round 6's conformance run: `Canvas.Left="20"` in a 390 px right-to-left canvas draws at x 330 on the desktop and at 20 on the web.*

### LAYOUT-296: A canvas's child is placed from its right edge in a right-to-left canvas

- **Given** a right-to-left canvas 390 px wide holding a 40 × 20 border at `Canvas.Left="20"` and a text at `Canvas.Left="100"`; one holding a border at `Canvas.Right="30"`; one holding a border whose own flow is left to right at `Canvas.Left="20"`; and a left-to-right canvas inside a right-to-left stack, holding a border at `Canvas.Left="20"`
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each child is where the desktop draws it: the first border at x 330 and the text's right edge 100 px from the canvas's right edge, the border placed by its right side 30 px from the canvas's left edge, the left-to-right border at x 330 as well, its content in its own left-to-right order, and the inherited canvas's border at x 330; a canvas in a left-to-right page writes `left` and `right` as before.

### LAYOUT-297: A relative panel's anchors and offsets are mirrored in a right-to-left panel

- **Given** a right-to-left relative panel 300 px wide holding a border `a`, a border `RightOf="a"`, a border aligned with the panel's right edge below `a` and a text below `a`; and one whose border `a` has a margin of 10 on its left and whose neighbor `RightOf="a"` has a margin of 15 on its left
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each child is where the desktop draws it: `a` at the panel's right edge, its neighbor left of it, the right-aligned border at the panel's left edge, the text at the right edge, and the margins 10 and 15 px on the right side of each border.

### LAYOUT-298: A render transform is mirrored in a right-to-left parent, and not where the flow turns

- **Given** in a right-to-left stack a 60 × 30 border translated by (30, 5), a border rotated by 30° about its top left corner (`RenderTransformOrigin="0,0"`), and a border transformed by `skewX(20deg) translateX(10px)` around a narrow border at its left; and in a left-to-right stack a right-to-left border translated by 30
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each border is where the desktop draws it: the translated one 30 px left of its place, the rotated one turned about its top right corner the other way, the skewed one leaning the other way, and the right-to-left border in the left-to-right stack 30 px right of its place, its own transform taken in its parent's space.

### LAYOUT-299: A layout transform is mirrored in a right-to-left control

- **Given** in a right-to-left stack a layout transform control holding an 80 × 40 border with a 20 × 20 border at its top left, transformed by a skew of 20° on X, by a rotation of 90°, and by a scale of 0.5
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each border is where the desktop draws it: the child transformed about its top right corner, conjugated by the mirror, the small border at the transformed child's right, and the scaled child held at the control's right edge; a left-to-right layout transform is written as before.

### LAYOUT-300: A control whose flow turns keeps its margin where its parent lays it out

- **Given** in a left-to-right stack a right-to-left border with a margin of 40 on its left, and in a right-to-left stack a left-to-right border with a margin of 40 on its left, and a right-to-left border whose margin is bound to the model in a left-to-right stack
- **When** each case is rendered by Avalonia and by Chromium and compared element by element, and the bound one is rendered for the model
- **Then** the first border is 40 px from its parent's left edge, the second 40 px from its parent's right edge, as Avalonia lays out a margin in the parent's space; the margin's inline sides are written right side first on such a control (`margin-inline:0px 40px`), the bound one through its slot's turned format.

### LAYOUT-301: Frozen grid columns, a color slider and a tool tip's arrow follow a right-to-left flow

- **Given** a right-to-left data grid with one frozen column, a right-to-left hue slider at 180, and a right-to-left border whose tool tip's template draws an arrow beside its bubble
- **When** the page is rendered
- **Then** the frozen column's cells and header stick at the grid's right (`position:sticky;right:0px`), the slider's gradient runs to the left with its thumb placed from its right edge, and the arrow is placed from the bubble's right edge, where a left-to-right page writes `left` and `to right` as before.

### LAYOUT-302: A stack panel's negative spacing overlaps its children as Avalonia does

*Precedent: `StackPanel.ArrangeOverride` places each visible child after the one before it plus `Spacing`, and `MeasureOverride` adds the spacing between visible children (Avalonia 12.2.1 `src/Avalonia.Controls/StackPanel.cs:276-293`, `:322-337`), with no lower bound, so a spacing of -6 draws each child 6 px over the one before and makes the stack 6 px shorter per child; Avalonia mirrors a right-to-left stack, as LAYOUT-295 measured. CSS `gap` takes no negative length (CSS Box Alignment 3 §8.1, `<length-percentage [0,∞]>`), so the browser dropped the declaration and laid the children apart; the logical margins of CSS Logical Properties 1 §4.4 follow the flow as Avalonia's mirror does. Found in the lab's CpanelProof, whose team avatars overlap by `Spacing="-6"` on the desktop and stood apart on the web.*

- **Given** a horizontal stack with a spacing of -6 holding three 40 by 30 px borders, the second with a margin of 4 on its left and a hidden one before it; the same stack vertical; the horizontal one in a right-to-left flow; a reversed horizontal stack; a list whose items panel is a horizontal stack with a spacing of -6; and a list box whose items panel is the same stack
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each child is where the desktop draws it: the first at the stack's start, each next one 6 px over the one before it (the margined one 4 px further), in the right-to-left case from the right, in the reversed one from the end; each stack is as long as Avalonia measures it, 6 px shorter per child after the first; and the lists' items overlap the same way.

### LAYOUT-303: A stack panel's spacing bound from the model is written by the engine as the model gives it

- **Given** a horizontal stack whose `Spacing` is bound to the model, holding two borders
- **When** the page is compiled for a spacing of -6 and rendered for -6 and for 8
- **Then** the plan is not kept and says that `StackPanel.Spacing is bound, and the plan does not follow it`, and the engine writes, for -6, the stack's overlap class with its `margin-inline-start:-6px` rule and no `gap`, and for 8, `gap:8px` and no overlap class.

*Precedent: the plan already refuses a binding it has no slot for and names it (`PlannedVisibility.CheckPlannable`), as Next.js names the dynamic API that opts a route out of static rendering; a bound spacing is answered by the engine, which writes the model's value at each render.*

### LAYOUT-304: A child's margin bound from the model adds a negative stack spacing

*Precedent: Avalonia arranges a stack's child in the slot the spacing moved and deflates that slot by the child's margin, whatever gives the margin (Avalonia 12.2.1 `src/Avalonia.Controls/StackPanel.cs:322-337`, `src/Avalonia.Base/Layout/Layoutable.cs`, `ArrangeCore`), so a bound margin and the spacing add up as a local one does (LAYOUT-302). A bound margin is written in the element's inline style, which outranks the overlap rule, so the plan writes the leading side once more after it as `calc(<side> + var(--so,0px))`, a slot formatted from the same bound thickness, as round 6 writes the bound margin's inline sides (LAYOUT-295).*

- **Given** a stack with a spacing of -6 holding a 40 by 30 px border and, second, a border whose margin the model gives as 4 on its leading side: horizontal, vertical, horizontal in a right-to-left flow, and horizontal holding a text box whose margin the model gives
- **When** each case is rendered by Avalonia and by Chromium and compared element by element, and the horizontal stack is compiled for a margin of 4,0,0,0 and rendered for 4,0,0,0 and for 10,0,2,0
- **Then** each second child is where the desktop draws it, 6 px over the first and its margin further; the plan is kept and writes what the engine writes for both margins, the leading side `margin-inline-start:calc(4px + var(--so,0px))` and `calc(10px + var(--so,0px))`; a text box that shows validation messages, whose whole box is a wrapper of its own, writes its bound margin and that side on the wrapper and none on its input.

### LAYOUT-305: A child whose flow turns overlaps in its stack's space

*Precedent: Avalonia lays out a child's margin and its stack's spacing in the stack's space, whatever the child's own flow (Avalonia 12.2.1 `src/Avalonia.Controls/StackPanel.cs:322-337`, and a turned control's margin in its parent's space, LAYOUT-300), while CSS maps a logical side by the element's own direction, so the leading `margin-inline-start` of the overlap rule (LAYOUT-302) lands on the other side of a child whose `dir` differs from its stack's. The rule takes the spacing on the inline end of such a child, matched with `:dir()` on the stack and on the child (Selectors 4 §8.1), and a margin the child carries, local or bound, writes its leading side as round 7 writes a turned control's margin, its right side first (`MirroredFlows.Turned`).*

- **Given** a horizontal stack with a spacing of -6 holding a 40 by 30 px border and, second, a 40 by 30 px border that flows right to left: with no margin, with a margin of 12,0,0,0, and with a margin of 12,0,0,0 the model gives; and a right-to-left stack whose second border flows left to right, with no margin and with a margin of 12,0,0,0
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each second border is where the desktop draws it, 6 px over the first and its margin further, on the side the stack's flow leads with.

## Conformance, stretched children

### LAYOUT-306: A stretched only child its maximum height holds below its slot is centered in it

*Precedent: `Layoutable.ArrangeCore` arranges a stretched child at its slot's size clamped by its `MaxHeight`, and centers the smaller box in the slot (Avalonia 12.2.1 `src/Avalonia.Base/Layout/Layoutable.cs:665-740`), in a scroll viewer's content as anywhere else. The web's column grew the child to its `max-height` and left it at the top; auto margins center it in a flex column (CSS Flexbox 1 §8.1), and a scroll viewer's content, whose height is its child's, centers it by its `safe center` mark.*

- **Given** an image with `MaxHeight=24` stretched in a scroll viewer, with and without margins, and a border with `MaxHeight=24` stretched in a scroll viewer
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each child is centered in its slot, where the desktop draws it, within 2 px.

## Conformance, templates

### LAYOUT-307: A text a content presenter shows on one line stays on one line

*Precedent: a content presenter shows a text in a `TextBlock` it builds (Avalonia 12.2.1 `src/Avalonia.Controls/Presenters/ContentPresenter.cs:646-668`, `src/Avalonia.Controls/Templates/FuncDataTemplate.cs:14-31`), whose `TextWrapping` it inherits from the presenter, `NoWrap` unless the template sets it (`ContentPresenter.cs:112-113`, `src/Avalonia.Controls/TextBlock.cs:137-139`), and which clips its line at its own bounds (`TextBlock.cs:179`); Fluent's radio button, tree item, menu item and transitioning content control presenters set none (`Themes.Fluent/Controls/RadioButton.xaml:66`, `TreeViewItem.xaml:90-98`, `MenuItem.xaml:98`, `TransitioningContentControl.xaml`). The web wrapped the text onto as many lines as its box needed; `white-space:pre` keeps it on one and `overflow:clip` cuts it at the box.*

- **Given** the matrix's radio button, transitioning content control, tree view and menu with a long text, in narrow, aligned and limited boxes
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each text is on one line, clipped where the desktop clips it, its box where the desktop draws it within 2 px.

### LAYOUT-308: A group box is laid out as Fluent's template lays it out

*Precedent: Fluent's group box is a grid of a 6 px gutter, an automatic header column, a star column and a 6 px gutter, over rows of the header's two halves, the content and a 6 px gutter; the header spans the first two rows of its column, the frame starts at the second row with its top line cut across the header (`BorderGapMaskConverter`), and the content sits in the third row across the header and star columns with the group's `Padding` as its presenter's `Margin` (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/GroupBox.xaml`, `src/Avalonia.Controls/Converters/BorderGapMaskConverter.cs`); the presenter arranges a content that is not stretched at its own desired size, which counts the presenter's margin (`src/Avalonia.Controls/Presenters/ContentPresenter.cs:695-769`). The web's flex fieldset let the header and the padding decide the box and dropped the content alignments; a CSS grid holds the template's tracks, a floated `<legend>` is a grid item rather than the fieldset's rendered legend (HTML §15.3.13), and `calc-size(auto, size + 8px)` with a negative margin on the open side grows the content by the presenter's margin without widening what it asks of its parent.*

- **Given** the matrix's group box in a grid, an automatic column, a horizontal stack, a dock and a left-aligned stack, with its content alignments and padding set by a local value, a style, a binding and a theme
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** the group's box, its header and its content are where the desktop draws them, within 2 px.

### LAYOUT-309: A separator draws its line over the room its template's border takes

*Precedent: Fluent's separator template is a border of the separator's `Height`, aligned as the separator, whose `Padding` is the separator's `Margin` and whose background is the stroke (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/Separator.xaml`), so a separator that is not stretched is as wide as its margin again, the 1 px line is only as wide as that border, at the middle of a taller box, at the whole pixel `Layoutable.ArrangeCore` rounds its offset to (`src/Avalonia.Base/Layout/Layoutable.cs:665-740`). The web filled the whole box with the stroke and gave an aligned separator no width; the margin as inline padding gives it that width, and a background sized and placed as the border draws the line.*

- **Given** the matrix's separator in a grid, an automatic column, a vertical and a horizontal stack, a left-aligned stack and a wrap panel, aligned, limited and with a margin, from a local value, a binding and a theme
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** the separator's box is where the desktop draws it within 2 px and its line's color at its left, top and center is the desktop's.

## Conformance, alignment

### LAYOUT-310: A bottom-aligned control with a bound margin in a scroll viewer sits at the bottom of its viewport

*Precedent: a scroll viewer's presenter arranges its child over the viewport, or over the extent when the child is larger (Avalonia 12.2.1 `src/Avalonia.Controls/Presenters/ScrollContentPresenter.cs`), and `Layoutable.ArrangeCore` puts a bottom-aligned child at the bottom of that slot less its margin (`src/Avalonia.Base/Layout/Layoutable.cs:690-740`), so a 70 px button with a margin of 10,4 in a 120 px viewport starts 46 px down. The web placed such a child with `margin-top:auto`, which a bound margin written inline replaces, so it stayed at the top; a child with a bound margin takes the bottom mark that places it with `align-self` instead, `safe flex-end` in a scroll viewer so it grows the extent rather than overhanging its top.*

- **Given** the matrix's button, check box, group box, label, scroll viewer and toggle switch aligned to the bottom of a scroll viewer at 390 px, their margin bound
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each control's box and text are where the desktop draws them, within 2 px.

### LAYOUT-311: An aligned control is arranged no taller than its parent's room

*Precedent: `Layoutable.MeasureCore` clamps a control's desired size, margins included, to the size its parent makes available (Avalonia 12.2.1 `src/Avalonia.Base/Layout/Layoutable.cs:609-613`), and `ArrangeCore` arranges a control that is not stretched at the smaller of that and its slot (`Layoutable.cs:702-710`), its content running past; so a toggle switch, a calendar or a tab control in a 64 px border is at most 50 px high however tall its content. The web let the aligned box grow to its content; an aligned control with no height of its own is held to its parent's room less its margins, and to the smaller of that and its `MaxHeight`, as `max-height`.*

- **Given** the matrix's toggle switch, calendar and tab control aligned inside a border at 390 and 1600 px, from a style, a local value and a container query
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each control's box is the desktop's within 2 px.

## Conformance, content placement

### LAYOUT-316: A content presenter places its text by its content alignment

*Precedent: both of `HeaderedContentControl`'s template presenters take the control's content alignments (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/HeaderedContentControl.xaml:16-27`), and `ContentPresenter.ArrangeOverrideImpl` arranges a child at its desired width, no wider than the presenter, at the start, the middle or the end of its box (`src/Avalonia.Controls/Presenters/ContentPresenter.cs:690-760`), the text's lines placed inside by its own `TextAlignment`. The web left a headered content control's texts at their presenter's start whatever its `HorizontalContentAlignment`; a presenter holding a text now places it across, held to the presenter's width where the room is bounded.*

- **Given** the matrix's headered content control with its content aligned right (bound) in a grid and centered (local) in an automatic column at 390 px, and a content control aligned right inside a container query
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each text is where the desktop draws it, within 2 px.

### LAYOUT-317: A layout transform control takes its own size within its limits and its room

*Precedent: `Layoutable.MeasureCore` takes a control's own `Width` and `Height` over its content's and holds the result between its minimum and maximum, the minimum winning (Avalonia 12.2.1 `src/Avalonia.Base/Layout/Layoutable.cs:562-581`), and `LayoutTransformControl.MeasureOverride` measures its child in the largest size the transform leaves of the room it is given (`src/Avalonia.Controls/LayoutTransformControl.cs:117-160`, `ComputeLargestTransformedSize` at `:300`), so a scaled text is no wider than its slot. The web wrote the scaled child's size as the control's least width and height after its box's limits, which overrode them, ignored the control's own size, and let the box grow past its slot.*

- **Given** the matrix's layout transform control 150 px wide in an automatic column and a canvas and 40 px high in a vertical stack at 1600 px, and in a vertical stack at 390 px
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** the control's box and its text's box are the desktop's within 2 px, and the content is shown where the desktop shows it.

### LAYOUT-318: A stretched control held below its slot by a bound maximum height is centered in it

*Precedent: `Layoutable.ArrangeCore` centers a stretched control its `MaxHeight` keeps shorter than its slot (Avalonia 12.2.1 `src/Avalonia.Base/Layout/Layoutable.cs:690-737`); LAYOUT-206 and LAYOUT-306 center it on the web for a maximum set in the markup. A bound maximum was left at the top of its slot, as its value is only known when the model is written; the centering holds for any value, a control whose bound maximum is infinite filling its slot as a stretched one does.*

- **Given** the matrix's headered content control in a dock panel and content control in a grid, each with a bound `MaxHeight` of 24 px, at 1600 px
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each control's box and its texts are where the desktop draws them, within 2 px.
