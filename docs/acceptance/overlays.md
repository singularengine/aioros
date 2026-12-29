# Overlays

Overlay behaviors declared in the markup the control writers write (`data-aioros-overlay`), run by a module of the framework's script (`src/Targets/Aioros.Targets.Ssr/Documents/OverlayScript.cs`, loaded by `Scripts.cs` only where a page declares it), and the prompts and notices the framework's script shows (`Scripts.cs`). The behaviors follow the WAI-ARIA Authoring Practices (menu, menubar, tooltip, dialog patterns) and Radix's primitives where the APG leaves a choice; the popover API and the `<dialog>` element give the rest (light dismiss, Escape, the top layer, the focus given back). The app never writes these attributes or any script.

31 criteria. Each has an identifier and exactly one test.

## Overlay script

### OVERLAY-01: The overlay module loads only where pages declare it

- **Given** a page without `data-aioros-overlay` and a page with a menu popover marked so
- **When** each is opened (directly and by a client navigation) and a post answers the first
- **Then** only the second loads the overlay module `/_aioros/overlay/{hash}.js`, served as `text/javascript` and cached `immutable`, and an unknown hash is 404.

### OVERLAY-02: Menus move the focus with the keyboard

- **Given** a menu popover `role="menu"` of items (`role="menuitem"`, one `disabled`, one `menuitemcheckbox`) opened by its trigger
- **When** it opens
- **Then**
  - The first item has the focus
  - ArrowDown and ArrowUp move it without wrapping and skip the disabled item, Home and End go to the ends, a typed letter goes to the next item whose text starts with it (two letters typed within a second to the item starting with both), and ArrowDown on the trigger of a closed menu opens it
  - Escape closes it and gives the focus back to the trigger.

### OVERLAY-03: Sub menus open with the pointer and the arrows

- **Given** a menu with an item that opens a sub-menu (`aria-haspopup="menu"`)
- **When** the mouse moves over an item
- **Then** the item takes the focus
- **When** the mouse rests on the sub-menu's item for 100 ms
- **Then**
  - The sub-menu opens with the focus left on its item, and moving to another item of the menu closes it
  - ArrowRight on the item opens the sub-menu with the focus on its first item, and ArrowLeft there closes it and gives the focus back to its item.

### OVERLAY-04: Menu bars move between their menus

- **Given** a menu bar (`role="menubar"`) of two items that open menus
- **When** ArrowRight and ArrowLeft are pressed on a bar item
- **Then**
  - The focus moves to the next or previous bar item (wrapping)
  - ArrowDown opens the item's menu
  - ArrowRight in an open menu closes it and opens the next bar item's menu.

### OVERLAY-05: Context menus open at the pointer

- **Given** an area marked `data-aioros-context` with a context menu popover (`class="menu cm"`)
- **When** it is right-clicked
- **Then**
  - The browser's own menu is prevented and the popover opens at the pointer (its `--aioros-x` and `--aioros-y`), moved left or up to stay in the view near the right or bottom edge, with the focus on its first item
  - Shift+F10 on the focused area opens it at the area's bottom-left corner; a right click inside the open menu opens nothing else.

### OVERLAY-22: A context menu opened before the overlay module loads opens once it has

- **Given** an area marked `data-aioros-context` with its context menu popover, on a page whose overlay module (loaded on demand after the page) has not arrived yet
- **When** the area is right-clicked, then the module arrives
- **Then**
  - The browser's own menu is prevented and nothing opens while the module is missing
  - Once the module has loaded, the right click is replayed and the menu opens at the pointer where the click was.

### OVERLAY-06: Hover cards open and close after their delays

- **Given** a control wrapped in `data-aioros-hover` with `data-open="700"` and `data-close="300"` and its `popover="hint"` card
- **When** the mouse rests on the control
- **Then**
  - The card opens after 700 ms and not before; moving into the card keeps it open; leaving both closes it 300 ms later
  - Tab focus on the control (`:focus-visible`) opens it after the delay and moving the focus away closes it
  - Escape closes it.

### OVERLAY-07: Clicked flyouts toggle with their control

- **Given** a control wrapped in `data-aioros-click` with its popover
- **When** the control is clicked
- **Then** the popover opens, and a click on the control while it is open closes it (the light dismiss on the press does not let the click reopen it); a click inside the popover leaves it open.

### OVERLAY-08: Tool tips hide on escape and skip their delay

