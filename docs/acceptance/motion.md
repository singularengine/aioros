# Motion

Avalonia animations, transitions and pointer states written as CSS (`src/Adapters/Aioros.Avalonia/Html/Looks/MotionStyles.cs`, `StateStyles.cs`), and the transitions a page is in the middle of when it is written (`Html/Looks/Entrances.cs`). The browser runs them; no script is involved.

45 criteria. Each has an identifier and exactly one test.

## Motion

### MOTION-01: Style animations become CSS animations

- **Given** a style with an animation of opacity, size or background on a control (selector by type and classes)
- **When** the page is rendered
- **Then** the control has a CSS animation with the same duration, easing, delay, iteration count, direction and fill mode, and its key frames set the same properties at the same cues.

### MOTION-02: Transform animations become CSS transforms

- **Given** an animation whose key frames set properties of the control's render transforms (`ScaleTransform.ScaleY`, `TranslateTransform.X`, `RotateTransform.Angle`, `SkewTransform.AngleX`, alone or in a `TransformGroup`)
- **When** the page is rendered
- **Then** each CSS key frame sets `transform` to every transform of the control in order (`translate` in px, `scale`, `rotate` and `skew` in deg), taking the values the frame does not set from the control, and the control's `RenderTransformOrigin` becomes its `transform-origin`.

### MOTION-03: Transitions become CSS transitions

- **Given** a control with transitions of opacity, background, foreground, border brush and render transform
- **When** the page is rendered
- **Then** its CSS `transition` lists `opacity`, `background-color`, `color`, `border-color` and `transform` with each duration, easing (linear when none is set, as in Avalonia) and delay.

### MOTION-04: Pointer styles become hover and active rules

