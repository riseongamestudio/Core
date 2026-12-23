# Search window

[← RiseOn.Core](../../README.md)

Three tree-shaped search windows that you can open from a drawer or your own editor window. They are written in UI Toolkit: the list builds only the visible rows, so several thousand entries still scroll smoothly. Namespace `RiseOn.Core.Editor.SearchWindow`.

Pass `tooltip:` to `SearchChoice<T>` to explain a row in plain text. The same tooltip shows while browsing the tree and while searching. Without it, the tooltip is the label with its formatting tags removed. A tooltip you pass is not read as rich text.

Set optional metadata with an object initializer; the existing constructors are unchanged:

```csharp
using RiseOn.Core.Editor.SearchWindow;

public sealed class SearchRows  {
    public static void Build() {
        var choice = new SearchChoice<int>("Position", 1, tooltip: "Actor.Position") {
            SecondaryLabel = "Vector3", BadgeLabel = "private"
        };
        var node = new SearchNode { Label = "Position", SecondaryLabel = "Vector3", BadgeLabel = "private" };
    }
}
```

Both properties are plain text. They appear in an extra column in small, dimmed text and in a label chip 16 pt high (3 pt corner radius, 6 pt padding on each side). Each page measures the widest value. The extra column takes at most 35% of the list width. When space is short, the name is cut with an ellipsis first, then the extra column; the chip keeps its width. A page without metadata reserves no space for these columns. After you change the metadata of a `SearchNode`, call `RefreshRows()` to update the rows and column widths and to filter again with the current query. Secondary text is shown at full opacity on a hovered row and in the selected row's text color when you select with the keyboard; its size stays 10 pt, not bold. Search still ranks by name, also matches the metadata, and highlights only names. The tooltip adds the two metadata values below the name or your own tooltip. Hover uses Unity's hover color; keyboard selection uses a separate selection color.

```csharp
using RiseOn.Core.Editor.SearchWindow;
using UnityEngine;

public sealed class PickButtons  {
    public static void Draw(Rect buttonRect) {
        // Select a component type: the same list and folders as Unity's Add Component.
        if (GUI.Button(buttonRect, "Add"))
            ComponentSearchWindow.Open(buttonRect, type => Debug.Log(type), searchText: "Collider");

        // Select an object: Scene tab and Assets tab, filtered by type.
        if (GUI.Button(buttonRect, "Pick"))
            ObjectSearchWindow.Open(buttonRect, "Material", node => Debug.Log(node.Data as Material),
                filterType: typeof(Material), allowSceneObjects: false);
    }
}
```

`rect` is the area of the button, taken in `OnGUI` with `GUILayoutUtility.GetLastRect()`. The window opens just below the button, or above it when there is not enough room below, in one of two modes (`SearchWindowMode`):

| Type | What it looks like | Used by |
|---|---|---|
| `Window` | An auxiliary window like Unity's Select Object window: it has a title bar, can be moved and resized, and remembers its size for each window type | Default for `ComponentSearchWindow`, `ObjectSearchWindow` |
| `DropDown` | Content only, with a 1px border and corners like a field's (`Section.Radius`; square outside Windows), at the same distance from the button as between two fields. A title line sits on top, and is left out when `title` is empty. It is as wide as the button, and widens when the longest row of the current page needs it, up to twice the button width (180 at least) and never past the screen's work area; past that limit names get an ellipsis. It is as tall as the rows it shows, limited by the screen; a scroll bar appears only when rows still do not fit. Its height follows you into folders and follows the number of search results, moving only the edge away from the button. It opens and closes with a short animation. If the list does not fit below the button, the window opens above it, upside down (search box at the bottom, list in reverse); if neither side fits, it covers the field. Clicking the open field again only closes it, and clicking elsewhere closes it on mouse down | Default for `ChoiceSearchWindow` |

All three windows accept `mode` to open the other way.

## Write your own window