- **Given** two controls with tool tips (`.tip` with a 400 ms `--tip-delay` and `data-between="300"`)
- **When** the mouse rests on the first
- **Then**
  - Its tip shows after the delay
  - Escape hides it while the pointer stays, and so does a press of any mouse button on its control (a right press opening a context menu included), as Avalonia's `ToolTipService` closes the tip on every button down (Avalonia 12.2.1 `src/Avalonia.Controls/ToolTipService.cs:96-102`); leaving it and resting on the second within 300 ms shows the second's tip at once, and after more than 300 ms with no tip shown the delay applies again; a click's focus does not show a tip and Tab's focus does.

### OVERLAY-09: Hover triggers open their popovers after their delays

- **Given** a row of two buttons with `popovertarget`, `data-hover-open="200"` and `data-hover-close="150"`, each followed by its popover (Radix's NavigationMenu triggers)
- **When** the mouse rests on the first
- **Then**
  - Its popover opens after 200 ms and not before; moving into the popover keeps it open; moving onto the second button while the first is open opens the second at once and closes the first; leaving the second button and its popover closes it 150 ms later and not before; a click on a button whose popover hovering opened closes it and it does not reopen while the pointer stays
  - Tab's focus on a button opens nothing.

### OVERLAY-15: Switching popovers carry their motion

- **Given** a row of three buttons opened on hover (`data-hover-open`), the first two marked `data-switch`, each followed by its popover
- **When** the mouse opens the first and then moves onto the second
- **Then** the second popover opens with `data-motion="from-end"` and the first closes with `data-motion="to-start"`; moving back onto the first opens it with `from-start` and closes the second with `to-end`; a click on the second while the first is open does the same as the pointer; an opening that replaces nothing (after the row closed) carries no `data-motion`, and the third button, unmarked, never sets one.

*Precedent: Radix NavigationMenu, which sets `data-motion` on the content it shows and the one it hides from their items' order.*

### OVERLAY-25: A press outside a closing popover only closes it

*Precedent: Avalonia's `Popup.PointerPressedDismissOverlay` closes a light-dismissed popup on a press of its `LightDismissOverlayLayer` and raises the press again on the element under it only when `OverlayDismissEventPassThrough` is set, which it is not by default (`Popup.cs`, `LightDismissOverlayLayer.cs`; `FlyoutTests.Light_Dismiss_No_Event_Pass_Through_To_Button`, Avalonia 12.2.1); Radix's `DismissableLayer` with `disableOutsidePointerEvents` (its modal `DropdownMenu`) does the same on the web. The browser's own light dismiss lets the press through. Found in the lab's Fern, where a click on another plant card while a card's flyout was open selected that card.*

- **Given** a popover marked `data-aioros-outside="close"`, opened by its trigger, over a page holding a button, a checkbox and a text field
- **When** the visitor clicks the button, then reopens the popover and clicks the checkbox, then reopens it and right-clicks the page, then reopens it and clicks its trigger
- **Then**
  - Each press closes the popover, and the button receives no `pointerdown`, `mousedown`, `pointerup`, `mouseup` or `click`, the checkbox stays unchecked with no `change`, the right click opens no menu (its `contextmenu` is prevented), and the press on the trigger leaves the popover closed
  - The focus does not move to what was under the press
  - With the popover closed, a click on the button and Enter on the focused button reach it.

### OVERLAY-26: A press inside a popover closes only the closing popover above it

- **Given** a popover holding a button and a nested popover marked `data-aioros-outside="close"`, both open
- **When** the visitor clicks the outer popover's button
- **Then** the nested popover closes, the outer one stays open, and the button receives no `click`.

### OVERLAY-27: A popover that passes the press closes and lets it through

*Precedent: `OverlayDismissEventPassThrough="True"` raises the press on the element under the overlay (`Popup.PassThroughEvent`) and a context menu sets it (`ContextMenu.cs`); Avalonia closes on a press of any button, where the browser's light dismiss closes only on the primary one.*

- **Given** a popover marked `data-aioros-outside="pass"`, opened, over a button
- **When** the visitor clicks the button, then reopens the popover and right-clicks the page
- **Then** the click closes the popover and reaches the button, and the right click closes it too.

### OVERLAY-28: A press on the pass-through element reaches it and leaves the popover open

*Precedent: `OverlayInputPassThroughElement` takes its element out of the overlay's hit test (`LightDismissOverlayLayer.HitTest`), so a press there reaches the element and closes nothing; Fluent's menu bar items pass the bar (`Menu.xaml`), Aioros.Cosmo's navigation menu its row.*

- **Given** a popover marked `data-aioros-outside="close"` and `data-aioros-through="bar"`, opened, and a button inside the element whose id is `bar`, beside another button
- **When** the visitor clicks the marked element's button, then the other button
- **Then** the first click reaches its button and the popover stays open; the second closes it and does not reach its button.

### OVERLAY-29: A press outside an open select's list only closes it

*Precedent: Avalonia's `ComboBox` drops its list down in a light-dismissed popup that does not pass the press (`ComboBox.xaml`); the customizable select (`appearance:base-select`) lets it through as a popover does.*

- **Given** a customizable select marked `data-aioros-outside="close"` with its list open, over a button
- **When** the visitor clicks the button
- **Then** the list closes and the button receives no `click`.

## Light dismiss

### OVERLAY-30: Light-dismissed overlays are written with what a press outside them does

*Precedent: `PopupFlyoutBase` hands its `OverlayDismissEventPassThrough` to its popup (`PopupFlyoutBase.cs`), a `ContextMenu` sets it, a `ComboBox`'s and a `CalendarDatePicker`'s template popups and a `CommandBar`'s overflow popup are light dismissed without it (Fluent's `ComboBox.xaml`, `CalendarDatePicker.xaml`, `CommandBar.xaml`), and a `Popup` is light dismissed only with `IsLightDismissEnabled`.*

