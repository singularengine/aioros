# Controls: navigation

Panes, disclosure, menus and flyouts (`src/Adapters/Aioros.Avalonia/Html/Families/NavigationFamily.cs`).

71 criteria. Each has an identifier and exactly one test.

## Navigation controls

### NAVIGATION-01: Split view panes are drawers

- **Given** a `SplitView` with an `a:Web.Id`
- **When** it is rendered
- **Then** its pane is an `<aside popover>` with that id, followed by its content, and its style sheet turns the pane into a drawer below `a:Web.CollapseBelow` when the app sets it.

### NAVIGATION-111: A split view's pane is laid out as Avalonia lays it out in each display mode

*Precedent: Avalonia's `SplitView` and its Fluent template: the pane's column is `OpenPaneLength` while open and the closed width while closed for `Inline` (0) and `CompactInline` (`CompactPaneLength`); `Overlay` keeps no column and `CompactOverlay` a column of `CompactPaneLength`, the pane opening over the content; `PanePlacement="Right"` puts the pane after the content. Above `a:Web.CollapseBelow` the web follows it; below, the pane stays a drawer (NAVIGATION-01).*

- **Given** split views in each display mode (`Inline`, `CompactInline`, `Overlay`, `CompactOverlay`), open and closed, with the pane on the left and on the right
- **When** the page is laid out by Avalonia and in Chromium at a width above the breakpoint
- **Then** each pane's text and each content's text is shown in the browser where Avalonia shows it, within a pixel, and a pane Avalonia closes to no width shows no text.

### NAVIGATION-112: A bound split view's pane is planned and posted as Avalonia does

*Precedent: Avalonia's `SplitView` closes an open pane in an overlay mode when the pointer is released outside it or Escape is pressed (`PointerReleasedOutside`, `SetCurrentValue(IsPaneOpenProperty, false)`), which a two-way binding writes back; in an inline mode nothing but the app changes it.*

- **Given** split views whose `IsPaneOpen` is bound to a `bool` two way in `Overlay`, to `!Collapsed` two way in `CompactOverlay`, to `!!Badge` (an object) one way in `Inline`, and to a `bool` one way in `Overlay`
- **When** the page is compiled and its plan, and the plan read back from a plans file, render a fresh seat, a taken seat and a seat whose badge is a number
- **Then** the plan is kept and writes for each model what a page compiled with it writes, each pane open as Avalonia converts its value
- **When** the two-way overlay panes are posted open, closed, and as a change of the first, through the engine and through the plan
- **Then** both give the same answers and leave the same models, each closed pane written back (negated where its binding negates, ENGINE-547), and the other panes post nothing.

### NAVIGATION-113: An open overlay pane closes on a click outside it

- **Given** an open split view in `Overlay` mode
- **When** the content beside the pane is clicked in the browser
- **Then** the pane closes, as Avalonia's pane closes when the pointer is released outside it, and the click reaches nothing under it.

### NAVIGATION-116: Escape closes an open overlay pane

*Precedent: Avalonia 12.2.1's `SplitView.OnKeyDown`: an Escape the focus inside the split view raises, not handled before, closes the pane with `SetCurrentValue(IsPaneOpenProperty, false)` and is marked handled, only while the pane is open and its display mode is `Overlay` or `CompactOverlay` (`IsInOverlayMode`), so an outer split view sees it only when the inner one did not close; a two-way binding writes the closing back. The web marks the state of such a pane `data-aioros-dismiss`, which the script closes (SSR-534).*

- **Given** split views in each display mode, open, their pane holding a button
- **When** the page is written
- **Then** the state of the `Overlay` and `CompactOverlay` panes is marked to close on Escape (`data-aioros-dismiss`), and the `Inline` and `CompactInline` ones are not, as Avalonia's Escape leaves an inline pane open
- **And** the framework's script closes a marked pane on Escape (SSR-534).

### NAVIGATION-117: A pane placed on the top or the bottom is laid out as Avalonia lays it out

*Precedent: Avalonia 12.2.1's Fluent `SplitView` template has a `:top` and a `:bottom` template: rows instead of columns, the pane's row `PaneRowGridLength` (0 for `Overlay`, `CompactPaneLength` for `CompactOverlay`, `Auto` for the inline modes) and its height `OpenPaneLength` while open and `ClosedPaneHeight` while closed (0, or `CompactPaneLength` for the compact modes), the pane aligned to its edge and drawn over the content in the overlay modes.*

- **Given** split views in each display mode, open and closed, with the pane on the top and on the bottom
- **When** the page is laid out by Avalonia and in Chromium at a width above the breakpoint
- **Then** each pane's text and each content's text is shown in the browser where Avalonia shows it, within a pixel, and a pane Avalonia closes to no height shows no text.


### NAVIGATION-121: A pane fills its split view's height

*Precedent: Avalonia's Fluent `SplitView` template gives its pane the split view's whole height, whatever is docked around the split view; a `[popover]` takes `height:fit-content` from the browser, so the pane stretches only once its height is `auto`; found in the lab's StudioShell, whose document was 33 px taller than its window under the menu bar, its Settings button cut off.*

- **Given** a dock panel of a 33 px menu over a split view whose open inline pane is a dock panel with a "Settings" button docked at its bottom over a "Nav" text
- **When** the page is laid out by Avalonia and in Chromium at 1200×800
- **Then** "Settings" and "Nav" sit where Avalonia places them, within a pixel, and the document does not scroll.

### NAVIGATION-122: Below its breakpoint a pane follows its state

*Precedent: Avalonia keeps a compact pane's strip at any width and shows the pane while `IsPaneOpen` is true; the drawer below `a:Web.CollapseBelow` is this framework's (NAVIGATION-01), so it opens with the state a key binding or the model sets; found in the lab's StudioShell, whose pane, toggle and Settings vanished at 390 px and Ctrl+B changed nothing.*

- **Given** a `CompactInline` split view with a 64 px compact length and a 250 px pane, closed, and the same split view open
- **When** each is laid out in Chromium at 390×800, below the breakpoint
- **Then** the closed one shows its pane as a 64 px strip at the left edge with its content after it; the open one shows the 250 px pane over the content from the left edge, its content still 64 px from it.
### NAVIGATION-02: Expanders are details

- **Given** an `Expander`
- **When** it is rendered
- **Then** it is a `<details>` whose `<summary>` holds the header, `open` when it is expanded, with the content after the summary; the content of a closed expander is written with the styles that apply to it, as when it is open.

### NAVIGATION-03: Menus are toolbars of popover menus

- **Given** a `Menu` of `MenuItem`s
- **When** it is rendered
- **Then** it is a `<menu role="menubar" data-aioros-overlay>` toolbar with one `<li role="none">` per item, and an item with sub-items is a `type="button"` `role="menuitem"` with `aria-haspopup="menu"` that opens an anchored `<div popover role="menu" class="menu">` holding them, placed as the item's template popup places its sub-menu.

### NAVIGATION-04: Menu items with commands submit them

- **Given** a `MenuItem` with a `Command` in a `MenuFlyout` (its `MenuFlyoutPresenter`)
- **When** it is rendered
- **Then** it is a `<button type="submit" name="_btn" role="menuitem" tabindex="-1" class="mi …">` whose value is its field id and command parameter, `disabled` when it is not enabled
- **When** that value is posted
- **Then** its command runs.


### NAVIGATION-123: A sub-menu's command items take the look of their command's state

*Precedent: Avalonia's `MenuItem` asks its command whether it can run only while its sub-menu is open, so a command bound before the view model came leaves the item's state stale until the sub-menu opens; the page writes the sub-menu open, so it asks then; found in the lab's StudioShell, whose File menu drew its working "Inbox" item dimmed next to its click items.*

- **Given** a menu bar whose File item holds an item without a command, an item whose bound command can run and an item whose bound command cannot
- **When** the page is rendered with a view model and laid out in Chromium
- **Then** the item whose command can run has the color of the item without one and no `disabled`; the one whose command cannot run is `disabled`.
### NAVIGATION-05: Menu items show icons gestures checks and separators

- **Given** menu items with `a:Web.Href`, an icon, an input gesture, a toggle, an access key and separators
- **When** they are rendered
- **Then** the item is an `<a role="menuitem" class="mi …">` link with the icon as SVG, the header without its access-key underscore, the gesture in a `<kbd>`, a checked toggle `role="menuitemcheckbox" aria-checked="true"` with the check its theme draws as an SVG laid over it, and each `Separator` or `-` header is an `<hr>` with its theme's height, margin and fill.

### NAVIGATION-06: Submenus are nested popovers

- **Given** a `MenuItem` with sub-items inside a menu
- **When** it is rendered
- **Then** it is a `type="button"` `role="menuitem"` with `aria-haspopup="menu"` and its theme's chevron that opens a nested `role="menu"` popover placed beside it with CSS anchor positioning as its template's popup (Fluent's `RightEdgeAlignedTop`: `position-area:right span-bottom` with the popup's offset).

### NAVIGATION-07: Flyouts are popovers with the presenter look

- **Given** a `Button` with a `Flyout` (its `FlyoutPresenter`)
- **When** it is rendered
- **Then** the flyout is an anchored `<div popover role="dialog" class="fly …">` with the presenter's look as Avalonia shows it (the template's root border's background, border and radius, the room between it and the content: Fluent's `FlyoutContentThemePadding`) holding the flyout content.

### NAVIGATION-08: Tool tips are CSS bubbles

