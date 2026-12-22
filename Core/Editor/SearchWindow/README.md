# Search window

[← RiseOn.Core](../../README.md)

Three tree-shaped search windows, callable from a drawer or a custom editor window. Write with UI Toolkit: list only builds current rows, so several thousand entries remain scrolls smoothly. Namespace `RiseOn.Core.Editor.SearchWindow`.

The picker writer can pass `tooltip:` into `SearchChoice<T>` for interpretation line by line in plain text. Tooltip is shared when browsing trees and searching; quit through parameters, use label without format tag. The individual tooltip is not interpreted rich text.

Assign optional metadata using object initializer; Existing constructors stay the same:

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

Two properties contain plain text. Core displays the extra column in small, dimmer text than the name and generic label chip 16 pt high (3 pt fillet, 6 pt horizontal padding on each side). Every page measures the widest value; Secondary columns take up a maximum of 35% of the list area. Name shortened by ellipsis first, then sub-column; chip maintains the same width. Page no has metadata that does not leave space for these two columns. When changing the metadata of `SearchNode`, calls `RefreshRows()` to update rows, column widths, and refilter results according to the query on hold. Secondary text uses full legibility when hovering and the text color of the selected line when selecting with keyboard; Font size is still 10 pt, not bold. Search keeps ranking by name, gets additional metadata, and only highlights names. Tooltip adds style and label to full name or individual tooltip. Hover using color hover by Unity; Arrow keys use a custom color.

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

`rect` is the area of ​​the button, counted in `OnGUI` as `GUILayoutUtility.GetLastRect()`. The window opens just below the button, or above when there is not enough room below, in either Model (`SearchWindowMode`):

| Type | What it looks like | Used by |
|---|---|---|
| `Window` | Aux window like Unity's Select Object window: has title bar, can be moved and resized, remembers size according to each type of window | Default of `ComponentSearchWindow`, `ObjectSearchWindow` |
| `DropDown` | Only content, 1px border, corners equal to the corner of the field (`Section.Radius`; non-Windows editor has square corners), the border draws over the entire selected line close to the corner so the corner is still solid, the distance from the button is equal to the distance between the two fields: title line above, remove when `title` is empty (open under an already named field, no need); If you change the height, it will gradually move to the new size. Once the list is built, it will fade out; as wide as a button; The longest line of the page that currently needs more space to display enough text is widened to a maximum of twice the width of the open button and does not exceed the working area of ​​the screen containing the button (including the host floating on the secondary screen); If the limit is exceeded, the name displays ellipses, sub-columns and chips remain in the line, and maintain that width until closed; The page that has been built as soon as it opens is already wide open before it opens; tall enough for the number of lines currently displayed, with no limit to the height outside the screen; The scroll bar only appears when the list has stopped zooming and there are still invisible rows. If you go to another folder, the height will increase according to that folder; When typing in a search, the number of results increases. Only the far edge of the search bar expands. If it runs out of space, scroll instead of pushing the search bar. The control line (title, search box, tab) and list are two windows combined together as one; Without titles, search boxes or tabs, only the list, arrow keys and Enter are still selected. When opened, it immediately expands to the expected height, when closed, it retracts, even when closed by clicking the field again or clicking to another window. The edge the control line clings to when opening is the anchor edge, remaining stationary throughout the sequence of steps, only the opposite edge flexes; If there is not enough room, the anchor edge will move, and will not move when the window shortens. Below the button that does not contain the entire list, open it up, inverting the whole block: search box below, list arranged upside down; If neither side contains everything, then overlap the field, opening from the middle of the field, all the way to the top of the screen, in the order below. Clicking again on an open field will only close it; If you click out, it closes immediately when you click | Default of `ChoiceSearchWindow` |

All three windows receive `mode` to open the other way.

## Write your own window

Inherit `SearchWindow`, write `RegisterSections` call `AddSection(label, builder)` for each tab, and open with `Show(rect, title, onSelected, defaultSize, searchText, mode, onCanceled, search)`. `builder` build a tree `SearchNode` then call `ctx.Complete(root)`, progress can be reported by `ctx.ReportProgress`. Building path tree using `node.AddInFolder("Physics/2D", item)`: missing directory created, order kept as when added; `root.SortFoldersFirst()` sorts folders first and then by name, like Add Component. `ShowNext(title, onSelected)` replaces the content in the same window for the selection multi-step.

