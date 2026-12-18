# Utils trong Editor

[← RiseOn.Core](../../README.md)

Namespace `RiseOn.Core.Editor`.

- [PrefabUtils](#prefabutils)
- [InspectorPropertyUtils](#inspectorpropertyutils)
- [RectFieldUtils](#rectfieldutils)
- [Recursive Foldout]
- [InlineEditorImitator](#inlineeditorimitator)
- [Select value: ChoiceFieldUtils](#select-value-choicefieldutils)
- [Trang settings](#trang-settings)
  - [One-page frame](#one-page-frame)
  - [Attribute in data layer]
  - [Section](#section)
  - [SectionRows](#sectionrows)
  - [SectionTabs](#sectiontabs)
- [Draw by pixel: PixelUtils]

## PrefabUtils

```csharp
var root = component.GetRootPrefab();             // null if not in prefab
if (component.TryGetRootPrefab(out var prefabRoot)) { /* ... */ }
```

Returns the original GameObject of the prefab containing the object: prefab currently open in the prefab stage,
or prefab assets. If the object is in the scene, return `null`.

## InspectorPropertyUtils

```csharp
property.SetExpandedRecursively(true);   // open the property and all properties below
```

Only change the state of the properties. On the settings page, use it
`Section.SetExpandedRecursively(property, true)`: this record always records the folded and opened state
item `Section.Foldout(property, ...)` is kept in the session, so the item has not been drawn at all
open correctly.

## RectFieldUtils

Plot the value of a `InspectorProperty` on a line, within the given rect, not according to it
layout, for the drawer to divide itself so that the parts must line up to each pixel.

```csharp
RectFieldUtils.Split(valueRect, out var left, out var right);   // divide the value column into two halves
RectFieldUtils.Draw(easeProperty, left);
RectFieldUtils.Draw(curveProperty, right);
```

- `Draw` draws in Unity's scope property, so it has the prefab override mark; corrected value
  ghi qua Odin, có Undo.
- Enum drawn with [ `ChoiceFieldUtils` ](#select-value-choicefieldutils).
- `CanDraw(type)` indicates whether the type is drawable: number, `bool` , `string` , enum, vector, `Color` ,
  `AnimationCurve`, `Gradient`, `UnityEngine.Object`.
- `Split` leaves a gap between the two halves to mark the override of the prefab, so the lines divide straight
  tied together.

## Recursive foldout

Alt+clicking any foldout in Odin's Inspector will open or fold the entire branch below, like
Unity's Inspector and Hierarchy.  `RecursiveFoldoutDrawer` covers all properties: see status
The opened/folded state of the property just changed while holding Alt will set the same state for all properties
con, via `Section.SetExpandedRecursively` . Foldout of Odin, of lists and items
`Section.Foldout(property, ...)` is fine but the drawer doesn't have to do anything.

Drawer itself draws a foldout for a child property, not its own property (like the provider
on the Ads page), then Alt+click down:

```csharp
var expanded = EditorGUI.Foldout(rect, child.State.Expanded, title, true);
if (expanded != child.State.Expanded && Event.current.alt) Section.SetExpandedRecursively(child, expanded);
child.State.Expanded = expanded;
```

## InlineEditorImitator

For Odin drawer writers: draw a nested editor like `[InlineEditor]` for one
`UnityEngine.Object` is inside the wrapper style, where Odin cannot draw it itself.

```csharp
private InlineEditorImitator inline;

protected override void Initialize() {
    inline = new InlineEditorImitator(
        isGameObjectType: typeof(TValue) == typeof(GameObject),
        extractUnderlyingObject: wrapper => ((Ref<TValue>)wrapper).value);
}

protected override void DrawPropertyLayout(GUIContent label) {
    var attr = Property.GetAttribute<InlineEditorAttribute>();
    inline.DrawLayout(Property, ValueEntry, attr, label, (rect, lbl) => DrawObjectField(rect, lbl));
}

public void Dispose() => inline.Dispose();   // destroy created editors
```

Respect the options of `InlineEditorAttribute` ( `ObjectFieldMode` , preview,
...).  `drawBaseFieldAction` draws the object selection box in the area `rect` is inserted.

## Select value: ChoiceFieldUtils

Every enum cell, and every `[ValueDropdown]` cell of a value, in the Editor opens the same selection window,
drop-down `ChoiceSearchWindow` , which replaces Unity's system menu and Odin's checkbox:

- `ChoiceEnumDrawer` for all enums Odin draws, `[DrawerPriority(0, 0, 0.9995)]` : right on the enum drawer
  of Odin (0.999), below every other drawer. Attribute draws its own enum ( `[EnumToggleButtons]` ,
  `[EnumPaging]` ) and drawers written to a specific enum (default priority 1) still draw the way they do.
- Odin's `ValueDropdownChoiceDrawer` for `[ValueDropdown]` on a value, any type,
  `[DrawerPriority(0, 0, 2003)]` , right on the Odin drawer: list of attributes (value
  usually named `ValueDropdownItem`) opens in the selection window.  `[ValueDropdown]` is still on the list
  is from Odin, because there it selects many elements to add to the list.
- `ChoiceEnumPropertyDrawer` for every enum Unity draws: Inspector without Odin,
  `EditorGUILayout.PropertyField` , element of the array, and `List` .

From selection `SearchFrom` (11) upwards, the window has a search box. Enum `[Flags]` opens the toggles list
each flag, the window remains open. Multiple objects selected at the same time with different values ​​will display `—`. Name
is currently `[InspectorName]` if present, otherwise the enum name is case-separated.

The writer of the drawer or settings page hand-draws an enum cell and calls it:

```csharp
ChoiceFieldUtils.Enum(new GUIContent("Region"), serialized.FindProperty("region"));    // SerializedProperty, theo layout
ChoiceFieldUtils.Enum(rect, property);                                                // Odin's InspectorProperty, in rect
ChoiceFieldUtils.Enum(new GUIContent("Access"), FirebaseAccess.Mode, mode => FirebaseAccess.Mode = mode);
```

A list of values ​​with a name other than an enum (like sorting layer by id) is called
`ChoiceFieldUtils.Value(label, choices, current, onPicked)` , or receipt `rect` ;  `choices` is
This document records the current behavior and integration contract.

The `SerializedProperty` version is drawn through `ChoiceEnumPropertyDrawer`, so it has all the `[Flags]`, `—` and markings.
override of prefab. The selected value comes after the page has finished drawing, so you receive the callback
( `Enum<T>` , `Enum(Rect, Enum, Action<Enum>)` ) write value in callback: read again
`SerializedObject` then write, as the parameter type box on the Remote Config page. Value receipt and
`InspectorProperty` version has `search: true/false` to capture or remove the search box.

## Trang settings

For writers of the Project Settings page or inspector of a pack. Every page of the packs
RiseOn (Ads, Analytics, Consent, Firebase, Remote Config, IAP) and Outline2D inspector,
Wipe2D, Transitions draws with the parts below, so they are aligned and identical to each other
pixels. When writing a new page, follow the frame in [One-page frame](#one-page frame).

### One-page frame

Asset settings are located in Resources, the asset drawing page through the Odin tree: fields carry attributes
( `[SectionGroup]` , `[SectionList]` , `[LabelText]` , `[Tooltip]` ), the page only draws the message box at the top
and the non-field part.

```csharp
internal static class MySettingsProvider {
    internal const string PagePath = "Project/RiseOn/MyPack";

    private static readonly SettingsTree tree = new();

    [SettingsProvider]
    private static SettingsProvider Create() =>
        new(PagePath, SettingsScope.Project) {
            guiHandler = _ => {
                using var page = SettingsPage.Begin();
                var settings = SettingsAssetUtils.Find<MySettings>(MySettings.ResourceName);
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

Dev creates settings at `Assets/RiseOn/<Pack>/Resources/<tên>.asset` by operation
Create an explicit package as an example. Dev uses `SettingsAssetUtils.Find` and
`OutsideResources` to find/check existing assets; dev note `DefaultPath` , `LoadOrCreate`
and `MoveToResources` use the common directory `Assets/RiseOn/Resources` , not deduced
pack name and do not automatically convert old assets to the pack structure.

Dev uses `SettingsTree.Draw(asset)` or pair `Begin(asset)` / `End()` to receive labels
Long odin has ellipsis according to column width and indentation level. Dev holds `[LabelText]`
dynamic and `[Tooltip]` : tooltip receives full name on the first line, original description below.
Dev uses `[ValueDropdown]` to receive and process labels; Inspector usually keeps
original label and tooltip of the field.
Dev wraps his own Odin tree in `SettingsPage.Begin()` to receive the same processing; style. style
Shared Unity is not changed. Dev uses `Section` to get the same shortening method above
regular bar, foldout bar and checkbox bar. Dev draws private labels for use
`GUI.Label(rect, new GUIContent(fullName, fullName + "\n" + explanation), Section.CutLabel)`;
dev measures the text width by `EditorStyles.label` , because `CutLabel.CalcSize` only returns padding.

Dev keeps one `SettingsTree` for each page and attaches `Dispose` to `deactivateHandler` ,
like the example above. Separate control pages between fields use the pair `Begin(asset)` /
`End()` ; Read the member of the pack itself with `nameof` .

Dev manually edits assets outside the call tree `DeferredSave.Request(asset)` so that burning can wait
when the user stops typing and closes the drop-down. Page to find frequently used assets
`AssetFindUtils.Paths(filter)` to avoid rescanning the AssetDatabase every time you draw.

The field on the page gets a short label equal to `[LabelText]` when the field name is cut and kept by the label column
`[Tooltip]` as explanation. Number limit using Odin's `[MinValue]`: Unity's `[Min]`
causes Odin to give the field to Unity's drawer, the field loses its short label and the column is misaligned.

### Attribute in the data layer

The attributes in `RiseOn.Core` (runtime, Editor only) place the page item right above the field:

Developers use `Toggle` when they need to fill in settings before enabling features; item remains open and
can be fixed when the cell is off. Dev only adds `ToggleShuts` if the setting is meaningless when disabled:
The shortcut box closes the entire item. The member name in the attribute uses `nameof` .

```csharp
[SectionGroup("Shadow", Toggle = nameof(shadowEnabled))]
[SerializeField] private bool shadowEnabled;
[SectionGroup("Shadow")]
[SerializeField] private Vector2 shadowOffset;

// The item is completely closed when the cell is not ticked.
[SectionGroup("Glow", Toggle = nameof(glowEnabled), ToggleShuts = true)]
[SerializeField] private bool glowEnabled;
[SectionGroup("Glow")]
[SerializeField] private float glowSize;
```

Dev draws list of a wrapper using `Drop` to convert object into wrapper and `Pick`
to select according to the type of wrapped object. Odin expression runs on object containing list;
method receives the dragged object via parameter `obj` .

The developer who draws the list instead of the object containing it can put a name and a value on the bar
by `TitleField` / `BarField` . The drawer then only draws the property list, leaving the members
already on the bar does not appear as a separate line. Use `New` when element
Needs unique value when adding, for example unique product code.

The list of an enum is a collection: + only includes list values ​​that do not already exist, the line holds its value and
Display names and values ​​in the order of the enum, do not drag or swap places.

List of type `UnityEngine.Object` , or list with `Drop` , receiving objects pulled from Project or
Hierarchy:

- Drop it at the handle, at ×, in the gap between two lines or below the last line, the object will be inserted in that place.
  While dragging, the lines drift out to open a box with the object's name. Dragging multiple objects will only open a box.
- Dropping onto the title bar will add the object to the bottom of the list; While dragging, the entire item lights up.
- Dropping onto the content of a line will place the field in the line: the object cell under the cursor
  receive, as the object cell replaces its value; If there is no box to accept it, drop it and do nothing.
- List of a component type receives the game object: list takes the first component of its type.
- Asset only receives assets; Objects in the scene receive objects in the scene.

List of a type `UnityEngine.Object` , or list with `Pick` and `Drop` , opens the object selection window (the cell's window).
`SerObject` ) when pressing +, like Odin's list object; The selected object is added to the end, select None then
add an empty line (if the list has `New`, add the element `New`).

```csharp
[SerializeField, SectionList(Item = "product", Foldable = true, New = "NewEntry")]
[Tooltip("Ids as in the Play Console.")]
private List<Entry> products = new();
```

### Section

An item drawn with code, for the part of the page that is not a field (config file, account on the computer).
item has its own button on the bar: title bar, border `Radius` (3, equal to Unity's field angle)
around bar and content, color according to Odin's group. The entries are separated by the space between the two fields.

```csharp
// The item is always open, a button at the right end of the bar.
using (var section = new Section("Items", "What the game sells.", buttons: 1, padded: false)) {
    if (section.Button(0, SdfIconType.Plus, "Add an item")) Add();
    rows.Draw(items.Count, DrawItem, remove: Remove);
}

// Item folded open, pre-folded for the first time in the session.
using (var section = Section.Foldout("MyPack.Testing", "Testing", open: false)) {
    if (section.Open) DrawTesting();
}

// A value located right above the bar, in the value column of the page.
using (var section = Section.Foldout("MyPack.Prompt", "Prompt", barValue: true)) {
    prompt = EditorGUI.TextField(section.BarValue, prompt);
    if (section.Open) DrawTranslations();
}
```

Draw everything on the bar (button, `BarValue` ) first, then read `section.Open` : first read begins
the content, which fades and cuts as it is folded open. Draw the bar then the value on the bar
disappears while folding.

In the drawing section for an Odin property, use `Section.Foldout(property, ...)`: folded and opened state
is of the property itself, so Alt+click on the outer item to open this item as well. Call
`Section.Restore(property)` in the drawer's `Initialize` leaves the item open as it left the page. Parameter
`toggle` draws a `bool` as a tick box on the bar, like the `Toggle` option of `[SectionGroup]` ;
`toggleShuts` completely closes the item when the cell is turned off, like `ToggleShuts` .

Shared elements of the item:

- `Section.IconButton(rect, icon, tooltip)` is an icon button of size `IconSize` (12), label color,
  lights up under the mouse, the icon is located between `rect` to each pixel at all screen ratios. All icon buttons of
  pages drawn with it; Buttons with text (like the edit button in a notification box) are regular Unity buttons.
- `Section.Icon(rect, icon, lit)` draws icons like `IconButton` without buttons, for icons only
  look or pull, like the handle of a line.
- `Section.CutLabel` is a one-line label style, narrower than the text, cut with "..." like a label
  Unity: let the text on the line be set automatically, because `GUI.Label` does not include a style, it will wrap and overflow
  current.  Its `CalcSize` indicates padding; Measure letters with `EditorStyles.label`.
- `Section.TextField(rect, text, icon, tooltip, shown, out clicked)` is a crossword with an icon button
  located at the right end of the cell, like the delete button of a search box: for working on the cell's text, such as returning the default text
  determination (tracking question of the Consent page). The button appears as `shown` , the text leaves room for it; mouse on
  button is an arrow; Press the button and the box stops typing and `clicked` is `true`.

Dev sets separate controls on lines using `RowContent` , `RowButton` and `RowHandle`
set the same grid as the item's control; Avoid copying the dimensions of `Section` into the drawer.
Dev drew the folding part himself under the line, always pairing `BeginFade` with `EndFade`, even when the body
cannot be drawn in that frame.

The height requested from the layout is always an integer number of points, as Unity's control: Unity's layout sets each
The element is at integer point, so the odd height causes the distance between items to be at 1, at 2, at 3 points.
Aligning to pixels is only done when drawing (`PixelUtils`).

### SectionRows

The lines of a list in entry `padded: false` , for the code-drawn list (list
field, use `[SectionList]` , it is drawn using `SectionRows` itself). Alternating stripes like the list of
Odin, does not light up under the mouse; Items within a line keep their own background, the line's stripe leaves it alone.
`Shaded = false` removes stripes, giving lines where each line is a separate item.
`isSelected` fills the selected line with Unity's selected line color;  `select` receives the click and controls
in the line not received, with modifier keys (Ctrl, Cmd, Shift), so that the caller can keep multiple line selections.
The empty list displays a suggested sentence. The replaceable line has a handle at the left end, the erasable line has × at the right end; two squares
equal, symmetrical across the middle of the bar, across the first line of the element. Pull the handle and the element follows
mouse, other elements slide to open where it will fall. The listing has `takes` and `drop` open
such a place for objects to be pulled in from the outside, unless the cursor is over the content of an element:
That place is the field in the element.

```csharp
private readonly SectionRows rows = new();

using (var section = new Section("Parameters", buttons: 1, padded: false)) {
    SectionRows.AddButton(section, 0, "language", choices, Add);
    rows.Draw(items.Count, i => DrawItem(i), "None", move: Move, remove: Remove, removeTooltip: "Remove the language");
}
```

If the drag ends in another view, this view will not receive any more drag events.
`SectionRows.HasDragEnded(type)` indicates that the event being processed indicates that the drag is completed (mouse moves,
click, release, leave the window, or once draw when there is no longer an object to drag): somewhere that automatically lights up the object
Pull it in and use it to turn it off.

Swap and delete run after the list is finished drawing, so elements don't change midway. Every listing
draw needs a separate `SectionRows`, because it holds the drag over events.

`SectionRows.AddButton(section, slot, what, choices, add)` là nút + trên thanh: `choices` là
Click to add `null`; If there is `choices`, open the selection window (there is a search box when there are more than 12 options); out of options
When selected, the button is dimmed, the tooltip says all `what` are already in the list.

### SectionTabs

Horizontal tabs in an item `padded: false` , such as the platform tab on the Player page: the currently selected tab
The background color of other items and tabs is darker. Changing tabs causes the page to slide horizontally and the height gradually changes.

```csharp
tabs ??= new SectionTabs(new[] { "Editor", "Android", "iOS" }, 0);
tabs.Draw(page => DrawPlatform(page));
```

## Drawing in pixels: PixelUtils

- `PixelUtils.Snap(rect)` places the edge of the rect on the screen's pixel grid, so the two rects are adjacent
  neither open nor overlap a pixel at 125%, 150%;  `PixelUtils.Pixel` is a pixel in points,
  thickness of thin lines.

## Alt+click for the SessionState item

Dev draws self-managed foldout using `Section.Foldout(..., onFold: (open, alt) => { ... })`.
Callback runs when the bar changes state;  `alt` tells the dev to transmit `open` to all children,
including private PropertyTree. Items without children do not need a callback. Foldout received
`InspectorProperty` continues to use Odin's status and global drawer.

## Refactor enum is generated

Dev calls `CodeRename.Preview(typeof(T), renames)` before regenerating T, shown
`plan.Paths` , then provide a separate Refactor node called `CodeRename.Apply(plan)` . Helper
only write scripts in Assets and embedded packages; string, regular comment and
Other types with the same name remain unchanged. Preview the identity of the Roslyn symbol on all names,
including `using static` , alias, generic/nested, `nameof` , attribute arguments and
XML `cref` . Alias ​​keeps its own name; The reference to the target member of the alias remains unchanged.
The developer chooses an enum nested within a closed generic type that will change the member on every construction
of the same enum definition. Dev changes source after preview and must get new preview. Language unification helper
Editor, Player and script scenes are removed from the current assembly; any combination of conditions
There are a maximum of 10 symbols in the file that are all checked. Preview refuses binding and does not resolve. Compiler/tool ​​error reported to caller, not replaced by regex.

Dev calls Preview and sees a progress bar with a Cancel button in the Editor. Cancel end and
revoke process before reporting `OperationCanceledException` ; Preview does not record
project scripts. Batchmode does not open the progress bar. Compiler and scanner continue
run for unlimited total time as long as CPU time or stdout/stderr increases;
scanner generates output at the point where the assembly, context, and script are actually processed.

Dev calls Preview to process `TimeoutException` when the process has neither CPU nor output
progresses over 300 seconds. The message states the PID, time and final output. If not
can terminate the process, `InvalidOperationException.InnerException` contains the original error.
The process exits at the checking boundary, returning the actual exit code and output.

The maintainer considers 300 seconds an inactivity detection policy, which it is not
confirms that every deadlock is recognized: infinite CPU spinning requires people
Use Cancel. This number is four times the 72.15 second cold-read sample measured on December 7, 2026.
(288.6 seconds, rounded up to 300), so that one slow paging/I/O is not immediately considered a
hang. Each CPU signal or output refreshes the entire silence. This is the choice
Choose techniques based on the project's measurements, not timeouts specified by Unity.
API [CPU time](https://learn.microsoft.com/dotnet/api/system.diagnostics.process.totalprocessortime),
[Refresh](https://learn.microsoft.com/dotnet/api/system.diagnostics.process.refresh),
[drain output sau exit](https://learn.microsoft.com/dotnet/api/system.diagnostics.process.waitforexit)
and [Cancel by Editor]( https://docs.unity3d.com/6000.0/Documentation/ScriptReference/EditorUtility.DisplayCancelableProgressBar.html )
used directly.


Dev uses `plan.Renames` to compare catalogs before Refactor.  `Apply(plan)` checks bytes and full Assets/embedded script set, restores recorded files if errors occur. Dev needs to reverse the pending refactor through reload calling `Apply(plan, inversePath)` , then `Revert(inversePath, reverseRenames)` or `Accept(inversePath)` after successfully applying the catalog. Inverse rejects any scripts changed after refactoring.


| Error when tool writer refactor | CodeRename | behavior
|---|---|
| Binding does not resolve, identity conflict between branches or more than 10 conditional symbols in file | Preview reports an error, source | is not recorded
| The script or any bytes changed after Preview | Apply says preview stale before recording |
| Target read-only | Apply reports IOException before writing |
| Record source or save inverse failed | Apply restores bytes and reports AggregateException; recovery error with path |
| Inverse wrong rename pairs or changed script | Revert refusal before recording; inverse also leaves it up to the tool writer to handle |

The maintainer uses a compiler runner at `CodeRename~/Rename.cs` for every pack. The Runner only builds semantic compilation if the metadata indicates that the input contains or references the correct target assembly (not guessing by the DLL file name). Files with the same define set share the same compilation; metadata and source content are read together in one Preview. These optimizations keep the symbol/alias/generic/cref check and the conditional branch union; they do not replace semantics with string substitution.


Dev refactors the key with the same overload group name in `nameof` to receive analysis of all candidates: fix only when all candidates are the same target member, keep unchanged when all candidates are unrelated, and refuse mixed groups or different bindings between conditional branches. Unresolved or ambiguous bindings still block Preview.


The scanner maintainer uses `AssemblyMetadata.CreateFromFile(...).GetReference(...)`
to share metadata by file during each run. Roslyn keeps file-based metadata
instead of copying the entire PE (IL/resources) of each DLL; The process finishes first
When Preview returns, the file lock is released before the developer applies the refactor.
See [Roslyn source code]( https://github.com/dotnet/roslyn/blob/main/src/Compilers/Core/Portable/MetadataReference/MetadataReference.cs ).

Maintainers run tests on new projects in two batchmode steps with their own timeouts:
import/compile with `-batchmode -nographics -quit` , save log and exit code; after
The first step is to successfully run the EditMode or PlayMode suite for the full duration
of suites. Test needs graphics to run through HiddenDesk with `-force-d3d11` . Every hold
separate receipt; A broken turn or no completed XML should be investigated first
acceptance.

