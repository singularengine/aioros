# Controls: text

Text display and text entry (`src/Adapters/Aioros.Avalonia/Html/Families/TextFamily.cs`).

55 criteria. Each has an identifier and exactly one test.

## Text controls

### TEXT-01: Text blocks are text elements

- **Given** a `TextBlock`
- **When** it is rendered
- **Then** its text is written encoded in a `div`, or in an `h1` or `h2` when it has that class, with its font size, weight, wrapping, trimming and alignment as CSS; spaces and line breaks are kept as Avalonia keeps them (`white-space:pre` without wrapping, `pre-wrap` with it).

### TEXT-100: Text block backgrounds paint their box

- **Given** a `TextBlock` with `Background="Yellow"` and `Padding="8,4"` stretched in a 200 px column, one with a background bound to the model, and one without a background
- **When** the page is rendered for its model and for another, and Chromium paints it
- **Then** the first one's element has `background:#ffff00` and Chromium paints yellow over its whole arranged box, its padding and the column's width included, as Avalonia's `TextBlock.Render` fills its bounds; the bound one carries the model's color in its inline style, which the plan follows for the other model, and the one without a background has none.

### TEXT-02: Text boxes are inputs

- **Given** a `TextBox`
- **When** it is rendered
- **Then** it is an `<input>` named after its field id with its text as the value and its placeholder; with `AcceptsReturn` it is a `<textarea>`, and `a:Web.InputType` sets the input type.

### TEXT-03: Posted text reaches the model

- **Given** a posted value for a `TextBox`
- **When** the post is applied
- **Then** the bound property receives it; a field missing from the post leaves the text unchanged.

### TEXT-04: Inlines are written in order

- **Given** a `TextBlock` with inlines
- **When** it is rendered
- **Then** they are written in order inside it: a `Run` as its encoded text (a bound `Run` is a plan slot), `Bold` as `<b>`, `Italic` as `<i>`, `Underline` as `<u>`, a `Span` as a `<span>` whose locally set font size, weight, style, color and decorations are a CSS class, a `LineBreak` as `<br>`, and an `InlineUIContainer` as a `<span>` holding its child control.

### TEXT-05: Selectable text is selectable

- **Given** a `SelectableTextBlock`
- **When** it is rendered
- **Then** it is written like a `TextBlock` with `user-select:text`, a text cursor, and its `SelectionBrush` as the `::selection` background.

### TEXT-06: Access key markers are removed

- **Given** an `AccessText` whose text marks an access key with `_`
- **When** it is rendered
- **Then** the marker is removed (`_Save` reads `Save`) and a doubled `__` reads as one literal underscore.

### TEXT-07: Labels point at their target

- **Given** a `Label` whose content marks an access key and whose `Target` is a control with `a:Web.Id`
- **When** it is rendered
- **Then** it is a `<label data-aioros-for>` naming that id (TEXT-231) with the key as its `accesskey` and an id of its own, its content without the marker and its Fluent padding, and the target `TextBox` carries that `id` and names the label with `aria-labelledby`; a `Label` without a target names none.

### TEXT-08: Text box variants are input attributes

- **Given** `TextBox` variants
- **When** they are rendered
- **Then** a `PasswordChar` makes `type="password"`, `MaxLength` is `maxlength`, `IsReadOnly` is `readonly`, a disabled box is `disabled`, `PlaceholderText` (or the obsolete `Watermark`) is the `placeholder`, which is omitted when empty, and a multi-line box that does not wrap is `wrap="off"`.

### TEXT-09: Text boxes look like fluent

- **Given** a `TextBox` in the Fluent theme
- **When** it is rendered
- **Then** it carries the background, border, corner radius, padding and minimum height of its `PART_BorderElement`, `:hover` and `:focus` classes with Fluent's pointer-over and focused colors, the thicker focused border drawn as an inset shadow so the text does not move, and its placeholder color as a `::placeholder` rule.

### TEXT-10: Masked text boxes are pattern inputs

- **Given** a `MaskedTextBox`
- **When** it is rendered
- **Then** it is a text `<input>` whose `pattern` is the mask translated to a regular expression and whose `placeholder` is the mask with its prompt characters; its `value` is empty until a position is filled, then the formatted text.

### TEXT-11: Posted masked text goes through the mask

- **Given** a posted value for a `MaskedTextBox`
- **When** the post is applied
- **Then** the text goes through the mask and the bound property receives the formatted text; a field missing from the post leaves it unchanged.

### TEXT-60: The plan binds posted masked text as the engine does

- **Given** a `MaskedTextBox` bound two way, with a mask, a prompt character, `AsciiOnly`, `ResetOnSpace`, `ResetOnPrompt` or a `Culture` of its own, and one with a `PasswordChar`
- **When** a post carries a complete value, a partial one, one the mask refuses, an empty one, the formatted text, or leaves the field out
- **Then** the plan binds it without the engine, the bound property receiving what the engine's `MaskedTextProvider` makes of it from the text the box held, as Avalonia's `MaskedTextBox` coerces its text; the box with a `PasswordChar` stays undescribed, since its displayed text is not its value, and its posts go to the engine.

### TEXT-61: An input type is one the HTML specification defines

- **Given** text boxes whose `a:Web.InputType` is bound to a model's text: `email`, and one holding a quote and an attribute
- **When** the page is rendered
- **Then** the first is `type="email"`, and the second `type="text"`, the type an input of an unknown type falls back to in the browser (finding M3 of the 2026-12-12 full security audit).

### TEXT-104: An empty field the model holds no text for keeps its null

- **Given** a `TextBox` and an `AutoCompleteBox` bound to `string?` members holding `null`, and the same boxes bound to members holding `"Ada"`
- **When** a post carries an empty value for each, through the engine and through the plan
- **Then** the members holding `null` still hold `null`, as on the desktop, where a text box whose binding gave it `null` writes nothing back until the person types (so `[EmailAddress]` on an optional address left empty passes on both targets), and the members holding `"Ada"` hold `""`.

### TEXT-12: Numeric up downs are number inputs

- **Given** a `NumericUpDown`
- **When** it is rendered
- **Then**
  - It is an `<input type="number">` with `min` and `max` from `Minimum` and `Maximum` (omitted at the decimal limits) and `step="any"` for the default `Increment` of 1, because Avalonia accepts any value between the limits (another `Increment` is the input's `step`, TEXT-201) and its value in invariant culture, with the Fluent text box look
  - `IsReadOnly` is `readonly` and `ShowButtonSpinner="False"` hides the spin buttons.


### TEXT-201: A numeric up down steps by its increment

*Precedent: Avalonia's `NumericUpDown` spin buttons and arrow keys add or take its `Increment`; the browser's number input steps by its `step`. The page's form is `novalidate`, so a typed value off the step's grid still posts, as Avalonia accepts it; from such a value the browser steps onto the grid (7.25 by 0.5 goes to 7.5) where Avalonia adds the increment (7.75), the one difference left. Found in the lab's Kiln, whose peak temperature stepped by 1 on the web and by 5 on the desktop.*

- **Given** a `NumericUpDown` with `Minimum="900"`, `Maximum="1300"`, `Increment="5"` and `Value="1220"`, and one with the default `Increment`
- **When** they are rendered and, in Chromium, the first input is stepped up
- **Then** the first is written with `step="5"` and becomes 1225; the second keeps `step="any"`.
### TEXT-105: A numeric box shows its value in its format string

- **Given** `NumericUpDown`s bound to `68` with `FormatString="0.0"`, `"F2"`, `"N0"` and `"{0:N0} kg"` (Avalonia formats with `Value.ToString(FormatString, NumberFormat)`, or `string.Format` when the format holds `{0`)
- **When** the page is planned and rendered, and posts carry `68.5` for the first two, `1,234` and `70 kg` for the others and `much` for each
- **Then** a format whose text is an HTML number (`0.0`, `F2`) keeps the `<input type="number">` with `value="68.0"` and `value="68.00"`, the plan writes the same; a format whose text is not (`N0`, `{0:N0} kg`) is an `<input type="text" inputmode="decimal">` with Avalonia's text (`68`, `68 kg`), and its posted text is parsed as Avalonia parses typed text (its `ParsingNumberStyle` and `NumberFormat`, the format's own characters stripped), so the values become `68.5`, `1234` and `70`; a posted text Avalonia cannot parse leaves the value unchanged.

### TEXT-13: Posted numbers reach the value

- **Given** a posted value for a `NumericUpDown`
- **When** the post is applied
- **Then** an invariant number becomes the bound `Value`; a number outside `Minimum` and `Maximum` is clamped with `ClipValueToMinMax` and otherwise rejected as Avalonia does; an empty value clears it, and an unparseable or missing value leaves it unchanged.

### TEXT-14: Auto complete boxes are datalist inputs

- **Given** an `AutoCompleteBox`
- **When** it is rendered
- **Then** it is a text `<input>` with its text as the value, its placeholder and a `list` naming a `<datalist>` whose options are its items, written once per page for the same items; a bound `ItemsSource` is a plan slot that repeats the options.

### TEXT-15: Posted auto complete text reaches the model

- **Given** a posted value for an `AutoCompleteBox`
- **When** the post is applied
- **Then** the bound `Text` receives it; a field missing from the post leaves it unchanged.

### TEXT-16: Lines are as tall as Avalonia lays them out

- **Given** `TextBlock`s at 11, 14, 18, 20 and 28 px stacked in a `StackPanel`
- **When** the page is rendered
- **Then** its style sheet sets every element's `line-height` to Avalonia's line spacing for its default font (ascent plus descent plus line gap over the em, `TextLineImpl.CreateLineMetrics`) times the font size, rounded up to a whole pixel (`round(up,…em,1px)`) as Avalonia's layout rounding rounds a `TextBlock`'s size up, so each text is as tall in the browser as in Avalonia's layout (17, 22 and 34 px at 14, 18 and 28 px, where the browser's `line-height:normal` gives 17, 21 and 34) and the next text starts where it starts in Avalonia.

### TEXT-17: Text block padding insets the text

- **Given** a `TextBlock` with `Padding="10,4"` in a `Border` without a width
- **When** it is rendered
- **Then** the text element has `padding:4px 10px 4px 10px`, so its text starts where Avalonia lays it out (10 px right of the border and 4 px down) and the border is as wide as the text plus the padding.

### TEXT-18: Color pickers are color inputs

