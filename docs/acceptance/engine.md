# Page engine

The Avalonia page engine (`src/Adapters/Aioros.Avalonia/Hosting`): it builds a page with Avalonia headless, renders it once, and compiles it into a render plan that later requests fill without Avalonia. Its tests use real XAML pages.

340 criteria. Each has an identifier and exactly one test.

## Avalonia page engine

### ENGINE-01: Simple bindings compile to reusable plans

- **Given** a page whose bindings are simple property paths
- **When** it is rendered
- **Then** the result is reusable and its plan, rendered with another model, writes that model's values.

### ENGINE-02: Unplannable bindings fall back to the literal render

- **Given** a page with a binding the plan cannot model (a bound rotation center inside a `TransformGroup`)
- **When** it is rendered
- **Then** the result is not reusable, the failure names the property, and the literal render still shows the model's values.

### ENGINE-03: Bound visibility becomes a condition

- **Given** an element whose `IsVisible` is bound
- **When** the plan is rendered with the flag off
- **Then** the element is not written, and with the flag on it is; bound to the negated flag (`!Flag`), the element is written exactly when the flag is off.

### ENGINE-04: Bound items become a repeat

- **Given** an `ItemsControl` bound to a list
- **When** the plan is rendered with a model holding three items
- **Then** the item template is written three times with each item's values.

### ENGINE-05: Dark theme colors come from Avalonia

- **Given** the dark theme
- **When** a page is rendered
- **Then** the document colors come from Avalonia's dark theme and the style sheet declares `color-scheme:dark`.

### ENGINE-06: Pages render inside their layout

- **Given** a layout with an `Outlet` and a page
- **When** they are rendered
- **Then** the page is written inside the layout, and the layout's and the page's bindings each read their own model, also through the plan.

### ENGINE-551: A page behind a layout with no model plans as it does alone

- **Given** a page (`Pages/Unshelled`) showing its model through bound text, string formats and runs, content controls with a content template, typed data templates, an app's template selector and a `bool`, buttons, labels, a headered content, a hyperlink, transitioning contents (one in an item template), items controls, list boxes with a bound selection, combo boxes, a tab control, a carousel, a tree view, a text box, a check box, a toggle switch, a slider, a progress bar, a numeric up-down, bound and negated visibility, a converter, bound classes, width, enabled state, opacity and `a:Web.Current`, a tooltip, an expander, a bound data context and a `$parent` binding
- **When** it is compiled alone, and behind a layout that has no model (`Pages/PlainShell`, models `[null, page model]`), and each plan renders another model
- **Then** both are planned and write for each model what Avalonia's render writes: Avalonia's render reads no binding's path (a path is the plan's, read from the scopes the plan enters), so it never depends on a scope the layout leaves empty, where a transitioning content lost its plan (NAVIGATION-114).

### ENGINE-07: Posted fields reach the model and run the command

- **Given** a form post with a text field and the clicked button
- **When** it is applied
- **Then** the text reaches the view model through the two-way binding and the button's command runs.

### ENGINE-08: Stale buttons conflict

- **Given** a form post whose button value no longer matches the page (the row changed)
- **When** it is applied
- **Then** the outcome is a conflict and no command runs.

### ENGINE-09: Reloaded XAML is used and broken XAML is rejected

- **Given** a page source reloaded with new XAML
- **When** the page is rendered again
- **Then** the new XAML is used
- **When** XAML that does not parse
- **Then** the reload returns the parser's message and the previous XAML stays.

### ENGINE-10: Literal values are encoded

- **Given** a value with HTML characters
- **When** the page is rendered literally
- **Then** the characters are encoded.

### ENGINE-11: XAML fragments render like pages

- **Given** a XAML fragment as text
- **When** it is rendered
- **Then** the result is the same HTML the engine writes for that XAML in a page (used by control tests and the designer).

### ENGINE-12: Pages are captured as png

- **Given** a page and a viewport size
- **When** it is captured
- **Then** the result is a PNG of that size rendered by Avalonia with Skia, with layout, for the compatibility bench.

### ENGINE-14: XAML fragments accept posts

- **Given** a XAML fragment and a form post
- **When** the post is applied
- **Then** the fields bind and the command runs as they do for a page.

### ENGINE-15: UI work runs on the UI thread

- **Given** work that changes view models bound to pages
- **When** it runs through the engine's `IUiThread`
- **Then** it runs on Avalonia's UI thread and its result reaches the caller off that thread.

### ENGINE-16: Application styles reload

- **Given** `App.axaml` reloaded with new application styles
- **When** a page is rendered again
- **Then**
  - The new styles apply and the old ones are gone
  - XAML that does not parse returns the parser's message and keeps the current styles.

### ENGINE-17: Tearing down keeps posted values