- **Given** a page with a button's flyout, a flyout with `OverlayDismissEventPassThrough="True"`, a drop-down button's menu flyout, a control's context menu, a control's context flyout, a popup with `IsLightDismissEnabled="True"`, one without, and a combo box
- **When** the page is rendered
- **Then** the button's flyout, the menu flyout, the context flyout, the light-dismissed popup and the combo box's `<select>` are marked `data-aioros-outside="close"`, the flyout that passes the press and the context menu `data-aioros-outside="pass"`, and the popup without light dismiss carries no mark.

### OVERLAY-31: An overlay names its pass-through element by its id

- **Given** a page with a menu bar with a menu, and a button's flyout whose `OverlayInputPassThroughElement` is a text box written before it
- **When** the page is rendered
- **Then** the bar's `<menu>` has the id `aioros-through1` and its menu is marked `data-aioros-outside="close"` and `data-aioros-through="aioros-through1"`, and the text box's input has the id `aioros-through2`, which the flyout names in `data-aioros-through`.

### OVERLAY-33: Nothing under an open light-dismissed overlay shows the pointer over it but its pass-through element

*Precedent: an open light-dismissed popup registers with the window's `LightDismissOverlayLayer` (`Popup.cs:563-576`), a transparent layer over the whole window, under the popups, whose hit test takes the pointer everywhere but over the `OverlayInputPassThroughElement` (`LightDismissOverlayLayer.cs:63-74`, `VisualLayerManager.cs:13`), so the pointer-over state leaves what is under it, the flyout's own button included, and stays on the element it passes, Fluent's menu bar (`Menu.xaml:41`), Avalonia 12.2.1. A popup that passes the press (`OverlayDismissEventPassThrough`, a context menu's, `ContextMenu.cs:314-315`) raises it again on the element under the layer (`Popup.PassThroughEvent`); the browser hands a press only to the element under the pointer, so on the web such an overlay leaves the pointer to the page, its hover with it. An open select's list keeps the pointer to itself in the browser already, as a combo box's drop-down does.*

- **Given** a page with a button whose flyout is light dismissed, a second button, a menu bar with two menus, a combo box, and a border with a context menu
- **When** the visitor opens the flyout with the pointer on its button, moves the pointer over the flyout's text and then over the second button, presses outside, and moves over the second button again; then opens the bar's first menu and moves over the bar's second menu and the second button; then opens the combo box's list and moves over its second item and the second button; then opens the context menu and moves over the second button
- **Then**
  - With the flyout open, neither button matches `:hover` and the flyout's text does
  - With the flyout closed, the second button matches `:hover` again
  - With the bar's menu open, the bar's second menu matches `:hover` and the second button does not
  - With the combo box's list open, its second item matches `:hover` and the second button does not
  - With the context menu open, the second button matches `:hover`.