- **Given** styles for `:pointerover` and `:pressed` on a container with classes, and for its descendants (`Border.tile:pointerover TextBlock`), and a `Button.link` whose content holds a `TextBlock` and a `Border.underline` with styles for its content in its states (`Button.link:pointerover TextBlock` a foreground, `Button.link:pointerover Border.underline` a `RenderTransform` from `scaleX(0)` to `scaleX(1)` eased by a transition, `Button.link:pressed Border.underline` an opacity; Motion Lab's navigation links)
- **When** the page is rendered
- **Then** the container's `:hover` and `:active` rules set the background, border brush, box shadow, opacity and transform those styles give it, and its descendants' rules under the container's `:hover` set their foreground, background, opacity and transform, with the values the styles set even when transitions animate towards them; properties the styles do not change, and properties set locally on the element (which win over styles in Avalonia), are not written; the button's content takes its looks under the button's `:not(:disabled):hover` and `:not(:disabled):active` rules (Avalonia neither points at nor presses a disabled button), on each part's own class beside its transition, while the button's own look in its states stays its theme's, and a button without such styles carries no state class.

### MOTION-07: Focus styles of containers become focus rules

- **Given** styles for `:focus-within` (border brush `#3366FF`) and `:focus-visible` (a box shadow) on a container with classes
- **When** the page is rendered
- **Then** the container has a `:focus-within` rule setting `border-color:#3366ff` and a `:focus-visible` rule setting the box shadow, as Avalonia gives the container while a descendant is focused or it is focused from the keyboard.

### MOTION-20: Animations follow the selectors Avalonia matches

- **Given** animations in styles whose selectors are not a bare type and classes, as a landing page staggers its entrances: `:is(Control).e1` (any control with the class) and a descendant selector `Border.card TextBlock`
- **When** the page is rendered
- **Then** each control Avalonia matches gets the animation (the selector matched as Avalonia matches it, not by its text) and a control it does not match (without the class, outside the card) gets none.

### MOTION-21: Style animations run at once under reduced motion

- **Given** a style animation written as CSS (MOTION-01)
- **When** the visitor prefers reduced motion (`prefers-reduced-motion: reduce`)
- **Then** it runs at once, with no duration and no delay, once, so the control shows the animation's end without moving (an entrance shows its final state, a loop stops); nothing else of the page changes.

*Precedent: WCAG 2.3.3 (animation from interactions) and the common `prefers-reduced-motion` reset that collapses durations instead of removing animations whose fill holds the visible state.*

### MOTION-22: Revealed controls are marked for their script

- **Given** a control with `a:Web.Reveal="True"` whose style animates it
- **When** the page is written
- **Then** its element carries `data-aioros-reveal` beside its animation, and a control without the hint carries no mark.

### MOTION-25: Gradient foregrounds paint the glyphs

- **Given** a text whose `Foreground` is a linear, radial or conic gradient (a heading in a brand gradient)
- **When** the page is written
- **Then** its element paints the gradient through its glyphs: `background` is the gradient, clipped to the text (`background-clip:text` and `-webkit-background-clip:text`) and the text's own color transparent (`color` and `-webkit-text-fill-color`), as Avalonia fills the glyphs with the brush; a solid foreground is written as its `color`, as before.

### MOTION-26: Swept gradients move across the text

- **Given** a text with a gradient foreground and `a:Web.Sweep="4"`
- **When** the page is written
- **Then** its gradient is drawn twice as wide as the text and repeats (`background-size:200% 100%`), and it moves one whole gradient to the right every 4 seconds without end (`@keyframes` from `background-position:0 0` to `-200% 0`, `linear`, `infinite`), still for a visitor who prefers reduced motion (MOTION-21); the hint on a text with a solid foreground writes nothing.

*Precedent: the animated gradient headings of Vercel's and Astro's landing pages, `background-clip:text` with a moving `background-position`.*

### MOTION-27: Counting texts are marked with their duration

- **Given** a text with `a:Web.CountUp="1.5"`
- **When** the page is written
- **Then** its element carries `data-aioros-count="1500"` (the count's milliseconds) and holds its text as it is, the value a visitor without script reads; a text without the hint carries no mark.

### MOTION-29: Position selectors stagger a panels children

- **Given** a panel whose styles stagger its children's entrance with Avalonia's position selectors (`StackPanel.cards > :is(Control):nth-child(2)` with a 100 ms delay, `:nth-child(3)` with 200 ms, `:nth-child(2n+1)` and `:nth-last-child(1)` for other looks)
- **When** the page is written
- **Then** each child gets the animation its position matches, with that delay, as Avalonia applies those styles, and a child no position style matches gets none.

*Precedent: CSS `:nth-child` staggering and Framer Motion's `staggerChildren`, here with the selectors Avalonia already has.*

### MOTION-30: Marquees move left by half their width without end

- **Given** a horizontal panel holding its items twice with `a:Web.Marquee="30"` (a band of logos)
- **When** the page is written
- **Then** its element moves left by half its width every 30 seconds, without end and evenly (`@keyframes` from `translateX(0)` to `translateX(-50%)`, `linear`, `infinite`), so the second copy takes the first's place seamlessly; it carries `data-aioros-marquee`, which pauses it while the pointer is over it, and it stands still for a visitor who prefers reduced motion.

*Precedent: the logo marquees of Vercel's and Linear's landing pages (a duplicated track translated by -50%).*

### MOTION-31: Spotlight cards carry their glow

- **Given** a card with `a:Web.Spotlight="#33FFFFFF"`
- **When** the page is written
- **Then** its element carries `data-aioros-spotlight` and its class `--aioros-spotlight:rgba(255,255,255,0.2)`, and the page's rules draw over it, while the pointer is over it, a glow of that color centred on `--x`, `--y` (`::after`, a `radial-gradient` fading to transparent, clipped to its corners, not taking the pointer); a card without the hint carries neither.

*Precedent: the pointer spotlights of Vercel's and Linear's cards.*

### MOTION-33: Parallax layers are marked with their factor

- **Given** a layer with `a:Web.Parallax="0.2"`
- **When** the page is written
- **Then** its element carries `data-aioros-parallax="0.2"`; a layer without the hint carries no mark.

*Precedent: the parallax layers of Apple's and Astro's landing pages.*

### MOTION-35: Size key frames are written in pixels

- **Given** a style animation whose key frames set `Width` and `Height` (a bar that grows, a line that types)
- **When** the page is written
- **Then** each key frame writes them in pixels (`height:16px`, `width:345px`), so the browser plays them.

### MOTION-38: Shadow, corner and spacing transitions become CSS transitions

- **Given** a control with a `BoxShadowsTransition` of `BoxShadow`, a `CornerRadiusTransition` of `CornerRadius` and `ThicknessTransition`s of `Padding`, `Margin` and `BorderThickness` (a card that lifts and rounds on hover)
- **When** the page is rendered
- **Then** its CSS `transition` lists `box-shadow`, `border-radius`, `padding`, `margin` and `border-width` with each duration, easing and delay, as MOTION-03 writes the others, and the values they move between are written in pixels (`box-shadow`, `border-radius`), which the browser interpolates.

### MOTION-39: Canvas shapes keep the motion their styles give them

- **Given** a `Canvas` holding an `Ellipse` at `Canvas.Left="-220"` and `Canvas.Top="-320"` whose class a style animates (`TranslateTransform.X` and `ScaleTransform.ScaleX` key frames on its `TransformGroup`, Motion Lab's background blobs), a stroked `Ellipse` with `RenderTransformOrigin="0%,0%"` whose style sets `RenderTransform="scale(2) rotate(30deg)"` and eases it, and a still `Ellipse`
- **When** the page is rendered
- **Then** each moving shape is placed by a `<g transform="translate(x y)">` around its element, which carries the class of its motion (the `@keyframes` animation, the transition) with its settled render transform as CSS `transform`, about its `RenderTransformOrigin` in its own pixels (`transform-box:view-box;transform-origin:0px 0px`), since a CSS animation of `transform` replaces an SVG `transform` attribute; the still shape keeps its `transform` attribute, and Chromium paints the eased ellipse at the pixels Avalonia draws it at.

### MOTION-40: A transform whose members are bound follows the model in the plan

*Precedent: a `Transform` is an `Animatable` that is no visual, so its transitions run on Avalonia's global clock from the first value its binding sets, and Avalonia's value store hides that binding under the transition's value while it runs (`ValueStore.GetExpression` returns the animation frame's entry); the desktop shows the bound value once it lands, so the web writes the landed value. A group's bound members stay with the engine (ENGINE-37).*

- **Given** a panel with no background whose `RotateTransform.Angle` is bound and eased by a `DoubleTransition` about the panel's center (Skies' sun arm), a box whose `TranslateTransform.Y` is bound and eased (Aurora's lyrics), a box whose `Rotate3DTransform.AngleY` is bound at a depth of 300 (Aurora's covers), a box whose `RotateTransform` about 10,10 has its angle bound, a box whose `ScaleTransform` has both scales bound, and a box whose `SkewTransform.AngleX` is bound
- **When** the page is compiled for one model and its plan renders models with other angles, offsets and scales
- **Then** the page is planned, its plan writes for every model what Avalonia's render writes, each element carrying the model's transform inline (`style="transform:rotate(30deg)"`, `translate(0px,10px)`, `perspective(300px) rotateZ(0deg) rotateY(30deg) rotateX(0deg)`, `translate(10px,10px) rotate(30deg) translate(-10px,-10px)` about the center, `scale(1.5,1.5)`, `matrix(1,0,0.577,1,0,0)`), and Chromium paints the second model's page at the pixels Avalonia draws it at: at most 3% of the sampled pixels differ.

### MOTION-41: Transitions on a transform's members are a transition of the element's transform

*Precedent: Avalonia runs a `DoubleTransition` listed in a transform's own `Transitions` on that member (`Animatable.OnPropertyChangedCore`), which moves the visual's render transform; CSS interpolates a `transform` whose function lists match function by function (CSS Transforms 1, interpolation of transforms), so a transition of the element's `transform` moves the same member the same way. CSS has one transition for the whole transform, so members eased differently take the longest of their transitions.*

- **Given** a box whose bound `RotateTransform.Angle` has a `DoubleTransition` of 0.8 s with `CubicEaseInOut`, a box with its own `DoubleTransition` of `Opacity` whose bound `TranslateTransform.Y` has one of 0.7 s, a box whose `TransformGroup` holds a `TranslateTransform` with transitions of `X` (0.3 s) and `Y` (0.5 s with a delay of 0.1 s), and a box whose transform has no transitions
- **When** the page is rendered
- **Then** the boxes are written `transition:transform 800ms cubic-bezier(.65,0,.35,1) 0ms`, `transition:opacity 200ms linear 0ms,transform 700ms linear 0ms` (Avalonia's transitions are linear unless eased), `transition:transform 500ms linear 100ms`, and the last has no `transition`.

### MOTION-42: Key frames between gradient brushes move each stop

*Precedent: Avalonia's `GradientBrushAnimator` interpolates two gradients of the same kind stop by stop, each stop's offset and color, the shorter list repeating its last stop (`InterpolateStops`); CSS does not interpolate gradient images, but it interpolates registered custom properties (`@property`, CSS Properties and Values API), so each stop's color and position is a registered `<color>` and `<percentage>` the gradient reads and the key frames move.*

- **Given** a text whose `Foreground` is a three-stop `LinearGradientBrush` and whose style animates `Foreground` through three key frames of the same stops rotated (Neon's headline), a box whose `Background` key frames move between a two-stop and a three-stop gradient, and a box shape whose `Fill` key frames are radial gradients
- **When** the page is rendered and laid out in Chromium, its animations paused a quarter of the way in
- **Then** each stop is registered once (`@property --g…c0{syntax:"<color>";inherits:false;initial-value:transparent}`), the element's gradient reads them (`linear-gradient(135deg,var(--g…c0) var(--g…p0),…)`) over the text's glyphs or the box, its rest values are the base brush's, each key frame sets them (`0%{--g…c0:#ff3dc8;--g…p0:0%;…}`), the shorter gradient repeating its last stop, and the browser's computed first stop of the text a quarter of the way in lies between the first two key frames' colors.

### MOTION-43: Dash offset key frames march the dashes

*Precedent: Avalonia's Skia renderer scales a shape's dashes and their offset by its stroke thickness (`DashStyle` drawn with `SKPathEffect.CreateDash`), as the shape's `stroke-dasharray` and `stroke-dashoffset` are already written; `stroke-dashoffset` is an animatable, inherited CSS property, so key frames on the shape's element reach its drawn path.*

- **Given** a `Path` with `StrokeDashArray="4,4"` and a stroke of 2 whose style animates `StrokeDashOffset` from 0 to -8 forever (Mission Control's planned trajectory), and a `Polyline` whose dash offset of 3 is still
- **When** the page is rendered and laid out in Chromium, its animation paused halfway
- **Then** the key frames are written in pixels (`0%{stroke-dashoffset:0px;}100%{stroke-dashoffset:-16px;}`), the animated path carries no `stroke-dashoffset` attribute of its own, the still one keeps `stroke-dashoffset="6"`, and the browser's computed offset of the animated path halfway is `-8px`.

### MOTION-44: Box shadow key frames are box-shadow key frames

*Precedent: Avalonia's `BoxShadowsAnimator` interpolates each shadow's offsets, blur, spread and color when both lists have as many shadows; CSS interpolates `box-shadow` lists of the same length and kind the same way (CSS Backgrounds 3, animation of `box-shadow`).*

- **Given** a border whose style animates `BoxShadow` from `0 0 4 0 #33FF4D6A` to `0 0 28 4 #CCFF4D6A`, alternating forever (Mission Control's alert pill)
- **When** the page is rendered and laid out in Chromium, its animation paused halfway
- **Then** the key frames are `0%{box-shadow:0px 0px 4px 0px rgba(255,77,106,0.2);}100%{box-shadow:0px 0px 28px 4px rgba(255,77,106,0.8);}`, and the browser's computed shadow halfway has a blur of 16px and a spread of 2px.

### MOTION-45: Effect key frames and transitions move the filter

*Precedent: Avalonia animates a blur's radius and a drop shadow's offsets, blur, color and opacity (`BlurEffectAnimator`, `DropShadowEffectAnimator`, `EffectTransition`), and switches at half way between effects of different kinds; CSS interpolates `filter` lists of the same functions and switches between different ones (Filter Effects 1, interpolation of filters), and a blur's sigma follows its radius in a straight line (MEDIA-43).*

- **Given** a box whose style animates its `Effect` from a `BlurEffect` of radius 0 to one of 20, and a box with an `EffectTransition` of 0.3 s whose drop shadow its pointer-over style changes
- **When** the page is rendered
- **Then** the key frames are `0%{filter:none;}100%{filter:blur(6.274px);}`, the box carries no static filter, and the second box's transition is `filter 300ms linear 0ms`, its pointer-over look the hovered shadow as a `drop-shadow()`.

## Button theme

### MOTION-05: Template part transitions become CSS transitions

- **Given** a `Button` whose control theme gives its content presenter transitions (a `BrushTransition` of `Background` over 150 ms with the spline easing `0.4,0,0.2,1`, a `BoxShadowsTransition` of `BoxShadow` over 200 ms after a 50 ms delay) and a `^:pointerover` style that changes the background
- **When** the page is rendered
- **Then** the `:hover` rule carries the pointed-at background, not the rest one, and the `<button>`'s CSS `transition` lists `background-color 150ms cubic-bezier(0.4,0,0.2,1) 0ms` and `box-shadow 200ms linear 50ms` with the button's own `transform` transition.

### MOTION-06: Named easings become CSS curves

- **Given** transitions with Avalonia's named easings
- **When** the page is rendered
- **Then** each is written as its CSS curve: the polynomial, sine, exponential, circular and back easings as their `cubic-bezier(…)` (`QuarticEaseOut` as `cubic-bezier(.25,1,.5,1)`, `BackEaseIn` as `cubic-bezier(.36,0,.66,-.56)`), and the elastic and bounce easings as a `linear(…)` function sampled from the easing itself, starting at `0` and ending at `1`.

## Overlay theme

### MOTION-08: A page is written as its transitions end

- **Given** a control with transitions of opacity and of its render transform whose values a command changed just before the page is written (a surface entering from a `starting` class at opacity 0 and scale .95), and a control whose theme runs an opacity animation from 0 (a notification card's entrance)
- **When** the page is written
- **Then** each is written at the value its transition or animation ends at (opacity 1, no transform), and the transitioned control's class has a `@starting-style` rule with the look it entered from (`opacity:0;transform:matrix(.95,0,0,.95,0,0)`), so the browser plays its entrance; a control without a running transition has none.

### MOTION-09: Overlays enter and leave as their theme transitions

- **Given** a `Flyout` whose presenter's theme gives its root border an opacity transition and an entrance from opacity 0 as Avalonia shows it
- **When** it is rendered
- **Then** the popover's look carries the transition with `display` and `overlay` as `allow-discrete` transitions of the same length, a `@starting-style` rule with opacity 0, and the same look while it is closed (`:not(:popover-open)`), so it fades in when it opens and out when it closes.

### MOTION-10: Entrances are written however the clock moves

- **Given** a page whose first control enters with a 1 ms opacity transition from 0 as it is shown, and whose next control moves the platform's animation clock ten seconds on while the page is realized (as real time moves it during a long page's realization)
- **When** the page is written
- **Then** the first control is written at rest with its entrance (`@starting-style` with opacity 0): the engine realizes and writes a page, and answers a post, on a still clock of its own, so an entrance started then (a page control's, a flyout's probed presenter's) is written however long the writing takes.

### MOTION-11: Entrances stand still for less motion

- **Given** a page control and a flyout's presenter that enter by their transitions (MOTION-08, MOTION-09)
- **When** the page is written
- **Then** each entrance's class also has, under `@media (prefers-reduced-motion:reduce)`, `transition:none!important`, so for a visitor who asks for less motion the control shows, and the popover opens and closes, at once and at rest, while their `@starting-style` and closed look stay for everyone else.

*Precedent: Tailwind's `motion-safe:` and `motion-reduce:` variants (tw-animate-css's `animate-in` under `motion-safe`), WCAG 2.3.3.*

### MOTION-12: Overlays scale from their themes origin

- **Given** a `Flyout` whose presenter's root border enters by its transitions from its top center (`RenderTransformOrigin="50%,0%"`, as a popover opening below its trigger scales from the trigger's side, Radix's `--radix-popover-content-transform-origin`)
- **When** it is rendered
- **Then** its entrance's class gives the popover `transform-origin:50% 0%`; a surface entering from its center writes no origin.

### MOTION-14: Menu bars and sub menus enter as their popups surfaces

- **Given** a menu bar whose items' template popups show their menus on a surface that enters by its transitions (opacity from 0 over 150 ms, its origin at its top start), a sub-menu's item having such a popup too
- **When** the page is written
- **Then** the bar's menu and the sub-menu each carry their surface's entrance (`@starting-style` with opacity 0, the same look while closed, `transform-origin:0% 0%`), as a menu flyout's presenter does (MOTION-09).

### MOTION-15: Overlays leave as their theme closes them

- **Given** a `Flyout` whose presenter's root enters from opacity 0 and 8 px up over 200 ms, and whose theme gives that root, while the presenter is `:closing`, opacity 0, 95% and transitions of 100 ms (tw-animate-css's `animate-out fade-out-0 zoom-out-95`, which leaves without the slide and may be shorter, as Radix's `data-state="closed"`)
- **When** it is rendered
- **Then** the popover's `@starting-style` keeps the entrance with its slide, and its look while closed is `opacity:0;transform:matrix(0.95,0,0,0.95,0,0)` with its own `transition` (opacity and transform over 100 ms, `display` and `overlay` 100 ms `allow-discrete`), so it leaves as its theme closes it; a theme with no `:closing` look leaves as it came (MOTION-09).

### MOTION-19: A tip enters and leaves as its theme moves it

- **Given** a button with a text tip whose `ToolTip` theme's template root enters from opacity 0 and 8 px up by transitions over 150 ms with `ease` from its bottom center (Aioros.Cosmo's tooltip: tw-animate-css's `fade-in-0 zoom-in-95 slide-in-from-bottom-2`), and which leaves at opacity 0 and 95% while the tip is `:closing` (`fade-out-0 zoom-out-95`)
- **When** the page is written
- **Then** the tip's bubble carries a class whose resting rule is the closing look with the root's transitions and its origin (`transform-origin:50% 100%`, `visibility` hidden after the exit), whose shown rule (`.tip:hover>`, `.tip:has(:focus-visible)>`) is the resting look with an animation from the entrance look (`@keyframes` from `opacity:0;transform:matrix(1,0,0,1,0,-8)`) over 150 ms with `ease` after the tip's delay, and which plays neither for a visitor who asks for less motion (`prefers-reduced-motion:reduce`) or after Escape (`data-off`); a tip whose theme moves nothing keeps Aioros's fade.

*Precedent: Radix Tooltip's `data-state` with tw-animate-css's `animate-in` and `animate-out`, CSS animations with a `backwards` fill over a delay.*

## Dialog post

### MOTION-13: A prompts mask fades in as its theme does

- **Given** a dialog whose mask fades in from opacity 0 over 150 ms as it is shown (Radix's overlay's `fade-in-0`)
- **When** a post opens it
- **Then** the prompt's mask (`pm`) carries the mask's `transition:opacity 150ms` and the mask's entrance class (`@starting-style` with opacity 0), so it fades in under the surface; a mask that does not enter has neither.

### MOTION-17: Notices rise and leave as their cards theme

- **Given** a toaster whose cards' root enters from opacity 0 and 8 px up by its transitions and, while the card is `:closing`, leaves at opacity 0 and 20 px down over 400 ms (sonner's rise and fall)
- **When** a post shows a toast
- **Then** the card's root carries its entrance (`@starting-style`), and its notice leaves after its expiration with the card's closing look as a 400 ms animation of its own (`opacity:0;transform:matrix(1,0,0,1,0,20)`) in place of the framework's 300 ms fade, at once for a visitor who asks for less motion; a card with no closing look keeps the framework's fade.

## Select theme

### MOTION-16: Customizable select lists enter and leave as the themes popup

- **Given** a `ComboBox` whose theme's popup border enters by its transitions (opacity from 0 and 4 px up over 150 ms) and leaves at opacity 0 while it is `:closing`
- **When** the page is written
- **Then** its customizable select's picker (`::picker(select)`) carries the transitions with `display` and `overlay` as `allow-discrete`, the closing look while closed, its resting look while the select is `:open`, the entrance as the open picker's `@starting-style`, and no transition for a visitor who asks for less motion, so the list enters and leaves as the theme's popup does.

## Modal

### MOTION-18: Marked dialogs enter and leave as their parts

- **Given** a library dialog opened in the browser (`a:Web.Modal`, OVERLAY-10) whose mask fades in over 150 ms and whose surface fades in over 200 ms, each leaving at opacity 0 while `:closing` (the surface over 100 ms, the mask over 150 ms)
- **When** the page is written
- **Then** in its closed `<dialog>` the mask and the surface carry their transitions and their entrances (`@starting-style` with opacity 0), each has its closing look and exit transition while the dialog is not `open` (`#dlg1:not([open]) .en…`), and the dialog keeps its `display` and top layer for the longest exit (`transition:display 150ms allow-discrete,overlay 150ms allow-discrete`), none of it for a visitor who asks for less motion, so it enters and leaves as Radix's dialog.

## Reveal script

### MOTION-23: Revealed elements play when they first scroll into view

- **Given** a page whose elements marked `data-aioros-reveal` animate (MOTION-01), one in the viewport and one below it
- **When** the page opens
- **Then** the one in view plays at once and the reveal module (loaded only by pages with the mark) holds the one below at its animation's start, paused with its first key frame showing (opacity 0); when it is scrolled into view it plays from its start, and scrolling away and back does not play it again (once, Framer Motion's `whileInView` with `once`), with no request; with no script the mark changes nothing and every animation plays as the page opens.

*Precedent: Framer Motion `whileInView` and `viewport.once`, AOS; CSS scroll-driven animations (`animation-timeline: view`) tie progress to the scroll and play backwards, so they were not used.*

### MOTION-24: Revealed elements stay revealed when the page is morphed

- **Given** an element revealed by the reveal module (MOTION-23) inside the page
- **When** the page is answered again and morphed in place (a post's answer, a live region the server pushes)
- **Then** it stays revealed: it keeps `data-aioros-revealed`, which the server's markup does not carry, and its animation is not paused or played again.

## Count script

### MOTION-28: Numbers count up in their own format when they come into view

- **Given** texts marked `data-aioros-count` holding numbers in their own formats (`85,620`, `10.2×`, `1.234,5 ms`), one in the viewport and one below it
- **When** the page opens
- **Then** the one in view counts from zero to its value over its duration, easing out, each step written in the text's own format (the same prefix and suffix, grouping and decimal separators, and number of decimals), ending on exactly its text; the one below shows zero in that format until it is scrolled into view, then counts the same way, once; a text with no number is left as it is, a text the page changes while it counts (a live update) keeps the page's text, and for a visitor who prefers reduced motion every text shows its value at once.

*Precedent: the counting figures of Vercel's and Stripe's landing pages (`react-countup`, Framer Motion's `animate` on a number).*

## Spotlight script

### MOTION-32: The glow follows the pointer

- **Given** a card marked `data-aioros-spotlight` in the browser
- **When** the pointer moves over it
- **Then** the framework's script sets `--x` and `--y` on it to the pointer's place inside it, in pixels, so its glow follows the pointer, with no request; the pointer over another element sets nothing.

## Parallax script

### MOTION-34: Layers shift against the scroll by their share

- **Given** an element marked `data-aioros-parallax="0.5"` inside a scrolled container
- **When** its container scrolls
- **Then** the framework's script shifts it with CSS `translate` (which leaves its own `transform` and animations alone) by half its distance from the viewport's middle, against the scroll: the element whose middle is 200 px below the viewport's is shifted 100 px up, and once scrolled to the middle it is not shifted; for a visitor who prefers reduced motion it is never shifted.

### MOTION-36: Each frame reads every layer before writing any

- **Given** three layers marked `data-aioros-parallax` in a scrolled container
- **When** the container scrolls
- **Then** each frame of the parallax reads every layer's position before it writes any layer's shift, without clearing a shift to measure under it, so a frame costs one layout however many layers move (the shifts stay those of MOTION-34), and the layers are promoted for compositing (`will-change: translate`).

*Precedent: the "read, then write" rule against layout thrashing (FastDOM, the browsers' own guidance).*

### MOTION-37: A view transition name is written only when it is a CSS name

- **Given** borders whose `a:Web.TransitionName` is bound to a model's text: `card-42`, and one holding a quote, `</style>` and markup
- **When** the page is rendered
- **Then** the first writes the class `vt-card-42` and its rule; the second writes neither, since a name that is not a CSS identifier names no transition, and nothing of it reaches the class attribute or the page's style sheet (finding M3 of the 2026-12-12 full security audit).

## Lab motion

### MOTION-46: Animations of a transform's members play together

*Precedent: Avalonia animates `TranslateTransform.X` and `TranslateTransform.Y` each on its own, so two style animations of different durations move one fish across and up and down at once; two CSS animations of `transform` replace each other, while registered custom properties (`@property`) animate on their own and a transform composed of them (`translate(calc(var(--x)*1px),…)`) follows both; found in the lab's Reef, whose fish only bobbed.*

- **Given** a panel whose style runs one animation of `TranslateTransform.X` over 22 s and one of `TranslateTransform.Y` over 3 s
- **When** it is rendered
- **Then** its element's transform reads one custom property per member (`--aioros-m3x`, `--aioros-m3y`), each registered with `@property` as a number with the member's value at rest, and each animation's key frames set only the members it moves.

### MOTION-47: A self-drawn control's animated number plays as frames

*Precedent: Avalonia renders a control again on each frame of a style animation of a property it draws with (`AffectsRender`); the browser cannot run the render, so the drawing is recorded at frames of the animation, eased as Avalonia's animator eases it, and shown one after another, as sprite sheets play a drawn motion; found in the lab's Vital, whose rings swept in on the desktop and stood still on the web.*

- **Given** a self-drawn bar whose style animates its `Level` from 0 to 1 over 0.5 s with `FillMode="Both"`, and a self-drawn control with a `DoubleTransition` of a number it draws with
- **When** they are rendered
- **Then** the bar is twelve frames from an empty bar to a full one, each shown for its twelfth of the animation and the last kept after it, over the drawing at rest; the second is drawn at its value and the plan warns that it `eases` the number `in its Render`, so a new value is drawn at once on the web.

### MOTION-48: A toggle's checked look of its content follows each toggle

*Precedent: Avalonia restyles a toggle's content when it is checked (`ToggleButton.step:checked Border.led`); a rule under the toggle's hidden check box (`:has(>input:checked)`) does the same in the browser, as the visitor checks it, before any post, so every toggle of a list is written the same at rest; found in the lab's Pulsar, whose step lights kept the page off the plan.*

- **Given** a list of toggles bound to steps that are on or off, each holding a border a style hides and shows while its toggle is checked
- **When** the page is compiled for one mix of steps and rendered for another
- **Then** the plan is reusable and writes what the engine writes; each border is written at rest (`opacity:0`) and its toggle's class holds the rule `:has(>input:checked) .d…{opacity:1!important}`.

### MOTION-49: An item's look by its place is learned for every place a step repeats

*Precedent: Avalonia matches `:nth-child(an+b)` by the item's place (`SelectorText.Position`), so `:nth-child(3n)` lights every third item of any length; the plan learns the first places one by one and repeats the last period of them, as CSS's `:nth-child` repeats; found in the lab's Reef, whose specks every third item twinkled on the desktop and the plan's self-check refused the page.*

- **Given** a list of seven items whose third, sixth (`:nth-child(3n)`) item a style animates
- **When** the page is compiled for a list of four items and rendered for seven
- **Then** the plan is reusable and writes what the engine writes: the animation on the third and the sixth item only.

### MOTION-50: An animation a page's code runs ends as it ends on the desktop

*Precedent: Avalonia completes `Animation.RunAsync` when the animation's last frame is applied, and the code awaiting it goes on (the lab's Catalog removes its flyer, then pops its basket's count); the engine's page clock stands still so entrances are written at their start, and a post's code ran on it, so the await never returned and the flyer stayed on the page. A post's code now runs on a clock of its own that jumps past every finite animation once the code returns, as headless test runners advance their fake clocks until no timer is left (Avalonia.Headless's `ForceRenderTimerTick`, Jest's `runAllTimers`); the motion itself is not played in the browser, which `AIOROS071` reports.*

- **Given** a shelf whose Add button's handler adds a box to a canvas, awaits an animation of it, removes it, writes `1` in the basket's count, awaits an animation of the count and writes `1 added`
- **When** the Add button is posted
- **Then** the answer holds no box, the count reads `1 added` and stands at its animation's end, not at its start.

## Lab renders, fourth batch

### MOTION-111: A key spline eases the segment it ends

*Precedent: Avalonia's `KeyFrame.KeySpline` eases the segment that ends at that key frame (`Animator<T>`, the spline of the next key frame applied to the progress between the two), Avalonia 12.2.1; CSS's `animation-timing-function` set in a keyframe block eases the segment that starts there (CSS Animations 1, 3.9). Found in the lab's Tidewater, whose rising cards moved linearly on the web.*

- **Given** a style animation of `Opacity` from 0 at `0%` to 1 at `100%` whose last key frame has `KeySpline="0.16,1,0.3,1"`
- **When** the page is rendered
- **Then** its keyframes are `0%{opacity:0;animation-timing-function:cubic-bezier(0.16,1,0.3,1);}100%{opacity:1;}`.

### MOTION-112: An expander's cross fade fades its content

*Precedent: Avalonia's `Expander.ContentTransition` runs its transition on the content as the expander opens and closes (`Expander.OnIsExpandedChanged`), and a `CrossFade` fades the content's opacity over its duration with its fade-in and fade-out easings, the content at its full size (`CrossFade.Start`); CSS's `::details-content` with an `opacity` transition and `content-visibility` allowed to change discretely does the same. Found in the lab's Hearth, whose expanders slid open where the desktop fades their content in.*

- **Given** an open `Expander` whose `ContentTransition` is a 0.3 s `CrossFade` and one with no transition
- **When** the page is rendered
- **Then** the first `<details>` has a class whose `::details-content` is at full block size with `opacity:0` and `transition:opacity 300ms linear,content-visibility 300ms allow-discrete`, and `opacity:1` while open; the second has no such class and keeps the default slide.

### MOTION-113: A scale to zero is written as the function a transition interpolates

*Precedent: Avalonia's `TransformOperationsTransition` interpolates transform operations function by function (`TransformOperations.Interpolate`), so `scaleX(1)` to `scaleX(0)` squashes the control smoothly; CSS interpolates transform functions the same way but changes a matrix that cannot be decomposed, a scale to zero, at once (CSS Transforms 2, 11 "Interpolation of Matrices"). Found in the lab's Lexicon, whose card flip swapped its faces in one frame.*

- **Given** a style that sets a border's `RenderTransform` to `scaleX(0)` with a 0.2 s `TransformOperationsTransition` delayed 0.2 s, and a border whose render transform is a `ScaleTransform` with `ScaleX="0"`
- **When** the page is rendered
- **Then** the first border's class is `transition:transform 200ms linear 200ms;` with `transform:scale(0,1);`, the function a transition interpolates, and the second keeps its matrix, `transform:matrix(0,0,0,1,0,0);`.

### MOTION-114: A transition of a size limit animates it with the border and padding it squeezes

*Precedent: Avalonia's `DoubleTransition` animates any double property, `MaxHeight` and `MaxWidth` included, and `Layoutable` clamps the whole box to the limit at every frame (Avalonia 12.2.1 `src/Avalonia.Base/Layout/Layoutable.cs:580-581`); CSS transitions `max-height` and `max-width` as lengths (CSS Transitions 1, §2; CSS Values 4, interpolation of lengths), but they never squeeze a border box below its border and padding (CSS Box Sizing 3, §4), so the padding and the border widths a state squeezes (LAYOUT-285) move with the same timing. Found in the lab's CpanelProof, whose leaving card collapsed at once on the web.*

- **Given** a border with a padding of `16,14`, a border of 1 and a `DoubleTransition` of `MaxHeight` lasting 0.34 s after 0.22 s with a `CubicEaseInOut` easing, which a style holds at a `MaxHeight` of 220 and another, through a class it also holds, at 0
- **When** the page is rendered
- **Then** its class has a transition of `max-height`, `padding` and `border-width`, each 340 ms with the same `cubic-bezier(...)` easing after 220 ms, its parentheses whole, and `max-height:0px;`, `border-width:0px 1px 0px 1px;` and `padding:0px 16px 0px 16px;`.

### MOTION-115: A key frame of a size limit is written as a length with the border and padding it squeezes

*Precedent: Avalonia's style animations animate `MaxHeight` like any double property (`Animation`, `KeyFrame`), the whole box clamped to it at every frame; a CSS keyframe of `max-height` needs a length, and squeezes the border and padding only if they are given in the same keyframe (LAYOUT-285). Found in the lab's CpanelProof, whose feed rows grow in from a `MaxHeight` of 0 on the desktop and appeared at once on the web.*

- **Given** a style animation of a border with a padding of 8 whose `MaxHeight` goes from 0 at `0%` to 400 at `100%`
- **When** the page is rendered
- **Then** its keyframes are `0%{max-height:0px;padding:0px 8px 0px 8px;}100%{max-height:400px;}`, the frame that fits leaving the padding to the border's own.

## Right-to-left motion

### MOTION-116: A canvas child's animated place moves on the mirrored side in a right-to-left canvas

*Precedent: Avalonia's style animations animate `Canvas.Left` like any double property, the canvas arranging the child at each frame's value (`Canvas.ArrangeChild`, Avalonia 12.2.1 `src/Avalonia.Controls/Canvas.cs:164-212`), and a `DoubleTransition` on `Canvas.Left` eases it, both in the canvas's space, which Avalonia mirrors in a right-to-left flow (`Visual.cs:840-861`). The web places a canvas child by the inset its side is written with (LAYOUT-296), so its key frames and its transition name that inset: a key frame that named `left` would move the physical left side a mirrored child is not placed by, and a key frame of `Canvas.Left` was not written at all.*

- **Given** a right-to-left canvas whose style animates a border's `Canvas.Left` from 20 to 300 over 126 seconds without end, and a right-to-left canvas whose border at `Canvas.Left="20"` eases it with a 300 ms `DoubleTransition`; and the same animation in a left-to-right canvas
- **When** the pages are rendered, and the first compared with Avalonia's render at the animation's start
- **Then** the animated border is at x 330 on both targets, its key frames are `0%{right:20px;}100%{right:300px;}`, the eased border's transition is `right 300ms`, and the left-to-right key frames are `0%{left:20px;}100%{left:300px;}`.

### MOTION-117: A stagger by place holds beside styles that count other lists' children

*Precedent: Avalonia matches a position selector against the element its step names (`SelectorText.Position`), so `ListBox.toggle-group > ListBoxItem:nth-last-child(1)` in Aioros.Cosmo's theme never reaches an `ItemsControl`'s containers; MOTION-49 learns a list's places one by one unless a style counts from the end, and it read every position selector in scope, so in an app with the Cosmo theme each list fell back to its first, middle, last and only bodies and a four-card stagger gave the third card the second's delay. Found in the lab's CpanelProof, whose chat strip lost `/`'s plan until every card shared one delay. The places are now read from the styles whose positional step matches the list's containers, as the browser's `:nth-child` applies only to the element it is written on.*

- **Given** a list of four keyed chats in a four-column uniform grid, whose containers four `ItemsControl.strip > ContentPresenter:nth-child(1)`..`(4)` styles fade and lift in after 360, 420, 480 and 540 ms, under a panel whose styles hold `ListBox.toggle-group > ListBoxItem:nth-last-child(1)` and `Expander:nth-last-child(1)`, as Cosmo's theme does
- **When** the page is compiled for four chats and rendered for four and for six
- **Then** the plan is reusable and writes what the engine writes: each of the first four cards is animated after its own delay, in order, and the fifth and sixth are not animated.