- **Given** a post that changes a value bound two ways (a pager's page)
- **When** the engine is done with the page
- **Then** the model keeps the posted value: tearing the page down never writes back into the model.

### ENGINE-18: Control themes have their own looks

- **Given** two controls of the same type and classes with different control themes
- **When** they are rendered
- **Then** each gets the look of its own theme.

### ENGINE-22: The page is marked inside its layout

- **Given** a page inside layouts
- **When** it is compiled
- **Then** the content of the innermost `Outlet` (the page) is written inside `<div data-aioros-page style="display:contents"><!--p-->` and `<!--/p--></div>`, the layouts outside it, in the planned and the literal render alike, and the plan stays reusable.

### ENGINE-573: An outlet that asks for a page transition is written as the box the navigation animates

- **Given** a layout whose `a:Outlet` sets `PageTransition` to a horizontal `PageSlide` of 300 ms, and the same layout whose `a:Outlet` sets none
- **When** a page is compiled behind each
- **Then** the first outlet is written as a box of its own carrying `data-aioros-outlet="slide-x 300 linear linear 1"` (the transition as a `TransitioningContentControl`'s is written) and `view-transition-name:aioros-outlet-0`, with a sheet rule that turns the browser's default cross-fade off for that name, the marked page inside it, planned and reusable; the second writes the page straight into the layout, with no box, as before, so a layout that does not ask keeps its tree.

*Precedent: the View Transitions API (`view-transition-name`, `::view-transition-old` and `::view-transition-new`), on which React Router's `viewTransition` and Astro's `transition:name` build; Avalonia's `TransitioningContentControl.PageTransition`.*

### ENGINE-23: Bindings the plan cannot reproduce are not frozen

- **Given** a binding the plan cannot reproduce (a `MultiBinding`, a converter the plans file cannot rebuild, such as one with settings of its own, or any binding no slot reads: on any property of a written control, such as a border thickness or a `Tag` no style selector reads, or of an object it holds, such as a rotation center in a `TransformGroup`)
- **When** the page is compiled
- **Then**
  - The plan is not reusable and its failure names the property and the reason, so nothing is frozen into a plan that would write another model's output wrong.
  - A converter the plans file can rebuild is run by the plan's path on any property (decision "Deterministic plan coverage", ENGINE-308).

### ENGINE-24: Bound classes render as Avalonia does

- **Given** `Classes.name="{Binding Path}"` (or its negation, `{Binding !Path}`) on a control and styles for that class (on the control and on its descendants, any property, also a property with a transition)
- **When** the page is compiled
- **Then** the plan is reusable and each render writes the control exactly as Avalonia renders it with the class when the value is true and without it otherwise (the end value of a transition, as on a first render): the same HTML and style rules as a page compiled with that value.

### ENGINE-541: A descendant style through an outer item's bound class is planned per item

- **Given** a board whose lanes are the items of an `ItemsControl`, each lane's `Border` with `Classes="lane"`, `Classes.over-limit` and `Classes.done="{Binding IsDone}"`, and whose cards of two types are the items of an `ItemsControl` in the lane's template, one typed data template each, each card a `Border` with `Classes="card"` and `Classes.late` holding a `TextBlock` with `Classes="small due"` and one with `Classes="small done-note"` in a grid; the styles `TextBlock.done-note` (hidden), `Border.lane.done TextBlock.done-note` (shown), `Border.lane.done TextBlock.due` (hidden), `Border.card.late TextBlock.due` and `Border.card:not(.late) TextBlock.due`, as the kanban demo of the aioros.dev gallery
- **When** the page is compiled for a board whose first lane is not done and whose second is, and rendered for it, for the lanes the other way around, and for lanes that are all done or none
- **Then** the plan is reusable and writes for each model what Avalonia renders: a card of a lane that is not done shows its due date and no "Completed" note, and a card of a done lane shows the note and no due date, the plan choosing each card's looks by its own lane's class rather than by the lane the card's template was first written in.

*Precedent: ENGINE-24, which writes a control with its bound class and without it, its descendants included; Avalonia's style matching, which reevaluates a descendant selector for every element under the element whose class changed. Issue #197, whose mismatch came from a build mixing a stale, locally packed Aioros.Pictor and an unpublished Aioros.Runtime: the demo's own page plans as the engine renders on preview.14 and on main.*

### ENGINE-542: A bound class that starts a style animation leaves nothing behind for the other value

- **Given** an `Ellipse` with `Classes="ring"` and `Classes.liked="{Binding Show}"`, the style `Ellipse.ring` (hidden, `Opacity` 0) and the style `Ellipse.ring.liked` whose animation, held at its end (`FillMode="Forward"`), plays `ScaleTransform.ScaleX` and `Opacity`, once with an inline `TransformGroup` render transform and once without one, as Motion Lab's like button
- **When** the page is compiled with `Show` false and with `Show` true, and each plan, and each plan read back from a plans file, renders both values
- **Then** each plan is kept and writes for each value what Avalonia renders for a page compiled with it: the ring hidden with no transform and no animation without the class, and the animation with the class; writing the class's look first does not leave the value Avalonia sets as the control's own when it stops a held animation (its last value, `0` before any frame, on the control's opacity and on the scale of its transform) on the look written without it.

*Precedent: ENGINE-24. Avalonia's `AnimationInstance` stops a `Forward` or `Both` animation by setting its last value as the target's local value; the variants restore the local values the control and its transforms had before the class was toggled, as a page compiled with that value has them.*

### ENGINE-25: Converters run as Avalonia runs them

- **Given** bindings with a converter (Avalonia's `BoolConverters`, `ObjectConverters` and `StringConverters`, or the app's own `IValueConverter` with a `ConverterParameter`, text or an enum value given with `x:Static`) on a text, a visibility, a bound class or a bound background or foreground
- **When** the page is compiled
- **Then** the plan is reusable and each render writes what Avalonia renders for that model, the converter running with the target type, the parameter and the culture as Avalonia calls it; the plan survives the plans file when its converters can be rebuilt (a static member of Avalonia's converter classes, of the converter's own type or of any class of the app that holds it, such as a static class of `FuncValueConverter`s as AdvancedToDoList's `BrushConverters`, or a type with a parameterless constructor and no settings), and is reported as not serializable otherwise.

### ENGINE-26: Items take the template of their type

- **Given** an `ItemsControl` whose items are of different types, or a `ContentControl` whose bound content is, and `DataTemplate`s by `x:DataType` (in the control's or an ancestor's `DataTemplates`)
- **When** the page is compiled
- **Then** the plan is reusable and writes each item or content with the template Avalonia picks for it (the first that matches, in Avalonia's order), for any mix and order of items, also after the plans file; a template is learned from the list's own item of its type when there is one, so members that need the item's state (a command it takes from its owner) render as Avalonia renders them; a content bound with a `StringFormat` is text, which Avalonia shows without a typed template (AdvancedToDoList's `Priority: {0}` beside the priority's icon).

### ENGINE-27: Multi bindings render as Avalonia does

- **Given** a `MultiBinding` (with a `StringFormat`, or with a multi-value converter such as `BoolConverters.And` or the app's own) on a text or a visibility
- **When** the page is compiled
- **Then** the plan is reusable and each render writes what Avalonia renders for that model, also after the plans file; a `MultiBinding` on a property the plan does not support stays a failure.

### ENGINE-28: Enabled states follow the model

- **Given** a control whose enabled state follows the model (a bound `IsEnabled`, or a command whose `CanExecute` enables it, with its parameter), with `:disabled` styles on it or its descendants
- **When** the page is compiled with the control enabled or disabled
- **Then** the plan is reusable and each render writes it enabled or disabled as Avalonia renders it for that model (the `disabled` attribute, the state's styles, its descendants disabled with it), also after the plans file.

### ENGINE-29: Bound data contexts scope their controls

- **Given** a control whose `DataContext` is bound to a path of its parent's data context
- **When** the page is compiled
- **Then** the plan is reusable and each render writes the control and its descendants from the value at that path, as Avalonia renders them for that model, also after the plans file.

### ENGINE-30: Ancestor bindings read their scopes

- **Given** bindings in an item template to an ancestor's data context (`$parent[Type]`, `$parent[Type;level]`, `#name` or `RelativeSource AncestorType`, then `DataContext` and a path, also a compiled binding that casts it, `((m:Model)DataContext)`, with `m` mapped by `using:` and the page loaded at run time as in development), such as a command of the page's view model with the item as its parameter
- **When** the page is compiled
- **Then** the plan is reusable, each render writes what Avalonia renders for that model, also after the plans file, and a posted button runs the ancestor's command with its item's parameter.

### ENGINE-31: Bound values with few possibilities render each

- **Given** a bound property with a few possible values that only changes how Avalonia lays out or styles a control (an enum such as an alignment, or `Grid.Column`, `Grid.Row` and their spans in a grid)
- **When** the page is compiled
- **Then** the plan is reusable and each render writes the control as Avalonia renders it for the model's value: an enum converted from text as Avalonia converts it (a value it cannot convert leaves the default), and a grid cell clamped to the grid's columns or rows, also after the plans file.

### ENGINE-32: Bound style values are inline styles

- **Given** a bound `Opacity`, `Margin` or (on a `Border`) `BoxShadow`, a single bound rotate, scale or translate transform, or a bound `FontSize` on a `TextBlock`, on an element written as a container, text or icon
- **When** the page is compiled
- **Then** the plan is reusable and each render writes the model's value, converted as Avalonia converts it, in the element's inline style, the same HTML as a page compiled with that value, also after the plans file; on a control whose writer does not open its element with the shared root writer (a `ListBox`) the plan is reusable too, the value in its first element's inline style (ENGINE-1003); controls written by their own writer follow ENGINE-158.

### ENGINE-33: Bound flags convert as Avalonia does

- **Given** a bound visibility or a bound class whose value is not a `bool` (a number, text, null, or a path the model's type does not have), plain or negated with `!`
- **When** the page is compiled
- **Then** the plan is reusable and each render shows or hides the element and sets the class as Avalonia does for that model: `!` converts with `Convert.ToBoolean` (null and zero are false), a plain path converts as Avalonia's default converter does, and a value neither converts leaves the property's default, also after the plans file.

### ENGINE-34: Element bindings read the bound path

- **Given** a binding to another element's property (`#name.Property`, or `$parent[Type].Property`, negated or not: `!#name.Property`, as Ursa's demo hides its menu's title with `!#menu.IsHorizontalCollapsed`) that is itself bound to a path of the model
- **When** the page is compiled
- **Then** the plan is reusable and each render writes the model's value at that path, as Avalonia renders it, also after the plans file
- **When** a binding to an element itself (`Label.Target="{Binding #name}"`), which reads no model data
- **Then** the plan is reusable.

### ENGINE-35: Fields with several elements share their ID

- **Given** fields with several elements (a three-state check box's radios, a radio group's members) after fields written more than once in the plan (buttons whose enabled state follows the model)
- **When** the page is compiled
- **Then** the plan is reusable and each render names every element of a field with the id that field takes in that render, as Avalonia's render does, also after the plans file.

### ENGINE-36: Bound padding and corner radius are inline styles

- **Given** a bound `Padding` or `CornerRadius` on a `Border`
- **When** the page is compiled
- **Then** the plan is reusable and each render writes the model's value in the element's inline style, `padding` and `border-radius` in px as a page with that value written in XAML has them in its class, also after the plans file; a value Avalonia does not convert to a `Thickness` or a `CornerRadius` (a number or text, whose binding fails, the same for a bound `Margin`) writes the property's default, zero; given a bound `Padding` on a control written without the shared root writer (a `ListBox`; for the controls written with it see ENGINE-159), the plan is not reusable, its failure names `ListBox.Padding`, and the literal render keeps the value.

### ENGINE-37: Bound skew and matrix transforms are inline styles

- **Given** a bound `SkewTransform` angle (`AngleX`, `AngleY`), a bound `MatrixTransform.Matrix`, or a `RenderTransform` bound to a transform or to text, on an element written as a container, text or icon
- **When** the page is compiled
- **Then**
  - The plan is reusable and each render writes the matrix Avalonia computes for the model's value in the element's inline style, the same `transform` a page with that transform written in XAML has in its class (text parsed as Avalonia's `TransformConverter` parses it), and the element keeps its `RenderTransformOrigin` as `transform-origin` whatever the compiled model's value, also after the plans file.
  - A value Avalonia does not convert (a matrix as text, text that is not a transform, null) writes the property's default (the identity matrix, or no transform); given a bound rotation center inside a `TransformGroup` (whose other bound members are inline styles, ENGINE-553), the plan is not reusable, its failure names the property, and the literal render keeps the value; a bound `RenderTransform` on a control written without the shared root writer (a `ListBox`) is its first element's inline style (ENGINE-1003).

## Items controls

### ENGINE-19: Empty lists learn their template from the data type

- **Given** an `ItemsControl`, a `ListBox` and a `TableView` whose bound lists are empty when the page is compiled and whose item template (the table's columns) declares its `x:DataType`
- **When** the page is compiled
- **Then**
  - The plan learns the item template from a stand-in item (the slots come from the bindings' paths, not from values) and is reusable; rendered later with items, it writes the same HTML and the same style rules as a page compiled with those items, and the page stays as Avalonia renders it (empty).
  - Without a declared data type (or without an item template, as a `ListBox` of texts in Ursa's demo), the stand-in is of the type of the bound list's items (its `IEnumerable<T>`); a list whose items have no known type (an `ArrayList`) still fails as an empty list.

### ENGINE-20: String formats are planned

- **Given** a text bound with a `StringFormat` (`{Binding Count, StringFormat='{}{0} sold'}`)
- **When** the page is compiled
- **Then** the plan is reusable and writes each model's value formatted the way Avalonia formats it (`string.Format` with the current culture), also after the plan is saved to and read from the plans file.

### ENGINE-21: Templates bound to the item are planned

- **Given** an item template that binds to the item itself (`{Binding}`, as in a list of strings)
- **When** the page is compiled
- **Then** the plan is reusable and writes each item.

### ENGINE-333: Empty lists learn their template from an abstract data type

- **Given** an `ItemsControl` whose bound list is empty when the page is compiled and whose item template declares an interface as its `x:DataType`, one declaring an abstract class with a concrete class in the same assembly, and one declaring an abstract class with none
- **When** the page is compiled
- **Then** the first two plans learn the template from a stand-in and are reusable, and rendered later with items they write the same HTML as pages compiled with those items, as ENGINE-19 does for a concrete type (the stand-in is an instance of a concrete class of the declared type, the first by name among the loaded assemblies that can name it; only the bindings' paths are read from it); the third is not reusable and names the empty list, as no instance can be made.

*Precedent: dependency-injection assembly scanning (Scrutor), which finds an interface's implementations among the loaded assemblies.*

### ENGINE-1010: An empty list whose items take a list interface learns its template

- **Given** an `ItemsControl` whose bound list is empty when the page is compiled, its template's `x:DataType` a record whose constructor takes an `IList<Point>` the template draws as a `Polyline`'s `Points` (Moontide's machines, each with the line of its load)
- **When** the page is compiled
- **Then** the stand-in's list is an empty `List<Point>`, as a list, an array or an immutable list already is, not null, so its layout draws nothing and the plan learns the template and is reusable; rendered later with a trace, it writes what Avalonia renders for it, also from the plans file.

*Precedent: ENGINE-19's stand-in, which gives a constructor's list parameters an empty list; found in Moontide, whose first page the engine answered from startup ("not reusable: Object reference not set to an instance of an object"), since a stand-in's `IList<Point>` was left null and Avalonia's `Polyline` threw measuring it.*

### ENGINE-1011: A stand-in its template cannot lay out names the cause

- **Given** the list of ENGINE-1010 whose record takes Avalonia's `Points`, which no stand-in value is made of
- **When** the page is compiled
- **Then** the plan is not reusable and its reason says that the `ItemsControl` is empty as the page is compiled, that the plan lays it out with a stand-in `RawTrace` made of empty values to learn its item template, and that this layout, or the writing of its template, threw `ArgumentNullException` in `Polyline.CreateDefiningGeometry` (the method ENGINE-1012 names) with its message `Value cannot be null. (Parameter 'collection')`, and what the app can do (a member the template reads not null, or an item in the list when the page is compiled), at the list's place in the XAML when it is known; the list is left as it was, so Avalonia's render writes it empty; any other exception a plan's compile throws is named by its type, that method and its message, never by its message alone.

*Precedent: Next.js names the component and the reason a static render bailed out; found in Moontide, whose warm-up said only "Object reference not set to an instance of an object".*

### ENGINE-1012: The method a compile's failure names does not depend on the JIT

- **Given** the methods the `ArgumentNullException` of ENGINE-1011 passed through as Avalonia's `Polyline` built its geometry: .NET's ``List`1..ctor``, Avalonia's ``AvaloniaList`1..ctor``, `Points..ctor` and `PolylineGeometry..ctor`, then `Polyline.CreateDefiningGeometry`, `Shape.MeasureOverride` and the layout above them
- **When** the reason names what threw, once from those methods as the JIT leaves them before it optimizes, once with the three Avalonia constructors inlined into `Polyline.CreateDefiningGeometry`, as the optimizing JIT compiles them after many layouts (they are then missing from the stack), and once from a stack of .NET's and Avalonia's collections alone
- **Then** the first two name `Polyline.CreateDefiningGeometry`: the first method of an Avalonia control (a `Visual`) or of code outside Avalonia and .NET it passed through, past the library plumbing the JIT may inline into it; the third, with no such method, names ``AvaloniaList`1..ctor``, the first method outside .NET's own libraries and throw helpers, and a stack with none of those names the method that threw.

*Precedent: Sentry groups an exception by its first in-app frame, past library frames; .NET documents that a `StackTrace` may report fewer calls than expected as the JIT optimizes; found in full runs of the Avalonia suite, where ENGINE-1011's reason named ``AvaloniaList`1..ctor`` alone and `Polyline.CreateDefiningGeometry` after the JIT had optimized Avalonia's constructors (always with `DOTNET_TieredCompilation=0`, never with `DOTNET_JitNoInline=1`).*

## Selected tag

### ENGINE-39: Selectors on a bound tag render each value

- **Given** a control whose `Tag` is bound to a path of the model and read by style selectors (`Border[Tag=on]`, `Border[Tag=off] TextBlock`, a nested `^[Tag=1]`, in any `Styles` or `ControlTheme` that may apply to the control or its descendants)
- **When** the page is compiled
- **Then**
  - The plan is reusable and writes the control once for each distinct value the selectors' texts take converted to the path's type as Avalonia's `PropertyEqualsSelector` converts them (the text itself for a string, compared ordinally; the type's converter with the invariant culture otherwise, so `[Tag=1]` and `[Tag=01]` both match the number 1), and once matching none; each render writes the control as Avalonia renders it for the model's value, a value no selector matches (`ON` against `[Tag=on]`, a number no text converts to) included, also after the plans file.
  - A bound `Tag` stays not reusable, the failure naming the property, when its path's type is not sealed (an `object`, whose values Avalonia converts by their own type), when it is bound with a converter or a `StringFormat`, and when no selector reads it (ENGINE-23); a text the type's converter rejects gives no variant, as Avalonia's own render throws on it for any value of that type.

*Precedent: Avalonia's `PropertyEqualsSelector.Compare`; the variants follow ENGINE-24 and ENGINE-31.*

## Awaited commands

### ENGINE-40: Toolkit async commands are awaited

- **Given** a command in CommunityToolkit's shape (`IAsyncRelayCommand`: a public `ExecuteAsync(object?)` that returns a `Task`)
- **When** it is run for a post
- **Then** `ExecuteAsync` is called once with the parameter and the run ends only when that task ends.

*Precedent: CommunityToolkit's `AsyncRelayCommand.ExecuteAsync` and `ExecutionTask`.*

### ENGINE-41: Awaitable execute async is awaited

- **Given** a command in Prism's shape (`AsyncDelegateCommand`: `ExecuteAsync(object?)` declared on an interface it implements explicitly, `IAsyncCommand`, returning a `Task`; or a public one returning a `ValueTask`)
- **When** it is run for a post
- **Then** that `ExecuteAsync` is called once with the parameter instead of `ICommand.Execute` (an `async void` in Prism), and the run ends only when what it returned ends.

### ENGINE-42: Observable execute is awaited until it completes

- **Given** a command in ReactiveUI's shape (`ReactiveCommandBase<TParam, TResult>`: a public `Execute(TParam)` that returns a cold `IObservable<TResult>`)
- **When** it is run for a post
- **Then** the observable is subscribed to once, with the parameter cast to `TParam` (`default` for null, as ReactiveUI's `ICommand.Execute` does), and the run ends only when the observable completes, after its values.

### ENGINE-43: Plain commands run synchronously

- **Given** a plain `ICommand` (none of the shapes above, such as CommunityToolkit's `RelayCommand`)
- **When** it is run for a post
- **Then** `Execute` is called once with the parameter and the run has ended when it returns
- **When** any command whose `CanExecute` is false for the parameter
- **Then** nothing is called.

### ENGINE-44: Failing commands fail the run

- **Given** a command that throws from `Execute` or `ExecuteAsync`, returns a faulted task, or whose observable signals an error
- **When** it is run for a post
- **Then** the run fails with that exception, so the post fails as a page that throws does (the website answers 500 with its error page) instead of rendering as if the command had succeeded.

### ENGINE-45: Posts answer after the command ends

- **Given** a page whose button's command is asynchronous (any shape of ENGINE-40 to ENGINE-42)
- **When** a form that presses it is applied, by the Avalonia engine or by the plan without Avalonia
- **Then**
  - The post answers only after the command has ended, so the page it renders shows the state the command left.
  - The command's shape is found once per command type, the first time one runs, and kept, as compiled getters are (`PropertyPaths`); no toolkit is referenced.

*Precedent: ASP.NET Core's `ObjectMethodExecutor` (`AwaitableInfo`, `CoercedAwaitableInfo`) awaits a return type found awaitable by its shape, once per method.*

## Live compile

### ENGINE-46: Live changes wait for the compile

- **Given** a live model fed through `IUiThread.InvokeAsync` (a feed that changes it on the UI thread)
- **When** a page bound to it is compiled and a change is sent while the compile runs (the compiler runs the dispatcher's queue, to realize a list)
- **Then** the change waits until the compile is done: Avalonia's render and the plan's are taken from the same state, the plan is reusable instead of failing the plan-versus-render check, and the change is applied right after, completing the feed's `InvokeAsync`.

*Precedent: WPF's `Dispatcher.DisableProcessing` holds the dispatcher's queue while a layout pass runs, and React's `useSyncExternalStore` reads one snapshot of an external store for a whole render so that no tearing occurs.*

## View engine

### ENGINE-47: A view reads its own model inside the host

- **Given** a page that places a `UserControl` with `x:Class` and its own view model in the slot after the page's
- **When** it is compiled with the page's and the view's models
- **Then** the result is reusable, the view's region reads the view's model and the rest of the page the page's, and rendered with other models both change.

### ENGINE-48: A page embedded by its source renders from its slot

- **Given** a page that embeds another page with `<a:View Source="…" />`
- **When** it is compiled with a model for the embedded page in its slot
- **Then** the embedded page's markup is written inside the view's region from that model and the plan reproduces it with another model.

### ENGINE-49: Bindings across a view boundary are reported

- **Given** a view whose control binds across its boundary into the host (`$parent[UserControl].DataContext.Title`, reaching the page's model)
- **When** the page is compiled
- **Then** the result is not reusable and the failure names the binding and says that it reaches across the view's boundary into its host.

### ENGINE-50: Failed views show their error region

- **Given** a view whose slot holds the failed marker
- **When** the page is compiled
- **Then** Avalonia's render shows the app's `Pages/ViewError.axaml` (or, without one, the built-in message) in the view's error region and the result is not reusable
- **When** a plan recorded with the view loaded, when it is rendered with the failed marker
- **Then** it writes the same error region, and with the hidden marker nothing of the view.

## View form

### ENGINE-51: Fields are named per view instance

- **Given** a page with a check box, a text box and a button around two instances of the same view (each with its own check box, text box and button)
- **When** it is compiled with a model per instance
- **Then** Avalonia's render and the plan agree (the result is reusable); the page's fields are named `f` and their structural id (ENGINE-465), a number in [2^30, 2^31), and each instance's `f{slot}.{id}`, with the same ids in both instances, since an id is its control's place inside its view; each instance's button posts `_btn` as `{slot}.{id}|parameter`, its buttons numbered apart from its fields (ENGINE-210).

### ENGINE-52: A post binds only its views fields

- **Given** that page
- **When** the form is posted with every field's value and the second instance's button, through the plan's forms and through the engine alike
- **Then** only the second instance's fields are bound and only its view model's command runs; the page's and the first instance's check boxes, absent from the post as unchecked boxes are, keep their values; a page button binds only the page's fields and runs the page's command; a button id that is not on the page (`{slot}.9|…`) is a conflict and nothing runs.

### ENGINE-207: A button with another parameter is refused before binding

Given the page of ENGINE-52, when a post carries every field and names the second instance's button with a parameter it was not written with (`2.0|forged`), then, through the plan and through the engine alike, the post is refused as a conflict before any field is bound: the second instance's name keeps its value and no command runs.

### ENGINE-781: A button whose parameter is a number keeps the plan and passes the number

*Precedent: XAML passes `<x:Int32>`, `<x:Int64>`, `<x:Double>` and `<x:Boolean>` command parameters as typed values, which the desktop hands `ICommand.CanExecute` and `Execute`; the plan carries a text parameter already, so a number or a flag is one more constant it carries with its type, as a key binding's text parameter is; found in the lab's Lexicon, whose four grade buttons pass `<x:Int32>` grades and kept its page off the plan.*

- **Given** three buttons bound to one `GradeCommand(int)` whose parameters are `<x:Int32>1</x:Int32>`, `2` and `3`, whose command cannot execute for `3`
- **When** the page is compiled and its plan writes it, and a post presses the second button through the plan
- **Then** the plan is reusable, the third button is written disabled and the others enabled; the post is rendered and the command ran once with the number `2`.

## Repeated view engine

### ENGINE-53: Each item of a list takes its own view model

- **Given** a page whose list's item template places a view with a batch loader, compiled with the item models of its slot keyed by the items' keys
- **When** it is rendered
- **Then** each item's view control takes its own model from the slot by its key (Avalonia's render and the plan agree, so the result is reusable), each item is written in its `{key}[{item}]` region, and the plan rendered with other item models writes theirs
- **When** an item view without a loader
- **Then** it renders inside the list with the bound item as its model and no region of its own (the parent supplies it).

### ENGINE-54: A post binds only its items fields

- **Given** that page with a text box and a button in each item's view
- **When** the form is posted with every item's field and the second item's button, through the plan's forms and through the engine alike
- **Then** only the second item's field is bound and only its view model's command runs; a button naming an item that is not in the list is a conflict and nothing runs.

## Capture

### ENGINE-55: States are forced on input elements before the frame

- **Given** a page with a button and a capture state
- **When** it is captured
- **Then** before the frame is taken every input element carries that state's pseudo-classes with its transitions off (`pointerover`: `:pointerover`; `pressed`: `:pointerover` and `:pressed`; `focus`: `:focus` and `:focus-visible`), so the button's pixels differ from the `normal` capture and between `pointerover` and `pressed`; an unknown state is rejected with an `ArgumentException`.

*Precedent: Chromium's DevTools `CSS.forcePseudoState`, which the compatibility bench uses on the web side.*

### ENGINE-56: Visible texts are listed with their bounds

- **Given** a page with a `TextBlock` "Hello" at margin 10,20, a hidden `TextBlock` and a `TextBox` holding "World"
- **When** it is captured
- **Then** the capture lists each visible text with the bounds of its glyph lines in window pixels ("Hello" from x = 10 and y = 20 with a positive width and height, "World" inside the text box) and not the hidden one, for the compatibility bench's layout comparison against the browser's `getClientRects`.

### ENGINE-57: Disabled elements keep their look in every state

- **Given** a page with a disabled `TextBox`
- **When** it is captured in the `pointerover`, `pressed` and `focus` states
- **Then** it keeps the look of the `normal` capture (its disabled background), since a disabled control never gets the pointer or the focus in Avalonia (and a browser never focuses a disabled field): the capture forces the states only on enabled input elements.

### ENGINE-65: An object of another thread fails its capture alone

- **Given** a page whose model holds a brush created on another thread
- **When** it is captured
- **Then**
  - The capture fails with an `InvalidOperationException` naming the control, the property and Avalonia's rule (an Avalonia object belongs to the thread that created it, `VerifyAccess`), before Avalonia's renderer reads it; and the next capture, of another page, renders its frame.
  - Without the check the renderer's commit throws half-way and leaves the compositor waiting on a batch it never sends, so every later capture renders no frame.

### ENGINE-263: Animations are captured as the browser shows them

- **Given** a page with a red box whose style runs a 10 s keyframe animation of its opacity from 1 to 0 (kept at its end) and a red box whose style runs an endless 0.7 s animation of its opacity from 0 to 1
- **When** it is captured for the compatibility bench
- **Then** the first box is captured at its end (opacity 0, the white page) and the second at its start (opacity 0, white), however long the capture takes, as the bench's browser side finishes finite animations and parks endless ones at their start: the capture runs the page's animations on a clock of its own, pulsed to its start and then far past every finite animation's end at a time every common duration divides; a transition a forced state starts lands at its end the same way.

## Binding source

### ENGINE-60: Static sources are written as rendered

- **Given** bindings with an explicit `Source` that is not the page's data (`{Binding Source={x:Static ...}, Path=...}`, `{Binding Source={StaticResource ...}, Path=...}` on a resource, and a markup extension that returns a `Binding` whose `Source` is a shared object raising `PropertyChanged`, as Kartova's `{l:T Key}` does), on a text, a negated visibility, a bound class, a property with a converter the plan does not convert (a `Tag`) and a `MultiBinding` whose bindings all have such a source
- **When** the page is compiled
- **Then**
  - The plan is reusable and each render, also after the plans file, writes what Avalonia rendered at compile whatever the model.
  - Avalonia resolves `Source` once, when the binding is created, and reads no data context through it, so the value is app state (a language, a static setting), which the plan takes at compile as it takes a `DynamicResource` (one plan per theme); a change the source raises later is applied by Avalonia to open windows, as a resource change is, and by the plan when the page is compiled again.

*Precedent: Avalonia's `ReflectionBinding.CreateInstance` and `BindingExpression`, which keep `Source` as the expression's source instead of a `DataContextNode`.*

### ENGINE-61: Source that is a data context reads its scope

- **Given** a binding whose explicit `Source` is the data context of its control or of an ancestor (the page's model, set as `Source` in code)
- **When** the page is compiled
- **Then** the plan is reusable and each render writes the value at that path of the model it is given, as Avalonia renders it, also after the plans file.

### ENGINE-62: Sources the plan cannot follow are reported

- **Given** a binding whose explicit `Source` the plan cannot follow (an element, such as the page's root returned by a markup extension)
- **When** the page is compiled
- **Then** the plan is not reusable and its failure names the property and says that it is bound through `Source` to what the plan cannot follow, instead of reading the path from the page's data.

## Method command

### ENGINE-63: Method bindings are planned as commands

- **Given** buttons whose `Command` is bound to a view model method, which Avalonia runs as a command (`Command="{Binding SayHello}"`, and an asynchronous method taking an `int` with `CommandParameter="30"`)
- **When** the page is compiled
- **Then** the plan is reusable, the button is disabled when the method's `Can<Method>(object)` returns false and enabled when it returns true, as Avalonia's `MethodToCommandConverter` decides
- **When** its button is posted
- **Then** the plan runs the method, awaited, with the parameter converted to the method's parameter type, as Avalonia's render does, and runs nothing when `Can<Method>` refuses.

### ENGINE-64: Command actions are planned by their shape

- **Given** a button whose `Command` is a command action set by a markup extension (shaped as Stylet's `{s:Action Wave}`: a command with a public `MethodName` and a `Target` handed down from an inherited attached property bound to the data context)
- **When** the page is compiled
- **Then** the plan is reusable, the button follows the target's `Can<Method>` guard property, and a post runs the method on the target through the plan as Avalonia's render does
- **When** an action whose target has no such method
- **Then** the plan is not reusable and its reason names the action (`Button.Command is the action 'Missing' (ShapedAction)`).

### ENGINE-121: Template buttons run their controls methods through Avalonia

- **Given** a control template whose button runs a method of the templated control through an ancestor binding (`Command="{Binding $parent[m:Clearable].Clear}"`, as Ursa's pickers and `NumericUpDown` clear themselves with `$parent[IClearControl].Clear`), on a control the page places
- **When** the page is compiled
- **Then** the plan is reusable, each render writes the button as Avalonia renders it, enabled, whatever the model, and the button's field is not described, so its post goes through the Avalonia engine, which runs the method on the control (the plan cannot run a control's code), and a binding to another part of the same template by its name (`{Binding !#ClearButton.IsVisible}` on Ursa's picker icons, where that button is hidden in the template and runs such a command) is written as rendered, since that part reads no model data
- **When** the same binding to a method whose type has a `Can` guard Avalonia's method commands read (`CanReset`)
- **Then** the plan is not reusable and the reason names the binding.

*Precedent: Avalonia's `MethodToCommandConverter`, which enables a method command unless a `Can<Method>` guard says otherwise.*

## Prompt post

### ENGINE-75: Posts answer once a command waits on a prompt

- **Given** a page whose button runs an asynchronous command that opens a modal prompt in a host panel of the page (a control added to a panel that is not an items panel, as Ursa's `OverlayDialogHost` adds a dialog and its mask) and then awaits the user's answer
- **When** the button is posted
- **Then** the post answers `Rendered` once Avalonia has run all its queued work, leaving the command waiting as Avalonia's own window would, instead of never answering
- **When** a command that only adds an item to a bound list (a container added to an items panel) before it awaits
- **Then** nothing is taken as opened and the post awaits the command to its end before answering.

### ENGINE-143: A prompt is written as a dialog over its host

- **Given** a page whose button runs a command that opens a prompt in a host panel of the page and awaits it (ENGINE-75)
- **When** the button is posted
- **Then** the outcome reports that the answer shows what the post left for the user, and its HTML writes the prompt's controls after the page, in a `<dialog open class="prompt">` placed on the host's box through CSS anchor positioning (the host's class carries `anchor-name`, the dialog `position-anchor`) and holding a hidden `_prompt` field that names the button that opened it; the page's fields keep the names they had before the prompt opened.

### ENGINE-144: A prompts button resumes the command that waits

- **Given** that answer
- **When** a button of the prompt is posted with the `_prompt` field, the page's fields and a field of the prompt
- **Then** the engine replays the opening on the fresh page (binds the page's fields and presses the opening button, as Web Forms rebuilds its page before it raises a postback's event), binds the prompt's field and presses its button: the command resumes with the prompt's answer and runs to its end, and the HTML holds no prompt.

### ENGINE-145: A prompt left open records its steps and replays them

- **Given** a prompt whose button changes it and leaves it open
- **When** that button is posted
- **Then** the answer shows the prompt again with its change, and its `_prompt` field records both steps, the second with the prompt's field values
- **When** the prompt's closing button is posted next
- **Then** both steps are replayed before it and the command ends once, with the change of the second step and the answer typed last.

### ENGINE-146: A replay that diverges is a conflict

- **Given** a post whose `_prompt` field names a step that does not open a prompt again (the page changed, or a value written by hand)
- **When** it is posted
- **Then** the answer is `Conflict` and no step after the one that diverged runs
- **When** a malformed `_prompt`
- **Then** the answer is `BadRequest`.

### ENGINE-147: A notification is written as a notice at its corner

- **Given** a command that shows a notification through Avalonia's `WindowNotificationManager` (a content control added to a panel outside the page, in the window's adorner layer)
- **When** its button is posted
- **Then** the outcome reports that the answer shows what the post left, and its HTML writes the card after the page in a `<div popover="manual" class="notice">` placed at the manager's corner (`top:0` and `right:0` for `TopRight`), while a command that shows nothing reports nothing; a notice shown by a step that a later post replays is not written again.


### ENGINE-525: A page whose window holds a notification manager is marked

- **Given** a page holding a control that creates a `WindowNotificationManager` for its window when it is attached (a toaster, as Aioros.Cosmo's `c:Toaster`), and the same page without it
- **When** each page is compiled
- **Then** the first page's plan is marked as able to show notices (`CompiledPage.Notices`), and the plans file keeps the mark when it is written and read; the second page carries no mark. Only the engine writes a notice's card, from a notification a control shows, even when the command that leads to it touches no Avalonia object (a toaster that shows a card for each item a command adds to a bound collection).

*Precedent: ENGINE-147, which writes the cards a post's notifications add to the adorner layer; issue #243.*

### ENGINE-148: A posted button raises its click before its command

- **Given** a button that handles its `Click` event in code (as an overlay dialog's OK button closes its dialog from its template)
- **When** its post is applied
- **Then** its `Click` event is raised and then its command runs, as Avalonia's `Button.OnClick` does; a handler that marks the event handled keeps the command from running.

### ENGINE-272: A prompts steps replay with the browsers line breaks

- **Given** a prompt whose `_prompt` field records two steps (ENGINE-145)
- **When** its closing button is posted with the steps' line break sent as CR LF, as browsers send every line break of a form's values (HTML's form submission normalizes them)
- **Then** the engine replays the same two steps and the command ends as with LF (the change of the second step kept, the answer typed last).

*Precedent: the HTML standard's newline normalization when a form's entry list is encoded.*

### ENGINE-273: Only the prompts own controls resume it without the script

- **Given** a command waiting on a prompt (ENGINE-143)
- **When** the answer is written
- **Then** beside its `_prompt` field the page carries a hidden `_answers` field naming the tokens of the prompt's buttons and fields; and when the answer's form is posted as a browser without scripting posts it, the prompt's button resumes the command through its steps, while a button of the page outside the prompt runs its own command alone, the prompt's steps not replayed.

### ENGINE-301: A prompt replays at most sixty four steps

- **Given** a prompt's post whose `_prompt` holds more than 64 steps (the opening button, then each step it records)
- **When** the engine applies it
- **Then** it answers `400` before it replays anything, as for a malformed `_prompt`, while 64 steps are replayed: each step is a render and a press on the engine's one thread, so a forged post of thousands of steps would hold it for minutes (the security audit's F2).

### ENGINE-467: Fields a post may leave out are planned optional

- **Given** a page with a `ButtonSpinner`, a `FilePicker` and a disabled `ColorPicker`, none of whose fields the plan describes, and a `ListBox` with multiple selection, whose field the plan describes over the page's own state (ENGINE-482)
- **When** the page is planned
- **Then** the id nodes of the spinner's buttons, the file input and the disabled color input are optional, since a post that leaves them out (a submit button not pressed, no file chosen, a disabled input the browser never sends) leaves their controls as the engine finds them, while the list's is not, since a post without it clears its selection; the flag is written to the plans file and read back.

### ENGINE-468: The engine keeps read-only and disabled inputs as they are

- **Given** a page with a two-way bound read-only text box, a disabled text box, a read-only masked text box and a read-only number box
- **When** a forged post carries a value for each
- **Then** the engine binds none of them and the model keeps every value, as the browser never sends an edit for an input it cannot change and the desktop control takes none.

### ENGINE-505: The engine refuses the press of a disabled button or menu item

- **Given** a page with a check box bound to the model's `CanEdit`, a button and a menu item whose `IsEnabled` is bound to `CanEdit`, a button inside a panel whose `IsEnabled` is bound to it, each with a command that can always execute, and `CanEdit` false
- **When** a forged post presses each, then a post checks the box and presses the button, then the menu item
- **Then** the first three are answered `409` (`Conflict`) and no command runs, as the browser sends no disabled button and the desktop control takes no click; the last two run their command (`Rendered`), the control being enabled once the post is bound; a command that cannot execute still runs nothing, as before (SSR-491; finding M1 of the 2026-12-12 security delta audit).

### ENGINE-518: The engine keeps disabled choice, range, date and color inputs as they are

- **Given** a page whose `ComboBox`, `ListBox`, `Slider`, `CalendarDatePicker` and `ColorPicker` are each bound two way and disabled (`IsEnabled` bound to the model's false `CanEdit`, or inside a panel that is), and a radio group bound two way whose second radio is disabled while the first is not
- **When** a forged post carries a value for each, and for the group the disabled radio's
- **Then** the engine binds none of them and the model keeps every value, as the browser never sends a disabled input and the desktop control takes no input; the group still takes a post of its enabled radio (finding M1 of the 2026-12-12 full security audit, which extends ENGINE-468 beyond text boxes).

## Element binding

### ENGINE-96: Unbound element properties are written as rendered

- **Given**
  - Bindings to another element's property that is not bound (`{Binding #slider.Value}` on a `ProgressBar`, `{Binding Value, ElementName=slider}` on a text, `{Binding #slider.Value, StringFormat=...}` on a `Label`'s content, `{Binding #active.IsChecked}` on a class, `{Binding !#active.IsChecked}` on a visibility and on a button's `IsEnabled`, a `SplitView.IsPaneOpen` bound two-way to a toggle and read by a visibility, a `ProgressBar`'s `Minimum` and `Maximum` that no writer reads, an `Expander.ExpandDirection` bound to an unbound `ComboBox`'s selected item, and `$parent[ItemsControl].IsEnabled` in item templates, where the `ItemsControl` binds its items and its `IsEnabled` keeps its default or is bound to an unbound check box, as Semi's `DataGrid` theme reads `$parent[DataGrid].IsEnabled`; as Semi's and Ursa's demos bind a page's controls to each other)
- **When** the page is compiled
- **Then** the plan is reusable and each render, also after the plans file, writes what Avalonia rendered whatever the model: an element that reads no model data (or another such element through its own bindings), or a styled property that is not inherited and keeps its default or is bound to such an element, holds the same value on every render (a post that changes it goes through the Avalonia engine, since its field is not described)
- **When** a binding to a property of an element that reads the model (`{Binding #pick.SelectedItem}` on a `ComboBox` whose `ItemsSource` is bound)
- **Then** the plan is not reusable and the reason names the binding and the element's bound property.

*Precedent: ENGINE-60, which takes a source that is not the page's data at compile; Avalonia resolves `#name` once to the element (`ElementNameNode`) and reads its property like any other.*

### ENGINE-97: Bound content is written as its text

- **Given** content controls written through their templates (a `ContentControl`, and a `HeaderedContentControl` subclass with a header, as AdvancedToDoList's `LabeledControl`) whose `Content` is bound to a value that is not a control and that no data template types (a number, a date, a date with `TargetNullValue='Not yet completed'`)
- **When** the page is compiled
- **Then** the plan is reusable and each render, also after the plans file, writes the value's text as Avalonia's default data template shows it, and the `TargetNullValue` text for a null value.

### ENGINE-98: Template multi bindings of constants are written as rendered

- **Given** a control template with a `MultiBinding` of `TemplateBinding`s (as Semi's `HeaderedContentControl` theme shows a separator only when both `Header` and `Content` are set) and a binding to the templated control's `Header` (`RelativeSource TemplatedParent`, `$templatedParent.Header`) through a converter (as Ursa's themes show a presenter only when its content is set), on templated controls whose `Header` and `Content` are set in the XAML, one of them an item declared in the XAML of an items control that is its own container (as Ursa's `FormGroup` in a `Form` and a `TabItem` in a `TabControl`)
- **When** the page is compiled
- **Then** the plan is reusable and writes what Avalonia renders whatever the model, since the templated control holds the same values on every render
- **When** the same control with its `Content` bound to the model
- **Then** the plan is not reusable and the reason names the `MultiBinding`.

### ENGINE-329: A bound track follows the part it spaces

- **Given** a grid whose spacing rows' heights are bound to the visibility of the parts they follow (`RowDefinition.Height` bound through a converter, `Source` the part, to its `IsVisible`, itself bound to the model), as Aioros.Cosmo's field spaces its parts
- **When** the page is planned and rendered for a model that shows the part and one that hides it
- **Then** the plan writes each bound track from the model as Avalonia lays it out (the grid's class reads `var(--rN)` and its inline style writes the track), so a hidden part leaves no gap on the web as it leaves none in Avalonia; a binding with an element as its `Source` reads that element's property as `#name.Property` reads it.

## Stream binding

### ENGINE-120: Stream bindings show the latest value

- **Given** bindings through Avalonia's stream operator (`{Binding Title^}` on a text and, through a converter, on a visibility, `{Binding Note^}` on a text, where `Title` is an `IObservable<string?>` that gives its current value when subscribed, as Irihi.Lingua's localized strings and Ursa's demo do, and `Note` a completed `Task<string>`)
- **When** the page is compiled
- **Then** the plan is reusable and each render, also after the plans file, writes the value Avalonia shows (the observable's latest value, the task's result) for every model, and the stream is left unsubscribed
- **When** an observable that gives no value when subscribed at compile (Avalonia then leaves each property at its default and runs no converter)
- **Then** the plan is not reusable and the reason names the stream binding.

*Precedent: Avalonia's `StreamNode` and its `ObservableStreamPlugin` and `TaskStreamPlugin`.*

### ENGINE-850: A text bound to a stream that gave nothing yet shows its fallback from the plan

- **Given** texts bound to `ExitPoll^` with a `FallbackValue` ("Waiting for the exit poll…") and to `Pending^` with none, both tasks still running when the page is compiled, and a third bound to `Pending^` through a `StringFormat`
- **When** the first two are planned and rendered for a model whose tasks still run and for one whose tasks completed, and the third is compiled
- **Then** the plan is reusable and writes what Avalonia shows: the fallback and nothing while the tasks run, each task's result once it completed, also after the plans file; the formatted text sends the page to the engine, its reason naming `Pending^`, since a format would show a silence a text cannot stand for.

*Precedent: Avalonia leaves a binding at its `FallbackValue` (or the property's default) until its `TaskStreamPlugin` gives the task's result; found in the lab's Quorum, whose `{Binding ExitPoll^, FallbackValue='Waiting for the exit poll…'}` sent its page to the engine.*

## Template selector

### ENGINE-131: Selectors that build in code are learned for each value

- **Given** a `ContentControl` whose bound content is an enum (or a `bool`) and whose `ContentTemplate` is an app template selector that builds its controls in code (a class implementing `IDataTemplate` with `Match` testing the type and `Build` switching over the value to create a `PathIcon`, returning nothing for a value it does not draw, as AdvancedToDoList's `ToDoItemPriorityIconTemplateSelector` and `ToDoItemStatusTemplateSelector` given by `x:Static`), also with typed `DataTemplate`s of other types in the application
- **When** the page is compiled
- **Then** the plan is reusable and each render writes the content as Avalonia renders it for every value, each value's case learned by building the selector on it, also after the plans file, and no app code runs at request time; a selector of this kind over content of a type with no finite set of values (a class) leaves the plan not reusable with a reason that names the selector, and the page is served by the engine.

*Precedent: Avalonia's `ContentPresenter` asks `ContentTemplate.Match` before the hosts' `DataTemplates`; ENGINE-26 learns one case per typed template the same way.*

### ENGINE-132: Selectors of keyed templates pick their template on each render

- **Given** an `ItemsControl` whose `ItemTemplate`, or a `ContentControl` whose `ContentTemplate`, is an app template selector of the documented shape (a `[Content] Dictionary<string, IDataTemplate>` of `DataTemplate`s by `x:Key` and a `DefaultTemplate` property, `Match` testing the item's type and `Build` picking a template by a property of the item, as Avalonia's "How to implement a data template selector" and AdvancedToDoList's `HamburgerMenuItemContentTemplateSelector` by type)
- **When** the page is compiled
- **Then** the plan is reusable, each template the selector holds is learned from an item the selector gives it, and each render writes every item with the template the selector picks for it, for any mix and order of items, also after the plans file, where the selector is rebuilt from its type with its templates' keys and runs its own `Match` and `Build` (an item it does not match writes nothing); a selector whose template has no item to learn it, or that is not of this shape (no parameterless constructor, other settings, keys other than text, enums, numbers and types), leaves the plan not reusable with a reason that names the selector.

*Precedent: MAUI's `DataTemplateSelector` and WinUI's `DataTemplateSelector` call the app's selector at run time and map the template it returns to one built once; Avalonia's `ContentPresenter.FindDataTemplate`.*

## Rooted styles

### ENGINE-158: Bound box values on controls are inline styles

- **Given** controls written by their own writer (a `Button`, a `CheckBox`, a `TextBox`, a `Slider`, a `ProgressBar`, a `DatePicker`) with a bound `Width`, `Height`, `Margin`, `Opacity` or single transform, and a bound `Foreground` or `FontSize` on a button whose content is text
- **When** the page is compiled
- **Then** the plan is reusable and each render writes the model's value in the control's element's inline style, the same HTML (classes included) as a page compiled with that model, also after the plans file; given a bound `Foreground` on a button whose content is a control (whose text writes its own color), the plan is not reusable and its failure names `Button.Foreground`.

*Precedent: containers, text and icons (ENGINE-32, 36, 37), now through one shared root writer.*

### ENGINE-159: Bound frames on controls are inline styles

- **Given** a bound `Background`, `Padding` or `CornerRadius` on a control whose element is its frame (a `Button`, a `ToggleButton`, a `TextBox`, a `ComboBox`, except a `ComboBox`'s `Padding`, from which its height is computed)
- **When** the page is compiled
- **Then** the plan is reusable and each render writes the model's value in the element's inline style (`background`, `padding` and `border-radius` in px), the same HTML as a page compiled with that model, also after the plans file; given a bound `Padding` on a control whose element is not its frame (a `CheckBox`, whose padding Avalonia puts between its box and its text), the plan is not reusable and its failure names `CheckBox.Padding`.

### ENGINE-1003: Bound box values reach every control's element, whatever writes it

*Precedent: Avalonia lays every control out by its own `Width`, `Height`, `Margin`, limits and `Opacity` (`Layoutable.MeasureCore`, Avalonia 12.2.1 `src/Avalonia.Base/Layout/Layoutable.cs:560-612`), whichever template draws it. The writers of ENGINE-158 wrote the bound ones through one shared root writer, which 34 of the 76 writers did not call (a list box, a pips pager, a split view, a menu, a layout transform control, a line, a path, a polygon among them), so a bound margin or width was dropped: 244 of the conformance matrix's bound cases failed, against none with the same values set locally. The tree writer now opens every control's write, marks where its element starts, and writes the bound values into the first element's style when the writer did not.*

- **Given** a `ListBox`, a `PipsPager`, a `SplitView`, a `Menu`, a `LayoutTransformControl`, a `TabControl`, a `Line`, a `Path` and a `Polygon`, each with a `Margin` and an `Opacity` bound to the model
- **When** the page is compiled with one model and rendered with another
- **Then** the plan is reusable and each render writes the model's margin and opacity in each control's element's inline style, the same HTML as a page compiled with that model, also after the plans file.

### ENGINE-509: Bound fills of box shapes are inline backgrounds

- **Given** an `Ellipse` and a `Rectangle` with a stroke whose `Fill` is bound to a color text of the model, and an `ItemsControl` whose item template holds an 8 px `Ellipse` whose `Fill` is bound to its row's color text beside the row's label
- **When** the page is compiled with one model and rendered with another
- **Then** the plan is reusable and each render writes the model's color as the shape's inline `background`, its class without one, the same HTML as a page compiled with that model, also after the plans file, as a bound `Border.Background` is written (ENGINE-159); given a bound `Fill` on an `Ellipse` inside a `Canvas`, which is drawn as SVG, whose model gives a gradient at an angle across the shape's box, the plan is reusable and writes the gradient on the shape's bounds in user space, from 0,0 to 8,8 (MEDIA-283; it was a limit, [#117](https://github.com/singularengine/aioros/issues/117)); a solid one is followed as MEDIA-53 states.

*Precedent: `docs/controls.md` draws an `Ellipse` as a CSS box with `border-radius:50%` and a `Rectangle` as a box whose fill is its background, so a bound fill is that box's bound background.*

## Plan reach


### ENGINE-575: A bound border brush is an inline border color

*Precedent: ENGINE-159 writes a bound `Border.Background` inline; a colored left border is how a calendar marks its events (the lab's Calendar, whose page left the plan with `Border.BorderBrush is bound, and the plan does not follow it`).*

- **Given** a `Border` whose `BorderBrush` is bound to a color text of the model with a 3 px left edge, and an `ItemsControl` whose item template holds such a border bound to its row's color, beside its label
- **When** the page is compiled with one model and rendered with another
- **Then** the plan is reusable and each render writes the model's color as the border's inline `border-color`, its class keeping the edge's width and style, the same HTML as a page compiled with that model, also after the plans file.
### ENGINE-160: Hidden controls are not checked

- **Given** a control hidden by a constant `IsVisible="False"` (or `{a:OnPlatform Default=True, Web=False}` on the web) whose own properties are bound in a way no plan follows (a bound `MaxWidth`)
- **When** the page is planned
- **Then** the plan is reusable and writes nothing for it, as Avalonia's render writes nothing for it; the same control visible still fails the plan naming that property, and a control hidden at compile by a style its bound class turns on (`Classes.gone="{Binding !Show}"`) is still written for the models that show it.

### ENGINE-161: Presenters show their controls bound values

- **Given** a templated control whose template's presenter shows one of the control's properties (`{TemplateBinding Header}`, `{Binding Icon, RelativeSource={RelativeSource TemplatedParent}}`, as Ursa's `NavMenuItem` shows the header and icon the menu's `HeaderBinding` and `IconBinding` bind) with a data template, and the page binds that property to a model path
- **When** the page is planned
- **Then** the plan is reusable and writes the presenter and what its template builds in the scope of that value, and nothing of the template's content when the value is null, byte for byte as Avalonia's render of models with another value and with none; the same property bound to a value that is null in the compiled model fails the plan, since no look can be learned from it.

### ENGINE-163: Multi bindings of constant templated properties are written as rendered

- **Given** a control template whose part is bound with a `MultiBinding` of `{Binding X, RelativeSource={RelativeSource TemplatedParent}}` children, one through a converter (as Ursa's `Badge` shows its badge when `Header` is set or `Dot` is true), on templated controls the page places with constant properties
- **When** the page is planned
- **Then** the plan is reusable and writes each control as Avalonia renders it (the badge of a control with a header shown, the one of a control with neither hidden).

### ENGINE-165: Items that are constants are written as rendered

- **Given** a list whose items are constants of the page (an `x:Static` list of texts or of values such as numbers or colors, set in the XAML, as the palette Semi's `ColorView` template lists), whose item template binds a tip through a converter to the item (`ToolTip.Tip="{Binding Converter=...}"`, as Semi's palette names each color with `ColorToDisplayNameConverter`)
- **When** the page is planned
- **Then** the plan is reusable and writes each item and its tip as Avalonia renders them, since the bindings read constants and no model; the same template over a list bound to the model is planned as a repeat.

### ENGINE-480: Content written in the XAML is a constant of its template

- **Given** a page whose `DataTemplate` for `Notification` binds `Title` and `Message`, shown by a `ContentControl` and a `NotificationCard` whose content is a `Notification` written in the XAML (Gallery's `/controls/navigation`), beside a text bound to the model; and the same template shown by a `ContentControl` whose content is bound to a model's `Notification`
- **When** the pages are planned
- **Then** the first plan is reusable and writes each control as Avalonia renders it for every model, the template's texts written as the constants they are, since the presenter's content is the control's and the control's is set in the XAML, as items of a constant list are (ENGINE-165), where it failed with `TextBlock.Text: the data context is not the current scope`; the bound content is still read from each model (the plan writes another model's title).

### ENGINE-481: Menu items share their sub-menu's columns in the plan

- **Given** a sub-menu whose items lay their gesture and chevron out in the theme's shared size columns (`New`, `Open recent` with sub-items, `Settings` with `InputGesture="Ctrl+OemComma"`)
- **When** the page is compiled, as Avalonia renders it and as a plan
- **Then** the plan is kept, both writing every item with the columns its widest item sets (`New` with the room of `Settings`' gesture): a probed surface is laid out again after its window's layout pass, on whose `LayoutUpdated` a grid's shared size group settles, so the first compile no longer reads `New` before the group has grown (Gallery's `/controls/navigation` failed its plan on it)

### ENGINE-482: A multiple selection not bound is the page's own state

- **Given** a `ListBox` with `SelectionMode="Multiple"` none of whose selection properties is bound (`Read` and `Share` selected in the XAML), of items no two of which are equal
- **When** the page is planned, and a post carries its boxes as the browser does (`1`; `0,1,2`; none checked, so no field)
- **Then** its selection is read from the page's own state, a `choice-indexes` field over a local path holding its indexes as text (`0,2`), outside the guarantee, so the page's verification proves it over its domain (each index alone, all, none: `0`, `1`, `2`, `0,1,2`, nothing); the plan binds the post as the engine's binder does (the selection cleared, then each posted index within the list selected) and writes what the engine renders for it

### ENGINE-483: The app's converters wait for the engine

- **Given** a page whose plan runs one of the app's converters (`Text="{Binding Name, Converter={x:Static m:Shouting.Loud}}"`), a converter being the app's code, which may create Avalonia objects (a brush) and so claim Avalonia's thread for the request's
- **When** the plan writes it while the engine has not started (`PlanConverters.RunWhen` answers false; a web host holds them until `AvaloniaHost.Started`)
- **Then** the slot misses (`PlanMissException`), so the engine answers the request and its thread takes Avalonia's dispatcher; once the engine has started, the plan runs the converter (`GRACE`)

### ENGINE-487: Plans that run the app's converters start the engine with the host

- **Given** a production host whose plans file the host reads at startup, one host's plans running one of the app's converters (`Text="{Binding Name, Converter={x:Static m:Shouting.Loud}}"`), which the plan holds until the engine has started (ENGINE-483), and another host's plans running none (`Text="{Binding Name}"`)
- **When** each host has read its plans (`PlanSlotResolver.RunsConverters`) and begins its engine's start (`ConverterEngineStart.BeginAsync`), with no request yet
- **Then** the first host's engine is started once, in the background, so the first visitor of a page with a converter finds it started or starting instead of paying its cold start; the second host's engine is not started (no start), so an app whose plans need no converter still never loads Avalonia; a start that fails is logged (`ConverterEngineStartFailed`) and left to the request that needs the engine, which reports it

### ENGINE-488: The engine renders a page that runs the app's converters once it has started with the host

- **Given** one plans file with a page whose plan runs no converter (`/plain`, `Text="{Binding Name}"`) before a page whose plan runs one (`/shout`, `Text="{Binding Name, Converter={x:Static m:Shouting.Loud}}"`), and a page with route parameters that runs one (`/shout/{id}`), read by a host whose engine starts on demand
- **When** the host begins its engine's start (ENGINE-487) with a render of the first page its plans name as running a converter (`PlannedPage.RunsConverters`, `ConverterEngineStart.FirstConverting`), and once with a render that fails
- **Then** the page chosen is `/shout` (`/plain` runs none, a route with parameters has no request to render), it is rendered once, after the engine has started and as background work (`BackgroundWork.IsRunning`), its models loaded and rendered on the engine as a request's are when the plan misses (`ConverterEngineStart.RenderAsync`, `ConverterPageRendered`) also when the page declares a title, which its load reports beside the models, so the first post that leaves the plan no longer pays the first render of a page in Avalonia; a render that fails is logged (`ConverterPageRenderFailed`) and nothing is thrown, a request still being answered as before

### ENGINE-484: A tab's selection line is placed as Avalonia lays the tab out

- **Given** a Fluent `TabControl` whose tabs the page's writer reaches before Avalonia has arranged them (a page compiled in a window not yet shown, whose layout pass skips it)
- **When** the page is planned
- **Then** the selected tab's line (`PART_SelectedPipe`) is written inset by the tab's padding as Avalonia lays it out (`left:12px;right:12px;bottom:2px;height:2px`), the tab measured and arranged at its own size first when it is not, not at the tab's edges (`left:0px;right:0px`) as an unarranged tab reads; the engine's render after a post, whose tabs are laid out, then writes the same class, so Gallery's `/controls/items` verification agrees

### ENGINE-485: Rows a control's template realizes during a post are no prompt

- **Given** a page with a `DataGrid` whose rows its template realizes only once laid out, and a check box
- **When** the engine answers a post of the check box
- **Then** the answer writes the grid with its rows and opens no prompt: a prompt is a control the post added to a panel of the page the app wrote, not to a panel a template built (the grid's `DataGridRowsPresenter`, whose rows appeared as two open `<dialog class="prompt">` after every post of Gallery's `/controls/items`)

### ENGINE-578: A control added to a layer the pointer passes through is no prompt

- **Given** a page whose command adds a box to a panel that is not hit-testable (`IsHitTestVisible="False"`, the fly layer an add-to-basket animation draws its thumbnail on, Catalog's), and the same page with a hit-testable panel
- **When** the engine answers a press of the command
- **Then** the first answer opens no prompt, so the page is not kept for it and the next post (a price filter) is not refused as stale, which reloaded the page and lost its search; the second still opens one, since a prompt is a control the visitor can answer.

### ENGINE-486: A menu item's command is the plan's, and an item without one is named

- **Given** a menu item with a command and a text parameter (`Open`, `notes`), one with a number parameter (an `x:Int32`, which the plan carries with its type, ENGINE-781), and one whose parameter the plans file cannot hold (an enum given with `x:Static`)
- **When** the page is planned, and a post presses each
- **Then** the menu item's press is described as a button's (`command` over its command and parameter), so the plan runs it (`Rendered`, the model's `Opened` is `notes`) and refuses nothing, and runs the number item's command (`Saved` is 1); the enum item's press is refused with its name, `a button it holds no command of: <its value>`, which `PostAnswers` records as `undescribed-button` (SSR-480) instead of the unnamed `declined`

### ENGINE-178: Templates reading their own constants are written as rendered

- **Given** a `ColorView` the page sets constant properties on (`Color="#0D6EFD"`), whose template binds parts to its own properties through `$templatedParent` (`HsvColor`), parts to other parts' properties its code sets (`Minimum="{Binding #Component1Slider.Minimum}"`, `Height="{Binding #AlphaComponentNumericUpDown.Bounds.Height}"`), visibilities to `MultiBinding`s of `TemplateBinding`s, and palette items whose brush binds its color to its item
- **When** the page is planned
- **Then** the plan is reusable and writes the view byte for byte as Avalonia renders it, since every one of those bindings reads constants of the page and no model.

### ENGINE-179: Style bindings to constant elements are constants

- **Given** a templated control whose properties a page style sets to bindings of named elements that hold constants of the page (`<Setter Property="IsAlphaVisible" Value="{Binding #alpha.IsChecked}" />` for a `ColorView`, as Semi's color picker page drives its views from check boxes), read by its template's `MultiBinding`s of `TemplateBinding`s
- **When** the page is planned
- **Then** the plan is reusable and writes the control byte for byte as Avalonia renders it; the same setter bound to an element whose own value reads the model still fails the plan.

### ENGINE-552: A style's setter bound to the model is followed by the plan

*Precedent: a style's setter binding binds every control the style matches to that control's data context, as a local binding would (Avalonia's `Setter` instantiates the binding per target, WPF's `Setter.Value` the same), so the plan reads it as it reads a local binding.*

- **Given** a page style whose setters bind a `TextBlock`'s `Text` (`<Setter Property="Text" Value="{Binding Name}" />`), `Foreground` and `Width` to members of the page's model, and a `Border`'s `IsVisible` (`{Binding Shown}`), compiled once with the border shown and once with it hidden, and a style whose setter binds a `Button`'s `Tag`, which no slot carries
- **When** each page is compiled and its plan, and the plan read back from a plans file, render models with other names, colors, widths and visibility
- **Then** the first pages are planned and write for every model what Avalonia's render writes: that model's name, color and width, and the border shown or left out whichever way it was compiled; the `Tag` page is not planned, its failure naming the property (`Button.Tag is bound, and the plan does not follow it`); a style's setter the plan follows (`Canvas.Left`, MEDIA-27), reads per level (ITEMS-80) or binds a constant element (ENGINE-179) still plans.

## Learned plan

### ENGINE-162: Geometries from converters are learned per value

- **Given** controls in a list's item template whose `Geometry` property is bound through a converter (`PathIcon.Data="{Binding Name, Converter=...}"`, as Ursa's demo turns each menu item's name into a `StreamGeometry`, which no plan slot can write)
- **When** the page is planned
- **Then** the plan is reusable and writes the control once for each distinct value of the binding's source the compiled page holds, as Avalonia renders the geometry the converter gave it, and each render writes the case of its item's value, byte for byte as Avalonia's render of models that reorder and repeat those values; a value the compiled page did not hold throws a `PlanMissException` naming it, from the plan and from the plan read back from a plans file.

### ENGINE-164: Theme variant scopes are written for each variant

- **Given** a `ThemeVariantScope` whose `RequestedThemeVariant` is bound to a model's `ThemeVariant?` (as Semi's demo previews its controls in a variant picked from a list)
- **When** the page is planned
- **Then** the plan is reusable and writes the scope once for each variant the app can show (none, `Default`, `Light`, `Dark`, and every variant a theme dictionary of the application's styles and resources is keyed by, such as Semi's `Aquatic`), as Avalonia renders each, picking the model's variant by its key on each render, byte for byte as Avalonia's render; a variant the app does not declare throws a `PlanMissException`.

### ENGINE-308: Plain values bound through converters are planned

- **Given** controls whose plain values (a flag, a text, a number, an enum, edges, corners) are bound through converters the plans file can rebuild, on properties the plan never converted before (a check box's `IsChecked` bound to an enum, a border's `CornerRadius` bound to a flag)
- **When** the page is planned (decision "Deterministic plan coverage")
- **Then** the plan is reusable and writes them byte for byte as Avalonia renders models it was not compiled with, also read back from a plans file, and a post of the check box through the plan writes the converter's `ConvertBack` of its value to the bound enum, as the engine does; a value whose writing depends on measuring it (a geometry, ENGINE-162) is not run this way.

## Library control

### ENGINE-175: Own values shown by code are learned

- **Given** a templated control of a library (not Avalonia's, with no writer of its own, written through its template) whose own properties are bound to model paths and shown only by its code (a `double` its code turns into a text, as Ursa's `Rating.Value` sets its stars and `TimeBox.Time` its fields; a list of texts, as `TagInput.Tags`; a title its template shows as a text is learned as well, since its code may read it too), or a property it inherits from Avalonia that a part of its template reads in a `MultiBinding` (`Tag`, as Ursa's `Badge` shows its badge when `Header` is set)
- **When** the page is planned
- **Then** the plan is reusable and writes the control as Avalonia renders it, learned by the values the compiled model holds (a list by its items), byte for byte as Avalonia's render of the same values; a render with another value throws a `PlanMissException` naming it, so the engine renders it; the same property bound to a value with no key (a model object) still fails the plan naming the property.

### ENGINE-176: Template bound values without keys are slots

- **Given** a templated control of a library whose template shows, through a `TemplateBinding`, a property it inherits from Avalonia (`IsTabStop` as a part's `IsVisible`) or one of its own whose value has no key (a list of model objects as an items control's `ItemsSource`, as the demo's `AnchorScrollViewer` lists its `AnchorItems`), both bound to the model
- **When** the page is planned
- **Then** the plan writes that visibility as a condition and that list as a repeat of the model's path, with no case learned: renders of models with other lists and the flag set or not are byte for byte Avalonia's.

### ENGINE-177: Library lists are learned with their items

- **Given** a library's list control (an `ItemsControl` of its own) whose items are bound to a list of texts and whose own property, bound to the model, changes each item's look in its code (the chosen item opaque, the others half transparent, as Ursa's `SelectionList` marks its selected item)
- **When** the page is planned
- **Then** the plan is reusable and writes every item as Avalonia renders it, learned with the list's items and that property, byte for byte as Avalonia's render of the same values, and a render with other items throws a `PlanMissException`; the same list with no other bound property is still planned as a repeat, writing lists it never saw as Avalonia does.

### ENGINE-180: Template bound brushes in lists are inline styles

- **Given** templated controls of a library in a bound list's item template (as Semi's palette lists its `ColorItemControl`s) whose `Background`, `Foreground` and title are bound to the item and shown by their template's parts through `TemplateBinding`s (a border's background, a text's color and text)
- **When** the page is planned
- **Then** the plan is reusable and writes each item's background and text color as inline styles and its title as text, from the item's values, byte for byte as Avalonia's render of lists with other colors and titles; a control whose template leaves a text to inherit the bound color (an items control's default texts) fails the plan naming that color, since the inherited text would keep the compiled model's.

### ENGINE-181: Keyed indexer bindings are refused

- **Given** a binding through an indexer that is not an integer index of a list (a compiled `{Binding Lookup[red].Name}` on a `Dictionary<string, T>`)
- **When** the page is planned
- **Then** the plan fails naming the binding and its indexer; the page is rendered by the engine.

### ENGINE-212: Bound library flags are planned for every value

- **Given** a library's panel (not a templated control, whose own properties are learned by value, ENGINE-175, nor a control such as an overlay whose flag opens something, which is not toggled while the page is written) with a `bool` styled property of its own that sets a pseudo-class (`Flagged.IsInvalid` setting `:invalid`, as Aioros.Cosmo's `Field.IsInvalid`), bound to the model, and a style that colors its texts under that pseudo-class
- **When** the page is planned and rendered for both values
- **Then** the plan is reusable and writes the control once per value (false and true), each as Avalonia renders it, choosing the model's at render time, as a bound enum or class is, instead of failing on a binding the plan does not follow.

### ENGINE-217: Item states by position are planned

- **Given** a library `ItemsControl` whose `PrepareContainerForItemOverride` marks its first container (as Aioros.Cosmo's `c:Breadcrumb` sets `IsFirst`, which hides the separator its container's template shows before the item) and an `ItemsControl` whose style makes its last item's text bold (`ContentPresenter:nth-last-child(1)`), both bound to the model's list
- **When** the page is compiled from a list of three items and rendered for lists of one, two, three and five
- **Then**
  - The plan is reusable and each render, also after the plans file, writes what Avalonia's render writes: the separator before every item but the first, the last item's text bold, a single item first and last at once.
  - The plan learns the item's body at each position (first, middle, last, only) from stand-in lists of the traced item when the list is a library's or a `:nth-` style is in its scope, and repeats one body when the four are the same.

*Precedent: CSS `:first-child`, `:last-child` and `:only-child`, and the plan's variants learned per value (`ChoiceNode`), here per position as Avalonia's render shows them.*

### ENGINE-268: Values a library writes back are learned as a fresh model holds them

- **Given** a library's templated control (`Defaulted`, shaped as Aioros.Cosmo's `c:Command`, which selects its first item while it is written) whose own `Choice` is bound two way to the model's `Choice` and whose code writes its default (`first`) into it on its first render when it is null, so that the model the page is compiled with holds `first` once the page is written
- **When** the page is planned for a model whose `Choice` is null
- **Then**
  - The plan is reusable and learned by the value the model held before the render as well as by the one the render wrote back: a fresh model (null) and a model holding `first` both render from the plan, byte for byte as Avalonia renders them (both show `first`), while a model holding `second` is a `PlanMissException`; the values are read from the page's models before they are bound, and the precompilation loads the page's models anew for each theme it compiles, so neither theme depends on the models another compile wrote into.
  - Avalonia's engine runs the library's code on every request; the plan must answer what a fresh request's render answers.

## Library command

### ENGINE-191: Library commands are learned by their state

- **Given** a templated control of a library (not Avalonia's, with no writer of its own) whose own command property is bound to a model command that its code runs itself (`ConfirmCommand`, as Ursa's `PopConfirm.ConfirmCommand` and `PathPicker.Command` are run on a confirmation or a picked file) and whose look may follow whether that command can run
- **When** the page is compiled
- **Then** the plan is reusable and learns the control by its command's state: each render with a command set that can run, as the compiled model's, writes the control as Avalonia renders it, and a render whose command is missing or cannot run with the control's parameter (a `<Name>Parameter` property, unset, a text or bound to a model path) is a plan miss (`PlanMissException`) served by the engine
- **When** the parameter bound to something the plan cannot follow (`ConfirmCommandParameter="{Binding $self.Tag}"`, as Ursa's `Pagination.CommandParameter` reads its own `CurrentPage`)
- **Then** the plan is not reusable and the reason names the parameter.

*Precedent: Avalonia's `ICommandSource` controls, whose look follows `CanExecute` (ENGINE-28's enabled states), and ENGINE-121, which writes a control that runs its own code as rendered.*

### ENGINE-192: Library commands post through the engine

- **Given** the control of ENGINE-191, holding a button of the page (`<m:Confirm><Button Content="Save" /></m:Confirm>`, as `PopConfirm` holds the button that opens it) or of its template
- **When** the page is compiled and that button is posted
- **Then** no field of the control is described to the plan, so the post goes through the Avalonia engine, which clicks the button and lets the control run the model's command with its parameter, as Avalonia does on the desktop (the plan cannot run a control's code); the fields outside the control are described as before.

## Slot writer

### ENGINE-182: A bound value is written by the library writer per render

- **Given** a page with a library control written by a slot writer (`IWrittenBySlot`) whose value property is bound to a list of the view model
- **When** the page is planned
- **Then** the control is written as its box (a `<div>` with its layout class and its accessible name) around a writer node that reads the binding's path, the plan has no failure, and rendering the plan for a model with other data writes the writer's output for that data, the same bytes the engine writes for that model.
- **Given** the same kind of control whose type also draws itself on the desktop (it overrides `Render`, as Pictor's charts do), its value bound to a list of the view model (the lab's Cpanel, whose CPU chart took its page off the plan on every new sample)
- **When** the page is planned and rendered for a model with data the compiled model did not hold
- **Then** it is written by the same writer node, never learned by the values the compiled model held as a self-drawn control's drawing is, so the render with new data is written from the plan with the writer's output for that data.

### ENGINE-183: An unbound value is a literal like the engines

- **Given** the same control with its value set in the XAML (no binding)
- **When** the page is planned
- **Then** the writer's output for that value is a literal of the plan, identical to the engine's render, and no writer node is added.

### ENGINE-184: Unfollowed bindings fail the plan

- **Given** the same control with its value bound through a path the plan cannot follow (a dictionary's key), or with another of its properties bound (one the writer does not read)
- **When** the page is planned
- **Then** the plan fails with a reason naming the binding, and the page is served by the engine.

### ENGINE-193: Bound parts of children are followed by the plan

- **Given** a library control written by a slot renderer (`ISlotRenderer`, declared with `WrittenSlot.Rendered<T>`) whose value property is bound to a list and that declares reads (`SlotPart.Read`) of a property of a child it holds in a styled property (a line's `Stroke` in an Avalonia list, bound to the model) and of a child set in the XAML (not bound)
- **When** the page is planned
- **Then** the plan has no failure, its writer node reads the value's path and the bound child's path, and rendering the plan for a model with other data and another bound value writes the renderer's output for those values, where the renderer finds the bound read under its key (`SlotOutput.TryRead`) and no read under the unbound one's, the same bytes the engine writes for that model, also after the plan is saved and read back.

*Precedent: Recharts' chart reading its children's props (`findAllByType` over a chart's children in `generateCategoricalChart`); React's and Lit's components receiving each bound prop as its own hole.*

### ENGINE-194: The engine hands the renderer the bound parts

- **Given** the page of ENGINE-193 with another property of the control bound that the renderer does not declare, so the plan fails
- **When** the page is rendered by the engine for a model
- **Then** the renderer finds the bound child's value under its key, as the engine's binding holds it for that model, and writes the same bytes the plan writes for that model in ENGINE-193.

### ENGINE-195: Parts the plan cannot follow fail it

- **Given** the control of ENGINE-193 with a declared read bound through a path the plan cannot follow (a dictionary's key), or with its value set in the XAML while a declared read is bound, or with a part naming a property its target does not have
- **When** the page is planned
- **Then** the plan fails with a reason that names the control's or the child's property, and the page is served by the engine.

### ENGINE-196: A posted field is written back and rendered

- **Given** a slot renderer that declares a number field (`SlotPart.Number`, with a minimum and a maximum) on a child's property bound two-way to the model and writes it as a range input (`SlotOutput.WriteField`)
- **When** the page is planned
- **Then** the input is written with ` name="f{id}" data-change` (the field's id numbered among the page's fields, and the attribute that makes the framework script post the form when it changes, LiveView's `phx-change`), the plan describes the field, and a post that names the field's token in `_chg` with a new value, through the plan and through the engine, writes that number into the model, so the page rendered after the post shows the renderer's output for the new value.

*Precedent: ASP.NET Web Forms' `IPostBackDataHandler`, a control declaring the posted fields it loads; LiveView's `phx-change`.*

### ENGINE-197: Posted fields outside their numbers are kept or clamped

- **Given** the field of ENGINE-196
- **When** a post names a value that is not a number, a number outside the field's range, or no value for the field, then, through the plan and through the engine alike, a value that is not a number and a missing value leave the model as it was and a number outside the range is clamped to it; given a renderer that writes a field under a key its control did not declare as a field, when the page is compiled
- **Then** compiling throws an error naming the key.

### ENGINE-198: A posted command runs with its item

- **Given** a slot renderer that declares a command (`SlotPart.Command`) on the control's command property, bound to a command of the model, and writes one submit button per item with the item's index as its parameter (`SlotOutput.WriteCommand`)
- **When** the page is planned
- **Then** each button is written with ` type="submit" name="_btn" value="{id}|{index}"`, the plan describes each as a command field, and a post of one item's button, through the plan and through the engine, runs the model's command once with that item's index (as text, as a XAML literal parameter is), and the page rendered after the post shows what the command changed.

*Precedent: ASP.NET Web Forms' `IPostBackEventHandler` and `GetPostBackEventReference` (a control's markup posting back an event argument, as a grid's `Select$3`).*

### ENGINE-199: Commands posted without their button run nothing

- **Given** the buttons of ENGINE-198
- **When** a post names a button's token with a parameter no button of the render was written with, or a button token the render does not write (buttons are numbered apart from fields since ENGINE-210, so a field's token names no button)
- **Then** the post is refused as a conflict and no command runs, through the plan and through the engine alike.

### ENGINE-200: A choice field is one name over its options

- **Given** a slot renderer that declares a choice field (`SlotPart.Choice`) on a child's text property bound two-way to the model and writes it as two radio inputs and a submit button (`SlotOutput.WriteFieldOption` on each)
- **When** the page is planned
- **Then** Avalonia's render and the plan agree (also once saved and read back), every option is written with the same ` name="f{id}"`, its own ` value` and ` data-change`, the field takes one id (the next field is numbered after it), and the plan describes one `choice` field on the bound path with the values of its options
- **When** a post names one option's value with `_chg`, through the plan and through the engine alike
- **Then** the bound property takes that value and the page rendered after the post marks that option.

*Precedent: HTML's radio group (one name, a value per input) and a submit button's name and value (the button posts its own value, as Web Forms' `RadioButtonList` and a set of buttons choosing one value do); LiveView's `phx-change`.*

### ENGINE-201: Choices take only their options

- **Given** the choice of ENGINE-200
- **When** a post names a value that no option was written with, or no value for the choice, then, through the plan and through the engine alike, the property keeps its value; given the same choice bound one way, when the page is planned
- **Then** the choice is written undescribed, so the plan does not bind its posts and leaves them to the engine.

### ENGINE-202: A composite field moves its members together

- **Given** a slot renderer that declares two number fields on a child's properties bound two-way (`from` and `to`) and a composite field over them (`SlotPart.Composite("slide", "from", "to")`), writes the composite as one range input (`SlotOutput.WriteField`) and decodes a posted slide (`ISlotRenderer.Decode`) into the new start and the start plus the current span
- **When** the page is planned
- **Then** the plan describes the composite with both members' fields
- **When** a post names a new slide with `_chg`, through the plan and through the engine alike
- **Then** both bound properties move by the same amount and the page rendered after the post shows the new window.

*Precedent: WPF's and Avalonia's `IMultiValueConverter.ConvertBack` (one target value split back into several sources).*

### ENGINE-203: Composites refused or out of range are kept or clamped

- **Given** the composite of ENGINE-202
- **When** a post names a slide the decoder refuses (not a number), then, through the plan and through the engine alike, both properties keep their values, and when the decoded end falls outside its field's range
- **Then** it is clamped as the field's own post would be
- **When** a composite naming a key that is not a number or text field the control declares, when the page is compiled
- **Then** compiling fails with an error naming the composite
- **When** a composite whose member is bound one way, when the page is planned
- **Then** the composite is written undescribed and its posts are left to the engine.

### ENGINE-204: A button the bound post writes runs

Given a slot renderer whose buttons depend on a field the post carries (one command button per item from the window's start, numbered after the start's field), when a post moves the start and presses a button that only the render of the bound post writes (the page the browser showed), not the render before binding, then, through the plan and through the engine alike, the button's command runs with its item and the post is answered.

*Precedent: ASP.NET Web Forms, which loads the posted data into its controls before it raises a postback event and checks the event against the controls as loaded (`RaisePostBackEvent` after `LoadPostData`).*

### ENGINE-205: A button no render writes is a conflict after binding

Given the page of ENGINE-204, when a post moves the start and names a button token with a parameter that neither the render before binding nor the render of the bound post writes, then, through the plan and through the engine alike, the post is refused as a conflict and no command runs; a view that holds no slot renderer still refuses a button that is not on the page before anything is bound (ENGINE-52).

### ENGINE-206: A refused post leaves the bound fields as they were

Given the page of ENGINE-204 over models that outlive the request, when a post moves the start and names a button that neither the render before binding nor the render of the bound post writes, then, through the plan and through the engine alike, the post is refused as a conflict and the start keeps the value it had before the post: only the slot renderer's fields are bound to look for the button in the render of the bound post, and they are put back when it is not there, before any other field is bound.

*Precedent: a database transaction rolled back when a check fails after the first writes; ASP.NET Web Forms checks the event target against the controls as loaded (ENGINE-204).*

### ENGINE-208: A number field is clamped to its propertys type

- **Given** a slot renderer that declares a number field over a `byte` property with a range wider than a byte (0 to `int.MaxValue`), bound two-way to the model
- **When** a post names `300` for it, through the plan and through the engine alike
- **Then** the property takes `255`, clamped to its type as well as to the declared range, and the post is answered instead of failing with an overflow.

### ENGINE-209: A stale composite beside the changed field is not decoded

Given the composite of ENGINE-202 over a window from 1 to 3, when a post's `_chg` names the start's own field (`f0=3`) and carries the composite's value as the page last wrote it (`f1=1`, stale beside the changed field), then, through the plan and through the engine alike, the composite is not decoded: the start takes 3 and the end keeps 3; a composite is decoded only when `_chg` names it or the post names no changed field (ENGINE-202).

*Precedent: LiveView's `phx-change`, whose `_target` names the input that changed, which handlers read to apply only that input.*

### ENGINE-210: Buttons are numbered apart from fields

- **Given** a slot renderer that writes one command button per item from its window's start (three buttons from `0`, one from `2`) followed by a text box bound to the model
- **When** the page is rendered from either start, then, through the plan and through the engine alike, the buttons are numbered apart from the fields (`_btn` values `0|…`, `1|…` in the buttons' own sequence) and the text box keeps the same name (its structural id, ENGINE-465) whatever the number of buttons; and when a post moves the start to `2`, renames the text box and presses the button that only the bound render writes (`0|2`)
- **Then** the button's command runs with `2` and the text box's value is bound, while a button not on the page with that parameter is still a conflict checked before anything stays bound (ENGINE-205 to 207).

*Precedent: ASP.NET Web Forms, whose postback event target is named apart from the posted data (`__EVENTTARGET` beside the inputs' names); LiveView, whose events (`phx-click` with `phx-value-*`) are named apart from a form's inputs.*

## State class

### ENGINE-211: Bound classes keep one state class in item templates

- **Given** an item template whose `Border` has a bound class (`Classes.on="{Binding On}"`), a `:pointerover` style for each of its looks and `a:Web.Href`, as Aioros.Cosmo's theme chips
- **When** the page is compiled
- **Then** the plan is reusable and writes, for every model, what Avalonia renders: each item's element carries the one state class of its look once, never the state classes of the other variant or the same class twice.

## Dialog post

### ENGINE-213: A dialog opened by a command that ended is a prompt

- **Given** a dialog control whose bound `IsOpen` adds a mask and a surface to a host panel of the page, and a button whose command only sets the open state and ends (no command left waiting)
- **When** the button is posted
- **Then** the answer writes the dialog as a prompt whose `_prompt` field names that button
- **When** the dialog's closing button is posted with it
- **Then** the engine replays the opening and presses the closing button, and the answer has no prompt.

### ENGINE-214: Escape and a click outside are handed to the dialog

- **Given** a dialog left open as a prompt whose surface closes it on the Escape key and whose mask closes it on a press while light dismiss is on
- **When** the prompt posts `_dismiss=escape`
- **Then** the engine replays its steps and raises Escape where Avalonia's focus is in the surface (the surface when nothing there has it), and the answer has no prompt
- **When** it posts `_dismiss=outside`
- **Then** the mask is pressed: the dialog closes, and a dialog without light dismiss stays open and is answered again as a prompt with its steps.

### ENGINE-215: A prompt is labelled and laid out by its surface

- **Given** a prompt whose surface is centered with a `MaxWidth` of 425 and holds a semibold title, a description beside it and a text box, and a second prompt whose surface announces assertively (`AutomationProperties.LiveSetting="Assertive"`) with a cancel button (`IsCancel`)
- **When** they are written
- **Then** the first `<dialog>` is `aria-labelledby` its title's element (`id="prompt1-title"`) and `aria-describedby` its description's, its mask has the class `pm`, its surface sits by its alignment (`justify-self:center;align-self:center`) within the host's box (`max-width:100%;max-height:100%`, scrolling) rather than at the offsets Avalonia rounded, and nothing in it has `autofocus` (the browser focuses its first control, as Avalonia's dialogs do, and the control Avalonia focused would take it); the second is `role="alertdialog"` with `autofocus` on its cancel button, and no part of it has a `role="alert"` of its own (SEO-43), since the dialog's role announces it.

### ENGINE-216: A notices button posts its command

- **Given** a command that shows a notice holding a button with a command (a toast's action)
- **When** it is posted
- **Then** the notice carries the step that showed it (`data-replay`)
- **When** that button is posted with it in `_prompt`
- **Then** the engine replays the step, presses the notice's button so its command runs once, and the answer does not write the replayed step's notice again.

### ENGINE-271: A notices button posts its command without the script

- **Given** a command that shows a notice holding a button with a command (a toast's action)
- **When** the answer is written
- **Then** the notice carries a hidden `_notice` field with that button's token and the step that showed it; and when the answer's form is posted as a browser without scripting posts it (every field of the page, `_notice` among them, and the pressed button), the notice's button runs its command through the replayed step (ENGINE-216), while a button of the page runs its own command with no step replayed.

## Library property

### ENGINE-218: Shown library properties are slots

- **Given** a library's templated control (`Callout`, shaped as Aioros.Cosmo's `c:Alert` and `c:Item`) whose own `object` properties `Title` and `Description` are bound to the model's texts and shown only by its template's presenters (`Content="{TemplateBinding Title}"`, visible through `{TemplateBinding Title, Converter={x:Static ObjectConverters.IsNotNull}}`)
- **When** the page is planned and rendered, also after the plans file, for other texts and for a null description
- **Then** the plan is reusable and each render writes Avalonia's, with no `PlanMissException`: the properties are slots of their bindings, as a `TemplateBinding` is a one-way read (WPF, Avalonia), kept because a second trace with another value set above each binding records the same plan; a library property its code reads (`Gauge.Level`, ENGINE-175) still records another plan and stays learned by value.

### ENGINE-219: Library properties in list items are slots

- **Given** a bound list whose item template holds library controls with their own properties bound to the item (`Callout.Title` and `Callout.Description`, and a `Portrait`, shaped as Aioros.Cosmo's `c:Avatar`, whose bound `Content` shows the item's initials in a presenter that is not its `PART_ContentPresenter`)
- **When** the page is planned and rendered for lists of other items, one of them without a description
- **Then** the plan is reusable and each item is written with its own values as Avalonia renders it, instead of failing with `Callout.Title is bound, and the plan does not follow it`.

### ENGINE-220: Library decorator values are learned

- **Given** a library's decorator (`Proportion`, shaped as Aioros.Cosmo's `c:AspectRatio`, not templated) whose own `double` property sizing its child is bound to the model
- **When** the page is planned from one value and rendered for it and for another
- **Then** the plan is reusable, writes the first as Avalonia renders it and throws `PlanMissException` for the other, which the engine then serves, as a templated control's own keyed values are learned (ENGINE-175), instead of failing with `Proportion.Value is bound, and the plan does not follow it`.

### ENGINE-435: A library value in a flyout of a list item is not learned

- **Given** a bound list whose item template holds a button whose `Flyout` holds a library decorator with its own value bound to the item (`Proportion.Value`, as ENGINE-220's), and items whose values differ (2 and 3)
- **When** the page is compiled
- **Then** the compile returns a page that is not reusable, its failure naming `Proportion.Value` (a value in a bound list's items is learned from the values its items take, ITEMS-330, but not in a flyout's content, which sits in a popup outside the item and is realized from one item only), and no `PlanMissException` escapes the compile: a verification render that throws makes the plan fail with its message.

### ENGINE-436: A library value in a list's template is learned from its items, never from the stand-in

- **Given** a bound list whose item template sets a library decorator's own value from a computed member of the item that dereferences one of its fields (`Proportion.Value="{Binding Ratio}"`, `Ratio => Name.Length`)
- **When** the page is compiled with the list empty
- **Then** the compile returns a page that is not reusable, its failure naming `Proportion.Value`: the stand-in item the empty list's template is learned from (ENGINE-19) holds no value an item takes, so the failure is never a bare `Object reference not set to an instance of an object.` nor the decorator's refusal of the stand-in's value
- **When** the page is compiled with the list holding an item (`ab`, a ratio of 2)
- **Then** the page keeps its plan, the value learned from the values its items take (ITEMS-330): an item of the same ratio (`cd`) is written from the plan, and one of another ratio (`abc`) misses (`PlanMissException`), so the engine answers it.

### ENGINE-437: Library content in a list empty at compile is a slot

- **Given** a bound list whose item template holds a library control whose bound `Content` shows the item's initials (`Portrait`, shaped as Aioros.Cosmo's `c:Avatar` and `c:Badge`)
- **When** the page is compiled with the list empty, then rendered with an item
- **Then** the plan is reusable and writes the item's initials as Avalonia renders them, as a compile with items does (ENGINE-219), instead of failing with `Portrait.Content is bound, and the plan does not follow it`.

### ENGINE-439: Library content bound through a nested member in a list empty at compile is a slot

- **Given** a bound list whose item template holds a library control whose bound `Content` reads a member of a member of the item (`Author.Initials`, as `c:Badge Content="{Binding Outcome.Label}"` in Aioros.Cosmo)
- **When** the page is compiled with the list empty, then rendered with an item
- **Then** the plan is reusable and writes the nested member's text as Avalonia renders it, as for a one-member path (ENGINE-437), instead of failing with `Portrait.Content is bound, and the plan does not follow it`: the stand-in item's members of a class type are stand-ins too, so the path reaches its text.

### ENGINE-221: Bound open flags of flyouts are planned

- **Given** a button with a flyout whose open state is a library's attached `bool` bound to the model (`Pop.IsOpen`, shaped as Aioros.Cosmo's `c:Popover.IsOpen`)
- **When** the page is planned from a closed model and rendered for a closed and an open one
- **Then** the plan is reusable and writes each as Avalonia renders it: the flyout's popover is the same in both, and carries `data-aioros-open` only while the flyout is open (SSR-198), a flyout open when the page is written being written from a presenter realized for it, as a closed one is, when its own popup has none; before, the page failed with `Button.IsOpen is bound, and the plan does not follow it`.

### ENGINE-285: Bound flags of library buttons are planned

- **Given** a library's button whose own `bool` flag only styles it (`Tab.IsActive` setting `:active`, shaped as Aioros.Cosmo's `SidebarMenuButton.IsActive`) bound to the model
- **When** the page is planned from an inactive model and rendered for an inactive and an active one
- **Then** the plan is reusable, writes what Avalonia renders for each and the two differ by the `:active` look.

### ENGINE-286: Flyouts open from the start are planned

- **Given** a button whose library open flag (`Pop.IsOpen`, which opens its flyout once the button is loaded, as Aioros.Cosmo's `c:Popover.IsOpen` does when it is set before the flyout) is bound true
- **When** the page is planned from that open model and rendered for an open and a closed one
- **Then** the plan is reusable (the closed flyout is written with the presenter it was open in, which keeps its content, as an open one is) and only the open one carries `data-aioros-open`.

### ENGINE-288: Controls hidden in the first item are planned as they show

- **Given** a list whose item template shows a text for assigned items and a 152 px select for the others (`IsVisible` bound both ways, as Aioros.Cosmo's dashboard-01 reviewer cell)
- **When** the page is planned from a model whose first item hides the select and rendered for one whose items all show it
- **Then** the plan is reusable and writes what Avalonia renders for both: a control its compiled item hides is written shown and laid out, so its look (its 32 px height) is the one it has when it shows.

### ENGINE-292: Paths stroked with the foreground of a learned library control are planned

- **Given** a library control whose bound status styles its foreground (`Phase.Status`, an enum, setting `:running`, shaped as Aioros.Cosmo's `TraceLine.Status` bound to a streamed turn) holding in its icon a path whose stroke is bound to that foreground (`Stroke="{Binding $parent[m:Phase].Foreground}"`)
- **When** the page is compiled with the status `Done`
- **Then** the page compiles to a plan, and each status writes the path stroked in the foreground Avalonia gives the control for it (`#0a0a0a`, then `#737373`), also from the plans file.

### ENGINE-293: Paths stroked with the foreground of a button enabled by the model are planned

- **Given** a button enabled by the model (`IsEnabled="{Binding Idle}"` and a bound command, as Aioros.Cosmo's code block's Replay while a stream plays) holding an icon whose stroke is bound to the button's foreground (`$parent[Button].Foreground`)
- **When** the page is compiled idle
- **Then** the page compiles to a plan, and an idle and a busy turn each write the button and its icon as Avalonia renders them, the two differing by the disabled look, also from the plans file.

### ENGINE-294: Paths stroked with the foreground of a line shown by the model are planned

- **Given** a library line shown by the model (`IsVisible="{Binding Asked}"`) whose bound status styles its foreground, holding an icon stroked with that foreground
- **When** the page is compiled with the line hidden
- **Then** the page compiles to a plan, and a hidden, a shown and a shown running turn each write what Avalonia renders, the running line's icon stroked `#737373`, also from the plans file.

### ENGINE-295: Paths stroked with the foreground of a line with bound text are planned

- **Given** an `Expander` whose header is a library line (the app's content its template presents, so its templated parent is the expander) with a bound text and a bound status styling its foreground, holding an icon stroked with that foreground (as Aioros.Cosmo's reasoning row)
- **When** the page is compiled with `Thinking`
- **Then** the page compiles to a plan, the line's text is a slot, and a running turn titled `Thought` is written from the plan as Avalonia renders it, also from the plans file.

### ENGINE-438: Paths stroked with the foreground of a line in a list item are planned

- **Given** a bound list whose item template holds a library line with a constant status (`Running`) shown by the item (`IsVisible="{Binding Open}"`) or whose content is the item's title, holding an icon stroked with the line's foreground (as Aioros.Cosmo's `c:TraceLine` in a `c:Trace`)
- **When** the page is compiled
- **Then** the page compiles to a plan instead of failing with `Path.Stroke is bound`, and lists of other items are written as Avalonia renders them, the shown line's icon stroked `#737373`.

## Shell

### ENGINE-238: Library flags flip in the browser

- **Given** a library's panel marked `a:Web.Flag="IsOpen"`, naming a `bool` property of its own that its code turns into its children's pseudo-classes (Aioros.Cosmo's `c:SidebarProvider.IsOpen`, open), whose side is 240 px wide and 48 px under `:collapsed`, with a label hidden and an icon shown only under `:collapsed`, a button of the library's marked `a:Web.Flips="IsOpen"` with the hot key Ctrl+B, and a plain button after it
- **When** the page is planned
- **Then**
  - The plan is reusable and writes what Avalonia renders; the panel carries `data-aioros-flag="IsOpen"` and `data-aioros-on`; the side, the label and the icon are each written once, with a class whose rules give the side `width:240px` under the panel's `data-aioros-on` and `width:48px` without it, hide the label (`display:none`) without it and the icon with it; the flipping button is a `type="button"` with `data-aioros-flips="IsOpen"`, `aria-expanded="true"` (the WAI-ARIA disclosure pattern) and its `data-aioros-key`, not a field of the form, and the plain button keeps the number it has without the flag (`value="0|"`), as a button opening a flyout keeps its popover's.
  - A control the trace of the other value never met (a side that builds its content again whenever the flag changes, as a table realizes its rows again when its width changes) is written with its own look in both values, not hidden.
  - A panel whose `a:Web.Flag` names no `bool` property of its own is written as before, without `data-aioros-flag`.

### ENGINE-239: Bound library flags flip in the browser

- **Given** the panel of ENGINE-238 with its `IsOpen` bound to the model's `Open` (Aioros.Cosmo's Workspace binds `SidebarProvider.IsOpen` to `SidebarOpen`)
- **When** the page is planned with the flag open and rendered for a model with it open and one with it closed
- **Then** the plan is reusable and writes what Avalonia renders for both; the two renders differ only in the panel's `data-aioros-on` mark, the flipping buttons' `aria-expanded` and the check box that posts the flag (ENGINE-259), which follow the model, every control written in both with the same classes, so the browser switches the flag as when it is not bound; and the flag is neither written once per value (ENGINE-212) nor learned by value.

### ENGINE-259: Bound flags are posted

- **Given** a library panel whose flag (`a:Web.Flag`) is bound two way to the model (Aioros.Cosmo's Workspace binds `IsOpen` to `SidebarOpen`)
- **When** it is rendered for an open and a closed model
- **Then** the panel is marked `data-change` and holds a hidden check box (`<input type="checkbox" hidden name="f{id}">`), `checked` while the model's flag is, read from the model by the plan
- **When** a post carries the check box
- **Then** the model's flag is true, and when it leaves it out, false, through the plan and through the engine; a flag that is not bound two way writes neither the mark nor the check box.

*Precedent: the tabs' selected index posted through their hidden input (FOCUS-07); an HTML check box, posted only while checked; Phoenix LiveView's `phx-change`.*

### ENGINE-260: Tips of the other value are written

- **Given** a library panel's flag whose other value has the library set a tool tip on one of its controls (Aioros.Cosmo's icon sidebar sets its menu buttons' `ToolTip.Tip` only while collapsed)
- **When** the panel is rendered in either value
- **Then** the control is written with that tool tip (`role="tooltip"`, `aria-describedby`) as Avalonia shows it in the value where it is set, and the tip is hidden while the panel's mark is in the value where the library sets none, so it shows only once the browser switches the panel to the other; a compiled plan of a page whose flag is bound writes it as Avalonia's render does, on a button with a flyout too (a tip's popover id is numbered where it is first written, after the flyout's `popovertarget`, as the plan numbers popovers in document order).

*Precedent: shadcn/ui's `SidebarMenuButton`, whose `TooltipContent` is always rendered and `hidden` unless the sidebar is collapsed.*

### ENGINE-261: Flag cookies are named on their panel

- **Given** a library panel's flag with `a:Web.FlagCookie="sidebar_state"` (Aioros.Cosmo's `c:SidebarProvider.StateKey`) and one without
- **When** the page is rendered
- **Then** the first panel carries `data-aioros-cookie="sidebar_state"` beside its flag's marks, for the flag module to keep its state in that cookie, and the second carries none.

### ENGINE-262: Flags become sheets below their breakpoint

- **Given** a library panel's flag with `a:Web.Breakpoint="600"` whose side has `a:Web.Sheet="IsSheetOpen"` (Aioros.Cosmo's `c:Sidebar` and `c:SidebarProvider.IsMobileOpen`), the side 240 px wide in a wide window and full width as an open sheet in a narrow one, and a mask in the side shown only in the open sheet with `a:Web.Flips="IsOpen"`
- **When** the page is rendered
- **Then** the panel carries `data-aioros-breakpoint="600"`; the panel is traced a third time in a window narrower than the breakpoint with the sheet open, each look that differs there given under `@media (max-width:599.98px)` and the wide looks under `@media (min-width:600px)`; the side is wrapped in a `<dialog data-aioros-sheet>` that lays it out in its place above the breakpoint (`display:contents`) and covers the viewport when opened below it; the mask is written hidden above the breakpoint and shown below it, carrying `data-aioros-flips="IsOpen"`; the window is given its width back, and a compiled plan writes the page as Avalonia's render does.

### ENGINE-540: An open sheet holds the page's scroll

- **Given** ENGINE-262's flag, its sheet holding a list taller than the viewport, above content tall enough that the document scrolls, shown in Chromium 390 px wide with touch and scrolled down 100 px
- **When** the sheet is opened (`showModal`, as the flag module does), a touch drag scrolls inside it past the end of its list, and another drags on its mask
- **Then** the list scrolls to its end and the page stays 100 px down: while a sheet is open the document's root is `overflow:hidden`, so no scroll chains to the page, and `overscroll-behavior:contain`, so the touch does not pull to refresh
- **When** the sheet is closed by `close()` (what its mask, its close button and its links call), by Escape, or removed with the content it is in (a soft navigation, back and forward)
- **Then** each time the root's overflow is `visible` again and a touch drag on the page scrolls it: the lock is a style of the open sheet (`html:has(dialog[data-aioros-sheet][open])`), with no script state that could stay behind.

*Precedent: Radix Dialog and shadcn/ui's Sheet, which lock the body's scroll while a modal is open (react-remove-scroll: `overflow:hidden` on the body, released when the dialog unmounts); the CSS Overscroll Behavior module, whose `contain` keeps a scroll from chaining to the page; the HTML specification's `dialog`, whose `open` attribute every closing path removes. Issue #223; a stateless lock, after #215's sheet that stayed modal.*

### ENGINE-440: List items styled under a narrow flag are planned

- **Given** ENGINE-262's flag with a breakpoint (Aioros.Cosmo's `c:SidebarProvider`, whose `IsMobile` says the window is narrower than it) holding a bound list of buttons marked `touch`, a style that gives those buttons a height of 44 under the narrow flag (`c|SidebarProvider[IsMobile=True] :is(Button).touch`), and a `:nth-last-child` style in scope that matches nothing in the list (one of Aioros.Cosmo's theme's), so the list's items may look different by position
- **When** the page is compiled with two items and rendered with one
- **Then** the plan is reusable and writes the item's button with the class whose rule gives it a height of 44 under `@media (max-width:599.98px)`, as Avalonia's render does, instead of failing with `the compiled plan does not reproduce the Avalonia render`: the list is not learned by position while the flag's states are traced, and its items, all alike by position, keep the look the traces gave them.

### ENGINE-264: Nested library flags flip in the browser

- **Given** ENGINE-238's shell flag (`IsOpen`) whose side holds three library panels flagged `IsExpanded` (Aioros.Cosmo's collapsible `c:SidebarMenuItem`, whose code turns its own `IsExpanded` into `:expanded`), one expanded, one collapsed and one bound two way to the model, each with a button marked `a:Web.Flips="IsExpanded"` over a sub-list its theme hides while it is collapsed and the side's hides while the shell is closed, and the expanded one's sub-list holding a fourth such panel, collapsed, followed by a plain button
- **When** the page is planned
- **Then**
  - The plan is reusable and writes what Avalonia renders; each item carries its own `data-aioros-flag="IsExpanded"` (`data-aioros-on` while expanded) inside the shell's, and its button is a `type="button"` with `data-aioros-flips="IsExpanded"` and `aria-expanded`, not a field of the form (the plain button keeps `value="0|"`).
  - Each sub-list is written once, the collapsed item's written hidden, its class giving it its look under every combination of the marks around it.
  - Written as a chain of the panels from the outermost in (`:where([data-aioros-flag="IsOpen"][data-aioros-on]) :where([data-aioros-flag="IsExpanded"]:not([data-aioros-on])) .x.x`), so it shows only while the shell and every item around it are, whichever values the page was written with.
  - The bound item holds the hidden check box of ENGINE-259, which a post carries into the model.

*Precedent: shadcn/ui's sidebar, a Radix `Collapsible` per menu item (`data-state` on its own element) inside the `SidebarProvider`'s; the flag module already finds a button's nearest panel of its flag's name (`closest`).*

### ENGINE-282: An expander bound to a flag follows it in the browser

- **Given** a library panel flagged `a:Web.Flag="IsOpen"` and open, holding an `Expander` whose `IsExpanded` is bound two way to the panel's `IsOpen`, an `Expander` of its own and a button flipping the flag
- **When** the page is rendered
- **Then** the bound expander's `<details>` is open and marked `data-aioros-follows="IsOpen"` and `data-aioros-open-on="true"` (it is open in the flag's on value), with no `data-change` (its state is the panel's, switched in the browser), and the other expander carries no such mark.

*Precedent: Radix's controlled `Collapsible` (`open` and `onOpenChange` shared with a button outside it, shadcn/ui's `TraceOpen` example), Aioros's flags (ENGINE-238).*

### ENGINE-523: A flagged panel in a list's items is planned whatever its items' values

- **Given** a bound list whose item template is a library panel flagged `a:Web.Flag="IsOpen"` (Aioros.Cosmo's `c:Collapsible`) with its `IsOpen` bound to the item, holding a button marked `a:Web.Flips="IsOpen"` whose text has a look of its own (a 14 px medium weight) and turns under the panel's `:open` (the collapsible's chevron, `rotate(180deg)`)
- **When** the page is compiled with one item closed and one open, and with every item closed or every item open
- **Then**
  - The plan is reusable and writes what Avalonia renders for each of those models, instead of failing with `the plan's style sheet lacks ".k…{…}"`: the trace of a panel's other value keeps each control's look without adding its class's rule to the page's sheet, since nothing it wrote is kept, so Avalonia's render it is checked against holds no rule that no element names.
  - The chevron's text is written with the class whose rules give it either look under the panel's `data-aioros-on` mark.

*Precedent: the class's own documentation (only the look of each control is kept from the other value's trace); found in [#219](https://github.com/singularengine/aioros/issues/219), where the miss sent every request of the page to the engine.*

### ENGINE-524: A plan that does not reproduce Avalonia's render names the element where they part

- **Given** a page in the app's XAML whose render reads a value that changes on every read (a model property counting its reads) in a `TextBlock` after a static one
- **When** the page is compiled
- **Then** the plan is rejected with `the compiled plan does not reproduce the Avalonia render: the content of a <…> differs from Avalonia's at byte …` (ENGINE-555), and its failure's place is that `TextBlock`'s line and column in the page's XAML, the element whose output holds the first differing byte, found from the marks of a design render (`data-aioros-src`, ENGINE-306), so the build and the log lead with it.

*Precedent: ENGINE-306, which places the other plan failures; Astro's dev toolbar maps an element back to its source (`data-astro-source-loc`); found in [#219](https://github.com/singularengine/aioros/issues/219), where the rejection named no element.*

## Overlay theme

### ENGINE-230: Item template buttons in a flyout run their command

- **Given** a button's `Flyout` whose content holds a button bound to the model's command and an `ItemsControl` of the model's links whose item template's `Button` binds its `Command` through `$parent[ItemsControl]`'s data context and its `CommandParameter` to the item (Aioros.Cosmo's navigation menu Gallery page)
- **When** the template's button is posted
- **Then** the command runs with the item's parameter, as the button outside the template runs its own: a button whose command binding no longer resolves when the post presses it (the flyout's content leaves the tree once written, and with it the `$parent` the binding walks to) runs the command it was written with, as Avalonia runs it in the open flyout.

## Library list

### ENGINE-240: Lists a library builds from its text are planned

- **Given** a library's templated control whose code builds, from its own text, a list its template shows (Aioros.Cosmo's `c:InputOtp`, whose `Slots` it fills from its `Text`, shown through `ItemsSource="{TemplateBinding Slots}"`), once with no binding, once disabled and once with its `Text` bound two way to the model's `Code`
- **When** the page is planned with an empty code
- **Then** the plan is reusable and writes what Avalonia renders, each slot written with its box (a property the control's code reads is learned, not a slot, ENGINE-219).

## Indexer binding

### ENGINE-241: Compiled integer indexers are planned

- **Given** compiled bindings through integer indexers of a list (`Border DataContext="{Binding Items[0]}"` around `{Binding Name}`, and `TextBlock Text="{Binding Items[1].Name}"`, in a view compiled with the app, which Avalonia describes as `Items.Item` with the index only in its generated getter)
- **When** the page is planned from one model and rendered for models with other items
- **Then** the plan is reusable, its slots read `Items[0]` and `Items[1].Name`, and it writes what Avalonia renders for every model, also read back from a plans file.

### ENGINE-242: Reflection integer indexers are planned

- **Given** the same bindings as reflection bindings (`{ReflectionBinding Items[1].Name}`, and XAML loaded at run time without compiled bindings, whose description keeps `Items[1].Name`)
- **When** the page is planned and rendered for models with other items
- **Then** the plan is reusable and writes what Avalonia renders for every model.

### ENGINE-243: Indexes out of range give no value

- **Given** the page of ENGINE-241 planned from a model of two items
- **When** it is rendered for a model of one item and for an empty list (the indexes out of range)
- **Then** the plan writes what Avalonia renders, a binding whose index is out of range giving no value as Avalonia's gives the property its default, and nothing throws.

### ENGINE-307: Precompiled indexers are described with their indexes

- **Given** a precompiled view (XAML compiled with the app, whose bindings describe an indexer by its property, `Source.Columns.Item`) with a check box bound to `Source.Columns[1].IsVisible` and a check box menu item bound to `Source.Columns[2].IsVisible`
- **When** its page is planned
- **Then** the fields' descriptions carry the indexes (`Source.Columns[1].IsVisible`, `Source.Columns[2].IsVisible`) as its rendering does, so a post through the plan unchecking the box hides the first column and pressing the menu item hides the second

## Data table

### ENGINE-244: Columns shown through an index are planned and toggled

- **Given** a `TableView` whose columns' `IsVisible` are bound through an index of the model's list of column options (`{Binding Columns[1].IsVisible}`, the shape of Aioros.Cosmo's data table's `Source.Columns[1].IsVisible`) and a `MenuFlyout` of check box items bound two way to the same flags
- **When** the page is planned
- **Then** it is reusable and the menu items' `aria-checked` and the columns' conditions read `Columns[n].IsVisible`
- **When** a column's menu item is posted
- **Then** its flag flips through the indexer and the answer leaves the column out.

## Calendar theme

### ENGINE-245: Calendars keep their month across posts

- **Given** a page with the themed calendar of RANGES-17 showing June 2025 and a button whose command counts
- **When** a post presses the calendar's next button
- **Then** the answer shows July 2025 and its hidden field names `2025-07-01|Month` (Avalonia moving to the first of the month)
- **When** a post carries that field and presses the counting button
- **Then** the command runs and the answer still shows July
- **When** a post carries it and presses the previous button
- **Then** June shows again.

*Precedent: ASP.NET Web Forms' `Calendar` (`VisibleDate` kept in the view state across posts, `VisibleMonthChanged` from its navigation links); the carousel of ITEMS-104 keeping its selection in a hidden field.*

### ENGINE-246: Clicked days are selected as on the desktop

- **Given** the themed calendar in `SingleDate` mode with `SelectedDate` bound two way
- **When** a post carries the field naming July 2025 and presses the day button that shows 18 July in July's month view
- **Then** the model's `SelectedDate` is 18 July 2025, Avalonia's own selection having run from a pointer press and release on that button; a post pressing a day of the next month selects it and shows that month, as on the desktop; a post pressing a blackout day leaves the selection as it was.

### ENGINE-247: Tapped ranges wait for their last day across posts

- **Given** the themed calendar in `SingleRange` mode with `AllowTapRangeSelection` and a library's attached `RangeStart` and `RangeEnd` bound two way (shaped as Aioros.Cosmo's `CalendarSelection`, following `SelectedDatesChanged`)
- **When** a post presses 9 June
- **Then** both are 9 June and the answer's field names 9 June as the range's waiting first day
- **When** the next post carries that field and presses 26 June
- **Then** the range is 9 to 26 June and the field names no waiting day, as two taps make the range on the desktop.

*Precedent: Avalonia's `AllowTapRangeSelection`; react-day-picker's `mode="range"`, where a first click sets `from` and a second `to`.*

### ENGINE-248: Control clicks add days

- **Given** the themed calendar in `MultipleRange` mode with a library's attached `Dates` bound two way to 3 and 12 June
- **When** a post presses 24 June with the field's modifiers naming Ctrl (`c`)
- **Then** the days are 3, 12 and 24 June, as a Ctrl click adds a day on the desktop
- **When** a post presses 13 June without modifiers
- **Then** the days are 13 June alone, as a plain click selects one.

### ENGINE-249: The header shows the year and a month shows its days

- **Given** the themed calendar showing June 2025
- **When** a post presses its header button
- **Then** the answer shows the year view of 2025 and its field names `Year`
- **When** the next post carries that field and presses the button of September
- **Then** the answer shows September 2025 in month mode.

### ENGINE-253: Literal dates give way to the month a post shows

- **Given** the themed calendar with `DisplayDate` and `SelectedDate` set as literals in the XAML (12 June 2025, as Aioros.Cosmo's `calendar-single` fixture)
- **When** a post presses its next button and the next post carries the answer's field and presses the button that shows 18 in July's month view
- **Then** the second answer still shows July, its field names July and 18 July is the selected day, the literals applying only to the page as it is built, before the post's field restores what the calendar shows.

### ENGINE-254: Presenter rooted buttons take their presenters look

- **Given** a themed calendar whose day and month buttons' templates are their content presenter (Semi.Avalonia's shape: the presenter takes the button's background, border, radius and padding, its theme sets their backgrounds under `:pointerover` and `:pressed` and a border under `:dayfocused` and `:btnfocused`)
- **When** it is rendered
- **Then** each day and month button is in the look of its presenter, its text its own, its pointed-at and pressed looks under the button's `:hover` and `:active`, the look of Avalonia's focused day (`:dayfocused`, `:btnfocused`) under `:focus-visible` and no browser outline, as Avalonia draws no focus adorner on a day but marks the calendar's current one; and Avalonia's `:focus-visible` on a day, which the calendar never gives it, is not written.

*Precedent: Avalonia's `CalendarItem`, whose calendar holds the keyboard focus and moves `IsCurrent` (`:dayfocused`) over its days; the WAI-ARIA date grid's focused day.*

### ENGINE-255: Star columns share the months width

- **Given** a themed calendar whose month view shares its width among seven star columns (`*`) under a 32 px row of day titles, inside a calendar item at least 240 px wide (Semi.Avalonia's shape)
- **When** it is rendered
- **Then** the month's table stretches to its box (`min-width:100%`), each column its share of it (`14.286%`), the titles' cells 32 px high; a month view of fixed columns keeps their pixels (RANGES-17).

*Precedent: Avalonia's `Grid`, which shares the width left among its star columns.*

### ENGINE-277: A calendar keeps its selection across posts

- **Given** a themed calendar (RANGES-17) whose selection is bound to nothing
- **When** a post selects a day
- **Then**
  - The answer's hidden field names the calendar's selected days after its display mode and modifiers (`2025-06-12|Month|||2025-06-03,2025-06-12~2025-06-13`, consecutive days as one run), and the next post restores them before its button is pressed, as ASP.NET Web Forms' `Calendar` keeps `SelectedDates` in its view state.
  - In `MultipleRange` mode without tap ranges (as Aioros.Cosmo sets it), Ctrl-clicks on 24 and then 13 June over 3 and 12 June leave 3, 12, 13 and 24 June selected, as the same clicks leave them on the desktop.
  - In `SingleDate` mode a day selected and the next and previous buttons pressed leave that day selected; a field without that part (an older answer) leaves the selection as the page's XAML and model give it.

## Culture

### ENGINE-250: Pages render in the culture of their caller

- **Given** a page with a themed calendar showing June 2025 and a `TextBlock` bound to a date with `StringFormat={}{0:D}`
- **When** the engine renders it from a caller whose current culture and UI culture are `fr-FR`
- **Then** the caption, the day titles and the date are French (`juin 2025`, `jeudi 12 juin 2025`); from an `en-US` caller, English; and a render that follows from an invariant caller is invariant, Avalonia's thread taking back its own culture after each job.

*Precedent: ASP.NET Core sets the request's culture on the thread that runs it; Avalonia formats with the current culture of its thread.*

### ENGINE-251: Plans are compiled in the culture of their caller

- **Given** the page of ENGINE-250
- **When** it is planned from an `fr-FR` caller
- **Then** the plan is reusable and writes what Avalonia writes in `fr-FR` (the calendar's French day titles, `jeudi 12 juin 2025`), rendered on a thread whose culture is `fr-FR`.

### ENGINE-252: Posts run in the culture of their caller

- **Given** a page whose button's command stores the current culture's name and formats a date in it
- **When** a post presses the button from an `fr-FR` caller
- **Then** the command runs under `fr-FR` and the answer shows the French date.

## Date picker theme

### ENGINE-256: Chosen days set the pickers date

- **Given** the themed picker of RANGES-24 with `SelectedDate` bound two way
- **When** a post presses the popover's calendar's day button that shows 18 June
- **Then** the model's date is 18 June 2025, set through the calendar's selection and the picker's (its `SelectedDate` bound two way to the picker, as Avalonia's), and the answer shows `June 18, 2025` with the popover closed, as Avalonia closes it when a day is released.

### ENGINE-257: Moving through months keeps the popover open

- **Given** the themed picker of RANGES-24
- **When** a post presses the popover's calendar's next button
- **Then** the answer shows July in the calendar with its popover open (`data-aioros-open`), as Avalonia keeps the popup open while the visitor moves through months, and the picker's date is unchanged.

### ENGINE-258: Typed dates are parsed in the current culture

- **Given** the `input` variant with `SelectedDate` bound two way and the short date format
- **When** a post carries `6/20/2025` in its field from an `en-US` caller
- **Then** the model's date is 20 June 2025
- **When** it carries `20/06/2025` from an `fr-FR` caller
- **Then** the same; and text that does not parse in the culture leaves the date as it was, as Avalonia's picker parses its text in the current culture when it loses the focus.

## State

### ENGINE-265: Control states are written in hidden inputs

- **Given** a library control whose theme sets `a:Web.State="Step,Mode,Note"` (an `int`, an enum and a `string` of its own, Aioros.Cosmo's questionnaire's place) holding a hidden library control that sets `a:Web.State="Picked"` (a `bool?`), and a page with no such control
- **When** the pages are rendered
- **Then** the first carries one hidden input per named property (`<input type="hidden" name="_s0" value="0">`, `_s1`, `_s2`, `_s3`) in the logical tree's order, each holding the property's invariant text, the hidden control's included, and the second carries none.

### ENGINE-577: The values of fields a page may hide travel while they are hidden

- **Given** a page whose form (a `TextBox` bound to `Name`, a `NumericUpDown` bound to `Weight`, a `CheckBox` bound to `Consent`, and in a panel of its own a `MaskedTextBox` with the mask `(000) 000` bound to `Phone`) is shown while `Submitted` is false, beside a summary bound to `Name` shown while it is true, kept with `a:Web.Keep="Submitted"`, a command that sets `Submitted` and one that clears it (Intake's check-in)
- **When** a post fills the form and presses the first command, and a second post, from its answer, presses the other
- **Then** the first answer shows the summary with the posted name and carries the hidden form's values in sealed state inputs; the second answer shows the form holding the name, the weight and the consent the first post gave, as the desktop's view model keeps them, through the engine and through the plan; a field the post shows still binds its posted value over the one that travelled, a field holding `null` keeps it, a field outside any bound visibility carries no state, and a hidden `MaskedTextBox` (Intake's phone) travels too: the number typed in it (`(555) 123`) comes back in it and in its model, and while nothing is typed it seals no text, as its model holds none, though its text holds the mask's prompt (`(___) ___`), so the page keeps its plan.

### ENGINE-266: Control states are restored before the button is looked for

- **Given** the control of ENGINE-265 at its first step, its `Next` button shown only at the first step and its `Finish` button only at the second
- **When** a post carries `_s0=1` and presses `Finish` (named as it is numbered on the second step)
- **Then** the properties are restored before the button is looked for, `Finish` is pressed (its click handler runs) and the answer shows the third step; a state value that does not parse (`_s1=Sideways`) or names no property any more leaves its property as it was, and the post still answers the page.

### ENGINE-283: A state bound to the page model is planned behind a layout

- **Given** a page behind a layout (its model in the layout's outlet) holding a library control whose `a:Web.State` names a property bound to the page's model (`Note="{Binding Title}"`)
- **When** the page is planned
- **Then**
  - The plan is reusable and renders the state's hidden input with the model's value (`Inbox`), read in the control's own data context as the outlet reads it, since the state inputs are written after the page's tree.
  - Found while closing Aioros.Cosmo's controlled and conditional questionnaires (`CurrentIndex` and a choice's `IsChecked` bound to the host's model) leaving their pages without a plan.

### ENGINE-284: A radio group written once per value keeps its field

- **Given** a text box and then a panel whose alignment is bound to the model, holding two radio buttons of one group
- **When** the page is planned (the panel written once per alignment) and rendered for each alignment
- **Then**
  - It writes what Avalonia renders: both radios name the group's field `f1` in every case, as a radio already numbered by an earlier write of the same panel gives itself its field again rather than pointing at an id that write never reaches.
  - Found while closing Aioros.Cosmo's questionnaire whose shortcuts are bound to the host (its radios written once per shortcut style) leaving its page without a plan.

### ENGINE-289: An attached state rebuilds the page before its post is bound

- **Given** a list holding one row field on its first page and two on its second, followed by a tail field, whose page is a library's attached property on the list it does not own (`m:Pager.Page`, registered for `ItemsControl` and bound two way to the model, as Aioros.Cosmo's `c:DataTable.State` on a `TableView`) named in `a:Web.State="Pager.Page"`
- **When** the page is rendered on its second page
- **Then** the attached property is written in its hidden input (`_s0` holding `1`)
- **When** a post carries `_s0=1` with the second page's row fields and the tail field
- **Then** the page is restored on its second page before the post is bound, so each value lands in its own field: the two rows and the tail.

*Precedent: ENGINE-265 and ENGINE-266 (a control's own properties), Avalonia's attached properties (`AvaloniaPropertyRegistry.GetRegisteredAttached`), ASP.NET Web Forms' view state (the page rebuilt before its post data is loaded).*

### ENGINE-298: A state bound two way is a state node of the plan

- **Given** library controls whose travelling state (`a:Web.State`) names a `string`, `int`, `double`, `bool` or `bool?` property bound two way to a model path
- **When** their page is planned
- **Then** the plan writes each state's hidden input `_s{n}` from the model through that path and records a state node at index `n` with the path and the property's type, in the model's scope (a page model behind a layout included); a travelling property set locally, bound one way or of an enum type writes its input as before and records no state node.

### ENGINE-300: Value inputs that write nothing are kept fields

- **Given** a text box, an auto-complete box and a combo box whose value binding writes nothing back (bound one way)
- **When** their page is planned
- **Then** each records a kept field (`kept`) instead of a field without a description; a text box bound two way under a data context bound to an item not chosen yet keeps its own description (the plan follows its path in that scope), a check box bound one way, whose absence from a post means unchecked, still records none, and value inputs not bound at all (a text box, a numeric up-down) record their own kind over the page's own state (ENGINE-310).

### ENGINE-304: A state value is sealed when a seal is in effect

- **Given** a library control's travelling state, bound or set locally
- **When** its page is planned and rendered
- **Then** its hidden input's value is a state value node: written as the value itself when no seal is in effect (the adapter's renders, which VerifiedPlans compares with Avalonia's), and as the seal of that value when one is (`StateSeals.Use`), in a document as in the plan's dynamics.

### ENGINE-305: A page compiled under a seal keeps its plan

- **Given** a page whose plan writes a library control's travelling state
- **When** it is compiled while a seal is in effect (a request's, which flows into the engine when a visitor reaches the page before its plan is compiled) and the seal writes the same value differently each time (as Data Protection's does)
- **Then** VerifiedPlans compares Avalonia's render and the plan's without the seal and keeps the plan: the page is reusable.

## Button theme

### ENGINE-267: Self bindings follow their propertys binding

- **Given** a library's button whose code binds its `a:Web.Copies` to its own `Value` (`RelativeSource Self`, Aioros.Cosmo's `c:CodeBlockCopyButton`) with `Value` bound to the model's `Code`, and a button whose `a:Web.Copies` is `{Binding $self.Tag}` with `Tag` bound to the same
- **When** the page is planned with one model and rendered for another, and a third library button whose `Value` is the literal `npm i`
- **Then**
  - The plan is reusable, both bound buttons copy each model's `Code` and the third `npm i`, as Avalonia renders them: a binding to another property of its target itself (`$self.Property`, `RelativeSource Self`) follows that property's binding, as `#name.Property` does (ENGINE-34), and writes its value when that property is not bound.
  - Found while closing Aioros.Cosmo's need 70: the copy button's bound `Value` left the page without a plan.

### ENGINE-269: A state look follows the controls place

- **Given** four buttons wearing one control theme whose `:focus-visible` look takes its border from a dynamic resource, with the same values at rest, where styles in scope give another focus ring to a button inside a `Border` with the `invalid` class (`Border.invalid > Button`) and to one inside a horizontal `StackPanel` (`StackPanel[Orientation=Horizontal] > Button`), and the fourth button's `Border` overrides the resource
- **When** the page is rendered in each theme, the plain button first
- **Then** each button's state rules are the ones Avalonia gives that button in its place: the plain ring and border, the `invalid` ring, the horizontal ring and the overriding border; a look read for one control (a theme's state look, a mark's look, a tip's look) is never reused for a control whose ancestors differ in what styles and resources can read (their types, names, classes, the properties the styles in scope match, their styles and resources), on the same page or a later one in the same process.

*Precedent: Avalonia matches a style's selector against the control's ancestors (child and descendant combinators, property matches) and resolves a dynamic resource up its ancestors, so a look depends on the control's place as well as on its own values.*

### ENGINE-274: A look follows what the control fixes itself

- **Given** one engine that renders, in this order, a page whose `Button` has its own `Template` with no content presenter (a panel of parts), a page whose `Button` has a local `RenderTransform`, a page whose `Button` has an explicit `Theme` defined in the page, and then a page whose plain Fluent `Button` stands in the same place (the same ancestors, classes and sizes)
- **When** each page is written
- **Then** the plain button carries Fluent's look as a fresh engine writes it (its 1 px transparent border and its pressed `scale(0.98)`), and each earlier button keeps its own (no border look for the panel of parts, no pressed scale under a local transform, its theme's look for the themed one), whichever order the pages come in: a cache of looks is keyed on what the control fixes itself outside styles (its template's realized parts and the values the template sets, its local values, its explicit theme described by content, never by object identity), as it is on its place (ENGINE-269).

*Precedent: Avalonia's value priorities (a local value and a template's value win over a style's, so they decide a look as much as the selectors do), and keys by content as React's and Vue's compiled templates hash their static parts.*

## Toggle theme

### ENGINE-270: A mark look is read for the controls own size

- **Given** two check boxes of one theme side by side in one panel, the first with a one-line label and the second 120 px wide with a label that wraps to three lines
- **When** the page is rendered
- **Then** the second check box's element carries the height Avalonia lays it out at (its mark look read for its own size, not the first one's), the same class a page holding only the second check box writes for it; and a check box whose label holds a line break is read for its own two lines.

*Precedent: Avalonia measures a control with its own `Width`, `MinHeight`, `MaxHeight` and content, so two controls of one theme and classes lay out at different heights.*

### ENGINE-275: A marks rest is the unchecked box

- **Given** one engine that writes first a page whose two-state `CheckBox` holds a null `IsChecked` (Avalonia draws its indeterminate glyph, as a table's select-all box does with some rows selected), then a page whose same `CheckBox` in the same place is unchecked
- **When** both are written
- **Then** both carry the same mark class, whose resting look is the unchecked box (no glyph) with the checked look under its checked state, as a fresh engine writes for the unchecked box: a mark's resting look is read with the control unchecked and not indeterminate, so the value it held when it was first written never becomes every box's rest.

*Precedent: the `:unchecked` rest the mark looks already read (BUTTONS-113), Avalonia's `:indeterminate` pseudo-class.*

## Media controls

### ENGINE-276: An icon draws the markup registered last

- **Given** an icon kind the `Icon` control reads before any icon set registers it, then registered with one stroke, then registered again with two
- **When** the control draws it each time
- **Then** it draws nothing, then the one stroke, then the two: the strokes are parsed once per markup, never kept for a kind whose markup the icon set has since changed.

*Precedent: the icon set's own rule that a later registration of a kind wins (`IconSet.Register`), and the looks' caches keyed by content (ENGINE-274).*

## Calendar plan

### ENGINE-278: Bound calendars the plan cannot follow render literally

- **Given** a bound themed calendar whose library gives each even day of the month a bold text (a look the day's state does not name), and one with a `DisplayDateStart`
- **When** each page is compiled
- **Then** its plan is not reusable, its failure naming the reason (`a bound Calendar whose days' looks depend on more than their state…`, `a bound Calendar with blackout days or a display range`), and the page renders as Avalonia does.

## Motion

### ENGINE-279: A page the engine writes is marked written

- **Given** a page whose `TextBlock` shows its own `a:Web.IsWritten` (`{Binding $self.(a:Web.IsWritten)}`)
- **When** the engine writes the page
- **Then** the text is `True`: the window the engine realizes a page in carries `Web.IsWritten` and every control of the page inherits it, so a library can skip what only a screen needs (an exit that keeps a closed overlay in the tree); nothing else sets it, so a window the native targets show reads `False`.

*Precedent: Avalonia's `Design.IsDesignMode`, which tells a control it is realized in a designer rather than shown.*

## Engine priority

### ENGINE-280: A request runs before queued background work

- **Given** jobs queued on the engine's Avalonia thread while it is busy, three of them background work (the startup warm-up that compiles every page in each culture and theme, run under `BackgroundWork`) and one a request's, queued after them
- **When** the thread is free
- **Then** the request's job runs before the queued background jobs, so a visitor waits at most for the background job already running instead of the whole warm-up (Aioros.Cosmo's Gallery tests timed out on a 17 s request behind it, 3.3 s on its own); and the background jobs still all run, in their order.

*Precedent: Avalonia's `DispatcherPriority` (`Background` below `Default`), WPF's dispatcher priorities, ASP.NET Core's `BackgroundService` guidance that background work must not starve requests.*

### ENGINE-572: A job for the drained queue runs after the requests queued behind it

- **Given** the engine's Avalonia thread busy, a job queued to run once its queue drains (`AvaloniaHost.DrainedAsync`, what a live stream awaits before it renders), then a request's job and a background job queued after it
- **When** the thread is free
- **Then** the request's job runs first, then the drained job, then the background job: a drained job runs once no request's job is waiting, before background work.

*Precedent: React's scheduler, which runs a transition's render after the input updates queued with it, and Avalonia's `DispatcherPriority`, whose lower priorities run once the higher ones' queue is empty.*

## System face

### ENGINE-281: A weight a family lacks gets its real nearest face whatever was asked first

- **Given** a system font family with only some weights (Liberation Sans: regular and bold, upright and italic) set on a page
- **When** the engine compiles the page for the web (which asks Avalonia for its regular face first) and a text in that family then asks for the semibold weight
- **Then** the text gets the family's real bold face with no synthetic emboldening, the face CSS's font matching gives a weight of 600 when only 400 and 700 exist, as wide as a bold text, as it does in a process that never asked for the regular face first: every face of a system family the application or a composed page names is loaded before it is used, since Avalonia 12.1.3's system font collection resolves a weight a family lacks to the nearest face it has already cached.

*Precedent: CSS Fonts 4's font matching (the nearest real face, a weight above 500 looking heavier first); Avalonia's `SystemFontCollection.TryGetGlyphTypeface`, whose nearest match runs over the faces cached so far.*

## Modal

### ENGINE-287: Dialogs open from the start are planned with their entrance

- **Given** a library dialog open from the start whose mask and surface fade in as they are shown (`MarkedModal` with `Moving` and `OpensAttached`, shaped as Aioros.Cosmo's `c:Dialog` bound open)
- **When** the page is planned
- **Then** the plan is reusable and writes what Avalonia renders, the surface with its leaving and entering classes: both compiles write the entrances the page was in the middle of, settled once before the first.

### ENGINE-299: A bound dialogs open state is a state node of the plan

- **Given** a library's overlay marked `a:Web.Modal` whose open property is bound two way to a model path
- **When** its page is planned
- **Then** the open state's hidden input `_m{n}` (ENGINE-303), written in its dialog, records a state node at its index with that path, so a post carrying it (Aioros.Cosmo's dashboard-01 posts its row viewer's open state with every post) is answered by the plan with the bytes the engine writes; an overlay whose open property is not bound records no state node with a path, only the browser's own (ENGINE-445).

### ENGINE-303: An overlays open state is its own field

- **Given** a library's overlay (`a:Web.Modal`) beside a library control with a travelling state
- **When** their page is rendered and posted
- **Then** the overlay's open state is written and restored as `_m{n}` (its dialog's `data-aioros-modal`, its hidden input, the plan's state node) and the control's as `_s{n}`, one numbering for both, so a post opens the overlay from `_m{n}` as it did from `_s{n}`: the browser changes an overlay's open state itself and only a library's travelling state is sealed (decision "Sealed control state").

### ENGINE-445: An unbound overlays open state posted as written leaves the post to the plan

- **Given** a library's overlay marked `a:Web.Modal` whose open property is not bound, so the browser alone opens it (Aioros.Cosmo's `c:Drawer` with a `Trigger`, DRAWER-07), beside a text box bound two way and a button
- **When** its page is planned and a post carries the overlay's `_m{n}` as the page wrote it (`False`, closed) with the text box's value
- **Then**
  - The plan records the overlay's open state as the browser's alone, with the value it wrote (`new StateNode(n, new SlotSpec("browser", null, "False"))`), so it describes the post, binds the text box with nothing to restore and writes the page the engine writes for it, but that it leaves the dialog's state to the browser, as the page's first render does (no `data-aioros-known`, OVERLAY-20): the browser posted it closed and keeps it as it is.
  - A post carrying the overlay open (`True`), which may hold the overlay's fields, is not described by the plan and the engine answers it, restoring the overlay open (SSR-263).
  - Found in a list page whose closed filters drawer sent every post to the engine ([#77](https://github.com/singularengine/aioros/issues/77)).

## Deferred engine

### ENGINE-290: Pages whose models use Avalonia start the engine before their models

- **Given** a production app's engine that starts on demand and has not started
- **When** a page whose definition carries `ModelsUseAvalonia` is loaded
- **Then** the engine starts (Avalonia's platform, with its UI dispatcher on the engine's thread) before the page's models are created, and they are created where the page is rendered, as for any page: on the request's thread when its plan renders it, on the engine's thread when the engine does (a post's on the engine's thread, SSR-944); when a page without it is loaded from its plan, its models are created on the request's thread and the engine does not start.

## Taken dispatcher

### ENGINE-291: An engine whose dispatcher another thread took refuses to start

- **Given** Avalonia's UI dispatcher already taken by another thread (an Avalonia object created there before the engine started)
- **When** the engine starts
- **Then** it fails at once with an `InvalidOperationException` that names that thread and says that a page's model created an Avalonia object outside Avalonia's thread before the engine started, instead of Avalonia's "The calling thread cannot access this object because a different thread owns it" from inside its platform's setup.
- **When** the engine that refuses to start renders for the web
- **Then** it leaves the process's platform as it was: `a:OnPlatform` still chooses the running operating system's value and never `Web`, so a desktop host that owns Avalonia's dispatcher in the same process keeps showing its own values (NATIVE-03); only an engine that takes Avalonia's thread loads XAML for the web.

## Engine nesting

### ENGINE-296: Queued engine jobs never run inside a jobs pump

- **Given** an engine job on Avalonia's thread that settles its page by pumping Avalonia's dispatcher from inside its run (as layout, probes and posts do), while two other engine jobs are queued behind it (a request's and a background one, the startup warm-up's compile)
- **When** it pumps
- **Then**
  - The work Avalonia posted during the job runs within that pump, and neither queued engine job starts until the running job has returned; they then run one at a time, the request's first.
  - Found measuring Aioros.Cosmo's dashboard-01 during the Gallery's warm-up (2026-10-27): a settle inside a post ran whole warm-up compiles nested in it, and those ran further jobs in their own settles, so posts waited 15 to 45 s.

*Precedent: React's scheduler, which keeps its own task queue apart from the browser's event loop and runs one task at a time.*

### ENGINE-297: Queued engine jobs never run inside a continuations pump

- **Given** an asynchronous engine job whose continuation, after an `await`, pumps Avalonia's dispatcher while another engine job is queued
- **When** the continuation pumps
- **Then** Avalonia's posted work runs within the pump and the queued engine job starts only once that continuation has returned to the dispatcher; while the asynchronous job waits between its continuations (a command awaiting its prompt), other engine jobs run.

### ENGINE-302: A full engine queue refuses the next request

- **Given** 256 requests' jobs waiting on the engine's thread (queued while a job runs)
- **When** one more request's job is queued
- **Then** it is refused at once with `EngineBusyException` and the 256 still run, while background work (the warm-up) is never refused: a flood of requests that need the engine would otherwise grow memory and make every such request wait without bound (the security audit's F3; precedent: ASP.NET Core's `ConcurrencyLimiter` queue limit).

### ENGINE-432: An engine job runs in the flow of whoever queued it

- **Given** a running job with its own value of an `AsyncLocal`, which queues a background job from one flow and a request's job from another, each flow holding its own value (as each request holds its own `HttpContext` for `IHttpContextAccessor`), and then pumps the dispatcher
- **When** the queued jobs run, started by the dispatcher jobs the running job posts again when it returns (ENGINE-296)
- **Then** each job sees its own flow's value: a job runs in the execution context captured when it was queued, never in that of whoever posted the dispatcher job that starts it (Avalonia's dispatcher operations carry their poster's context, and the engine's queue starts its jobs in its own order), so a page's command reads its own request's user.

*Precedent: WPF's and Avalonia's `DispatcherOperation` capture the poster's `ExecutionContext` and run in it; `Task.Run` and `ThreadPool.QueueUserWorkItem` flow it likewise.*

### ENGINE-433: Several hosts in one process share the engine

- **Given** a process that starts two web hosts with `AiorosApplication.CreateBuilder`, then stops the first and starts a third
- **When** each host is asked for a page its plans do not cover
- **Then** each answers with 200: the hosts share the process's one headless engine, started by the first that needs it and kept for the process, since Avalonia's UI dispatcher belongs to one thread for the life of the process and cannot start again once its thread has ended, each host keeping its own XAML sources.

*Precedent: Avalonia's own `HeadlessUnitTestSession`, one per process and shared by every test; WPF's and Avalonia's single `Application` per process.*

## Failure position

### ENGINE-306: A plan failure names its place in the XAML

- **Given** a page whose XAML holds an element that keeps its plan from being recorded
- **When** the page is compiled
- **Then**
  - The compiled page's `FailureAt` names that element's place in the app's XAML: the page's source (`Pages/keys/Page.axaml`), the line and the column Avalonia's XAML compiler records (`XamlSourceInfo`): the control being written when a writer fails the plan (a `KeyBinding` without a command, on its panel), or the control whose binding no slot reads when the plan is checked after writing (a bound `Tag`); a position inside a library's XAML (Avalonia's themes) is passed over for the nearest of the app's; a page whose plan is recorded has none.
  - XAML loaded at run time (hot reload, the engine's tests) records positions too.

*Precedent: TypeScript's and Roslyn's diagnostics, located at the span that caused them; Svelte's and Vue's template compilers, whose errors point at the template line.*

## Local field

### ENGINE-310: Inputs not bound are planned over the pages own state

- **Given** a page with value inputs not bound at all and not named (a check box, a toggle switch, a toggle button, a slider, a text box, a numeric up-down, a combo box and a list box of strings, outside any repeated view)
- **When** it is planned (decision "Systematic exploration of the trace")
- **Then** each records its own field kind over the page's own state (a local path, `@k`, holding its value's type and the value the trace saw) instead of no description; the page renders as Avalonia does with no post; and a post changing every one of them, answered by the plan alone (`PlanForms.ApplyAsync` within `LocalValues.Use`), leaves the models as they were and renders the page byte for byte as the engine renders it after the same post.

*Precedent: React's uncontrolled inputs, whose value is the input's own state, and Phoenix LiveView, where the client holds the value of an input the server does not own.*

### ENGINE-313: Only inputs written once read local paths

- **Given** a page whose root has no data context of its own under a layout's model, with a local toggle switch, and a list whose items, generated from strings, each hold a check box
- **When** it is planned
- **Then** the toggle switch reads a local path and the items' check boxes do not (their controls repeat for each item), while a list's own items written in the XAML (a list box item holding a check box) are written once and read local paths.

### ENGINE-315: Inputs only the visual tree holds read local paths

- **Given** a drawer page whose drawer header and drawer hold local inputs (a toggle switch, a check box), which the drawer page shows without making them its logical children, beside a local text box in its content page
- **When** it is planned
- **Then** each of the three reads a local path (the page's inputs are looked for in its logical tree, then in what only its visual tree holds that no template built); a template's own parts (a numeric up-down's text box) are not looked for.

### ENGINE-579: A named input another element reads posts as it changes, through the elements that pass it on

- **Given** a toggle named `friends` whose `IsChecked` a panel's `IsVisible` reads (`#friends.IsChecked`), a slider named `size` whose value a label reads with a `StringFormat` and a list's `Tag` reads, the list's items sizing themselves from that `Tag` (`RelativeSource AncestorType=ListBox`), and a check box no binding reads (Arcade Hub's friends toggle and tile-size slider)
- **When** the page is planned and a post turns the toggle off and moves the slider to 300
- **Then** the toggle's and the slider's fields carry `data-change`, so the browser posts them as they change as the desktop's bindings follow at once, and the check box's does not; the plan keeps the page, the list's `Tag` read through the slider's local path, and its answer equals the engine's: the panel hidden, `Tiles 300 px`, and each item 300 px wide.

### ENGINE-316: Named inputs and the bindings that read them share their local paths

- **Given** a page whose named local inputs other elements read (a toggle switch `more` whose `IsChecked` a text's `IsVisible` binds as `#more.IsChecked`, and a slider `level` that snaps to its ticks every 10, whose `Value` a progress bar binds as `#level.Value`)
- **When** it is planned
- **Then** the inputs and the bindings that read them share their local paths, so the page renders as Avalonia does with no post, and a post switching the toggle on and giving the slider 37, answered by the plan alone, renders byte for byte as the engine does after the same post (the text shown, the slider and the bar at 37: Avalonia snaps a slider to its ticks as it is dragged, not as its value is set, and a browser posts only its steps).

### ENGINE-317: Toggle split buttons and pips pagers are planned over the pages own state

- **Given** a page with a toggle split button and a pips pager of five pages, neither bound
- **When** it is planned
- **Then** each records its field over the page's own state (`toggle` and `page` over local paths) and the pager's previous and next buttons step its page (`page-step`, within its pages, as Avalonia's pager steps it), and a post switching the toggle and pressing next, answered by the plan alone, renders byte for byte as the engine does after the same post.

### ENGINE-318: A librarys selecting control is not the local state of the page

- **Given** a page with a library's selecting control that is not bound (a list of the test library's own type, whose selection the library may act, as Ursa's navigation menu navigates) beside an Avalonia list box, neither bound
- **When** it is planned
- **Then** the list box reads a local path and the library's control does not, so the plan never holds its value.

### ENGINE-320: Only inputs under a guaranteed theme hold the pages own state

- **Given** a page of inputs not bound (decision "Guaranteed scope, closed per control type", verified per page): a check box, a toggle switch and a text box under the Fluent theme, a toggle button whose control theme is the page's own (a `ControlTheme` for `ToggleButton` in the page's resources), a check box a style of the page moves when checked (`CheckBox:checked`) and one a style of the page bolds by its value (`CheckBox[IsChecked=True]`, a property selector)
- **When** it is planned
- **Then** all six read local paths, the first three under the guarantee and the other three marked outside it (`@k!~type`), so their posts are answered by the plan only once the page's verification has walked their domains (SSR-311, SSR-312): an input is guaranteed only under a guaranteed theme (Fluent, Aioros.Cosmo) with no style outside it that changes with its state, by a pseudo-class or by a property; nothing is set on any control while the page is compiled.

### ENGINE-321: Only inputs no code outside the guarantee observes hold the pages own state

- **Given** inputs not bound under the Fluent theme
- **When** their page is planned
- **Then** an input reads a local path only when no code outside Avalonia and the guarantee could observe it: a check box inside a panel of the app's own type that declares nothing but its constructor reads one; a check box inside a panel of the app's own type that declares a handler, one carrying an attached property of a library (the test library's), and a slider named `ratio` whose value a library control reads (`{Binding #ratio.Value}` on the test library's proportion decorator) record no description.

### ENGINE-325: An input another element writes back is not the pages own state

- **Given** a toggle button `toggle` whose `IsChecked` a split view binds two way (`IsPaneOpen="{Binding #toggle.IsChecked, Mode=TwoWay}"`) beside a check box no binding writes back
- **When** the page is planned
- **Then** the check box reads a local path and the toggle button records no description, nor does the split view's pane state it posts (NAVIGATION-112), their posts left to the engine: an input another element's binding writes back is not the page's own state, since that element changes it (the split view closing its pane), and the plan never takes it for a constant either.

### ENGINE-332: A list of equal items is not the pages own state

- **Given** a combo box whose items are equal two by two (`Two` and `Two`) beside one whose items differ
- **When** the page is planned
- **Then** the first records no description, its posts left to the engine, and the second reads a local path: Avalonia resolves a choice among equal items to the first of them (choosing the second shows the first chosen), which the page's own state, an index, would not

## Local domain

### ENGINE-322: Each local input type renders every value of its domain as Avalonia does

- **Given** each input type the plan holds the page's own state of (a check box, a three-state check box, a toggle switch with on and off contents of different widths, a toggle button, a toggle button showing an icon (whose color it inherits), a toggle split button, a list box and a combo box of three strings, a combo box with a placeholder and items of different widths whose content is aligned left (as Cosmo's select aligns it), a combo box with no width of its own, a tab control of three tabs, a slider, a text box, an auto-complete box, a numeric up-down, a calendar date picker, a date picker, a time picker and a pips pager) under the Fluent theme
- **When** each sampled value of its domain is set (each flag, each index and none, the two ends of a range and its middle, an empty, a short and a long text, two dates and two times)
- **Then** the plan's render of that value from the page's own state is byte for byte Avalonia's render of the control holding it: the type is closed over its domain.

### ENGINE-323: The domain walk reports what it cannot close

- **Given** the domain walk of `Aioros.Testing` (`LocalDomains.DisagreementsAsync`), which a library's or an app's tests call for each input type they ship
- **When** it walks a check box whose content is bound to a model that renders differently on every realization, a page that holds no local input (a bound text block) and a page whose plan is refused (an unbound key binding's command)
- **Then** it reports, in that order, each value of the check box's domain (`check=on`, `check=(none)`) with the position where the two renders part, `holds no local input`, and `not reusable:` with the plan's failure; it never reports a page closed over its domain when it could not walk it.

### ENGINE-324: Inputs that follow one another render every value and pair as Avalonia does

- **Given**
  - Pages whose local inputs other controls follow through bindings to them under the Fluent theme (a check box enabling a check box, `IsEnabled="{Binding #a.IsChecked}"`; a switch making a text box read-only; a check box showing a toggle button; a text box echoed by a text block; a slider shown by a progress bar; three independent check boxes; a check box enabling a combo box; a check box disabling a slider, `{Binding !#a.IsChecked}`; a chain of three check boxes, each enabling the next; a check box hiding a list box written before a slider; a check box disabling another, `IsEnabled="{Binding !#a.IsChecked}"`, both changed in one post; a switch enabling a second switch and showing a slider written after it, both switches turned on in one post; a check box hiding a tab control and showing a toggle button written after it, found by the generators in [#43](https://github.com/singularengine/aioros/issues/43); a switch hiding a slider written before a numeric box and showing a second switch after it, found in [#83](https://github.com/singularengine/aioros/issues/83); a switch hiding a text box written before a second switch it enables, both turned on in one post, found in [#84](https://github.com/singularengine/aioros/issues/84); a check box holding a tab control of two tabs, whose selected tab's line the plan placed at the tab's edges while Avalonia's render after a post placed it inset by the tab's padding, found in [#101](https://github.com/singularengine/aioros/issues/101) and closed by ENGINE-484)
- **When** `LocalDomains` posts each value of each input's domain and each pair of values of each two inputs
- **Then**
  - It reports nothing.
  - The plan follows a binding to a local input's value through its local path (a binding to an element is a constant of the page only when that element's value cannot change).
  - Describes the page's fields as the post leaves them while it writes the same fields (the page's local inputs are bound one at a time in Avalonia's order, the page described again after each that changes, so an input another enables or disables is bound as it then is, its posted value dropped while disabled; each input takes the value posted under the name the browser gave it, as the engine binds each control by the name it was written with, though an input another hides or shows shifts the names of those after it, and an input the browser did not show binds nothing).
  - Renders every value and pair as Avalonia does.
  - A text box whose watermark reads a check box (`Watermark="{Binding #a.IsChecked}"`) is not planned, its binding not followed, rather than written with the value the trace saw.

### ENGINE-326: A state style on the control itself renders every value as Avalonia does

- **Given** inputs a style of their page changes in a state on the control itself (`CheckBox:checked`, on a two-state and a three-state check box, `ToggleSwitch:checked` and `ToggleButton:checked` setting `Foreground`, `FontWeight`, `FontSize`, `Opacity`, `Margin` or `Padding`, the content inheriting the color)
- **When** `LocalDomains` walks their domains
- **Then**
  - It reports nothing: the control's own style is written as it is at rest and each state's change as a rule of that state (`.mk…:has(>input:checked){color:…}`), resolved by Avalonia's style system as the states' looks are, so the plan and Avalonia write the same bytes for every value instead of the style of the value the trace saw.
  - A check box's `Padding` in a state, which moves its content from its mark, is not among them: its page's verification leaves it to the engine.

### ENGINE-330: A style selecting an input by its value renders every value as Avalonia does

- **Given** inputs a style of their page selects by their value rather than by a state (`CheckBox[IsChecked=True]`, `ToggleSwitch[IsChecked=True]`, `ToggleButton[IsChecked=True]` setting `FontWeight` or `Foreground`, and `CheckBox[IsChecked=False]` setting `Opacity`)
- **When** `LocalDomains` walks their domains
- **Then** it reports nothing: while their looks are read in each state, a toggle holds the value of the state (`True` checked, `False` at rest, none indeterminate), so a property selector applies where `:checked` would and the state's rule carries its look; the input stays outside the guarantee (ENGINE-320), proven by its page's verification.

## Generated page

### ENGINE-327: No generated page under the guarantee disagrees with Avalonia

- **Given** pages generated from a grammar of the XAML Aioros writes (Avalonia's inputs under the Fluent theme, with classes, margins, bindings from one input's value to another's `IsEnabled` or `IsVisible`, negated or not, text blocks reading an input, styles of the page whose selectors name a type or a class with a state pseudo-class or a property and set its foreground, background, font, opacity, margin, border or padding, and control themes of the page), each from its own seed
- **When** each is walked by `LocalDomains` (every value of every local input, and every pair)
- **Then**
  - No page whose inputs are all under the guarantee disagrees with Avalonia.
  - Each page is counted as closed, refused (its plan not reusable, so the engine answers it), without local inputs, unwalked (an input whose domain holds one value), declined (the plan answers none of a value's posts, so the engine answers them).
  - Or outside the guarantee and disagreeing, which the run reports with its seed and its reduced page (ENGINE-328), a reduced page all of whose inputs are under the guarantee counting as a disagreement under it.
  - The run walks the seeds `FUZZ_SEED` onwards, `FUZZ_COUNT` of them (40 by default), and writes its report where `FUZZ_OUT` names, with its bugs beside it as JSON (`.json`, one entry per smallest failing page with its seeds and failure) for the scheduled run (`eng/run-generators.sh`, `.github/workflows/generators.yml`) to file as GitHub issues.

### ENGINE-328: A failing page is reduced to the smallest page that still fails

- **Given** a page that disagrees with Avalonia beside controls and styles that play no part in it (a text box a style bolds by its text, `TextBox[Text=x]`, among a check box, a slider, a toggle button and two styles of other types)
- **When** it is reduced
- **Then** the reduced page still disagrees and holds only the text box and its style: the reduction removes one element, attribute or style at a time while the page still disagrees, so each gap the generator finds is reported as the smallest page that shows it.

### ENGINE-331: No valid page from avalonias metadata under the guarantee disagrees with Avalonia

- **Given** pages generated from Avalonia's own metadata rather than from a grammar written by hand (any public control of `Avalonia.Controls` with a public constructor, nested as its content model allows: a panel's children, a content control's content, a decorator's child, a list's items, a text's text; each control given a few of its settable styled and direct properties, each with a value of its type: a flag, a size, a count, a text, an enum's member, a thickness, a corner radius, a brush), each from its own seed
- **When** each is loaded by Avalonia and, when Avalonia renders it, walked by `LocalDomains`
- **Then** a page Avalonia rejects (it fails to load or to render) is counted as invalid and judged no further; no valid page whose inputs are all under the guarantee disagrees with Avalonia; and the run reports the share of valid pages closed, refused with the reasons the plan gave (each reason counted, so the map of what the engine answers comes out of the run), without local inputs, or outside the guarantee and disagreeing, each reduced (ENGINE-328); the run walks the seeds `META_SEED` onwards, `META_COUNT` of them (30 by default), and writes its report where `META_OUT` names, with its bugs and crashes beside it as JSON (`.json`) as ENGINE-327's.

## Keyed list posts

### ENGINE-400: Items name their fields and buttons by key

- **Given** a bound `ItemsControl` of items with an `Id`, each holding a two-way `TextBox` and a button with a command
- **When** the page is rendered by the engine and by its plan (also read back from a plans file)
- **Then** both write the same page: each field's name and each button's value carry the item's key after the field's token (`f0~` and `0~` followed by 24 hexadecimal digits of a hash of the key's text, ENGINE-430), the same item giving the same key whatever its position, and a field outside the list carries none and is named by its structural id (ENGINE-465).

*Precedent: React's `key`; LiveView's stream DOM ids; Aioros's own repeated-view tokens (`{slot}-{item}.{id}`, GENERATOR-46).*

### ENGINE-401: An items identity comes from the list its ID or itself

- **Given** bound lists of items whose identity comes from `a:Web.ItemKey="Code"` on the list (over an `Id` the item also has), from an `Id` member, from the item itself (a string), and of items with none of these
- **When** the pages are rendered
- **Then**
  - The first's key follows its `Code`, the second's its `Id`, the third's the string, and the fourth's fields carry no key, stay numbered by position and bind by position as before.
  - A list of a template selector or of several typed templates takes its identity only from `a:Web.ItemKey`, since its items need not share a member.

### ENGINE-402: A post of an item no longer there binds and runs nothing

- **Given** a page written for the items `a`, `b`, `c`
- **When** a post carries a field and the button of `b` and the fresh list no longer holds `b`, or holds `a` no more so that `b` stands at another position
- **Then** the plan and the engine answer `PostStatus.Stale`, no field of any item is bound and no command runs.

### ENGINE-403: A reordered list is stale and the same list binds its own item

- **Given** a page written for the items `a`, `b`
- **When** a post carries a field and the button of `b` and the fresh list is `b`, `a` (reordered) or `x`, `a`, `b` (an item inserted before)
- **Then** the plan and the engine answer `PostStatus.Stale`, nothing is bound and no command runs
- **When** the fresh list is the page's
- **Then** `b` alone takes the typed text and its command runs, on both paths.

### ENGINE-404: A list that follows a posted field is looked at once that field is bound

- **Given** a page whose list depends on a field of the page outside the list (a filter text box posted with the rows it filtered)
- **When** a post from the filtered page carries the filter, a row's field and that row's button
- **Then** both paths bind the fields outside the list first and look at the list again before they bind its items: the row the browser showed takes the value and its command runs, with no `Stale`; when the list after that is not the page's either (the row is gone), the answer is `PostStatus.Stale`.

### ENGINE-574: A list that follows a field of another list's item is looked at once that field is bound

- **Given** a page whose rows depend on facets of a keyed list above them (a category's check box ticked above the products it filters, the lab's Catalog)
- **When** a post from the filtered page carries the ticked facet, a row's field and that row's button, the page written anew showing every row
- **Then** both paths bind the fields of the list items the post names by their keys and the page writes, then look at the rows again: the row the browser showed takes the value and its command runs, with no `Stale`; when the rows after that are not the page's either (the row is gone), the answer is `PostStatus.Stale` and nothing is saved.

### ENGINE-405: The field a post names as changed is not bound before the list is looked at

- **Given** a page whose list depends on a field the post names as changed (`_chg`, a filter whose new value is not the one the page was written for)
- **When** the post carries the rows the page showed
- **Then** the changed field is left out of the fields bound before the list is looked at: the rows the browser showed take their values on both paths, with no `Stale`, and the changed field is bound after them.

### ENGINE-406: A bare token binds by its position

- **Given** a keyed list
- **When** a post names a field or a button by its bare token, without a key (a page written before the keys, a post by hand)
- **Then** both paths bind it by its position as before and the post is not stale; a token whose key is not the item's at that token is stale (ENGINE-402).

### ENGINE-407: An items travelling state names its item

- **Given** a keyed list whose items carry a travelling state (`a:Web.State="IsExpanded"`)
- **When** the page is rendered
- **Then** each state's hidden input carries its item's key (`_s0~1a2b3c4d`, numbered within the item) and a post restores it into that item
- **When** the fresh list no longer holds the item at that state's position
- **Then** the answer is `PostStatus.Stale` and no state is applied to another item.

### ENGINE-408: Fields in a list boxs items name their item

- **Given** a `ListBox` bound to items with an `Id` whose template holds a text box and a button
- **When** the page is rendered by the engine and its plan
- **Then** both write the same page: the selection's own field stays `f0`, the item's field and button carry the item's key, and a post naming an item no longer there answers `PostStatus.Stale`, nothing bound and no command run, while the same list binds that item alone.

### ENGINE-409: Fields in a trees items name their item

- **Given** a `TreeView` bound to items with an `Id` and children, whose template holds a text box
- **When** the page is rendered by the engine and its plan
- **Then** every field carries a key made of its item's and its ancestors' (three items, three keys); a post naming a child no longer there answers `PostStatus.Stale` on both paths, and the same tree binds that child.

### ENGINE-410: A list whose shape changed refuses a post that names none of its items

- **Given** a region (the page, or a view's) that wrote a bound list and a field
- **When** it is rendered
- **Then** it ends with `<input type="hidden" name="_shape" value="{8 hex}.{first}">`: a digest of the items of its lists that write fields and the id of the first field written in a list
- **When** a post carries that mark and a field below the list, and the fresh list is shorter
- **Then** both paths answer `PostStatus.Stale` and nothing is bound, though the post names no item (rows with only unchecked boxes); the same list binds the field.

### ENGINE-411: A list that was empty on the page is a changed shape

- **Given** a page whose bound list was empty when written (its mark has no first field)
- **When** a post carries the mark and the list now has items
- **Then** both paths answer `PostStatus.Stale`, a field posted under a name an item now holds not being bound to it; when the list is still empty, the post binds as written.

### ENGINE-412: A list without identity is counted and warned of

- **Given** a bound list with posted controls whose items have no identity
- **When** the page is planned
- **Then**
  - The compiled page carries the warning `AIOROS033` naming `a:Web.ItemKey`, its names stay bare, and its mark counts the items: a post from a page with another count answers `PostStatus.Stale` on both paths.
  - A list of the same count whose items were replaced or reordered is not detected, since nothing identifies them, and binds by position: that is what the warning tells the author to fix.

### ENGINE-413: A keyed items state is written and restored from the plan

- **Given** a keyed list whose items carry a travelling state bound two way
- **When** the page is planned
- **Then** the plan stays reusable and writes each state in its item, numbered within it and named with the item's key (`_s0~1a2b3c4d`), as the engine does; a post restores it into that item through the plan and the engine, and a state of an item no longer there answers `PostStatus.Stale`.

### ENGINE-414: A refused post leaves the models as they were

- **Given** a post that is refused for its lists after the fields before them or its travelling states were bound to look at them (the filter of ENGINE-404 with the row gone, a state with a mark that differs)
- **When** both paths answer `PostStatus.Stale`
- **Then** the models hold the values they held before the post: a refused post leaves nothing on a model the app shares.

### ENGINE-415: A changed field before a list that follows it binds alone

- **Given** a page whose list follows a field before it
- **When** a post names that field as changed (`_chg`) and the list cannot be matched (the browser showed it for an earlier value the post no longer carries)
- **Then** both paths bind the changed field alone, no item's field, and answer the page; a changed field below a list whose shape changed answers `PostStatus.Stale`, since its name may stand for another control.

### ENGINE-416: A menu in a keyed item names its item

- **Given** a keyed list whose items hold a button with a menu flyout
- **When** the page is rendered by the engine and its plan
- **Then** the menu items' buttons carry the item's key, and a post pressing one of an item no longer there answers `PostStatus.Stale`.

### ENGINE-430: IDs chosen to collide are still different items

- **Given** a keyed list whose page wrote the item `40189`, and a list where the item `797186` now stands in its place (two ids whose 32-bit FNV-1a hashes are equal, as a person who chooses ids can construct offline)
- **When** a post from that page names its field and button
- **Then**
  - The post is refused as stale on the plan and on the engine and the other item takes nothing.
  - An item's key is 96 bits of SHA-256 (24 hexadecimal digits), so two ids cannot be made to collide.

*Precedent: Git's move from SHA-1 after a constructed collision; content-addressed names truncating a cryptographic hash.*

### ENGINE-434: A press in an item whose buttons changed is stale

- **Given** a keyed list whose item shows `Save` and `Delete` while it is idle and `Confirm delete` and `Cancel` while it asks, by a state the server holds, so a button of each set is written with the same token
- **When** a post from the idle page presses `Save` and the item now asks
- **Then** the plan and the engine answer `PostStatus.Stale` and no command runs: the region's shape mark counts the command each button of an item is bound to, so an item that wrote other buttons is a changed shape (ENGINE-410)
- **When** the item is still idle
- **Then** the post runs `Save` on both paths.

*Precedent: React's reconciliation compares an element's type as well as its key; LiveView's `phx-click` names the event it sends, not the button's position.*

## Container query

### ENGINE-417: A list traced in a container query counts its items once

- **Given** a bound list whose items hold a field, inside a container with a `ContainerQuery` (so the writer traces the container in each state of its query before it writes it)
- **When** the page is compiled
- **Then** the plan is reusable: the region's shape mark counts each item once on the engine as on the plan, a trace dropping the shape it added along with its fields.

### ENGINE-490: A layout that changes once its window is laid out is planned with a container query

- **Given** a layout (`Pages/QueriedShell/Layout.axaml`) holding a library `UserControl` (`l:Toolbar`) whose `Border` is a container (`Container.Name="toolbar"`, `Container.Sizing="Width"`) with a `ContainerQuery` (`max-width:1400`) hiding a text, an app's control that tells the layout's model the width of the window once it is laid out (`m:WidthWatcher`, as an app's width watcher does), and a side panel holding a `ScrollViewer`, shown while the model's window is wide; the page a `ScrollViewer` filling the outlet
- **When** the page is compiled, so the container's trace shows the window to lay it out
- **Then** the plan is reusable (no AIOROS010): Avalonia's render it is checked against is written again once the trace has shown the window, as the plan is, so both carry the viewport-fill classes (`vf`, `vs`) of the shown window's layout, the side panel's included; a compile that never shows the window writes Avalonia's render once.

*Precedent: React's hydration and Next.js's static generation check a render against one made from the same state, and a mismatch from state changed between them (`useEffect` reading `window`) is the app's to keep out of the first render; here the compile itself changes the state, so it renders again from the state it left.*

### ENGINE-418: A bound list in an unbound list counts in its region

- **Given** a bound list whose items hold a field, placed as a child of an `ItemsControl` with no `ItemsSource` of its own (Aioros.Cosmo's `c:CommandGroup` in a `c:Command`)
- **When** the page is compiled
- **Then** the plan is reusable and the list counts in its region's shape on the engine as on the plan: only a list inside an item of another bound list is a hierarchy, which the plan writes as one tree.

### ENGINE-431: A bound class a container query hides keeps its look in the plan

- **Given** a container with a `ContainerQuery` (`max-width:520`) hiding `TextBlock.older`, holding a list whose items are texts with `Classes.older` bound to their item (some items older, some not), and a `:nth-child` style in scope (as Aioros.Cosmo's theme has), so the plan learns the items from stand-in lists built again for each write
- **When** the page is compiled and rendered for models whose older items differ
- **Then** the plan is reusable and writes what Avalonia renders for each model: an older text takes the look that hides it under the query and a newer one its plain look, though the stand-in lists build new texts for each write (ENGINE-440).

### ENGINE-441: A list item a :nth-child style changes keeps its breakpoint look in the plan

- **Given** a container with a `ContainerQuery` (`max-width:520`) hiding `TextBlock.older`, holding a list whose items are texts with `Classes.older` bound to their item, and a style `ContentPresenter:nth-child(1) TextBlock` that makes the first item's text bold, so the item's body differs by position
- **When** the page is compiled and rendered for models whose older items differ
- **Then** the plan is reusable and writes what Avalonia renders for each model: the first text is bold, and an older text in any position takes the look that hides it under the query, since the traces learn the item at each position from stand-in lists, named by their list and position, as the final write does.

### ENGINE-442: A bound table's cells styled under a narrow flag are planned

- **Given** a library panel with `a:Web.Flag` and `a:Web.Breakpoint="600"`, a `:nth-` style in scope, a style giving `Button.touch` under the panel's narrow state a height of 44 px, and a `TableView` bound to a list whose cell template holds a `Button.touch`
- **When** the page is compiled and rendered for models with two rows and with one
- **Then** the plan is reusable and writes what Avalonia renders: the cell's button carries the class whose rule under `@media (max-width:599.98px)` gives it a height of 44 px, though the table realizes its rows again to learn its rows' looks by position, since each row is named by its table and its index for the panel's traces and final write.

### ENGINE-443: An empty bound list under a panel's flags is planned with no item

- **Given** a library panel with `a:Web.Flag` and `a:Web.Breakpoint="600"`, a `:nth-` style in scope, and an `ItemsControl` inside it bound to a list that is empty when the page is compiled, whose item template declares its `x:DataType`
- **When** the page is compiled and rendered for the empty list and for a list with one item
- **Then** the plan is reusable and writes what Avalonia renders: no item for the empty list, though the panel's traces realize the stand-in item the list learns its template from (ENGINE-19), and the item's body for the filled one.

### ENGINE-444: A library control's bound content is a slot

- **Given** a library's content control (`Advisory`, shaped as Aioros.Cosmo's `c:Alert`) whose `Content` is bound to the model's text and only shown by its template (`<ContentPresenter Name="PART_Description" Content="{TemplateBinding Content}" />`, visible through `{TemplateBinding Content, Converter={x:Static ObjectConverters.IsNotNull}}`), and one (`Pill`, shaped as Aioros.Cosmo's `c:Badge`) whose template shows it with no visibility of its own
- **When** the page is planned and rendered, also after the plans file, for other texts and for a null text, with the text null or set when the page is compiled
- **Then** the plan is reusable and each render writes Avalonia's, with no `PlanMissException`: the content, a property it inherits from Avalonia, is a slot of its binding as its own `Title` shown the same way is (ENGINE-218), kept because a second trace with another value set above its binding records the same plan; the presenter that shows it is written for a text and for a null, the case the compiled model does not hold traced with a value set above the binding, so a text null when the page is compiled is written, and a null writes no text, as Avalonia builds no text block for it.

### ENGINE-489: A dialog header's bound description keeps its label id in the plan

- **Given** a library's dialog marked for the browser whose surface shows a library header (`Heading`, shaped as Aioros.Cosmo's `c:DialogHeader`: a semibold title presenter and a description presenter bound to `Description`, visible through `{TemplateBinding Description, Converter={x:Static ObjectConverters.IsNotNull}}`), its `Title` and `Description` bound to the model's texts
- **When** the page is compiled with the dialog open and the description set, or null, and rendered, also after the plans file, for other descriptions and for a null one
- **Then** the plan is reusable and each render writes Avalonia's: the dialog is `aria-labelledby` its title and `aria-describedby` its description, whose text carries `id="dlg1-description"` though the header's presenters were rebuilt to trace other values (ENGINE-444), since a text a presenter builds is named by its presenter; a null description writes neither the description nor `aria-describedby`, which the plan writes while the description is set.

### ENGINE-511: A dialog header under a data context of its own is planned in its scope

- **Given** a library's dialog marked for the browser whose surface holds a panel with a data context of its own (`DataContext="{Binding Author}"`), and in it a library header (`Heading`, shaped as Aioros.Cosmo's `c:DialogHeader`) whose `Title` and `Description` are bound to that context's texts, as Aioros.Cosmo's Gallery's `dashboard-01` drawer does
- **When** the page is compiled with the dialog open and the context set, or null, and rendered for another context
- **Then** the plan is reusable: the dialog's labels do not read the header's bound texts while the plan is still in the dialog's scope, which failed the plan with `Heading.Description: the data context is not the current scope`, and the header's texts are slots of their own scope. With the context set when the page is compiled, each render, also after the plans file, writes Avalonia's. With it null, the header's texts are written for a later context, and the dialog's `aria-labelledby` and `aria-describedby` are left out, since the header held no text to name (ENGINE-489 plans them for a header in the dialog's own scope).

## Design reload

### ENGINE-447: A reload that does not load names its line and column

- **Given** a page source reloaded with XAML that does not load
- **When** the XAML is cut off (`<UserControl`), has no root element (an empty text), closes a tag it did not open, names a type or a property that does not exist, holds a value its property cannot take, or gives two elements the same name
- **Then** the reload returns the loader's message with the line and column it names, counted from 1: the place the parser stopped, the element whose type, property or value failed, the second element with the repeated name, and line 1, column 1 for a text with no root element; the previous XAML stays.

*Precedent: Vite's error overlay and Next.js's, which name the failing file with its line and column; Visual Studio's XAML Hot Reload, which lists each XAML error with its line and column.*

### ENGINE-448: A reload that fails when laid out keeps the last valid XAML

- **Given** a page source reloaded with valid XAML
- **When** it is reloaded with XAML that loads but fails once its controls are attached and laid out (a control that throws while it is measured)
- **Then** the reload returns the failure's message and the page keeps rendering the last valid XAML, instead of failing on its next render.

*Precedent: React Fast Refresh, where a module with an error does not run and the app keeps the last working version until the error is fixed.*

### ENGINE-508: The first answer after a reload keeps a control's entrance

- **Given** a page source reloaded with XAML holding a control that sets its starting look and its transitions when it is built and moves to its settled look once attached (a border from opacity 0 and 95% scale, as an overlay enters)
- **When** the page is answered right after the reload, as a save or a pushed edit is answered
- **Then** its CSS has the control's entrance as `@starting-style`, as a full render of the same text has, since the reload checks the text on a control of its own and the page's render builds a new one, instead of being handed the checked control, already attached, whose transitions had ended ([#134](https://github.com/singularengine/aioros/issues/134)).

*Precedent: React Fast Refresh, which re-runs a changed module and mounts what it renders afresh rather than reusing elements a check produced.*

### ENGINE-512: A pushed text is compiled once

- **Given** a page whose text a design tool pushed, which loads and lays out
- **When** the page is rendered again and again, and posted to, with the same text
- **Then** each render and post builds the page from the type Avalonia's runtime loader emitted when the push compiled it, and the text is compiled no more; a push of another text compiles that text once, and its renders build from it.

*Precedent: a compiled page's loads, which build from the type the build's XAML compiler emitted; Avalonia's runtime loader builds a text it compiled the same way (`__AvaloniaXamlIlBuild`, or `__AvaloniaXamlIlPopulate` through a class's populate override). Issue #170: each engine post of a design check compiled the pushed page again, about 50 ms of each post on the Gallery's `/controls/items`.*

### ENGINE-513: A pushed page shows a control of its own, not the one its push laid out

- **Given** a pushed page whose table's column header holds a check box (`<TableViewColumn.Header><CheckBox /></TableViewColumn.Header>`)
- **When** the page is rendered right after the push, which laid the page out to validate it
- **Then** it renders with the check box in its header, from a page built for the render: the page the push laid out is not shown again, since its header's presenter still held the check box, and showing it failed with "The control CheckBox already has a visual parent ContentPresenter (Host = TableViewColumnHeader)".

### ENGINE-449: A save read while it is written reports no failure

- **Given** a saved `.axaml` file being reloaded (`SavedXaml.ReloadAsync`)
- **When** it is read while empty, as an editor that truncates the file before writing it leaves it
- **Then** nothing is reloaded and no failure is reported
- **When** the text read does not load, and the file holds another text by the time the failure is known (the editor was still writing)
- **Then** the newer text is reloaded instead and only its outcome is reported
- **When** the file still holds the text that failed
- **Then** the failure is reported.

*Precedent: chokidar's `awaitWriteFinish`, which Vite's watcher offers, holds a change until the file stops changing; here no timer is involved: the failure is only reported for the text the file still holds.*

### ENGINE-507: Reloaded XAML does not keep every compiled type alive

- **Given** a page source reloaded 96 times, each time with a different text, as a design session pushes it
- **When** the reloads are done and the garbage collector has run
- **Then** the page renders the last text, and the types the run-time XAML compiler built for the source's older texts are freed: at most one loader's worth of them (32 compiles) stays alive, where every one of the 96 stayed before (Avalonia's run-time loader adds each compile's types to one dynamic module it keeps for the life of the process)
- **And** the loader is replaced after every 32 compiles, so a design host's memory stays bounded however many texts it is pushed (issue #175).

*Precedent: .NET's collectible assemblies (`AssemblyBuilderAccess.RunAndCollect`, which the loader already uses), freed once nothing references the assembly or its types; HotAvalonia and Visual Studio's XAML Hot Reload restart the compiler's state rather than keep every edit's types.*

### ENGINE-522: A template built before the loader is replaced still builds

- **Given** a pushed page whose `ItemsControl` has a `DataTemplate`, loaded and still held (as a page the engine keeps between design answers, and updates in place on the next push)
- **When** 32 more texts are compiled, so the run-time loader is replaced, and the garbage collector has run
- **Then** the module that compiled the page stays alive while the page does, and its template still builds its item
- **And** a held template never calls the freed code of a replaced loader, which ended the design host with `SIGSEGV` after about 33 pushes of a page with a template.

*Precedent: Avalonia's loader builds a template's content through a function pointer (`XamlIlRuntimeHelpers.PointerDeferredContent`, a `delegate*`), and .NET keeps a collectible assembly alive only through managed references (its `Assembly`, its types, their instances, delegates), never through a function pointer; a `ConditionalWeakTable` ties the module's lifetime to the root every such template holds, as .NET ties a value's lifetime to its key.*

### ENGINE-450: A reloaded page resolves the types of the app's referenced assemblies

- **Given** an app whose page names its view model and its view through `using:` namespaces of the class libraries the app references, one of them a namespace the app's own assembly also defines types in (as its generated sources do)
- **When** the page's text is reloaded (an edit pushed, or saved)
- **Then** each `using:` namespace is resolved against the assembly that defines the types the page uses through it, the app's own first, then the assemblies it references, as the build's XAML compiler resolves them, so the page loads and shows; a namespace no referenced assembly defines stays as written.

*Precedent: Avalonia's run-time loader looks a namespace without an assembly up only among the assemblies already loaded when its type system was built (XamlX `SreTypeSystem.FindType(name)`), and one with an assembly through `Type.GetType`, which loads it (`FindType(name, asm)`); the build's XAML compiler resolves `using:` against the project's references.*

## Incremental design render

A development answer after an edit of a page's own XAML swaps only the changed part of the kept page instead of rendering the whole page again. The answer is always the same as a full render of the new text: the full render is every test's oracle.

### ENGINE-451: An edit inside a page swaps only the element it changed

- **Given** a page answered in development, then reloaded with an edit inside one element (a text changed, an attribute added)
- **When** the page is answered again
- **Then** the answer swaps that element's controls in the page's kept window, keeps every other control of the page and its layout, and is the same, byte for byte, as a full render of the new text.

*Precedent: React's reconciliation keeps a component whose type and position did not change and replaces the subtree under one that did; Blazor's render tree diff (`RenderTreeDiffBuilder`) applies only the frames that changed.*

### ENGINE-452: Edits in two places swap the closest element holding both

- **Given** a page answered in development
- **When** it is reloaded with edits in two sibling elements and answered again
- **Then** the answer swaps their closest common element only, and is the same as a full render of the new text.

### ENGINE-453: An element whose type, or whose children, changed is swapped whole

- **Given** a page answered in development
- **When** it is reloaded with an element of another type in an element's place, or with a child added to or removed from a panel, and answered again
- **Then** the answer swaps the element whose type changed, or the panel whose children changed, and is the same as a full render of the new text.

*Precedent: React replaces the subtree when an element's type changes at a position, and a list's parent when its children change without keys.*

### ENGINE-454: An edit inside a template swaps the control that owns the template

- **Given** a page with a list whose items come from an item template, answered in development
- **When** it is reloaded with an edit inside the template and answered again
- **Then** the answer swaps the list, the control the template belongs to, and is the same as a full render of the new text.

### ENGINE-455: An edit that cannot be isolated renders the whole page

- **Given** a page answered in development
- **When** it is reloaded with an edit of its root element, of its resources, of a named element (`x:Name`), or of a binding that reads a named element (`ElementName`, `#name`), and answered again
- **Then** the answer renders the whole page in a new window, and is the same as a full render of the new text.

*Precedent: React Fast Refresh remounts a component it cannot update in place, rather than risk a wrong state.*

### ENGINE-456: An edit of a layout or of the application's looks renders the whole page

- **Given** a page with a layout, answered in development
- **When** the layout is reloaded with an edit, or the application's styles are reloaded, and the page is answered again
- **Then** the answer renders the whole page in a new window and is the same as a full render.

### ENGINE-457: A kept page shows the new request's models

- **Given** a page answered in development with one model
- **When** it is answered again with another model, with or without an edit of the page in between
- **Then** the answer shows the new model and is the same as a full render with it.

### ENGINE-458: The shell is not laid out again when only the page changed

- **Given** a page in a layout whose shell holds a library's modal (`a:Web.Modal`) and a control that counts its measures, answered in development
- **When** the page is reloaded with an edit inside it and answered again
- **Then** the shell's control is not measured again, neither for the page nor for each of the modal's variants, and the answer is the same as a full render.

*Precedent: Phoenix LiveView's change tracking renders again only the parts of a template whose assigns changed; the rest of the page stays as sent.*

### ENGINE-459: A page whose earlier text is unknown is rendered whole on its first edit

- **Given** a page compiled with the app, answered in development
- **When** its XAML is reloaded for the first time and the page is answered
- **Then** the answer renders the whole page, since the text it was built from was never read; the next edit is swapped.

### ENGINE-460: A kept page writes the entrances of its first render

- **Given** a page with a control entering through a transition, answered in development
- **When** it is answered again with no edit, and after an edit beside the control
- **Then** each answer writes the control's entrance (`@starting-style`) as a full render does, though its transition ended in the kept window, and is the same as a full render.

### ENGINE-461: An edit inside a page writes only the element it swapped

- **Given** a page answered in development
- **When** it is reloaded with an edit inside one element (a text changed, a weight that adds a rule to the sheet) and answered again with models of the same values
- **Then** only the swapped element's controls are written: its body takes the old element's place in the last answer, the rest of the page's HTML is not written again, and the body and the sheet are the same, byte for byte, as a full render's
- **When** it is answered again with no edit
- **Then** nothing is written, and the answer is the same as a full render.

*Precedent: Phoenix LiveView's diff tracking sends only the dynamic parts whose assigns changed; React reconciles only the subtree under a changed element.*

### ENGINE-462: A swap that changes the rest of the page writes the whole page

- **Given** a page answered in development
- **When** it is reloaded with an edit inside one element and answered with models whose values differ, or the edit changes the element's size, or the element is a field (a form input numbered with the page's other fields)
- **Then** the element is swapped but the whole page is written again, and the answer is the same as a full render.

### ENGINE-463: Kept pages are bounded, the one answered longest ago leaving first

- **Given** an engine keeping at most two pages (`Aioros:KeptPages`, 4 by default), after a reload
- **When** three pages are answered in turn
- **Then** the first page's window is closed and no longer kept, and its next answer renders the whole page in a new window, the same as a full render.

### ENGINE-464: A new list equal to the last one is not a change

- **Given** a page answered in development whose lists (`ItemsSource`) are bound to the model, one of strings and one of records
- **When** it is reloaded with an edit inside one element and answered with a new model whose lists are new instances holding equal items (each item's own equality, a record's by value)
- **Then** only the swapped element is written, and the answer is the same as a full render
- **When** it is reloaded with an edit inside one element and answered with a model whose list of records really changed, outside that element
- **Then** the element is swapped but the whole page is written again, and the answer is the same as a full render
- **When** it is reloaded with an edit of the element holding the list of strings and answered with a model whose list of strings really changed
- **Then** that element is swapped with its new list, the rest of the page is not written again, and the answer is the same as a full render.

*Precedent: React's `memo` compares props with `Object.is` and Elm's `Html.Lazy` compares arguments by reference, so a new array of the same items renders again there; a design reload rebuilds the model on every request, so Aioros compares lists by their items, as `SequenceEqual` does.*

## Field identity

### ENGINE-465: A field keeps its name when a control before it is hidden or shown

- **Given** a page with a check box bound to `ShowExtra`, a text box shown only while `ShowExtra` is true, and a second check box bound to `Danger` written after it
- **When** the page is written with `ShowExtra` false and again with it true
- **Then** the second check box carries the same field name in both renders, and no two fields of either render share a name.

### ENGINE-466: A post from a page whose shape the server no longer writes never binds into another control

- **Given** the same page, written with `ShowExtra` true and the text box holding `hello`
- **When** the browser posts that form (the first check box on, the text box's value, the second check box off) to models whose `ShowExtra` is false
- **Then** `ShowExtra` is true, `Danger` stays false, and the text box's value is bound only into `Extra`, never into another control.

## Field lookup

*Precedent: a router resolves only the path a request names (`matchit`, React Router's `matchRoutes`), never every route; Blazor and React name a form's fields from their place in the source or the tree (sequence numbers, `useId`), which is what lets a post's names be looked up where they stand. The lookup falls back to the page's write whenever the tree cannot answer exactly, as Next.js falls back to rendering a route its cache cannot serve.*

### ENGINE-494: A post whose names all stand on the page is bound without writing the page

- **Given** a page with a shown text box, an unchecked check box and a button running a command
- **When** the browser posts the text box's value and presses the button
- **Then** the lookup names the text box and the button as the page's write names them, without writing the page, and the post binds the value and runs the command once.

### ENGINE-495: A posted name the shown page does not hold is left to the page's write

- **Given** the same page written with the text box shown, and models whose text box is hidden now
- **When** the browser posts the text box's value
- **Then** the lookup names nothing, and the post, bound as the page's write binds it, leaves the hidden box's value as it was.

### ENGINE-496: A checked box the post leaves out is left to the page's write

- **Given** the same page with the check box checked in its models
- **When** the browser posts the form without the check box, as it does once the visitor unchecks it
- **Then** the lookup names nothing, and the post unchecks the box's value.

### ENGINE-497: A lookup checked against the page's write fails on a field the write does not name

- **Given** the lookup checked against the page's write, and a lookup naming the hidden text box, which the write leaves out
- **When** the two are compared
- **Then** the check fails, naming the field and saying the write names nothing there.

### ENGINE-514: A lookup checked against the page's write fails on a list the write numbers otherwise

- **Given** a page with a bound table whose header and cells hold check boxes, the lookup checked against the page's write, and a lookup that numbers the header's check box as an item of a list
- **When** the two are compared
- **Then** the check fails, saying the field is in a list where the write's is not, that the lists' mark differs from the write's, and naming each field the write numbers in its lists that the lookup does not hold.

### ENGINE-515: A post to a table is bound without writing the page

- **Given** a page with a text box, a bound table, unkeyed, whose header holds a check box and whose rows hold a check box each, so the write numbers them in write order (`f0` the header's, then one per row) and marks the page's lists (`_shape`), a read-only grid of a text column and a template column showing a text, a list without fields, and a list box whose items show a text in a panel
- **When** the browser posts the page's form with a row's box checked
- **Then** the lookup finds the post's fields on the realized page: every field of the table, its header's first, then each row's, as the write numbers them, and the text box the post names, with the same mark of the lists; the post checks that row's item and no other.

*Precedent: the router resolves only the path it is asked for (ENGINE-494); here the table's numbering follows `CollectionWriters` (headers, then each row's cells column by column), and the post's own `_shape` proves the lists are the ones the page wrote (issue #170).*

### ENGINE-516: A table the lookup cannot number as the write does is left to the write

- **Given** a page with a bound table
- **When** a post carries the mark of a page whose table held fewer rows, or the table's cells hold a button, or a field a binding hides, or a list before the table holds fields the write numbers first, or a grid beside it holds a check box column
- **Then** the lookup names nothing and the page's write binds the post, so no post binds a field the write would not: the lookup stands only when the post's mark of the lists, including the number of the first field in them, is the one it computes.

### ENGINE-517: A table a binding hides is left to the write

- **Given** a page with a bound table whose cells hold check boxes, inside a container whose `IsVisible` is bound to the model and false, so the write writes none of its fields
- **When** a post names two of its rows' check boxes, with the names and the lists' mark a render that showed the table wrote
- **Then** the lookup names nothing, the page's write binds the post, and no row is picked: a field the lookup numbers in a table must be shown up to the window, as a field outside it must be (ENGINE-495), so a forged post cannot bind a field the visitor is not shown.

*Precedent: ENGINE-495, a name the shown page does not hold is left to the write; the security delta audit of 2026-12-12 for 0.1.0-preview.13 found the table's walk checked visibility only up to a cell's content.*

### ENGINE-519: A post found without writing the page binds a list's selection into every item

- **Given** a page with a multiple-selection list box whose items are written in the XAML, the first and the third selected, alone or after a bound table whose fields the post names in write order, and posts that are not checked against the page's write
- **When** the browser posts the list box's field with only the first item
- **Then** the lookup names the post's fields, and the answer shows the first item selected and the third not: the lookup realizes every item of the page's lists before binding, as the write does, so no item the panel had not realized keeps its own selection and selects itself again when the answer is written.

*Precedent: the write realizes each list's containers before writing them (`ItemParts.Containers`); Avalonia's `SelectingItemsControl` takes a container's `IsSelected` into its selection when it prepares the container, so a selection set before the containers exist is overridden by them. The off-plan crawl of 0.1.0-preview.13 found the Gallery's `/controls/items` posts left to the engine, the local proof seeing the third item checked.*

## Pages mounted ahead

*Precedent: a connection pool opens connections ahead of the requests that use them and bounds them by count (ADO.NET's `Max Pool Size`, Npgsql's `MaxPoolSize`); a page here is used once, as a pooled connection is reset before reuse, so nothing a visitor did reaches the next.*

### ENGINE-498: A post takes a page mounted ahead for it and binds its own models there

- **Given** an engine keeping one page mounted ahead per page, and a page with a text box, a check box, a bound list and a button already posted to once
- **When** a post with models of its own arrives
- **Then** it takes the page mounted ahead, binds its value and runs its command on its own models, and answers the same page a page mounted for it answers; once it is answered the engine mounts the next page ahead, so one is kept again.

### ENGINE-499: Pages mounted ahead are bounded in all and set per page

- **Given** an engine keeping one page ahead per page, none for one page, and at most two in all
- **When** three other pages are posted to, then the page set to none
- **Then** the engine keeps one page after the first post and two after each of the others: the second's and the third's, the first's having left when the third's was mounted, and never one for the page set to none.

### ENGINE-506: A page mounted ahead carries nothing of the post that triggered it

- **Given** an engine keeping one page mounted ahead per page, and a page holding a control that records, when attached, the culture, an ambient value of its flow (as `IHttpContextAccessor` holds the request and its user) and `PostScope.Current`
- **When** a post in `es` by one visitor, in a scope of its own, is followed by a post in `en` by another
- **Then** the first post's own page records `es`, its visitor and its scope; the page mounted ahead after it, which the second post takes, and the one mounted after the second record the invariant culture, no visitor and no scope, since the engine mounts them outside the flow of the post that triggered them, as the live prompts' expiry timer is created (finding L3 of the 2026-12-12 security delta audit).


## Live prompts

*Precedent: Blazor Server keeps a circuit's components and the service scope its `CircuitFactory` opened with `CreateAsyncScope` alive between a visitor's events, for a bounded count and time once disconnected (`DisconnectedCircuitMaxRetained`, `DisconnectedCircuitRetentionPeriod`); a post here falls back to replaying the prompt's steps (ENGINE-145) whenever the page is not kept, so no visitor needs to come back to the same server.*

### ENGINE-500: A prompt left open stays live and its next step runs only there

- **Given** an engine with live prompts, and a post in a service scope of its own whose command opens a prompt and waits on it
- **When** the engine answers it, then the prompt's next post carries the `_live` and `_prompt` the dialog wrote and presses the prompt's button that closes it
- **Then** the dialog carries a hidden `_live` of 32 hexadecimal digits and the engine keeps one live page; the next post runs only its own step on that page, so the waiting command resumes on the models it opened the prompt with (asked once, answered once) while the second post's own models are left untouched; its outcome carries the first models, writes the page a replay of the same steps writes, and the engine keeps no live page after it.

### ENGINE-501: A post a live prompt cannot take is replayed

- **Given** a live prompt kept by the engine
- **When** a post sent by another visitor than the one who opened the prompt (`PostScope.Visitor`, SSR-494) carries its `_live` and its steps, a post names no page the engine keeps in `_live`, carries a `_prompt` other than the one the live page wrote, or runs without a service scope of its own
- **Then** each is replayed on a page mounted for it, its own models asked and answered once, the opener's command left waiting, and the live page stays kept for the post it was written for: a `_live` that leaks from one visitor's answer is no capability for another (finding L4 of the 2026-12-12 security delta audit).

### ENGINE-502: Live prompts are bounded in count and idle time

- **Given** an engine keeping at most two live prompts, idle for at most three minutes on its `TimeProvider`
- **When** three prompts are left open, then the clock moves past the idle time
- **Then** the third evicts the one used longest ago, whose service scope is disposed, two are kept, and once the time passed both are let go with their scopes disposed and none is kept.

### ENGINE-503: The post that closes a live prompt owns its scope

- **Given** a live prompt kept with the service scope of the post that opened it
- **When** a post in a scope of its own closes the prompt
- **Then** the live page's scope is not disposed until the closing post's scope is, since the answer is written from the models it holds.

## Fast path parity

*Precedent: pairwise (combinatorial) testing covers every pair of parameter values in a few runs (NIST's covering arrays, Microsoft's PICT), as most interaction faults involve two factors.*

### ENGINE-504: The fast paths answer as a page mounted for the post does

- **Given** the six rows of a pairwise covering array over a page mounted ahead (off, on), a post in a scope of its own (off, on), the page (a form; a list of check boxes beside a text box; a toggle switch and an expander), the post (fields changed; a button pressed) and the theme (light, dark), with every field lookup checked against the page's write
- **When** each row's post is answered by an engine on those paths and by one mounting a page for it with neither
- **Then** both write the same page and leave the same models, and the rows with a page mounted ahead took one.

## UI state across posts

*The fixture app `tests/Apps/Dispatch` has the UI state of a real app of about 73,000 lines: open sheets and dialogs, a lightbox, filters, grouping, search, three paged lists, a selected row, sets of checked ids and inspector tabs, over data from in-memory fakes of its data-source interfaces. Its pages name none of it: the framework carries its view models' state (GENERATOR-460); they listed it in `a:Web.Keep` (GENERATOR-412) until 2026-12-26. Before `a:Web.Keep` the app serialized it by hand into a string bound to an attached property of its own named in `a:Web.State`, which is now refused (GENERATOR-416).*

### ENGINE-520: A page's kept state survives stateless engine posts

- **Given** each of the fixture app's six pages (overview, inventory, orders, an order, technicians, reports), naming no `a:Web.Keep`, its view models in a referenced project, served by the web target with the engine answering every post, its view model created anew from the fakes' data for every request
- **When** a visitor presses a sequence of the page's buttons (filters, grouping, next pages, a row's select and check buttons, a tab, a sheet's or a dialog's open button), each pressed in the last answer and posted with that answer's inputs
- **Then** every post is answered by the engine with 200, and the last answer shows the state every earlier press set (the filters, the page numbers of each list, the checked set, the selected row's inspector on its tab, the open sheet or dialog).

### ENGINE-521: A page's kept state survives stateless planned posts

- **Given** the same pages and presses, served by a web target whose engine does not run commands, so the page's plan answers its posts
- **When** each press is posted from the last answer
- **Then** no post reaches the engine, every post answers 200, and the last answer shows the same state as the engine's.

## Hit testing

*Precedent: Avalonia's hit test, whose filter (`InputExtensions.InputHitTest`, `IsHitTestVisible`) leaves out a visual "and all its children" when it refuses it, so a descendant cannot take the pointer back; the web's `pointer-events:none`, which lets the pointer through to what is under the element (CSS Basic User Interface, `pointer-events`), applied to the descendants with `!important` since an author's `pointer-events:auto` on a descendant would otherwise take it back. Found by a chess app whose overlay, hidden with `Opacity` 0 and `IsHitTestVisible="{Binding IsOver}"`, swallowed every click on the board under it on the web.*

### ENGINE-543: A control hit testing skips lets the pointer through

- **Given** a grid holding a button and, over it, a `Border` with `IsHitTestVisible="False"` and a background holding a text, a button and a slider (whose thumb the web writes with `pointer-events:auto`), beside a `Border` with `IsHitTestVisible="True"`
- **When** the page is compiled
- **Then** the border that hit testing skips, and only it, carries the class whose rule is `.nht,.nht *{pointer-events:none!important}`, so the pointer passes through it and every descendant to the button under it as on the desktop, keyboard focus untouched; a control hit testing reaches writes no such class and a page without one writes no such rule.

### ENGINE-544: A bound hit test is planned as Avalonia hits it

- **Given** the chess app's overlay over a board button: a `Border` with `Classes.shown="{Binding IsOver}"` and `IsHitTestVisible="{Binding IsOver}"` whose style hides it with `Opacity` 0 and a transition until it is shown, a `Border` with `IsHitTestVisible="{Binding !IsOver}"` and one with `IsHitTestVisible="{Binding !!Winner}"` (an object: null, text or a number)
- **When** the page is compiled and its plan, and the plan read back from a plans file, render a game being played, a game over and a game whose winner is a number
- **Then** the plan is kept and writes for each model what a page compiled with it writes: the hidden overlay lets the pointer through to the board and the shown one takes it, the negated border the other way around, and the doubly negated one follows the winner converted as Avalonia's logical not converts it.

### ENGINE-570: A box that draws nothing lets the pointer through to what is under it

- **Given** a grid holding a button and, over it, a `Panel` without a background holding a button, a `Border` without a background or a border brush, an `ItemsControl` whose panel is a `Canvas` without a background and whose items are texts, and an app's own `Control` with no visuals (the lab's toaster); beside them a `Panel` with `Background="Transparent"`, a `Border` with a border brush, a `ScrollViewer` and a `StackPanel` with `a:Web.Href`
- **When** the page is compiled
- **Then** the panel, the border, the items control's boxes (its own and its canvas) and the app's control each carry the class whose rule is `.eb>*{pointer-events:auto}.eb{pointer-events:none}`, so the pointer passes through each box to the button under it while their children take it back; the transparent panel, the bordered border, the scroll viewer, the link and a drop target (`DragDrop.AllowDrop`, which a web drop zone takes on its whole box) carry no such class.

*Precedent: Avalonia's hit test reaches only a visual that drew something under the pointer (the composition visual's draw list), so `Panel` with a null `Background` is passed through and `Background="Transparent"` is the idiom that makes one hit; the web's `pointer-events:none` on the box with `pointer-events:auto` on its children. Found by the lab's Ledger, whose toaster control took every click on the page, Atlas, whose pins layer hid the map's double tap, and Prism, whose labels layer hid the chart's faces.*

### ENGINE-571: A shape is hit on what it paints

- **Given** a `Polygon` with a fill drawn on its own, a `Canvas` without a background drawing a rectangle, and a `Canvas` with a background drawing an ellipse
- **When** the page is compiled
- **Then** each `<svg>` carries the class whose rule passes the pointer through its box and gives it back to its painted elements (`pointer-events:auto` is SVG's `visiblePainted`), so a pointer between the faces of a chart reaches the face under it; the canvas without a background lets the pointer through its own box.

*Precedent: Avalonia hit-tests a shape on its geometry (`Shape.HitTestCore` reads its rendered geometry, its stroke too); SVG's `pointer-events` default `visiblePainted`. Found by the lab's Prism, whose polygon faces were each written as an `<svg>` box from the canvas's origin, so the pointer over one face opened the tool tip of another.*

## Negated binding

*Precedent: Avalonia's binding path syntax, where `!` negates a value converted to `bool` (`LogicalNotNode`: a `bool`, a text `bool.TryParse` reads, or `Convert.ToBoolean`, a value it cannot convert being an error that leaves the property's default) and `!!` negates it back, the idiom for reading any value as a flag; ENGINE-03 and ENGINE-33, which plan a negated visibility. Found by a chess app whose resign button with `IsEnabled="{Binding !IsOver}"` cost its page the plan.*

### ENGINE-545: A negated enabled state is planned as Avalonia renders it

- **Given** buttons with a command whose `IsEnabled` is bound to `!IsOver` and `!!IsOver` (a `bool`) and to `!Winner` (an object), a button without a command bound to `!!Winner`, and a text shown by `IsVisible="{Binding !!Winner}"`
- **When** the page is compiled for a game being played, and its plan, and the plan read back from a plans file, render a game being played, a game over and a game whose winner is a number
- **Then** the plan is kept and writes for each model what a page compiled with it writes, each button enabled or `disabled` with its `:disabled` look as Avalonia converts the value
- **When** the resign button (`!IsOver`) and the rematch button (`!!IsOver`) are pressed in each game, through the engine and through the plan
- **Then** both give the same answers: the enabled press runs its command and the disabled one is refused with `409`, running nothing.

### ENGINE-546: A negated read-only flag is planned as Avalonia renders it

- **Given** a `TextBox` with `IsReadOnly="{Binding !IsOver}"` and a `NumericUpDown` with `IsReadOnly="{Binding !!IsOver}"`, both bound two way, and a button
- **When** the page is compiled and its plan, and the plan read back from a plans file, render a game being played, a game over and a game whose winner is a number
- **Then** the plan is kept and writes for each model what a page compiled with it writes, the read-only box with `readonly`
- **When** both boxes are posted with new values and the button pressed, in a game being played and in a game over, through the engine and through the plan
- **Then** both leave the same models: the box the negation makes read-only keeps its value and the editable one takes the posted value.

### ENGINE-547: Avalonia writes a negated two-way state back through its logical not

*Precedent: Avalonia's `BindingExpression.WriteValueToSource` and `LogicalNotNode.WriteValueToSource`: the new state is converted to `bool` (a null converts to none, so nothing is written), nothing is written while the state shown is unchanged and the binding holds no error, and each `!` writes the negation of what it receives to the node before it, the source's accessor converting the `bool` to its property's type.*

- **Given** check boxes bound two way to `!Muted` (a `bool`), `!!Badge` (an object), `!Name` (a text), `!Clock` (a `decimal?`) and a three-state check box bound to `!Marker` (an object)
- **When** they are posted ticked, unticked, and with the three-state box indeterminate, through the engine, for a fresh seat, a taken seat and a seat whose badge and marker are a number and a text
- **Then** each source whose box changed receives its new state negated once per `!` and converted to its type (`Name` the text `False`, `Clock` `0` or `1`), a box whose state is unchanged writes nothing, a box whose value Avalonia cannot convert shows its default and writes when ticked, and an indeterminate box writes nothing.

### ENGINE-548: A negated two-way check is planned and posted as Avalonia does

- **Given** the check boxes of ENGINE-547, a `ToggleSwitch` bound to `!Hints`, a `ToggleButton` to `!!Locked`, a `ToggleSplitButton` to `!Paused`, two radios of a group bound to `Black` and `!Black`, a `CommandBarToggleButton` to `!Clockless` and a check box menu item to `!Silent`, all two way
- **When** the page is compiled for a fresh seat, and its plan, and the plan read back from a plans file, render a fresh seat, a taken seat and a seat whose badge and marker are a number and a text
- **Then** the plan is kept and writes for each model what a page compiled with it writes, each control checked as Avalonia converts its negated value
- **When** every field is posted ticked, unticked and indeterminate with a radio chosen, and the menu item is pressed, through the engine and through the plan
- **Then** both leave the same models, each source written back as ENGINE-547 states.

### ENGINE-549: A negated two-way expansion is planned and posted as Avalonia does

- **Given** expanders whose `IsExpanded` is bound two way to `!Collapsed` and to `!!Badge`, and a tree item whose `IsExpanded` is bound to `!Collapsed`
- **When** the page is compiled for a fresh seat, and its plan, and the plan read back from a plans file, render a fresh seat, a taken seat and a seat whose badge is a number
- **Then** the plan is kept and writes for each model what a page compiled with it writes, each `details` `open` as Avalonia converts its negated value
- **When** the expanders are posted open, closed, and as a change of the first one, through the engine and through the plan
- **Then** both leave the same models, each source written back negated as ENGINE-547 states.

### ENGINE-550: A negated two-way overlay or panel flag is planned and posted as Avalonia does

- **Given** a library's dialog marked `a:Web.Modal` and a library's panel marked `a:Web.Flag`, each with its `IsOpen` bound two way to `!Open`
- **When** each page is compiled and its plan, and the plan read back from a plans file, render the model open and closed
- **Then** the plan is kept and writes for each model what a page compiled with it writes: the dialog `open` and the panel flagged on while `Open` is false
- **When** the dialog's open state is posted open with its check box and closed without it, and the panel's check box is posted on and as a change, through the engine and through the plan
- **Then** both give the same answers and leave the same models, `Open` written back negated as ENGINE-547 states.

## Plan misses

### ENGINE-553: Transform groups the model moves are inline styles

- **Given** a `TransformGroup` of a bound scale, a bound rotation and a constant translation
- **When** the page is compiled for one model and rendered for another, also from the plans file
- **Then** the plan is reusable and writes the group as CSS functions, the last child first as Avalonia applies its children in their order (`matrix(1,0,0,1,10,0) rotate(-35deg) scale(0.7,0.7)`), a constant child as its matrix, and the second model's page matches its desktop render within 3% of its pixels; a group holding a bound member with no CSS form (a rotation's center) keeps failing the plan with that member named (ENGINE-02, ENGINE-23, ENGINE-37).

### ENGINE-554: Every miss of a page is reported at once

- **Given** a page with two bindings no slot reads, on two elements (`Border.BorderThickness`, `TextBlock.Tag`), and one the plan follows
- **When** it is compiled and its outcome precompiled
- **Then** the compile's failures list both, in the order the page is written, each with its place in the XAML (the first is the page's failure), and the precompile report has an `error AIOROS010` for each, so the author fixes them all in one build; the warm-up logs each.

### ENGINE-555: A self-check failure names the element and what of it differs

- **Given** Avalonia's render and a plan's that part in an element's text, in a declaration of its inline style, in its class, or in an attribute
- **When** the difference is described
- **Then** it names the HTML element with its classes and what differs: `the content of a <span class="t">`, `"z-index" in the inline style of a <div class="c">`, `the class of a <div class="c ka">: "background" differs` with both classes' declarations, `the d attribute of a <path>`, and the self-check's failure leads with it before the byte offset (ENGINE-524).

*Precedent: found in Neon and Skies, whose self-check failures named only a byte offset.*

### ENGINE-556: A typed template whose lists hold their own item templates is learned once

- **Given** a `DataTemplate` by `DataType` in a host's `DataTemplates` (a chart layer) that holds `ItemsControl`s with a `Canvas` panel, each with its own typed `ItemTemplate` (shapes), and a `ContentControl` whose bound content takes that template
- **When** the page is compiled for one model and rendered for another, also from the plans file
- **Then** the compile finishes and the plan is reusable and writes what Avalonia renders for each model: a list's items are learned only with the templates of the types they can be (its declared item type, its subtypes or its bases), so the host's template of another type is not tried on the inner lists (which recursed until the stack overflowed and took the web server down at startup).

*Precedent: found in Prism; Avalonia's `ContentPresenter` takes `ContentTemplate` when it matches and only then the hosts' templates (`DataTemplateExtensions.FindDataTemplate`), so a template of a type the list cannot hold is never picked.*

### ENGINE-557: A bound property of an app's control that draws nothing keeps the plan

- **Given** a page whose last child is an app's own control deriving from `Control` with no template, no children and no render of its own (a toaster watching the bound list it is given), whose list is bound to the model, beside a bound text
- **When** the page is compiled for one model and rendered for another, also from the plans file
- **Then** the plan is reusable and writes the control's empty box and the model's text, the same HTML as a page compiled with that model; an app's control that renders the same bound list itself is learned for each list it is given (ENGINE-584), so its plan is reusable too and draws the list it met.

*Precedent: found in Ledger, whose account page went to the engine for its toaster's `Items`; a control that draws nothing is an empty box whatever its own properties hold (Avalonia measures a `Control` without children at nothing), and what it shows elsewhere, a `WindowNotificationManager`'s card, is the engine's (the page's `Notices`).*

### ENGINE-576: A window the page's code opens on the server is closed

*Precedent: Avalonia shows a second `Window` the code opens on the user's desktop; the server has no visitor's desktop, and a window left open there is held for every press, as a Blazor Server circuit holds what its handlers allocate; found in the lab's StudioShell, whose "New window" item opens one.*

- **Given** a page whose menu item's `Click` handler opens a new window and logs `opened`, the window logging `closed` as it closes
- **When** a post presses the item
- **Then** the log is `opened`, `closed`: the window is closed within the post, and the page's own window is not; a window opened outside a press, as the engine's own and a test's are, stays open.

## Changes the page's code handles

### ENGINE-580: A field whose change the page's code handles posts as it changes and its handler runs on the server

- **Given** a page whose code-behind handles a `ToggleSwitch`'s `IsCheckedChanged` (a site of kind `'C'`, GENERATOR-455), the switch on and bound to nothing
- **When** the page is written, and a post switches it off
- **Then** its checkbox carries `data-change`, so the browser posts it as it flips, and the post is answered by the engine, not the plan, so the binding raises `IsCheckedChanged` on the server and the handler runs there.

### ENGINE-581: A theme the page's code sets on the application becomes the visitor's theme

- **Given** the page of ENGINE-580 whose handler sets `Application.Current.RequestedThemeVariant` to `Dark` when the switch is off and `Light` when it is on, its background a `DynamicResource` its `ThemeDictionaries` give for each variant (Ticker's theme switch), rendered in the light theme in an application whose own variant is `Dark` (Ticker's `App.axaml`)
- **When** a post switches it off, setting the variant the application already has
- **Then** the outcome names the `dark` theme, the answer is written in the dark variant (the dark dictionary's `#101418` background), and the application's own variant is `Dark` again after the post, so no other visitor's page changes; the web target keeps `dark` in the visitor's `theme` cookie, as `/theme/dark` does.

*Precedent: Avalonia applies `Application.RequestedThemeVariant` to every window that sets none, so the desktop's switch restyles its one window at once; a web server hosts every visitor in one application, so the variant is the visitor's, kept in the theme cookie the framework already reads (`ThemeSwitch`), as a site keeps its color scheme per visitor.*

### ENGINE-782: Text the page's code puts on the clipboard is the answer's to copy

*Precedent: Avalonia's `TopLevel.Clipboard.SetTextAsync` writes the user's clipboard on the desktop; on the web the visitor's clipboard is the browser's, which the page writes with `navigator.clipboard.writeText` during the visitor's click, as a copy button's script does; each post's code reaches a clipboard of its own, so what one visitor's handler copies is never another's. Found in the lab's Relay, whose copy menu item and button copied nothing and showed no toast on the web.*

- **Given** a page whose menu item's `Click` handler awaits `TopLevel.GetTopLevel(this).Clipboard.SetTextAsync("relay-7@mail.test")`, and another item whose handler copies nothing
- **When** a post presses each item on its own model
- **Then** both handlers run; the first post's outcome names the copied text (`Copied`), and the second's names none.

### ENGINE-582: A field whose change the page's code handles changes from the value the visitor left it at

- **Given** the page of ENGINE-581, its switch on in the XAML and bound to nothing
- **When** a post switches it off, and a post from that answer switches it on again
- **Then** the first answer carries the switch's value sealed in a `_s` state, and the second post restores it (off) before binding the switch's field, so `IsCheckedChanged` is raised and the second outcome names the `light` theme; without the state the page's XAML gave the switch on again and the post changed nothing, so the theme stayed dark.

*Precedent: the desktop keeps the switch where the visitor left it, so each flip raises its event; ASP.NET Web Forms raises a control's change event by comparing the posted value with the one its view state carried.*

### ENGINE-583: The handler of a field's change runs once per change the visitor made

- **Given** the page of ENGINE-582, whose handler of the switch's `IsCheckedChanged` counts its calls
- **When** a post switches it off, a post from that answer switches it on, and a post from that answer leaves it on and changes nothing
- **Then** the handler runs once for the first post, once for the second and not at all for the third: restoring the sealed value before the post is bound, and putting it back afterwards, raises no change event, as the desktop never changed the switch there; the third outcome names no theme.

*Precedent: Avalonia raises `IsCheckedChanged` once per change of `IsChecked`; ASP.NET Web Forms raises a control's change event only when the posted value differs from the one its view state carried, and loading view state raises none.*

## Lab plans

### ENGINE-584: A bound property of a control that draws itself is learned for each value

*Precedent: a self-drawn control's drawing is a function of its own properties, so the plan records the drawing once for each value of its bound properties it meets (the page's instances of the control), as LearnedValues learns a converted value, and a value it never met is answered by the engine; found in the lab's Vital (`ActivityRings.Move`), Ticker (`CandleChart.Candles`) and Darkroom (`Histogram.Exposure`).*

- **Given** a list of self-drawn bars, their `Level` bound to the model's levels 0.3 and 0.6 with a `DoubleTransition` of it, and their `Portions` to a list of portions
- **When** the page is compiled and rendered for a model that swaps the levels, and for one with a level the plan never met
- **Then** the plan is reusable and writes the bars as the engine draws them for the swapped levels, each drawn at its value rather than eased from another, and the unmet level is a plan miss the engine answers.

### ENGINE-585: A multi-binding of ancestor paths is followed

*Precedent: Avalonia's `MultiBinding` evaluates each child binding, `$parent[UserControl].((m:KitchenModel)DataContext).Servings` among them, and passes their values to the converter; the plan reads each child's path from its scope, an ancestor's included (`^n.`), and runs the converter at render time; found in the lab's Mise, whose scaled quantities kept the page off the plan.*

- **Given** a list of portions whose text is a `MultiBinding` of the portion's amount and the page's servings (`$parent[UserControl]`) through a multi-value converter
- **When** the page is compiled and rendered for other servings
- **Then** the plan is reusable and writes the scaled amounts the engine writes.

### ENGINE-586: A transitioning content control's content takes the template of its type

*Precedent: ENGINE-26 writes a content control's typed content once per typed template; a `TransitioningContentControl` shows its content through one of its two presenters, so each typed template is learned from the presenter that holds the sample; found in the lab's Calendar, whose month view was written with the week's template and showed an empty area.*

- **Given** a `TransitioningContentControl` bound to a content that is a circle or a square, with a typed `DataTemplate` for each
- **When** the page is compiled for a circle and rendered for a square, and the reverse
- **Then** the plan is reusable and writes the square's template for the square and the circle's for the circle, what the engine writes.

### ENGINE-587: A list's selection bound two way is not written while the plan learns its items

*Precedent: Avalonia keeps `SelectingItemsControl.SelectedIndex`, `SelectedItem` and `SelectedValue` as direct properties, so no value can be set above their binding, and a list given other items clears its selection (`SelectionModel.SetSource`), which a two way binding writes to the model; the plan fills the list with stand-ins while its data context is held empty, so the binding has no model to write to and reads the model's selection again after, as the stand-ins never reach a page; found in the lab's Vital, whose week list cleared the chosen day while the plan learned it, the page changed under the plan and the self-check refused it.*

- **Given** a list of days whose `SelectedIndex` is bound two way to the model's chosen day
- **When** the page is compiled
- **Then** the plan is reusable and the model's chosen day is never written.

### ENGINE-990: A tab control bound to its model's tab writes no other tab back

*Precedent: a desktop window binds a `TabControl` once, to the model it starts with, and keeps it; the engine binds a fresh one to the model of every answer it renders. Avalonia's `SelectingItemsControl.EndUpdating` (12.2.1) leaves its update before it applies the `SelectedItem` its binding deferred, so a control that always keeps a selection (`SelectionMode.AlwaysSelected`, a tab control's) selects its first item as its items arrive and writes it back to the model before it selects the model's own; a desktop control given a new data context while it holds items does not. Found in the lab's Conductor, whose tab change rebuilds its tabs: the first tab written back replaced them, so the posted tab was no longer among them, and a click on a tab the engine answered showed the first pipeline.*

- **Given** a `TabControl` whose `ItemsSource` and `SelectedItem` are bound to the model, a model choosing its second tab and a model choosing none
- **When** the engine renders each
- **Then** the first model is never written and its second tab is the selected one; the second model is written its first tab, as a desktop tab control bound to it writes it.

### ENGINE-588: A multi-binding that reads another element's layout names it

*Precedent: Avalonia hands such a binding the element's `Bounds` once its layout ran, so the value follows the page's width and whatever the element holds (the lab's Darkroom clips its edited half from `#Frame.Bounds`, and the frame's size follows the selected crop and the window); a plan is written before any layout of the visitor's page, so the engine answers the page, which it renders as the desktop does, and the reason names the element and its property rather than the multi-binding alone, as React's and Svelte's compilers name the expression they cannot analyze.*

- **Given** a border inside a 200 by 100 grid named `Frame`, its `Clip` a multi-binding of the model's `Split` and `#Frame.Bounds` through a converter
- **When** the page is compiled
- **Then** the plan is not reusable, and its reason is that `Border.Clip is bound with a MultiBinding that reads #Frame.Bounds, which Avalonia's layout gives Frame at the page's size and the plan cannot know before the page is laid out`.

## Lab renders, fourth batch

### ENGINE-660: A page whose code watches its model is rendered by the engine

*Precedent: what the app's code sets on a control when its model raises `PropertyChanged` (Helix's strand, a `SelectableTextBlock` whose inlines its code-behind rebuilds from the model's segments) follows the model where no binding says so, so a plan, which writes what is not bound as it was when it was recorded, would keep the first render; Avalonia's own bindings subscribe through its binding objects, never a control. Found in the lab's Helix, whose motif search said "5 matches" and highlighted none.*

- **Given** a page holding an app's control that handles its model's `PropertyChanged` in its own code, rebuilding its inlines from the model
- **When** the page is compiled with its model
- **Then** the page keeps no plan, its failure names the handler (`LabStrandText.OnChanged handles the model's PropertyChanged in the app's code`), which the warm-up reports, and the engine's render writes the inlines the code set.

### ENGINE-630: A post's answer waits for the async void work its binding started

*Found in the lab's Kinship, whose tree nodes load their children from an `async void OnIsExpandedChanged` awaiting a server function: the toggle was posted, and the answer showed the placeholder "Loading…", since nothing awaited the work. Precedent: `SynchronizationContext.OperationStarted` and `OperationCompleted`, which the compiler's `AsyncVoidMethodBuilder` calls, as ASP.NET's legacy context counted outstanding async void operations before ending a request; the post clock already waits for the short timers a post starts (SSR-654).*

- **Given** a served page whose tree item's `IsExpanded` is bound two way to a node that, on expanding, loads its children in an `async void` method awaiting `Task.Run`
- **When** the visitor's post expands the item
- **Then** the answer shows the loaded children ("Thomas" and "Clara") in place of the item's placeholder.

### ENGINE-631: Async work a post holds is waited for no longer than the clock's longest wait

*Precedent: the post clock's own bound on the timers it waits for (`PostClock.Longest`, SSR-654); a handler that never finishes must not hold the answer.*

- **Given** a post watched on a fake clock, holding work that never finishes and work that has finished
- **When** its answer waits for them
- **Then** the wait is not over before the clock advances, and it ends, successfully, once the clock has advanced by `PostClock.Longest`.
## Into view

### ENGINE-600: A post whose code brings an element into view is answered with it marked

*Precedent: LAYOUT-130 marks what the page's code brings into view; a page whose code reacts to its model (a `PropertyChanged` handler, the lab's Docket) runs only where the engine applies the post, so the generator names it (GENERATOR-500), its fields are the engine's as a field whose change the code handles is (ENGINE-580), and the engine shows the window it posts on, whether the page is the window's content or inside a layout (the lab's Docket), as the desktop's is shown: Avalonia brings nothing of a window that is not shown into view, and runs a request it queued while the layout was invalid at the next layout pass.*

- **Given** a page whose code-behind brings the clause its model picks into view from the model's `PropertyChanged`, its list's `SelectedIndex` bound two way to the pick, served alone and inside a layout
- **When** a post picks the sixth clause, and a post from that answer picks it again
- **Then** the page written first holds no mark, the first answer marks the sixth clause's element and nothing else (`data-aioros-into-view`), and the second, which changes nothing, marks none.


### ENGINE-601: A command whose code brings an element into view is answered with its own render

*Precedent: an answer that shows what only the post's own render holds (a prompt its command waits on, a notice it showed) is written as rendered, never revalidated (`PostOutcome.Shows`); an element the post's code brought into view is one more such thing, since a page the loaders render anew from fresh models has run no code that brings anything into view. React Router revalidates after an action, but the client effects of the action still run once its answer lands. Found in the lab's Docket, whose page has a loader, so its "Next change" re-rendered the page and lost the clause it brought into view.*

- **Given** the page of ENGINE-600 loaded by a loader, with a button whose command picks the last work
- **When** a post presses the button
- **Then** the answer marks the last work's element (`data-aioros-into-view`), and the loader ran once, for the page written first: the answer is the post's own render, not revalidated.

## Repeaters a command changes

### ENGINE-751: A repeater's new elements are not taken for a prompt

*Precedent: Avalonia's `ItemsRepeater` realizes an element anew for an item its source replaces (`ElementManager.DataSourceChanged`) and arranges it among its others, which is no dialog the post waits on; a prompt is a control added to a panel the page did not make for items (an overlay dialog host's). Found in the lab's Patchwork, whose answer to a tapped patch was an empty quilt under an open modal holding a copy of its patches, blocking every later click.*

- **Given** an `ItemsRepeater` bound to three patches, each a button whose command replaces its patch in the model's collection with a turned one
- **When** the press of the second patch is posted
- **Then** the answer writes no `<dialog class="prompt">` and is not marked as showing one (`Shows` false), and the repeater writes its three patches.

### ENGINE-752: A repeater writes the item a command put in place of another

*Precedent: Avalonia's `ItemsRepeater` gives the element it realizes for an index the item at that index (`ViewManager.GetElementFromElementFactory`), and keeps an element a caller asked for (`GetOrCreateElement`) for its index until its next layout; the page's write asks for each element, so a command that replaces an item must not leave its element with the item it replaced. Found in the lab's Patchwork, whose turned patch kept its old turn on the web.*

- **Given** the repeater of ENGINE-751, each patch's button showing its turn
- **When** the press of the second patch is posted
- **Then** the answer's second patch shows `90` and posts the turned patch as its parameter, and the others show `0`.

## Prompts a command reveals

### ENGINE-800: A part of the page a waiting command reveals is answered as a prompt

*Precedent: ENGINE-75 and ENGINE-144, the prompts a command adds over the page, answered by replaying the steps that opened them (stateless, as ASP.NET Web Forms rebuilds its page from the post before it raises the event); ReactiveUI's `Interaction`, whose handler in a view commonly shows a part of the page it already holds and awaits the user's click (`Interaction.Handle` resumes once the handler sets its output). Found in the lab's Chorus, whose rehearsal page's Clear showed its confirmation panel and awaited Keep or Discard: the post never answered, and every later click was dropped behind it.*

- **Given** a page holding a hidden panel with a question and the buttons Keep and Discard, and a button whose command makes the panel visible and awaits which of the two is pressed
- **When** the button is posted
- **Then** the post answers `Rendered` with the command waiting, writes the panel in place, visible, and no `<dialog>`, and carries the step that revealed it in `_prompt` (`_btn=` the button) and the tokens of Keep and Discard in `_answers`
- **When** that answer's Discard is posted with its `_prompt`
- **Then** the step is replayed on a fresh page, Discard resumes the command, which ends, and the answer shows the cleared plan with the panel hidden and no `_prompt`
- **When** a command makes a panel visible that holds no button, or makes a panel visible and ends
- **Then** nothing is taken as a prompt: the post awaits the command to its end, as before; a part of a control's template that appears meanwhile (a scroll bar the content now needs) is not one either.

### ENGINE-801: A button written after fields a write drops runs its own command

*Precedent: Avalonia's button runs the command it holds and none when it holds none (`Button.OnClick`); a write that traces a part of the page again (a breakpoint's or a container query's other state, a choice list's templates) drops the fields it added (`FormFields.Rewind`), so the commands the page keeps for its fields must be dropped with them. Found in the lab's Chorus, whose confirmation's Clear, a button with only a `Click` handler, ran the layout's Season command after a container query traced the header again, and the page went home.*

- **Given** the page's fields, to which a write adds a button bound to a command and then drops it again
- **When** a button with no command, then one with another command, are written after it
- **Then** the first runs no command and the second its own (`FormFields.Command`).

## Lab web limits

### ENGINE-820: A page whose code watches its model through a lambda is rendered by the engine

*Precedent: ENGINE-660; C#'s compiler keeps a lambda's captured `this` and locals as fields of a class of its own, so the handler's target is that closure, not the control. Found in the lab's Waypoint, whose code-behind subscribes a lambda to its model's `PropertyChanged` that moves its callout popup to the picked marker: once the popup's open state was planned (NAVIGATION-140), a plan would keep the popup on the compiled page's target.*

- **Given** a page holding an app's control whose code, when its data context changes, subscribes a lambda to the model's `PropertyChanged` that captures the model and the control
- **When** the page is compiled with its model
- **Then** the page keeps no plan, and its failure names the control (`TrackerView's lambda handles the model's PropertyChanged in the app's code`), which the warm-up reports.

## Form factors

### ENGINE-840: OnFormFactor is answered for the visitor's form factor

*Precedent: Avalonia.Browser answers `IRuntimePlatform.GetRuntimeInfo()` for the browser it runs in, and `OnFormFactor`'s `ShouldProvideOption` reads it from the XAML loader's services, which fall back to Avalonia's locator.*

- **Given** a page whose text's size is `{OnFormFactor Default=68, Mobile=44, TV=90}` in an attribute and whose second text's is `<OnFormFactor Default="40" Mobile="28" />` as an element
- **When** it is rendered for the light theme on a desktop, on a phone (`light.mobile`), on a TV (`light.tv`), then on a desktop again, and for the dark theme on a phone
- **Then** the sizes are 68 and 40 on the desktop, 44 and 28 on the phone, 90 and 40 on the TV, 68 and 40 again on the desktop, and 44 and 28 in the dark page on the phone, its colors dark.

## Lab plans, Quorum

### ENGINE-851: A MultiBinding with an x:Static argument reads it as a constant

*Precedent: Avalonia's `MultiBindingExpression` passes each child's value to its converter, and a child with an explicit `Source` that is not the page's data (`{x:Static m:ElectionModel.Total}`) is resolved once, when the binding is created (ENGINE-60), so it is app state: the plan reads it as a constant beside the paths it follows from the model, and the plans file keeps its type and invariant text. Found in the lab's Quorum, whose "{0} of {1} seats declared · {2} needed to govern" mixed `Feed^.Declared` with two `x:Static` constants and sent its page to the engine.*

- **Given** a text whose `MultiBinding` formats `"{0} of {1} seats declared · {2} needed to govern"` from a model path and two `x:Static` constants (an `int` and a `double`), and a text whose `MultiBinding` mixes a model path with an `x:Static` `Uri`, which is neither a number, a text nor a flag
- **When** the first is compiled for one model and rendered for another, also from the plans file, and the second is compiled
- **Then** the first plan is reusable and writes what Avalonia renders for each model ("51 of 61 seats declared · 31.5 needed to govern"); the second is not, its reason naming `TextBlock.Text` and saying that the plans file cannot keep a constant of its type (`Uri`).

### ENGINE-852: A text's FallbackValue and TargetNullValue are written from the plan

*Precedent: Avalonia's `BindingExpression.ConvertAndPublishValue` gives the target the binding's `TargetNullValue` when the value the path reads is null, without its `StringFormat`, and its `FallbackValue` when the path does not reach a value (a null member on the way, an index past a list's end, a stream that has given nothing), also without its format, leaving the property at its default when there is none. Found in the lab's Quorum, whose "No district called yet" (`Feed^.Calls[0]` on an empty list), "No majority yet" and "All 12 districts…" (null texts) sent its page to the engine.*

- **Given** texts bound to `Calls[0]` with a `FallbackValue` and, through a compiled binding, to `Feed^.Calls[0]` (a completed task's list) with one, to `Winner` with a `TargetNullValue`, to `Lead.Name` with a `FallbackValue`, to `Count` with a `StringFormat` and both a `FallbackValue` and a `TargetNullValue`, and to a completed task's `Note^` with a `TargetNullValue`
- **When** the page is compiled for a model whose calls are empty, whose winner, lead and count are null and whose note is null, and rendered for one where each has a value, and the reverse, also from the plans file
- **Then** each plan is reusable and writes what Avalonia renders for each model: the fallback where the path reaches no value, the null text where it reaches null, both unformatted, and the formatted value otherwise; the compiled binding's index after the stream is read as the list's index (`Feed^.Calls[0]`), not as a member `Item`.

## Lab audit plans

### ENGINE-860: A content an app's view locator builds takes the view of its value's type

*Precedent: Avalonia's `ContentPresenter` looks for a data template up the logical tree and in the application's `DataTemplates`, the first whose `Match` takes the value, and builds its view with `Build`; the MVVM template's `ViewLocator` there builds a view by its view model's type name, so the view depends on the value's type alone, as ENGINE-26's typed templates do. A locator's code cannot be listed for every type, so the plan learns the types the page's data holds, as `LearnedValues` learns values, and leaves any other type to the engine. Found in the lab's Forge, whose field cards (`ContentControl Content="{Binding}"` in a list's item template) and settings panel (`Content="{Binding Selected.Settings}"`, typed `object`) are built by its `ViewLocator`, which sent the page to the engine.*

- **Given** a panel whose `DataTemplates` hold an app's `IDataTemplate` that builds a view by the type name of its value, a `ContentControl` bound to the selected part's `Settings`, typed `object` (none for a text part, a choice part's options), and a list of parts of two types whose item template is a `ContentControl Content="{Binding}"`
- **When** the page is compiled with a text part selected and a list holding two text parts and a choice part, and written from its plan with a choice part selected and a list of choice and text parts, also from the plans file
- **Then** the plan is reusable and writes what Avalonia renders: each content with the view of its own type, its members as slots (`Meal`, `Fish, Pasta`), the selected part's settings (`Window, Aisle`) with the view the choice part's settings took in the list's data
- **Given** the same page with a part of a type the page's data never held (a number part, whose settings are of another type) selected
- **Then** the plan does not write it, and the engine answers the page.

### ENGINE-861: A layout that shows its page through a library's host writes the page in its model's scope

*Precedent: ReactiveUI's `RoutedViewHost`, a `TransitioningContentControl` whose code sets its content to the view its view locator builds for its `Router`'s current view model, which shows a layout's page where an `a:Outlet` would (DESKTOP-157); Aioros.ReactiveUI makes the page's view model the current one of every routing state the page watches (REACTIVE-05), so the route decides what the host shows, and a view model no route maps leaves the page as it was (REACTIVE-03). The outlet writes the page in its model's scope (`ScopeNode`); a host does the same. Found in the lab's Chorus, whose five pages were answered by the engine: the page's texts were "not the current scope" and the host's `Router` was "bound, and the plan does not follow it".*

- **Given** a layout without an `a:Outlet` holding a library's `TransitioningContentControl` whose bound `Stage` (a model object with no key) makes its code show a view of the stage's current model, the page's model, built in code with bindings to its title and its list of pieces, or its default content when the stage holds none
- **When** the page is compiled for one concert and written from its plan for another, also from the plans file
- **Then** the plan is reusable and writes what Avalonia renders, the other concert's title and pieces in the host's box
- **Given** the same layout for a page with no model (`/_not-found`), its stage empty
- **Then** the plan is reusable and writes the host's default content
- **Given** the host showing a view of a model that is none of the page's
- **Then** the plan is not reusable, its failure saying that the view's data context is not the current scope.

### ENGINE-862: A brush a converter keeps for a value is learned per value

*Precedent: Avalonia's objects answer only the thread that created them (`AvaloniaObject.VerifyAccess`), so a brush an app's converter keeps in a static table, created on the engine's thread when the page was compiled, cannot be read where a plan writes a request; `LearnedValues` already learns a converted geometry per value for the same reason, and `ItemValues.KeyOf` leaves a brush another thread owns to the engine. A converter that gives the same brush again for a value keeps it; one that creates a brush per call is run by the plan (RANGES-171). Found in the lab's Chorus, whose section bars (`Foreground="{Binding Name, Converter={x:Static v:Looks.Section}}"`, four brushes in a static dictionary) answered `500` once its page was planned.*

- **Given** a list of sections, each a `ProgressBar` whose `Foreground` is its name through a static converter that gives one brush it keeps per name
- **When** the page is compiled for Soprano and Alto, and written from its plan on another thread for Alto, Soprano and Alto, also from the plans file
- **Then** the plan is reusable and writes what Avalonia renders, each bar with the class of its section's color, without reading a brush on that thread
- **Given** the same page written for a section the compiled page did not hold (Tenor)
- **Then** the plan does not write it, and the engine answers the page.

## Lab plans, Helpdesk

### ENGINE-870: An app's attached property is named by the class that declares it

*Precedent: XAML names an attached property by the class that declares its static field and accessors (`b:Sla.Minutes`), whatever owner type its registration gives Avalonia (`AvaloniaProperty.RegisterAttached<Control, Control, int?>`). Found in the lab's Helpdesk, whose warm-up named its `Sla.Minutes` "Control.Minutes on a Border".*

- **Given** a static class `Sla` that registers an attached `Note` of type `object` with `Control` as its owner type, bound on a border to a model object, which has no key the plan can learn it by
- **When** the page is compiled
- **Then** the plan is not reusable and its reason names the property by its class and the control it is set on: `Sla.Note on a Border is bound`, never `Control.Note`.

### ENGINE-871: An app's attached property in a list's items is learned by the values the items take

*Precedent: Avalonia runs an attached property's changed handlers (`MinutesProperty.Changed.AddClassHandler`) as its binding sets each item's value, so what they change (classes) is the app's code, as an app control's own values are (ITEMS-330): the plan learns it per value the compiled page's items hold, and a value none held is answered by the engine. Found in the lab's Helpdesk, whose ticket stripes take `overdue`, `soon` or `calm` from `Sla.Minutes`.*

- **Given** a list whose item template holds a border with `m:Sla.Minutes="{Binding Minutes}"`, whose changed handler sets the class `overdue` below 0, `soon` below 30 and `calm` otherwise, each class a color of the page's styles
- **When** the page is compiled for items of -5, 10 and 45 minutes and written from its plan for items of 45 and -5 minutes
- **Then** the plan is reusable, also read back from a plans file, writes what Avalonia renders for both, and a model with an item of 12 minutes, which no item held, is answered by the engine (`PlanMissException`).

### ENGINE-872: Data triggers are written for each of their conditions

*Precedent: a `DataTriggerBehavior` of Avalonia's XAML behaviors compares its bound value with its `Value` by its `ComparisonCondition` and runs its actions when the comparison holds; a `ChangePropertyAction` sets its target's property and nothing sets it back, so each render is what its triggers' conditions make of the control as it was before them, in their order. The plan writes the control holding them once per combination of their conditions, each from the control as it was before them, and each render picks the one its values give, as a style's classes are learned (BoundClasses); a value whose condition the plan did not learn is answered by the engine. Found in the lab's Helpdesk, whose SLA badge turns red when a ticket is overdue and green when it is resolved, and whose focus mode hides the rail and the ticket list.*

- **Given** a list whose item template holds a border with two data triggers, one setting its `Background` red when `Minutes` is less than 0, the other green when `IsResolved` is `True`; and the page's root holding two triggers on the model's `IsFocused`, the first hiding the elements named `Rail` and `List` when it is `True`, the second showing them when it is `False`
- **When** the page is compiled for an unfocused model whose items are (-5, unresolved), (10, resolved), (45, unresolved) and (-5, resolved), and written from its plan for a focused model with items (45, resolved) and (-5, unresolved), and for the compiled model
- **Then** the plan is reusable, also read back from a plans file, and writes byte for byte what Avalonia renders for each: no badge keeps a color its conditions did not give it, and the focused page writes neither `Rail` nor `List`; a model with an item of 12 minutes is answered by the engine.

### ENGINE-873: A data trigger the plan cannot replay keeps the page on the engine

*Precedent: ENGINE-872; a trigger whose action changes an element outside the control that holds it would change what the plan wrote before the trigger's control, and an action other than `ChangePropertyAction` runs code the plan cannot replay.*

- **Given** a border holding a data trigger on the model's `IsFocused` whose `ChangePropertyAction` hides a sibling named `Side`, and another holding one whose action is an `InvokeCommandAction`
- **When** each page is compiled
- **Then** neither plan is reusable, the first reason saying that the trigger's action changes `Side`, outside the `Border` that holds it, the second naming `InvokeCommandAction` as an action the plan cannot replay.

### ENGINE-874: A command an app's behavior holds is followed when it changes nothing the page shows

*Precedent: an app's `Behavior<T>` is not drawn; its bound `Command` reaches the page only through what the behavior's code does with it on its associated control, so the plan sets another command above the binding, as a tracing JIT's guard checks that a trace holds for another value (LibraryValues), and follows the binding when the control is left as it was. Found in the lab's Helpdesk, whose `SendOnCtrlEnterBehavior.Command` sent its page to the engine; its `KeyDown` handler is `AIOROS066` at build (GENERATOR-624).*

- **Given** a text box holding an app's behavior whose bound `Command` it only executes, and another holding one that sets its text box's `IsEnabled` from the command's `CanExecute`, bound to a command that cannot execute
- **When** each page is compiled
- **Then** the first plan is reusable and writes what Avalonia renders; the second is not, its reason naming the behavior's `Command` as bound and not followed.

## Lab plans, control batch 1

### ENGINE-875: A brush a converter gives is kept for every value it gives on the page

*Precedent: Avalonia's objects are thread-affine (`AvaloniaObject.VerifyAccess`), so a brush the engine's thread made cannot be read while a request writes the plan on another thread. Found in the lab's Cellar, whose bottle's colour the same converter gives in the selected bottle and in the rack's items: after a filter change the plan met a style it had not learned (`'White'`), and the learned brush, a slot inside its variant, was read on the request's thread.*

- **Given** a content control whose bottle's background a converter gives from its style, and a list whose items' dots the same converter instance gives, the page compiled with a red bottle selected
- **When** the plan writes the page on another thread for the red bottle and for a white one, a style the selected bottle did not have but an item did
- **Then** the plan is reusable and both bodies are what Avalonia renders for each model: the plan learned every value the converter gives for the page's brushes, and a learned brush is written as a constant of its variant, not read from the control.

### ENGINE-876: A context menu item whose command resolves to nothing is planned as Avalonia renders it

*Precedent: `ContextMenu.Open` (Avalonia's `ContextMenu.cs`) sets the menu's parent only as it opens, and `$parent[ItemsControl]` from one of its items finds the menu itself (`MenuBase` is an `ItemsControl`), so the lab's Shelf binds its Renew command to nothing on the desktop too. The plan's enabled-state stand-in gave the item a command Avalonia never had.*

- **Given** a list whose items hold a context menu with a `MenuItem` whose `IsEnabled` the item binds and whose `Command` reads `$parent[ItemsControl]`'s data context, which resolves to nothing
- **When** the page is compiled and its plan written for two lists
- **Then** the plan is reusable and writes, for each, what Avalonia renders: the item without a command.

### ENGINE-877: A member only an interface declares is read through it

*Precedent: Avalonia's compiled binding reads `Squad.Count` through the declared `IReadOnlyList<T>` (`CompiledBindingPathBuilder.Property` takes the `IPropertyInfo` the XAML compiler found on the declared type), so the list a collection expression builds, which implements `Count` only explicitly, still gives its count; the plan's paths read the value's own type, which has no public `Count`, so on a type the compiler made, which no XAML can name, they read it through the one interface member of that name. A reflection binding finds no `Count` on an array (ENGINE-33), which stays so. Found in the lab's Roster, whose plan wrote the count empty and failed its self-check.*

- **Given** a text whose `MultiBinding` reads `AvailableCount` and `Players.Count`, and a text bound to `Players.Count`, `Players` an `IReadOnlyList<T>` built by a collection expression, with compiled bindings
- **When** the page is compiled for a squad of two and rendered for a squad of three
- **Then** the plan is reusable and writes the counts Avalonia writes, `3 of 3 available` and `3`, and a production host's paths, with no fallback, read the count as well.

### ENGINE-878: A tree with a plain DataTemplate for its leaves writes every node

*Precedent: Avalonia's `TreeView` picks each item's template among `DataTemplates` by its type, a `TreeDataTemplate` for a branch and a plain `DataTemplate` for a leaf. Found in the lab's Rota, whose chores, leaves of a plain template, the plan wrote with no children.*

- **Given** an expanded tree view whose rooms use a `TreeDataTemplate` with their chores as children and whose chores use a plain `DataTemplate`
- **When** the page is compiled and its plan written for two houses
- **Then** the plan is reusable and writes, for each, what Avalonia renders: every room with its chores.

### ENGINE-879: A date picker's error look leaves it without error

*Precedent: Avalonia's `DataValidationErrors.OnErrorsOrConverterChanged` keeps the converted errors as the control's current value, so taking back the probe the plan sets to learn the error message's look left the picker in `:error`. Found in the lab's Shelf, whose loan page's date picker the plan wrote with a red border at the container query's wide width.*

- **Given** a labelled `CalendarDatePicker` without errors inside a panel a container query restyles
- **When** the page is compiled and its plan written for two loans
- **Then** the plan is reusable and writes, for each, what Avalonia renders, the picker without its error class.

### ENGINE-880: The self-check leaves out a rule no element of the render names

*Precedent: a class rule whose class no element carries styles nothing, as a browser matches selectors against the elements it has. Found in the lab's Shelf, whose search box's literal render computed a rule for a part it then wrote otherwise.*

- **Given** Avalonia's render of a page whose sheet holds `.a{color:red}`, which its body's paragraph uses, and `.b{color:blue}`, which no element names
- **When** the plan's render is checked against it, once with a sheet lacking `.b{…}` and once with one lacking `.a{…}`
- **Then** the first is verified; the second fails with `the plan's style sheet lacks ".a{color:red}"`.

### ENGINE-881: A value a learned slot did not learn names its place in the XAML

*Precedent: ENGINE-306 names the place that kept a plan from being kept; a miss at request time is the same question asked later. Found in the lab's Cellar, whose `'White'` miss said which value but not which element.*

- **Given** a page compiled with a red bottle whose border's background a converter gives, and its plans file written and read back
- **When** either plan writes a white bottle, a value it did not learn
- **Then** both throw a `PlanMissException` whose `At` is the border's place in the page's XAML, and its `Located`, that place followed by `: `, leads the `PlanMissed` warning (SSR-445).

### ENGINE-882: A gradient stop bound to text is written as Avalonia leaves it

*Precedent: Avalonia's binding converts a value to its target type through `DefaultValueConverter`, which does not turn a string into a `Color` (unlike a brush, which `BrushConverter` parses), so a stop bound to text with no converter keeps its default color, transparent, and the desktop draws the brush empty. Found in the lab's Trailhead, whose postcards bind their gradient stops to hex strings: blank on the desktop, and the plan, which parsed the strings, failed the self-check.*

- **Given** a carousel whose item template paints a border with a two-stop gradient whose stops' `Color` are bound to the item's hex strings
- **When** the page is compiled and its plan written for two decks of cards
- **Then** the plan is reusable and writes what Avalonia renders, the gradient with both stops `rgba(0,0,0,0)`.

### ENGINE-883: A self-drawn control bound through a list's selection is learned for each item

*Precedent: Avalonia's `SelectingItemsControl` takes `SelectedItem` from its items only (`SelectionModel` selects an index of `ItemsSource`; a value it does not hold clears the selection), so a path through the selection (`Selected.Profile`) holds one of the items' values and nothing else; the plan records the drawing for each item's value as ENGINE-584 records it for each instance's, at most 64 of them. Found in the lab's Trailhead, whose elevation chart is drawn from `Selected.Profile`: every post that picked another trail went to the engine.*

- **Given** a list box of meters whose `SelectedItem` is bound to the model's selected meter, and a self-drawn bar whose `Portions` is bound to the selected meter's portions
- **When** the page is compiled with the first meter selected and rendered with the second selected, and with a list whose meter the plan never met
- **Then** the plan is reusable and writes the second meter's bar as Avalonia draws it, and the unmet meter's portions are a plan miss the engine answers.

## Lab plans, control batch 2

### ENGINE-884: A repeater a container query's trace lays out at another width is laid out as a resized window lays it out

*Precedent: `ItemsRepeater.GetOrCreateElement` makes the element it returns the layout's anchor (`ViewportManager.OnMakeAnchor`), which the next measure starts from; the anchor is let go only once a frame has rendered (`OnCompositionTargetRendering`, posted at `DispatcherPriority.Loaded`), and until then `FlowLayoutAlgorithm.Measure` generates from it. The desktop never asks for elements outside a layout pass, so a resize measures from the first item in view. The page's writer realizes the repeater's items through that call, last item last, and no frame renders between it and the trace's next layout, so `RaiseLineArranged` read the bounds of an item the reflowed pass had let go (`ElementManager.GetLayoutBoundsForDataIndex`). Found in the lab's Meeple, whose `UniformGridLayout` shelf inside a `max-width:640` container answered every GET with a 500; the desktop survives resizes across the threshold.*

- **Given** a dock panel with a `max-width:640` container query holding a scroll viewer and an `ItemsRepeater` of nine items laid out by a `UniformGridLayout` (`MinItemWidth="250"`, `ItemsStretch="Fill"`)
- **When** the page is compiled at the page's width, which the query's trace narrows to 640 and widens back
- **Then** the compile answers, the plan is reusable and writes the nine items, as the desktop shows them at either width.

### ENGINE-885: A layout that throws while a container query is traced is a plan miss that names its place

*Precedent: ENGINE-306 names the place that kept a plan from being kept; a page whose layout throws at a width the visitor's browser may never have still has an answer at the width it has, as a desktop window shows its page until it is resized.*

- **Given** a container with a `max-width:640` query holding a panel of the app's whose `MeasureOverride` throws when it is offered less than 700 pixels
- **When** the page is compiled with the container 800 pixels wide, which the query's trace narrows
- **Then** the compile answers with the page written in its own state, the plan is not reusable, and its failure says the layout threw as the query was traced at the narrow width, names the exception, the method that threw and its message, and is placed at the container in the page's XAML.

### ENGINE-886: A radio group inside a flyout binds every member of the group

*Precedent: Avalonia's `RadioButton` unchecks the other members of its `GroupName` as one is checked (`RadioButtonGroupManager`), and each member's `IsChecked` binding writes its own source, which a flyout's content reaches through the presenter's data context while it is open. On the web the post is bound after the flyout's content left the presenter, so only the group's field, which the post restores its data context to, wrote its source. Found in the lab's Crux, whose "Second go" radio in a `Button.Flyout` unchecked "Flash" and left itself unchecked, so its Save logged the wrong send.*

- **Given** a button whose `Flyout` holds three radio buttons of one `GroupName`, each `IsChecked` bound two way to one of the model's flags, the second set
- **When** a post picks the third
- **Then** the model's flags are the first and second unset and the third set, as the same post binds them when the radios stand outside the flyout.

### ENGINE-887: A post that leaves a theme switch as the visitor left it is answered by the plan

*Precedent: Avalonia raises `IsCheckedChanged` only when `IsChecked` changes, so the desktop runs a theme switch's handler on a flip and on nothing else; ASP.NET Web Forms raises a control's change event only when the posted value differs from the one its view state carried, and answers the rest of the page's posts without it. The theme the handler sets already travels as the visitor's (ENGINE-581, the `theme` cookie), and the plan is compiled per theme; what kept the plan from the page's other posts was the switch's own state (ENGINE-582), which it had no node for. Found in the lab's Stargazer, Ferry and Kennel (Trailhead in batch 1), whose every post of `/` after the GET went to the engine with "travelling states it cannot restore: _s0".*

- **Given** a page whose code-behind handles an unbound `ToggleSwitch`'s `IsCheckedChanged` by setting `Application.Current.RequestedThemeVariant` from the switch (`sender`), beside a button bound to a command, the page's code declaring nothing else
- **When** a post flips the switch on (the engine answers it in the dark theme), and a post from that answer presses the button, the switch left on and its sealed state carried, against the page's dark plan
- **Then** the plan answers the press, binding nothing into the switch and running the command, and writes what the engine writes for the same post (the switch checked, its state `True`, no theme chosen); a post from the same answer that turns the switch off is refused by the plan with "it changes fields whose change the page's code handles", so the engine runs the handler.

### ENGINE-888: A repeater the page wrote lays out again when a post replaces its items

*Precedent: `ItemsRepeater.GetOrCreateElement` makes the element it returns the repeater's anchor (`ViewportManager.OnMakeAnchor`) until the frame after a bring-into-view lets it go (`OnCompositionTargetRendering`), as WinUI's `GetOrCreateElement` is documented to be followed by `StartBringIntoView`. The writer asks for the elements of the items it writes (ENGINE-884) and a desktop window never does, so a post that replaced the items left the repeater anchored at an element it had recycled, and its next measure estimated an anchor from a viewport the server's window never scrolled: the lab's Meeple answered its players filter with a 500 (`ArgumentOutOfRangeException` in `FlowLayoutAlgorithm.RaiseLineArranged`), and a smaller page wrote the repeater empty. A written repeater is anchored again at the first of its new items, as the page a post answers is shown from its top.*

- **Given** a page whose width a container query reads, with a text box and a combo box bound to a players filter above an `ItemsRepeater` with a `UniformGridLayout` in a scroll viewer over the twelve games the filter keeps
- **When** a post picks the filter that keeps eight of them
- **Then** the engine answers it, the eight games written in the repeater and the four it dropped not.

### ENGINE-960: An item's multi-bound brush is planned with its own colour

*Precedent: Avalonia evaluates a `MultiBinding` with an `IMultiValueConverter` for each item its template builds, so each swatch has its own colour; the plan followed only a single binding's brush as a slot and wrote the multi-bound one into the template's class, with the colour of the item the class was learned from. Found in the lab's Roastery, whose roast list swatches (`Ellipse.Fill` from drop and development) all took one roast's colour.*

- **Given** a list box whose item template fills an ellipse with a multi-binding of the item's drop and development temperatures through a converter
- **When** the page is planned and rendered for a model whose roasts differ from the one it was planned with
- **Then** the plan reproduces Avalonia's render, each swatch in its roast's colour (`#2b1a10` and `#bc9b64` for the two roasts of the second model).

### ENGINE-961: An ellipse with a gradient and a bound size is planned at its item's size

*Precedent: Avalonia sizes each item's shape from its bound `Width` and `Height` and stretches a relative gradient over the shape's bounds; the web drew a gradient-filled shape as SVG of the compiled size, so the plan could not follow a bound size and the page was answered by the engine. Found in the lab's Crux, whose holds are ellipses sized from the model and filled with a radial gradient.*

- **Given** an items control whose template draws an ellipse with a radial gradient whose origin is off its centre, its width and height bound to the item's size, and a bound class that swaps the gradient and strokes the ellipse with a 2 px line, which Avalonia draws inside the shape's bounds
- **When** the page is planned and rendered for a model whose holds differ in size and state from the one it was planned with
- **Then** the plan reproduces Avalonia's render, and the holds are drawn at their sizes with their gradients and strokes, within 1% of the desktop's pixels.

### ENGINE-962: A repeater's item buttons are planned as list items in each tab

*Precedent: a bound `ItemsRepeater` is a bound list like an `ItemsControl`, so its items' buttons are numbered as they are written and carry their item's key (the ids a plan cannot know structurally), and `ItemsRepeater` sets `KeyboardNavigation.TabNavigation="Once"`, so the first item of each repeater is its one tab stop. The plan gave a repeater's buttons structural ids and counted the tab stops of every repeater its template wrote as one list. Found in the lab's Bakehouse, each day's tab a repeater of button cards with `DrawingImage` icons whose `IsVisible` is bound.*

- **Given** a tab control of days whose content template holds a repeater of buttons, each with three `DrawingImage` images of which the item's flags show one
- **When** the page is planned and rendered for a model with other days and items than the one it was planned with
- **Then** the plan reproduces Avalonia's render: the buttons numbered in write order with their items' keys, the first button of each day's repeater a tab stop and the others `tabindex="-1"`, and each item's icon its own.

### ENGINE-963: A list item's context menu items are numbered as the item's buttons

*Precedent: Avalonia's render numbers every button of a bound list's items as it writes them, a context menu's items too, since the menu belongs to its item; the plan gave the menu's items structural ids, because a context menu is not in its item's logical tree, so the walk up from the menu item never met the list. Found in the lab's Birdsong, whose tile's "Reset to zero" was numbered `3~` by Avalonia and `1648744935~` by the plan.*

- **Given** an items control whose item template holds a border with a context menu of one command item and a repeat button
- **When** the page is planned and rendered for a model with other items than the one it was planned with
- **Then** the plan reproduces Avalonia's render: each item's menu item and button numbered in write order with the item's key.

### ENGINE-964: A list item's menu item is enabled as its command allows for that item

*Precedent: Avalonia's `MenuItem` is an `ICommandSource`, enabled while its command's `CanExecute` allows its parameter, as a button is; the plan followed a menu item's enabled state only from a bound `IsEnabled` and wrote the command's answer for the item it learned the template from into every item. Found in the lab's Apiary, whose hive context menu's "Feed syrup" (a command found through `$parent[TreeView]`, its parameter the hive) was written disabled for every hive because the first did not need feeding.*

- **Given** a tree view of hives whose item template has a context menu item bound to a command that can feed only hives that need it, with the hive as its parameter
- **When** the page is planned and rendered for a model with other hives than the one it was planned with
- **Then** the plan reproduces Avalonia's render, the menu item enabled for the hives that need feeding and disabled for the other.

### ENGINE-965: A calendar with a bound month and day is planned for each render

*Precedent: Avalonia's `CalendarItem` lays out the shown month as six weeks from the first day of the week before the month's first day (a whole week of the month before when the month starts the week), each day button marked inactive, today or selected, under a header in the culture's year and month pattern; react-day-picker computes its month the same way for each render. The plan refused a Fluent calendar whose `SelectedDate` or `DisplayDate` is bound. Found in the lab's Etude, whose practice log binds both. The calendar writes its days as posting buttons and keeps what it shows in a hidden field (#308's day clicks), so the plan computes that state, the caption and the days, and numbers each day's button as the engine numbers the buttons it writes.*

- **Given** a calendar whose shown month and selected day are bound
- **When** the page is planned and rendered for a model with another month, whose selected day falls in the next month's days the grid shows
- **Then** the plan reproduces Avalonia's render: the hidden field's state names the shown date and the selected day (`2024-09-01|Month|||2024-10-02`), the header button's caption is "September 2024", and that day is marked as another month's and selected, its button out of the tab sequence.

### ENGINE-966: An app's control whose code sets its classes from a value its template shows is learned per value

*Precedent: a `TemplatedControl` whose `OnPropertyChanged` sets pseudo-classes from one of its own properties is styled by that value, as Avalonia's `ToggleButton` styles `:checked` from `IsChecked`; the plan wrote such a property as a slot because its template shows it, after checking it with a probe (the value with a word joiner appended) that keeps the same classes. It now checks the values the list's items hold and learns a property whose values change the control's classes per value. Found in the lab's Crux, whose grade badge sets `:easy` and `:hard` from the grade's first digit and showed every grade in the first route's colour.*

- **Given** a list box whose items show an app's badge control with a bound grade, whose code sets `:easy` for a grade from 1 to 4 and `:hard` for 7 and above or 6c, and whose control theme colours each class
- **When** the page is planned and rendered for a model with other routes whose grades the compiled page's routes hold
- **Then** the plan reproduces Avalonia's render, each badge in its grade's colours.

### ENGINE-967: A repeater's items under a container query keep their own looks

*Precedent: Avalonia's `ItemsRepeater` recycles the element it realized for one index for another item when its layout changes (the WinUI repeater's element recycling); the trace of a container query's other state lays the repeater out at another width, so the element a control was traced in held another item there, and the item took that item's look (the lab's Bakehouse, whose pastry icon was written hidden-but-shown-elsewhere in the bread's card). The repeater's elements are now named by their index for the traces and the final write, as an items control's containers are; an element the layout of a trace recycled, which holds no item there, is left unnamed.*

- **Given** a container whose queries dock a detail panel on top below 900 px and narrow the margins below 600 px, holding a tab control of days whose content is that panel and a scrolled `ItemsRepeater` of cards, each showing one of three icons by a bound flag
- **When** the page is planned and rendered for days of ten, four and eight cards and for another week
- **Then** the plan reproduces Avalonia's render, each card with its own icon and no other.

### ENGINE-968: A hidden tab's content takes its container queries

*Precedent: CSS applies a container query to every descendant of the container, hidden or not, so a tab shown later with a click lays out as the container's size says; the content of a tab that is not selected is built again for each write, so its traces and its final write met different controls and it was written with no look of the query's other state. The built content is now named by its tab's index, as a list's item container is.*

- **Given** a container whose query docks a detail panel on top below 900 px, holding a bound tab control whose content template docks that panel
- **When** the page is planned and rendered for two days and for three
- **Then** the plan reproduces Avalonia's render, the hidden tabs' panels with the same container rules as the selected one's.

### ENGINE-969: A repeater's first item stays its tab stop when its elements are recycled

*Precedent: Avalonia's keyboard navigation enters a container whose `TabNavigation` is `Once` at its first element in the order of its items (the WAI-ARIA roving tab stop), while a repeater keeps its children in the order it realized them, which recycling changes; the first tab stop is now found with a repeater's elements in their items' order.*

- **Given** a scrolled `ItemsRepeater` of ten buttons whose elements a container query's trace recycles
- **When** the page is written
- **Then** the first item's button is the repeater's tab stop, written without a `tabindex`, and the nine others carry `tabindex="-1"`.

### ENGINE-970: A list box's template selector gives each item its own template

*Precedent: an app's `IDataTemplate` that picks a template per item is Avalonia's `DataTemplateSelector` pattern (MAUI's and WinUI's `DataTemplateSelector`), which the plan already maps for an items control (ENGINE-132); a list box writes its own containers, and its planned item was learned from its first container alone, so every item took the first item's template (the lab's Crux, whose lead routes were drawn with the boulders' rounded tag). Each template the selector holds is now learned from the container of the first item that takes it, and each item asks the rebuilt selector.*

- **Given** a list box whose item template is an app's selector of two keyed templates, the second giving its tag a class whose style rounds it less
- **When** the page is planned and rendered for items of both kinds, in two orders
- **Then** the plan reproduces Avalonia's render, each item with its own template's tag.

### ENGINE-971: A Fluent expander's chevron is turned by its open state alone

*Precedent: Fluent's expander turns its chevron half a turn as it opens, which the page writes as the `xfc` rule on `details[open]` (NAVIGATION-129); the rotation the template sets could be left at another angle while the page was written (a turn restarted at its first frame, the lab's Bakehouse), so a closed chevron's own class carried a half turn and lifted its siblings, unlike the same expander built afresh in a hidden tab, and the page fell back to the engine. The chevron is held at rest while the summary is written.*

- **Given** a closed Fluent expander whose chevron was left turned half a turn when the page is written
- **When** the page is written
- **Then** the chevron's own class carries no `transform`, the `xfc` rule turns it while the expander is open, and no part of the summary is lifted with a `z-index`.

### ENGINE-972: A post from a flyout in a list's item is left to the engine

*Precedent: a post from a flyout's content keeps the flyout open (NAVIGATION-98), as Radix's popover stays open while its content is used; the engine notes it while it binds the post. Found in the lab's Crux once its page was answered by its plan: picking "Second go" in the "Log a send" flyout closed it, so its Save could not be pressed. The plan now writes a flyout it knows open for such a post (ENGINE-1004); a flyout in a list's item is written once for every item from one template, and the plan keeps no item's open, so the engine answers posts from it, whether or not the plan tracks the list's items: the lab's Fern, a `ListBox` whose items have no identity, showed another item's flyout open after its "Log watering", as the plan rendered the engine's answer for the browser holding the page's template and kept the flyout of every item open.*

- **Given** a check box bound to the model's `Red`, beside a list (an `ItemsControl`, or a `ListBox` whose items have no identity) of two items each with a button whose `Flyout` holds a number box bound to the item's `Dose` with the format `0 ml` and a button running the page's command for the item, and the page's compiled plan, with the request's own state in effect
- **When** a post types a dose into the first item's box, naming its field as the change (`_chg`), or presses the first item's button
- **Then** the plan refuses the first with "it changes a field inside a flyout, which its answer writes open" and the second with "it presses a button inside a flyout, which its answer writes open" and answers neither, the plan does not render the engine's answer to the second (`PlanForms.BindLocals` is false), which would write every item's flyout open, the engine answers the first with its own render, the flyout's popover written open (`data-aioros-open`), and a post that changes the check box outside the list is not refused.

### ENGINE-973: A brush a converter keeps is learned for any value that gives one of the learned brushes

*Precedent: ENGINE-875 learns a kept brush (a converter's static table of colours) for each value of its source the compiled page holds, since a brush Avalonia's thread made cannot be read on a request's; Docket's theme converter is run by the plan for the model's value to pick the variant it gives (LearnedValues), and React's `useMemo` and Vue's `computed` pick a cached result by the identity of what a function returns. Found in the lab's Apiary: feeding a hive moved its stores from 22 to 37, a value no hive held when the page was compiled, and every later post went to the engine, although the converter gives 37 the amber brush it gives 45.*

- **Given** a list whose items' dots are filled by a static `FuncValueConverter` from an item's stores (red under 30, amber under 60, green above), the page compiled for hives holding 22, 45 and 80, and the plan read back from the plans file
- **When** the plan writes, on another thread, the page for hives holding 37 and 5, values no hive held
- **Then** each body is what Avalonia renders for that model: the plan runs the converter for the value and writes the case of the learned value whose brush is the very same instance, reading no brush.
- **When** the page compiled for hives holding 22 and 45 only is written for a hive holding 90, whose green brush no learned value gave
- **Then** the plan misses, naming the value of 'Stores' the compiled page did not hold, as before.

## Lab interactions, control batch 3

### ENGINE-974: A button's code that reads the application's theme reads the visitor's

*Precedent: Avalonia's `Application.ActualThemeVariant` is the variant the application shows, the one a desktop theme switch reads to choose the other (`Application.cs`, Avalonia 12.2.1); on the web each visitor has their own (ENGINE-581). Found in the lab's Boxlot, whose "Switch theme" button's `Click` handler sets `app.ActualThemeVariant == ThemeVariant.Dark ? Light : Dark`, and whose page stayed light on the web.*

- **Given** a page whose button's `Click` handler sets `Application.Current.RequestedThemeVariant` to `Light` when `Application.Current.ActualThemeVariant` is `Dark` and to `Dark` otherwise, in an application whose own variant is `Dark`
- **When** a visitor in the light theme presses it, then a visitor in the dark theme presses it
- **Then** the first post's outcome names the `dark` theme, the second's the `light` theme, and the application's own variant is `Dark` again after them.

## Lab plans, control batch 3

### ENGINE-975: A context menu item with a negated bound IsEnabled and an ancestor's command is planned per item

*Precedent: Avalonia's `MenuItem` is enabled while its own `IsEnabled` is true and its command allows its parameter (`MenuItem.IsEnabledCore`, Avalonia 12.2.1); the plan wrote a menu item once for each enabled state only when its bound `IsEnabled` was a plain path, so `{Binding !IsReady}` fell back to the state of the item it learned the template from, the gap Apiary's and Shelf's menus showed through other bindings (ENGINE-964). Found in the lab's Spoke, whose "Mark ready to collect" was written enabled for a job already ready.*

- **Given** a `DataGrid` whose template column's cell has a `ContextMenu` item with `IsEnabled="{Binding !IsReady}"` and a command found through `$parent[DataGrid]` with the row's item as its parameter, planned with a model of two tickets, the first not ready
- **When** the plan renders a model of three tickets, ready, not ready and ready
- **Then** it writes the same page as Avalonia, the first and third menu items disabled and the second enabled.

### ENGINE-976: A tab header's text styled by selected and unselected tabs is planned per tab

*Precedent: Avalonia restyles a `TabItem`'s header content as the tab's `:selected` state changes (`TabControl.days TabItem:selected TextBlock`), as it restyles a `ListBoxItem`'s (ITEMS-301); the plan learned a bound tab strip's header from one tab and wrote every header's text with that tab's look. Found in the lab's Marquee, whose unselected day headers took the selected day's red.*

- **Given** a `TabControl` whose tabs come from a bound list with a bound `SelectedIndex`, styled `TabControl.days TabItem TextBlock` grey and `TabControl.days TabItem:selected TextBlock` red, planned with the first tab selected
- **When** the plan renders the model with the second tab selected, shown in Chromium
- **Then** it writes the same page as Avalonia, and the first and third headers' text is grey and the second's red.

### ENGINE-977: A data grid's row looks are planned whichever row is selected

*Precedent: Avalonia's Fluent `DataGridRow` paints its `BackgroundRectangle` for `:pointerover`, `:selected` and both, and its current cell's `FocusVisual` for `:current` and `:focus`, each from the row's or cell's rest state (`DataGridRow` and `DataGridCell` themes, Avalonia.Controls.DataGrid 12.1.2); the row's class measured each state on the row the plan learned from, so a selected first row gave every row its selected-hovered look and its focus ring. Found in the lab's Regatta, whose results grid's unselected rows hovered with the selected row's brush in the plan.*

- **Given** a `DataGrid` whose `SelectedItem` is bound, planned with its first row selected
- **When** the plan renders a model whose second row is selected
- **Then** it writes the same page as Avalonia, every row with the same row class.

### ENGINE-978: A geometry converted from a value whose scope is gone is planned empty

*Precedent: Avalonia's binding gives its target no value when a link of its source path is null (`BindingExpression` publishes `UnsetValue`, Avalonia 12.2.1), so a `Path` whose `Data` converts its item's kind draws nothing once the detail's `DataContext` is cleared. Found in the lab's Fern, whose plant detail went to the engine on the post that filtered the picked plant out.*

- **Given** a `Border` whose `DataContext` is the model's picked plant, holding a `Path` whose `Data` is the plant's leaf kind through a converter, planned with a plant picked
- **When** the plan renders a model with no plant picked
- **Then** it writes the same page as Avalonia, with no geometry, and raises no plan miss.

### ENGINE-979: A data grid in a tab is planned whichever tab is selected

*Precedent: Avalonia shows only the selected tab's content, through a presenter it gives the content and its data context at once so the content never sees a wrong one (`TabControl.SetControlContent` and `ContentPresenter.SetContentWithDataContext`, Avalonia 12.2.1); a presenter whose content is cleared sets its own data context to null first (`ContentPresenter.UpdateChild`), so a grid built to write a tab that is not selected cleared its selection and pushed it back through its two-way `SelectedItem`, and the plan, compiled after, wrote that tab's grid with no row selected. A rectangle of a cell's template is drawn while it and its parents in the cell are visible; read from `IsEffectivelyVisible`, which follows every ancestor up to the window (`Visual.IsEffectivelyVisible`), a hidden tab's grid lost its current cell's focus ring, and its rows took another class than the shown tab's. Found in the lab's Regatta, whose race tabs' results grids went to the engine.*

- **Given** a `TabControl` whose tabs come from a bound list of races with a bound `SelectedIndex`, whose `ContentTemplate` is a `DataGrid` with a bound `SelectedItem`, the races picking different rows, planned with the first tab selected, in a window shown (a page sized by a container query) and not shown
- **When** the plan renders the model with each tab selected
- **Then** it writes the same page as Avalonia, every tab's grid with its race's row selected and every row with the same row class, and the model the page was compiled from keeps each race's picked row.

## Lab plans, control batch 4

### ENGINE-980: A button in a template a selector picks for a content is planned as Avalonia names it

*Precedent: Avalonia's content presenter builds the template its selector picks anew whenever the content changes and drops the controls it built before (Avalonia 12.2.1 `src/Avalonia.Controls/Presenters/ContentPresenter.cs:525-529`, `UpdateChild` and `CreateChild`), so only one case's button is ever on a page and it takes the structural id of its place (`FieldIdentity`); the plan writes each case in turn, and the second case's button found the id still held by the first case's, which had left the window, and was numbered in write order. Found in the lab's Allot, whose detail card (a `ContentControl` with an `IDataTemplate` selector) failed the plan's self-check: Avalonia wrote `value="1641981324|#…"` and the plan `value="0|#…"`, sending the page to the engine.*

- **Given** a content control bound to a notice whose template selector holds an `info` and a `warn` template, each with a button whose command parameter is the notice
- **When** the page is planned and rendered for an `info` notice and for a `warn` notice, from the plan and from the plans file
- **Then** each render is byte for byte Avalonia's, both buttons named by their structural id.

## Lab interactions, control batch 5

### ENGINE-991: A theme the page's code sets on its window becomes the visitor's theme

*Precedent: Avalonia's `TopLevel.RequestedThemeVariant` is `ThemeVariantScope.RequestedThemeVariantProperty` added to the top level (Avalonia 12.2.1 `src/Avalonia.Controls/TopLevel.cs:85-86`), as `Application.RequestedThemeVariant` is (`src/Avalonia.Controls/Application.cs:58-59`), so a handler's `TopLevel.GetTopLevel(this).RequestedThemeVariant = ThemeVariant.Dark` restyles the desktop's one window as the application's variant does (ENGINE-581); on the web each page's window is the visitor's, so the variant the handler sets on it is the visitor's choice. Found in the lab's Carpool (a `CheckBox`'s `IsCheckedChanged`) and Dojo (a `Button`'s `Click`, which also renames the button), whose posts the engine ran and then left to the plan, which wrote the light page with the button's old text; batch 4's Cipher and Rinse turned dark only because their posts went to the engine for other reasons.*

- **Given** a page whose button's `Click` handler sets `TopLevel.RequestedThemeVariant` to `Light` when the top level's `ActualThemeVariant` is `Dark` and to `Dark` otherwise and renames the button `Lights on` or `Lights off`, and whose `CheckBox`'s `IsCheckedChanged` handler sets the top level's variant to `Dark` when it is checked and `Light` when it is not
- **When** a visitor in the light theme presses the button, once with the page's plan answering and once with the engine answering, a visitor in the dark theme presses it with the plan answering, and a post checks the box with the plan answering
- **Then** the outcomes name `dark`, `dark`, `light` and `dark`, and none is left to the plan: the engine writes each answer in the theme chosen, the button reading `Lights on` in the first two and `Lights off` in the third.

### ENGINE-992: A theme variant the page's code sets on a theme scope is written and kept

*Precedent: Avalonia restyles a `ThemeVariantScope`'s subtree with the variant set on it (`ThemeVariantScope.RequestedThemeVariantProperty`, Avalonia 12.2.1 `src/Avalonia.Controls/ThemeVariantScope.cs:15-16`, resolved by `StyledElement.ActualThemeVariant`), and keeps a local value until something sets another; the value a handler sets is not the model's, so the plan, which writes a scope from its binding or its XAML, cannot write it, and the next post's page, built anew, loses it unless it travels with what the page's code changed (`_se`, HANDLERS-22). Raised with ENGINE-991: a theme set by code on the application, the window or a scope must all reach the answer.*

- **Given** a page whose `ThemeVariantScope`, `Light` in the XAML, holds a border whose background is a `DynamicResource` its light and dark dictionaries give, a button whose `Click` handler sets the scope's `RequestedThemeVariant` to `Dark`, and a second button whose handler changes nothing
- **When** the first button is pressed with the page's plan answering, and the second from that answer with the plan answering
- **Then** the first outcome names no theme and is written by the engine, the scope `color-scheme:dark` with the dark background, carrying the scope's variant in `_se`; the second answer still writes the scope dark.

### ENGINE-993: A command parameter given as an enum member is planned

*Precedent: Avalonia's `{x:Static m:Wind.East}` gives the button's `CommandParameter` the enum value at load, and the button passes it to `CanExecute` and `Execute` (Avalonia 12.2.1 `src/Avalonia.Controls/Button.cs:371-373`, `:623`), so a `RelayCommand<Wind>` gets a `Wind`; the plan carried a constant parameter only as text, a number or a flag (ENGINE-781), and an enum kept the page off the plan. A converter's enum parameter is already carried by its type's name and found among the generated plan types (`PlanConverters.TryParameter`). Found while building the lab's Winch, whose wind buttons kept `/` on the engine.*

- **Given** a page whose buttons pass `{x:Static m:Wind.East}` and `{x:Static m:Wind.West}` to a `RelayCommand<Wind>` that cannot execute for the wind already set (`West`), with the enum's type among the plan types, and the same page with it not listed
- **When** each is planned, and `East` is pressed through the plan
- **Then** the first is reusable, `East` written enabled and `West` disabled, and the press sets the wind to `East` through the plan; the second fails, naming the parameter the plan cannot follow, so the engine answers it.

## Lab plans, control batch 9

### ENGINE-994: A button a style disables under a bound class is planned disabled there

*Precedent: a control is effectively enabled only while its own `IsEnabled`, its ancestors' and its command's `CanExecute` all allow it (Avalonia 12.2.1 `src/Avalonia.Base/Input/InputElement.cs:515`, `src/Avalonia.Controls/Button.cs:623`); a style setter on `IsEnabled` whose selector names an ancestor's class (`Border.session.full Button.hold`) applies while that class is on, which a bound class (`Classes.full="{Binding IsFull}"`) toggles. The plan writes each bound class's case with the class set (`BoundClasses`) and a command's button in its enabled and disabled looks (`EnabledStates`), and lent the enabled case a local `IsEnabled` that outranks the style, so the full session's button was planned enabled and the page left its plan. Found in the lab's Gather, whose sessions page was answered by the engine ("the class of a `<button>` differs", `Pages/Page.axaml(60,22)`).*

- **Given** an items repeater of sessions, each a `Border` classed `session` with `Classes.full` bound to `IsFull` and a hold `Button` whose command, bound to the page's model with the session as its parameter, can hold any session not held yet, and a style `Border.session.full Button.hold` setting `IsEnabled` to `False`
- **When** the page is planned with one full session, written from the plan for another model with two full sessions, and a post presses a full session's hold button through the plan
- **Then** the plan is reusable and writes what Avalonia writes for both models, each full session's button `disabled` in its disabled look and the others enabled by their command; the press holds nothing.

## Lab plans, control batch 10

### ENGINE-995: A hidden field under a bound data context travels in that context

*Precedent: a field whose visibility a page binds keeps its value in the model while it is hidden on the desktop, which the web carries as a sealed state (ENGINE-577); a `DataContext` bound to a path of the page's model (`DataContext="{Binding Current}"`) is a scope the page's tree enters (`PlanExpansions`, a repeat of one over the path), and the states, written after the tree, read the field from the page's model instead, so the plan failed with "the data context is not the current scope". The state now enters each bound data context between the page's model, or the model a layout's outlet gives the page, and the field, as the tree does; an `AutoCompleteBox`'s suggestion list is named by its binding's own text, which is the same in the render and the plan, where the path the plan resolves differs inside such a scope. Found in the lab's Quire, whose detail form's `AutoCompleteBox` and `MaskedTextBox` took the page off its plan.*

- **Given** a `StackPanel` whose `DataContext` is bound to `Current`, a commission or none, and whose visibility is bound to the page's `HasCurrent`, holding an `AutoCompleteBox` that suggests the page's cloths, a `MaskedTextBox` and a `TextBox` bound to its cloth, job ref and note
- **When** the page is planned with no commission, written from the plan with none and with one, planned again under a layout whose outlet gives it its model, and a post of the second render's states, the cloth changed to `Silk`, is applied through the plan to a model with another commission
- **Then** both plans are reusable and the first writes what Avalonia writes for both models: three empty states with none, `Linen`, `QR-1234` and `Rush` with one; the post renders through the plan and leaves the commission's cloth `Silk`, its job ref `QR-1234` and its note `Rush`.

### ENGINE-996: A binding the plan cannot follow names its own element

*Precedent: a plan miss names its place in the XAML (ENGINE-306), which was the element being written, not the binding's own: an inline's binding named its text block, and a state written after the page's tree named nothing (Quire's "`AutoCompleteBox.Text`: the data context is not the current scope" came with no file and line). A failure in a binding now names the element the binding is on, a state's failure its field, and any other failure while the page is written at least the page's root, as Razor and the XAML compilers name the element of a binding they reject.*

- **Given** a page whose second `Run` in a `TextBlock` is bound through an indexer of a text, `Name[0]`, which the plan cannot follow
- **When** the page is compiled from its XAML file
- **Then** it is not reusable, its failure names `Run.Text` at the `Run`'s line and column, not the `TextBlock`'s, and every failure it records has a place.

## Self-check streams

### ENGINE-997: The self-check reads a stream at the same instant on both sides

*Precedent: Avalonia's `StreamNode` shows each value its subscription gives for the binding's life (Avalonia 12.2.1 `src/Avalonia.Base/Data/Core/ExpressionNodes/StreamNode.cs`), from the page's mount, while the plan reads a stream as it is subscribed at the time of the render (`StreamReads`), so a value given between the mount and the check made the two differ: batch 10's verify saw the lab's Quorum answered by the engine once, Avalonia writing a later value of a feed that changes every 1.6 s than the plan ("8%"). `BindingExpressionBase.UpdateTarget` subscribes the binding's stream again (`BindingExpression.UpdateTarget` sets each node's source anew), so the check renews the page's stream bindings first and compares like with like.*

- **Given** a model whose observable gives 0 as it is subscribed and the next count every 1.6 s of a fake `TimeProvider`, and a page whose text shows it with `{Binding Feed^, StringFormat='{}{0}%'}`
- **When** the page is mounted, the clock advanced by 1.7 s, so that Avalonia's binding shows `1%`, and the page compiled
- **Then** the plan is reusable and writes `0%`, what the stream gives as it is subscribed, as Avalonia's render does.

### ENGINE-998: A stream that gives a value during the self-check has it checked again

- **Given** a model whose hot observable gives every subscriber its current count, advanced every 1.6 s of a fake `TimeProvider`, and whose label's first read after it is armed advances the clock by 1.7 s, and a page whose texts show the count and the label
- **When** the page is mounted, the model armed and the page compiled, so that the count changes while the plan is checked
- **Then** the plan is reusable and writes `1`, the count both sides read once the check is made again.

### ENGINE-999: A state in a nested list's item names its place in the keyed item

- **Given** a list of turns keyed by `Id`, each holding a list without identity of parts of two types under a bound visibility, the tool part's template a toggle button bound two way to `IsOpen`
- **When** the page is planned from a turn with one tool part and rendered for turns with none, two and three, and planned from a first turn that hides its parts (a question before the agent's turn)
- **Then** the plan stays reusable and writes what the engine writes for each: every toggle's state in its own part, numbered within the part and named with its turn's key and the part's index in the turn (`_s0~1a2b3c4d….2`), as ASP.NET MVC names a nested collection's fields (`Items[2].Name`) and Phoenix's `inputs_for` its nested forms
- **When** the browser posts the page with two tool parts as it was written, the second toggle checked
- **Then** both paths restore each state into its own part and open the second part alone
- **When** a post carries the second toggle's state to a turn that now holds one tool part
- **Then** both paths answer `PostStatus.Stale` and no part is opened.

### ENGINE-1000: A bound content its template shows is planned while it is null

*Precedent: Avalonia's `ContentPresenter` builds a null content with its default template when its `ContentTemplate` does not take it (Avalonia 12.2.1 `ContentPresenter.CreateChild`: `FindDataTemplate(content, template) ?? FuncDataTemplate.Default`, an empty `TextBlock`), as the plan of a templated control's presenter already writes a null value from what the presenter built (ENGINE-161). Found in the lab's Cpanel, whose routes canvas (`ContentControl Content="{Binding Flight}"` with a `ContentTemplate` of `x:DataType="m:Flight"`) is null until the first decision: the plan, which writes one case per typed template, wrote nothing for it where the engine writes that empty text, so `/reparto` left the plan at those warm-ups.*

- **Given** a `ContentControl` whose `Content` is bound to a nullable `Parcel` and whose `ContentTemplate` (`x:DataType="m:Parcel"`) holds a text bound to its label and a canvas whose path is shown by `Express`
- **When** the page is planned with the parcel null and with one, and rendered for no parcel, an express one and a slow one
- **Then** both plans are reusable and write what the engine writes for each: the empty text Avalonia's default template builds while the parcel is null, and the template's text and drawing for a parcel, its label the parcel's own and never the stand-in's.
- **When** a `TransitioningContentControl` with the same template, its label in a `Run`, and a page transition is planned with a parcel and rendered for both parcels
- **Then** its plan is reusable and writes what the engine writes, its null value not planned, since the control keeps its outgoing content in its other presenter while a null value comes in.
- **When** a `ContentControl` with a typed template in a `Viewbox`, its drawing reaching into the grid row below, is planned with a value
- **Then** its plan is reusable and writes what the engine writes, the row below lifted over the drawing as Avalonia's render lifts it (found in the lab's Prism).

## Default font family

### ENGINE-1001: The web engine keeps the host's default family

*Precedent: a control is correct when it matches Avalonia's own render (principles), and a native window on the same host takes the platform's default family (Skia's `SKTypeface.Default`, fontconfig's default on Linux), which Avalonia uses for `$Default` and for a family the host lacks (`FontManager.TryResolveGlyphTypeface`, Avalonia 12.2.1). Measured on the lab's Parcel, whose `Cascadia Mono, Consolas, Menlo, monospace` reference line has none of its families on the lab's host: with Inter as the web engine's default on every host, everything below that line sat 1 px lower than the desktop render of the same host (the title at y 93 and the first card's text at 296, desktop and main 92 and 295). Only a host with no family falls back to Inter (PRODUCTION-45).*

- **Given** the engine started for the web on a host with fonts (DejaVu Sans the platform's default on the suite's machines)
- **When** a text names `$Default`, or a family the host lacks (`Segoe UI`, absent on Linux), and another names `DejaVu Sans`
- **Then** Avalonia's default family is the platform's own, not Inter, and the first two are laid out in it, as a native window on the same host lays them out, the third in its own face.

### ENGINE-1002: Inter is the fallback wherever Avalonia would find no default family

*Precedent: Avalonia falls back from the platform's default family to the first installed one and throws only when neither has a name (`FontManager.GetDefaultFontFamilyName`, Avalonia 12.2.1). Measured in `aspnet:11.0` with `SkiaSharp.NativeAssets.Linux.NoDependencies` and no font: Skia's font manager without fontconfig lists one family with an empty name (its empty typeface), so a check for no family at all missed Moontide's case, and its pages answered 500.*

- **Given** the platform's default family and its installed families
- **When** the engines decide whether to fall back to Inter
- **Then** they fall back when the default has no name and there is no family (fontconfig with no font), or the first family has no name (Skia without fontconfig on a host with no font), and keep the platform's choice when the default has a name or the first family does (`DejaVu Serif` among others on a host without fontconfig).

## Plan coverage, flyouts

### ENGINE-1004: A post from a flyout the plan knows is answered by the plan with the flyout open

*Precedent: the engine writes a flyout a post came from open (NAVIGATION-98), and ENGINE-972 and NAVIGATION-98 first left every such post to the engine, since the plan wrote the popover as a literal, closed. The off-plan crawl of the 0.1.0-preview.19 release found AdvancedToDoList's three filter boxes and the Gallery's flyout button answered by the engine since, all on plan in 0.1.0-preview.18 (whose answers closed the flyout). As a page's own state is held per request (decision "Guaranteed scope, closed per control type"), the plan notes for the request the flyout a post came from and writes its popover open, as React keeps a popover's `open` state in the component and Radix's `Popover` leaves it open while its content is used. A flyout in a list's item (ENGINE-972), or whose target or an ancestor of it has a bound `IsVisible`, where the engine writes a flyout a post hid on its own (NAVIGATION-98), stays the engine's.*

- **Given** the page of NAVIGATION-98: a `Button` whose `Flyout` holds a `ComboBox` bound to `Sort`, an `Apply` button with a command and a `Step` button without one, beside an `Outside` button with the same command, compiled, its page written with the popover closed
- **When** with the request's own state in effect, posts are applied by the plan that change the combo box (`_chg`), press `Step`, press `Apply` and press `Outside`
- **Then** the plan answers each (`Rendered`) and leaves the model as the engine's answers do (`Title` chosen, `Apply` run once by each press of a button with the command), its answers write the flyout's popover open (`data-aioros-open`) for the three posts from the flyout and closed for the one from outside, as the engine's answers do, and the popover element the plan writes is the engine's.