- **Given** a `ColorPicker` whose `Color` is bound two-way, and one bound one way
- **When** it is rendered
- **Then** it is an `<input type="color">` named after its field whose `value` is the color as `#rrggbb` (the browser's color input has no alpha), sized as Avalonia lays out the picker's button, carrying `data-change` so the framework's script posts a picked color as the desktop's binding follows it (the lab's Hearth, whose accent line waited for the next post), while the one-way picker carries none; the plan is reusable and writes another model's color
- **When** a post names `#rrggbb`
- **Then** the bound color takes those channels and keeps its alpha, and a posted value that is not a color leaves it unchanged.

### TEXT-28: Labels show their bound text

- **Given** a `Label` whose `Content` is bound to a text
- **When** the page is planned
- **Then** the plan is reusable and writes the model's text as Avalonia's label shows it, the access key marker taken out (`_Call` is `Call`, `__` is `_`) and nothing for a null text, byte for byte as Avalonia's render of each model; a bound `Label` with a `Target` is planned too: it points at its target (`for`) and writes no `accesskey`, which would follow the text (the desktop keeps the access key; Cosmo's need 23, 2026-10-16).

### TEXT-29: Color pickers post through the plan

- **Given** a `ColorPicker` whose `Color` is bound two-way
- **When** the page is planned
- **Then** its field is described to the plan (`color` and the bound path), and a post through the plan's fields (not the Avalonia engine) that names `#rrggbb` gives the bound color those channels with the alpha it had, while a value that is not a color leaves it unchanged, from the plan and from the plan read back from a plans file.

### TEXT-30: Font families and their resource faces are written

- **Given** a `StackPanel` with `TextElement.FontFamily="Courier New, Courier"` holding a `TextBlock` that inherits it and a `TextBlock` whose family comes from a folder of an assembly's Avalonia resources (`avares://Avalonia.Fonts.Inter/Assets#Inter`)
- **When** the page is rendered
- **Then** the panel's element has `font-family:"Courier New","Courier",Inter,system-ui,sans-serif` (Avalonia's default family as the fallback), the inheriting text has no `font-family` of its own, the other text has `font-family:"Inter",…`, and the style sheet declares an `@font-face` for each font file of that folder whose family is the one named, its `src` at `/_aioros/fonts/r/Avalonia.Fonts.Inter/Assets/Inter-Regular.ttf` (`truetype`) and its `font-weight` read from the file (250 for `Inter-Thin.ttf`, as its OS/2 table says, and 700 for `Inter-Bold.ttf`); a page that never changes the family writes no `font-family`.

### TEXT-31: Resource files are read without Avalonia

- **Given** an assembly with Avalonia resources (`Avalonia.Fonts.Inter`)
- **When** a resource file is read through `AvaloniaResourceFiles` (the web host's `/_aioros/fonts/r/{assembly}/{path}`)
- **Then** its bytes are the ones Avalonia's `AssetLoader` opens for its `avares://` URI, read without Avalonia; a path the assembly does not hold reads as nothing.

### TEXT-32: Auto complete boxes hide the browsers drop down indicator

- **Given** an `AutoCompleteBox`
- **When** it is rendered
- **Then** the page's style sheet hides the indicator Chromium draws in an `<input list>` on hover and focus (`input[list]::-webkit-calendar-picker-indicator{display:none!important}`), as Avalonia's `AutoCompleteBox` has no drop-down button; the suggestions still open as the user types.


### TEXT-202: An auto complete box inside a sized container keeps its suggestions

*Precedent: a container query traces its panel at another width first and drops that write (BrowserFlags), so a list written once per page has to be written by the box that keeps it, not by the first write that met it. Found in the lab's Shelf, whose search box, inside a page sized as a container, named a `<datalist>` the page never wrote, so it suggested nothing.*

- **Given** a `Border` with `Container.Sizing="Width"` and a `ContainerQuery` holding an `AutoCompleteBox` bound to the model's fruits, and a second box bound to the same items
- **When** the page is rendered
- **Then** the first box's `list` names a `<datalist>` written after it with the model's fruits as its options, and the second box names the same list without writing another.

### TEXT-203: An auto complete box's text posts as it is typed

*Precedent: Avalonia's `AutoCompleteBox` writes its `Text` to a two way binding as it is typed, which filters what the model shows from it; a text box bound two way posts after a typing pause (`data-delay`, LiveView's `phx-debounce`). Found in the lab's Shelf, whose catalogue never filtered as a title was typed.*

- **Given** an `AutoCompleteBox` whose `Text` is bound two way, and one with no binding on its text
- **When** they are rendered
- **Then** the first carries `data-change data-delay="300"` and the second neither.
### TEXT-33: Label line height of the template is written

