# Utility in the Editor

[← RiseOn.Core](../../README.md)

Namespace `RiseOn.Core.Editor`.

- [PrefabUtility](#prefabutility)
- [InspectorPropertyUtility](#inspectorpropertyutility)
- [RectFieldUtility](#rectfieldutility)
- [Recursive Foldout](#recursive-foldout)
- [InlineEditorImitator](#inlineeditorimitator)
- [Select value: ChoiceFieldUtility](#select-value-choicefieldutility)
- [Trang settings](#trang-settings)
  - [Single page frame](#one-page-frame)
  - [Attribute in data layer](#attribute-in-data-layer)
  - [Section](#section)
  - [SectionRows](#sectionrows)
  - [SectionTabs](#sectiontabs)
- [Paint in pixels: PixelUtility](#pixel-drawing-pixelutility)

## PrefabUtility

```csharp
using RiseOn.Core.Editor;
using UnityEngine;

public sealed class PrefabExample  {
    public static void Run(Component component) {
        var root = component.GetRootPrefab();             // null if not in a prefab
        if (component.TryGetRootPrefab(out var prefabRoot)) { /* ... */ }
    }
}
```

Returns the original GameObject of the prefab containing the object: the open prefab in the prefab stage, or prefab asset. If the object is in the scene, return `null`.

## InspectorPropertyUtility

```csharp
using RiseOn.Core.Editor;
using Sirenix.OdinInspector.Editor;

public sealed class ExpandExample  {
    public static void Open(InspectorProperty property) {
        property.SetExpandedRecursively(true);   // opens the property and all properties below
    }
}
```

Only change the state of properties. On the settings page, use it `Section.SetExpandedRecursively(property, true)`: this record always records the folded and opened state and item `Section.Foldout(property, ...)` are kept in the session, so the item has not been drawn yet. opens correctly.

## RectFieldUtility

Draws the value of a `InspectorProperty` on a line, in the given rect, not in layout, for the drawer to automatically divide lines so that the parts must line up to each pixel.

```csharp
using RiseOn.Core.Editor;
using Sirenix.OdinInspector.Editor;
using UnityEngine;

public sealed class SplitExample  {
    public static void Draw(Rect valueRect, InspectorProperty easeProperty, InspectorProperty curveProperty) {
        RectFieldUtility.Split(valueRect, out var left, out var right);   // splits the value column in half
        RectFieldUtility.Draw(easeProperty, left);
        RectFieldUtility.Draw(curveProperty, right);
    }
}
```

- `Draw` draws in Unity's scope property, so there is an override mark of the prefab; corrected value ghi qua Odin, yes Undo.
- Enum drawn with [`ChoiceFieldUtility`](#select-value-choicefieldutility).
- `CanDraw(type)` indicates whether the type is drawable: number, `bool`, `string`, enum, vector, `Color`, `AnimationCurve`, `Gradient`, `UnityEngine.Object`.
- `Split` leaves a gap between the two halves to mark the override of the prefab, so the lines divide straight tied together.

## Recursive foldout

Alt+clicking any foldout in Odin's Inspector opens or folds the branch below, like Unity Inspector and Hierarchy. `RecursiveFoldoutDrawer` covers all properties: see status The opened/folded state of the property just changed while holding Alt will set the same state for all properties child, via `Section.SetExpandedRecursively`. Foldout of Odin, of lists and items `Section.Foldout(property, ...)` are fine but the drawer doesn't have to do anything.

Drawer automatically draws a foldout for a child property, not its own property (like the provider line on the Ads page), then Alt+click down:

```csharp
using RiseOn.Core.Editor;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;

public sealed class FoldoutExample  {
    public static void Draw(Rect rect, InspectorProperty child, GUIContent title) {
        var expanded = EditorGUI.Foldout(rect, child.State.Expanded, title, true);
        if (expanded != child.State.Expanded && Event.current.alt) Section.SetExpandedRecursively(child, expanded);
        child.State.Expanded = expanded;
    }
}
```

## InlineEditorImitator

For Odin drawer writers: draw editor nested like `[InlineEditor]` for a `UnityEngine.Object` is inside the wrapper style, where Odin cannot draw it itself.

```csharp
using System;
using RiseOn.Core.Editor;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using UnityEngine;

[Serializable] public struct Ref<T> where T : UnityEngine.Object { public T value; }

public sealed class RefDrawer<TValue> : OdinValueDrawer<Ref<TValue>>, IDisposable where TValue : UnityEngine.Object {
    private InlineEditorImitator inline;

    protected override void Initialize() {
        inline = new InlineEditorImitator(
            isGameObjectType: typeof(TValue) == typeof(GameObject),
            extractUnderlyingObject: wrapper => ((Ref<TValue>)wrapper).value);
    }

    protected override void DrawPropertyLayout(GUIContent label) {
        var attr = Property.GetAttribute<InlineEditorAttribute>();
        inline.DrawLayout(Property, ValueEntry, attr, label, (rect, lbl) => CallNextDrawer(lbl));
    }

    public void Dispose() => inline.Dispose();   // destroys the created editors
}
```

Respect options of `InlineEditorAttribute` (`ObjectFieldMode`, preview, ...). `drawBaseFieldAction` draws the object selection box in the area `rect` is inserted.

## Select value: ChoiceFieldUtility

Every enum cell, and every `[ValueDropdown]` cell of a value, in the Editor opens the same selection window, drop-down `ChoiceSearchWindow`, which replaces the Unity system menu and Odin checkbox:

- `ChoiceEnumDrawer` for all enums Odin draws, `[DrawerPriority(0, 0, 0.9995)]`: right on the enum drawer Odin's (0.999), below every other drawer. Attribute draws its own enum (`[EnumToggleButtons]`, `[EnumPaging]`) and drawer written to a specific enum (default priority 1) still draw the way they do.
- `ValueDropdownChoiceDrawer` for Odin's `[ValueDropdown]` on a value, any type, `[DrawerPriority(0, 0, 2003)]`, right in the Odin drawer: list of attributes (values The regular or the named `ValueDropdownItem`) opens in the selection window. `[ValueDropdown]` is still on the list is from Odin, because there it selects multiple elements to add to the list.
- `ChoiceEnumPropertyDrawer` for every enum Unity draws: Inspector without Odin, `EditorGUILayout.PropertyField`, element of array and `List`.

From `SearchFrom` (11) selection or higher, the window has a search box. Enum `[Flags]` opens the toggle list each flag, the window stays open. Multiple objects selected at the same time with different values ​​will display `—`. Name is now `[InspectorName]` if present, otherwise the enum name is case-separated.

The writer of the drawer or settings page hand-draws an enum cell and calls it:

```csharp
using RiseOn.Core.Editor;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;

public sealed class EnumExample  {
    public static void Draw(SerializedObject serialized, Rect rect, InspectorProperty property, Color current) {
        ChoiceFieldUtility.Enum(new GUIContent("Region"), serialized.FindProperty("region"));  // SerializedProperty, layout
        ChoiceFieldUtility.Enum(rect, property);                                              // Odin property, in rect
        ChoiceFieldUtility.Enum(new GUIContent("Space"), PlayerSettings.colorSpace, space => PlayerSettings.colorSpace = space);
    }
}
```

List of values with names other than enum (like sorting layer by id) is called `ChoiceFieldUtility.Value(label, choices, current, onPicked)`, or receipt `rect`; `choices` is pairs `(name, value)`, if the value is not in the list, the cell displays itself.

`SerializedProperty` drawn over `ChoiceEnumPropertyDrawer`, should have `[Flags]`, `—` and marks override of prefab. The selected value comes after the page has finished drawing, so you receive the callback (`Enum<T>`, `Enum(Rect, Enum, Action<Enum>)`) write value in callback: read again `SerializedObject` then write, as the parameter type box on the Remote Config page. Value receipt and version `InspectorProperty` has `search: true/false` to capture or remove the search box.

## Trang settings

For writers of the Project Settings page or inspector of a pack. Every page of the packs RiseOn (Ads, Analytics, Consent, Firebase, Remote Config, IAP) and Outline2D inspector, Wipe2D, Transition draw with the parts below, so they are aligned and identical to each part. pixels. To write a new page, follow the frame at [One page frame](#one-page-frame).

### One-page frame

Asset settings is in Resources, asset drawing page via Odin tree: fields carry attributes (`[SectionGroup]`, `[SectionList]`, `[LabelText]`, `[Tooltip]`), the page only draws the message box at the top and non-field part.

```csharp
using RiseOn.Core.Editor;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;

public sealed class MySettings : ScriptableObject {
    public const string ResourceName = "MySettings";
}

internal static class MySettingsProvider {
    internal const string PagePath = "Project/RiseOn/MyPack";

    private static readonly SettingsTree tree = new();

    [SettingsProvider]
    private static SettingsProvider Create() =>
        new(PagePath, SettingsScope.Project) {
            guiHandler = _ => {
                using var page = SettingsPage.Begin();
                var settings = SettingsAssetUtility.Find<MySettings>(MySettings.ResourceName);
                if (settings == null) {
                    if (GUILayout.Button("Create MyPack settings")) {
                        const string folder = "Assets/RiseOn/MyPack/Resources";
                        System.IO.Directory.CreateDirectory(folder);
                        AssetDatabase.Refresh();
                        settings = ScriptableObject.CreateInstance<MySettings>();
                        AssetDatabase.CreateAsset(settings, folder + "/" + MySettings.ResourceName + ".asset");
                    }
                    return;
                }

                tree.Draw(settings);
            }
          , deactivateHandler = tree.Dispose
        };
}

[CustomEditor(typeof(MySettings))]
internal sealed class MySettingsInspector : SettingsAssetInspector {
    protected override string PagePath => MySettingsProvider.PagePath;
}
```

Dev creates settings at `Assets/RiseOn/<Pack>/Resources/<name>.asset` by manipulating Create an explicit package as an example. Dev uses `SettingsAssetUtility.Find` and `OutsideResources` to find/check existing assets; dev note `DefaultPath`, `LoadOrCreate` and `MoveToResources` use the common folder `Assets/RiseOn/Resources`, which does not mean pack name and does not automatically convert old assets to pack structure.

Dev uses `SettingsTree.Draw(asset)` or pair `Begin(asset)`/`End()` to receive labels Long Odin has ellipsis according to column width and indentation level. Dev holds `[LabelText]` Dynamic and `[Tooltip]`: tooltip receives full name on first line, original description below. Dev uses `[ValueDropdown]` to receive and process labels; Inspector usually keeps original field label and tooltip. Dev wraps its own Odin tree in `SettingsPage.Begin()` to receive the same processing; style. style Shared Unity is not changed. Dev uses `Section` to get the same shortening method above regular bar, foldout bar and checkbox bar. Dev draws private labels for use `GUI.Label(rect, new GUIContent(fullName, fullName + "\n" + explanation), Section.CutLabel)`; dev measures text width with `EditorStyles.label`, because `CutLabel.CalcSize` only returns padding.

Dev keeps one `SettingsTree` for each site and attaches `Dispose` to `deactivateHandler`, as the example above. Separate control pages between fields use the pair `Begin(asset)` / `End()`; Read the member of the pack itself with `nameof`.

Dev manually edits out-of-tree assets calling `DeferredSave.Request(asset)` so that burning can wait when the user stops typing and closes the drop-down. Page to find frequently used assets `AssetFindUtility.Paths(filter)` to avoid rescanning the AssetDatabase every time you draw.

Field on the page gets a short label equal to `[LabelText]` when the field name is cut and kept by the label column `[Tooltip]` as explanation. Number limit using Odin's `[MinValue]`: Unity's `[Min]` causes Odin to give the field to Unity's drawer, the field loses its short label and the column is out of place.

### Attribute in data layer

The attributes in `RiseOn.Core` (runtime, Editor only) place the page item directly above the field:

Dev uses `Toggle` when needing to fill in settings before enabling features; item remains open and fixes when cell is off. Dev only adds `ToggleShuts` if the setting is meaningless when disabled: disable box closes entire item. The member name in the attribute uses `nameof`.

```csharp
using RiseOn.Core;
using UnityEngine;

public sealed class SectionExample : MonoBehaviour {
    [SectionGroup("Shadow", Toggle = nameof(shadowEnabled))]
    [SerializeField] private bool shadowEnabled;
    [SectionGroup("Shadow")]
    [SerializeField] private Vector2 shadowOffset;

    // The item is completely closed when the box is not ticked.
    [SectionGroup("Glow", Toggle = nameof(glowEnabled), ToggleShuts = true)]
    [SerializeField] private bool glowEnabled;
    [SectionGroup("Glow")]
    [SerializeField] private float glowSize;
}
```

Dev draws the list of a wrapper using `Drop` to convert objects into wrappers and `Pick` to select by wrapped object type. Odin expression runs on object containing list; method receives the dragged object via parameter `obj`.

Dev drawing a list instead of the object containing it can put a name and a value on the bar equals `TitleField` / `BarField`. The drawer then only draws the property list, leaving the members is already on the bar and does not appear as a separate line. Use `New` when element requires a unique value when added, for example a unique product code.

The list of an enum is a collection: + only include values that do not already exist in the list, the line holds its value, and displays the names and values in the order of the enum, without dragging or swapping.

List of type `UnityEngine.Object`, or list with `Drop`, receiving objects pulled from Project or Hierarchy:

- Drop at the handle, at ×, in the gap between two lines or below the last line, the object will be inserted in that place. While dragging, the lines drift out to open a box with the object's name. Dragging multiple objects will only open one box.
- Dropping on the title bar will add the object to the bottom of the list; While dragging, the entire item lights up.
- Drop on the content of a line, that place is the field in the line: object cell under the cursor receives, as the object cell changes its value; If there is no box to accept it, drop it and do nothing.
- List of a component type that accepts a game object: list takes the first component of its type.
- Asset only receives assets; Objects in the scene receive objects in the scene.

List of a type `UnityEngine.Object`, or list with `Pick` and `Drop`, opens the object selection window (window of the `SerObject`) when pressing +, like Odin's list object; The selected object is added to the end, select None then adds an empty line (if the list has `New`, add element `New`).

```csharp
using System;
using System.Collections.Generic;
using RiseOn.Core;
using UnityEngine;

public sealed class Catalog : MonoBehaviour {
    [Serializable] private sealed class Entry { public string product; }

    [SerializeField, SectionList(Item = "product", Foldable = true, New = nameof(NewEntry))]
    [Tooltip("Ids as in the Play Console.")]
    private List<Entry> products = new();

    private static Entry NewEntry() => new();
}
```

### Section

An entry drawn with code, for a part of the page that is not a field (config file, local account) or item has its own button on the bar: title bar, border `Radius` (3, equal to Unity's field angle) around bar and content, Odin's group color. The entries are separated by the space between the two fields.

```csharp
using System.Collections.Generic;
using RiseOn.Core.Editor;
using Sirenix.OdinInspector;
using UnityEditor;

public sealed class Page  {
    private readonly SectionRows rows = new();
    private readonly List<string> items = new();
    private string prompt;

    private void Draw() {
        // Always open item, with a button at the right end of the bar.
        using (var section = new Section("Items", "What the game sells.", buttons: 1, padded: false)) {
            if (section.Button(0, SdfIconType.Plus, "Add an item")) items.Add("");
            rows.Draw(items.Count, i => EditorGUILayout.LabelField(items[i]), remove: items.RemoveAt);
        }

        // Folded item, folded the first time in a session.
        using (var section = Section.Foldout("MyPack.Testing", "Testing", open: false)) {
            if (section.Open) EditorGUILayout.LabelField("Testing");
        }

        // A value on the bar, in the value column of the page.
        using (var section = Section.Foldout("MyPack.Prompt", "Prompt", barValue: true)) {
            prompt = EditorGUI.TextField(section.BarValue, prompt);
            if (section.Open) EditorGUILayout.LabelField("Translations");
        }
    }
}
```

Draw everything on the bar (button, `BarValue`) first, then read `section.Open`: first read begins the content part, which fades and cuts when folded open. Draw the bar then the value on the bar disappears while folding and opening.

To draw an Odin property, use `Section.Foldout(property, ...)`: folded state belongs to the property itself, so Alt+click on the outer section to open this section. Call `Section.Restore(property)` in the drawer's `Initialize` leaves the item open as it left the page. Parameter `toggle` draws a `bool` as a tick box on the bar, like the `Toggle` option of `[SectionGroup]`; `toggleShuts` completely closes the item when the cell is turned off, like `ToggleShuts`.

Item shared element:

- `Section.IconButton(rect, icon, tooltip)` is an icon button of size `IconSize` (12), color of label, lights up under the mouse, the icon is located between `rect` to each pixel at all screen ratios. All icon buttons of pages drawn with it; Buttons with text (like the edit button in a notification box) are regular Unity buttons.
- `Section.Icon(rect, icon, lit)` draws icon like `IconButton` without button, for icon only for looks or pulls, like a line handle.
- `Section.CutLabel` is a one-line label style, narrower than the text, cut with "..." like a label. Unity: let the text on the line be set automatically, because `GUI.Label` does not include a style, the line breaks and overflows. line. Its `CalcSize` indicates padding; Measure letters with `EditorStyles.label`.
- `Section.TextField(rect, text, icon, tooltip, shown, out clicked)` is a crossword with an icon button is located at the right end of the cell, like the delete button of the search box: for working on the text of the cell, such as returning the default text determined (tracking question of the Consent page). The button appears as `shown`, the text leaves room for it; mouse on button is arrow; Press the button and the box stops typing and `clicked` is `true`.

Dev sets separate control on line using `RowContent`, `RowButton` and `RowHandle` to the same grid as the item's control; Avoid copying the dimensions of `Section` into the drawer. Dev draws the folding part himself under the line and always pairs `BeginFade` with `EndFade`, even when the body is not drawn in that frame.

The height requested from the layout is always an integer number, like Unity's control: Unity's layout is set every element is in integer point, so odd height makes the distance between items at 1, sometimes 2, sometimes 3 points. Aligning to pixels is only done when drawing (`PixelUtility`).

#### Editable item titles

When the name, key or symbol belongs to the item, the input itself is the title. Place it immediately after the fold arrow. Keep it editable while collapsed. Do not repeat the title as a Name or Key field in the body. Keep titles derived from another owner read-only. An independent display name or locale code has its own meaning and stays separate.

Use `Section.Foldout(property, ..., titleField: ...)` for an Odin property. For a manually drawn item, use `Section.NamedFoldout` with a persistent identity that survives renaming and reordering. Pass a committed non-null edit through the owner's normal validation, Undo and save path. Use `suffix` for read-only context, such as a language tag. Use `showArrow: false` for an item with no details. Keep the parent list's add and drop controls available even when empty.

Within `SectionRows`, set `marksFirstRow: true` so the drag handle and remove button keep their space. Use `Section.EditableTitle` only when the row already manages its own layout and fold state. Test editing while collapsed, Return, focus loss, Undo, reordering and narrow layouts.

### SectionRows

Lines of a list in section `padded: false`, for code-drawn list (list field, use `[SectionList]`, it is drawn with `SectionRows`). Alternating stripes like the list of Odin, does not light up under mouse; Items within a line keep their own background, the line's stripe leaves it alone. `Shaded = false` removes stripes, for lines where each line is a separate item. `isSelected` fills the selected line with Unity's selected line color; `select` accepts the click and controls it in the line is not received, with modifier keys (Ctrl, Cmd, Shift), allowing the caller to keep multiple line selections. Empty list showing a suggested sentence. The replaceable line has a handle at the left end, the erasable line has × at the right end; two squares are equal, symmetrical across the middle of the bar, across the first line of the element. Pull the handle and the element follows mouse, other elements slide to open where it will fall. The list has `takes` and `drop` open such a place for objects to drag in from outside, unless the cursor is over the content of an element: that place is for the field in the element.

```csharp
using System.Collections.Generic;
using RiseOn.Core.Editor;
using RiseOn.Core.Editor.SearchWindow;
using UnityEditor;

public sealed class Rows  {
    private readonly SectionRows rows = new();
    private readonly List<string> items = new();

    private void Draw() {
        var choices = new[] { new SearchChoice<string>("English", "en"), new SearchChoice<string>("Vietnamese", "vi") };
        using var section = new Section("Parameters", buttons: 1, padded: false);
        SectionRows.AddButton(section, 0, "language", choices, choice => items.Add(choice));
        rows.Draw(items.Count, i => EditorGUILayout.LabelField(items[i]), "None",
            move: (from, to) => (items[from], items[to]) = (items[to], items[from]),
            remove: items.RemoveAt, removeTooltip: "Remove the language");
    }
}
```

If the drag ends in another view, this view will not receive any more drag events. `SectionRows.HasDragEnded(type)` indicates that the event being processed indicates that the drag is completed (mouse moves, click, release, leave the window, or once draw when there is no object to drag): any area that automatically lights up the object when pulled in, use it to turn it off.

Swap and delete run after the list is finished drawing, so elements don't change midway. Every listing The drawing needs a separate `SectionRows`, because it holds the drag over events. Click to add

`SectionRows.AddButton(section, slot, what, choices, add)` places a + button on the header when `choices` is `null`; if `choices` is supplied, open the selection window (there is a search box when there are more than 12 options); out of options When selecting , the button is dimmed, the tooltip says all `what` are already in the list.

### SectionTabs

Horizontal tab in a section `padded: false`, such as the platform tab on the Player page: the currently selected tab is the same background color with other items and tabs is darker. Changing tabs causes the page to slide horizontally and the height gradually changes.

```csharp
using RiseOn.Core.Editor;
using UnityEditor;

public sealed class Tabs  {
    private SectionTabs tabs;

    private void Draw() {
        tabs ??= new SectionTabs(new[] { "Editor", "Android", "iOS" }, 0);
        tabs.Draw(page => EditorGUILayout.LabelField("Page " + page));
    }
}
```

## Pixel drawing: PixelUtility

- `PixelUtility.Snap(rect)` places the edge of the rect on the screen's pixel grid, so the two rects are adjacent neither opens nor overlaps a pixel at 125%, 150%; `PixelUtility.Pixel` is a pixel in points, thickness of thin line.

## Alt+click for SessionState item

Dev draws self-managed foldouts using `Section.Foldout(..., onFold: (open, alt) => { ... })`. Callback runs when the bar changes state; `alt` tells dev to transmit `open` to all children, including its own PropertyTree. Items without children do not need a callback. Foldout received `InspectorProperty` continues to use Odin's status and global drawer.

## Refactor enum is generated

Dev calls `CodeRename.Preview(typeof(T), renames)` before regenerating T, display `plan.Paths`, then provide a separate Refactor node called `CodeRename.Apply(plan)`. Helper only records scripts in Assets and embedded packages; string, regular comment and another model with the same name remains unchanged. Preview the identity of the Roslyn symbol on all names, includes `using static`, alias, generic/nested, `nameof`, argument of attribute and XML `cref`. Alias ​​keeps its own name; The reference to the target member of the alias remains unchanged. Dev choosing an enum nested in a closed generic type will change members on every construction of the same enum definition. Dev changes source after preview and must get new preview. Language unification helper scene Editor, Player and script removed from current assembly; any combination of conditions in the file has a maximum of 10 symbols that are checked. Preview refuses binding and does not resolve. Compiler/tool ​​error reported to caller, not replaced by regex.

Dev calls Preview and sees a progress bar with a Cancel button in the Editor. Cancel end and revoke process before reporting `OperationCanceledException`; Preview does not record project script. Batchmode does not open the progress bar. Compiler and scanner continue runs for unlimited total time while CPU time or stdout/stderr is incremented; scanner generates output at the point where the assembly, context, and script are actually processed.

Dev calls Preview to handle `TimeoutException` when the process does not have both CPU and output progresses over 300 seconds. The message states the PID, time and final output. If not cannot terminate the process, `InvalidOperationException.InnerException` contains the original error. The process exits at the checking boundary and returns the actual exit code and output.

The maintainer considers 300 seconds to be an inactivity detection policy, not confirms that every deadlock is recognized: infinite CPU spinning requires human uses Cancel. This number is four times the 72.15 second cold-read sample measured on December 7, 2026. (288.6 seconds, rounded up to 300), so that a slow paging/I/O is not immediately considered a hangs. Each CPU signal or output refreshes the entire silence. This is the choice chooses techniques based on the project's measurements, not timeouts specified by Unity. API [CPU time](https://learn.microsoft.com/dotnet/api/system.diagnostics.process.totalprocessortime), [Refresh](https://learn.microsoft.com/dotnet/api/system.diagnostics.process.refresh), [drain output after exit](https://learn.microsoft.com/dotnet/api/system.diagnostics.process.waitforexit) and [Cancel by Editor](https://docs.unity3d.com/6000.7/Documentation/ScriptReference/EditorUtility.DisplayCancelableProgressBar.html) is used directly.


Dev uses `plan.Renames` to compare catalogs before Refactor. `Apply(plan)` checks bytes and full Assets/embedded script set, restores recorded files if errors occur. Dev needs to reverse the pending refactor through reload calling `Apply(plan, inversePath)`, then `Revert(inversePath, reverseRenames)` or `Accept(inversePath)` after successfully applying the catalog. Inverse rejects any scripts changed after refactoring.


| Error when tool writer refactors | CodeRename behavior |
|---|---|
| Binding not resolved, identity conflict between branches or more than 10 conditional symbols in file | Preview error, source not recorded |
| Script or any bytes changed after Preview | Apply preview stale before writing |
| Target read-only | Apply reports IOException before writing |
| Write source or save inverse failed | Apply restores bytes and reports AggregateException; recovery error with path |
| Inverse wrong rename pairs or changed script | Revert reject before writing; inverse also lets the tool writer handle |

The maintainer uses a compiler runner at `CodeRename~/Rename.cs` for every pack. The Runner only builds semantic compilation if the metadata indicates that the input contains or references the correct target assembly (not guessing by the DLL file name). Files with the same define set share the same compilation; metadata and source content are read together in one Preview. These optimizations keep the symbol/alias/generic/cref check and the conditional branch union; they do not replace semantics with string substitution.


Dev refactor key with the same overload group name in `nameof` receive analysis of all candidates: fix only when all candidates are target members, keep unchanged when all candidates are unrelated, and refuse mixed groups or different bindings between conditional branches. Unresolved or ambiguous bindings still block Preview.


Scanner maintainer uses `AssemblyMetadata.CreateFromFile(...).GetReference(...)` to share metadata by file during each run. Roslyn keeps file-based metadata instead of copying the entire PE (IL/resources) of each DLL; The process finishes first when Preview returns, the file lock is released before the dev applies the refactor. See [source code Roslyn](https://github.com/dotnet/roslyn/blob/main/src/Compilers/Core/Portable/MetadataReference/MetadataReference.cs).

Maintainers run tests on new projects in two batchmode steps with separate timeouts: import/compile with `-batchmode -nographics -quit`, save log and exit code; after Successful preparation steps to run EditMode or PlayMode suite for full duration of the suite. The test needs graphics to run through HiddenDesk with `-force-d3d11`. Every hold separate receipt; A broken turn or no completed XML should be investigated first accepted.
