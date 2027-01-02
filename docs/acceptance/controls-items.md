# Controls: items

Selection and collections (`src/Adapters/Aioros.Avalonia/Html/Families/ItemsFamily.cs`). `ItemsControl` is covered by.

Selection works without JavaScript: a list whose selection posts is a group of visually hidden radio inputs (single selection) or checkboxes (multiple selection) inside `<label>`s that carry the item's Fluent look, and the selected look and the selected tab's panel follow `:has(>input:checked)` in CSS, as in the ARIA radio group and the CSS-only tab patterns. All of a group's inputs share the list's field name and post the item index, so the selection binds back by index. A bound `ItemsSource` becomes one repeat in the plan: the item body is learned from the first item, and the checked or selected mark is evaluated per item against the bound `SelectedIndex` or `SelectedItem`.

86 criteria. Each has an identifier and exactly one test.

## Items controls

### ITEMS-01: Combo boxes are selects

- **Given** a `ComboBox` with items (values or `ComboBoxItem`s)
- **When** it is rendered
- **Then** it is a `<select>` with one `<option>` per item, the `ComboBoxItem`'s content as the option text, and the selected item marked
- **When** a post names another option
- **Then** that item is selected; with `ItemsSource` bound to a view-model list, the plan writes the options of the list it renders.

### ITEMS-02: List boxes are radio groups

- **Given** a `ListBox` with single selection
- **When** it is rendered
- **Then** it is a `role="radiogroup"` with one `<label>` per item holding a hidden radio input named after the list whose value is the item index, `checked` on the selected item, and the style sheet gives the label the `ListBoxItem` padding and the Fluent selected background under `:has(>input:checked)`
- **When** a post names another index
- **Then** that item becomes the bound `SelectedItem`.

### ITEMS-03: Multiple selection list boxes are checkboxes

- **Given** a `ListBox` with `SelectionMode="Multiple"`
- **When** it is rendered
- **Then** each item holds a checkbox named after the list, `checked` on every selected item
- **When** a post names two indices
- **Then** both items are selected, and when a post names none, then the selection is cleared.

### ITEMS-04: Bound list boxes become a repeat with selection

- **Given** a `ListBox` bound to a list and to a `SelectedItem`
- **When** the plan is rendered with a model holding three items and the third selected
- **Then** the plan is reusable and writes three labels with each item's values and only the third `checked`.

### ITEMS-05: Tab controls are radio tabs with panels

- **Given** a `TabControl` with tab items
- **When** it is rendered
- **Then** it is a `data-aioros-tabs` box holding a `role="tablist"` of `<button type="button" role="tab">`s, each with its header and `aria-selected`, the selected one with `tabindex="0"` and a hidden input naming the selected index (its field), the others `tabindex="-1"`, followed by one `role="tabpanel"` per tab with that tab's content (every tab's content is written), all but the selected one `hidden`, so the selected panel shows without the script; the style sheet draws the Fluent selected pipe under `[aria-selected="true"]`
- **When** a post names another index
- **Then** that tab is selected.

*Precedent: the WAI-ARIA Authoring Practices' tabs pattern.*

### ITEMS-06: Tab strips are radio tabs

- **Given** a `TabStrip` with items
- **When** it is rendered
- **Then** it is a `role="radiogroup"` row of tab `<label>`s with hidden radio inputs and the Fluent tab look, the selected item `checked`
- **When** a post names another index
- **Then** that item is selected.

### ITEMS-07: Tree views are nested details

- **Given** a `TreeView` with nested items
- **When** it is rendered
- **Then** it is a `<ul>` whose items with children are `<li><details>` with the header in the `<summary>`, `open` when expanded and the children in a nested `<ul>`, leaves are rows without `<details>`, each row is indented by its level, and the selected item's row carries the selected look.

### ITEMS-08: Carousels are scroll snap slides

- **Given** a Fluent `Carousel` with three items and `SelectedIndex="1"`
- **When** it is rendered
- **Then** it is a horizontal scroll-snap container marked `data-aioros-carousel` and `data-aioros-strip`, `role="region"` and `aria-roledescription="carousel"`, with every item a full-width slide (`role="group"`, `aria-roledescription="slide"`) and the selected slide the initial scroll target; the carousel module moves it (ITEMS-106).

*Precedent: the WAI-ARIA carousel pattern; shadcn's `Carousel` (`role="region"`, `aria-roledescription="carousel"`, its items `role="group"` and `aria-roledescription="slide"`).*

### ITEMS-09: Table views are tables

- **Given** a `TableView` with columns bound to a list
- **When** the plan is rendered with a model holding three items
- **Then** it is a `<table>` with one `<th>` per visible column header and one `<tr>` per item with a `<td>` per column holding the item's value, right-aligned columns aligned right.

### ITEMS-10: Pips pagers are radio pips with steps

- **Given** a `PipsPager` with a number of pages
- **When** it is rendered
- **Then** it is a row of one hidden radio input per page with the selected page `checked`, and previous and next submit buttons, the previous one hidden on the first page
- **When** a post names a page
- **Then** it becomes the selected page, and when the next button is posted, then the page after the posted one is selected.

### ITEMS-11: Items base types go through the generic path

- **Given** the base types `SelectingItemsControl`, `HeaderedItemsControl` and `HeaderedSelectingItemsControl` with items
- **When** they are rendered
- **Then** each goes through the generic template path and is written as an empty element without its items, as Avalonia, which has no theme for them, draws nothing in their place.

### ITEMS-12: Items written in XAML are planned

- **Given** an `ItemsControl` whose items are written in XAML (no bound `ItemsSource`)
- **When** the page is compiled
- **Then** the plan is reusable and writes those items as they are, each as a list item.

### ITEMS-13: Combo boxes are as tall as in Avalonia

- **Given** a Fluent `ComboBox` and one with `MinHeight="48"`
- **When** they are rendered
- **Then** each `<select>` gets the height Avalonia lays it out at: its padding and border plus its text line (Avalonia's line spacing rounded up, TEXT-16), at least its `MinHeight` (`height:32px` and `height:48px`), since the browser's own `<select>` keeps `line-height:normal` and would be a pixel taller.

### ITEMS-14: Selected items have their pressed look

- **Given** a `ListBox` with a selected item and a `TreeView` with a selected item
- **When** they are rendered
- **Then** each item's look has a rule for selected and pressed (`:checked` or `.sel` with `:active`) carrying what Avalonia paints with `:selected`, `:pointerover` and `:pressed` set (the `ListBoxItem`'s accent fill, the `TreeViewItem`'s pressed fill), different from the selected and pointer-over rule, instead of keeping the selected hover look while pressed.

### ITEMS-15: Bound tab headers take the look of their own selection

- **Given** a `TabControl` whose `ItemsSource` and `SelectedItem` are bound, with an `ItemTemplate` for the headers
- **When** the plan is rendered with a model holding three items and the second selected
- **Then** the plan is reusable (it renders what Avalonia renders), every header is written with the same class and no color of its own, so it takes the color of its tab's look, which differs between the unselected tab (Avalonia's dimmed header) and the checked one, and only the second tab is `aria-selected="true"`, its panel the only one shown.

### ITEMS-16: Combo box options are keyed by their index

- **Given** a `ComboBox` whose `ItemsSource` is bound to objects that all have the same text and whose `SelectedItem` is bound two-way
- **When** the plan is rendered with three items and the second selected
- **Then** each `<option>` carries its index in the list as its `value` and only the second is `selected`, the selected item being matched as Avalonia matches it (the same object, or an equal one) rather than by its text
- **When** a post names an index
- **Then** the item at that index becomes the selected item, through Avalonia and through the plan alike.

### ITEMS-17: Bound tab panels take the template of their item type

- **Given** a `TabControl` whose `ItemsSource` is bound to items of different types, whose `ContentTemplate` holds a `ContentControl` showing the item and whose typed `DataTemplate`s pick each type's look, one of them a templated `UserControl` (as a conductor of screens shows each screen's view)
- **When** the plan is rendered with other items
- **Then** the plan is reusable and every tab's panel holds its own item's template, the same bytes Avalonia renders for those items, unselected tabs included; a `TabControl` bound to items without a `ContentTemplate` likewise shows each item's own text in its panel.

### ITEMS-18: Two way selections are marked to post when they change

- **Given** a `ListBox`, a `TabControl` and a `ComboBox` whose selection is bound two-way, a `TabStrip` bound one way and a `ListBox` with no bound selection
- **When** they are rendered
- **Then** the first three carry `data-change` on their group, tab list or `<select>`, which the framework's script reads to post the selection when it changes in the browser, and the other two do not, since nothing in the model follows their selection; the plan is reusable.
- **Given** a `ListBox` with multiple selection whose item containers' style binds `IsSelected` two-way to each item (the lab's Nimbus seat map), and one with multiple selection and nothing bound
- **Then** the first one's group carries `data-change`, so ticking an item posts it as the desktop's model follows each tap, and the second one's does not.

### ITEMS-28: Container themes style tabs before their templates

- **Given** a `TabControl` whose `ControlTheme` sets an `ItemContainerTheme` (as Semi's `LineTabControl` does) and whose `TabItem`s declare their content inline, one of them holding another such `TabControl` (written later, as an unselected tab's panel)
- **When** it is rendered
- **Then** each tab is styled by that container theme before its template is applied, as Avalonia styles a control before templating it in a measure pass, so the selected tab's content is shown once in the tab panel and the page renders instead of answering 500 because one control was given to two template presenters.

### ITEMS-49: Static lists of objects are combo box options

- **Given** a `ComboBox` whose `ItemsSource` is an `x:Static` list of objects (a public static array on the items' own type, as AdvancedToDoList's `ToDoItemsSortExpression.AvailableSortExpressions`) and whose `SelectedItem` is bound two-way
- **When** the page is compiled
- **Then** the plan is reusable and renders, also after the plans file, the options and the selected one as Avalonia renders them for any model
- **When** a post names an option's index
- **Then**
  - The model's property becomes the list's object at that index (the same object), through the plan as through Avalonia.
  - The plan names the list by its static member (`static:Type:Member`), found among the public static members of the items' types, and the runtime reads it through the app's generated code; a list that no such member holds keeps the field undescribed, so its posts go through the Avalonia engine.

### ITEMS-70: Bound tree views are planned to any depth

- **Given** `TreeView`s whose `ItemsSource` is bound, one with a `TreeDataTemplate` whose children are items of the same type (as Semi's demo nests `TreeViewItemVm.Items`) and one with a typed `TreeDataTemplate` per level (regions, their cities, their streets)
- **When** the page is compiled and rendered for other trees (deeper than the compiled one, with a branch left without children, a former leaf given children, empty)
- **Then** the plan is reusable and each render, also after the plans file, writes the trees as Avalonia's render does: each item a leaf row or a `<details>` branch with its children in a nested list, to any depth, each row indented by its level
- **When** a bound tree whose selected item is bound to the model
- **Then** the page keeps its plan, the selection followed (ITEMS-334).

*Precedent: Avalonia's `TreeDataTemplate`, which gives each item its children's binding, and `TreeViewItem.Level`.*


### ITEMS-159: A bound tree view that is empty as the page is compiled is planned

*Precedent: ITEMS-70's plan, learned from a stand-in item of each template's declared type as an empty list learns its template (`StandIns`); found in the lab's Board, whose card drawer's subtask tree is empty until a card opens and kept the page off the plan.*

- **Given** the tree views of ITEMS-70
- **When** the page is compiled with both trees empty and rendered for the trees of ITEMS-70
- **Then** the plan is reusable and each render, also after the plans file, writes the trees as Avalonia's render does.
### ITEMS-91: Data grids are tables

- **Given** a `DataGrid` (from `Avalonia.Controls.DataGrid`) bound to a list, with a text column, a template column whose cell template shows a member, and a hidden column
- **When** the plan is rendered with a model holding three items
- **Then** it is a `<table>` with a `<colgroup>` of the visible columns' widths (pixels as pixels, stars as their share of what pixels leave), a `<thead>` with one `<th>` per visible column header and a `<tbody>` with one `<tr>` per item holding a `<td>` per visible column (a text column's value as text, a template column's cell as its template writes it), byte for byte as Avalonia's render of lists the compiled page never held; a grid bound to a list that is empty at compile fails the plan, since no row can be learned from it.

### ITEMS-92: Template data grids repeat their controls list

- **Given** a `DataGrid` in a control template whose `ItemsSource` shows its templated control's list (`ItemsSource="{TemplateBinding Rows}"`, as Semi's palette lists its functional colors and shadows), the control's list bound to the model
- **When** the page is planned
- **Then** the plan is reusable and writes one row per item of the model's list, byte for byte as Avalonia's render of lists the compiled page never held.

### ITEMS-149: Data grid cells keep their style, height, padding and alignment

*Precedent: Avalonia's Fluent `DataGridCell` theme gives each cell a least height of 32 and the row its grid line under it, a text column's `TextBlock` takes a margin of 12 on each side and the cell's font (a `DataGridCell` style's `FontSize`), and a template column's cell presents its content stretched in the cell, so the content's own alignment places it (Mission Control's level chip, `HorizontalAlignment="Left"`).*

- **Given** a `DataGrid` with horizontal grid lines bound to three products, styled with a `DataGridCell` font size of 13, with a 120 px text column and a template column whose cell is a `Border` of the `chip` class, aligned left and centered by its style, holding the stock
- **When** the plan is rendered and laid out in Chromium
- **Then** the plan is reusable, each row's cells are 33 px high (the cell's 32 and its line), the text column's cells have a padding of 12 px on each side and a font size of 13 px, the template cell holds its content in a flex column (`<td><div class="c">`) so the chip is as wide as its text and at the cell's left, and the web's pixels are the desktop render's: at most 3% of the sampled pixels differ.

### ITEMS-151: Data grid headers sort their rows in the browser

*Precedent: Avalonia's `DataGridColumnHeader.ProcessSort`, read with ilspycmd: a click clears the view's sort descriptions unless Shift is held, Ctrl (Cmd) leaves them cleared, a column already sorted switches its direction and any other is added ascending; the column sorts by `SortMemberPath` or its binding's path when the grid's `CanUserSortColumns` and the column's `CanUserSort` allow it (a comparable member), strings by the culture's comparer and other values by their own, a null first; each header whose column's path is sorted shows `:sortascending` or `:sortdescending` and its template's `SortIcon` (12 px high, centered in a column of `DataGridSortIconMinWidth`, 32). The rows the server wrote are the model's, so the sort is the visitor's, as the view's is on the desktop, like a sortable table's (`aria-sort`, the WAI-ARIA sortable table pattern).*