- **Given** a control with `ToolTip.Tip` and `ToolTip.ShowDelay`
- **When** it is rendered
- **Then** it is wrapped in a `display:contents` `<span class="tip" data-aioros-overlay>` with its `ToolTip.BetweenShowDelay`, the control is `aria-describedby` the `<span role="tooltip">` that follows it, and the tip is shown by CSS on hover after the show delay and on keyboard focus (`:focus-visible`) with the bubble of the `ToolTip` as its theme realizes it.

### NAVIGATION-09: Notification cards are status cards

- **Given** a `NotificationCard` with a `Notification` content and one with a text
- **When** it is rendered
- **Then** it is written through its control theme as Avalonia shows it at rest (Fluent's card: its shadowed border, its 4 px bar in the color of its `NotificationType`, its content), not mid-way through the entrance animation its theme runs.

### NAVIGATION-10: Command bars are toolbars

- **Given** a `CommandBar`
- **When** it is rendered
- **Then** it is a `<menu>` toolbar with its content first, each `CommandBarButton` as a submitting `<button>` with its icon and label, each `CommandBarSeparator` as an `<li role="separator">`, and its secondary commands in a "more" popover menu.

### NAVIGATION-11: Command bar toggle buttons are checkbox fields

- **Given** a `CommandBarToggleButton`
- **When** it is rendered
- **Then** it is a `<label>` holding a checkbox field (`checked` when it is checked) with its icon and label
- **When** a post omits it
- **Then** it becomes unchecked.

### NAVIGATION-12: Transitioning content names its transition and enters without it

*Precedent: Avalonia's `TransitioningContentControl` shows its first content with no transition (`UpdateContent(withTransition: false)` when it is attached) and plays its `PageTransition` only when `Content` changes.*

- **Given** a `TransitioningContentControl` with the default transition, one with a `PageSlide`, one with a `CrossFade` with easings, one reversed (`IsTransitionReversed`) and one with no transition
- **When** it is rendered
- **Then** each with a transition is an element with no CSS animation, positioned and clipped, whose `data-aioros-transition` names it (`fade 125 linear linear`, `slide-x 300 linear linear 1`, the cross-fade's duration and its fade-out and fade-in easings, and `0` for the reversed slide), holding its content; the one with no transition has no such attribute.


### NAVIGATION-118: A transitioning control's own template shows its text content

*Precedent: Avalonia's `ContentPresenter` builds a string content with the control's `ContentTemplate` when it has one (`DataTemplate x:DataType="x:String"`), and only falls back to its default template, a bare `TextBlock` of the text, without one.*

- **Given** a `TransitioningContentControl` whose `Content` is bound to a string and whose `ContentTemplate` shows it in a `TextBlock` of the `price` class, sized 52 px by a style (Neon's price), followed by a text, and a `ContentControl` with a constant string and the same template
- **When** the page is compiled for one price and its plan renders another
- **Then** the page is planned, its plan writes for every model what Avalonia's render writes, and each content is the template's text in its own element with the class's 52 px size (`<div class="k…">$24</div>` inside the control's element), not the control's bare text.
### NAVIGATION-13: Validation errors follow their fields

- **Given** a bound field whose binding reports validation errors (a setter exception or `INotifyDataErrorInfo`)
- **When** the page is rendered after a post
- **Then** each error message follows the field in a `<div role="alert">` with the theme's error color; a page whose fields are bound to an `INotifyDataErrorInfo` model is planned: each field's errors are a plan slot that reads the model's current errors, so a post applied by the plan shows the same messages as Avalonia's post, and a field followed by an error message has the theme's error border; a button in such a page (a command, not a value) has no errors of its own and keeps the page planned.

### NAVIGATION-14: Refresh containers write only their content

*Precedent: amended for the lab's Tally, whose refresh container in a grid's second row was painted over its first: the container's element takes its place in its panel, as any control's.*

- **Given** a `RefreshContainer`, and one in the second row of a grid under a header
- **When** they are rendered, the grid laid out in Chromium
- **Then** only its content is written, in a box of its own that takes the container's place: pull to refresh is the browser's own reload of the page; the grid's content starts under the header, where the desktop puts it.

### NAVIGATION-15: Content pages are sections with their bars

- **Given** a `ContentPage` with top and bottom command bars
- **When** it is rendered
- **Then** it is a `<section>` with the page background and the top bar, the content and the bottom bar in order.

### NAVIGATION-16: Navigation pages have a bar with title and back link

- **Given** a `NavigationPage`
- **When** it is rendered
- **Then** it is a `<header>` bar with the current page's header as its title (and a back link when the navigation page has `a:Web.Href`), followed by the current page.

### NAVIGATION-17: Tabbed pages are radio tabs

- **Given** a `TabbedPage`
- **When** it is rendered
- **Then** its tabs are radio buttons of one field whose `<label>`s show the page headers and the checked one shows its page by CSS alone
- **When** a post selects a tab
- **Then** it becomes the selected page; the page is planned, the checked tab follows the model on every render, and the plan applies a post that selects a tab without the engine.

### NAVIGATION-18: Drawer pages are popover drawers

- **Given** a `DrawerPage` open beside its content (`DrawerLayoutBehavior="Split"`, `IsOpen`)
- **When** it is rendered
- **Then** its drawer is an `<aside popover>` with the drawer header, the drawer and the footer, a toggle button opens it, and below `DrawerBreakpointLength` it becomes an overlay drawer.

### NAVIGATION-106: Drawer pages dock as Avalonia resolves them

- **Given** `DrawerPage`s as Avalonia resolves their display mode (its `ResolveSplitViewDisplayMode`)
- **When** they are rendered
- **Then** one open beside its content without a breakpoint (`Split`, as Semi.Avalonia's demo shell, or `CompactInline`) is docked at every width, while one whose layout overlays its content (the default `Overlay`, even with a breakpoint, or `CompactOverlay`), one in `Split` that is closed, and one whose behavior is `Flyout` are overlay drawers at every width, and a `Locked` one is docked at every width; the SemiDemo pages had their navigation pane hidden on the web, every page drawn 300 px left of Avalonia's.

### NAVIGATION-19: Carousel pages are scroll snap strips

- **Given** a `CarouselPage`
- **When** it is rendered
- **Then** its pages are a horizontal scroll-snapping strip, one page per view, starting at the selected page.

### NAVIGATION-20: Page navigation hosts write their page

- **Given** a `PageNavigationHost`
- **When** it is rendered
- **Then** its page is written in its place.

### NAVIGATION-21: Links to the current page are styled

- **Given** links (`a:Web.Href`, literal or bound) and a style for their `:current` pseudo-class
- **When** the page is compiled and rendered for a request path
- **Then** the link to the current page is marked `aria-current="page"`, the style applies to it through `[aria-current="page"]` (to its descendants too), the other links are not marked (a link with `a:Web.Exact` only on its own path), and a link without a `:current` style is marked by the same rule, since the desktop gives every `a:Web.Href` link the `:current` pseudo-class (DESKTOP-08) and the mark is derived from it (as React Router's `NavLink` and Next.js's active links state `aria-current="page"` whatever their style), and the plan is reusable, so a layout needs no view-model flag for its active link.
- **And** the same holds for a templated control carrying `a:Web.Href` (a `Button`, a `HyperlinkButton`, a library's menu button), styled by its class or by its type alone (`HyperlinkButton:current`): its own `Background` and `FontWeight` and a descendant's `Foreground` apply under `[aria-current="page"]`.

### NAVIGATION-22: Command bar icons keep their size

- **Given** `CommandBarButton`s whose icons are `a:Icon`s of the default size (16) and of `Size="24"`
- **When** they are rendered
- **Then** each icon's `<svg>` is its own size (`width="16" height="16"` and `24`), as Avalonia's template presents the icon at its size, so the label below it sits where Avalonia lays it out (moved down by half the difference, 4 px, as the face is centered).

### NAVIGATION-23: Content page themes inset the content

- **Given** a `ContentPage` whose control theme's template wraps its content presenter in an element with a margin (ControlCatalog's `ScrollPage`: a `ScrollViewer` with `Margin="20,20,5,0"`)
- **When** it is rendered
- **Then** its content area is inset by the margins between the page and the presenter (`padding:20px 5px 0px 20px`), so the content sits where Avalonia lays it out (20 px right and down); with Fluent's own theme it is not inset.

### NAVIGATION-24: Shared menu flyouts run their items command

- **Given** a `MenuFlyout` defined once as a resource and set as the flyout of a button in every item of a list, its item's command bound to the page's model by `#name` with the list item as its parameter (a parameter whose text is the same for every item)
- **When** the second item's menu item is posted
- **Then**
  - The command runs once with the second item (posts of menu items are applied by the Avalonia engine; the plan's forms do not describe menu items yet); the shared menu takes the data context of the button it is written for, as Avalonia gives it to the button that opens it.
  - Found porting AdvancedToDoList (its to-do list's item menu).

### NAVIGATION-25: Flyout fields bind when posted

- **Given** a `Button` whose `Flyout` holds a `ComboBox` bound two ways to the model and a button with a command
- **When** the form is posted with another option and the flyout's button
- **Then**
  - The model takes the posted option and the command runs once: the flyout's fields keep the data context they were written with, although the flyout is closed again after it is written.
  - Found porting AdvancedToDoList (its sort flyout).

### NAVIGATION-26: Templated controls in flyouts are written with their template

- **Given** a `Flyout` holding a templated control (a `HeaderedContentControl` with its own control template, as a form's labeled field is)
- **When** the page is compiled
- **Then** the plan is reusable and the flyout's popover holds the control as its template builds it (its header and its content), the same elements it is written as outside a flyout, instead of an empty element.

### NAVIGATION-46: Validating models plan the errors of every validated binding

- **Given** a page on a validating model (CommunityToolkit's `ObservableValidator`, `INotifyDataErrorInfo`) with a read-only `TextBox` bound one way to a validated member, a `TextBox` bound two-way, a `CalendarDatePicker` and a templated control whose template part (a `TextBox` bound with `TemplateBinding`, as the parts of Ursa's pickers are) inherits the model as its data context
- **When** the page is compiled with a valid model
- **Then** the plan is reusable, and rendered for a model whose members all have errors it writes the error messages Avalonia renders, in its order (the field's error look is the plan's error border, NAVIGATION-13): each error after the control whose binding reports it (the one-way binding included, since Avalonia validates every binding of a property that enables data validation), and nothing for the template part, which binds no member of the model; rendered for a valid model, the plan writes Avalonia's render byte for byte.

### NAVIGATION-47: Bound tool tips follow their text

- **Given** a `Border` whose `ToolTip.Tip` is bound to a model's text (as AdvancedToDoList's category badge shows its description)
- **When** the page is compiled with a model whose text is null and with one whose text is set
- **Then** both plans are reusable and each writes, for either model, what Avalonia renders: the tip's wrapper and bubble with the text when it is set (NAVIGATION-08), and the bare control when it is null, since Avalonia shows no tip without content.

### NAVIGATION-48: Errors set in the XAML are written as rendered

- **Given** controls whose errors are set in the XAML and bound to nothing (`DataValidationErrors.Error` holding an exception on a `TextBox` and a `NumericUpDown`, as Semi's demo shows its error looks)
- **When** the page is compiled
- **Then** the plan is reusable and writes the errors as Avalonia renders them for any model, since they are constants of the page; a control whose errors come from a validated binding still has them planned or fails the plan (NAVIGATION-13, NAVIGATION-46).

### NAVIGATION-70: Popovers in list rows are numbered per row

- **Given** a button with a menu flyout in the item template of a bound list (as AdvancedToDoList's task rows) between buttons with flyouts outside the list
- **When** the page is compiled and rendered for lists of other lengths
- **Then** the plan is reusable and each render, also after the plans file, numbers the popovers as Avalonia's render does, in document order: each row's button and its menu share an id of their own (`popovertarget`, `anchor-name`, the popover's `id` and `position-anchor`), no two rows share one, and the buttons after the list follow.

### NAVIGATION-71: Converted tool tips follow their text

- **Given** a `Border` whose `ToolTip.Tip` is bound through a converter that turns the model's text into another text or null (as Semi's color palette names each swatch through Avalonia's `ColorToDisplayNameConverter`)
- **When** the page is compiled with a model whose text is null and with one whose text is set
- **Then** both plans are reusable and each writes, for either model, what Avalonia renders: the tip with the converted text when the converter gives one, and the bare control when it gives null.

### NAVIGATION-81: Template parts bound to their control show no model errors

- **Given** a page on a validating model (`INotifyDataErrorInfo`) with a templated control whose template's `ComboBox` binds its `SelectedItem` two-way to a property of its templated control (`{Binding RelativeSource={RelativeSource TemplatedParent}, Path=Tag, Mode=TwoWay}`, as the offset combo box of Ursa's `DateTimeOffsetPicker` binds `SelectedOffset`)
- **When** the page is planned
- **Then** the plan is reusable; rendered for a model with errors it writes the error messages Avalonia renders, those of the page's own validated fields and none for that part, since its binding validates the control and not the model; rendered for a valid model it writes Avalonia's render byte for byte.

### NAVIGATION-91: Themed expanders are written through their template

- **Given** `Expander`s whose control theme (not Fluent's) draws a 1 px bottom border and holds an `ExpanderHeader` `ToggleButton` whose own theme is a `PART_Root` border with a 16 px vertical padding around the header's presenter and a trailing chevron in a `Viewbox` turned 180° under `:checked`, underlined under `:pointerover`, and a content presenter with a 16 px bottom padding, as Aioros.Cosmo's accordion items, one expanded, both inside a panel with `a:Web.Exclusive="True"`, and a Fluent `Expander` beside them
- **When** the page is rendered
- **Then** each themed expander is a `<details>` (`open` when expanded) with its border, whose `<summary>` has the header toggle's box, padding and states (the underline on `:hover`) and holds the toggle's template parts in order (the header's text, then the chevron's `<svg>`, with no chevron of Aioros's own), the chevron turned 180° while the details are open (`details[open]>summary …{transform:…}`), and whose content follows in a box with the content presenter's padding; the two share one `name`, so the browser keeps one of them open (HTML's exclusive accordion); the Fluent expander is written as NAVIGATION-02 and NAVIGATION-129 write it, with no `name`.

### NAVIGATION-92: Data items of expander lists take their templates

- **Given** a library `ItemsControl` bound to the model's list whose containers are `Expander`s of the theme of NAVIGATION-91, each showing its item as its header through the list's `ItemTemplate` and as its content through the list's `ContentTemplate` (as Aioros.Cosmo's `c:Accordion` of data items), inside a panel with `a:Web.Exclusive="True"`
- **When** the page is compiled and rendered for other lists
- **Then** the plan is reusable and writes Avalonia's render for each list (also after the plans file): each item a `<details name>` whose summary shows the header template's text for that item and whose content shows the content template's, not the item's `ToString`.

### NAVIGATION-95: A collapsible is written through its panel template

- **Given** an `Expander` whose theme (Aioros.Cosmo's collapsible) stacks its `ExpanderHeader` toggle and its content presenter with an 8 px spacing, the toggle's own template a `Panel` (no named border) that overlays the header's presenter with a 32 px `PART_Toggle` border at the top right holding a chevrons icon, the border filled `#f5f5f5` under the toggle's `:pointerover`
- **When** the page is rendered open and closed
- **Then** it is written through its template: the `<summary>` holds the panel, the header's content and the toggle box with its icon at the top right (`justify-self:end`), and no chevron of Aioros's own; the toggle box takes its fill while the summary is hovered (`details>summary:not(:disabled):hover .x{background:#f5f5f5!important}`), as shadcn/ui's ghost trigger does; and the content follows the summary 8 px below it (`margin-top:8px`), the template's spacing.

### NAVIGATION-98: A post from a flyout keeps it open

*Precedent: Avalonia's `Flyout` closes when it is dismissed or hidden (`PopupFlyoutBase.Hide`, light dismiss), never on a press inside it: `Flyout.cs` handles no click of its content, so a button's command leaves it open on the desktop; a `MenuFlyout`'s and a `ContextMenu`'s item closes its menu (`DefaultMenuInteractionHandler.Click`, `Platform/DefaultMenuInteractionHandler.cs:371-390`, unless `StaysOpenOnClick`). The criterion first closed the flyout on a command, as a menu item does; the lab's Trestle, whose "Seat them" command in a `Button.Flyout` left it open on the desktop, showed that was wrong for a `Flyout` (control batch 7).*

- **Given** a `Button` whose `Flyout` holds a `ComboBox`, a `Step` button without a command and an `Apply` button with one, beside a `Button` outside it
- **When** a post presses `Step`
- **Then** the answer writes the flyout's popover open (`data-aioros-open`), as the visitor could press it only while the browser showed it
- **When** a post comes from the combo box's change (`_chg` naming its field), or presses `Apply`
- **Then** the answer writes it open too, as Avalonia's flyout stays open after its content's command
- **When** a post presses the button outside
- **Then** the popover is written closed.
- **When** a post presses a button in the flyout whose command hides the part of the page holding the flyout's button
- **Then** the answer writes the flyout open on its own, and is written as the engine rendered it, never revalidated through the page's plan, as an answer only its own render holds (ENGINE-601), as Avalonia's flyout stays open while its target is hidden: it closes when it is dismissed or its target leaves the visual tree (Avalonia 12.2.1 `src/Avalonia.Controls/Flyouts/PopupFlyoutBase.cs:312` and `:336`), never when the target is hidden. Found in the lab's Claim (control batch 8), whose "Yes, hand it over" hid the panel the flyout's button stood in: the engine's answer skipped the hidden panel and the flyout with it.
- **When** the page's compiled plan meets a post pressing that button inside the flyout, whose target's panel has a bound `IsVisible`
- **Then** it refuses it with "it presses a button inside a flyout, which its answer writes open" and the button's `_btn` value, and leaves it to the engine, as it leaves a change inside a listed flyout (ENGINE-972): the plan writes no flyout under the part of the page the command hid; a flyout no binding can hide is the plan's (ENGINE-1004).

*Precedent: Radix's `Popover` (it stays open while its content is used) and Aioros's own date picker, whose popup a post from its month buttons keeps open (RANGES-24).*

### NAVIGATION-107: Links write only safe addresses

- **Given** links whose address is bound to data (a border's or a run's `a:Web.Href`) or literal (a `HyperlinkButton`'s `NavigateUri`)
- **When** they are rendered, by the engine or from a plan read back from the plans file
- **Then** a relative address and an `http`, `https`, `mailto` or `tel` one are written as they are, and any other scheme (`javascript:` in any case, with spaces, tabs or line breaks inside it, `data:`, `vbscript:`) is written as `#`, so a value a user controls cannot run script in the app's origin when another visitor follows it (the security audit's F1; precedent: Angular's URL sanitizer, React's blocking of `javascript:` URLs, OWASP's XSS prevention).

## Overlay theme

### NAVIGATION-82: Flyouts take their presenters theme

- **Given** a `Button` whose `Flyout` has a class in `FlyoutPresenterClasses` and a `FlyoutPresenterTheme` whose template's root border has a `BoxShadow`, with a width of 288, a padding, a radius, a border, a background and a font size (and a `^.wide` style setting the width to 320)
- **When** it is rendered
- **Then** the popover's look is the presenter's as Avalonia shows it for that flyout: `width:320px`, the root border's background, border, radius and shadow, its padding, the font size; a flyout with Fluent's presenter has `box-shadow:none`; neither has a transition or an animation of Aioros's own.

### NAVIGATION-83: Flyouts are placed as Avalonia places them

- **Given** flyouts placed `Bottom`, `Top`, `Left`, `Right`, `BottomEdgeAlignedLeft`, `BottomEdgeAlignedRight`, `TopEdgeAlignedLeft`, `TopEdgeAlignedRight`, `LeftEdgeAlignedTop`, `RightEdgeAlignedBottom` and `Center` with a `VerticalOffset` of 4 and a `HorizontalOffset` of 2
- **When** they are rendered
- **Then** each popover's `position-area` is the placement's (`bottom`, `top`, `left`, `right`, `bottom span-right`, `bottom span-left`, `top span-right`, `top span-left`, `left span-bottom`, `right span-top`, `center`), the offset toward its anchor is the margin on the anchor's side as Avalonia moves the popup by its offsets (`margin-top:4px` below, `margin-bottom:-4px` above, `margin-right:-2px` left, `margin-left:2px` right), the offset across is a `translate`, and it flips on its axis (`position-try-fallbacks:flip-block` or `flip-inline`).

### NAVIGATION-84: Attached flyouts open on hover or click

- **Given** a control with a `FlyoutBase.AttachedFlyout` shown `TransientWithDismissOnPointerMoveAway` and attached properties `OpenDelay` 500 and `CloseDelay` 200 of a library's (as a hover card declares them), a control with an attached flyout in the standard mode, and one shown `Transient` with no delay properties (WinUI's show modes of a flyout shown proactively are hover cards)
- **When** they are rendered
- **Then** the first is wrapped in `<span class="hv" data-aioros-overlay data-aioros-hover="m1" data-open="500" data-close="200">` holding the control and a `<div popover="hint" id="m1" role="dialog" class="fly …">` anchored to it with the flyout's content and its presenter's look (its `FlyoutPresenterClasses`), the second in `data-aioros-click`, an auto popover a click opens, and the third has Radix's 700 and 300 ms.

### NAVIGATION-85: Tool tips take their themes bubble and arrow

- **Given** a control with `ToolTip.Tip`, `ToolTip.Placement="Top"`, `ToolTip.VerticalOffset="0"`, `ToolTip.BetweenShowDelay="300"` and a `ToolTip` theme whose template draws the bubble's border with a padding, a radius and a 16 px line height, and a rotated square under it in a row of 10 px (an arrow)
- **When** it is rendered
- **Then** the tip is `position-area:top` with a `flip-block` fallback, the wrapper carries `data-between="300"`, the tool tip element is the bubble with the template's background, radius, padding and line height, held 10 px above the control (`margin-bottom:10px`, the row the template leaves under the bubble), and what the template draws there is an inline SVG placed from the bubble's bottom and middle as Avalonia places it (so it holds for a tip of any text), the look read once per theme and variant.

### NAVIGATION-86: Menu items take their themes looks

- **Given** a `MenuFlyout` whose `MenuFlyoutPresenter` theme has a shadowed border and a 4 px items margin, and items with a `MenuItem` theme (padding 8,6, a 4 px radius, a `:selected` fill, a `.destructive` foreground, a `.label` item that is not focusable with a medium weight, a `.inset` padding, a 16 px icon column, a gesture text of 12 px with a letter spacing, a radio item's dot drawn as an `Ellipse`)
- **When** it is rendered
- **Then** the menu has the presenter's look, each item's class carries its theme's radius, the room Avalonia leaves before its header and after its last part, its height, and a `:focus` rule with the `:selected` fill; the destructive item is in its foreground; the label is a `role="none"` row in the medium weight; the inset item's room before its header is 32 px; the gesture is 12 px with its letter spacing; the checked radio item is `role="menuitemradio" aria-checked="true"` with the dot drawn as an SVG `<ellipse>`-shaped path where Avalonia draws it.

### NAVIGATION-87: Toggle menu items post their click

- **Given** a `MenuFlyout`, and a `Menu` bar whose item opens a menu from its template's popup, each with a check box item without a command bound two-way to a model's flag, and the flyout with radio items of one group
- **When** a check box item's button is posted and then a radio item's
- **Then** the flag flips as Avalonia's item flips it on a click (in the flyout as in the bar's menu) and the posted radio item is checked and its group's other item unchecked, the answer writing them `aria-checked` as they are.

### NAVIGATION-110: A bar's menu item planned with its check bound takes each look of its state

*Found writing ENGINE-548: the look of a checked item in a `Menu` bar's sub-menu was read from a surface Avalonia had not laid out again, so the plan gave both states the look of the state it was compiled in, Fluent moving a checked item's header past its check.*

- **Given** a `Menu` bar whose item opens a menu holding a check box item with `IsChecked` bound to a model's flag
- **When** the page is compiled for the flag set and for the flag cleared, and each plan, and the plan read back from a plans file, render both
- **Then** the plan is kept and writes for each model what a page compiled with it writes: the item `aria-checked` and with the class of its look in that state.

### NAVIGATION-88: Context menus open at the pointer

- **Given** a `Border` with a `ContextMenu` and another with a `ContextFlyout` of menu items, and a `TextBox` (whose Fluent theme gives a context flyout of cut, copy and paste)
- **When** they are rendered
- **Then** each border is wrapped in `<span class="ctx" data-aioros-overlay data-aioros-context="m1">` followed in it by a `<div popover role="menu" class="menu … cm">` with its items and the look of the surface Avalonia shows it in, placed at `--aioros-x` and `--aioros-y`; the text box has no context menu of Aioros's (the browser's own menu stays).

### NAVIGATION-93: Menu bars take their themes looks

- **Given** a `Menu` whose control theme (Aioros.Cosmo's menubar) is a 36 px bar drawn by a border with a box shadow around its items presenter centered vertically in a horizontal `StackPanel` with a `Spacing` of 4, and whose item container theme (padding 8,4, a 28 px item, an accent look under `:selected` and `:open`) opens its sub-items in its template's `Popup` placed `BottomEdgeAlignedLeft` with a `HorizontalOffset` of -4 and a `VerticalOffset` of 8, around a border with a `MinWidth` of 192, a box shadow and a `ScrollViewer` holding the items presenter with a `Margin` of 4
- **When** it is rendered
- **Then** the bar carries its template border's `box-shadow`, `align-items:center` and `gap:4px`; each top-level item is written with its theme's 8 px padding and 28 px height and its `:open` look under `:has(+:popover-open)` (Radix's `data-state=open`); its menu popover is placed `bottom span-right` with `margin-top:8px` and `translate:-4px 0px`, at `max-content` width with `min-width:192px`, the border's `box-shadow`, and a 4 px padding from the items presenter's margin inside the scroll viewer.

### NAVIGATION-94: Buttons marked for hover open their flyouts on hover

- **Given** a `Button` with a `Flyout` and `a:Web.HoverOpenDelay="200"` and `a:Web.HoverCloseDelay="150"` (Aioros.Cosmo's navigation menu trigger, which opens its content on hover in its own code), a button with only `a:Web.HoverOpenDelay="300"`, and a button with a flyout and no hint
- **When** the page is rendered
- **Then** the first `<button popovertarget>` carries `data-aioros-overlay data-hover-open="200" data-hover-close="150"`, the second `data-hover-open="300" data-hover-close="150"` (Radix's NavigationMenu closing 150 ms after the pointer leaves), and the third none of them.

### NAVIGATION-99: Switching popovers slide between each other

- **Given** two buttons of a row with flyouts opened on hover (`a:Web.HoverOpenDelay`) and `a:Web.SwitchOffset="208"` (Aioros.Cosmo's navigation menu triggers), whose presenters' root enters from opacity 0 and 8 px up and leaves at opacity 0 and 95% while `:closing`, and a third button with no switch offset
- **When** the page is written
- **Then** the first two carry `data-switch` and the third does not, and each switching popover's entrance class also has `@starting-style` rules for `[data-motion=from-end]` (its entrance moved `translateX(208px)` before its own transform) and `[data-motion=from-start]` (`translateX(-208px)`), and closed looks for `[data-motion=to-start]` (its closing look moved `translateX(-208px)`) and `[data-motion=to-end]` (`translateX(208px)`).

*Precedent: Radix NavigationMenu's `data-motion` with shadcn/ui's `slide-in-from-right-52`, `slide-out-to-left-52` and their mirrors, tw-animate-css composing the translation before the scale.*

### NAVIGATION-100: A tip themes text wrap is written on its bubble

- **Given** a `ToolTip` theme setting `a:Web.TextWrap="balance"` (Aioros.Cosmo's tooltip, shadcn/ui's `text-balance`)
- **When** a control showing a text tip in it is rendered
- **Then** the tip's bubble class carries `text-wrap:balance`, and a tip of a theme without it carries no `text-wrap`.

### NAVIGATION-101: A tips controls are styled as inside their tool tip

- **Given** a `Button` whose `ToolTip.Tip` is a `StackPanel` holding a text and a templated control, and a style `ToolTip Border.key` giving that control's template root a background (Aioros.Cosmo's key in a tooltip, shadcn/ui's `[[data-slot=tooltip-content]_&]` key)
- **When** the page is rendered
- **Then** the tip's bubble holds the text and the control written through its template, with the style's background, and the bubble takes the `ToolTip` theme's look (its `#171717` background) as a text tip does, as Avalonia shows the content inside its `ToolTip`.

### NAVIGATION-102: A wrapped tip is written at the width Avalonia lays it out at

- **Given** a `ToolTip` theme with a `MaxWidth` of 320 and a tip whose control content is a wrapping text longer than that
- **When** the page is rendered
- **Then** the bubble is written at the width Avalonia lays the tip out at (its widest line with the padding, within 1 px), not at its `MaxWidth`, as Avalonia's tip shrinks to its content (Semi.Avalonia's rich tooltip, 283 px under a 320 px `MaxWidth`); a tip that fits on one line carries no width of its own.

## Dialog post

### NAVIGATION-89: Notices stand where their panel stands them

- **Given** notices a post showed through a `WindowNotificationManager` at the top right (Fluent's reversible stack of cards) and through one whose theme stands its cards in a `Grid` at the bottom right with a margin of 24 (a deck), with a notification's default expiration and one whose expiration is zero
- **When** the answer is written
- **Then** the first notice is a column at `top:0px;right:0px`, the deck's is at `bottom:24px;right:24px` with each card where the grid arranged it (`position:absolute`, held at the bottom), each card (`role="status"`) fades after its expiration (`--expire:5000ms`) and the card that never expires has no fade (`nk`).

## State class

### NAVIGATION-90: A tip shown by one variant describes only that variant

- **Given** an item template whose `Button` shows a `ToolTip.Tip` only while a bound class is set (a style on `Button.chip.on`)
- **When** the page is planned with one item on and one off
- **Then** only the item showing the tip carries `aria-describedby`, and the plan writes what Avalonia renders for both variants (no AIOROS010).

## Expander theme

### NAVIGATION-96: An expanders content keeps its presenters box

- **Given** an `Expander` whose theme (Aioros.Cosmo's trace collapsible) stacks a toggle aligned to its start (`HorizontalAlignment="Left"`) over a content presenter with `Margin="7,8,0,4"`, `Padding="16,0,4,0"` and a 1 px left border of `#e5e5e5`, open, and an expander of the same theme whose toggle stretches and whose presenter in a stack panel spaced 8 px has neither margin nor border
- **When** the page is rendered
- **Then** the first content's box takes the presenter's margin (`margin:8px 0px 4px 7px`), its padding and its border (`border-width:0px 0px 0px 1px`, `#e5e5e5`, solid), and its summary is only as wide as its toggle (`width:fit-content`), as Radix's `w-fit` trigger; the second's summary keeps the expander's width and its content follows 8 px below it, as NAVIGATION-95's.

*Precedent: the radix base's `TraceCollapsibleContent` (`ml-[calc(--spacing(2)-1px)] border-l pl-4 mt-2 mb-1`) and `TraceCollapsibleTrigger` (`w-fit`); Aioros.Cosmo's need 71.*

### NAVIGATION-103: An expanders trigger keeps its own color

- **Given** two expanders of one theme whose trigger shares the expander's muted color, the first with a class turning its trigger red
- **When** the page is rendered
- **Then** the first's `<summary>` carries the trigger's red and the second's no color of its own (the expander's, inherited).

*Precedent: Avalonia's template parts styled from the templated parent's states, the radix base's `TraceCollapsibleTrigger` (`has-[[data-status=error]]:text-destructive`).*

### NAVIGATION-104: A chevron turned through a transition turns with its details

- **Given** an expander whose theme (not Fluent's) holds an `ExpanderHeader` toggle whose template's chevron `Viewbox` turns 90° under `:checked` through a `TransformOperationsTransition` on its `RenderTransform` (Aioros.Cosmo's sidebar group label), one expanded and one collapsed
- **When** the page is rendered
- **Then** each chevron carries a class turning it `none` while its details are closed and 90° while they are open, as the transition's settled values, not the value it is moving through when the page is traced.

*Precedent: Avalonia's transitions (`GetBaseValue` gives the value a transition moves to), NAVIGATION-91.*

### NAVIGATION-105: A toggle with its own height gives it to its summary

- **Given** an expander whose theme (not Fluent's) holds an `ExpanderHeader` toggle 32 px high by its own `Height`, its template a `Panel` holding a border padded 8 px across whose dock panel centers a 14 px label vertically (Aioros.Cosmo's sidebar group label)
- **When** Chromium lays the page out
- **Then** its `<summary>` is 32 px high and the label's line is centered in it, 6 px from its top, as Avalonia arranges the toggle; the content follows below the 32 px.

*Precedent: Avalonia's `Layoutable.Height` (the toggle's own height bounds its template), NAVIGATION-95.*

## Bound expander

### NAVIGATION-97: Two way expanders are posted

- **Given** a Fluent `Expander` and a themed one (Aioros.Cosmo's collapsible) whose `IsExpanded` is bound two way to the model's `Open`, and an expander bound one way
- **When** the page is planned and rendered for an open and a closed model
- **Then** the plan is reusable and writes what Avalonia renders; each two-way `<details>` is marked `data-change` and holds, right after its summary, a hidden check box (`<input type="checkbox" hidden name="f{id}">`), `checked` while the model's flag is on
- **When** a post carries it
- **Then** the model's flag is true, and when it leaves it out, false, through the plan and through the engine; the one-way expander writes neither.

*Precedent: Radix's controlled `Collapsible` (`open`, `onOpenChange`); ENGINE-259's flag posted through its check box.*

## Data table

### NAVIGATION-108: Columns toggled from a menu are answered from the plan

- **Given** a menu of `MenuItem`s with `ToggleType="CheckBox"` and `IsChecked` bound two way and no command (Aioros.Cosmo's data table's column menu)
- **When** the visitor presses one
- **Then** the press is answered from the plan, as a binding is, while Avalonia runs in the process too: the bound value is flipped as the item's click flips it on the desktop (the Status column hidden), with no command for the generator to have listed

## Container query

### NAVIGATION-109: A container query hides a tabs button

- **Given** a `TabControl` in a container whose `ContainerQuery` (`max-width:520`) hides its `TabItem.wide` with `IsVisible`
- **When** the page is written and laid out at 400 and 700 px
- **Then** at 700 every tab's button shows and at 400 the `.wide` tab's button does not, as Avalonia lays it out, so the same texts show at each width.

### NAVIGATION-114: A bound transitioning content keeps the plan

- **Given** a `TransitioningContentControl` whose `Content` is bound to a model's member, shown through a `ContentTemplate` (`DataTemplate x:DataType`), in a page and in a page shown by a layout that has no model, and the same control after an engine post that changed its content
- **When** the page is compiled for models showing different contents, and the post's answer is written
- **Then** the page is planned and its plan and the plan read back from a plans file write for every model what Avalonia's render writes, the template of that model's content; the post's answer shows the new content, which Avalonia's control holds in its other presenter.

### NAVIGATION-115: Changed transitioning content plays its transition

- **Given** a page whose transitioning content is marked `data-aioros-transition="fade 400 ease-in ease-out"`, holding a named field, and one marked `slide-x 300 linear linear 0`
- **When** an answer changes the content, an answer writes the same content again, and a visitor who prefers reduced motion gets an answer that changes it
- **Then** after the first, the old content stays in an inert layer marked `data-aioros-leaving` whose fields have no name, fading out over 400 ms with `ease-in` while the new content fades in with `ease-out`, and the layer is removed once it has finished; the slide moves the layer out to `translateX(100%)` and the new content in from `translateX(-100%)`; the same content plays nothing, nor does a visitor who prefers reduced motion; the page as it opens plays nothing.

### NAVIGATION-119: A 3D rotation transition turns the pages as Avalonia does

*Precedent: Avalonia's `Rotate3DTransition.Start`, read with ilspycmd: it derives from `PageSlide` and animates a `Rotate3DTransform` on both presenters at once, the old one from 0° to −90° (90° backward) with `SlideOutEasing` and the new one from 90° (−90° backward) to 0° with `SlideInEasing`, about the vertical axis (`AngleY`) for a horizontal orientation and the horizontal axis (`AngleX`) for a vertical one, its `Depth` the parent's width or height unless it names one and its `CenterZ` minus half of it, so both turn as faces of a cube; the template's panel does not clip them, and the control clips them at its bounds, as every templated control does (LAYOUT-265). CSS 3D transforms write the same projection (`perspective()` with the cube's center through `translateZ`), as the `turn` of a 3D rotation transform already does.*

- **Given** a `TransitioningContentControl` with a `Rotate3DTransition` of 400 ms, one reversed with a vertical one of 250 ms, a 600 px depth and a cubic ease in, and a 300 × 200 control with the first, showing a red page
- **When** they are written, and in Chromium with the framework's transition module an answer changes the red page into a blue one and the animations are held at their middle
- **Then** they are marked `data-aioros-transition="turn-x 400 linear linear 1 _"` and `turn-y 250 linear cubic-bezier(.33,1,.68,1) 0 600` (not the slide their base class names); the leaving layer, laid out as the control lays out its content, is the red page turned −45° and the blue page is turned 45°, and the web's pixels are the desktop render's of the two pages with `Rotate3DTransform` angles of −45° and 45°, a depth of 300 and a center 150 px deep, in a panel that clips them at the control's bounds: at most 3% of the sampled pixels differ.

### NAVIGATION-120: The leaving content keeps its look while it leaves

*Precedent: Avalonia's `TransitioningContentControl` animates the old content's presenter as it was laid out; React's `<ViewTransition>` and the View Transitions API keep a snapshot of the old view, so the leaving view never takes the new page's styles; found in the lab's Calendar, whose month (a uniform grid of cells) slid out as one row of unstyled boxes.*

- **Given** transitioning content marked `fade 400 ease-in ease-out` whose content is a grid of class `m` whose rules come in a keyed style of the answer, and an answer whose content is a list of class `w` written by a new version of that keyed style, without the rules of `m`
- **When** the second answer is shown
- **Then** the leaving layer's grid is still laid out as a grid of two columns while it fades, the head holds no other version of the keyed style, and once the layer is removed the rules of `m` are gone from the page.

### NAVIGATION-124: A menu item's sub-items from its items source are styled as Avalonia styles them

*Precedent: Avalonia's `MenuItem` makes a `MenuItem` container for each datum of its `ItemsSource` and styles it with the app's `MenuItem.parent > MenuItem` setters (the documented way to give generated items their header and command, as in the ControlCatalog's menu page); found in the lab's Folio, whose File › Open recent wrote an empty sub-menu.*

- **Given** a menu whose `File` item holds an item `Recent` with `ItemsSource` bound to the names `Open` and `Close`, and a style `MenuItem.recent > MenuItem` whose setters give each generated item the name as header and the view model's `OpenCommand` with the name as parameter
- **When** the page is written, and a post presses the second generated item
- **Then** `Recent`'s sub-menu holds two command items, `Open` and `Close`, each posting `_btn` with its name as parameter, and the post runs `OpenCommand` with `Close`; the page's plan writes what Avalonia shows for two, three and no names, `Recent` being a plain item without a sub-menu for none.

### NAVIGATION-125: A menu item whose click the page's code handles runs its handler

*Precedent: Avalonia raises `MenuItem.Click` as the item is pressed, the usual way to give an item code of its own, as `Button.Click`, whose press the web posts and the server raises; Blazor Server and Phoenix LiveView send such a click to the server, where its handler runs; found in the lab's StudioShell, whose `Click` items were written as inert rows.*

- **Given** a page whose menu holds an item without a command whose `Click` the page's code handles (a site of kind `'l'`), and an item with neither
- **When** the page is written, and a post presses the first item
- **Then** the first item is a submit button posting `_btn`, the second a plain row, and the post runs the page's handler once.

### NAVIGATION-126: A menu item with a command is clicked as Avalonia's menu clicks it

*Precedent: Avalonia's menu clicks an item (`DefaultMenuInteractionHandler.Click`, Avalonia 12.2.1) by flipping a toggle item without sub-items, then raising `MenuItem.Click`, whose class handler (`MenuItem.OnClick`) runs before the item's own handlers, runs the command unless the click is handled, and marks it handled; a handler subscribed in XAML then does not run, and one added with `handledEventsToo` sees the click handled; Blazor Server and Phoenix LiveView raise the server's event as the browser's click arrives; found reading `CommandPresses`, which ran an item's command without raising its click.*

- **Given** a page whose menu holds an item with a command logging `archived`, a `Click` handler in XAML logging `archive clicked` and a handler added with `handledEventsToo` logging whether the click was handled, and a check box item with a command logging the model's `Pinned`, its `IsChecked` bound two way to `Pinned`, which is false
- **When** a post presses the first item, and another post presses the second
- **Then** the first post logs `archived`, then `seen True`, and not `archive clicked`; the second sets `Pinned` before its command runs, which logs `pin True`; the plan leaves both presses to the engine.

## Transitioning content the visitor acts in

### NAVIGATION-127: A command button in a transitioning content's template runs in the content the list selected

- **Given** a `TransitioningContentControl` with a `CrossFade` whose `Content` is the game a `ListBox` selects (`SelectedIndex` bound two way) and whose `ContentTemplate` holds a `Play` button bound to the page's command through `$parent[UserControl]` (Arcade Hub's hero)
- **When** a post selects the second game, and a post from that answer presses its `Play` button
- **Then** the second post is answered with 200, runs the command once on the second game and keeps it selected, instead of being refused as stale (409) and reloading the page on the first game: the button the answer wrote is the one the content shows after the selection's transition, whichever of the control's two presenters holds it.

## Lab navigation, fourth batch

### NAVIGATION-128: A tab whose header holds a button keeps it inside it

*Precedent: HTML's parser closes an open `<button>` at a nested `<button>`, so a tab written as a button around a header's close button is cut in two and its parts land outside the tab list; WAI-ARIA's tabs pattern lets a tab be any element with `role="tab"`, so a header holding an interactive control is written as one, the strip's script ignoring a click on that control. Found in the lab's Conductor, whose closable pipeline tabs lost the last one.*

- **Given** a tab control with two tabs whose headers dock a button beside their name and a third with a text header
- **When** it is parsed by Chromium
- **Then** the tab list holds the three tabs, the first two `<div role="tab">` each holding its button, the third with none.

### NAVIGATION-129: A Fluent expander is drawn from its template

*Precedent: Fluent's `Expander` template is a dock panel of a toggle header (48 px at least, its content padded 16 px, a 32 px chevron box at its end turned half a turn while expanded, the corners all rounded while closed and the top ones while open) above a bordered content box (`ExpanderContentDownBorderThickness`, 16 px padding); found in the lab's Hearth, whose headers were 36 px with a leading chevron, so every position under the first moved.*

- **Given** a 500 px stack of an expanded expander with `CornerRadius="16"` holding a text, a closed one, and a text
- **When** they are laid out in Chromium
- **Then** each header, the content and the text after start where the desktop puts them; the chevron turns `rotate(180deg)` while open, and the open header's corners are `16px 16px 0px 0px`.


### NAVIGATION-130: A page's own popup opens anchored on its target in every answer

*Precedent: Avalonia places a `Popup` on its `PlacementTarget` (else the control that holds it) for as long as `IsOpen` holds; the web's equivalent is an anchored popover (the `popover` attribute with CSS anchor positioning, as Radix Popover floats its content on its trigger). Found in the lab's Waypoint, whose callout, placed by the page's code on the selected marker, was written as a post's notice fixed in the middle of the map that faded after 5 s and never opened again for another vessel.*

- **Given** a page of three named boxes and a `Popup` with `Placement="Top"`, `VerticalOffset="-8"` and `PlacementTarget` bound to the second box, its `IsOpen` bound to the model's flag, its child a bordered text and a button
- **When** the page is rendered with the flag set and laid out in Chromium
- **Then** the second box's element carries the popup's anchor name, the popup is a `<div popover="manual" class="fly" data-aioros-open>` holding the text whose `position-anchor` is that name, and its bottom edge is 8 px above the box with its centre on the box's centre
- **When** the flag is clear and a command sets it, and when it is set and another command leaves it set
- **Then** both answers write the popover open on the box, and neither writes it as a notice (`class="notice`)
- **When** the flag is clear
- **Then** the popover is written without `data-aioros-open`, its text inside it.

## Lab web limits

### NAVIGATION-140: A popup the model opens follows the model

*Precedent: Avalonia's `Popup.IsOpen` shows or hides its child in its own host; a plan writes a flag that only changes how Avalonia shows a control once per value (`ValueVariants`), and the HTML `popover` attribute shows a surface the framework's script opens (`data-aioros-open`). Found in the lab's Waypoint, whose callout `Popup IsOpen="{Binding HasSelection}"` sent its map to the engine.*

- **Given** a page `Popup` placed on a named border with `IsOpen` bound to the model, light dismiss off, holding a text bound to the model
- **When** the page is compiled with the popup closed and written from its plan with it open, and the other way round
- **Then** the page keeps its plan, also read back from a plans file, and writes what Avalonia renders for each: the popover marked `data-aioros-open` with the model's text while the model opens it, and without the mark while it does not.

## Lab layouts, control batch 1

### NAVIGATION-141: A narrow pane opens in its split view at its placement

*Precedent: Avalonia's `SplitView` template lays its pane in the split view's own box at the side of its `PanePlacement`, at any width; the drawer below `a:Web.CollapseBelow` is this framework's (NAVIGATION-01). Found in the lab's Harvest, whose box (`PanePlacement="Right"`, an overlay below 700 px) covered the page from its top, over the header, at the left, where the desktop overlays it below the header, flush right.*

- **Given** a dock panel of a 60 px header over an overlay split view whose 300 px pane at the right is open by its binding
- **When** the page is written from its plan and laid out in Chromium at 390 × 600, below the breakpoint
- **Then** the pane is at `90 60 300 540` (left, top, width, height) and the page matches Avalonia's render within 1% of its pixels.

### NAVIGATION-142: A tree item's header stretches across its row

*Precedent: Fluent's `TreeViewItem` template lays the header presenter in the star column of its `Auto, *` grid, stretched by the item's `HorizontalAlignment`, and the presenter stretches its content. Found in the lab's Rota, whose rooms' `*,Auto` grids put their counts next to the names on the web, at the row's right edge on the desktop.*

- **Given** a 300 px tree whose branches' template is a `*,Auto` grid of the name and the count, expanded
- **When** the page is laid out by Avalonia and in Chromium
- **Then** each count ends where Avalonia's does, within 2 px.

### NAVIGATION-143: An expander's chevron rests as Avalonia's after a post in a container query

*Precedent: Fluent's `Expander` turns `Path#ExpandCollapseChevron` with `FillMode="Both"` animations keyed on the toggle's tag (`Expander.xaml`, `[Tag=expanded]` ends at 180°, `[Tag=collapsed]` runs from 180° to 0°), so a settled chevron is at 0° closed and 180° open; the engine answers a post on a clock that stands still (`PageClock`), and tracing a container query restyles the page, which restarts the closed chevron's animation at its first frame. Found in the lab's Kiln, whose collapsed "Notes" expander showed the open chevron after "Reset".*

- **Given** a dock panel with a container query holding an expander whose `IsExpanded` the model gives, closed, a second expander, closed, and a button whose command opens the first
- **When** the button is pressed and the post's answer is laid out in Chromium
- **Then** the open expander's chevron is turned half a turn (`matrix(-1, 0, 0, -1, 0, 0)`) and the closed one's is not turned (`none`).

## Lab layouts, control batch 3

### NAVIGATION-144: An inline split view squeezes its content in a narrow window

*Precedent: Avalonia's `SplitView` lays out an `Inline` pane beside its content at any width, the content taking what the pane leaves (`SplitView.xaml`, Avalonia 12.2.1); a drawer below a breakpoint is the web's own choice, which an app asks for with `a:Web.CollapseBelow`. Found in the lab's Mash, whose open 260 px pane at 390 px squeezed the batch into 130 px on the desktop and lay over it on the web.*

- **Given** an `Inline` `SplitView` with its 260 px pane open and no `a:Web.CollapseBelow`, its content a text `Reading`
- **When** Avalonia renders it at 390 × 300 and the page is written and laid out in Chromium at the same size
- **Then** `Reading` starts 260 px from the left on both.

### NAVIGATION-145: An edge-aligned flyout without room on its side flips across

*Precedent: Avalonia's popup positioner flips a popup on X and on Y apart when it leaves the screen (the default `PopupPositionerConstraintAdjustment` holds `FlipX` and `FlipY`; `ManagedPopupPositioner`, Avalonia 12.2.1), so a `BottomEdgeAlignedRight` flyout whose anchor is near the window's left edge opens with its left edge at the anchor's. Found in the lab's Fern, whose watering flyout opened pushed against the window's left side on the web.*

- **Given** a 1600 px window holding a button 10 px from its left edge and another 10 px from its right edge, each with a 220 px `Flyout` placed `BottomEdgeAlignedRight`
- **When** each flyout opens in Chromium
- **Then** the first flyout's left edge is at its button's left edge, and the second's right edge at its button's right edge.

## Lab layouts, control batch 4

### NAVIGATION-146: A tree item of two lines is as tall as on the desktop

*Precedent: Fluent's tree item draws its row as a `Border` with the item's `BorderThickness`, 1 px from `TreeViewItemBorderThemeThickness`, around its header, at least `TreeViewItemMinHeight` (32) tall (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/TreeViewItem.xaml:59-74`, `Accents/FluentControlResources.xaml:746-747`), so a header taller than 30 px makes a row 2 px taller than the header. Found in the lab's Rinse, whose two-line order rows were 2 px shorter on the web.*

- **Given** an expanded tree of two groups whose leaves are a stack of a semibold text and a 12 px text, 1 px apart
- **When** Avalonia renders it at 340 × 300 and the page is written and laid out in Chromium at the same size
- **Then** the second group's title starts within 1 px of where the desktop draws it: each leaf row keeps the transparent 1 px border every state of the item shares, written in its rest look alone, so the item writes no focus look of its own, whose background would hide the selected one's (Fluent's focused item looks as it does at rest).

### NAVIGATION-147: A split view's pane length follows a container query

*Precedent: `OpenPaneLength` is a styled property (Avalonia 12.2.1 `src/Avalonia.Controls/SplitView/SplitView.cs:65-68`), so a `ContainerQuery`'s setter gives it while the query holds (`src/Avalonia.Base/Styling/ContainerQuery.cs`), and Fluent's template binds the open pane's width to it (`src/Avalonia.Themes.Fluent/Controls/SplitView.xaml:374`). Found in the lab's Allot, whose pane narrowed from 260 to 150 px below 760 px on the desktop and stayed 260 px on the web. The pane's rule, named for its length, is varied under the query's `@container` as any rule a container query changes (LAYOUT-252).*

- **Given** a width container holding an inline split view whose open pane is 260 px by a style and 150 px by a container query below 760 px
- **When** Avalonia renders it at 600 and 1000 px and the page is written and laid out in Chromium at both widths
- **Then** the content starts at 150 px and at 260 px on both targets.

## Lab plans, control batch 6

### NAVIGATION-148: An unselected tab's content is laid out in the room the selected one has

*Precedent: Avalonia's `TabControl` shows the selected tab's content in its `PART_SelectedContentHost` and lays it out there (Avalonia 12.2.1 `Avalonia.Controls` `TabControl.UpdateSelectedContent`, `TabControl.cs:320-363`, decompiled with ILSpy, sets `SelectedContent`, which the host shows), so an `Arc` filling a 140 × 140 grid is 140 px whichever tab shows it; `Shape.ArrangeOverride` (`Shape.cs:345`) sizes a box shape with no size of its own by the room it is arranged in. The web writes every tab's panel, the unselected ones from a hidden presenter the host's panel holds, which nothing laid out, so a shape there fell back to 100 × 100 and the plan, which writes every tab from the selected one, did not reproduce the page. Found in the lab's Rink, whose session gauge left its page to the engine.*

- **Given** a tab control over two sessions whose content template holds a 140 × 140 grid with two arcs, one of them sweeping by the session's bound angle
- **When** the page is compiled
- **Then** every tab's arcs are written as 140 × 140 `<svg>`s and the plan is reusable.

## Lab layouts, control batch 7

### NAVIGATION-149: A left tab strip's selected pipe is centred beside its header

*Precedent: Fluent's `TabItem` theme sizes `PART_SelectedPipe` 2 by 24 px with `HorizontalAlignment="Left"` and `VerticalAlignment="Center"` when `TabStripPlacement` is `Left` (`TabItem.xaml:122-128`). Found in the lab's Quiver, whose pipe the web drew at the top of the header over its first letter: a centred pipe was placed from its start edge.*

- **Given** a `TabControl` with `TabStripPlacement="Left"` and two tabs, the first selected
- **When** the page is written and laid out in Chromium
- **Then** the selected tab's pipe (`::after`) is 2 px wide and 24 px high, at the left of the tab's padding (12 px) and centred on the tab's height.

### NAVIGATION-150: A left tab strip keeps its headers' width in a narrow window

*Precedent: Avalonia's `DockPanel.ArrangeOverride` gives a left docked child its desired width before the rest (`DockPanel.cs:233-238`), and Fluent's `TabControl` docks its strip (`TabControl.xaml:34-37`), so the content is squeezed, never the headers; Fluent's `TabItem` indents a left strip's header by its presenter's `Margin="8,0,0,0"` (`TabItem.xaml:129-131`). Found in the lab's Quiver, whose strip shrank to 42 px at 390 px under its content.*

- **Given** a 390 px `TabControl` with `TabStripPlacement="Left"` whose first tab shows a text wider than the room left
- **When** the page is written and laid out in Chromium at 390 px beside the desktop render
- **Then** each header's text ends where the desktop's does and the content's text starts where the desktop's does, within 2 px.

### NAVIGATION-151: A tree row whose template has a context flyout stretches across its row

*Precedent: as NAVIGATION-142, Fluent's tree item lays its header in the star column of its row; a `ContextFlyout` changes nothing of the layout. Found in the lab's Sow, whose variety's `*,Auto` grid stayed at its content's width on the web, the row's stretching rule landing on the menu's wrapper, which takes no box.*

- **Given** a tree whose branch template is a `Grid ColumnDefinitions="*,Auto"` with a `ContextFlyout`, holding a title and a count
- **When** the page is written and laid out in Chromium beside the desktop render
- **Then** each count ends where the desktop's does, at the row's right edge, within 2 px.

### NAVIGATION-152: A tab control's padding follows a container query

*Precedent: Avalonia applies a `ContainerQuery`'s setters whenever the container's width matches, the tab control's `Padding` among them, which Fluent's template gives its content hosts as their `Margin` (`TabControl.xaml:38-52`). Found in the lab's Quiver, whose side tabs drop their padding from 8 to 2 below 600 px: the web kept 8, so its score buttons wrapped four to a row where the desktop holds five.*

- **Given** a container holding a left-placed `TabControl` whose `Padding` is `40,0,0,0`, and `4,0,0,0` under a container query below 700 px
- **When** the page is laid out at 500 and at 1000 px on both targets
- **Then** the content starts 36 px further from its tab header at 1000 px than at 500 px, at the same places on the web as on the desktop.


### NAVIGATION-153: A tab strip's items presenter margin is kept once, around the strip

*Precedent: Fluent's `TabControl` template lays its tabs in one `ItemsPresenter` (`TabControl.xaml:35-37`), so a `Margin` a style gives `PART_ItemsPresenter`, or Fluent's own `TabControlTopPlacementItemMargin` (`TabControl.xaml:60-62`), is laid around the whole strip, once (`Layoutable.ArrangeCore`). Found in the lab's Conductor, whose left tabs take a `12,16,0,0` presenter margin: the web added it to every tab, so each row stood 16 px further from the one above than on the desktop.*

- **Given** a left-placed `TabControl` with three tabs whose `PART_ItemsPresenter` has the margin `12,16,0,0`
- **When** the page is laid out on both targets
- **Then** the tab headers start at the same places on the web as on the desktop: the first 16 px down and 12 px in, the next ones as close to it as the tabs' own margins put them.

## Lab layouts, control batch 8

### NAVIGATION-154: A split view's display mode follows a container query

*Precedent: `DisplayMode` is a styled property (Avalonia 12.2.1 `src/Avalonia.Controls/SplitView/SplitView.cs:48`), so a `ContainerQuery`'s setter gives it while the query holds (`src/Avalonia.Base/Styling/ContainerQuery.cs`), and the template's `:overlay` and `:inline` pseudo-classes, which the mode sets (`SplitView.UpdateVisualStateForDisplayMode`, `SplitView.cs:519`, called on its change at `:333`), place the pane over the content or beside it. Found in the lab's Baize, whose pane, set to `Overlay` by a container query at 390 px, lay over the full-width grid on the desktop and stayed inline on the web beside a 90 px content column: the pane's state rules were keyed on the mode at the compile width. They are varied under the query's `@container` as any rule a container query changes (LAYOUT-252), the state's rules naming the pane's class of the same state.*

- **Given** a width container holding an open split view with a 200 px pane, `Inline` by a style and `Overlay` by a container query below 500 px
- **When** Avalonia renders it at 400 and 1000 px and the page is written and laid out in Chromium at both widths
- **Then** the content starts at 0 and at 200 px on both targets: under the pane in the narrow container, beside it in the wide one.

## Lab interactions, control batch 8

### NAVIGATION-156: An overlay pane covers the content's raised parts

*Precedent: Fluent's split view draws its pane in `PART_PaneRoot` with `ZIndex="100"` beside `ContentRoot`, which holds the content (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/SplitView.xaml:40-60`), and a `ZIndex` orders a control only among its panel's children, so nothing in the content draws over an open pane. Found in the lab's Baize, whose data grid's sticky header showed through the overlay pane at 390 px.*

- **Given** an open overlay split view with a white 150 px pane over content holding a red border raised with `ZIndex="5"`
- **When** it is laid out in Chromium beside Avalonia's render
- **Then** the pane's area shows no red on either target: the content of a split view whose pane can overlay it is a stacking context of its own under the pane, and an inline one is written as before.

### NAVIGATION-155: A tool tip placed at the pointer opens beside the pointer

*Precedent: `ToolTip.Placement` defaults to `Pointer` (Avalonia 12.2.1 `src/Avalonia.Controls/ToolTip.cs:42`) and `VerticalOffset` to 20 (`:54`); for that placement the positioner anchors the popup's top left to a 1 × 1 rectangle at the pointer's last position, offset by the tip's offsets, with the bottom-right gravity (`src/Avalonia.Controls/Primitives/PopupPositioning/IPopupPositioner.cs:480-488`), and the tip stays where it opened. Found in the lab's Punch, whose shift tips opened below and right of the pointer on the desktop and above their row on the web.*

- **Given** a 300 × 100 border with a text tool tip shown at once and Avalonia's default placement, and the overlay module
- **When** the pointer rests on it at 100, 40 in Chromium until the tip shows, then moves to 200, 70
- **Then** the tip's bubble starts right of the pointer and 20 px below it, within the room its theme keeps around the bubble (up to 12 px), and stays there after the move. The same holds when the border sits in a `Viewbox` that scales it by 1.5, whose transform the tip shares: it still opens at the pointer, the room scaled with it. With a show delay of 300 ms and the page moved 50 px right under the resting pointer before the tip shows, the tip still opens beside the pointer, placed again when it shows; once the pointer leaves the border, the tip returns to its own placement (no position of its own left).

## Right-to-left popups

### NAVIGATION-157: A popup is placed on the mirrored side in a right-to-left flow

*Precedent: a popup inherits its flow from its target (`Popup.SetPopupParent`, `PopupFlyoutBase.ShowAtCore`, Avalonia 12.2.1 `src/Avalonia.Controls/Flyouts/PopupFlyoutBase.cs:287-288`), and the positioner swaps its anchor point's and its gravity's left and right when the popup flows right to left, keeping its offsets physical (`PopupPositionerExtensions.Update`, `src/Avalonia.Controls/Primitives/PopupPositioning/IPopupPositioner.cs:545-569`); it places a popup axis by axis from its anchor point toward its gravity (`ManagedPopupPositioner.Gravitate`, `ManagedPopupPositioner.cs:65-82`). A CSS `position-area` keeps its physical sides under `dir="rtl"` (CSS Anchor Positioning 1 §3.1.1 resolves `left` and `right` physically), so the web swaps them where it writes the area. An anchor-and-gravity placement was mapped to the vertical side with the anchor's edge as its span, below the target, where the positioner opens it beside the target from the anchor's top: it is now mapped axis by axis in both flows.*

- **Given** in a right-to-left stack a button with an open popup placed `Right`, one placed `BottomEdgeAlignedLeft` under a wider button, one placed `Bottom` with a horizontal offset of 30, one placed by anchor `TopRight` and gravity `BottomRight`; the same anchor-and-gravity popup and one placed by anchor `BottomLeft` and gravity `BottomRight` in a left-to-right stack; and, in a right-to-left flow, a menu item's submenu and a menu bar item's menu
- **When** the popups are rendered by Avalonia and by Chromium and compared element by element, and the menus rendered
- **Then** each popup's child is where the desktop draws it: left of its button, aligned with its button's right edge, 30 px right of its centered place, left of its button from its top, right of the left-to-right button from its top, and below it from its left edge; the submenu's area is `left span-bottom` and the menu bar's menu's `bottom span-left`.

### NAVIGATION-158: A split view's side pane is at the mirrored edge in a right-to-left flow

*Precedent: Fluent's split view lays its pane beside its content in its template (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/SplitView.xaml:40-60`), which Avalonia draws mirrored in a right-to-left split view (`Visual.cs:840-861`), so a pane placed `Left` is at its right; a flex row already follows the direction, but the narrow drawer's inset was physical, and a split view whose own `FlowDirection` was set wrote no `dir` at all, as its writer writes no attributes of its own: such a control's first element now carries its `dir`.*

- **Given** an open inline split view with `FlowDirection="RightToLeft"` and a 100 px pane placed left, the same with the pane placed right, and an open overlay split view in a right-to-left panel, each 390 px wide
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** the left pane is at the right edge and the content left of it, the right pane at the left edge, and the overlay pane over the content's right edge, where the desktop draws them.

### NAVIGATION-159: A tool tip and a context menu placed at the pointer open toward the left in a right-to-left flow

*Precedent: the pointer placement anchors the popup's top left to the pointer with a bottom-right gravity (`IPopupPositioner.cs:480-488`), swapped to its top right and a bottom-left gravity in a right-to-left flow (`:545-569`), and flipped back across when it would leave the screen on the left (`ManagedPopupPositioner.cs:158-164`).*

- **Given** a right-to-left stack 300 px wide holding a 100 px high border with a text tool tip shown at once and, below it, a border with a context menu, and the overlay module
- **When** the pointer rests on the first at 200, 40 in Chromium until the tip shows, and the second is right-clicked at 200, 140, and at 5, 140
- **Then** the tip's bubble ends at the pointer and starts left of it, 20 px below it, the menu's right edge is at the pointer, and where it would leave the page on the left it opens right of the pointer instead.

## Conformance, expanders

### NAVIGATION-160: An expander's content is placed where its presenter's content alignments put it

*Precedent: Fluent's expander content is a border holding a content presenter bound to the expander's `HorizontalContentAlignment` and `VerticalContentAlignment` (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/Expander.xaml:215-255`), which arranges a content that is not stretched at its own width, never wider than the border, where those alignments say (`src/Avalonia.Controls/Presenters/ContentPresenter.cs:695-769`); an app's theme `BasedOn` Fluent's that sets other values keeps that template (`src/Avalonia.Base/Styling/ControlTheme.cs:32`). The web stretched the content across the expander whatever its alignments, and laid out a theme based on Fluent's as a plain control.*

- **Given** the matrix's expander in an automatic column, a horizontal stack, a dock, a wrap panel and a scroll viewer, with its content alignments set by a style, a binding and a theme based on Fluent's
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** the expander's box, its header and its content are where the desktop draws them, within 2 px.

### NAVIGATION-161: An expander whose height is pinned keeps its content where Fluent's template arranges it

*Precedent: Fluent's expander is a dock panel of its header and a content border, both with the expander's `MinHeight` (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/Expander.xaml:218-253`); when its own height, a maximum, a stretch or its parent's room pins it below what they ask, the dock panel gives the content border the room left after the header, which may be negative, and `Layoutable.ArrangeCore` centers the border over it (`src/Avalonia.Base/Layout/Layoutable.cs:690-740`), so its content is drawn over the header's lower half and past the expander's edges. The web's open details clipped its content (`::details-content` is `overflow:hidden` in Chromium) and started it below the header; the pinned expander's content slot is a flex column that centers it in the room left, lets it overflow, and never shrinks it.*

- **Given** the matrix's expander held to 24 px high, or by its parent's room, in a grid, an automatic column, a vertical and a horizontal stack, and a border, with its content alignments set by a style, a theme, a binding and a local value
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** the content is shown where the desktop shows it and its box is where the desktop draws it, within 2 px.

## Conformance, menus

### NAVIGATION-162: A menu bar's height is held by its limits

*Precedent: Fluent sets a menu's `Height` to `MenuBarHeight`, 32 px (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/Menu.xaml:14`, `:96`), and `Layoutable.MeasureCore` holds a height between the control's `MinHeight` and `MaxHeight`, the minimum winning (`src/Avalonia.Base/Layout/Layoutable.cs:562-581`, `MinMax`). The web wrote the bar's least height as its `Height` alone, so a bar held to 24 px stayed 32 px tall and its items 8 px lower than on the desktop.*

- **Given** the matrix's menu held to 24 px high in a grid, an automatic column and a vertical stack, from the theme, a local value and a binding, at 1600 px
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** the menu's box and each item's text are where the desktop draws them, within 2 px.
