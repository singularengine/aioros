# Focus

Focus declared in the markup a control writer or a library's slot renderer writes, run by the framework's script (`src/Targets/Aioros.Targets.Ssr/Documents/Scripts.cs`): an element that follows the finger with the focus (`data-aioros-follow`) and roving focus (`data-aioros-roving`, with `data-aioros-roving-escape` and `data-aioros-roving-ends`). The app never writes these attributes or any script; a library links `:focus` to its states in CSS (a chart's tooltip shown for its focused category).

13 criteria. Each has an identifier and exactly one test.

## Focus script

### FOCUS-01: The focus follows the finger

- **Given** an element marked `data-aioros-follow` holding descendants with `tabindex`
- **When** a finger touches one of them and moves over a second and a third
- **Then** each descendant under the finger takes the focus in turn (the nearest ancestor with `tabindex` of what `document.elementFromPoint` finds, inside the marked element), and when the finger lifts the last one keeps the focus; a touch on an element that is not inside a marked element moves no focus, and a finger over a part of the marked element with no focusable descendant leaves the focus where it was.

### FOCUS-02: Touch listeners let the page scroll unless captured

- **Given** an element marked `data-aioros-follow` in a page taller than the window
- **When** a finger drags up over it
- **Then** the page scrolls (the script's touch listeners are passive and prevent nothing)
- **When** an element marked `data-aioros-follow="capture"`, when the page is rendered
- **Then** the base styles give it `touch-action:none`, so the browser does not scroll while the finger moves over it and the focus still follows.

### FOCUS-03: Horizontal roving focus moves with the arrows

- **Given** an element marked `data-aioros-roving="horizontal"` holding four descendants with `tabindex`
- **When** the second has the focus and ArrowRight, ArrowLeft, End, ArrowRight, Home and ArrowLeft are pressed
- **Then**
  - The focus moves to the third, the second, the fourth, stays on the fourth, moves to the first and stays on the first (no wrapping, as Recharts' keyboard layer and the WAI-ARIA toolbar pattern stop at the ends), each handled key's default action prevented
  - ArrowUp and ArrowDown move nothing; whenever one of the descendants takes the focus, by a key or a click, it alone has `tabindex="0"` and the others `tabindex="-1"`; a key pressed in a text field inside the element that has no `tabindex` is left to the field.

### FOCUS-04: Vertical and both roving focus follow their arrows

- **Given** `data-aioros-roving="vertical"`
- **When** ArrowDown, ArrowUp, ArrowRight and ArrowLeft are pressed on its first descendant
- **Then** ArrowDown moves the focus to the second and ArrowUp back to the first, and the left and right arrows move nothing
- **When** `data-aioros-roving="both"`
- **Then** all four arrows move it.

### FOCUS-05: Escape blurs only when the roving element asks

- **Given** a roving element with `data-aioros-roving-escape`
- **When** Escape is pressed on its focused descendant
- **Then** that descendant loses the focus
- **When** a roving element without the attribute, when Escape is pressed
- **Then** the focus stays.

### FOCUS-06: Roving ends off leaves home and end alone

- **Given** a roving element marked `data-aioros-roving-ends="off"` holding three descendants with `tabindex`
- **When** the second has the focus and Home, End, ArrowRight and ArrowLeft are pressed
- **Then** Home and End leave the focus on the second and their default action is not prevented (as Recharts' `AccessibilityManager` ignores them), while ArrowRight moves it to the third and ArrowLeft back to the second, each prevented.

### FOCUS-11: Roving that keeps tabs moves over focusable items

- **Given** an element marked `data-aioros-roving="horizontal"` with `data-aioros-roving-tabs="keep"` and `data-aioros-roving-ends="off"` holding a button, a link, a popover's trigger button with its popover (holding a link) inside the element, and a disabled button, none with `tabindex`
- **When** the first button has the focus and ArrowRight is pressed three times and ArrowLeft once
- **Then** the focus moves to the link, the trigger, stays on the trigger (past it are only the disabled button and the popover's link, which the arrows skip) and back to the link, and no item's `tabindex` changes.

## Keyboard script

### FOCUS-07: Tabs switch with the click and the arrows

- **Given** a page whose markup has `data-aioros-tabs` boxes (ITEMS-05), one horizontal and one whose tab list is `aria-orientation="vertical"`, each with a disabled tab and its selected tab's hidden input inside a `data-change` group
- **When** the page loads
- **Then** the keyboard module (loaded only by pages that declare tabs or shortcuts) gives each tab and panel an id, each tab `aria-controls` naming its panel and each panel `aria-labelledby` naming its tab
- **When** a tab is clicked, or the focus moves with the arrows (left and right, or up and down when vertical, wrapping at the ends and skipping disabled tabs), Home or End
- **Then** that tab is selected at once (automatic activation): it alone has `aria-selected="true"` and `tabindex="0"`, its panel alone is shown, the hidden input names its index and a `change` event posts it, with no request to switch.

*Precedent: the WAI-ARIA Authoring Practices' tabs pattern with automatic activation, Radix Tabs' default (`activationMode="automatic"`, looping focus).*

### FOCUS-08: Shortcuts click their buttons

- **Given** buttons marked with key shortcuts (`data-aioros-key`, BUTTONS-96): one for Ctrl+K that opens a popover, one for Ctrl+Shift+S, and one for `/` without a modifier
- **When** the keys are pressed
- **Then**
  - The matching button is clicked (its popover opens, its post is sent) and the key's default is prevented
  - Meta+K works as Ctrl+K (cmdk's reading on macOS); a gesture without a modifier is ignored while the focus is in a text field and a gesture with one is not; keys that match no shortcut are left alone.

*Precedent: Avalonia's `HotKeyManager`, which runs a button's command from anywhere in its window; cmdk's Ctrl or Meta reading of a shortcut.*

### FOCUS-09: Scoped shortcuts take their scopes keys first

- **Given** key buttons (BUTTONS-97): a document-level Ctrl+K, a Ctrl+K marked `data-aioros-scope` right before a box holding a text field and an inner box, a disabled scoped Ctrl+J before the inner box with a document-level Ctrl+J, and a scoped `Delete` before the box
- **When** Ctrl+K is pressed with the focus in the box's field
- **Then** the scoped button is clicked and the document-level one is not
- **When** it is pressed with the focus outside the box (or on nothing)
- **Then** the document-level one is clicked
- **When** Ctrl+J is pressed inside the inner box
- **Then** the disabled scoped button is skipped and the document-level Ctrl+J is clicked
- **When** `Delete` is pressed while typing in the box's field
- **Then** nothing is clicked and the field keeps its default, and pressed on the box's button it is clicked.

*Precedent: Avalonia's `KeyboardDevice`, which walks from the focused element up through its ancestors' `KeyBindings` before the top level's, and a binding that cannot execute leaves the key unhandled for the next.*

## Keyboard navigation

### FOCUS-10: Keyboard xy navigation is written as roving focus

- **Given** a horizontal `StackPanel` with `XYFocus.NavigationModes="Keyboard"` holding buttons and a nested horizontal `StackPanel` (which inherits the mode), a vertical `StackPanel` with `XYFocus.NavigationModes="Enabled"`, a `WrapPanel` with `Keyboard` and `KeyboardNavigation.TabNavigation="Once"`, and a panel with neither
- **When** the page is rendered
- **Then** the first is `data-aioros-roving="horizontal"` and its nested panel carries no roving mark, the second `vertical`, the third `both`, each with `data-aioros-roving-ends="off"` (Avalonia's arrows move the focus; Home and End are not part of XY navigation), the first two with `data-aioros-roving-tabs="keep"` (every item stays in the tab sequence, as `TabNavigation` other than `Once` keeps it) and the third without (one tab stop), and the last carries no roving mark.

*Precedent: Avalonia's `XYFocus.NavigationModes`, which the desktop runs with the arrow keys, and `KeyboardNavigation.TabNavigation`; Radix's navigation menu (the arrows between its items, each still a tab stop).*

## Enter in a text box

### FOCUS-20: An Enter key binding of a text box fires while the visitor types in it

- **Given** a single-line text field written after its own `KeyBinding Gesture="Enter"` (a scoped key button), a submit button earlier on the page, and a multi-line text area with an Enter binding of its own
- **When** the visitor presses Enter in the text field, then in the text area
- **Then** the text field's binding runs once and nothing is posted, as Avalonia tries the focused element's key bindings and its ancestors' for a key the single-line `TextBox` leaves unhandled; Enter in the text area runs no binding (it types a new line, as `AcceptsReturn` handles it).

*Precedent: Avalonia's `KeyBinding` on a `TextBox`; found in the lab's Pulse, whose composer sent nothing on Enter and the browser's implicit submission pressed the first message's reaction instead.*

### FOCUS-21: Enter in a text field presses only the page's default button

- **Given** a text field, a submit button earlier on the page, and, on a second page, a button marked as the default (`data-aioros-default`, from `Button.IsDefault`) after that one
- **When** the visitor presses Enter in the text field on each page
- **Then** the first page posts nothing, and the second posts the default button alone (`_btn` naming it), never the first submit button the browser's implicit submission would press.

*Precedent: Avalonia presses a window's `IsDefault` button on an Enter nothing handled and nothing else; the HTML specification's implicit submission presses the form's first submit button, whatever it is.*

### FOCUS-22: An Escape key binding fires while the visitor types in a text field

*Precedent: Avalonia's `TextBox` leaves Escape unhandled, so a window's `KeyBinding Gesture="Escape"` closes an editor whatever has the focus, as the desktop render shows; found in the lab's Calendar, whose editor did not close on Escape with the caret in its title box.*

- **Given** a document-level key button for `Escape` and one for `KeyN` without a modifier, and a text field
- **When** the visitor presses Escape, then N, in the text field
- **Then** the Escape button runs once and the N is typed into the field without running its button.

### FOCUS-23: A page's key binding fires after a click on nothing

*Precedent: Avalonia keeps the focus where it was when the pointer presses an element that cannot take it, so a page's `UserControl.KeyBindings` still fire; the browser moves the focus to the body on such a click, or when the focused element leaves the page; found in the lab's Board, whose Escape did not close the drawer opened with the mouse.*

- **Given** a scoped key button for `Escape` before a box holding a button, and a page outside the box
- **When** the visitor focuses the button and clicks the empty page, then presses Escape; and, on a fresh page whose focus is on the body and was never given, presses Escape
- **Then** the Escape button runs both times.

### FOCUS-54: Tab follows the TabIndex a page sets and enters a TabNavigation="Once" container once

*Precedent: Avalonia's `KeyboardNavigationHandler` orders a container's tab stops by `TabIndex` and enters a container whose `KeyboardNavigation.TabNavigation` is `Once` at one element only (`Local`/`Once` modes); the HTML `tabindex` attribute orders positive values before the document's order, and the WAI-ARIA toolbar pattern keeps one tab stop in a toolbar. Found in the lab's Gridlock, whose name box (`TabIndex="0"`), formula bar (`1`) and grid (`2`) come before a `TabNavigation="Once"` toolbar of two buttons (`3`): the web tabbed through the document's order and stopped on both buttons.*

- **Given** a page with a toolbar `StackPanel` (`KeyboardNavigation.TabNavigation="Once"`) of buttons "AutoSum" and "Clear" with `TabIndex="3"`, then a text box "Name" with `TabIndex="0"`, a text box "Formula" with `TabIndex="1"`, a data grid with `TabIndex="2"` and a button "Last" with no `TabIndex`, in Chromium
- **When** the visitor presses Tab six times from the page's start
- **Then** the focus goes to Name, Formula, the grid, AutoSum, Last, and then leaves the page: Clear is no tab stop (`tabindex="-1"`), the others carry `tabindex` one higher than their `TabIndex`.

## Lab interactions, control batch 2

### FOCUS-55: A tree is walked with the keyboard as Avalonia's tree is

*Precedent: Avalonia's `TreeView.OnKeyDown` moves the focus to the next or previous shown item on Down and Up, into an expanded item's first child, and `TreeView.OnGotFocus` selects the item a directional move focuses; `TreeViewItem.OnKeyDown` expands a collapsed item on Right (moving on as Down does otherwise), collapses an expanded one on Left, toggles it on Enter and selects on Space (`ItemSelectionEventTriggers`); the WAI-ARIA tree view pattern's roving tab stop and Home and End. Found in the lab's Apiary, whose tree did nothing on Down after a click on a hive.*

- **Given** a page in Chromium holding a tree written as ITEMS-349 whose selection posts as it changes, a yard expanded holding two hives with the first selected, and a tree that selects nothing holding a leaf and a collapsed branch with one child
- **When** the page loads
- **Then** exactly one item of each tree is in the tab sequence (`tabindex="0"`), the selected one or else the first, a branch's summary is out of it, and each branch carries `aria-expanded` as its details are open
- **When** the visitor clicks the first hive and presses Down
- **Then** the focus is on the second hive, whose radio is checked and posted as the tree's change, and it holds the roving tab stop, which it keeps once the answer is morphed in, as Avalonia's tree tabs back into the item that last held the focus (`KeyboardNavigation.TabOnceActiveElement`; FOCUS-58)
- **When** the visitor focuses the leaf of the other tree and presses Down, Right, Left, Enter, Down, Up, Home and End
- **Then** the focus goes to the branch, Right expands it (`aria-expanded="true"`), Left collapses it, Enter expands it again, Down focuses its child, Up the branch, Home the leaf and End the child, without posting.

### FOCUS-56: A repeater's items are entered once, through its first item

*Precedent: Avalonia's `ItemsRepeater` sets `KeyboardNavigation.TabNavigation="Once"` on itself (`ItemsRepeater.cs:93`), so Tab enters its items once, through the first tab stop, as FOCUS-54 writes a `Once` container's roving tab stop. The plan wrote a list's tab stops with one node that writes `-1` for every item but the first, but only for the items of an items host panel, so a repeater's items all took the first item's tab order and the lab's Bakehouse, whose cards are buttons in an `ItemsRepeater`, was answered by the engine. A card that holds controls of its own is a box over a button (BUTTONS-333), and that button, not the box, takes the card's place in the tab order. A repeater's items are numbered as a bound list's are, not given structural ids, as they already were when a bound `ItemsControl` happened to be around them.*

- **Given** an `ItemsRepeater` of three patches in a `ScrollViewer`, each a button holding a repeat button
- **When** the page is planned and written
- **Then** the plan writes what Avalonia writes, and only the first card's button is a tab stop: the other card buttons and every repeat button are written with `tabindex="-1"`.

### FOCUS-57: The focus stays on the element that held it when a post redraws it

*Precedent: on the desktop a post is no redraw: `TreeView.OnKeyDown` moves the focus to the next item (`TreeView.cs:616-631`, `next.Focus(NavigationMethod.Directional)`) and the item keeps it while the selection changes the model, so a second Down moves on from there. The web's answer is morphed into the page, and an element the morph replaces or moves loses the focus to `<body>`. The focus was kept only for a field with a `name`; found in the lab's Sow, whose tree selection posts on Down, so a second Down did nothing.*

- **Given** a page in Chromium holding a tree written as ITEMS-349 whose selection posts as it changes, its items with neither an id nor a name, inside a wrapper the post's answer writes as another element, so the morph replaces the tree
- **When** the visitor clicks the first item, presses Down, waits for the answer, and presses Down again
- **Then** after the first answer the focus is on the second item of the new tree, the second Down focuses the third item and posts its selection, and the posts carry the second item's value, then the third's.

### FOCUS-58: The focus stays on a row whose post takes its tab stop

*Precedent: a click on a desktop `TreeViewItem` focuses it, a focusable element pressed by the pointer, and selects it (`TreeViewItem.cs:322-333`, `TreeView.UpdateSelectionFromEvent`), and it keeps the focus while the model changes. The web writes the tree's tab stops for its selection, so the answer to a click's post writes the clicked row without the `tabindex="-1"` it had, and the browser takes the focus from an element that is no longer focusable. Found in the lab's Sow, whose rows lost the focus to `<body>` after each click, so Down did nothing.*

- **Given** a page in Chromium holding a tree whose selection posts as it changes, its unselected items written with `tabindex="-1"` and the selected one without
- **When** the visitor clicks the second item and the answer is morphed in
- **Then** one post was made and the focus is on the second item, now selected.


## Focus rings

### FOCUS-60: A focus ring is drawn inside the focused control, so a clip does not cut it

*Precedent: Avalonia arranges the focus adorner at the focused control's own size (Avalonia 12.2.1 `src/Avalonia.Controls/Primitives/AdornerLayer.cs:259`), with Fluent's `SystemControlFocusVisualMargin` of 0 (`src/Avalonia.Themes.Fluent/Controls/AdornerLayer.xaml:4`), and clips it only by its ancestors' clips (`AdornerHelper.CalculateAdornerClip`), so a button that fills a clipping user control and a check box or radio button that fills a clipping border show their whole ring, around the whole control. The browser drew its outline outside the focused element, or around a toggle's mark alone, which a clipping parent cut.*

- **Given** a button stretched in a 160 by 40 user control, which clips by default, and a check box and a radio button each in a 160 px wide border with `ClipToBounds="True"`
- **When** the visitor presses Tab three times in Chromium
- **Then** each control's focus ring shows along all four inner edges of the control's box: its top, right, bottom and left.

### FOCUS-61: A list box is one tab stop, as its type makes it

*Precedent: `ListBox` and `Menu` override the default of `KeyboardNavigation.TabNavigation` to `Once` (Avalonia 12.2.1 `src/Avalonia.Controls/ListBox.cs:67-69`, `Menu.cs:40-42`), so Tab enters a list box once, at its item, and leaves it with the next press, whatever its items hold. The web read the mode only where the page set it, so a button inside a list's item was a tab stop of its own.*

- **Given** a button, a list box whose two items each hold a text and a button, and a button after it
- **When** the visitor focuses the first button and presses Tab twice in Chromium
- **Then** the focus goes to the list's radio and then to the button after the list, never to a button inside an item.