## Modal

### OVERLAY-10: Marked dialogs are written closed for the browser

- **Given** a library's dialog marked `a:Web.Modal="IsOpen"` (Aioros.Cosmo's `c:Dialog`) whose `IsOpen` is bound two way to the model's `Open`, closed, its mask and surface (a title, a description, a field bound to `Name`, a `Save` button bound to a command and a `Close` button marked `a:Web.Closes`) marked `a:Web.ModalOf` it and its light dismiss, a button marked `a:Web.Opens` it, and a plain button after them
- **When** the page is planned and rendered for a closed and an open model
- **Then**
  - The plan is reusable and writes what Avalonia renders; the dialog is written once, after the page, as `<dialog id="dlg1" class="prompt" data-aioros-modal="_s0" data-aioros-dismiss data-change …>` (the name of the hidden input that carries its state, `_m0`), `open` only while the model's flag is, labelled by its title and described by its description, holding its mask, its surface with the field and buttons, and a hidden check box of the flag; the trigger is `<button type="button" commandfor="dlg1" command="show-modal">` with its hot key (`data-aioros-key`), not a field of the form (the plain button keeps `value="0|"`)
  - `Close` is `commandfor="dlg1" command="close"`; the page writes no prompt for it and no `_prompt` replay; the closed dialog is written from the overlay the library shows while Aioros sets `a:Web.Shows` on its owner, so the model's `Open` is never written while the page is written; and the same page with an unmarked dialog writes, before and after a post opens it, exactly what it wrote before (ENGINE-213, 215).

### OVERLAY-21: A marked dialog in a list item is answered by the engine

- **Given** a bound list whose item template holds OVERLAY-10's marked dialog (`IsOpen` bound to the item's `Open`) and a button marked `a:Web.Opens` it
- **When** the page is compiled with the list empty, and with two items
- **Then**
  - Both compiles return a page that is not reusable, its failure naming the dialog's type and `a:Web.Modal`, rather than a plan that writes no dialog for items it did not hold or repeats the first item's ids for every item; the plan numbers a page's marked dialogs once, so a dialog in a list item is the engine's to write.
  - The engine writes one dialog for each item, `dlg1` and `dlg2`.

### OVERLAY-11: A post from an open dialog finds its buttons