- **Given** a `DataGrid` bound to four products (`Pens` 12, `Ink` 3, `Paper` 500, `Clips` 12) with a text column `Name`, a template column `Stock` with `SortMemberPath="Stock"` and a text column `Fixed` bound to `Name` with `CanUserSort="False"`, planned, and the same grid with `CanUserSortColumns="False"`
- **When** the rows are written and laid out in Chromium with the framework's sort module, and the visitor clicks `Name`, `Name` again, `Stock`, `Name` with Shift, `Fixed`, then an answer writes the rows again in the model's order, then `Name` with Ctrl
- **Then**
  - The plan is reusable; `Name`'s header is `<th data-aioros-sort="t">`, `Stock`'s `<th data-aioros-sort="n">` (its values are numbers) and `Fixed`'s plain, the two headers sorting by `Name` sharing `data-aioros-sort-as="0"`; each cell of a sorted column carries its row's value as `data-aioros-sort-key` (`Clips`, `12`); the grid that does not let the user sort carries no sort mark.
  - The rows are `Clips, Ink, Paper, Pens` with `aria-sort="ascending"` on both headers of `Name`, then `Pens, Paper, Ink, Clips` descending, then `Ink, Pens, Clips, Paper` by stock as numbers (equal stocks in the model's order), then `Ink, Clips, Pens, Paper` by stock then name; the `Fixed` header does nothing; the answer's rows are sorted again the same way; and Ctrl clears the sort, back to the model's order with no `aria-sort`.
  - The web's pixels after the first and the second click are the desktop render's of the grid whose view is sorted by `Name` ascending and descending, glyphs included: at most 3% of the sampled pixels differ.

### ITEMS-152: Data grid headers draw their separators

*Precedent: Avalonia's Fluent `DataGridColumnHeader` template, read with ilspycmd: a `VerticalSeparator` 1 px wide in the header's last, automatic column, filled with its `SeparatorBrush` (`DataGridGridLinesBrush`) and shown by `AreSeparatorsVisible`, which `UpdateSeparatorVisibility` turns off for the last visible column when no filler column follows; and the grid's `PART_ColumnHeadersAndRowsSeparator`, 1 px high at the bottom of the header row, in `DataGridGridLinesBrush`.*

- **Given** a `DataGrid` with three columns (120 px, 100 px and a star) whose header style sets `SeparatorBrush` to red
- **When** it is written and laid out in Chromium
- **Then** the first two headers draw a 1 px red line at their right edge and the last none (`box-shadow:inset -1px 0 0`, which takes no room), every header the grid's 1 px line at its bottom; the web's pixels on each header's right edge and along the header row's last line are the desktop render's, and at most 3% of all the sampled pixels differ.

### ITEMS-98: Bound selected items are planned

- **Given** a multiple-selection `ListBox` whose `ItemsSource` and `SelectedItems` are bound (a model's list of styles and its collection of chosen ones, as Aioros.Cosmo's multiple toggle group binds them)
- **When** the page is planned and rendered for two models
- **Then** the plan is reusable and checks the items the model's collection holds, as Avalonia's selection model shows them, for every model and after the plans file; the list's field is not described, so its posts go through the engine, which writes the selection into the bound collection as Avalonia does.

### ITEMS-99: List items take their themes box and name

- **Given** a multiple-selection `ListBox` whose item container theme gives its items a 1 px border (`#e5e5e5`, `#171717` when selected), a 6 px radius, a 36 px height, a medium weight and centered content (Aioros.Cosmo's outline toggle group), one item an icon named `Bold` through `AutomationProperties.Name`
- **When** the page is rendered
- **Then** each item's `<label>` has that height, weight, border and radius with its content centered both ways, the selected look's border color under `:has(>input:checked)`, and the named item holds its name as visually hidden text, which names its checkbox for assistive technologies.

### ITEMS-100: List items take the look of their position

- **Given** `ListBox`es whose styles round their first item's left corners (`ListBoxItem:nth-child(1)`, 8 px), their last item's right corners (`:nth-last-child(1)`) and an only item's four (both), as Aioros.Cosmo's toggle group, one with items written in the XAML and one bound to the model's list
- **When** the page is compiled from a list of three items and rendered for lists of one, two, three and five
- **Then**
  - The plan is reusable and writes Avalonia's render for each, and each item's `<label>` has the corners Avalonia gives the item at its position: `8px 0px 0px 8px` first, none in the middle, `0px 8px 8px 0px` last, `8px` alone; the plan learns the label's look first, middle, last and only from stand-in lists of the traced item (ENGINE-217), and a list whose items look alike keeps one label for every item.
  - A bound list whose `SelectedItem` is bound two way (Aioros.Cosmo's toggle group of alignments) keeps the model's selection while the plan learns its positions from stand-in lists, so its plan writes the selected item `checked` as Avalonia does.

### ITEMS-101: Tabs sit in their themes strip

- **Given** a `TabControl` whose control theme wraps its items presenter in a `PART_TabsList` border (`#f5f5f5`, 10 px corners, 3 px padding, 36 px high), as Aioros.Cosmo's tabs, and whose `TabItem` theme gives its `PART_LayoutRoot` a 1 px transparent border, a white background, a `#e5e5e5` border and a shadow when selected and an opacity of 0.5 when disabled, with three tabs written in the XAML, the third disabled
- **When** the page is rendered
- **Then** the `role="tablist"` (ITEMS-05) has the strip's box (background, radius, padding, height) and the panels follow it in order; each tab has the root's 1 px solid border and, selected (`[aria-selected="true"]`), its background, border color and shadow; the disabled tab has its opacity and is a `disabled` button; a tab control whose items presenter is not inside such a border (Fluent's) has a tab list without a box.

### ITEMS-102: Bound tabs sit in their themes strip

- **Given** a `TabControl` of the theme of ITEMS-101 whose `ItemsSource` and `SelectedIndex` are bound to the model, with an `ItemTemplate` for the headers and a `ContentTemplate`
- **When** the page is compiled and rendered for lists of one, two and four items with another index selected
- **Then** the plan is reusable and writes Avalonia's render for each, the tabs inside the strip's box, the selected tab and its panel the only ones selected and shown, and the tab list carries `data-change`, so the script posts a selection made in the browser.


### ITEMS-158: A tab's content fills the tab control

*Precedent: Avalonia's Fluent `TabControl` template is a dock panel whose content presenter fills what the strip leaves, so a stretched `TextBox` in a tab's content is as tall as the tab control; found in the lab's StudioShell, whose editor was one line high under its tabs.*

- **Given** a 400 px high `TabControl` with two tabs, the first holding a multi-line `TextBox`
- **When** it is laid out by Avalonia and in Chromium
- **Then** the text box's bottom edge is the tab control's, within a pixel, in both.
### ITEMS-105: A tables theme gives its header and rows their look

- **Given** a `TableView` whose control themes are not Fluent's, as Aioros.Cosmo's table: a `TableViewColumnHeader` 40 px high whose content presenter has no background, a scroll viewer theme whose `PART_Header` border draws a 1 px `#e5e5e5` line under the headers, and a `TableViewRow` whose template border has a 1 px `#e5e5e5` bottom border but on the last row (`:nth-last-child(1)`), bound to the model, and a Fluent `TableView`
- **When** the page is rendered for three rows and planned from one row (the stand-ins giving the positions)
- **Then** the themed table's headers are 40 px high with a transparent background over a `1px solid #e5e5e5` line, each row but the last has a `1px solid #e5e5e5` bottom border and the last none, as Avalonia draws them; the Fluent table keeps its chrome header background and no row borders.

### ITEMS-121: An empty panel whose host hides is out of the layout

- **Given** a `TabControl` whose template stacks its strip and its content host with an 8 px spacing and hides the host while the selected content is null (`IsVisible="{TemplateBinding SelectedContent, Converter={x:Static ObjectConverters.IsNotNull}}"`), its tabs without content (Aioros.Cosmo's `tabs-list`, shadcn/ui's `TabsList` alone), and one whose host stays visible
- **When** the pages are rendered
- **Then** the first's panels that hold nothing are out of the layout (`:empty{display:none}` on its panels' class), so its box is the strip's 36 px as Avalonia lays it out and no gap follows the strip, while a panel with content is shown as before; the second keeps its empty panel in the layout and the gap before it (44 px), as Avalonia's stack panel spaces a visible empty presenter.

### ITEMS-147: Combo boxes with a bound index are answered from the plan

- **Given** a `ComboBox` of three `ComboBoxItem`s whose `SelectedIndex` is bound two way to the model's number
- **When** the page is compiled for the web
- **Then** the plan is reusable and describes the field (a page with it is still answered from its plan), it writes the option at the model's index selected (the third for a model at `2`) as Avalonia does, also when read back from the plans file, and a post of `1` through the plan sets the model's number to `1`

*Precedent: ITEMS' `ListBox` with a bound `SelectedIndex` (`choice-index`); the HTML `<select>` posting its option's value.*

### ITEMS-148: A disabled list box writes its options disabled

- **Given** a `ListBox` of three items inside a disabled panel
- **When** the page is rendered
- **Then** each of its options is written `disabled`, so the browser takes no choice and posts none, as the desktop list takes no input (ENGINE-518).

## Hierarchy plan

### ITEMS-80: Menus of menus are learned per level and look

- **Given** a templated list whose item containers are lists of their own (as Ursa's `NavMenu` and `NavMenuItem`: each container binds its header and its children through bindings the menu holds, takes its `Level` from its place and its template from the item, a separator template set by a style binding `IsSeparator`, a chevron hidden by `:empty`, a style binding of `IsVisible`, a padding from a `MultiBinding` of `Level`, and a header that reads the container's own state no binding sets, as Ursa's icons read `NavMenuItem.IsHighlighted`)
- **When** the page is planned with a model of separators, leaves and a branch
- **Then** the plan is reusable, learns one body per level and per look (each style-bound `bool` true or false, with children or without, each set above its binding when the model has no such item; the container's state that no binding sets, such as its level, is part of the look), and writes, byte for byte as Avalonia's render, models whose items have other names, another arrangement of looks (a hidden item, a separator inside a branch), or no items; a style binding that writes to its source leaves the compiled model as it was.

## Plan reach

### ITEMS-81: Null lists learn from their declared items

- **Given** an `ItemsControl` whose `ItemsSource` is bound to a member that is null when the page is compiled, declared as a list of a type (`string[]? Tags`, as Ursa's page metadata lists its tags), or held by a data context bound to a member that is null (`DataContext="{Binding Inner}"`, as Ursa's layout places the page metadata of pages that have none), and whose item template names no data type
- **When** the page is planned
- **Then** the plan is reusable, learns the item template from a stand-in of the declared element type, and writes nothing for a null list and each item for a filled one, byte for byte as Avalonia's render.

## Select theme

### ITEMS-93: Selects are drawn as their theme

- **Given** a `ComboBox` whose control theme draws its `Background` border (transparent, `#e5e5e5`, radius 6, a `BoxShadow`), a 16 px stroked `DropDownGlyph` path 12 px from the right edge, a `:pointerover` fill `#f5f5f5` and a `:focus-visible` border and ring (Aioros.Cosmo's)
- **When** the page is rendered
- **Then** its `<select>` is drawn with `appearance:none`: the border, radius, transparent fill and shadow at rest, the glyph as an SVG background from the template's own path at `right 12px center`, a right padding that keeps the text out of the glyph's column as Avalonia's grid does (35 px inside the 1 px border), and `:hover` (`background-color`, so the glyph stays) and `:focus-visible` rules with the theme's looks, instead of the browser's own field and arrow.

### ITEMS-94: Selects write their placeholder and disabled state

- **Given** a `ComboBox` with a `PlaceholderText` whose `SelectedItem` is bound, and a disabled `ComboBox`
- **When** the page is planned and rendered for a model with no selection and one with a selection
- **Then** the plan is reusable and writes what Avalonia renders for both: a first option with an empty value, `disabled` and `hidden`, holding the placeholder and `selected` while nothing is (so a post never picks the first item), colored as the theme's `PlaceholderForeground` while chosen; and the disabled combo's `<select>` is `disabled`.

### ITEMS-95: Options show what their templates write

- **Given** a `ComboBox` whose items are bound model objects shown by an `ItemTemplate` whose one text binds `Name`, and one with `DisplayMemberBinding="{Binding Name}"`
- **When** the page is planned and rendered for two models
- **Then** the plan is reusable and each option holds the item's name, as Avalonia shows it, for every model, instead of the object's type name.

### ITEMS-96: Disabled items and separators are written as such

- **Given** a `ComboBox` whose items are `ComboBoxItem`s, one disabled with a text (a header), one disabled with no content (a separator) and one holding a `TextBlock`
- **When** the page is rendered
- **Then** the disabled one with a text is a `disabled` option (Avalonia selects no disabled item; it keeps its index as value), the empty one is an `<hr>`, and the `TextBlock`'s item shows its text.

### ITEMS-97: Customizable select lists take the themes popup

- **Given** the `ComboBox` of ITEMS-93 whose popup's `PopupBorder` is white with a border, radius, shadow and 4 px around its items, and whose `ComboBoxItem` theme gives padding `8,6,32,6`, radius 4, a 20 px line and a `:pointerover` fill
- **When** the page is rendered
- **Then** under `@supports (appearance:base-select)` the select and its `::picker(select)` take `appearance:base-select`, the browser's `::picker-icon` is hidden (the theme's glyph is drawn), the picker carries the popup border's fill, border, radius, padding and shadow, and its options the item's padding, radius, line height and their `:hover` look, so Chromium draws the theme's list while Firefox keeps its own.

### ITEMS-134: Scroll buttons stand at the lists edges while it can scroll

- **Given** a `ComboBox` whose popup template holds, around its list's scroll viewer, controls marked `a:Web.ScrollButton` `Up` and `Down` (Aioros.Cosmo's `c:SelectScrollUpButton` and `c:SelectScrollDownButton`)
- **When** it is rendered
- **Then** where the browser has the customizable select its `<select>` holds before its options and after them an `aria-hidden` element drawn as each control (its padding and its drawing, also when the control starts hidden, as Aioros.Cosmo's scroll-up button does at the list's start), sticky at the top and the bottom of the picker and as wide as it inside its border (over its padding, as the controls stand outside the list's margin), shown only while the picker can scroll that way (scroll-state container queries on `::picker(select)`), with the picker's scroll padding the buttons' height and its height at most the popup's `MaxHeight`; without the hint nothing is written, and where the browser has no customizable select the elements show nothing.

*Precedent: Radix Select's `SelectScrollUpButton` and `SelectScrollDownButton`, CSS Conditional Rules 5's `scroll-state` queries, HTML's customizable select content model.*

### ITEMS-135: Scroll buttons scroll the list while pointed at

- **Given** that `ComboBox` in Chromium with the framework's script, its picker open at its start
- **When** the pointer rests on the scroll-down element
- **Then** every 50 ms the picker scrolls by the selected option's height (the first enabled option's when none is selected, the selected one being the hidden placeholder of a `ComboBox` with `PlaceholderText` and no selection), the scroll-up element shows once the picker has left its start, and the scrolling stops when the pointer leaves the element or the picker reaches its end; the scroll-up element scrolls back the same way, as Radix Select's scroll buttons do.

### ITEMS-136: The customizable select outweighs the fields own class

- **Given** the `ComboBox` of ITEMS-97 in Chromium, whose own class draws its closed field with `appearance:none`
- **When** the browser computes it and opens its picker
- **Then** the select computes `appearance:base-select` (the customizable select's rule outweighs the field's own class, whatever their order in the style sheet) and its open picker shows the popup border's fill, so the theme's list is what the visitor sees; before, the field's class came later and won, and the browser's own list showed.

### ITEMS-137: The picker stands where the popup is placed

- **Given** a `ComboBox` whose popup is placed `Bottom` with a vertical offset of 4 around a popup border with an 8 px margin, the popup's child (Aioros.Cosmo's select)
- **When** its customizable select's picker opens in Chromium
- **Then**
  - The picker stands as Avalonia's popup positioner places that border: centered under the field (`position-area:bottom`), 4 px below it, flipped above it when it would leave the view, through the placement every anchored popover takes (`Placements`); the child's margin moves nothing, as Avalonia 12's positioner places the popup's size deflated by its child's margin (room for its shadow), so an offset of -4 makes the border overlap the field by 4 px on both targets, while the margin of a border nested inside the popup's child still moves it.
  - Restated on 2026-10-22: the margin used to be added to the offset, 8 px off the desktop.

*Precedent: Avalonia 12.1.3's `PopupPositionerExtensions.Update` and `ManagedPopupPositioner.Update` (`Size.Deflate(Deflate)`, the child's margin from `OverlayPopupHost` and `PopupRoot`, read with ilspycmd).*

### ITEMS-138: Disabled options take the disabled items look

- **Given** a `ComboBox` holding disabled items drawn with a look of their own (Aioros.Cosmo's `label` class: 12 px on a 16 px line, its muted foreground, opacity 1, padding 8,6)
- **When** its customizable select's picker opens in Chromium
- **Then** its disabled options take that look instead of the enabled items' and the browser's disabled color: their font size, line height, padding, color and opacity are the disabled item's as its theme draws it; a list without disabled items writes no such rule.

### ITEMS-139: The check mark is the themes selected part

- **Given** a `ComboBoxItem` theme whose template shows a part only while the item is selected (Aioros.Cosmo's 16 px check at 7 px from the right, over the item's 32 px right padding)
- **When** the customizable select's picker opens in Chromium
- **Then** the selected option's `::checkmark` is that part drawn as an SVG at its size where the template places it (also when the popup was laid out before the item was selected, as its scroll buttons are), over the option's padding (so the list is as wide as its widest item, as on the desktop), and an item theme with no such part (Fluent's) shows no check mark of the browser's own.

### ITEMS-140: A native list keeps the browsers select

- **Given** a `ComboBox` drawn by a theme with a popup, marked `a:Web.NativeList` (Aioros.Cosmo's `native` class, shadcn/ui's `NativeSelect`, a native `<select>` with the browser's own list), and the same `ComboBox` unmarked
- **When** they are rendered and Chromium computes them
- **Then** the marked select writes no customizable select rule, computes `appearance:none` and is as wide as its widest option, as a native select is, while the unmarked one keeps the customizable select (ITEMS-136).

### ITEMS-141: An opening list scrolls its selected option the nearest way

- **Given** that `ComboBox` (ITEMS-134) with its ninth of twelve options selected, below the picker's first screen, in Chromium with the framework's script
- **When** its picker opens
- **Then** the selected option is scrolled into view the nearest way from the picker's start, as Radix Select focuses its selected item (`scrollIntoView({ block: 'nearest' })`): the option's bottom meets the scroll-down element's top and the scroll-up element shows, instead of the browser centering the focused option; without scroll buttons the browser's own scrolling is kept.

### ITEMS-142: The picker keeps its collision padding from the viewports edges

- **Given** a `ComboBox` placed `Bottom` whose popup carries `a:Web.CollisionPadding="10"` (Aioros.Cosmo's select: Radix Select keeps its list 10 px from the viewport's edges, its `collisionPadding`; Avalonia's positioner has no such distance, Aioros.Cosmo keeps it on the desktop), its list wider than the field
- **When** its customizable select's picker opens in Chromium with the field 2 px from the viewport's left edge, and again 2 px from its right edge
- **Then** the picker's border stands 10 px from that edge instead of touching it, shifted along the field as little as that takes (Radix Popper's `shift` with `padding`), written as the insets of the edges its `position-area` shares with the viewport across its side; without the hint the picker still reaches the edge.

*Precedent: Radix Popper's `shift({ padding: collisionPadding })`; CSS Anchor Positioning's inset-modified containing block for `position-area`.*

### ITEMS-143: A disabled select takes its parts disabled colors

- **Given** a `ComboBox` theme whose `:disabled` style colors its template's `ContentPresenter` and `PlaceholderTextBlock` parts (Semi.Avalonia's `ComboBox`: its disabled text in `SemiColorDisabledText`)
- **When** a disabled `ComboBox` with a selected item, and one showing its placeholder, are written
- **Then** in Chromium the select's text and its placeholder compute those colors, read from the parts in the control's state as Avalonia draws them, and an enabled one keeps its own.

## Carousel

### ITEMS-103: Carousels are written through their template

- **Given** a `Carousel` whose control theme lays a `PART_ScrollViewer` beside `PART_Previous` and `PART_Next` buttons and a `PART_Indicators` panel of one button per slide (as Aioros.Cosmo's theme), with `WrapSelection="True"`
- **When** it is rendered
- **Then** it is written through its template: the scroll-snap strip (`data-aioros-strip`) where the template's scroll viewer is, the previous and next buttons as `<button type="button" data-aioros-slide="-1">` and `data-aioros-slide="1"` with their look and content, the indicators as one `<button type="button" data-aioros-slide-to>` per slide, the selected one with its own look and `aria-current="true"`, and the carousel marked `data-aioros-wrap`; a carousel whose `PageTransition` is a vertical `PageSlide` is `data-aioros-carousel="v"` with a vertical strip; a `ViewportFraction` of 0.5 makes each slide half the strip, snapped at its center; a Fluent carousel writes no buttons.

*Precedent: Avalonia's `Carousel` (`WrapSelection`, `ViewportFraction`, `PageSlide.Orientation`); shadcn's `CarouselPrevious`, `CarouselNext` and Embla's `loop`, `axis` and `align`.*

### ITEMS-104: Bound carousels post their selected slide

- **Given** a `Carousel` whose `ItemsSource` and `SelectedIndex` are bound two way, in the theme of ITEMS-103
- **When** it is rendered for models of two and three items
- **Then** the plan writes what Avalonia renders: one slide and one indicator per item, the selected slide holding the hidden field that names its index and the carousel marked `data-change`
- **When** a post names index 2
- **Then** the model's index is 2, through the plan and through the engine.

*Precedent: Phoenix LiveView's `phx-change`; the tabs of ITEMS-102.*

### ITEMS-107: Aspect ratios keep their slides height

- **Given** a control with `a:Web.AspectRatio="2"` (a library panel that keeps a ratio in its own layout, as Aioros.Cosmo's `c:AspectRatio`) inside a carousel's slide
- **When** it is rendered
- **Then** its element carries `aspect-ratio:2`, so the slide takes its height from its width rather than collapsing to its content.

*Precedent: CSS `aspect-ratio`, as shadcn's `AspectRatio` (Radix) and its carousel's `aspect-square` cards.*

### ITEMS-118: Vertical strips take their laid out height

- **Given** a vertical `Carousel` 196 px high whose template lays its `PART_ScrollViewer` between its 24 px previous and next buttons (as Aioros.Cosmo's `carousel-orientation`), with `ViewportFraction="0.7449"` and slides 400 px high, and a horizontal one
- **When** they are rendered
- **Then** the vertical strip and every part between it and the carousel fill the carousel's height (class `csf`: `min-height:0`, a flexible basis in a column), as Avalonia hands a template's parts the carousel's bounded height, so each slide is 74.49% of the strip rather than the strip growing with its slides; the horizontal carousel's parts are not marked.

### ITEMS-145: A swipeable carousel is dragged by the mouse

- **Given** a `Carousel` with `IsSwipeEnabled` and one without it
- **When** the page is rendered
- **Then** the first carousel is marked `data-aioros-drag` and the second is not.

## Carousel script

### ITEMS-106: Carousels move with their buttons indicators keys and scroll

- **Given** carousels marked as ITEMS-103 writes them, one without wrapping and with a bound selection (`data-change`) and one wrapping
- **When** the next button is clicked
- **Then**
  - The strip scrolls to the next slide, which becomes the selected one (`sel`), the hidden field moves into it with its index and the change is posted; at the last slide the next button is disabled and at the first the previous one, unless the carousel wraps, where next on the last selects the first; an indicator selects its slide and takes the selected look and `aria-current` from the one that had them
  - ArrowRight and ArrowLeft with the focus inside the carousel move as the buttons do; scrolling the strip to a slide by hand selects it once the scroll ends.

*Precedent: shadcn's `Carousel` (Embla's `scrollPrev`, `scrollNext`, `canScrollPrev` and `canScrollNext`, ArrowLeft and ArrowRight in `onKeyDownCapture`); the WAI-ARIA carousel pattern.*

### ITEMS-146: The mouse drags a swipeable carousel as embla does

- **Given** a carousel marked `data-aioros-drag` of four 200 px slides in Chromium on a controlled clock
- **When** the mouse drags its strip 80 px left, holds it 200 ms (so the drag is no flick) and lets go
- **Then** the strip followed the pointer and settles on the slide nearest where it stands (the first); dragged 95 px and still moving, but slower than 0.1 px/ms over its last 170 ms, it settles on the first too; dragged 60 px left and let go at once (a flick), it goes to the next slide, though the first is nearer; dragged right from the second slide in a flick, it goes back to the first; a drag past 10 px does not click the slide's button, a press without a drag does; and a carousel without the mark is not dragged by the mouse.

*Precedent: Embla Carousel 8.5.2's `DragHandler` (`dragThreshold` 10, `goToNextThreshold` a fifth of the view between 50 and 225 px, the mouse's force boost 300) and `DragTracker` (a flick over 0.1 px/ms in its last 170 ms).*

## Filtered list

### ITEMS-110: Filtered lists are comboboxes over a listbox

- **Given** a library list whose control template marks its text box `a:Web.Filter="Input"` and its empty part `a:Web.Filter="Empty"` (`Finder`, shaped as Aioros.Cosmo's `c:Command` with its items panel, groups with headers, a separator, a disabled item, an item with a shortcut and an item whose `TextSearch.Text` is set, its first item `:selected` by the library's code as the page is written)
- **When** the page is compiled
- **Then** the plan is reusable and the input carries `data-aioros-filter`, `role="combobox"`, `aria-autocomplete="list"` and `aria-expanded="true"`; the items panel is the `listbox`, each group a `group`, each item an `option` (`data-value` from `TextSearch.Text` when set), the separator an `<hr>` without a role; the empty part is written `data-aioros-empty hidden` with its text; every enabled option has the same class, the rest look with its text color and no selected background, its theme's `:selected` look being a rule under `[aria-selected=true]` whose color its texts inherit (WAI-ARIA's combobox with a listbox popup; cmdk's `aria-selected` and `data-selected`).

### ITEMS-112: Comboboxes list their items and post the choice

- **Given** a combobox (`Picker`, shaped as Aioros.Cosmo's `c:Combobox`: a trigger opening a popover that holds a `Finder` built in code over the combobox's items, its `SelectedItem` bound two way to a model's string among its bound strings)
- **When** the page is compiled
- **Then** the plan is reusable, the popover holds the filtered list's input and one option per string, the chosen one alone `aria-checked="true"` (ITEMS-122), and a post of the option's button with a typed search (`f0`) sets the model's selection to that string, as Avalonia's click on it does.

### ITEMS-122: Choosing lists are written for the browser

- **Given** a combobox (`Picker`, shaped as Aioros.Cosmo's `c:Combobox`) whose code names its `SelectedIndex` with `a:Web.Choice` and marks each option with `a:Web.Chooses` its index, whose template marks the trigger's text part `a:Web.ShowsChoice`, unbound with its second item chosen
- **When** the page is compiled
- **Then** the plan is reusable; the picker's element carries `data-aioros-choice` and `data-aioros-toggle` (its `SelectionMode` has `Toggle`) and holds a hidden field `f{n}` of value `1`, posted with every post, and one `<template data-aioros-value>` for each of `-1`, `0`, `1` and `2`, each holding the text part as written for that index (`data-aioros-shows`, the placeholder for `-1`, the item's text otherwise); each option carries `data-aioros-chooses` its index and `aria-checked`, `true` only for the chosen one, every option has the same classes, and its check's look under `:checked` is a rule under `[aria-checked=true]`; when its `SelectedItem` is bound two way, the field is written `disabled` with `data-change`, so it is posted only once the visitor chooses.

### ITEMS-123: Choosing lists bind the index a post carries

- **Given** the combobox of ITEMS-122
- **When** a post carries its field `2`
- **Then**
  - Its third item is chosen (and its bound model's string with it)
  - `-1` chooses none
  - `7` or `x` leave the choice as it was.

### ITEMS-126: Options are not tab stops

- **Given** the filtered list of ITEMS-110 followed by a button
- **When** the page is compiled
- **Then** every option is written `tabindex="-1"`; and when, in Chromium, the visitor focuses its input and presses Tab, then the focus goes to the button after the list, never to an option. cmdk's items are not tab stops: the input keeps the focus, `aria-activedescendant` names the selected option, which shows its theme's selected look (ITEMS-110), and the keys of ITEMS-111 move it.

## Filter script

### ITEMS-111: Typing filters ranks and selects as cmdk does

- **Given** the markup of ITEMS-110 in Chromium
- **When** the page loads
- **Then** the filter module (`/_aioros/filter/{hash}.js`, loaded only by pages holding `data-aioros-filter`) selects the first enabled option and names it in the input's `aria-activedescendant`, the listbox in `aria-controls`
- **When** the visitor types
- **Then**
  - Each option is scored by cmdk 1.1.1's `command-score` of its `data-value` or text (its `kbd` shortcuts read after its text, as cmdk reads shadcn's `CommandShortcut`) and hidden at 0, the options and the groups are ordered by their best score, the groups left empty and the separators are hidden, the empty part shows when nothing matches, and the first enabled option is selected; clearing the search gives the items back in their order
  - Down and Up (Ctrl+N or Ctrl+J, Ctrl+P or Ctrl+K) move the selection over the enabled options without wrapping, Alt with them to the next or previous group, Meta with them to the ends, Home and End to the ends; the pointer selects the option it moves over; and Enter clicks the selected option, which posts its button without submitting the form otherwise.

### ITEMS-125: Selecting an option scrolls only its list

- **Given** the markup of ITEMS-110 between two blocks 1200 px high, its listbox 72 px high and scrolling, in Chromium 600 px high (Aioros.Cosmo's command page, whose palette sits below the fold)
- **When** the page loads
- **Then** the filter module selects the first option without scrolling the page (`scrollY` 0)
- **When** the visitor focuses the input and moves the selection with Down past the listbox's bottom
- **Then** the listbox scrolls to keep the selected option inside it and the page does not move. cmdk's `scrollSelectedIntoView` keeps the item in view on a keyboard move only, never on the first render.

## Data table

### ITEMS-113: Headers are written as cells are

- **Given** a `TableView` shaped as Aioros.Cosmo's data table (its control themes), whose column headers are a `CheckBox` bound to the model's `AllPageRowsSelected`, a text, a `Button` with a command and a parameter around a `TextBlock`, a `TextBlock` aligned right in a column whose content stretches, and a header shown through the column's `HeaderTemplate`
- **When** the page is rendered
- **Then**
  - Each `<th>` holds its header as Avalonia renders it, written as a cell's content is: the check box a field, checked when the model's value is true; the button a submit button naming its command and parameter; the template's content; the text as text; no header reads a type's name (`Avalonia.Controls.CheckBox`).
  - A column whose content stretches takes its alignment from the content of its header and of its cells, so the right-aligned header and the right-aligned amounts are `class="r"`.
  - When the page is compiled with no row selected and rendered with every row selected, the plan is reusable and writes Avalonia's render.

### ITEMS-114: Bound column visibility is followed

- **Given** a `TableView` whose columns' `IsVisible` are bound to the model (`StatusColumn.IsVisible`, a column of Aioros.Cosmo's `DataTableSource`), with pixel widths and a star column
- **When** the page is compiled with every column shown and rendered for models hiding one column and two, and compiled with a column hidden and rendered with it shown
- **Then**
  - Each plan is reusable and writes Avalonia's render for each model: a hidden column has no `<col>`, `<th>` or `<td>`, and the star column's width is what the shown pixel columns leave.
  - A visibility bound through an index of the model's columns is ENGINE-244's.

### ITEMS-115: A row takes the look of its items flag

- **Given** Aioros.Cosmo's data table, whose rows take the `selected` class while their item's `IsSelected` is true (`DataTable.SelectsRows`, the library's code following the item), each row holding a check box bound two way to `IsSelected`
- **When** the page is compiled with no row selected and rendered for models with the second and fourth rows selected and with every row selected
- **Then**
  - The plan is reusable and writes Avalonia's render for each: a selected row's `<tr>` has the look Avalonia gives it (`#f5f5f5`) and the others the plain look, each with its hover look.
  - The plan learns both looks from the first row, its check box checked and then given back during the trace, so the model keeps its value.

*Precedent: TanStack Table's row, whose `data-state="selected"` and check box read the same row selection.*

### ITEMS-116: A tables two way fields and a delayed text post on change

- **Given** Aioros.Cosmo's data table and its filter, a `TextBox` bound two way to `Source.FilterText` with `a:Web.Delay="300"` (so the desktop filters on every keystroke, as shadcn/ui's does, and the web after a pause)
- **When** the page is rendered
- **Then** the table's box carries `data-change`, since check boxes of its header and rows are bound two way, and the filter's `<input>` carries `data-change data-delay="300"` (TEXT-41); a text box bound one way, and a table whose cells bind nothing two way, carry neither.

*Precedent: LiveView's `phx-debounce`; htmx's `hx-trigger="input changed delay:300ms"`; TanStack Table, whose filter input and row check boxes set the table's state as they change.*

### ITEMS-117: A tables changed field is bound after the others

- **Given** Aioros.Cosmo's data table with its second row selected (so the header's two-state check box shows the mixed state, `null`)
- **When** a post names the fourth row's check box in `_chg`, checked
- **Then** the second and fourth rows are selected and no other, no row but the fourth changed on the way, the header's check box is still mixed, and the answer writes both rows selected and `2 of 5 row(s) selected.`
- **When** a post names the header's check box in `_chg`, checked
- **Then** every row is selected
- **When** a post names the filter in `_chg` with `abe`
- **Then**
  - The answer shows Abe45's row alone, still selected, and the other rows keep their selection.
  - The field a post names in `_chg` is bound after the others, as the visitor changed it after them, and a two-state check box showing the mixed state that a post leaves unchecked keeps its value, as the visitor did not change it.

### ITEMS-119: Star columns share their room as percentages

- **Given** a `TableView` with a 100 px column and star columns of `128*`, `202*` and `162*` (Aioros.Cosmo's `table-demo`), a `TableView` whose star column's visibility is bound, and a `DataGrid` with a star column and an 80 px one
- **When** the pages are rendered
- **Then** each star column's `<col>` is its share of the stars as a percentage (`26.016%`, `41.057%`, `32.927%`; `100%` alone), and with a bound visibility its share of the shown stars (`calc(100% * 128 / var(--ts))`), never a `calc` that mixes a percentage and pixels, which Chromium's fixed table layout treats as `auto` and shares equally (164 px each); the fixed layout gives the pixel columns their width and scales the percentages into the rest, so a 592 px table has columns of 100, 128, 202 and 162 px, as Avalonia lays them out and shadcn/ui's reference shows (checked in Chromium).

*Precedent: CSS 2.1's fixed table layout and Chromium's TablesNG, which scale percentage columns down to the width the fixed columns leave.*

### ITEMS-120: Headers take their own padding

- **Given** Aioros.Cosmo's data table, whose `TableViewColumnHeader` theme is 40 px high with a padding of 8 px left and right and none above and below, its Email header a 36 px ghost button, and a Fluent `TableView`
- **When** the page is rendered
- **Then** the themed table's `<th>`s take the header's own padding (`padding:0px 8px 0px 8px`, the first and the last header's sides included) instead of the cells' 8 px all round, so the header row holding the button stays 40 px high as Avalonia lays it out (it was 52 px, the fixture 12 px taller); the Fluent table's headers keep the cells' padding.

## Bound carousel script

### ITEMS-124: A bound carousel posts each move once

- **Given** a carousel of four slides whose selection is bound (its hidden field in the selected slide, the carousel marked `data-change`), scrolling smoothly, and a server whose answer selects the posted slide
- **When** its next button is clicked once
- **Then** exactly one post names slide 1 and, once the strip has settled, slide 1 is selected
- **When** it is clicked twice quickly and the answer to the first of those posts is held until the strip has scrolled past slide 2
- **Then** the last post names slide 3, the model and the strip end on slide 3, and no move is posted twice: an answer that arrives while the strip is still scrolling selects the slide the scroll is going to, not the one it is passing.

### ITEMS-409: A scrollend before the strip reaches its slide keeps the slide it is going to

- **Given** the carousel of ITEMS-124
- **When** its next button is clicked twice quickly and, while the strip is still scrolling past slide 2 toward slide 3 and the answer to the first post is held, the strip gets a `scrollend` (as an engine fires one for a smooth scroll another one superseded, Firefox's bug 1932985)
- **Then** the posts name slide 2 and then slide 3, once each, and the model and the strip end on slide 3: a `scrollend` selects the slide the strip rests at only once the strip has reached the slide it was sent to, where it selected slide 2 as the strip passed it and posted it again after the held answer
- **Given** the same carousel with its four slides half the strip wide, so the strip cannot bring its last slide to its start
- **When** its next button is clicked once, then twice quickly
- **Then** the posts name slides 1, 2 and 3, once each, and slide 3 stays selected where the strip rests, at its end, rather than slide 2, whose start is there
- **When** the visitor then turns the mouse wheel over the strip toward its first slide
- **Then** the visitor's scroll wins: once the strip rests at its start, slide 0 is selected and posted and the model ends on it, since a wheel, a touch or a press on the strip drops the slide a button sent it to.

*Precedent: CSSOM View leaves open when a superseded smooth scroll ends (csswg-drafts #8396), and Firefox fired `scrollend` for one (bug 1932985); Swiper and Embla select the slide a move goes to when it starts, not the slides its scroll passes; found in CI, where ITEMS-124 once saw a third post after the held answer.*

### ITEMS-160: A carousel follows the slide a command selects

- **Given** a bound carousel at its first slide and a submit button whose command moves the model's index to the next slide (Haven's photo arrows, `PhotoIndex = (PhotoIndex + 1) % 3`)
- **When** the button is pressed twice
- **Then** the carousel scrolls to the slide each answer selects, its field holding that index, and posts nothing of its own, instead of marking the slide it still showed and posting it back, which reset the index on every press; a slide the visitor scrolls to is still the one marked and posted.

## Tab template

### ITEMS-127: The panel takes its hosts margin

- **Given** a `TabControl` whose theme lays its strip and its content host in a `Grid`, the host spaced from the strip by its own margin (8 px above it, or 8 px to its left with `TabStripPlacement="Left"`, as Aioros.Cosmo's tabs)
- **When** Chromium lays the page out
- **Then** the selected panel's text stands where Avalonia places it on the desktop, the panel taking the host's margin; and a strip and host in a `StackPanel` keep its spacing (ITEMS-101).

*Precedent: Avalonia lays the host out with its margin in whatever panel the template uses; CSS margins on a flex item.*

### ITEMS-128: The tab list takes its panels spacing

- **Given** a `TabControl` whose items panel is a `StackPanel` with a `Spacing` of 4 (Aioros.Cosmo's line tabs), horizontal and vertical
- **When** Chromium lays the page out
- **Then** every tab's header stands where Avalonia places it on the desktop, the tab list taking the panel's spacing as its gap.

### ITEMS-129: A tab writes its presenters line height

- **Given** a `TabItem` with no height of its own whose template's content presenter sets `TextBlock.LineHeight` to 20 (Aioros.Cosmo's vertical tabs), and tab items with a `Width` of 90
- **When** Chromium lays the page out
- **Then** each tab is as tall as on the desktop (its padding, border and a 20 px line) and as wide as its width, and every header stands where Avalonia places it, the tab writing the presenter's line height and its own size.

### ITEMS-130: The selected pipe follows its part

- **Given** a `TabItem` theme whose template holds a `PART_SelectedPipe` border shown only while the tab is selected (opacity 0, 1 when selected), stretched along the tab's bottom 5 px below it (a 2 px line with a bottom margin of -5), and one stretched along its right side 4 px out (a 2 px line, right-aligned, right margin -4) with `TabStripPlacement="Left"`
- **When** Chromium lays the page out
- **Then**
  - The selected tab's line covers the same pixels as Avalonia's, placed from the part's alignment and margins, and no line is written for a tab control whose pipe stays hidden when selected (Aioros.Cosmo's default tabs)
  - Fluent's pipe keeps its place inside the tab's padding.

*Precedent: Fluent's `PART_SelectedPipe`; shadcn/ui's line tabs (`after:absolute after:bottom-[-5px]`, `after:-right-1`).*

### ITEMS-131: A tab takes its themes focus look

- **Given** a `TabItem` theme whose `:focus-visible` style gives its `PART_LayoutRoot` a `#a1a1a1` border and a `0 0 0 1 #a1a1a1, 0 0 0 3 #80a1a1a1` shadow, and a `:selected:focus-visible` style a transparent border (Aioros.Cosmo's tabs, the line tabs in the dark theme)
- **When** the page is rendered and Chromium gives the selected tab a visible keyboard focus
- **Then** the tab computes that border and those shadows, the selected one its own border, read from the theme as the tab's hover, pressed and selected looks are (ITEMS-101), and no tab shows them without the focus.

*Precedent: shadcn/ui's tab trigger (`focus-visible:border-ring focus-visible:ring-[3px] focus-visible:outline-1`); the buttons' focus looks Aioros reads from their themes.*

### ITEMS-132: A fluent panel takes its padding once

- **Given** a Fluent `TabControl` (its own theme, whose `PART_SelectedContentHost` takes the control's `Padding` as its margin through a template binding) with two tabs whose selected panel holds a text
- **When** the page is rendered
- **Then** in Chromium the tab headers and the panel's text stand where Avalonia places them (the panel's offset is the host's margin once, never the control's padding added to the margin that already carries it), while a template whose host has a margin of its own and no template binding (ITEMS-127 to ITEMS-131, Aioros.Cosmo's tabs) keeps that margin.

*Precedent: Fluent 12.1.3's `TabControl` template (`PART_SelectedContentHost` and the transition's `PART_SelectedContentHost2`, both `Margin="{TemplateBinding Padding}"`, read with ilspycmd), Avalonia applying a control's padding only where its template reads it, Avalonia's layout, which applies a template part's margin once.*

### ITEMS-133: A padding around the strip and the panel is written around both

- **Given** a `TabControl` theme whose root border reads the control's `Padding` (`Padding="{TemplateBinding Padding}"`) around a dock panel holding both the items presenter and the content host (as Avalonia's Simple theme draws it), with `Padding` 20,10 and two tabs whose selected panel holds a text
- **When** the page is rendered
- **Then**
  - In Chromium the tab headers and the panel's text stand where Avalonia places them: the padding is written once, around the strip and the panel together, not on the panel alone; a theme whose part reading the padding wraps only the content host gives it to the panel, and the hosts that take it as their margin (Fluent, Semi.Avalonia: ITEMS-132) keep it once.
  - Checked on 2026-10-21: no theme in use has this shape (Fluent's and Semi.Avalonia's hosts read it, Ursa defines no tab control, Aioros.Cosmo's template does not read it).

*Precedent: Avalonia applying a control's padding only where its template reads it; Avalonia's Simple theme `TabControl`.*

## Date picker theme

### ITEMS-144: A template bound selection posts as it changes

- **Given** a themed date picker whose template's popup holds a `ComboBox` whose `SelectedIndex` is a two-way `TemplateBinding` of the picker's property (as Aioros.Cosmo's presets bind `c:DatePresets.Index`)
- **When** it is rendered
- **Then** its `<select>` carries `data-change`, as a selection bound two way to the model does (ITEMS-18), so the framework's script posts it as it changes.

## Containers the model layers

### ITEMS-150: Container styles that layer items follow the model

- **Given** an items control whose panel is a `Canvas` and whose `ContentPresenter` style binds `Canvas.Left`, `ZIndex`, `Opacity` and `IsHitTestVisible` to the item (Aurora's cover flow)
- **When** the page is compiled for one model and rendered for another with more items in another order, also from the plans file
- **Then** the plan is reusable, each container writes its item's `z-index` and opacity in its inline style (no class holds a `z-index`), and the second model's page matches its desktop render within 3% of its pixels.

*Precedent: ENGINE-552, a style setter bound to the data context read as a local binding; CSS `z-index` orders positioned boxes and flex items as Avalonia's `ZIndex` orders siblings.*

## Lists the lab apps laid out

### ITEMS-153: A list box's items panel lays its items out as Avalonia's does

*Precedent: found in Atelier, whose 6-column swatch grid, 2-column parts list and 3-column finish picker were written as single columns; Avalonia's `UniformGrid` gives every cell the same width (the list's width over its columns) and the same height (its tallest item's), and a `WrapPanel` spaces its items by `ItemSpacing` and its lines by `LineSpacing`.*

- **Given** a `ListBox` whose `ItemsPanel` is a `UniformGrid` of two columns, and one whose `ItemsPanel` is a `WrapPanel` with `ItemSpacing` and `LineSpacing`, each of the model's items a colored box
- **When** the page is compiled for one model and rendered for another, also from the plans file
- **Then** the plan is reusable and the first list is a grid of two equal columns and rows as tall as its tallest item (`grid-template-columns:repeat(2,minmax(0,1fr))`), the second a wrapping row with the panel's gaps, the same HTML as a page compiled with that model, and the second model's page matches its desktop render within 3% of its pixels.

### ITEMS-154: Looks an item's state gives its content are rules of that state

*Precedent: found in Atelier, whose selected swatch's ring (`ListBoxItem:selected Ellipse.ring` setting `Stroke`) failed the plan's self-check, the selected item's ring written with its border and the plan's without; Avalonia restyles the item's content when its `:selected` or `:pointerover` state changes, as CSS restyles under `:has(>input:checked)` and `:hover`.*

- **Given** a `ListBox` of the model's items, the second selected, whose item template holds a ring `Ellipse` with a transparent stroke, a style `ListBoxItem:selected Ellipse.ring` setting its `Stroke`, and a style `ListBoxItem:pointerover Ellipse.ring` setting another
- **When** the page is compiled for one model and rendered for another, also from the plans file
- **Then** the plan is reusable and every item's ring is written as it is in neither state, the selected look a rule under the checked item's label (`label:has(>input:checked) .d…{border:2px solid #ff6a3d!important}`) and the pointed look one under `label:hover`, the same HTML as a page compiled with that model, and the second model's page, with its selected ring drawn, matches its desktop render within 3% of its pixels.

## Long lists

*Precedent: Avalonia's `VirtualizingStackPanel`, the default panel of a `ListBox`, which realizes only the items its viewport shows and more as it scrolls; Phoenix LiveView's streams with `phx-viewport-bottom`, which add the next page of items as the visitor nears the end of the list, and TanStack Virtual's overscan; found in the lab's Catalog, whose list of 10,000 rows was a 9.2 MB page that took 19 s to answer.*

### ITEMS-155: A long list box is written in a window

- **Given** a `ListBox` bound to 250 rows, each a button showing its name and bound to a command with the row as its parameter, and a `ListBox` bound to 40 rows
- **When** the page is compiled and written, and then posted with no button asking for a window of 200 (`_more`), then for 500000
- **Then**
  - The long list writes its first 100 rows, then `<input type="hidden" name="_win" value="100">` and `<div data-aioros-more="200" aria-hidden="true">`; the short list writes its 40 rows with neither, and the plan writes what the engine writes.
  - The post asking for 200 is bound in the window the page was written in and answered with 200 rows, `_win` at 200 and a mark asking for 300; the one asking for 500000 is taken as 100,000 and answered with all 250 rows and no mark.
  - Pressing row 150 in the answer of the 200-row window runs the command for row 150.

### ITEMS-156: The browser asks for more of a long list as the visitor scrolls

- **Given** the page of ITEMS-155 in Chromium, the long list 600 px tall
- **When** the visitor scrolls the long list to its end, then again, then presses row 230
- **Then** the page posts its form with no button asking for 200 rows, then for 300 (`_more`), each answer adding the next rows below the ones already shown, which stay the same elements, the mark gone once all 250 rows are shown; the press runs the command for row 230, and the page's GET was written with 100 rows.

### ITEMS-164: A list box a command fills is written in a window

*Found in the lab's Catalog: once its results were carried empty across posts, "Clear all filters" filled the list with 10,000 rows on the engine and took 25 s to answer, as the list had been realized empty, in a panel that stacks every item.*

- **Given** a `ListBox` bound to a list that starts empty, whose item containers' style binds their `Tag` to the row's `Name`, a text box, a command that empties the list and one that fills it with 5,000 rows after a yield
- **When** the page is written by the engine, posted with the empty command, then with the fill command twice
- **Then** the page and the first answer write no rows; each fill's answer writes the first 100 rows and the mark asking for 200 (ITEMS-155), and the last fill reads between 100 and 400 names, so only the window is realized.

### ITEMS-157: An ItemsRepeater is written as its layout lays it out

*Precedent: Avalonia's `ItemsRepeater` (the `Avalonia.Controls.ItemsRepeater` package, WinUI's repeater), the usual answer for a virtualized grid, whose `UniformGridLayout` fits as many columns of at least `MinItemWidth` as the width holds and stretches them to fill it; CSS Grid's `repeat(auto-fill, minmax(…, 1fr))`; found in the lab's Catalog, whose grid of 10,000 cards was an empty area on the web, the build silent.*

- **Given** an `ItemsRepeater` bound to 250 rows with a `UniformGridLayout` (`MinItemWidth="100"`, `MinItemHeight="50"`, spacings of 8, items stretched), each a 50 px tall border showing its name, in a 430 px wide page, and one bound to 40 rows with a `StackLayout` whose spacing is 4
- **When** the page is compiled and written, and laid out in Chromium
- **Then** the plan is reusable and writes what the engine writes; the grid writes its first 100 rows and the long list's window mark (ITEMS-155), the stack its 40; in the browser the grid has four columns of 101.5 px, the sixth item at (109.5, 58), and the stack's items are 4 px apart.

## Item content bound to its selection

### ITEMS-163: An item's content bound to its item's selection follows the selection in the browser

- **Given** a `ListBox` bound to two planets with its `SelectedIndex` bound two way, whose item template's subtitle has its `Opacity` bound to `$parent[ListBoxItem].IsSelected` through a converter giving 1 when selected and 0.6 otherwise (Arcade Hub's tile subtitles), compiled with the first planet selected
- **When** the plan writes the page with the second one selected
- **Then** the page keeps its plan and writes what the engine writes: every subtitle at the unselected opacity (0.6) and one class whose rule under `label:has(>input:checked)` gives it opacity 1, so the subtitle of whichever item the visitor checks shows at full opacity, as Avalonia re-evaluates the binding as the selection changes.

*Precedent: Avalonia's `$parent[ListBoxItem].IsSelected` follows the item container's `IsSelected`; Aioros writes the looks a `ListBoxItem:selected` style gives the content the same way (ItemStates), under the item's checked radio.*

## Item container themes

### ITEMS-161: A list's item container theme frames its items

- **Given** a `ListBox` whose `ItemContainerTheme` is a `ControlTheme` for `ListBoxItem` that draws a named root border (`PART_Frame`, radius 16, a 2 px transparent border, 3 px padding) around its content presenter, bordered `#44FFFFFF` under `^:pointerover /template/ Border#PART_Frame` and `#FF3D8B` under `^:selected /template/ Border#PART_Frame` (Arcade Hub's game tiles), its second item selected
- **When** the page is rendered
- **Then** every item's `<label>` has one class that takes the frame's look: a 16 px radius, 3 px padding, a 2 px solid transparent border at rest, `#ff3d8b` while its radio is checked and `rgba(255,255,255,0.267)` under `:hover`, instead of Fluent's item look.

### ITEMS-162: A selected style on an item's presenter border is written for the selected item only

- **Given** a `ListBox` whose style gives `ListBoxItem:selected /template/ ContentPresenter` a `BorderThickness` of `3,0,0,0` and an amber `BorderBrush` (Ticker's watchlist), its first item selected
- **When** the page is rendered
- **Then** the items' class writes no border at rest and the 3 px left border in amber only while an item's radio is checked, so the unselected rows carry no left border and the selected one shows the amber bar, as Avalonia draws them.


## Data grid rows, selection and editing

Avalonia's `DataGrid` realizes only the rows its viewport shows, selects a row and makes a cell current on a click, moves the current cell with the arrows, Home, End, Page Up, Page Down and Enter, edits the current cell on F2 or on a click on it and commits on Enter (moving down) or Tab (moving sideways), cancels on Escape (its `DataGrid.cs` `ProcessDownKeyInternal`, `ProcessTabKey`, `OnCellPointerPressed`); the WAI-ARIA grid pattern moves focus the same way with a roving `tabindex`. Each row carries its item's place as a hidden radio in a hidden first cell, the grid's field, and the grid module adds the current column and an edit's text to it (`row,column,key,text`), so the server binds the post as the desktop grid takes the same input and its events run.

### ITEMS-194: A long data grid is written in a window

- **Given** a `DataGrid` bound to 250 products with a bound `SelectedIndex`, and one bound to 40
- **When** the page is compiled and written with nothing selected, then written with row 150 selected, then posted asking for a window of 200 (`_more`)
- **Then**
  - The long grid writes its first 100 rows, then `</tbody></table>`, `<input type="hidden" name="_win" value="100">` and `<div data-aioros-more="200" aria-hidden="true">`, inside its scroll box; the short grid writes its 40 rows with neither; the plan writes what the engine writes.
  - With row 150 selected the window grows to 200 rows, holding the selected row checked, `_win` at 200 and a mark asking for 300, as Avalonia scrolls its current row into view.
  - The post asking for 200 is answered with 200 rows.

### ITEMS-195: A data grid posts the row the visitor selects

- **Given** a `DataGrid` whose `SelectedItem` is bound two way, in Chromium
- **When** the visitor clicks the third row's second cell
- **Then** the grid carries `data-change`, the row's radio is checked with the value `2,1`, the post sets the model's selection to the third product, and the answer writes that row `aria-selected="true"` with its radio checked; a read-only grid whose selection is not bound writes no `data-change` and selects the row in the browser only.

### ITEMS-196: A selected and a hovered data grid row look as Avalonia draws them

- **Given** a `DataGrid` of three rows in the Fluent theme, the second selected
- **When** the page is shown in Chromium beside the desktop render
- **Then** the selected row is painted with the row template's `BackgroundRectangle` fill at its opacity (Fluent's accent at 0.6) from the rule on the row whose radio is checked, the pointer over a row paints its hover fill, and the web matches the desktop render within 3% of its pixels.

### ITEMS-197: A click makes a data grid cell current and runs CurrentCellChanged

- **Given** a page whose code-behind handles a `DataGrid`'s `CurrentCellChanged` by writing the current column's header into a text block, the cell style `DataGridCell:current` setting a 2 px green border
- **When** the visitor clicks the second row's third cell in Chromium
- **Then** that cell carries `data-current` and `tabindex="0"` and has focus, its rule draws the 2 px green border as an inset ring, the post makes the second row selected and the third column current, and the answer writes the header's name into the text block; the build reports no AIOROS066 for `CurrentCellChanged`.

### ITEMS-198: The keyboard moves a data grid's current cell

- **Given** a data grid of five rows and three columns, its first cell current and focused, in Chromium
- **When** the visitor presses ArrowRight, ArrowDown twice, End, Ctrl+End, Home, Ctrl+Home, Enter, then ArrowLeft at the first column
- **Then** the current cell is, in turn, (0,1), (1,1), (2,1), (2,2), (4,2), (4,0), (0,0), (1,0) and stays (1,0), each move checking its row's radio, keeping the cell in view and focused, as Avalonia's grid moves its current cell.

### ITEMS-199: A data grid cell is edited in place

- **Given** a `DataGrid` with an editable text column and a template column whose `CellEditingTemplate` is a `TextBox` bound to `Raw`, its cell showing a formatted value, a code-behind handler for `CellEditEnded` counting the commits, in Chromium
- **When** the visitor presses F2 on the text cell, types and presses Enter; clicks the current template cell, types and presses Tab; then starts an edit and presses Escape
- **Then**
  - F2 shows an editor holding the cell's text with the caret at its end; a click on the current template cell shows its editing template (ITEMS-306) holding `Raw` (`data-aioros-edit`), all of it selected.
  - Enter posts `row,column,d,text`; the model takes the text, the answer shows it, and the current cell is the one below; Tab posts `row,column,r,text` and the current cell is the next editable one; `CellEditEnded` ran twice.
  - Escape removes the editor, keeps the cell's text and posts nothing.
  - A read-only grid's cells show no editor.

### ITEMS-200: A data grid's posted edit is committed as the desktop commits it

- **Given** a `DataGrid` bound to products with an editable `Name` text column, and handlers for `BeginningEdit`, `PreparingCellForEdit` and `CellEditEnded`
- **When** its field is posted `1,0,d,Brushes`, then `3,0,r,Glue` with four products, then `9,0,d,x`
- **Then** the second product's name is `Brushes`, the third row is selected with the first column current, the three handlers ran in that order; the fourth product's name is `Glue` and the selection stays on it; the out-of-range row changes nothing.

### ITEMS-338: A cell's editor stays open when a post's answer arrives

*Precedent: Avalonia's `DataGrid` keeps a cell in edit mode until the edit is committed or cancelled (`DataGrid.cs` `EndCellEdit`), whatever the view model does meanwhile; a double-click makes the cell current and then edits it. Found in the lab's Gridlock, where a double-click on a cell opened the editor before the first click's post answered, and the answer's morph removed the editor, whose blur handler removed it as well, so the page script threw "NotFoundError: Failed to execute 'remove' on 'Element'" and the edit was lost.*

- **Given** the grid of ITEMS-199 in Chromium, with the first post's answer held
- **When** the visitor clicks a template cell, clicks it again, which opens its editor while that post is held, the answer is then written, and the visitor types and presses Enter
- **Then** the editor is still in the cell after the answer, holding the cell's text and focused, the page throws no script error, and Enter posts `row,column,d,text` so the model's `Raw` is the typed text.

### ITEMS-306: A template column's cell is edited through its editing template

*Precedent: Avalonia's `DataGridTemplateColumn` swaps an edited cell's content for its `CellEditingTemplate` (`GenerateEditingElement`), so the editor is the template's text box with its theme and styles; the WAI-ARIA grid pattern edits a cell with a widget inside it. Found in the lab's Gridlock, whose cells were edited in a plain input, without the template text box's monospace font, padding and border, as parity.md then said.*

- **Given** the grid of ITEMS-199, whose template column's `CellEditingTemplate` is a `TextBox` with the class `edit` bound to `Raw`, a style giving `TextBox.edit` a 12.5 px font and a `7,3` padding, in Chromium
- **When** the page is written
- **Then** the grid holds, after its table, one `<template data-aioros-editor="1">` for that column, the text box written as Avalonia's theme and styles draw it, reading no item; a grid whose editing template binds a row's cell by index (`Cells[0].Raw`, as the lab's Gridlock) and reads its grid (`$parent[DataGrid].Name`) keeps its plan, the template written by it as the same constant skeleton
- **When** the visitor clicks the current template cell, types `2500` and presses Enter
- **Then** the cell shows a copy of that template filling it (`aioros-edited`), its text box holding `Raw` all selected, with the 12.5 px font and the `3px 7px` padding, and neither a `name` nor a `data-change` of its own; the post carries only the grid's field `0,1,d,2500`, and the model's `Raw` is `2500`.

### ITEMS-201: A grouped data grid writes its groups' headers, which fold their rows

- **Given** a `DataGrid` over a `DataGridCollectionView` grouped by a property, two groups of two and one items, in Chromium
- **When** the page is written, and the visitor clicks the first group's chevron
- **Then** each group starts a `<tbody>` with a header row spanning the columns showing its key (and its property name and count of items when the header shows them) as Avalonia's `DataGridRowGroupHeader` shows them, the header matches the desktop render within 3% of its pixels; the click hides the group's rows and turns the chevron, a second click shows them; the page keeps its plan (ITEMS-333).

### ITEMS-202: A data grid writes its rows' details

- **Given** a `DataGrid` with a `RowDetailsTemplate`, once with `RowDetailsVisibilityMode="VisibleWhenSelected"` and the second row selected, once `Visible`, in Chromium
- **When** the page is shown, and the visitor selects the first row
- **Then** each row is followed by a details row spanning the columns holding its details (`data-aioros-detail`); with `VisibleWhenSelected` only the selected row's details show, the first row's after the click; with `Visible` every row's show; sorting keeps each row's details under it.

### ITEMS-203: A data grid's frozen columns stay at the left as it scrolls sideways

- **Given** a `DataGrid` 300 px wide with `FrozenColumnCount="1"` and four 150 px columns, in Chromium
- **When** the grid is scrolled 200 px to the right and 200 px down
- **Then** the first column's cells and header keep their place at the left over an opaque background, the headers keep their place at the top, and the other columns scroll under them.

### ITEMS-204: A data grid's row height, vertical lines and header alignment are written

- **Given** a `DataGrid` with `RowHeight="28"`, `GridLinesVisibility="All"` with its line brushes set, and a style setting its column headers' `HorizontalContentAlignment` to `Center`
- **When** the page is shown in Chromium beside the desktop render
- **Then** each row is 29 px tall with its line, each cell but the filler Avalonia adds after the columns draws its vertical line at its right edge, each header's text is centered, and the web matches the desktop render within 3% of its pixels.

### ITEMS-205: A data grid's template cell fills the row's height and holds its hidden parts' place

- **Given** a template column whose cell is a `Border` stretched to the cell with a background, and one whose `StackPanel` starts with a `Path` hidden on some rows (`IsVisible` bound), in Chromium
- **When** the page is shown beside the desktop render
- **Then** the border fills the cell's height, the hidden path takes no room so the text beside it starts at the cell's edge as on the desktop, and the web matches the desktop render within 3% of its pixels.

### ITEMS-206: A context menu a data grid row's style gives it opens on the row

- **Given** a style `DataGridRow` setting a `ContextFlyout` `MenuFlyout` whose item is bound to a command of the window's model with the row's item as its parameter, in Chromium
- **When** the visitor opens the context menu on the second row's first cell and clicks the item
- **Then** each row's cells carry `data-aioros-context` naming the row's popover, written in its last cell, the popover opens at the pointer, and the post runs the command with the second product.

### ITEMS-207: A data grid follows the row its code scrolls into view and the cell its code makes current

- **Given** a page whose code-behind, on a button's `Tapped`, sets a 60-row `DataGrid`'s `SelectedIndex` to 45, its `CurrentColumn` to the second column and calls `ScrollIntoView` on the row, in Chromium
- **When** the visitor taps the button
- **Then** the answer writes the 45th row selected with its second cell `data-current`, the grid writes the row its scroll shows at its top as `data-aioros-top`, and the browser scrolls the grid so that row shows and the current cell is in view.

## Tree view posts

Avalonia's `TreeViewItem` toggles `IsExpanded` from its chevron and selects on a press on its header, and a view model that loads children as an item expands (a lazy tree, Avalonia's TreeView sample) fills them on the server, where the post's binding sets the item's state.

### ITEMS-208: A tree view item whose IsExpanded is bound two way posts its toggle, and the children the model loads arrive

*Found in the lab's Kinship, whose `TreeViewItem` style binds `IsExpanded` two way and whose node replaces its placeholder child with the children a server function returns: the web showed "Loading…" forever.*

- **Given** a `TreeView` bound to one root with a placeholder child, a `TreeViewItem` style binding `IsExpanded` two way to the node, which replaces the placeholder with its children as it expands, in Chromium
- **When** the visitor opens the root, then opens its first child
- **Then** each branch's `<details>` carries `data-change` and a hidden check box after its summary; each toggle posts it, and the answer shows the root's children (Thomas, Clara) with no placeholder, then Thomas's child (Maya), the root still open; the compiled plan reports that the toggles go to the engine.

### ITEMS-209: A tree view posts the item the visitor selects

*Found in the lab's Kinship, whose `TreeView SelectedItem` is bound two way: a click on a person left the chart on the first one.*

- **Given** the tree of ITEMS-208 with `SelectedItem` bound two way and a text showing the selected node's name, in Chromium
- **When** the visitor opens the root and clicks "Clara"
- **Then** the tree carries `data-change`, each item's header is inside a label holding the tree's radio for it, the post selects Clara in the model, and the answer shows "picked Clara" with Clara's radio checked.

### ITEMS-347: A tree's posted selection replaces the one its model holds

*Found in the lab's Rota, whose model selects its first chore as it is built: a click on another chore left the detail, "Mark done" and "Pass it on" on the first one. Avalonia's tree adds an item whose own `IsSelected` turns on to the items selected already and keeps its `SelectedItem`; a press selects the pressed item alone.*

- **Given** a `TreeView` over rooms and their chores (one `TreeDataTemplate` per node type in `TreeView.DataTemplates`, every item expanded by a style), its `SelectedItem` bound two way to a member of their abstract base type, which the model sets to the first chore
- **When** a post names the second chore's radio as the field that changed
- **Then** the model's selection is the second chore and the post renders; a model that selects nothing gets the same chore.

## List box scrolling

### ITEMS-210: A list box in the remaining height of a dock panel scrolls its items

*Found in the lab's Helix, whose features `ListBox` fills the rest of a card's `DockPanel` under a header: the desktop's template scrolls it in its `ScrollViewer`, and the web wrote no scroll container, so all ten items showed and the last ran into the card's padding. Avalonia's `ListBox` template holds its items presenter in a `ScrollViewer` whatever gives it its height.*

- **Given** a window-high `Grid` with an `Auto` row and a `*` row holding a `DockPanel` whose top is a header and whose rest is a `ListBox` of 40 items, and a `ListBox` of 40 items in a `StackPanel`, with `ScrollViewer.VerticalScrollBarVisibility="Disabled"` on a third
- **When** the page is shown in Chromium at 800 × 600
- **Then** the first list is a scroll container (`overflow-y:auto`) as tall as the rest of the dock panel, its items taller than it, and the page no taller than the window; the list in the stack panel grows with its items; the third list does not scroll and cuts its items at its bottom (`overflow-y:clip`), as its scroll content presenter clips them on the desktop.
### ITEMS-320: A list that scrolls in the room it is given keeps its rows at their height

*Precedent: Avalonia's `VirtualizingStackPanel` measures each item with unbounded height along its orientation, so a list scrolls its rows and never shrinks them; the web's flex items shrink by default (`flex-shrink:1`), and a row with `overflow:hidden` shrinks to nothing, so a kept stack keeps them (`ks`, as a stack panel's children). Found in the lab's Catalog, whose 10,000 products (a windowed list, realized in the framework's `WindowedPanel`) filled the dock panel's rest as 12 px stripes once ITEMS-210 made the list scroll.*

- **Given** a 300 × 200 `DockPanel` with a header on top and a `ListBox` of 40 items in its rest, each a bordered grid of two texts
- **When** the page is compiled for 30 items, rendered for 40, also from the plans file, and laid out in Chromium
- **Then** the list is a kept stack (`c ks`), its rows are as tall as the desktop's, and the page matches its desktop render within 3% of its pixels.

## Item looks the app's styles give

### ITEMS-301: A part that two of its item's states restyle carries the rules of both

*Precedent: Avalonia applies `ListBoxItem:pointerover Border.card` and `ListBoxItem:selected Border.card` to the same card as the item's state changes; CSS gives the element a class per state's rule. Found in the lab's Forge, whose selected field card never took its molten border.*

- **Given** a `ListBox` of two strings whose item template is a border with the class `card` holding a text, a style `ListBoxItem:pointerover Border.card` setting `BorderBrush` `#CCCCCC`, and `ListBoxItem:selected Border.card` setting `BorderBrush` `#FF6600` and `Background` `#FFFBF8`, the second selected
- **When** the page is rendered
- **Then** each card's element carries both rules' classes, one under `label:hover` holding `border-color:#cccccc` and one under `label:has(>input:checked)` holding `background:#fffbf8` and `border-color:#ff6600`.

### ITEMS-302: An item's padding a state sets is written for that state only

*Precedent: Avalonia gives `ListBoxItem:selected` a `Padding` only while the item is selected, easing it with the item's `ThicknessTransition`; CSS sets the padding under the checked input's state. Found in the lab's Hearth, whose every room took the selected room's indent on the web.*

- **Given** a `ListBox` with the class `rooms` of two strings, a style `ListBox.rooms ListBoxItem` setting `Padding` `12` with a `ThicknessTransition` on `Padding`, and `ListBox.rooms ListBoxItem:selected` setting `Padding` `20,12,12,12`, the second selected
- **When** the page is rendered
- **Then** both items' labels have the same classes, their box class holding `padding:12px 12px 12px 12px`, and their look's rule under `:has(>input:checked)` holding `padding:12px 12px 12px 20px`.

### ITEMS-303: A templated control in an item takes its item's state on its template's parts

*Precedent: Avalonia applies `ListBoxItem:selected v|SeatTile` to the control, whose template binds its border and its text to the properties the style sets; CSS restyles the parts that show those properties. Found in the lab's Nimbus, whose ticked seats never filled teal.*

- **Given** a `ListBox` of two strings whose item template is a templated control of the app's (`m:Seat`), its template a border named `Back` taking `{TemplateBinding Background}` and `{TemplateBinding BorderBrush}` around a text, a style `m|Seat` setting `Background` `#EAF1F4` with a `BrushTransition`, and `ListBoxItem:selected m|Seat` setting `Background` `#0E7C86`, `BorderBrush` `#0A5D64` and `Foreground` `White`
- **When** the page is rendered
- **Then** the rules under `label:has(>input:checked)` give the `Back` border's element `background:#0e7c86` and `border-color:#0a5d64`, and its text's element `color:#ffffff`.

### ITEMS-304: An item a style disables is written disabled

*Precedent: Avalonia's `ListBoxItem` with `IsEnabled` `False`, which a style's setter may bind to the item (`<Setter Property="IsEnabled" Value="{Binding IsFree}" />`), takes no press, as HTML's `disabled` input takes no click and posts no value. Found in the lab's Nimbus, where a taken seat could be ticked on the web and was booked at the next post.*

- **Given** a multiple-selection `ListBox` bound to two seats, the first free and the second taken, and a style `ListBox.seats ListBoxItem` with an `x:DataType` binding `IsEnabled` to the seat's `IsFree`
- **When** the page is compiled for this model, and rendered from its plan for a model whose first seat is the taken one
- **Then** the plan is reusable; the taken seat's input is written `disabled` and the free one's is not, in each render.

### ITEMS-305: An item's states are read at their values, not where their transitions start

*Precedent: Avalonia eases a `ListBoxItem /template/ ContentPresenter`'s `Background` and `BorderBrush` with the transitions its style gives them, and each state's style sets the value the transition ends at; CSS's states hold those end values. Found in the lab's Helpdesk, whose ticket rows took one look for their rest, hover and selected states.*

- **Given** a `ListBox` with the class `tickets` of two strings, a style on its items' content presenter setting `BorderBrush` `#E0E0E0`, `BorderThickness` `1`, `Background` `White` and `BrushTransition`s on both brushes, `:pointerover` setting `#AAAAAA` and `#FFFDFA`, and `:selected` setting `#B87333` and `#FFF8F1`
- **When** the page is rendered
- **Then** the items' look holds `background:#ffffff` and `border-color:#e0e0e0` at rest, `background:#fffdfa` and `border-color:#aaaaaa` under `:hover`, and `background:#fff8f1` and `border-color:#b87333` under `:has(>input:checked)`.

## Lab web limits

### ITEMS-330: An app's control in a bound list follows each item

*Precedent: a plan writes a bound list's item template once (RepeatNode), and learns per value what it cannot compute (LearnedNode), as the lab's converted geometries are learned from the page's instances (LearnedValues); a tracing JIT keeps a trace for each guard value it meets, and WPF and Avalonia apply a templated control's own values per item through its template and its styles. Found in the lab's Nimbus, whose `SeatTile.Letter`, `IsOccupied` and `IsExitRow`, bound in a seat map's item template, sent every request to the engine.*

- **Given** an items control of berths whose item template is an app's templated control with its `Letter` shown by its template, its `IsTaken` flag setting a `:taken` pseudo-class that styles its background and replaces the shown letter, its `Tone` enum selected by a style, and a bound tooltip
- **When** the page is compiled for three berths, the first of them taken, and written from its plan for four others
- **Then** the page keeps its plan, also read back from a plans file, and writes each berth as Avalonia renders it: the letter as a slot of the item where the template shows it (`>E<`), and not learned where the taken style hides it under its cross (`>x<`), each flag value from the body learned for it, whatever letters the items hold.

### ITEMS-331: An app's button in a bound list follows each item's brush and geometry

*Precedent: as ITEMS-330; a brush and a geometry have no key of their own, so each is named by what the page writes of it (its color, its path as Skia draws it), as a content hash names an asset. Found in the lab's Conductor, whose `NodeCard.Accent`, `NodeCard.Icon` and `StatusPill.Tone`, styled properties of a `Button` and a templated control from the app's own library, sent its board to the engine.*

- **Given** an items control of stages whose item template is an app's `Button` with a title its template shows, an accent brush and an icon geometry its template's `Path` draws, a flag setting a pseudo-class, and inside it an app's templated control whose `Tone` text sets pseudo-classes from its code
- **When** the page is compiled for three stages and written from its plan for two others, whose brushes and geometries the model makes anew on each read
- **Then** the page keeps its plan, also read back from a plans file, and writes each stage as Avalonia renders it (`>Package<`)
- **When** the plan is written for a stage whose `Tone` no item of the compiled page held (`failed`)
- **Then** the plan misses (`PlanMissException`), so the engine answers it.

### ITEMS-332: A list selected by value follows the model

*Precedent: Avalonia's `SelectedValue` is the selected item's member its `SelectedValueBinding` reads, as a `<select>`'s value is its chosen option's `value` and React Select's `getOptionValue` names it; the plan checks the item whose member equals the model's value, and a post writes the picked item's member, as the engine's binder does. Found in the lab's Relay, whose folder list `SelectedValueBinding="{Binding Id}" SelectedValue="{Binding SelectedFolder}"` sent its mailbox to the engine.*

- **Given** a list box of folders bound to the model, its `SelectedValueBinding` reading each folder's `Id` and its `SelectedValue` bound two way to the model's current folder
- **When** the page is compiled for the inbox and written from its plan for a model whose current folder is the second one
- **Then** the page keeps its plan, also read back from a plans file, writes what Avalonia renders for each model, and checks the second folder's radio (`value="1" … checked`)
- **When** the third folder's index is posted to the plan
- **Then** the post is applied by the plan (`PostStatus.Rendered`) and the model's current folder is that folder's `Id` (`drafts`).

### ITEMS-333: A grouped grid follows its groups

*Precedent: Avalonia's `DataGridCollectionView` lists a grouped view's items in its groups' order and its `DataGridRowGroupHeader` shows each group's key and count of items before the group's first row; a plan writes one header learned from the first group's, its key's and count's texts marked where each group's go, as a template engine's `{{#each groups}}` writes one header per group (Handlebars, React's grouped lists), checked against the second group's. Found in the lab's Relay, whose inbox `DataGrid` over a view grouped by day sent its mailbox to the engine.*

- **Given** a data grid over the model's collection view grouped by one member (`Day`), its selected item bound to the model, its messages' subjects in a text column, one subject holding markup characters (`Invoice <42>`)
- **When** the page is compiled for three messages in two days and written from its plan for four messages in two other days
- **Then** the page keeps its plan, also read back from a plans file, and writes what Avalonia renders for each model: a header before each group's first row (two headers, one labelled `Monday`), the selected row, and each subject encoded (`Invoice &lt;42&gt;`)
- **When** the plan is written for the four messages filtered to one subject (`Offsite`), and a post picks the grid's first row
- **Then** it writes the one group's header (`Monday`), the plan describes the grid's field (a `choice-item` of its view), so it binds the post without the engine, and the model's selected message is `Offsite`.

### ITEMS-334: A tree selected by the model follows the model

*Precedent: Avalonia's `TreeView.SelectedItem` selects the item it equals wherever it stands in the tree; a plan writes each item's row selected while the item is the model's selected one, as a template engine compares each node with the selection (React's `aria-selected={node === selected}`), and numbers the tree's radios in the order it writes the items, as the engine's tree does, so a post names the same item. Found in the lab's Kinship, whose people tree `SelectedItem="{Binding SelectedNode, Mode=TwoWay}"` sent the page to the engine ("the selection is not planned").*

- **Given** a tree view of relatives bound to the model through a `TreeDataTemplate` of their children, its `SelectedItem` bound two way to the model
- **When** the page is compiled for a model whose selection is a child and written from its plan for one whose selection is the second root
- **Then** the page keeps its plan, also read back from a plans file, writes what Avalonia renders for each model, and the selected item's radio is the third written (`value="2" checked`, after the first root and its child) beside that item's name (`June`).

### ITEMS-335: A button in a planned grid's rows is numbered as the engine numbers it

*Precedent: a field in a bound list's item is numbered in the order the page writes it, never by its place in the tree, since every item holds the same place (FieldIdentity, as React keys a list's children apart from `useId`); a data grid's rows are such items though `DataGrid` is no `ItemsControl`. Found in the lab's Relay, whose flag button in a template column (`CommandParameter="{Binding}"`) made the plan write another button id than the engine and the warm-up drop the plan.*

- **Given** a data grid of messages bound to the model, its first column a template column holding a button bound to the page's command with the row as its parameter
- **When** the page is compiled and written from its plan for another list of messages
- **Then** the page keeps its plan, also read back from a plans file, writes what Avalonia renders for each model, and the first row's button is numbered as the engine numbers it (`name="_btn" value="0|…"`).

### ITEMS-336: An app control in every tab's list learns the values of every tab's items

*Precedent: a tab control's content template is written once, from its first tab, for every tab (as a list's item template from its first item), so what a control in it learns per item must come from every tab's items, which the model holds though only the shown tab is realized; Avalonia binds each tab's content to its own item. Found in the lab's Conductor, whose stage pills in each pipeline tab learned only the statuses of the shown pipeline, and whose page was dropped from its plan for a `failed` stage in another tab.*

- **Given** a tab control bound to pipelines, its content template a list of the pipeline's stages each written as an app control whose string `Tone`, bound to the stage's status without a converter, sets its pseudo-classes in the control's code, the shown pipeline's stages only `done` and `running` and another tab's `failed` and `queued`
- **When** the page is compiled and written from its plan for other pipelines whose statuses are among those the compiled tabs held
- **Then** the page keeps its plan, also read back from a plans file, and writes each tab as Avalonia renders it (`>Audit<` for a failed stage).

### ITEMS-337: A grouped grid with tall details writes its groups' headers after a post

*Precedent: Avalonia's `DataGrid` writes a group's `DataGridRowGroupHeader` before the group's first row and hides the headers it scrolls past or recycles, though the group is still its view's (`DataGridCollectionView.Groups`); the web has no viewport to scroll the header out of, so a page writes the header of every group of the view whose rows it writes, the one shown, or the one realized for the group when the grid laid its rows out in a shorter window than they need. Found in the lab's Relay, whose inbox lost its "Today" header on the web after a search and a change of folder, the selected row's details taller than the rows the engine had laid out.*

- **Given** a data grid over the model's collection view grouped by day and filtered by two texts bound to the model, its selected item bound to the model, its selected row's details 90 px tall
- **When** the page is posted with a search that keeps one message of one day, selected
- **Then** the engine renders it and writes the one group's header (`aria-label="Today"`), as Avalonia shows it above the row.

## Lab audit plans

### ITEMS-346: A select's placeholder the model gives follows the model

*Precedent: Avalonia's `ComboBox` shows its `PlaceholderText` while nothing is selected, whatever value its binding gives it, and shows none for an empty one; the plan writes the placeholder option as ITEMS-94 does, its text read from the binding. Found in the lab's Forge, whose dropdown preview (`ComboBox PlaceholderText="{Binding First}"`, in the view its view locator builds) sent the page to the engine.*

- **Given** a `ComboBox` with no selection whose `PlaceholderText` is bound to the model's first choice
- **When** the page is compiled for "Bread and grains" and written from its plan for "Fish & chips" and for an empty text, also from the plans file
- **Then** the plan is reusable and writes what Avalonia renders: the placeholder option holding `Fish &amp; chips` and selected, and no placeholder option for the empty text.

## Lab plans, Helpdesk

### ITEMS-345: A list whose items a planned post replaces clears its selection as Avalonia does

*Precedent: Avalonia's `SelectingItemsControl` follows its `ItemsSource`: when the collection is reset, or the selected item is removed or replaced, its selection model clears the selection and the two-way `SelectedItem` binding writes `null` back to the model at once, inside the code that changed the collection, as WPF's `Selector` does. A post the plan binds runs that code with no list bound, so the plan follows each selection it wrote through its items while the post is bound and run. Found in the lab's Helpdesk, whose queue change refilled the tickets and kept a ticket of the old list selected on the web, with no ticket highlighted, where the desktop selected the new list's first ticket.*

- **Given** a list of queues and a list of tickets, both selections bound two-way to the model, whose queue change clears and refills the tickets with new rows and selects the first one only when no ticket is selected or the selected one's id is not among the new rows, ticket `3` selected
- **When** the page posts the second queue, whose rows are `4` then `3`, through the plan and through the engine
- **Then** both select the new row `4`, one of the new rows; and a post that leaves the tickets as they are keeps ticket `3`.

## Lab layouts, control batch 1

### ITEMS-348: A grouped data grid indents its headers and rows as Avalonia does

*Precedent: Avalonia's `DataGrid` keeps the sublevel indent of each level of groups (`DataGridRowGroupHeader.SublevelIndent`, 20 by default) left of its column headers and cells, under its group headers, with a header of no content in that room; the header presenter's text is a `TextBlock`, which the app's `TextBlock` styles reach and which clips rather than trims (`ClipToBoundsProperty.OverrideDefaultValue<TextBlock>(true)`). Found in the lab's Cellar, whose columns sat 20 px to the left on the web, whose headers kept their muted color where the app's ink applies on the desktop, and whose narrow header ended in an ellipsis.*

- **Given** a grouped data grid of a 200 px and a 60 px text column, in a border whose `TextBlock` style colors text `#C00000`
- **When** the page is laid out by Avalonia and in Chromium
- **Then** the first header, the first row's name and its quantity start where Avalonia's do, within 2 px, and the second header's color is `rgb(192, 0, 0)` and its text is clipped (`text-overflow:clip`).

### ITEMS-350: A data grid whose view a planned post refreshes selects its current row as Avalonia does

*Precedent: Avalonia's `DataGrid` keeps its `DataGridCollectionView`'s current item with its selection; a `Refresh` (a filter that changed) resets the view, the grid clears its selection, and the view's `ResetCurrencyValues` makes current the old current item if the view still holds it, or else its first item, which the grid then selects, writing it back through the two-way `SelectedItem` binding, all inside the code that refreshed the view. ITEMS-345's list clears and stays clear, which left a planned post with no row selected and the detail hidden. Found in the lab's Cellar once its theme switch let its posts be planned (ENGINE-887): after a style chip filtered out the selected wine, the engine selected the first wine of the style and the plan none.*

- **Given** a style list and a data grid over a grouped `DataGridCollectionView` the style filters, the grid's selection bound two-way, a text showing the selected wine's name while one is selected, and a model that refreshes the view when the style changes and selects the first wine that matches only when the selected one no longer does
- **When** a post picks the white wines through the plan and through the engine, Margaux (red) selected, and through the plan with Vermentino (white) selected
- **Then** the plan and the engine both select Pierres, the view's first white wine, and write the same page; with Vermentino selected the plan keeps Vermentino; and with a model that selects nothing itself, the plan and the engine both select Pierres, which the grid makes current.

## Lab layouts, control batch 2

### ITEMS-370: A tree item's chevron is Fluent's, at its size

*Precedent: Fluent's `TreeViewItem` draws its expand toggle as a 12 px box holding a filled `Path` stretched uniformly (`TreeViewItemCollapsedChevronPathData`, a 10 × 20 chevron, so 6 × 12 px pointing right; `TreeViewItemExpandedChevronPathData`, the same turned to point down). The web drew a 12 px stroked icon of a 24 px grid, whose chevron is about 7 px. Found in the lab's Apiary, whose chevrons were half the desktop's size.*

- **Given** a tree with an expanded item holding a collapsed one with a child
- **When** it is laid out in Chromium
- **Then** each chevron is an `<svg class="chev">` 12 px square with Fluent's collapsed path in a `0 0 10 20` view box, drawn 6 × 12 px for the collapsed item and 12 × 6 px for the expanded one, turned by its open details.

### ITEMS-371: A data grid's fixed columns keep their widths at any width of the grid

*Precedent: Avalonia's `DataGrid` lays out absolute columns at their `Width` and fills the room left at their right with a filler column of no content (`DataGridFillerColumn`), whatever the grid's width; the web added that filler only when the grid was wider than its columns at the width the page was compiled at, so in a wider browser `table-layout:fixed;width:100%` stretched every column to share the grid. Found in the lab's Kennel, whose nine fixed columns (920 px) spread across a wider grid.*

- **Given** a stretched data grid with two text columns 800 px wide each, compiled in a window narrower than their 1600 px
- **When** it is laid out in Chromium 2000 px wide
- **Then** each column's header is 800 px wide and a filler column takes the rest, as on the desktop.

### ITEMS-372: A uniform grid layout's rows keep their items' height in a taller viewer

*Precedent: Avalonia's `UniformGridLayout` gives every row the items' height (`MinItemHeight` once it is set, else the first item's desired height; ITEMS-382) and leaves the room below its last row empty; a CSS grid's `align-content` defaults to stretching its auto rows over the height the scroll viewer gives the repeater. Found in the lab's Meeple, whose 150 px game cards grew to about 260 px on the web.*

- **Given** a scroll viewer 340 px wide and 600 px tall holding a repeater of forty items in a uniform grid layout of items at least 50 px wide and 50 px tall, 8 px apart, whose seven rows need less than its height
- **When** it is laid out in Chromium
- **Then** the items are 50 px tall and the second row starts 58 px below the first, as on the desktop.

## Lab interactions, control batch 2

### ITEMS-349: A tree is written as a WAI-ARIA tree

*Precedent: the WAI-ARIA Authoring Practices' tree view pattern (`role="tree"`, each node a `treeitem` with `aria-selected` and `aria-expanded` on a parent, its children in a `group`); Avalonia's `TreeViewItem` is a focusable selectable container. Found in the lab's Apiary, whose tree rows were hidden radios and could not take the focus.*

- **Given** a `TreeView` whose `SelectedItem` is bound two way, holding a yard with two hives, the second selected, and a tree that selects nothing
- **When** the page is rendered
- **Then** each tree's list is a `<ul role="tree" data-aioros-tree>`, each item an `<li role="treeitem">`, a branch's children a `<ul role="group">`; in the selecting tree the selected hive's item is `aria-selected="true"` and every other `aria-selected="false"`, and the tree that selects nothing writes no `aria-selected`.

## Lab layouts, control batch 3

### ITEMS-373: A header in a column narrower than its sort room is clipped away

*Precedent: Fluent's `DataGridColumnHeader` template lays its `ContentPresenter` in a star column beside the sort icon's column of `MinWidth="{DynamicResource DataGridSortIconMinWidth}"` (32), after a 12 px left padding (`Themes/Fluent.xaml` of Avalonia.Controls.DataGrid 12.1.2), and a `TextBlock` clips to its bounds; CSS clips a cell at its padding box. Found in the lab's Regatta, whose `#` header in a 44 px column showed on the web and is blank on the desktop.*

- **Given** a `DataGrid` with a 44 px column headed `#` and a 120 px column headed `Boat`
- **When** the page is written and shown in Chromium at 400 × 200, and Avalonia renders it at the same size
- **Then** neither shows ink in the first header cell, and both draw the second header's text.

### ITEMS-374: Items of a fixed width in a horizontal scroll viewer keep their width and scroll

*Precedent: Avalonia's `ScrollContentPresenter` measures its content with an unbounded width when the horizontal bar is not `Disabled` and arranges it at the larger of its desired width and the viewport's, and a horizontal `StackPanel` arranges each item at its desired width (`ScrollContentPresenter.cs`, `StackPanel.cs`, Avalonia 12.2.1). Found in the lab's Lanes, whose 70 px hours shrank to about 20 px each at 390 px on the web and scroll sideways on the desktop.*

- **Given** a scroll viewer with `HorizontalScrollBarVisibility="Auto"` around lanes, each an `86,*` grid of its number and a list of eight 70 px hours on a horizontal `StackPanel` with 6 px spacing
- **When** Avalonia renders it at 390 × 300 and the page is written and laid out in Chromium at the same size
- **Then** the fourth hour starts at the same place on both, and the scroll viewer scrolls the whole row: it is at least 86 px and eight hours with their spacing wide.

### ITEMS-375: A disabled list item takes its disabled style's look

*Precedent: Avalonia's `ListBoxItem` takes the `:disabled` pseudo-class while it is not effectively enabled, so an app's `ListBoxItem:disabled /template/ ContentPresenter` style colours it (`Styles` matching on pseudo-classes, Avalonia 12.2.1). Found in the lab's Lanes, whose taken hours, disabled through a style setter's binding, kept the free colour on the web.*

- **Given** the lanes of ITEMS-374 whose 08:00 hour of the first lane is disabled by a style setter bound to `IsFree`, with a red background for `ListBoxItem:disabled /template/ ContentPresenter`
- **When** Avalonia renders it at 1200 × 300 and the page is written and shown in Chromium at the same size
- **Then** both draw the disabled hour red.

### ITEMS-376: A row added to a sorted grid takes the place Avalonia's view inserts it at

*Precedent: Avalonia's `DataGridCollectionView` inserts an item added to a sorted view where `SortFieldComparer.FindInsertIndex` finds it, a binary search that stops at the first equal item it reaches, while the rows already shown keep their order; a change of sort orders the whole source again, stably (`DataGridCollectionView.cs`, Avalonia.Controls.DataGrid 12.1.2). Found in the lab's Spoke, whose new 0.5 h job came first among the 0.5 h jobs on the desktop and second on the web.*

- **Given** a `DataGrid` of jobs J1 (1 h), J2 (0.5 h), J3 (2 h) and J4 (0.5 h) sorted by hours in the browser, and the same jobs with J5 (0.5 h) added, which Avalonia's sorted view shows as J2, J5, J4, J1, J3
- **When** the grid's rows are replaced by the answer holding J5 and the sort module runs again
- **Then** the rows read J2, J5, J4, J1, J3.

### ITEMS-377: A star column squeezed by fixed columns keeps the grid's minimum column width

*Precedent: Avalonia's `DataGridColumn.ActualMinWidth` is the column's `MinWidth` or the grid's `MinColumnWidth` (`DATAGRID_defaultMinColumnWidth`, 20), which star sizing never goes below (`DataGridColumn.cs`, `DataGrid.cs`, Avalonia.Controls.DataGrid 12.1.2). Found in the lab's Spoke, whose `*` Work column kept a narrow column with an ellipsis at 390 px on the desktop and vanished on the web.*

- **Given** a 390 px `DataGrid` with columns of 90 px, `*`, 200 px and 150 px
- **When** the page is written and laid out in Chromium
- **Then** its headers are 90, 20, 200 and 150 px wide.

### ITEMS-378: An answer to a sorted grid leaves the menu open in its rows open

*Precedent: a desktop data grid's view sorts the items it shows, so an answer that changes the model changes the very rows it shows, and the context menu a row opened stays open; the DOM's `Element.moveBefore` moves a node keeping its state (an open popover, the focus), where removing and inserting it again closes its popover (WHATWG DOM, "state-preserving atomic move"). The browser sorts a grid's rows itself and the page's answers come in the model's order, which the answer is morphed into row by row, so the sorted rows are put back in the model's order before it and sorted again after it, each moved keeping its state. Found in the lab's Spoke: a right click on a sorted board selected the job, and the answer gave the row holding the open menu another job's content, closing it. The rows' places in the model are counted only while the rows are in the model's order (before the first sort, or once put back for an answer): counting them again after a second refresh of the sorted rows took their sorted places for the model's, and the next answer gave the open menu's row another job, which a header click that selects the current item (ITEMS-386) made the usual case.*

- **Given** a served page with a `DataGrid` whose `SelectedItem` is bound, sorted by its Hours column in the browser, whose ticket cells have a context menu
- **When** the visitor right-clicks the ticket of J4, a row the sort moved, once the sort's own selection of the current item (J1, ITEMS-386) is answered, and the selection's answer arrives
- **Then** J4 is the model's selected item, J4's menu ("Hold J4") is the one open, and the rows are still in the order of their hours.

## Lab layouts, control batch 4

### ITEMS-379: A row's details keep their text's margins as the desktop counts them

*Precedent: Avalonia's data grid row gives its details presenter the height of its content's `DesiredSize`, which holds the content's margin, plus the content's top and bottom margins again (`DataGridRow.DetailsContent_LayoutUpdated` in Avalonia.Controls.DataGrid 12.1.2, `newValue = DesiredSize.Height + margin.Top + margin.Bottom`), so a details text with a 10 px bottom margin takes 10 px more than its margin box. Found in the lab's Platen, whose selected row's details were 37 px on the desktop and 27 px on the web, lifting every row under it.*

- **Given** a data grid whose row details template is a text with a `12,0,12,10` margin and whose second row is selected
- **When** Avalonia renders it at 400 × 440 and the page is written and laid out in Chromium at the same size
- **Then** the third row's text starts within 1 px of where the desktop draws it: the details cell pads its content by its vertical margins.

### ITEMS-380: A grid whose list a post replaced drops its visitor's sort

*Precedent: Avalonia's data grid shows a new `ItemsSource` through a view it creates for it (`DataGrid.OnItemsSourcePropertyChanged` in Avalonia.Controls.DataGrid 12.1.2, `DataGridDataConnection.CreateView(enumerable)`), which holds no sort description, so its rows come back in the list's order and no header shows an arrow; a list changed in place keeps its view and its sort (ITEMS-376). A binding reads the list again only when its owner raises the property (Avalonia 12.2.1 `src/Avalonia.Base/Data/Core/Plugins/InpcPropertyAccessorPlugin.cs`). Found in the lab's Bib, whose results sorted by Runner kept that sort on the web after a finisher was added (a computed `Shown` raised by the command), where the desktop shows them in finishing order again.*

- **Given** a sortable data grid over a computed list `Shown` and two buttons, `Add`, whose command adds a finisher and raises `Shown`, and `Note`, whose command raises nothing
- **When** each button is posted to the engine and to the plan, and in Chromium the grid is sorted by its first column and then given the answer to `Add`
- **Then** the answers to `Add` mark the table `data-aioros-unsort` and those to `Note` do not, the first render neither; and the sort module drops the sort on the marked table: the rows are in the list's order (`Cara,Abe,Bo,Dee`) and no header has `aria-sort`.

## Lab interactions, control batch 5

### ITEMS-381: A grid whose list a post replaced drops its selection

*Precedent: Avalonia's data grid sets `SelectedItem = null` after it builds the view of a new `ItemsSource` (`DataGrid.OnItemsSourcePropertyChanged`, Avalonia.Controls.DataGrid 12.1.2 `src/Avalonia.Controls.DataGrid/DataGrid.cs:932`), selecting the view's current item only for a list that is already a collection view, and its two-way binding writes `null` back to the model, so a filter that replaces the list leaves nothing selected; ITEMS-380 drops the visitor's sort for the same replacement. Found in the lab's Dojo, whose group filter left the web with the old candidate selected and Pass enabled, where the desktop's side panel emptied and Pass disabled.*

- **Given** a data grid over a computed list `Shown`, its `SelectedItem` bound two way to `Selected`, the second finisher, a `ComboBox` whose bound `SelectedIndex` sets a group and raises `Shown`, and a button whose command raises `Shown`
- **When** the combo box's change is posted, with the grid's row as the page wrote it, and the button is pressed, each to the engine and to the plan
- **Then** after each post the model's `Selected` is `null`.

## Lab interactions, control batch 6

### ITEMS-382: A uniform grid layout's set item height holds its rows to it

*Precedent: Avalonia's `UniformGridLayout` passes `MinItemHeight` to its state as the items' height once it is set (its field starts as `NaN`, Avalonia.Controls.ItemsRepeater 12.0.0 `UniformGridLayout.cs:30` and `:396`, decompiled with ILSpy), and `UniformGridLayoutState.SetSize` takes that height as the effective item height without looking at the item's desired size (`UniformGridLayoutState.cs:97-106`), so a card that wants more than it is arranged at that height and every row stays that tall; only an unset height comes from the first item's desired size. Despite its name the value is the items' height, not a lower bound. Found in the lab's Donor, whose 150 px chair cards grew to 158 px on the web.*

- **Given** a repeater of forty items in a uniform grid layout of items at least 100 px wide and exactly 40 px tall, 8 px apart, whose item is a bordered text with 20 px of padding that wants about 59 px
- **When** it is laid out in Chromium
- **Then** the first item is 40 px tall and the second row starts 48 px below the first, as on the desktop.

### ITEMS-383: A selected item's border thickness is drawn and sizes its row

*Precedent: Avalonia applies every setter of a `ListBoxItem:selected Border.card` style when the item is selected, and a `Border`'s `BorderThickness` is part of its desired size (`Border.MeasureOverride` measures its child inside `Padding` and `BorderThickness` through `LayoutHelper.MeasureChild`, Avalonia 12.2.1 `Avalonia.Controls` `Border.cs:223-226`, decompiled with ILSpy), so a thicker selected border is drawn and its row grows by the difference; ITEMS-301 writes the colour and background such a style changes. Found in the lab's Burrow, whose selected card kept its 1 px border on the web.*

- **Given** a list box of two items whose card is a border 1 px thick, and a `ListBoxItem:selected Border.card` style setting a 2 px border and a brush, with the second item selected
- **When** it is laid out in Chromium
- **Then** the selected card's border is 2 px wide in the brush's colour, the other card's 1 px, and the selected card is 2 px taller, as on the desktop.

### ITEMS-384: Folding a grid's group by its chevron moves the current slot to the group's header

*Precedent: Avalonia's `DataGridRowGroupHeader` folds its group through `ToggleExpandCollapse(…, setCurrent: true)` when its expander button is toggled (Avalonia.Controls.DataGrid 12.1.2 `DataGridRowGroupHeader.cs:452-457` and `:504-519`, decompiled with ILSpy), and `DataGrid.OnRowGroupHeaderToggled` first moves the current slot to the header's with `UpdateSelectionAndCurrency(…, DataGridSelectionAction.SelectCurrent, …)` (`DataGrid.cs:9364-9379`), so folding or unfolding a group clears the row selection, `SelectedItem` becomes `null` and a two-way binding writes it to the model; the grid then keeps no row selected until the visitor picks one. Found in the lab's Loft, whose web grid kept its row selected with a focus box on its first cell after a fold.*

- **Given** a data grid over a view grouped by country, its `SelectedItem` bound two way to the model's `Selected`, a wine
- **When** the visitor folds the first group by its chevron in Chromium, then unfolds it
- **Then** the fold posts and the unfold does not, the header being the current slot already; after each the model's `Selected` is `null`, no row is checked and no cell is current; the post the header's radio makes (`-1`) clears the selection on the engine and on the plan alike.
- **Given** a grouped data grid whose selection nothing binds, its first row selected as it was written, and a button whose command posts
- **When** the visitor folds the first group, then presses the button
- **Then** the fold clears the row's selection without a post, and after the button's post no row is checked, no cell is current the header's radio is still the grid's checked one (`-1`) and the group stays folded, as the desktop's grid keeps both.

## Lab drawings, control batch 8

### ITEMS-385: A combo box's options show what its item template draws

*Precedent: Avalonia's `ComboBoxItem` presents its item through the combo's `ItemTemplate` (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/ComboBoxItem.xaml:25`, `PART_ContentPresenter`), and the closed combo shows the selected item through its `SelectionBoxItemTemplate` (`src/Avalonia.Themes.Fluent/Controls/ComboBox.xaml:117`), which is the item template unless it is set (`src/Avalonia.Controls/ComboBox.cs:100-105`). HTML's customizable select (`appearance:base-select`) holds any phrasing content in an `<option>` and shows the selected option's content in `<selectedcontent>`. Found in the lab's Baize, whose table picker, with a colored dot and two texts per table, showed each record's `ToString()` on the web.*

- **Given** a combo box bound to a list of texts and its selected one, whose item template draws a 10 px dot, the item's text and a grey "ft", compiled into a plan
- **When** the plan writes it for another model, and the page is laid out in Chromium beside Avalonia's render
- **Then** the plan stays reusable and each option holds the template's dot and both texts for its own item, not the item's text alone; the closed select shows the selected item's dot and texts, the texts within 3 px of where the desktop draws them.
- **Given** a combo box whose item template writes one text
- **When** it is rendered
- **Then** its options are still plain text options, as before.

## Lab interactions, control batch 9

### ITEMS-386: A click on a sortable header selects the grid's current row

*Precedent: a click on a sortable header sorts the grid's `DataGridCollectionView`, whose refresh calls `ResetCurrencyValues` and keeps current the item that was current, or its first item when that one is gone, and none when nothing was current or the view is empty (Avalonia.Controls.DataGrid 12.1.2 `src/Avalonia.Controls.DataGrid/Collections/DataGridCollectionView.cs:3778-3818`); a view built over a list with items makes its first item current (`:241`), a `Reset` that empties it leaves none, and an item added then leaves it before the first (`AdjustCurrencyForAdd`, `:2508-2534`); a selection makes its row current and a cleared selection moves the currency to nothing (`DataGrid.cs:986-1003`, `MoveCurrentTo(null)`). The grid follows the view's `CurrentChanged` by selecting the current item in its first column (`DataGridDataConnection.cs:556-594`, `DataGrid.UpdateStateOnCurrentChanged`, `DataGrid.cs:3117-3157`), which the two-way `SelectedItem` binding writes back. Found in the lab's Piste, whose first click on Back selected Rossignol, the first hire, on the desktop, opening its details and enabling "Check it back in", and only sorted on the web.*

- **Given** a served page with a sortable `DataGrid` over Piste's six hires (Rossignol first), its `SelectedItem` bound two way and nothing selected, and buttons that clear the selection and that clear and refill the list
- **When** the visitor clicks the `Back` header; then, on the page loaded again, selects the third hire, clicks `Kit`, clears the selection through its button and clicks `Kit` again; then, on the page loaded again, clears and refills the list and clicks `Kit`
- **Then** the first click sorts the rows (Burton, Rossignol, Salomon, Smith helmet, Atomic, Head) and selects Rossignol, which the model's `Selected` holds after the post, the grid focused; in the second visit the sort keeps the third hire selected, and once the selection was cleared the click selects nothing; the third visit's click selects nothing, as a view a `Reset` emptied has no current item.

### ITEMS-387: Rows a post clears and refills under a sort take the places Avalonia's view inserts them at

*Precedent: Avalonia's `DataGridCollectionView` handles each `Add` by keeping the item at its index in the source when it sorts there (no earlier neighbour greater, no later one smaller) and by `FindInsertIndex` otherwise, a binary search that stops at the first equal item it reaches (Avalonia.Controls.DataGrid 12.1.2 `src/Avalonia.Controls.DataGrid/Collections/DataGridCollectionView.cs:3576-3610`, `:4360-4389`); a `Reset` (an `ObservableCollection`'s `Clear`) builds the view again from the list as it then is, sorted stably, so every item added after it is placed by that rule, never by the order the rows had before. ITEMS-376 places a row added without a reset, now by the same rule. The browser sees the rows in their final order only, so a row inserted inside the list after a reset is placed by the index it ends at, exact for the items appended one by one that a refill adds. The browser cannot tell a list cleared and refilled with the same items from a list left alone, so an answer marks a sorted grid whose list raised a `Reset` during the post (`data-aioros-reset`, with the number of items it held then), as ITEMS-380 marks a replaced list. Found in the lab's Piste: sorted by Back, filtered to the overdue hires and back to all, the desktop showed Burton, Rossignol, Smith helmet, Salomon and the web Burton, Salomon, Smith helmet, Rossignol.*

- **Given** Piste's six hires in a grid sorted by their days due, filtered to Burton, the one overdue, and a model whose `Refill` clears its `ObservableCollection` and adds the six back, one by one, in their order, and whose `Lend` adds one hire due today without clearing
- **When** `Refill` and `Lend` are posted to the plan and to the engine, and in Chromium each answer replaces the rows of the sorted grid
- **Then** the answers to `Refill` mark the table `data-aioros-reset="0"` and those to `Lend` carry no mark; the sort module places the refilled rows as Avalonia's view does: Burton, Rossignol, Smith helmet, Salomon, Atomic, Head; and the lent hire takes the place Avalonia's view gives it, Burton, Rossignol, Elan snowblades, Salomon, Smith helmet, Atomic, Head.

### ITEMS-388: A combo box whose items take an implicit data template shows what the template shows

*Precedent: an item container's content presenter shows its item through the item template, or else the first data template whose `DataType` matches the item up the logical tree and in the application (Avalonia 12.2.1 `src/Avalonia.Controls/Presenters/ContentPresenter.cs:656`, `src/Avalonia.Controls/Templates/DataTemplateExtensions.cs:20-58`), which the combo box's selection box shows too; ITEMS-385 read the item template only, so a record drawn by a template in the page's `DataTemplates` showed its `ToString()`. Found in the lab's Gather, whose course picker read "Course { Index = 0, Name = Taster: a paperweight, … }" on the web and "Taster: a paperweight" on the desktop.*

- **Given** a combo box over three course records with no `ItemTemplate`, drawn by a `DataTemplate` for their type in the page's `DataTemplates` that shows one text bound to `Name`, and a second one whose implicit template shows the name and the price in two texts
- **When** each is written from its plan for another model
- **Then** the plan is reusable and writes what Avalonia writes: the first combo's options and closed box read the courses' names, never the record's text; the second's options hold the template's two texts, as ITEMS-385 writes an item template's.

### ITEMS-389: Every item of a list that centres its content is bounded alike

*Precedent: each `ListBoxItem`'s content presenter arranges its content at the smaller of its slot and the content's desired width (Avalonia 12.2.1 `src/Avalonia.Controls/Presenters/ContentPresenter.cs:714-724`), whatever the item's place in the list, so the content of every item is bounded the same way (BUTTONS-343). The bound was given only to the items the list samples for its classes (the first, the second and the last), so the engine wrote the others unbounded while the plan's template, written once, bounded every item, and the plan's self-check failed on the third item. Found in the lab's Lanes and Strata, whose pages left their plans once BUTTONS-343 was written.*

- **Given** a `ListBox` bound to six sessions, whose items have `HorizontalContentAlignment="Center"` and an item template of one text bound to `Time`
- **When** the page is written from its plan for another model, and by the engine for it
- **Then** the plan is reusable and writes what Avalonia writes, and each of the six texts has the same class.

## Lab plans, control batch 10

### ITEMS-390: A repeater's items take a container query's looks in every state

*Precedent: a container query holds at the container's width as Avalonia's layout gives it (Avalonia 12.2.1 `src/Avalonia.Base/Styling/Activators/ContainerQueryActivatorBase.cs:106-116`, re-evaluated when the query provider's width changes), and a window resized into a query's state reaches it at the query's edge. The plan traced the state at the smallest width that holds it, 1 px, where a `UniformGridLayout` of one 16 px column let items go outside its viewport and cleared them, so Avalonia's own render of those items carried no look for the state and the plan, which writes every item from the first, left the page. Probing at the width nearest the container's own, the query's edge, lays the items out as a window there does. Found in the lab's Rummage, whose cards 3 to 5 were written without their notes' narrow height (`Pages/Page.axaml(52,26)`).*

- **Given** a container whose query below 760 px gives a note `Border` 52 px instead of 76, holding a tab control whose tab has an `ItemsRepeater` of eight cards in a `UniformGridLayout` with a `MinItemWidth` of 250 and a `MinItemHeight` of 200, each card holding a note
- **When** the page is planned and written for its model
- **Then** the plan is reusable and writes what Avalonia writes, every card's note in one class whose rule under the query is `height:52px`.

## Conformance matrix

### ITEMS-391: A combo box places its selected item by its content alignment

*Precedent: Fluent's `ComboBox` template shows the selection box item in a `ContentControl` stretched over its first column, its content placed by the combo's `VerticalContentAlignment` within its padding (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/ComboBox.xaml:112-120`); a stretched content shows its text at the top. A `<select>` drawn with `appearance:base-select` is a flex container whose `align-items` places its button (CSS Form Control Styling, customizable select); the web centered it, and the conformance matrix's web reader, which reads a select's text from its box, now reads it where that alignment puts it.*

- **Given** combo boxes 40 px tall with their selected item aligned `Top`, `Bottom` and `Stretch`, and one at its theme's `Center`
- **When** the page is written and laid out in Chromium beside Avalonia's render
- **Then** every selected item's text is where Avalonia places it, within 2 px.

### ITEMS-392: A combo box keeps its selected item's text on one line

*Precedent: the selection box item's `ContentControl` shows a text item in a `TextBlock` with no wrapping, cut at the combo's edge (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/ComboBox.xaml:112-120`, `TextBlock.TextWrapping` defaults to `NoWrap`); a `<select>` drawn with `appearance:base-select` lays the selected option's label out with the white space rules it inherits, which wrap it (CSS Text 3, `white-space`).*

- **Given** a combo box 200 px wide and 70 px tall, its selected item a text longer than its width, aligned `Top`
- **When** the page is written and laid out in Chromium beside Avalonia's render
- **Then** the text takes one line at the top, as on the desktop, and no ink is drawn in the rows below it but the drop-down glyph's.

## Conformance, data grid columns

### ITEMS-393: A data grid's columns take the widths their lengths give them

*Precedent: Avalonia grows an automatic column to the widest realized cell (`DataGridCellsPresenter.MeasureOverride`, for `Auto` and `SizeToCells`) and to its header (`DataGridColumnHeadersPresenter.MeasureOverride`, for `Auto` and `SizeToHeader`), each through `DataGrid.AutoSizeColumn`, within the column's `ActualMinWidth` (its own, else the grid's `MinColumnWidth` of 20) and `ActualMaxWidth`; a pixel width is kept, a star column shares the room the others leave, and the filler column takes what is left (Avalonia.Controls.DataGrid 12.1.2 `Primitives/DataGridCellsPresenter.cs:251-273`, `Primitives/DataGridColumnHeadersPresenter.cs:341-364`, `DataGridColumns.cs:78-110`, `DataGridColumn.cs:112-132`). A fixed table shares the room left by its sized columns equally among the others (CSS 2.1 §17.5.2.1), so every automatic column was as wide as the rest. A grid with a column sized by its content is now a CSS grid (CSS Grid 2 `subgrid` rows, as WAI-ARIA's grid pattern allows any layout under `role="grid"`), whose tracks are `max-content` for an automatic column, pixels, `fr` for a star and the filler's `1fr`; a header or a cell its column does not grow to asks nothing of its track (percentages that resolve to nothing while the track is sized, CSS Sizing 3 §5.2.1).*

- **Given** the matrix's data grid, two automatic columns, in a grid cell at 1600 px, in a horizontal stack, in a wrap panel, on a canvas, docked, in a border at 390 px, and 150 px wide in a stack at 390 px; a grid with a `SizeToCells` column under a long header and a `SizeToHeader` column under a short one; a grid with an automatic column of `MinWidth=120` and one of `MaxWidth=50`; a grid with a 60 px column, an automatic one and star columns of 1 and 2; an automatic grid with one frozen column; and an automatic grid flowing right to left
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each column's header and cells are where the desktop draws them, within 2 px: an automatic column as wide as its widest header or cell, a `SizeToCells` column as its cells with its header cut, a `SizeToHeader` column as its header with its cells cut, each within its limits, the star columns sharing what is left as 1 to 2, and a grid its parent sizes by its content as wide as its columns.

### ITEMS-394: A data grid's automatic columns are measured by the browser, not the plan

- **Given** a data grid whose rows are bound to the model, with an automatic column, a `SizeToCells` column, a `SizeToHeader` column, a 60 px column and a star column
- **When** the page is compiled and rendered for a short list and for a list with a long name
- **Then** the plan is kept, the table's class lays it out as a grid of `max-content max-content max-content 60px minmax(20px,1fr)` tracks, the `SizeToCells` header and the `SizeToHeader` cells ask nothing of their tracks (`width:0;min-width:max(100%,20px)`), and both renders share that class, the long name widening its column in the browser.

### ITEMS-395: A data grid's box values bound to the model hold its box

- **Given** a data grid whose `Height`, `MaxWidth` and `MaxHeight` are bound to the model in a grid cell at 390 px, and one whose `Width`, `Height` and limits are all bound in a vertical stack at 390 px
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each grid's box is where the desktop has it, within 2 px, its bound values written in its inline style as the model gives them.

### ITEMS-396: A data grid's text sits in its cell where Avalonia arranges it

*Precedent: a `DataGridTextColumn`'s text is centered in its cell and its offset rounded to a whole pixel, to the even one at half a pixel (Avalonia 12.2.1 `src/Avalonia.Base/Layout/Layoutable.cs:744`, `LayoutHelper.RoundLayoutPoint`, `src/Avalonia.Base/Layout/LayoutHelper.cs:198-207`, `Math.Round`), so a 19 px line in a 32 px row is 6 px down, where a table cell's `vertical-align:middle` puts it 6.5 px down. The rest of the difference the matrix found in a viewbox is how each engine measures a line, not where it is: Avalonia's line is the font's exact ascent and descent (18.16 px for Inter at 15 px), Chromium's text box its whole-pixel ascent and descent (15 and 4, Blink's `FontMetrics`), 18.2 against 19 before the viewbox scales both.*

- **Given** the matrix's data grid in a viewbox, from a bound, a local and a theme case
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each cell's text is where the desktop draws it, within 2 px, the cell's text written 6 px below the row's top (`padding-top:6px;vertical-align:top`).

### ITEMS-397: A data grid's star column keeps its maximum width and leaves the room to the others

*Precedent: Avalonia shares the room its fixed columns leave among the star columns by weight, holds a column at its `MaxWidth` and shares what it leaves among the others, the filler column taking the rest when every star column is held (Avalonia.Controls.DataGrid 12.1.2 `DataGridColumns.cs:797-915`, `AdjustStarColumnWidths`). The web gave each star column its share of the whole room whatever its maximum; a track clamped at the column's maximum, a star's width being the largest of the room left by each set of the first columns held over the weight of the rest, gives each column its width.*

- **Given** data grids with a 100 px column, a star column with `MaxWidth=100` and a star column; a star and a double star column with `MaxWidth=80`; and two star columns with `MaxWidth=120` and `MaxWidth=80`
- **When** each grid is rendered by Avalonia and by Chromium at 1600 px and compared element by element
- **Then** each header's and each cell's text is where the desktop draws it, within 2 px.

### ITEMS-398: A frozen column after a column sized by its content stays at that column's width the browser gives

*Precedent: Avalonia holds a frozen column at the width of the frozen columns before it, as it lays them out (Avalonia.Controls.DataGrid 12.1.2 `Primitives/DataGridCellsPresenter.cs:100-140`, each frozen cell arranged at the running `frozenLeftEdge`); a column sized by its content is as wide as the rows the page shows, which the page's plan, compiled once with other rows, does not know (ITEMS-393). The web held the frozen column at the plan's width of the columns before it; the grid module measures them in the browser, as the fit module measures a viewbox's content, and sets each frozen column's offset (`--dgf1`) from what it measures.*

- **Given** a 300 px data grid with two frozen columns, the first sized by its content, its page compiled with short names and rendered with a row whose name is far longer, and the grid module
- **When** it is scrolled 120 px sideways in Chromium
- **Then** the second column's header and cells stay at the first column's width from the grid's left, within 1 px.

## Conformance, tabs

### ITEMS-399: A tab strip's wrapped lines start at its top

*Precedent: Fluent's tab strip lays its tabs out in a `WrapPanel` (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/TabStrip.xaml:27-30`), which arranges each line at the height of its tallest item from the panel's top, one under the other, and leaves the rest of a taller panel empty (`src/Avalonia.Controls/WrapPanel.cs:284-330`). The web's strip wrapped its flex lines with the default `align-content:normal`, which stretches them over a taller strip, so a strip in a 120 px cell drew its tabs 36 px lower; `align-content:flex-start`, and the items panel's own flow when the theme gives another, keeps the lines at the top.*

- **Given** the matrix's tab strip in a grid cell, a horizontal stack and a dock at 1600 px, stretched or aligned, from a local value, a style, a binding, a container query and a theme
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each tab's text is where the desktop draws it, at the top of the strip, within 2 px.

### ITEMS-400: A tab's text stays on one line within its strip

*Precedent: a tab strip item and a tab item show their header in a content presenter, whose text is a `TextBlock` that does not wrap and clips at its bounds (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/TabStripItem.xaml:51-60`, `TabItem.xaml`, `src/Avalonia.Controls/Presenters/ContentPresenter.cs:646-668`, as LAYOUT-307); the wrap panel measures each tab at the panel's width (`src/Avalonia.Controls/WrapPanel.cs:215-260`), so a long header is cut at the strip's width. The web let the tab grow to its text's width past a narrow strip; the header as a one-line text and the tab held to `max-width:100%` with `min-width:0` cut it where the desktop does.*

- **Given** the matrix's tab strip and tab control with a long header, in a grid, a vertical and a horizontal stack, a dock and a wrap panel, narrowed by a width, a maximum or the parent
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each header is on one line, as wide as the desktop draws it within 2 px.

### ITEMS-401: A tab control's content is clipped at its panel

*Precedent: Fluent's tab control holds its selected content hosts in a `Panel` with `ClipToBounds="True"` (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/TabControl.xaml:38-48`), so a content taller or wider than the room left under the tabs is cut at that panel. The web let it overflow and drew the text below the control; the panel writes `overflow:clip` when the template's panel clips.*

- **Given** the matrix's tab control with a long header and a text content, held to 24 px high, in a horizontal stack, a canvas and a scroll viewer
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** the content is hidden where the desktop hides it and shown where it shows it.

### ITEMS-402: A tab control larger than its tabs draws its frame where its template's root is arranged

*Precedent: Fluent's tab control template is a border that takes the control's own `HorizontalAlignment` and `VerticalAlignment` (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/TabControl.xaml:28-33`); inside a control whose minimum width or height exceeds its tabs and content, `Layoutable.ArrangeCore` arranges that border at its desired size where those alignments put it (`src/Avalonia.Base/Layout/Layoutable.cs:690-740`), so a right-aligned control 260 px wide draws its tabs and content 110 px from its left edge. The web filled the control's whole box; an inner element placed as the root border, with the fill and the tabs, does what the template does.*

- **Given** a tab control 150 px wide with a `MinWidth` of 260, aligned to the right, the center and the left, in a grid and a vertical stack, from a binding, a local value, a style and a theme
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** its tabs' texts and its content are where the desktop draws them, within 2 px.

## Plan coverage, data grid selection

### ITEMS-405: A data grid's unbound selection is the page's own state

*Precedent: decision "Guaranteed scope, closed per control type": a list box's selection that no binding writes back is the page's own state, which the plan reads and a post writes (`LocalInputs`), as an unbound `<select>`'s choice is the browser's. Avalonia's `DataGrid` is no `SelectingItemsControl`, so when #287 made it post its selected row, a grid whose `SelectedIndex` is set in the page, or not at all, posted a field the plan held no description of, and every post of its page went to the engine: the Gallery's `/controls/items`, where both of its read-only grids are such grids (the 0.1.0-preview.19 release's off-plan crawl).*

- **Given** a read-only data grid over the model's five items with `SelectedIndex="1"` set in the page and its row details shown when selected, beside a check box bound to the model, compiled into a plan
- **When** a post carries the grid's field as the page wrote it with the check box checked, and another picks the grid's fourth row
- **Then** the plan describes both posts (no refusal), binds the check box into the model, and its answer to the second marks the fourth row's radio checked, the one whose details the grid's rule shows, and no other, as the engine's answer to the same post does.

## Plan coverage, list selection

### ITEMS-406: A list box whose list its owner replaced keeps only a selection the new list holds

*Precedent: ITEMS-345 follows a list that raises its own changes, and ITEMS-381 a data grid whose owner gives another list, which `DataGrid.OnItemsSourcePropertyChanged` leaves with nothing selected. A `ListBox` the engine posts to (Avalonia 12) behaves otherwise when its owner raises a computed list and gives another instance: it keeps its selected item when the new list holds it, and writes `null` back through the two-way `SelectedItem` binding when it does not. The plan followed neither, so it kept an item a filter took out. Found in the lab's Fern once its posts were answered by its plan (TEXT-250): after "Thirsty only" took out the picked plant, the desktop's detail panel emptied and the web's still showed the plant.*

- **Given** a list box over a computed list `Shown` of three plants, its `SelectedItem` bound two way to `Picked`, the second plant, a button whose command filters that plant out and raises `Shown`, and a button whose command raises `Shown` with every plant, compiled into a plan
- **When** each button is pressed, to the engine and to the plan
- **Then** after the filter the model's `Picked` is `null`, and after the refresh it is still the second plant, for the engine and the plan alike.

## Conformance, trees

### ITEMS-407: A tree view keeps the margin, padding and least width its box gives it

*Precedent: Fluent's `TreeView` template draws its border and padding around an `ItemsPresenter` whose margin is the tree's `Padding` (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/TreeView.xaml:26-42`), and the tree is arranged inside its own `Margin` like any control (`Layoutable.ArrangeCore`). The tree's list reset, `ul.tv{margin:0;padding:0;min-width:0}`, outranked the box's hashed class, so a tree lost its margin, its padding and its `MinWidth` and was drawn at its slot's edge; the reset now has no weight (`:where(ul.tv)`), as a browser's own list style has none over a class.*

- **Given** the matrix's tree view with a margin in an automatic column and a horizontal stack, and with a padding in a horizontal stack, at 1600 px
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each item's text and the tree's box are where the desktop draws them, within 2 px.

### ITEMS-408: A tree view scrolls its items within its height

*Precedent: the tree's items sit in its template's `ScrollViewer` (Avalonia 12.2.1 `src/Avalonia.Themes.Fluent/Controls/TreeView.xaml:30-40`), which clips them at the tree's inner edge and scrolls them down; a list box's items scroll the same way (ITEMS-13). The web clipped a tree's items across only (`overflow-x:clip`), so items past a short tree's height were drawn over what follows; the tree now scrolls down unless its vertical scroll bar is disabled.*

- **Given** the matrix's tree view with a padding, 40 px high and held to 24 px, in a grid and a vertical stack, and at the bottom of a 64 px border, at 1600 px
- **When** each case is rendered by Avalonia and by Chromium and compared element by element
- **Then** each item's text is shown only where the desktop shows it, within 2 px.