Inherit from `SearchWindow`, override `RegisterSections` to call `AddSection(label, builder)` for each tab, and open the window with `Show(rect, title, onSelected, defaultSize, searchText, mode, onCanceled, search)`. The `builder` builds a tree of `SearchNode`s and then calls `ctx.Complete(root)`; it can report progress with `ctx.ReportProgress`. Build the tree by path with `node.AddInFolder("Physics/2D", item)`: missing folders are created and items keep the order you add them. `root.SortFoldersFirst()` puts folders first and then sorts by name, like Add Component. `ShowNext(title, onSelected)` replaces the content in the same window, for a selection with several steps.

## Locked rows

Set `SearchNode.DisabledReason` to lock a row: it is grayed out, shows the reason next to the name, cannot be picked by click or Enter, and is not counted in the tab's item count. Use it for something of the right type that cannot be used now, such as a property that already exists, or a block that lacks an operation.

If a choice needs something done first (such as a package to install), give `SearchChoice<T>` an `actionLabel` and an `action`: the row gets a button with the `actionLabel` text, also when the row is locked. The button runs `action` and then closes the window like Esc: nothing is picked, `onSelected` does not run, and `onCanceled` runs.

## Using the windows

- Changing tabs slides the list, like entering or leaving a folder.
- Type to search the whole tree, at every level. An entry must match every word, separated by spaces, ignoring case. A word can match the entry's name or the names of its parent folders, so "counter canvas" finds CanvasGroup in the Counter folder. Name matches rank higher.
- A result shows its folder path, dimmed, before the name (unless `SearchNode.LabelSearch` says otherwise), with the matched letters of the name highlighted.
- Folders whose names match are also results, with an arrow. Click or press Enter to go straight into the folder.
- Search is fuzzy (Unity Search's `FuzzySearch`): the letters of a word must appear in order, not necessarily together, so `pb` finds `PickableBehaviour`. Results are sorted by score: name matches above path matches; among them, a whole word equal to what you typed comes first, and at equal scores shorter names come first. The first result is preselected.
- `ObjectSearchWindow` opens with the field's current value selected: on the right tab, with its parent folders open and scrolled into view. For an empty field, the None row is selected. The last tab is remembered for each filter type.
- Hover to select a row and click to pick it. Click a folder to open it.
- ↑ ↓ move the selection, Enter picks an item or opens a folder, → opens a folder, ← or Backspace (with an empty search box) goes back, and Esc closes.
- Drag the title bar to move the window and drag an edge to resize it. The size is remembered for each window type. Clicking outside closes the window.

## Speed

- The list is built as soon as the window opens. If it is ready within 250 ms, the window shows it directly at the right size. Otherwise a loading screen appears and stays at least 400 ms so it does not flash; then the list fades in and the window grows to its size.
- The type list for generic selectors is built on a background thread after each recompile.
- The Assets tab of `ObjectSearchWindow` loads every prefab to check the components on its root and children, including inactive ones. The first time, when a prefab is not loaded yet, this costs about 0.6 ms per prefab. The results are cached for each filter type until an asset is imported, deleted or moved, so reopening is almost instant.
- The `ComponentSearchWindow` tree is built once per domain reload.
- Icons load only when a row appears on screen.

## More on custom windows

Inherit from `SearchWindow` and declare the tabs in `RegisterSections` with `AddSection(name, builder)`. The `builder` receives a `SectionBuildContext`, builds the `SearchNode` tree, reports progress with `ctx.ReportProgress` and then calls `ctx.Complete(root)`. Open the window from a static `Open` method, like the built-in classes, with `Show(rect, title, onSelected, defaultSize, searchText, mode, onCanceled, search)`; `defaultSize` is the size of the first opening.

To let users reorder rows, call `AllowReorder(movable, reordered)` before `Show`, and show the list whole, with `search: false`. Each row that `movable` accepts gets a handle and can be dragged among the others. On release, `reordered` receives those nodes in their new order; update the folder's children to match, and the rows slide into place. A click without a drag still picks the row, but on mouse release rather than on press. If you change the order another way (such as a pick that moves a row to the end), call `MoveRows()` so the rows slide to their new places.

Call `PreselectOnOpen(data)` before `Show` to preselect the item whose `Data` equals `data`. Override `StateKey` to remember tabs separately for each case. The styling is in `SearchWindow.uss` next to the script.

A name taken from an object may contain `<`, which can be mistaken for a rich text tag. Wrap that part in `<noparse>...</noparse>` to show it as it is.