- **Given** the page of OVERLAY-10
- **When** a post carries the dialog's state open (`_m0=True`, as the browser left it) and presses `Save`
- **Then** the state is restored before the button is looked for, `Save`'s command runs and the answer writes the dialog closed (the command closed it)
- **When** the dialog was opened by a post pressing a button bound to the model's `Show` command
- **Then** that answer writes it open in the same `<dialog>`, no prompt dialog beside it, with the `_prompt` replay of the step that opened it (ENGINE-213), and the next post from inside it, carrying both, finds `Save`: each step restores the posted state before it binds, the replay then re-runs the opening step so a command waiting on the dialog resumes with its answer, and the pressed button's command decides what the answer shows; a state that does not parse is left out and a post naming a button the restored state does not show answers its 409 with the page rendered afresh (need 73's rule); and a post that carries the check box with `_chg` binds the model's flag. A dialog that shows its mask and surface in a panel of the window's overlay layer instead (its surface a content control, as Aioros.Cosmo's `c:Drawer` on a page with no overlay host), opened by such a post, is written once, open in the same `<dialog>`, with no notice copying its surface after the page (found in [#79](https://github.com/singularengine/aioros/issues/79)).

### OVERLAY-14: Only the open dialogs controls resume it without the script

- **Given** the page of OVERLAY-10 whose dialog a post opened through the model's `Show` command (OVERLAY-11: the answer writes it open with the `_prompt` replay of that step and no prompt dialog)
- **When** the answer is written
- **Then**
  - Beside its `_prompt` field it carries a hidden `_answers` field naming the tokens of the controls inside the open dialog (its fields and buttons, the dialog's own posted check box among them); and when the answer's form is posted as a browser without scripting posts it (the dialog's state, its fields, `_prompt` and `_answers`), `Save` inside the dialog runs through the replayed step, while `Plain`, a button of the page outside the dialog, runs alone, the step not replayed.
  - With the script the dialog is modal and the page behind it inert, so only the dialog's controls post.

### OVERLAY-18: A keyed dialog carries its key

- **Given** an overlay owner marked `a:Web.Modal` with no trigger whose `a:Web.ModalKey` is Ctrl+K (Aioros.Cosmo's `c:CommandDialog` without a `Trigger`), and one without a key
- **When** the page is written
- **Then** the first owner's `<dialog>` carries the key as a shortcut does (`data-aioros-key="ctrl+KeyK"` and `aria-keyshortcuts="Control+K"`) and the second carries none.

*Precedent: cmdk's dialog, which shadcn/ui's `CommandDialog` opens on a document `keydown` of ⌘K or Ctrl+K with no trigger; Avalonia's `KeyGesture`.*

## Modal script

### OVERLAY-12: Marked dialogs open and close in the browser

- **Given** a page holding a dialog marked `data-aioros-modal` and `data-change`, closed, with its state input, its check box, its trigger, its `Close` button and its mask
- **When** the trigger is clicked
- **Then** with no request but the change it posts the dialog opens as a modal (`:modal`), its state input reads `True`, its check box is checked and the focus is inside it
- **When** `Close` is clicked
- **Then**
  - It closes, the focus returns to the trigger and its state reads `False`
  - Escape and a click on the mask close it as well, and without `data-aioros-dismiss` the mask does not; the closed dialog's content is not in the accessibility tree; an answer that writes it open shows it with `showModal` (never as a non-modal dialog) and one that writes it closed closes it; and a dialog without `data-change` posts nothing when it opens or closes.

### OVERLAY-13: A dialog whose surface slides in keeps the focus on its field

- **Given** a closed marked dialog whose content's box scrolls (`overflow:auto`) and whose surface slides in from its own width (a sheet's entrance)
- **When** its trigger opens it in Chromium
- **Then** its content is enabled before the dialog opens, so the browser focuses its first field, which keeps the focus once the slide has ended; the content's box, scrollable only while the surface slides, never takes the focus and drops it to the page.

### OVERLAY-19: A keyed dialog opens and closes with its key

- **Given** a page with a closed `dialog[data-aioros-modal]` carrying `data-aioros-key="ctrl+KeyK"` and a text field
- **When** the visitor presses Ctrl+K with the focus in the text field
- **Then** the dialog opens modal with no request and its state input reads `True`
- **When** Ctrl+K (or Meta+K, which stands for Ctrl) is pressed again from its own field
- **Then** it closes with no request and the state input reads `False`; a button with the same key would still be clicked as before.

*Precedent: cmdk's toggle on ⌘K; HTML's `showModal` and `close`.*

### OVERLAY-20: A dialog the browser opened closes when its page leaves

- **Given** a marked dialog whose state the server does not know (no `data-aioros-known`, as a `c:Drawer` or `c:Sheet` opened by its `Trigger`), opened in the browser, holding a link to the same page at another address (`?f=a`) and a button that posts
- **When** the button is clicked
- **Then** the answer, at the same address, leaves the dialog open
- **When** the link is clicked
- **Then** the page for `?f=a` is shown with the dialog closed and gone at once, with no exit transition (its links have no box), as a full load of that address shows it, though the answer replaces only the page and keeps the dialog's element; a dialog the server knows keeps following the answer's markup (OVERLAY-12).
- **Given** a flagged panel's sheet (`dialog[data-aioros-sheet]`, as Aioros.Cosmo's mobile sidebar) in the page's layout, opened in the browser, holding a link to another page of the same layout (`/other`)
- **When** the link is clicked, and the answer replaces only the page, keeping the layout
- **Then** `/other` is shown with the sheet closed, as a full load of that address shows it.

*Precedent: Radix's and vaul's dialogs unmount with the route that rendered them; shadcn's sidebar closes its mobile sheet when a menu link is followed (`setOpenMobile(false)`); a full page load, which never restores a dialog's `open`.*

## Notice deck

### OVERLAY-16: A deck writes its stack

- **Given** a notification manager whose panel is a deck (`a:Web.Deck` 14, `a:Web.DeckVisible` 3, `a:Web.DeckScale` 0.05, `a:Web.DeckBehind` `behind`, anchored at the bottom) and whose card theme fades its content presenter to opacity 0 with the `behind` class and moves its root over 400 ms
- **When** a post shows four cards
- **Then** the layer is a `notice na nd` popover marked `data-aioros-deck="14 3 0.05"` and `data-aioros-anchor="bottom"`, as wide as the panel and as tall as the newest card; the cards are written oldest first, each with its height in `data-h`, the newest at `translate:0 0px`, each behind it `14 px` further up per place with its scale `0.95`, `0.9` and `0.85`, the newest's height and `data-behind`, the fourth at opacity 0, the newest on top (`z-index`), all moving over a class with the card's 400 ms transform transition on `translate`, `scale`, `opacity` and `height`; the content presenter carries a class whose rules give it opacity 1 in a card not behind and 0 in a card `data-behind`; and with `a:Web.DeckExpanded` the deck is marked `data-aioros-expanded`, its cards stand 14 px apart at their own heights at scale 1 with no `data-behind`, and it is as tall as its three newest cards and their gaps.

*Precedent: sonner 2.0.7's toaster (`--lift-amount`, `--toasts-before`, `--front-toast-height`, `data-expanded`, `visibleToasts`).*

## Swipe mark

### OVERLAY-17: Swiped elements and closing buttons are marked

- **Given** a `Border` with `a:Web.Swipe` set to `Down, Right, Sideways`, one with `Up` and `a:Web.SwipeDistance` 0.25 and `a:Web.SwipeVelocity` 0.4, one with only `Sideways`, and a button with `a:Web.Closes` outside any library dialog
- **When** the page is rendered
- **Then** the first is marked `data-aioros-swipe="down right"` and `data-aioros-swipe-by="45 0.11"` (sonner's threshold and velocity by default), the second `data-aioros-swipe="up"` and `data-aioros-swipe-by="0.25 0.4"` (vaul's), the third carries no swipe mark, and the button is a `type="button"` marked `data-aioros-closes`, which posts nothing.

### OVERLAY-23: A right click selects the list or tree item under it

*Precedent: Avalonia's `SelectingItemsControl` and `TreeView.UpdateSelectionFromContainer` select an item on a right button press (`ItemSelectionEventTriggers.ShouldTriggerSelection` accepts `RightButtonPressed`) when it is not selected already, so its context menu acts on the item under the pointer; a file manager selects the file a right click lands on. Found in the lab's Apiary, whose hive context menu opened over the previously selected hive.*

- **Given** a page in Chromium holding a selecting list whose items are labels with radios (a `ListBox` or a tree's rows, as ITEMS-02 and ITEMS-349 write them), the first checked, the second holding an element with a context menu, and a disabled third
- **When** the visitor right-clicks the second item, and then the third
- **Then** the second item's radio is checked and posted as the list's change, and its context menu opens and stays open once the page has answered that change; the third, disabled, stays unchecked.

### OVERLAY-24: A right click selects the data grid row under it

*Precedent: Avalonia's `DataGridCell.OnPointerPressed` hands a right button press to `DataGrid.UpdateStateOnMouseRightButtonDown`, which selects the row under the pointer when it is not selected already, without Shift or Ctrl, and does not scroll it (`DataGrid.cs`, Avalonia.Controls.DataGrid 12.1.2), as OVERLAY-23 does for lists and trees. Found in the lab's Spoke, whose job context menu acted on the job selected before.*

- **Given** a served page holding a `DataGrid` whose `SelectedItem` is bound and whose rows have a context flyout, no row selected
- **When** the visitor right-clicks a cell of the third row
- **Then** the selection posts and the model's selected item is the third item, and the row's context menu is open once the page has answered.

## Lab interactions, control batch 5

### OVERLAY-32: A context menu closes once its item's press is answered

*Precedent: Avalonia's menu closes when one of its items is clicked, unless the item stays open on click (`DefaultMenuInteractionHandler.Click`, Avalonia 12.2.1 `src/Avalonia.Controls/Platform/DefaultMenuInteractionHandler.cs:371-391`, closing the `MenuFlyoutPresenter`); the right click that opens a context menu over an item it selects keeps the menu open through the answer to that selection's post only (OVERLAY-23). When the selection posted nothing, the script still held the menu as chosen, and kept it open through the answer to its item's press. Found in the lab's Mend, whose repair menu stayed open after "Mark fixed", so the next click only closed it and what the visitor typed next was lost.*

- **Given** a page in Chromium holding a list of labels with radios that post nothing as they change, the first checked and the second holding an element with a context menu whose item is a submit button
- **When** the visitor right-clicks the second item and then presses the menu's item
- **Then** the menu opens and its item's press is posted, and once the page has answered the menu is closed.