- **Given** a `Label` whose template sets `TextBlock.LineHeight="14"` on its content presenter (Aioros.Cosmo's), and a Fluent `Label`
- **When** the page is rendered
- **Then** the themed `<label>` has `line-height:14px`, so its text sits on Avalonia's line, and the Fluent one keeps its font's line height.

### TEXT-39: Letter spacing and font style are written

- **Given** a `TextBlock` whose style sets `LetterSpacing="-0.9"`, a `TextBlock` whose style sets `FontStyle="Italic"`, a templated control's `ContentPresenter` part with `LetterSpacing="-0.45"` showing a string, a `TemplatedControl` with `LetterSpacing="1.2"` whose text inherits it, and a plain `TextBlock` (shadcn/ui's `tracking-tight` and the blockquote's italic in Aioros.Cosmo)
- **When** the page is rendered
- **Then** the texts' elements carry `letter-spacing:-0.9px`, `font-style:italic`, `letter-spacing:-0.45px` and `letter-spacing:1.2px`, as Avalonia adds the spacing after each character and draws the italic face, and the plain text carries neither.

### TEXT-40: Max lines clamp the text

- **Given** a wrapping `TextBlock` with `MaxLines="2"` and `TextTrimming="CharacterEllipsis"`, a wrapping one with `MaxLines="2"` and no trimming, and one with `MaxLines="2"` that does not wrap
- **When** the page is rendered
- **Then** the first is clamped to two lines with an ellipsis (`display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:2;overflow:hidden`, Tailwind's `line-clamp-2`), the second is cut after two lines without one (`max-height:2lh;overflow:hidden`), and the third gets neither.

### TEXT-41: A text box posts as it is typed after its web delay

- **Given** `TextBox`es bound two way to the model: one with `a:Web.Delay="250"` and no binding delay, one whose binding has `Delay=200` and no hint, one with both (`a:Web.Delay="400"` over `Delay=200`), one with `a:Web.Delay="0"` over `Delay=200`, and one with neither
- **When** the page is rendered
- **Then**
  - The first `<input>` carries `data-change data-delay="250"`, the second `data-delay="200"`, the third `data-delay="400"` (the hint, which speaks for the web, wins over the binding), the fourth neither attribute (a hint of 0 says the web does not post the text as it is typed), and the last `data-change data-delay="300"`: a text box bound two way posts its text once typing pauses for 300 ms, as Avalonia updates the source as the text changes (the lab's Catalog searched as the visitor typed on the desktop, and never on the web).
  - When a post binds a value into each, every model member holds it at once: the hint leaves Avalonia's binding alone, so the native targets update the model on every keystroke, and a binding's own `Delay` updates its source as the post binds it, since the post is sent once the visitor paused.

*Precedent: WPF's and Avalonia's `Binding.Delay`; LiveView's `phx-debounce`, set on the input for the browser alone; Uno's platform XAML namespaces and Aioros's own `a:Web.*` hints, which the native targets ignore.*

### TEXT-42: Linked inlines are links in their text

- **Given** a `TextBlock` whose inlines are a `Run`, a `Run` with `a:Web.Href="/signup"` and `TextDecorations="Underline"`, and a `Span` with `a:Web.Href="/terms"` holding a `Bold` (shadcn/ui's `Don't have an account? <a href="#" class="underline">Sign up</a>`)
- **When** the page is rendered
- **Then** each linked inline is an `<a href>` inside the text (marked current as any `a:Web.Href` link is), holding the inline as it is written without an address, its color and its underline taken from the text unless the inline sets its own (`:where(a.il){color:inherit;text-decoration:inherit}`), and the other runs stay plain text.

*Precedent: WinUI's and WPF's `Hyperlink` inline with its `NavigateUri`, .NET MAUI's `Span` with a tap gesture, Flutter's `TextSpan` with a recognizer.*

### TEXT-43: Composite font families declare their faces

- **Given** a `TextBlock` whose `FontFamily` lists two families of assemblies' Avalonia resources (`avares://Aioros.Avalonia.Tests/Assets/Fonts#Cosmo Symbols, avares://Avalonia.Fonts.Inter/Assets#Inter`, Avalonia's composite font, which takes a glyph the first family lacks from the next, as a library pairs its text font with a font of the symbols it lacks)
- **When** the page is rendered
- **Then** its `font-family` names both in order before Avalonia's default (`"Cosmo Symbols","Inter",Inter,system-ui,sans-serif`), and the style sheet declares an `@font-face` for the font files of each family, as it does for one (TEXT-30), so the browser falls back glyph by glyph as Avalonia does.

### TEXT-44: One line fields without a width size to their text

- **Given** a one-line `TextBox` without a width showing its placeholder `<M/d/yyyy>` (Avalonia sizes it to the text it shows, at least its `MinWidth`, as in Semi.Avalonia's date picker field) and one with `Width="200"`
- **When** the page is rendered
- **Then** the first `<input>` sizes to its value or placeholder (`field-sizing:content`) with its `min-width`, not to the browser's 20 characters, while a stretched field still fills its slot, and the second keeps its 200 px.

### TEXT-45: Color fonts name their technology

- **Given** a `TextBlock` whose `FontFamily` is a resource font of color bitmaps (`avares://Aioros.Avalonia.Tests/Assets/Fonts#Cosmo Emoji`, Noto Color Emoji's `CBDT` and `CBLC` tables, as Aioros.Cosmo pairs its emoji with its text font), and one in an outline font (Cosmo Symbols)
- **When** the page is rendered
- **Then**
  - The color font's `@font-face` source names its color technology (`format('truetype') tech(color-CBDT)`, and likewise `color-COLRv0`, `color-COLRv1`, `color-sbix` and `color-SVG` for those tables), so a browser that does not draw it, as Firefox does not draw `CBDT`, skips the source without loading it and falls back to the next family, rather than rejecting the file with a console error; the outline font's source names no technology.
  - CSS Fonts 4's `tech`.

### TEXT-52: Text wrap hints are written as CSS text wrap

- **Given** `TextBlock`s with `a:Web.TextWrap="balance"`, `a:Web.TextWrap="pretty"` and `a:Web.TextWrap="bogus"`
- **When** the page is rendered
- **Then** the first's class carries `text-wrap:balance`, the second's `text-wrap:pretty`, and the third carries no `text-wrap`, and a `ContentControl` with `balance` passes it down to the text it presents (the property is inherited, as CSS's `text-wrap` is), as CSS Text 4's `text-wrap` (shadcn/ui's `text-balance` on an empty state's and a horizontal field's description); the hint is ignored on the native targets, where a library balances the lines itself.

### TEXT-54: A shimmering text is written as shadcns shimmer

- **Given** a `TextBlock` and a `ContentControl` with `a:Web.Shimmer="True"` and a `TextBlock` without it
- **When** the page is rendered in the light theme and in the dark one
- **Then** the shimmering elements carry the `shm` class in the light theme (`shmd` in the dark) and the plain text neither; the style sheet holds once shadcn/ui's `shimmer` utility: a 110° gradient of `currentColor` to a highlight of the text's color at a fifth of its alpha in the light theme (lightness at least 0.8 and alpha plus 0.4 in the dark) and back, `calc(200% + 2 × (3ch + 40px))` wide, clipped to the text and moved from `100% 0` to `0 0` over 2 s, linear and endless, reversed in a right-to-left element, and no animation or gradient for a visitor who asks for less motion.

*Precedent: the shadcn package 4.21.5's `shimmer` utility (`dist/tailwind.css`), CSS Backgrounds 4's `background-clip: text`.*

### TEXT-239: A bound shimmer keeps the page's plan

- **Given** a `TextBlock` and a `ContentControl` whose `a:Web.Shimmer` is bound to the model's flag, and a `TextBlock` that never shimmers
- **When** the page is compiled for a model whose flag is on and rendered from its plan for that model and for one whose flag is off
- **Then** the page is reusable, the plan writes what the engine writes for each model, and the bound elements carry the `shm` class only while the flag is on, the plain text never, as a working session's line in the lab's Cpanel shimmers while its agent works and stops when it waits.

### TEXT-55: An underline moved by its stroke offset is written at the same distance

- **Given** 16 px inlines whose underlines are moved 3 px by their `StrokeOffset` in pixels, one 2 px thick and one 4 px thick, a 16 px `TextBlock` whose own 2 px underline is moved the same, a `TextBlock` struck through, an `Underline` inline left at the font's recommended place, and a `HyperlinkButton` styled with an underline of the font's thickness moved a quarter of its 16 px font by `StrokeOffset` in `FontRenderingEmSize`
- **When** the page is rendered
- **Then** each moved inline is written with `text-underline-offset` at the top of the line Avalonia draws: the font's underline position below the baseline plus 3 px less half the line's thickness (so the 4 px line stands 1 px above the 2 px one), the `TextBlock`'s at the 2 px inline's, and the struck text with `text-decoration:line-through`; the plain underline is written with none (the browser's `auto`, the font's own place); and the link's look with the font's underline position plus 4 px less half the font's underline thickness.

*Precedent: Avalonia 12.1's `TextDecoration.Draw` (a pen of the decoration's thickness centered at the baseline plus the face's `UnderlinePosition` plus the offset in its unit), CSS Text Decoration 4's `text-underline-offset` (a length placing the line's top edge from the alphabetic baseline).*

### TEXT-56: An embedded control stands as its baseline alignment says

- **Given** a `TextBlock` holding a run and three `InlineUIContainer`s, the first on the default `BaselineAlignment`, the second `Center` and the third `Top`
- **When** the page is rendered
- **Then** each container is an inline flex box aligned by `vertical-align` `baseline`, `middle` and `top`: the default one stands on the line's baseline, by its bottom as Avalonia's `EmbeddedControlRun` sets a control (by its text's baseline where it holds text, as CSS aligns an inline box).

*Precedent: Avalonia's `Inline.BaselineAlignment` (default `Baseline`) and `EmbeddedControlRun`, CSS 2.1's `vertical-align` and the baseline of an inline flex container (CSS Flexbox 1, 8.5).*

### TEXT-57: Font features are written

- **Given** a text with `FontFeatures` `+tnum`, one with `+tnum, -liga` and a plain text
- **When** the page is rendered
- **Then** the first carries `font-feature-settings:"tnum" 1`, the second `"tnum" 1,"liga" 0` and the plain text none, so its digits take the widths Avalonia gives them.

*Precedent: Avalonia's `TextElement.FontFeatures` (HarfBuzz's feature strings), CSS Fonts 4's `font-feature-settings`, Tailwind's `tabular-nums` on shadcn/ui's questionnaire progress.*

### TEXT-58: Fallbacks after the inherited family are written

- **Given** a `StackPanel` whose `TextElement.FontFamily` is Avalonia's composite font `avares://Aioros.Avalonia.Tests/Assets/Fonts#Cosmo Symbols, avares://Avalonia.Fonts.Inter/Assets#Inter`, holding a `TextBlock` that inherits it, a `TextBlock` that sets the same list again, and a `TextBlock` whose list starts with the same family and goes on with another (`…#Cosmo Symbols, avares://Aioros.Avalonia.Tests/Assets/Fonts#Cosmo Emoji`)
- **When** the page is rendered
- **Then** the third names its own list (`"Cosmo Symbols","Cosmo Emoji",Inter,system-ui,sans-serif`) and the style sheet declares Cosmo Emoji's face, while the first two write no `font-family`: a family is compared with the one it inherits by every family it lists, not by its first alone, so a fallback added after the inherited text font reaches the browser as Avalonia uses it (Aioros.Cosmo's `code-block-rtl`, whose Arabic font follows Geist).

### TEXT-59: Relative font sources are resolved against their file

- **Given** a compiled resource dictionary of the app's assembly holding a `FontFamily` with a relative source (`/Assets/Fonts#Cosmo Emoji`) and a composite font whose second family is relative (`avares://Avalonia.Fonts.Inter/Assets#Inter, /Assets/Fonts#Cosmo Emoji`), as Avalonia resolves them against the XAML file that names them, and a page parsed at run time whose `TextBlock` names a relative source with no file to resolve it against
- **When** the page is rendered
- **Then** the first two `TextBlock`s name their families (`"Cosmo Emoji",Inter,…` and `"Inter","Cosmo Emoji",Inter,…`) and the style sheet declares Cosmo Emoji's face from the app's assembly (`/_aioros/fonts/r/Aioros.Avalonia.Tests/Assets/Fonts/CosmoEmoji-Regular.ttf`), and the third names its family with no face instead of failing the page.

## Field theme

### TEXT-34: Field shadows are written at rest and in their states

- **Given** a `TextBox` whose control theme gives `PART_BorderElement` a `BoxShadow` at rest (`0 1 2 0 #0d000000`) and, under `:focus`, a border brush `#a1a1a1` and a 3 px ring shadow (shadcn/ui's `shadow-xs` and focus ring in Aioros.Cosmo)
- **When** the page is rendered
- **Then** the field's style carries the rest shadow and its `:focus` rule the focus border and ring, as Avalonia draws them, instead of the border color alone.

### TEXT-35: Transparent field backgrounds are written

- **Given** a `TextBox` and a disabled multi-line one whose theme's background is transparent
- **When** the page is rendered
- **Then** the `<input>` and the `<textarea>` have `background:transparent`, so the browser's own field background (white, or a gray when disabled) never shows.

### TEXT-36: Field states are read with their transitions held

- **Given** a `TextBox` whose theme gives `PART_BorderElement` transitions on its border brush and box shadow
- **When** the page is rendered
- **Then** its rest and `:focus` looks are read with the transitions held (the rest border `#e5e5e5`, the focus border `#a1a1a1`, not the rest border in both) and the transitions are written as the field's CSS `transition` (`border-color 150ms linear 0ms,box-shadow 150ms linear 0ms`).

### TEXT-37: Invalid fields are marked and described

- **Given** a `TextBox` bound to a member of an `INotifyDataErrorInfo` model, of a theme whose `:error` style sets the border `#e7000b` and whose `:error:focus` style a red ring
- **When** the page is planned and rendered for a valid and for an invalid model
- **Then** the plan is reusable and writes what Avalonia renders for both; while the model reports errors the field carries `aria-invalid="true"` and `aria-describedby` naming the element that holds its messages (`e{id}`, which wraps them with `display:contents`), and the field's `[aria-invalid="true"]` and `:focus[aria-invalid="true"]` rules carry the theme's error looks, instead of Fluent's error border forced over the theme's.

### TEXT-38: Validation messages take their themes look

- **Given** a `TextBox` whose `DataValidationErrors` theme places its messages 12 px below the field in a 14 px text on a 20 px line in `#e7000b` (Aioros.Cosmo's), and a Fluent `TextBox`
- **When** the page is rendered
- **Then** the message class carries that font, color, line height and `margin:12px 0px 0px 0px`, read from the error template Avalonia realizes for a message, and Fluent's carries its 14 px text and 4 px margin, instead of a fixed 12 px text with a 4 px margin; in a vertical stack with a 12 px spacing the margin is the same 12 px, since the message is written inside the field's item (TEXT-46), where the stack's spacing does not reach, as Avalonia lays it inside the field.

### TEXT-106: A drawn error template is written for each message

- **Given** a `TextBox` bound to a validated member, below a style whose `DataValidationErrors.ErrorTemplate` lists the errors in an `ItemsControl` whose item template is a horizontal `StackPanel` of a 12 px red `Path` (an alert circle) and the message's `TextBlock` (Intake's)
- **When** the page is planned and rendered for a valid and an invalid model, and the invalid one is laid out in a browser and on the desktop
- **Then** each message is written as the item Avalonia realizes for it, the icon's `<svg>` beside the message's text, inside the `role="alert"` element, instead of the message's text alone; the plan repeats that item over the member's errors and writes what the engine writes for both models; and the message's text stands where the desktop draws it.

### TEXT-46: Messages share their fields grid cell

- **Given** a `Grid` of `Auto`, 12 px, `Auto`, 12 px, `Auto` and `*` rows holding a label, a `TextBox` whose `DataValidationErrors` theme places its message 12 px below the field (an error set in XAML, and in a second page one its model reports through `INotifyDataErrorInfo`) and a text after it
- **When** the page is rendered
- **Then** the field and its messages are one item (as they are in every parent: a stack, a dock, a wrap panel) that takes the field's cell, alignment, margin and size, the field above its messages, so the message stands 12 px below the field and the cell's height includes it, and in Chromium every text (the label, the message, the text after) stands where Avalonia places it on the desktop instead of the message being placed by the browser in another row; the model's messages are planned inside the same item.

*Precedent: Avalonia's `DataValidationErrors`, a template around the field that docks its messages below it, so the messages are part of the control's box wherever it is placed.*

### TEXT-47: A fields margin and width hold its messages

- **Given** a vertical `StackPanel` with a 12 px spacing holding a label, a `TextBox` with an error whose `Margin` is `24,8,16,20`, `Width` 240 and `HorizontalAlignment` `Left`, and a text after it
- **When** the page is rendered
- **Then** the item that holds the field and its message carries the margin, the width and the alignment, and the field and its message only fill it, so in Chromium the message is indented with the field and as wide as it (240 px, where it wraps) and the text after stands 20 px below the message and the stack's spacing, every text where Avalonia places it on the desktop; the field itself carries no margin and no width.

*Precedent: Avalonia's `Layoutable`, whose margin, size and alignment apply to the control's whole box, its `DataValidationErrors` messages included.*

### TEXT-48: A fields height holds its messages

- **Given** a vertical `StackPanel` holding a `TextBox` with an error and a `MinHeight` of 120, one with a `Height` of 110, and a text after each
- **When** the page is rendered
- **Then** the item that holds each field and its message carries the minimum height or the height and the field grows to fill what its message leaves, as `DataValidationErrors` docks the messages at the bottom and fills the rest with the field, so in Chromium the messages and the texts after stand where Avalonia places them on the desktop; the field's own minimum height is the largest one of the shown parts its template draws the field with inside `DataValidationErrors` (Fluent's `PART_BorderElement`, Aioros.Cosmo's panel), not the control's.

*Precedent: Avalonia's `DockPanel` (`LastChildFill`) inside `DataValidationErrors`, and `Layoutable`'s `MinHeight` and `Height` on the whole control; CSS flexbox's `flex-grow` for the fill.*

### TEXT-49: A fields effects hold its messages

- **Given** a vertical `StackPanel` holding a `TextBox` with an error whose `Opacity` is 0.5, `RenderTransform` a translation of 10 px right and 20 px down and `ZIndex` 3, a text after it, and in a second page a `TextBox` validated through `INotifyDataErrorInfo` whose `Opacity` is bound to the model (0.5)
- **When** the page is rendered
- **Then** the item that holds each field and its message carries the opacity (bound ones in its inline style, followed by the plan), the transform and the z-index, and the field's own element carries none of them, so in Chromium the message is faded and moved with the field (its effective opacity 0.5, not 0.25) and every text stands where Avalonia places it on the desktop.

*Precedent: Avalonia's `Visual`, whose `Opacity`, `RenderTransform`, `ZIndex` and clip apply to the control's whole rendering, the `DataValidationErrors` messages of its template included.*

### TEXT-50: Other fields hold their messages

- **Given** a vertical `StackPanel` holding a `ComboBox` with an error and a `MinHeight` of 120, a `NumericUpDown` with an error and a `Height` of 110 and a `CalendarDatePicker` with an error, each followed by a text
- **When** the page is rendered
- **Then** each control's item carries its minimum height or height, its own element fills what the message leaves and takes as its own minimum height the largest one of the shown parts its template draws the field with inside `DataValidationErrors` (the `NumericUpDown`'s and the `CalendarDatePicker`'s inner `TextBox`; none for the `ComboBox`), never the control's 120 px, so in Chromium the messages and the texts after stand where Avalonia places them on the desktop.

*Precedent: Fluent's templates for these controls, read in `Avalonia.Themes.Fluent` 12.1.3, each a `DataValidationErrors` around the control's parts, where any part with a minimum height holds the field at least that tall (TEXT-48 for the `TextBox`).*

### TEXT-51: Messages show only where the template places them

- **Given** a vertical `StackPanel` holding a `Button` with an error (`DataValidationErrors.Error`) and a `Height` of 36, followed by a text, and in a second page a `TextBox` whose theme's template holds no `DataValidationErrors` (a border around its presenter), bound to an `INotifyDataErrorInfo` model reporting an error for it
- **When** the page is rendered
- **Then** neither control is wrapped and neither writes a message or an `aria-describedby`, since their templates (Fluent's and Aioros.Cosmo's button, the bare text box theme) hold no `DataValidationErrors` and Avalonia shows none: the button is 36 px tall in Chromium as on the desktop, the text after stands where Avalonia places it, and the text box, planned on the model, carries `aria-invalid="true"` while the model reports the error; a control whose template holds a `DataValidationErrors` shows its messages as before (TEXT-46).

*Precedent: Avalonia's `DataValidationErrors`, which shows a control's errors only where its template places one (Fluent's `TextBox`, `NumericUpDown`, `CalendarDatePicker`, `ComboBox`, `DatePicker`, `TimePicker` and `Slider`, read in `Avalonia.Themes.Fluent` 12.1.3.*

## Library list

### TEXT-53: Code slots are marked for the script with their active look

- **Given** a library's one-time-code control (Aioros.Cosmo's `c:InputOtp`) whose template's slot list carries `a:Web.Slots` naming its text box and whose slot box carries `a:Web.SlotActive="active"`, a style giving its `.otp-box.active` a `#a1a1a1` border and a 3 px ring
- **When** the page is rendered and planned for an empty code
- **Then** the list carries `data-aioros-slots`, the text box `data-aioros-slots-input`, each slot box `data-aioros-slot-box` and the class of a rule under `[data-aioros-active]` with the active look (the border color and the ring), each slot's bound character text `data-aioros-slot-text`, and the plan writes what Avalonia renders.

*Precedent: input-otp (shadcn/ui's), whose slots show the hidden input's characters and ring the caret's slot while it has the focus; WAI-ARIA's one input for the code.*

## Hints the model gives

### TEXT-101: A text box's placeholder the model gives follows it

*Precedent: found in Pulse, whose room page went to the engine for `TextBox PlaceholderText="{Binding …}"`; the HTML `placeholder` attribute shows the text Avalonia's `PART_Placeholder` shows while the box is empty.*

- **Given** a `TextBox` and a `NumericUpDown` whose `PlaceholderText` is bound to the model, and a `MaskedTextBox` whose placeholder is bound
- **When** the page is compiled for one model and rendered for another, also from the plans file
- **Then** the plan is reusable and writes the model's text in each field's `placeholder` as a slot ("Search regions"), the same HTML as a page compiled with that model, and the second model's page matches its desktop render within 3% of its pixels; the masked box, whose placeholder decides whether its mask shows, keeps failing the plan with `MaskedTextBox.PlaceholderText is bound`.

### TEXT-102: A text box's bound selection travels with a press

*Precedent: Avalonia's text box writes `SelectionStart`, `SelectionEnd` and `CaretIndex` back to the view model as the user selects, so a command acts on the selection; Blazor Server and Phoenix LiveView send no selection, which an app reads through a script; found in the lab's Folio, whose Bold wrapped nothing, and whose bound `CaretIndex` kept the page off the plan.*

- **Given** a text box whose `Text`, `SelectionStart` and `SelectionEnd` are bound two way to `hello world`, 0 and 0, and a button running a command that wraps the selection in `**`
- **When** the page is written, and a post presses the button with the text box's field and its selection field `!s` holding `6,11`
- **Then** the page keeps its plan, the text box is marked `data-aioros-selection`, the plan leaves that post to the engine, which binds the selection, and the answer writes `hello **world**`; a selection field that is not two offsets changes nothing.

### TEXT-103: A text box's line height is the field's

*Precedent: Avalonia's `TextBox.LineHeight` spaces the lines of its presenter; CSS `line-height` on a `textarea` does the same; found in the lab's Folio, whose editor's `LineHeight` was not written on the web.*

- **Given** a text box with `AcceptsReturn` and `LineHeight="28"`, and one without a line height
- **When** the page is written
- **Then** the first field's style holds `line-height:28px`, and the second's holds no line height.

## Lab texts

### TEXT-107: Fields without a width are as wide as their text

*Precedent: Avalonia measures a text box, a masked text box and a number box's text box by their text or their placeholder (`TextPresenter.MeasureOverride`); CSS's `field-sizing:content` sizes an input the same, where the browser gives one twenty characters; found in the lab's Intake, whose left-aligned form was 440 px on the desktop and 760 px on the web.*

- **Given** a `NumericUpDown` and a `MaskedTextBox` with no `Width`, and a `NumericUpDown` with `Width="120"`
- **When** they are rendered
- **Then** the first two inputs carry the `fs` class whose rule is `input.fs{field-sizing:content}`, and the third does not.

### TEXT-108: Justified and end-aligned texts are written

*Precedent: Avalonia's `TextAlignment.Justify` stretches the spaces of every line but the last, as CSS's `text-align:justify`, and `End` aligns to the end of the flow, as `text-align:end`; found in the lab's Folio Mag, whose article columns were ragged on the web.*

- **Given** a wrapped text with `TextAlignment="Justify"` and one with `TextAlignment="End"`
- **When** they are rendered
- **Then** they carry `text-align:justify` and `text-align:end`.

### TEXT-109: A raised or lowered run stands where Avalonia puts it

*Precedent: Avalonia's text line offsets a run by its `BaselineAlignment` (`TextLineImpl.GetBaselineOffset`, read in Avalonia 12.2.1): a superscript's box at the top of the line, a subscript's at its bottom; CSS's `vertical-align:top` and `bottom` place an inline box the same; found in the lab's Folio Mag, whose footnote marks sat on the line on the web.*

- **Given** a text holding a run with `BaselineAlignment="Superscript"` and `FontSize="11"`, and a run with `BaselineAlignment="Subscript"`
- **When** they are rendered
- **Then** the first run's span carries `vertical-align:top` and the second's `vertical-align:bottom`.

### TEXT-110: A font size and a line height a panel binds for its texts are followed

*Precedent: `TextElement.FontSize` and `TextBlock.LineHeight` are inherited, so the texts under a panel that binds them take the model's values; a CSS custom property set on the panel's element and read by the texts (`var()`) follows them the same, as the plan's slots follow a bound value; found in the lab's Folio Mag, whose reader text size kept the page off the plan, and whose bound font size the plan froze at the compiled model's.*

- **Given** a grid binding `TextElement.FontSize` and `TextBlock.LineHeight` to the model, holding texts that set neither
- **When** the page is compiled for a model of 15 and 24 and rendered for one of 20 and 32
- **Then** the plan is reusable, the grid's element sets `--aioros-font-size` and `--aioros-line-height` from the model, its texts read them (`font-size:var(--aioros-font-size)`), and the plan writes what the engine writes for the second model.

### TEXT-111: A generic font family is followed as Avalonia follows it

*Precedent: Avalonia looks up only a system family's first name (`FontManager.TryResolveGlyphTypeface` takes `FamilyNames.PrimaryFamilyName` for a family without a key and falls back to `DefaultFontFamily`, read in Avalonia 12.2.1), and Skia's font manager matches a generic name through fontconfig's aliases (`monospace` is the system's mono font); a browser takes a generic name anywhere in the list, even quoted; found in the lab's Ticker, whose `JetBrains Mono, Cascadia Mono, Consolas, monospace` figures, none installed, were in a mono font on the web and in the default sans on the desktop.*

- **Given** a text with `FontFamily="monospace"` and one with `FontFamily="Missing Mono, monospace"`
- **When** they are rendered
- **Then** the first's `font-family` starts with the unquoted generic `monospace`, and the second's is `"Missing Mono"` followed by the page's fallback, without the generic name.

### TEXT-112: A slanted run the app's font has no slanted face of its weight for is slanted from the upright face

*Precedent: Avalonia takes a slanted face only for an exact match of style, weight and stretch, and otherwise drops the style, takes the upright face of the nearest weight and slants it (`FontCollectionBase.TryGetNearestMatchCore` and its oblique simulation, read in Avalonia 12.2.1); a browser matches the style first and takes the italic face of another weight (CSS Fonts 4, §5.2), narrower, so the line breaks at another word; found in the lab's Folio Mag, whose 76 px headline "The last *keepers* of the light", in a Medium weight with an italic span and a font shipping Medium and Italic 400, wrapped "The last / keepers of / the light" on the desktop and "The last / keepers of the / light" on the web.*

- **Given** a text in an app's font of a Medium face and an Italic 400 face, at Medium weight, holding an italic span, and a text in the same font in Italic at weight 400
- **When** they are rendered
- **Then** the span's family is the font's upright faces alone (`"Noto Serif Display upright"`, declared with the Medium face and not the italic one), so the browser slants the Medium face as Avalonia does, and the text at weight 400 keeps the font's own family, its italic face matched.

### TEXT-113: Texts under a panel that sets another font take that font's lines

*Precedent: Avalonia gives a text line its font's ascent, descent and line gap (`TextLineImpl` from the shaped runs' font metrics), so the same text is taller in a font of taller metrics; the page's line rule (`*{line-height}`) is the root font's, which CSS does not inherit per element, while a custom property inherits; found in the lab's Babel, whose page in Arabic (Noto Sans Arabic) and Japanese (Noto Sans CJK JP) was laid out taller on the desktop than on the web.*

- **Given** a panel whose `TextElement.FontFamily` is an app's font with taller lines than the page's, holding a text and a text that sets the page's font again, and a text outside the panel
- **When** they are rendered
- **Then** the page's rule reads the line from `--aioros-line` with the page's font's ratio as its fallback, the panel sets `--aioros-line` to its font's ratio (`1.362` for Noto Serif Display), which its first text inherits, and the outside text sets nothing.

### TEXT-114: The runs of a text with a line height keep its lines

*Precedent: Avalonia lays every line of a text with a `LineHeight` at that height, whatever the runs on it (`TextLayout` with `LineHeight` set gives each `TextLine` that height); the page's rule gives every element, a run's `<span>` included, its font's line height, and in CSS an inline's own line height can make its line taller, so a run of a text with a line height inherits the text's (`line-height:inherit`); found in the lab's Folio Mag, whose headline of 86 px lines had its italic line 104 px high on the web.*

- **Given** a text 76 px high with a `LineHeight` of 86 holding an italic span and a bold run, and a text without a line height holding an italic span
- **When** they are rendered
- **Then** the span and the run of the first carry `line-height:inherit`, and the span of the second does not.

## Lab renders, fourth batch

### TEXT-175: A button's mnemonic is its access key

*Precedent: Avalonia's `ContentPresenter` with `RecognizesAccessKey` (Fluent's button template) shows a string content as an `AccessText`, which hides the first single `_` and registers the letter after it as the access key Alt presses (`AccessText`, `AccessKeyHandler`), and an `AccessText` inside a button gives the button its key; HTML's `accesskey` attribute is the browser's counterpart, run with Alt (HTML, 6.7.2). Found in the lab's Lexicon, whose `_Show answer`, `_Again` and `_Check` buttons showed the underscore and answered no key.*

- **Given** a button whose content is `_Show answer`, a button holding a panel with an `AccessText` of `_Again`, and a button whose content is `Plain_text`
- **When** the page is rendered
- **Then** the first is `accesskey="s"` and shows `Show answer`, the second is `accesskey="a"` and its access text shows `Again`, and the third is `accesskey="t"` and shows `Plaintext`, as Avalonia strips the marker.

### TEXT-176: A label names its target without an id of its own

*Precedent: Avalonia's `Label.Target` focuses its target when the label's access key is pressed or the label is clicked (`Label.LabelActivated`); HTML's `<label for>` names the element by its `id` and does the same (HTML, 4.10.4). Found in the lab's Lexicon, whose `_Your answer` label had no `for`, so neither Alt+Y nor a click on the label reached the answer box.*

- **Given** a `TextBox` named `Before` and after it a `Label` with `_Name` targeting it, and a `Label` with `_Your answer` targeting a `TextBox` named `Answer` after it, neither box having `a:Web.Id`
- **When** the page is rendered
- **Then** each box gets an id (`label-target-0`, `label-target-1`) and its label names it with `data-aioros-for` and carries its access key (`accesskey="n"`, `accesskey="y"`), wherever the box sits, and each box names its label (`aria-labelledby="label-of-0"`, `"label-of-1"`).

### TEXT-177: A color view is drawn and picks as Avalonia's does

*Precedent: Avalonia's `ColorView` shows the spectrum and components tabs only (`IsColorPaletteVisible="False"` hides the palette's `TabItem`) in its template's `UniformGrid` strip, its `ColorSpectrum` draws hue around a ring clockwise from its right (across a box from its left) and saturation from its centre (up a box) and picks the color under a press (`ColorSpectrum.UpdateColorFromPoint`), and its `ColorSlider` draws its component's gradient with its thumb where its `Track` puts the value; both draw from bitmaps their code builds on a background thread, which CSS gradients draw exactly (HSV is linear in sRGB between the six hues). The web's own picker would be `<input type="color">` (TEXT-18), which has no spectrum to draw inline. Found in the lab's Hearth, whose spectrum did nothing when clicked, whose third component slider and selection ring were missing or at the top-left corner, and whose strip showed the hidden palette tab.*

- **Given** a 300 px `ColorView` with `ColorSpectrumShape="Ring"`, the palette, alpha, model and accent parts hidden, its `Color` bound two way to the model's `#AA5500`
- **When** it is rendered and laid out in Chromium beside Avalonia's own layout of it
- **Then** its strip shows two tabs of equal width (the palette's written `hidden`), each tab's icon centred in it as Avalonia centres it in the header the tab stretches, the spectrum's selection ring stands where Avalonia's stands on the ring (within 1% of the ring's size), and the third component slider is a vertical gradient from black to the color's hue at full value filling the slider, its thumb where Avalonia's track puts it (within 2 px), under a transparent vertical range input
- **When** the visitor clicks the spectrum halfway between its centre and the bottom of the ring (`_evt` with the press `p`)
- **Then** the model's color is a quarter of the spectrum's hue range (`MaxHue` 359) at half saturation with the value it had, as Avalonia's spectrum picks there.

## Text selection

### TEXT-190: Plain text is not selectable, as on the desktop

*Precedent: Avalonia's `TextBlock` has no selection; only a `TextBox` and a `SelectableTextBlock` select text (`SelectableTextBlock.SelectAll`), as WPF's `TextBlock` and `TextBox`. CSS UI 4's `user-select:none` on the page keeps the browser from selecting text, and the used value on an editable element is `contain`, so fields keep their own selection. Found in the lab's Catalog, where Ctrl+A outside a field painted the whole page blue.*

- **Given** a page with a `TextBlock` "Plain words", a `SelectableTextBlock` "Copy me" and a `TextBox` holding "typed"
- **When** it is shown in Chromium, Ctrl+A is pressed on the page, the selectable text is dragged over, and Ctrl+A is pressed in the text box
- **Then** the page's selection holds no plain text, the drag selects "Copy me", and the text box selects "typed".

## Lab web limits

### TEXT-200: Inlines a converter builds follow the model

*Precedent: Avalonia's `TextBlock.Inlines` takes the `InlineCollection` a binding's converter returns and styles each inline by its classes as a logical child of the text; a plan learns per value what it cannot compute (LearnedNode), and React writes a list of elements a function returns from its props. Found in the lab's Docket, whose `SelectableTextBlock.Inlines` bound through a converter turning a diff into runs and `added`/`removed` spans sent its review page to the engine.*

- **Given** a `SelectableTextBlock` with the class `body` whose `Inlines` are bound to a list of pieces through a converter that builds a `Run` for an unchanged piece and a `Span` with the class of its change (`added`, `removed`, the removed one struck through) holding a `Run`, and styles `SelectableTextBlock.body Span.added` and `Span.removed` setting their backgrounds and color
- **When** the page is compiled for one diff and written from its plan for another
- **Then** the page keeps its plan and writes each piece as Avalonia renders it: an unchanged piece as its encoded text (`Rent &lt;due&gt; `), a changed one as a `span` with the class of its look (`>in advance</span>`); the same holds for the plan read back from a plans file
- **When** the plan is written for a diff holding a span of a kind the compiled page never showed (`moved`)
- **Then** the plan misses (`PlanMissException`), so the engine answers it.

## Lab layouts, control batch 1

### TEXT-204: An empty text keeps one line of height

*Precedent: Avalonia's `TextBlock.MeasureOverride` measures its text layout, whose one empty line keeps the font's line height, so an empty text is one line tall; an empty element is 0 px tall in CSS. Found in the lab's Shelf, whose empty notice made the desktop's toolbar 75 px tall and the web's 61 px.*

- **Given** a grid of two `Auto` rows, the first a text bound to an empty name, the second "after"
- **When** the page is written from its plan and laid out in Chromium
- **Then** both texts are 17 px tall, the empty one by its `min-height:1lh`.

### TEXT-205: A text box taller than its line places the text as its content alignment says

*Precedent: Fluent's `TextBox` template lays its `TextPresenter` inside the border with `VerticalAlignment="{TemplateBinding VerticalContentAlignment}"`, whose default, `Stretch`, draws the line at the top of a box given more height (`MinHeight`, `Height`) than the line needs, and `Bottom` at the bottom; Chromium always centres an `<input>`'s line in its box. The field is written as that template is: a box with the border, the padding and the height, holding the `<input>` placed at the top or the bottom; a box centred, or whose centred line is at most a pixel from Avalonia's (Fluent's own 32 px box is 2 px taller than its line, its padding and its border), stays a plain `<input>` (a bound size frames the box since TEXT-241, the height it is laid out at counts since TEXT-240, a bound content alignment is placed by its value since TEXT-244, and a box in a container query is framed in every state since TEXT-245). Found in the lab's Cellar, whose search box, 50 px tall in its row, showed its placeholder 9 px lower on the web than on the desktop.*

- **Given** three single-line text boxes 60 px tall reading "Hg", the first with the default content alignment, the second `Center`, the third `Bottom`
- **When** the page is written and laid out in Chromium, and rendered by Avalonia
- **Then** the first and third are an `<input>` inside a `<label>` box and the second a plain `<input>`, and each line's ink starts within 2 px of the row where Avalonia's starts.

## Lab layouts, control batch 2

### TEXT-230: An app's TextBlock style colours a control's text content over the foreground it inherits

*Precedent: Avalonia's content presenter shows a text content through a `TextBlock` (`FuncDataTemplate.Default`, an `AccessText` where it recognizes access keys), which the app's `TextBlock` styles reach; a style's value outranks the foreground the text block inherits from its button or from a `ListBoxItem:selected /template/ ContentPresenter` setter. The web wrote the text bare, so the inherited colour won. Found in the lab's Ferry (the selected day chip's text white instead of ink) and Birdsong (a "+" stepper's glyph).*

- **Given** a page whose styles give every `TextBlock` a `#333333` foreground, a repeat button with a white foreground and the text "+", a button with a white foreground and the text "x", a list box of the texts "Mon" and "Tue", "Tue" selected, whose selected item's presenter is given a white foreground, and a border with a white foreground holding a text block of its own
- **When** it is laid out in Chromium
- **Then** "+", "Mon" and "Tue" are drawn `rgb(51, 51, 51)`, and so is the text block in the border, as on the desktop; "x" stays white, since Fluent's button recognizes access keys and shows its text through an `AccessText`, which a `TextBlock` style does not select.

## Lab interactions, control batch 4

### TEXT-231: A label gives its target neither its hover nor its press

*Precedent: Avalonia's `Label` only focuses its `Target` when pressed with the left button or by its access key (Avalonia 12.2.1 `src/Avalonia.Controls/Label.cs:44-72`, `LabelActivated` calling `Target?.Focus()`); pointing at the label leaves the target's `:pointerover` alone, and pressing it presses nothing. HTML's `<label for>` makes its control match `:hover` and `:active` with the label (Selectors 4, 5.1; HTML, 4.10.4, "activation behavior") and clicks the control, which checks a check box. Found in the lab's Ladder, whose slider thumb took its hover shade while the pointer was over its `Label`.*

- **Given** a `Label` `_Volume` targeting a `Slider` and a `Label` `_Wrap` targeting a `CheckBox`
- **When** the page is written and shown in Chromium, the pointer is moved over `Volume` and `Wrap` is clicked
- **Then** the slider's `<input type="range">` does not match `:hover`, the check box stays unchecked, and the slider is named by `Volume` through `aria-labelledby`.


### TEXT-232: An auto complete box says when its suggestions show

*Precedent: Avalonia's `AutoCompleteBox` opens its drop-down once its text is `MinimumPrefixLength` long (none at `-1`) and its `FilterMode` keeps an item (Avalonia 12.2.1 `src/Avalonia.Controls/AutoCompleteBox/AutoCompleteBox.cs:1284`, then `PopulateDropDown` at `:1051`), and an Enter then closes it and is handled (`:739-744`); its `<input list>` carries both as `data-aioros-suggest`, which the page's script reads (SSR-973). Found in the lab's Catch.*

- **Given** three auto complete boxes: one with Avalonia's defaults, one with `MinimumPrefixLength="2"` and `FilterMode="Contains"`, one with `MinimumPrefixLength="0"` and `FilterMode="None"`
- **When** the page is rendered
- **Then** their inputs carry `data-aioros-suggest="1 s"`, `"2 c"` and `"0 n"`.

## Lab plans, control batch 7

### TEXT-233: A number box whose limits are bound is planned

*Precedent: Avalonia's `NumericUpDown` clamps its value to `Minimum` and `Maximum` whatever sets them, a binding included, and the web's `<input type="number">` takes them as its `min` and `max`. Found in the lab's Lock, whose boat page holds the crew to the boat's berths (`Maximum="{Binding Berths}"`) and was left to the engine ("not reusable: NumericUpDown.Maximum is bound").*

- **Given** a `NumericUpDown` with `Minimum="1"` and `Maximum="{Binding Berths}"`, for a boat of six berths and one of four
- **When** the page is planned and written for each boat
- **Then** the plan is reusable and writes what Avalonia writes, `min="1" max="6"` for the first boat and `max="4"` for the second.


## Lab layouts, control batch 8

### TEXT-234: A wrapping text's maximum height keeps the whole lines that fit

*Precedent: Avalonia measures a control within its limits (Avalonia 12.2.1 `src/Avalonia.Base/Layout/Layoutable.cs:562-578`, `MeasureCore` constrains the available size by `MaxHeight`), the text block lays its text out in that height (`src/Avalonia.Controls/TextBlock.cs:719-727`) and the layout stops before the first line that would pass it, keeping one at least (`src/Avalonia.Base/Media/TextFormatting/TextLayout.cs:624-635`), so the box is as tall as the lines kept and the next one is not drawn. Found in the lab's Fringe, whose 13 px notes with `MaxHeight="36"` were 32 px tall on the desktop, two lines, and 36 px on the web, with the top of a third line showing.*

- **Given** a 13 px `TextBlock` 200 px wide with `TextWrapping="Wrap"`, `MaxHeight="36"` and four lines of text, above another text
- **When** the page is written and laid out in Chromium beside Avalonia's render
- **Then** the text below starts where the desktop draws it, within 1 px, two whole lines below the first text's top, and the text block clips what is past them (`overflow:clip`).

## Lab interactions, control batch 9

### TEXT-235: A number box whose format the number input cannot show steps with its spinner

*Precedent: Avalonia's `NumericUpDown` steps through its template's `ButtonSpinner` (`PART_Spinner`): its increase and decrease `RepeatButton`s and its Up and Down keys raise `Spin` (Avalonia 12.2.1 `src/Avalonia.Controls/ButtonSpinner.cs:158-197`), which the box turns into its value plus or minus `Increment`, clamped to `Minimum` and `Maximum`, from `Minimum` or `Maximum` when it holds no value (`src/Avalonia.Controls/NumericUpDown/NumericUpDown.cs:1012-1025`, `:756-795`), and a direction past a limit, or any for a read-only box or a zero increment, is not valid (`SetValidSpinDirection`, `:797`). A format whose text is not an HTML number (`+0;-0;0`) keeps the box a text input (TEXT-105), which has no step, no limits and no spinner (HTML, the `input` element's `step` applies to number inputs only), so it is written as a spin button (WAI-ARIA `spinbutton`, `aria-valuenow`, `aria-valuemin`, `aria-valuemax`) beside the template's two spinner buttons, which post their press, as a pager's step buttons do (ITEMS-10). Found in the lab's Temper, whose cents box went from -18 to -16 on two presses of Up on the desktop and stayed at -18 on the web.*

- **Given** a `NumericUpDown` with `FormatString="+0;-0;0"`, `Minimum="-50"`, `Maximum="50"`, `Increment="1"` and its value bound to `-18`, the same box at `50`, the same box with `IsReadOnly="True"`, and the same box with `ShowButtonSpinner="False"`
- **When** each is written, and the first box's increase button is posted twice, its decrease button once, and the second box's increase button once, each post carrying the box's text as the page wrote it
- **Then**
  - The first box is `<input type="text" inputmode="decimal" role="spinbutton" aria-valuenow="-18" aria-valuemin="-50" aria-valuemax="50">` followed by an increase and a decrease `<button type="submit">` of its spinner, each posting its field with `tabindex="-1"`; the box at `50` writes its increase button `disabled`; the read-only box both; the box without a spinner writes them hidden.
  - The value is `-16` after the two increases and `-17` after the decrease, and the box shows `-16` then `-17`; the box at `50` stays at `50`, as Avalonia's spinner does not spin past its limit; a post of the read-only box's increase button leaves its value as it was.

### TEXT-236: The arrow keys step a formatted number box

*Precedent: a focused `NumericUpDown`'s Up and Down keys spin it as its spinner's buttons do (Avalonia 12.2.1 `src/Avalonia.Controls/ButtonSpinner.cs:166-185`), whether its spinner shows or not, and the key is handled; the WAI-ARIA spin button pattern gives Up Arrow and Down Arrow the same meaning. Found in the lab's Temper.*

- **Given** the planned page of TEXT-235's first box, laid out in Chromium with the framework's keyboard module
- **When** the visitor focuses the box and presses Up, Down and a letter
- **Then** Up clicks its increase button and Down its decrease button, each once, the keys' default prevented, the focus staying in the box; the letter clicks nothing.

### TEXT-237: A field with no width that is not stretched is as wide as its text

*Precedent: Avalonia measures a text box by its text (`src/Avalonia.Controls/Presenters/TextPresenter.cs:686`), up to the width its limits leave it, and arranges a control that is not stretched at the smaller of its slot and that width (`src/Avalonia.Base/Layout/Layoutable.cs:665-707`), so a multi-line box with `MaxWidth="520"` and `HorizontalAlignment="Left"` is as wide as its longest line and grows as one types; CSS's `field-sizing:content` sizes a field by its content only while its width is `auto` (CSS Basic User Interface 4, `field-sizing`), and the page's base style stretches every input and text area (`width:stretch`). Found in the lab's Cornet, whose notes box was 333 px on the desktop and 520 px on the web.*

- **Given** a column holding a left-aligned multi-line `TextBox` with `TextWrapping="Wrap"`, `MaxWidth="520"`, `Height="160"` and a short line of text, a left-aligned single-line `TextBox` with no width and a short text, and a stretched single-line `TextBox` with no width
- **When** the page is written and laid out in Chromium beside Avalonia's render at 900 px
- **Then** the two left-aligned boxes are as wide as the desktop draws them, within 4 px, under 520 px; the stretched box fills the column on both; and a text longer than 520 px makes the multi-line box 520 px wide on the web and wraps, where Avalonia, which measures the wrapped lines, makes it as wide as the widest of them, at most 8 px less (CSS sizes a wrapping box at the width it wraps at).

## Effective values

### TEXT-238: A multi-line text box scrolls its text inside its clip

*Precedent: a `TextBox` clips at its bounds, as every templated control does (LAYOUT-265), and scrolls its text inside that clip through its template's `ScrollViewer` (Fluent `TextBox.xaml`, `PART_ScrollViewer`). The browser's `<textarea>` does both as a scroll container (HTML, "the textarea element"); the shared clip's `overflow:clip` on it stopped it scrolling, so Folio's editor in the lab lost its scroll bar and the text below its edge.*

- **Given** an 80 px tall, 200 px wide text box that accepts returns, holding eight lines
- **When** the page is written and laid out in Chromium and its text area is scrolled down by 40 px
- **Then** the text area's `overflow-y` is `auto` and its `scrollTop` is above 0.


## Conformance, text inputs

### TEXT-240: A single-line field its parent stretches places its text as its content alignment says

*Precedent: Fluent's `TextBox` template places its `TextPresenter` inside the border with `VerticalAlignment="{TemplateBinding VerticalContentAlignment}"` (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/TextBox.xaml`), so the line is at the top of the height the box is laid out at, whether that height is its own or the row of a grid or the height of a horizontal stack that stretches it; TEXT-205 framed only a box whose own `Height` or `MinHeight` made it taller, and Chromium centres an `<input>`'s line in the rest. Found by the conformance matrix (`eng/conformance.sh --full`), whose stretched text boxes drew their text up to 45 px lower on the web.*

- **Given** two text boxes reading "Hg" with no height of their own and their theme's padding and border, one in a 120 px grid row and one in a 120 px tall horizontal stack
- **When** the page is written and laid out in Chromium, and rendered by Avalonia
- **Then** both are an `<input>` inside a `<label>` box, a default text box in a vertical stack stays a plain `<input>`, and each line's ink starts within 2 px of the row where Avalonia's starts.

### TEXT-241: A field whose size is bound places its text as its content alignment says

*Precedent: TEXT-205 left a box whose height, padding, border, font size or line height is bound a plain `<input>`, since another value could make it taller or not; the framed box places its line where Avalonia does for any height, the line at the top of a box no taller than it being where Chromium centres it, so a bound size frames the box whatever the compiled page's value. A bound `VerticalContentAlignment` is placed by the model's value since TEXT-244. Found by the conformance matrix, whose bound cases drew the text 6.5 px lower in Fluent's 32 px box with no padding.*

- **Given** a text box reading "Hg" whose `Padding` is bound to a model holding `0`, in a vertical stack, and one whose `Height` is bound to a model holding `60` with `VerticalContentAlignment="Bottom"`
- **When** the page is written and laid out in Chromium, and rendered by Avalonia
- **Then** both are an `<input>` inside a `<label>` box, the second with the class that places it at the bottom, and each line's ink starts within 2 px of the row where Avalonia's starts.

### TEXT-242: A masked box and an auto complete box taller than their line place the text as a text box does

*Precedent: `MaskedTextBox` is a `TextBox` drawn with the `TextBox` theme, and Fluent's `AutoCompleteBox` template holds a `TextBox` stretched to the box with the default content alignment (`src/Avalonia.Themes.Fluent/Controls/AutoCompleteBox.xaml`), so both draw their line at the top of a taller box; both were always written as a plain `<input>`, centred by Chromium. Found by the conformance matrix, whose masked and auto complete boxes drew their text up to 45 px lower on the web.*

- **Given** a masked text box with the mask `000` reading "123" and an auto complete box reading "Hg", each 60 px tall
- **When** the page is written and laid out in Chromium, and rendered by Avalonia
- **Then** both are an `<input>` inside a `<label>` box, the auto complete box's input keeping its `list` and its suggestions after the label, and each line's ink starts within 2 px of the row where Avalonia's starts.

### TEXT-243: A number box taller than its line places its number as its content alignment says

*Precedent: Fluent's `NumericUpDown` template holds a `TextBox` stretched inside its `ButtonSpinner`, its `VerticalContentAlignment` bound to the box's (`src/Avalonia.Themes.Fluent/Controls/NumericUpDown.xaml`), so the number sits at the top of a taller box, or at the bottom, while the spinner's buttons fill its height. Chromium centres a number input's text in its text field (`::-webkit-textfield-decoration-container`, the flex row that holds the text and the spin button); filled to the input's height and aligned at its start or end, it places the text there and keeps the native spinner the box's height, so the number box stays an `<input type="number">`. Found by the conformance matrix, whose number boxes drew their number up to 45 px lower on the web.*

- **Given** two number boxes holding 12, each 60 px tall, the second with `VerticalContentAlignment="Bottom"`, and a third in a 120 px grid row
- **When** the page is written and laid out in Chromium, and rendered by Avalonia
- **Then** each is an `<input type="number">`, the first and third with the class that aligns its text field at the start and the second at the end, and each number's ink starts within 2 px of the row where Avalonia's starts.

### TEXT-244: A field whose content alignment is bound places its text as the model's value says

*Precedent: the page engine writes a control whose bound enum only changes how Avalonia lays it out once per value, each as Avalonia renders it, and the plan picks the one of the model's value (`ValueVariants`, the way a bound alignment or grid cell is written); TEXT-205 left a box whose `VerticalContentAlignment` is bound a plain `<input>`, centred by Chromium whatever the value, where Fluent's `TextBox` and `NumericUpDown` templates place the line by it. Each value's write now places the line as that value says. Found by the conformance matrix, whose bound `Top` text box in a 120 px dock drew its text 44 px lower on the web. An `AutoCompleteBox` has no content alignment of its own: its template's text box keeps the default.*

- **Given** a text box reading "Hg", a masked box reading "123" and a number box holding 12, each 60 px tall, their `VerticalContentAlignment` bound to a model holding `Top`, `Center` or `Bottom`
- **When** the page is compiled for the first model and written for each, laid out in Chromium, and rendered by Avalonia
- **Then** the plan writes what a page compiled for each model writes, the model holding `Bottom` gives the text and masked boxes the class that places them at the bottom and the number box the class that aligns its text field at the end, and each line's ink starts within 2 px of the row where Avalonia's starts for every model.

### TEXT-245: A field a container query realigns places its text as each state says

*Precedent: CSS Containment Level 3 evaluates every container query against the container's current size, and the page engine writes a control once per state of the queries around it, varying by CSS only the rules whose classes differ, an element written in one state only being reported (`AIOROS108`) and kept as the compile width writes it (`QueryOutputs`, R3). A text box framed in one state and plain in another, or framed with a placing class in one state only, was such a difference, so the narrow state's placement was lost. A box inside a container query is framed in every state, its line placed by a class in each, centred where its content alignment is `Center`, as a frame no taller than its line places it where Chromium centres it (TEXT-241), and a number box always carries the class that aligns its text field. Found by the conformance matrix, whose query case at 390 px drew its bottom-aligned text 39 px higher on the web.*

- **Given** a container whose query under 600 px sets two 60 px text boxes from `Bottom` to `Top` and from `Center` to `Bottom`, and a 60 px number box from `Center` to `Bottom`
- **When** the page is written and laid out in Chromium at 500 px and at 900 px, and rendered by Avalonia at each width
- **Then** the page has no warning, and each line's ink starts within 2 px of the row where Avalonia's starts at both widths.

### TEXT-246: An auto complete box is as wide as its text, never narrower than its template's minimum

*Precedent: Fluent's `AutoCompleteBox` template holds a `TextBox` whose theme sets `MinWidth` to `TextControlThemeMinWidth`, 64 px (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/TextBox.xaml:106`, `AutoCompleteBox.xaml`), and a text box desires its text's width, so in a horizontal stack, a wrap, a canvas or an automatic column the box is its text's width or 64 px, and it stretches only in a stretching slot. The web's suggestion input took the base style's `width:stretch` (235 px in a 390 px stack, 1600 px on a canvas): it is now sized by its text (`field-sizing:content`, CSS Forms) as the text box is (TEXT-224), and its frame carries the template's minimum where the control has none of its own. Found by the conformance matrix, 22 of whose minimal auto complete cases drew a box of another width.*

- **Given** an auto complete box with a short text in a horizontal stack at 390 px bound to the model, on a canvas at 390 px from the theme, and a masked text box in a wrap at 390 px aligned left, each from the matrix's cases
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each box and its text are where the desktop draws them: as wide as the text with its padding, 64 px at least.

### TEXT-247: A number box keeps room for its two spin buttons beside its text

*Precedent: Fluent's `ButtonSpinner` lays its two `RepeatButton`s side by side in `PART_SpinnerPanel`, each with `MinWidth="34"` (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/ButtonSpinner.xaml:95-127`), and the number box's text box has a `MinWidth` of 0 inside it (`NumericUpDown.xaml:59`), so a number box sized by its content is its text, its padding and 68 px of buttons wide. Chromium draws a number input's spin button about 15 px wide, and `field-sizing:content` leaves an in-flow spin button out of the width it gives the field. The spin button is now placed over the field's right padding, which is the template's padding plus the measured width of the spinner panel (`spn` classes), so the field's own width holds it. Found by the conformance matrix, whose minimal number box cases drew a box 64 px wide where the desktop's is 101 px.*

- **Given** a number box in a horizontal stack at 1600 px from a style with no padding, on a canvas at 390 px from a style, in an automatic column at 1600 px under a container query that restyles its padding in its other state, and one with a `MaxWidth` of 90 and a padding of 14,6 in a grid cell at 390 px, each from the matrix's cases, and a number box with an even padding of 8 in a right-to-left horizontal stack, whose spin buttons Avalonia mirrors to its left
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each box and its text are where the desktop draws them, the box as wide as its text, its padding and both spin buttons, and never wider than its own maximum, into which Avalonia squeezes its text.

### TEXT-248: A text aligned left stays at its left in a right-to-left flow

*Precedent: Avalonia's `TextAlignment` has physical values, `Left` and `Right`, and values that follow the paragraph's flow, `Start` (the default) and `End`, resolved in `TextLineImpl.GetParagraphOffsetX` (Avalonia 12.2.1 `src/Avalonia.Base/Media/TextFormatting/TextLineImpl.cs:1583-1611`); a `TextBlock` and a `TextPresenter` bypass the mirror of a right-to-left flow (`TextBlock.cs:394`, `Presenters/TextPresenter.cs:369`). So a left-aligned text in an Arabic page is drawn at its box's left. CSS's `text-align:left` is physical too, and `start`, which the web inherited for `Left`, follows `dir`. Found while checking LAYOUT-295.*

- **Given** a right-to-left vertical stack holding a 200 px wide text aligned left, a 200 px wide text box aligned left, and a 200 px wide text with the default alignment
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each text is where the desktop draws it: the left-aligned ones at their box's left, the default one at its right.


### TEXT-249: A field drawn under a scale places its text as Avalonia does

*Precedent: Fluent's `TextBox` template places its `TextPresenter` at the top of its content (its `VerticalContentAlignment` is `Top` unless set, Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/TextBox.xaml:125-181`), where Chromium centers an `<input>`'s line; TEXT-240 keeps a plain input where the two are at most a pixel apart (`FieldPlacements.MostOff`). Under a viewbox Avalonia lays the field out at its own size and draws it scaled (`src/Avalonia.Controls/Viewbox.cs:142-153`), so that pixel is drawn as many pixels as the scale: 3.75 px for a 32 px field in a 120 px row. The comparison also measured a field's text at its own size in a scaled field (the canvas measures the value unscaled), which showed a 120 px line 32 px wide.*

- **Given** a text box, a masked text box and a number box in a viewbox at 390 px, from the matrix's local and theme cases
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each field's text is where the desktop draws it, within 2 px, at the field's scale.

## Plan coverage, typed numbers

### TEXT-250: The plan binds a number box's typed text as Avalonia parses it

*Precedent: Avalonia's `NumericUpDown` turns typed text into its value in `ConvertTextToValue` (Avalonia 12.2.1 `src/Avalonia.Controls/NumericUpDown/NumericUpDown.cs:705-731`, `:1154-1207`): a text equal to the one it shows for its value keeps the value; otherwise `decimal.TryParse` with its `ParsingNumberStyle` and `NumberFormat`, a percent format's sign stripped and the number read as hundredths, or, when the text shown for the value does not parse either, the text's characters other than digits stripped when the shown text holds no other; then `ClipValueToMinMax` clamps and a value past the limits is refused. TEXT-105 wrote such a box as a text input that posts the text, but described no field for it, so since #280 every post of a page holding one went to the engine: Showcase's `/crm/{id}`, whose `FormatString="N0"` revenue box sent 368 of its 403 crawled posts to the engine (the 0.1.0-preview.19 release's off-plan crawl). As a masked box's text is bound by the plan with the mask's own provider (TEXT-60), the typed text is parsed with the framework's copy of Avalonia's steps, off Avalonia's thread.*

- **Given** a `NumericUpDown` with `FormatString="N0"`, `Minimum="0"` and `Maximum="10000"` bound two way to `68`, the same box with `ClipValueToMinMax="True"`, and one with `FormatString="{}{0:N0} kg"`, each compiled into a plan
- **When** the plan and the engine each bind a post carrying `1,234`, `68` (the text the box shows), `much`, an empty text, `20,000`, and `70 kg` for the last box
- **Then** the plan answers every post (no refusal) and leaves the value as the engine does: `1234`, `68`, `68` (unchanged), none, `68` (past the maximum, refused) or `10000` when the box clips, and `70`.

### TEXT-251: The plan spins a typed number box's spinner as Avalonia does

*Precedent: Avalonia's `NumericUpDown.OnIncrement` and `OnDecrement` (Avalonia 12.2.1 `src/Avalonia.Controls/NumericUpDown/NumericUpDown.cs:756-795`) add or take the `Increment`, start from `Minimum` (increase) or `Maximum` (decrease) when the box holds no value and those limits are set, clamp to the limits, and `SetValidSpinDirection` (`:797-823`) allows no direction past a limit the value reached, nor any for a read-only box or a zero increment. TEXT-235 writes the spinner of a box whose format the number input cannot show as two submit buttons posting the spinner's field, which the plan held no description of, where the number input's own arrows of 0.1.0-preview.18 changed a text the plan bound.*

- **Given** TEXT-235's box (`FormatString="+0;-0;0"`, `Minimum="-50"`, `Maximum="50"`, `Increment="1"`) bound to `-18`, the same box at `50` and with no value, and the same box with `IsReadOnly="True"`, each compiled into a plan
- **When** the plan and the engine each bind a post carrying the box's text as the page wrote it and the spinner's `increase`, then one carrying `decrease`
- **Then** the plan answers every post and leaves the value as the engine does: `-17` and `-19` from `-18`, `50` and `49` from `50`, `-50` (the minimum) and `50` (the maximum) from no value, and `-18` for the read-only box, whatever its spinner posts.

## Conformance, texts and fields

### TEXT-252: Inside a box that holds its height, only an empty text keeps the height of a line

*Precedent: `TextBlock.MeasureOverride` measures an empty text's layout one line tall (Avalonia 12.2.1 `src/Avalonia.Controls/TextBlock.cs:844-882`), which TEXT-204 keeps with a least height of one line; a text with something to show is measured within the room its parent gives and clipped there (`Layoutable.MeasureCore`). The least height applied to every text, so a headered content control held to 24 px, whose header takes the room, drew its content's text a line below where the desktop clips it to nothing, and a border's or a group box's text grew its box past its limit. Inside an ancestor that holds its height, it now holds the empty text alone (`:empty`); elsewhere a text with something to show is at least a line tall anyway.*

- **Given** the matrix's headered content control and group box held to 24 px, 150 px wide in an automatic column at 390 px, the headered content control 40 px high in a vertical stack and the group box in a grid at 1600 px
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each text is shown only where the desktop shows it, within 2 px.

### TEXT-253: A text's bound padding is its box's padding

*Precedent: a text block's `Padding` is the decorator's property (Avalonia 12.2.1 `src/Avalonia.Controls/TextBlock.cs:30-31`, `Decorator.PaddingProperty.AddOwner`), the same object, so a binding on it is found as `Decorator.PaddingProperty`. The web read a bound padding on a border or decorator only, so a text's bound padding was not written and its glyphs sat at its box's edge.*

- **Given** the matrix's text block with a bound `Padding` of `14,6` in a wrap panel and a canvas at 1600 px and in a grid at 390 px, and a selectable text block in a left-aligned stack
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each text is where the desktop draws it, within 2 px.

### TEXT-254: A wrapping text shows the whole lines of the height it is measured in

*Precedent: `Layoutable.MeasureCore` measures a control in its `Height` or `MaxHeight` held to its `MinHeight` (Avalonia 12.2.1 `src/Avalonia.Base/Layout/Layoutable.cs:562-581`, `MinMax`), and the text layout stops before the first line that would pass that height (`src/Avalonia.Base/Media/TextFormatting/TextLayout.cs:620-635`), so a text 40 px high held to 70 px by its minimum shows two 24 px lines in a 70 px box, the third not drawn. TEXT-234 rounded a `MaxHeight` alone down to whole lines; a box its height or its minimum keeps taller now draws no more lines either: its bottom padding is a transparent border down to its height, which its clip leaves out.*

- **Given** the matrix's wrapping text blocks 40 px high with a 70 px minimum and a 24 px maximum at 20 px, in a horizontal stack and a canvas, and a selectable text block 40 px high held to 70 px in an automatic column
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each text shows the desktop's number of lines, and its box and its drawn lines' box are the desktop's within 2 px.

### TEXT-255: An auto complete box held off its text box's size draws its field centered in its box

*Precedent: Fluent's `AutoCompleteBox` template holds its `PART_TextBox` at the box's `Width` (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/AutoCompleteBox.xaml:36-42`, a template binding the box's limits do not reach) in a grid, and the text box keeps its own `MinHeight` of 32 px (`src/Avalonia.Themes.Fluent/Controls/TextBox.xaml:105`); a box held to 24 px, or to a width its limits change, is a transparent box with the 32 px field centered in it and running past its edges. The web drew the field at the box's size. A box held so is now a transparent element carrying the box, the framed field inside at the text box's size.*

- **Given** the matrix's auto complete box held to 24 px high in a grid, an automatic column (local and theme) and a 150 px box with a 260 px minimum width in a grid (bound)
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** the box and its text are where the desktop draws them, within 2 px.

### TEXT-256: A text box's and a number box's text is placed by its content alignment

*Precedent: Fluent's `TextBox` template aligns its `TextPresenter` by the box's `HorizontalContentAlignment` (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/TextBox.xaml:180`), and a number box passes its own to its inner text box (`src/Avalonia.Themes.Fluent/Controls/NumericUpDown.xaml:89`); the scroll viewer arranges the presenter no narrower than its viewport, so a centered or right-aligned text is drawn there whatever its `TextAlignment`. The web's `<input>` kept its text at its start. A one-line field now centers or ends its text by its content alignment; a number box as wide as its text and its spinner has no room to place it in and is left as it is.*

- **Given** the matrix's text box with its content aligned right in an automatic column and a border and centered in a wrap panel (bound), and the number box centered in a grid and aligned right at 150 px in an automatic column
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each text is where the desktop draws it, within 2 px.

### TEXT-257: A one-line text box that wraps its text is a text area on one line

*Precedent: Fluent's `TextPresenter` wraps the text by the box's `TextWrapping` whatever its `AcceptsReturn` (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/TextBox.xaml:165-181`), so a box that does not accept returns and wraps grows a line at a time, as a multi-line box does; an `<input>` holds one line. Such a box is written as a `<textarea>` marked as one line (`data-aioros-line`), sized by its content and placed by its vertical content alignment as a one-line field is; a container query that makes it wrap in one state writes it as a text area in every state, on one line where it does not wrap. A password or a typed input keeps its `<input>`.*

- **Given** the matrix's wrapping text box in a grid at 390 px, in a grid and an automatic column inside a container query, and 150 px wide in a viewbox inside a container query
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** the box and its wrapped text are where the desktop draws them, within 2 px.

### TEXT-258: A one-line text area takes no line break and submits on Enter

*Precedent: a `TextBox` that does not accept returns cuts a typed or pasted text at its first line break (Avalonia 12.2.1 `src/Avalonia.Controls/TextBox.cs:1268-1290`, `SanitizeInputText`) and leaves Enter unhandled (`:1696-1707`), so the window's default button takes it, as an `<input>`'s Enter submits its form by its default button (FOCUS-21). A `<textarea>` inserts a line break on Enter and on paste; the page's script prevents the break, cuts a pasted or dropped text at its first break and submits the form as an input's Enter does.*

- **Given** a page with a wrapping one-line text box bound to a message and a default button whose command sends it
- **When** the visitor types `uno` and presses Enter, types `dos`, pastes `tres` and `cuatro` on two lines and presses Shift+Enter
- **Then** the model sends `uno`, then `dostres`, and the text area never holds a line break.