## Line locked

When assigning `SearchNode.DisabledReason`, the line appears blurred, the reason is next to the name, press or Enter are not selected, and are not counted in the tab's item count. Used for something that is valid in type but cannot be used at this time, for example a property already exists, or a block is missing an operation.

If an option needs to be used first before it can be used (for example, if a package is not installed), then install it. `actionLabel` and `action` for `SearchChoice<T>`: at the end of the line there is a button bearing the letters `actionLabel`, including both on line are locked. Press the button to run `action` and then close the window as if pressing Esc: do not select What , `onSelected` does not run, `onCanceled` runs.

## Use windows

- Changing a tab causes the list to slide, with the same effect as when entering or leaving a folder.
- Type to search the whole tree, all levels. Words are separated by spaces and entries must match every word, regardless of case. A word that matches either the section name or the names of side folders on it, should "counter canvas" to CanvasGroup in the Counter folder; matches the name ranked above.
- Result of watermarking the directory path before the name (unless `SearchNode.LabelSearch` states otherwise), and highlight the letters of the matched name.
- Folders matched by name are also in the results, with arrows; Press or Enter to slide straight in that folder.
- Unity Search's fuzzy search (`FuzzySearch`): the text of the typed word just needs to appear is in the correct order, does not need to be consecutive, so `pb` outputs `PickableBehaviour`. Results sorted by score: match in name ranked above match in path; Among them, the name has an identical word The typed word comes first, if the score is equal, the name is shorter than before. The first line is pre-filled. When
- `ObjectSearchWindow` opens, the current field value is pre-filled: open the correct tab, open the folder above and scroll to it. If the field is empty, highlight the line None. Tab last time okay remembers each filter type.
- Hover to select line, click to grab. Click on the folder to open it.
- ↑ ↓ selects line, Enter gets item or opens folder, → opens folder, ← or Backspace (when the search box is empty) returns, Esc closes.
- Drag the title bar to move, drag the edge to resize. Size is remembered according to each type of window, will remain the same the next time you open it. Click out to close the window.

## Speed

- List builds immediately upon opening. After completing the build within 250 ms, the window displays a list, no through the waiting screen, opens to the correct size. Longer for the waiting screen to appear, and hold for at least 400 ms to avoid flashing; finished the list fades out and the window grows to full size.
- The type list for generic selectors is built in the background thread after each recompilation.
- Assets tab of `ObjectSearchWindow` loads all prefabs to view components on and off the root child object (even if disabled). The first time, when the prefab is not loaded, it takes about half a millisecond per prefab. The results are kept filters until an asset is imported, deleted or relocated, so it should be reopened almost immediately. instant.
- The tree of `ComponentSearchWindow` is only built once after each domain reload.
- The icon only loads when the line appears on the screen.

## Other window DIY

Inherit `SearchWindow`, declare tabs in `RegisterSections` with `AddSection(name, builder)`. `builder` receives `SectionBuildContext`, builds tree `SearchNode`, report progress with `ctx.ReportProgress` then call `ctx.Complete(root)`. Open a window with `Show(rect, title, onSelected, defaultSize, searchText, mode, onCanceled, search)` from a function `Open` static as two classes available; `defaultSize` is the size of the first opening. Call if you change the order `AllowReorder(movable, reordered)` before `Show`, the list appears completely, without a search box (can't drag while searching): , the line that `movable` allows, has a handle and can be dragged between lines like it; When released by , `reordered` receives those nodes in a new order, its job is to rearrange the children of the folder accordingly, then the lines slide. in place. Clicking without dragging is still a selection, it's just a selection when you release the mouse instead of when you click. Fix suborder of folders by Alternatively (like a selection to move the line to the end), call `MoveRows()` to make the lines slide from the old place to the new place. Call `PreselectOnOpen(data)` before `Show` to pre-color the item with `Data` with `data`; overwrite `StateKey` to remember separate tabs for each case. The interface is inside `SearchWindow.uss` next to script.

Names taken from objects may contain `<` marks that are misunderstood as rich text tags. Wrap that section in `<noparse>...</noparse>` to display exactly as the original.
