# Utility in the Editor

[← RiseOn.Core](../../README.md)

Namespace `RiseOn.Core.Editor`.

- [PrefabUtility](#prefabutility)
- [InspectorPropertyUtility](#inspectorpropertyutility)
- [RectFieldUtility](#rectfieldutility)
- [Recursive foldout](#recursive-foldout)
- [InlineEditorImitator](#inlineeditorimitator)
- [Select value: ChoiceFieldUtility](#select-value-choicefieldutility)
- [Settings pages](#settings-pages)
  - [One-page frame](#one-page-frame)
  - [Attributes on data fields](#attributes-on-data-fields)
  - [Section](#section)
  - [SectionRows](#sectionrows)
  - [SectionTabs](#sectiontabs)
- [Pixel drawing: PixelUtility](#pixel-drawing-pixelutility)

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

Returns the root GameObject of the prefab that contains the object: the prefab open in the prefab stage, or the prefab asset. For an object in a scene, it returns `null`.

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

This changes only the state of the properties. On a settings page, use `Section.SetExpandedRecursively(property, true)` instead. It also records the fold state that `Section.Foldout(property, ...)` keeps for the session, so a section that has not been drawn yet opens correctly too.

## RectFieldUtility

Draws the value of an `InspectorProperty` on one line, in a rect you give rather than one the layout picks. Use it in a drawer that splits rows by hand and needs the parts to line up to the pixel.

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

- `Draw` draws inside Unity's property scope, so the prefab override mark shows. The edited value is written through Odin, with Undo.
- Enums are drawn with [`ChoiceFieldUtility`](#select-value-choicefieldutility).
- `CanDraw(type)` tells you whether a type can be drawn: numbers, `bool`, `string`, enums, vectors, `Color`, `AnimationCurve`, `Gradient` and `UnityEngine.Object`.
- `Split` leaves a gap between the two halves for the prefab override mark, so rows split this way line up with each other.

## Recursive foldout

Alt+click any foldout in an Odin Inspector to open or close everything under it, as in Unity's Inspector and Hierarchy. `RecursiveFoldoutDrawer` wraps every property. When the fold state of a property changes while Alt is held, it gives every child property the same state through `Section.SetExpandedRecursively`. Odin's foldouts, lists and `Section.Foldout(property, ...)` sections all work without any code in your drawer.

A drawer that draws its own foldout for a child property, not for its own property (such as a provider row on the Ads page), has to pass Alt+click down itself:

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

For Odin drawer authors: it draws a nested editor like `[InlineEditor]` for a `UnityEngine.Object` held inside a wrapper type, which Odin cannot draw by itself.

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

It follows the options of `InlineEditorAttribute` (`ObjectFieldMode`, preview and so on). `drawBaseFieldAction` draws the object field in the `rect` it receives.

## Select value: ChoiceFieldUtility

In the Editor, every enum field and every `[ValueDropdown]` field that holds one value opens the same drop-down selection window, `ChoiceSearchWindow`. It replaces Unity's system menu and Odin's selector:

- `ChoiceEnumDrawer` handles every enum Odin draws. It has `[DrawerPriority(0, 0, 0.9995)]`: just above Odin's enum drawer (0.999) and below all other drawers. Attributes that draw enums their own way (`[EnumToggleButtons]`, `[EnumPaging]`) and drawers written for one specific enum (default priority 1) keep drawing their way.
- `ValueDropdownChoiceDrawer` handles Odin's `[ValueDropdown]` on a single value of any type. It has `[DrawerPriority(0, 0, 2003)]`, just above Odin's drawer: the attribute's list (plain values or named `ValueDropdownItem`s) opens in the selection window. `[ValueDropdown]` on a list is still drawn by Odin, because there it picks several items to add.
- `ChoiceEnumPropertyDrawer` handles every enum Unity draws: Inspectors without Odin, `EditorGUILayout.PropertyField`, and elements of arrays and `List`s.

With `SearchFrom` (11) or more choices, the window has a search box. A `[Flags]` enum opens a list of toggles, one per flag, and the window stays open. When several selected objects have different values, the field shows `—`. A value shows its `[InspectorName]` if it has one, otherwise the enum name split into words.

To draw an enum field by hand in a drawer or settings page:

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

For a list of named values that is not an enum (such as sorting layers by id), call `ChoiceFieldUtility.Value(label, choices, current, onPicked)` or the overload that takes a `rect`. `choices` are `(name, value)` pairs. A value that is not in the list is shown as it is.

The `SerializedProperty` overloads draw through `ChoiceEnumPropertyDrawer`, so they support `[Flags]`, `—` and the prefab override mark. A pick arrives after the page has finished drawing. So with the overloads that take a callback (`Enum<T>`, `Enum(Rect, Enum, Action<Enum>)`), write the value inside the callback: read the `SerializedObject` again, then write. The overloads that take a value and the `InspectorProperty` overload accept `search: true/false` to force the search box on or off.

<a id="trang-settings"></a>

## Settings pages

For authors of a pack's Project Settings page or inspector. The RiseOn packs draw their settings pages with the parts below, so the pages look alike and line up to the pixel. To write a new page, start from the [one-page frame](#one-page-frame).

### One-page frame

The settings asset is in Resources, and the page draws it through an Odin tree. The fields carry the attributes (`[SectionGroup]`, `[SectionList]`, `[LabelText]`, `[Tooltip]`). The page itself draws only the message boxes at the top and the parts that are not fields.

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

A pack creates its settings at `Assets/RiseOn/<Pack>/Resources/<name>.asset` with an explicit Create action, as in the example. Use `SettingsAssetUtility.Find` and `OutsideResources` to find and check an existing asset. `DefaultPath`, `LoadOrCreate` and `MoveToResources` use the shared folder `Assets/RiseOn/Resources`: they do not derive a pack name, and they do not move old assets into a per-pack folder by themselves.

With `SettingsTree.Draw(asset)` or the `Begin(asset)`/`End()` pair, long Odin labels are cut with an ellipsis to fit the column width and indent level. Dynamic `[LabelText]` and `[Tooltip]` keep working: the tooltip shows the full name on its first line and the original description below. `[ValueDropdown]` labels are handled the same way. The ordinary Inspector keeps the field's label and tooltip unchanged. To get the same handling for your own Odin tree, wrap it in `SettingsPage.Begin()`. Unity's shared styles are not changed. `Section` shortens titles the same way on plain, foldout and checkbox bars. For a label you draw yourself, use `GUI.Label(rect, new GUIContent(fullName, fullName + "\n" + explanation), Section.CutLabel)`. Measure text with `EditorStyles.label`, because `CutLabel.CalcSize` returns only the padding.

Keep one `SettingsTree` per page and hook its `Dispose` to `deactivateHandler`, as in the example. A page that draws its own controls between fields uses the `Begin(asset)` / `End()` pair. Refer to the pack's own members with `nameof`.

When you edit an asset outside the tree, call `DeferredSave.Request(asset)`. The disk write then waits until the user stops typing and closes the drop-down. A page that looks up assets often should use `AssetFindUtility.Paths(filter)`, which avoids scanning the AssetDatabase on every draw.

To check whether a generated file is still current, call `GeneratedText.Matches(path, expected)`. Git may change its line endings on any checkout, so a byte comparison reports edits nobody made.

When the label column cuts a field name, give the field a short `[LabelText]` and keep the explanation in `[Tooltip]`. For number limits, use Odin's `[MinValue]`. With Unity's `[Min]`, Odin hands the field to Unity's drawer, so the field loses its short label and falls out of line.

### Attributes on data fields

The attributes in `RiseOn.Core` (runtime assembly, effective only in the Editor) define the page's sections directly on the fields.

Use `Toggle` when the user should be able to fill in the settings before turning the feature on: the section stays usable while the box is off. Add `ToggleShuts` only if the settings mean nothing while the feature is off: unticking the box then closes the whole section. Give member names with `nameof`.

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

For a list of wrappers, use `Drop` to turn an object into a wrapper and `Pick` to choose by the wrapped object's type. The Odin expression runs on the object that contains the list. A method receives the dragged object through the `obj` parameter.

A list that stands for its whole parent object can put a name and one value on the bar with `TitleField` / `BarField`. The parent's drawer then draws only the list, so the members on the bar do not appear again as separate rows. Use `New` when a new element needs a unique value, such as a product code.

A list of an enum is a set: **+** offers only the values the list does not have yet, a row keeps its value and shows its name, values stay in enum order, and rows cannot be dragged.

A list of a `UnityEngine.Object` type, or a list with `Drop`, accepts objects dragged from the Project window or the Hierarchy:

- Drop on a drag handle, on a ×, in the gap between two rows or below the last row to insert the object there. While you drag, the rows move apart and show one box with the object's name, even if you drag several objects.
- Drop on the title bar to add the object to the end of the list. While you drag, the whole section lights up.
- Over a row's content, the drop belongs to the field in that row: an object field under the cursor takes the object as its value. If no field accepts it, nothing happens.
- A list of a component type also accepts a GameObject and takes its first component of that type.
- A list on an asset accepts only assets. A list on a scene object also accepts scene objects.

For a list of a `UnityEngine.Object` type, or a list with `Pick` and `Drop`, **+** opens an object selection window, like Odin's object lists. The picked object is added at the end. Picking None adds an empty item (or the `New` element if the list has `New`).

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

A section drawn from code, for a part of the page that is not a field (a config file, a local account) or a section with its own button on the bar. It has a title bar and a border with `Radius` corners (3, the same as Unity's fields) around the bar and content, in Odin's group colors. Sections are spaced as far apart as two fields.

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

Draw everything on the bar (buttons, `BarValue`) first, then read `section.Open`. The first read starts the content, which fades and clips while the section folds. If you draw the bar controls after it, the value on the bar disappears during the fold animation.

For an Odin property, use `Section.Foldout(property, ...)`. The fold state belongs to the property, so Alt+click on an outer section also folds this one. Call `Section.Restore(property)` in the drawer's `Initialize` so the section opens the way you left it. `toggle` draws a `bool` as a checkbox on the bar, like the `Toggle` option of `[SectionGroup]`. `toggleShuts` closes the section while the box is off, like `ToggleShuts`.

Shared parts of a section:

- `Section.IconButton(rect, icon, tooltip)` is a one-icon button of size `IconSize` (12), in the label color, lit under the mouse, with the icon centered in `rect` to the pixel at any display scale. All icon buttons on settings pages use it. Buttons with text, such as the edit button in a message box, are ordinary Unity buttons.
- `Section.Icon(rect, icon, lit)` draws the icon like `IconButton` but without a button, for icons that only show something or are dragged, such as a row handle.
- `Section.CutLabel` is a one-line label style that cuts long text with "…", like Unity's labels. Use it for text you place in a row yourself, because `GUI.Label` without a style wraps and spills out of the row. Its `CalcSize` returns only the padding, so measure text with `EditorStyles.label`.
- `Section.TextField(rect, text, icon, tooltip, shown, out clicked)` is a text field with an icon button inside its right end, like the clear button of a search field. Use it for an action on the text, such as restoring a default (the tracking question on the Consent page). The button appears while `shown` is true and the text leaves room for it. The mouse shows an arrow over the button. Clicking it ends text editing and sets `clicked` to `true`.

To place your own controls on a row, use `RowContent`, `RowButton` and `RowHandle` so they share the grid of the section's controls. Do not copy `Section`'s sizes into your drawer. When you draw a part that folds under a row, always pair `BeginFade` with `EndFade`, even when the body is not drawn in that frame.

Heights requested from the layout are whole points, like Unity's controls: Unity places every element on a whole point, so fractional heights would make the gaps between sections uneven (1, 2 or 3 points). Snapping to pixels happens only when drawing (`PixelUtility`).

#### Editable item titles

When the name, key or symbol belongs to the item, the input itself is the title. Place it immediately after the fold arrow. Keep it editable while collapsed. Do not repeat the title as a Name or Key field in the body. Keep titles derived from another owner read-only. An independent display name or locale code has its own meaning and stays separate.

Use `Section.Foldout(property, ..., titleField: ...)` for an Odin property. For a manually drawn item, use `Section.NamedFoldout` with a persistent identity that survives renaming and reordering. Pass a committed non-null edit through the owner's normal validation, Undo and save path. Use `suffix` for read-only context, such as a language tag. Use `showArrow: false` for an item with no details. Keep the parent list's add and drop controls available even when empty.

Within `SectionRows`, set `marksFirstRow: true` so the drag handle and remove button keep their space. Use `Section.EditableTitle` only when the row already manages its own layout and fold state. Test editing while collapsed, Return, focus loss, Undo, reordering and narrow layouts.

### SectionRows

The rows of a list inside a `padded: false` section, for lists drawn from code. For a list field, use `[SectionList]`, which draws with `SectionRows` itself. Rows are striped like Odin's lists and do not light up under the mouse. A section inside a row keeps its own background, and the stripe goes around it. `Shaded = false` removes the stripes, for rows that are sections of their own. `isSelected` fills a selected row with Unity's selection color. `select` receives a click that no control in the row took, with the modifier keys (Ctrl, Cmd, Shift), so you can keep a multi-row selection. An empty list shows a hint.

A movable row has a drag handle at its left end, and a removable row has a × at its right end. Both are squares of the same size, mirrored across the bar and level with the item's first row. Drag the handle and the item follows the mouse while the others slide apart where it will land. A list with `takes` and `drop` opens the same gap for objects dragged in from outside, except over an item's content, where the fields of that item take the drop.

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

If a drag ends in another view, this view receives no more drag events. `SectionRows.HasDragEnded(type)` tells you from the current event that the drag is over (a mouse move, press or release, the mouse leaving the window, or a repaint with nothing dragged). Use it to turn off anything you light up during a drag.

Moves and removals run after the list is drawn, so items do not change halfway. Each drawn list needs its own `SectionRows`, because it keeps the drag between events.

`SectionRows.AddButton(section, slot, what, choices, add)` puts a **+** button on the bar. If `choices` is `null`, a click adds. Otherwise a click opens the selection window (with a search box when there are more than 12 choices). When no choice is left, the button is disabled and its tooltip says that every `what` is already in the list.

### SectionTabs

Horizontal tabs in a `padded: false` section, like the platform tabs on the Player page. The selected tab has the same background as the section and the other tabs are darker. Changing tabs slides the page sideways and animates the height.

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

- `PixelUtility.Snap(rect)` puts the edges of a rect on the screen's pixel grid, so two adjacent rects neither leave a gap nor overlap by a pixel at 125% or 150%. `PixelUtility.Pixel` is one screen pixel in points, the width of a thin line.

## Alt+click for SessionState items

For a foldout you manage yourself, use `Section.Foldout(..., onFold: (open, alt) => { ... })`. The callback runs when the bar changes state. When `alt` is true, pass `open` on to all children, including those in your own PropertyTree. A section without children needs no callback. A foldout that receives an `InspectorProperty` uses Odin's fold state and the global drawer instead.

## Refactor a generated enum

Call `CodeRename.Preview(typeof(T), renames)` before you regenerate T, show `plan.Paths`, then offer a separate Refactor button that calls `CodeRename.Apply(plan)`. The helper writes only scripts in Assets and embedded packages. Strings, ordinary comments and other types with the same name stay unchanged. Preview matches every name by its Roslyn symbol, including `using static`, aliases, generic and nested types, `nameof`, attribute arguments and XML `cref`. An alias keeps its own name, but its reference to the renamed member is updated. Renaming an enum nested in a closed generic type changes the member on every construction of that enum definition. If the source changes after a preview, make a new preview. The helper combines the Editor, Player and excluded-from-assembly script contexts. It checks every combination of conditional symbols, up to 10 symbols per file. Preview refuses to continue if a binding does not resolve. Compiler and tool errors are reported to the caller; there is no regex fallback.

In the Editor, Preview shows a progress bar with a Cancel button. Cancel ends the process and cleans it up before `OperationCanceledException` is thrown, and Preview never writes project scripts. Batchmode shows no progress bar. The compiler and scanner have no total time limit while CPU time or stdout/stderr output keeps growing. The scanner prints output as it reaches each assembly, context and script.

Handle `TimeoutException` from Preview: it is thrown when the process shows no progress in either CPU time or output for 300 seconds. The message gives the PID, the elapsed time and the last output. If the process cannot be terminated, `InvalidOperationException.InnerException` holds the original error. A process that exits on its own at that point returns its real exit code and output.

The 300 seconds are a policy for detecting inactivity, not a guarantee that every deadlock is found: a process spinning the CPU forever needs the user to press Cancel. The number is four times a 72.15 second cold-read sample measured on December 7, 2026 (288.6 seconds, rounded up to 300), so that one slow paging or I/O pause is not treated as a hang. Any CPU or output progress restarts the whole quiet period. This is an engineering choice based on the project's measurement, not a Unity timeout. The APIs [CPU time](https://learn.microsoft.com/dotnet/api/system.diagnostics.process.totalprocessortime), [Refresh](https://learn.microsoft.com/dotnet/api/system.diagnostics.process.refresh), [drain output after exit](https://learn.microsoft.com/dotnet/api/system.diagnostics.process.waitforexit) and the [Editor's Cancel](https://docs.unity3d.com/6000.7/Documentation/ScriptReference/EditorUtility.DisplayCancelableProgressBar.html) are used directly.


Use `plan.Renames` to compare with your catalog before refactoring. `Apply(plan)` checks the file bytes and the full set of Assets and embedded scripts, and restores the files it wrote if an error occurs. To keep a pending refactor reversible across a domain reload, call `Apply(plan, inversePath)`, then `Revert(inversePath, reverseRenames)`, or `Accept(inversePath)` after the catalog is applied successfully. Revert refuses if any script changed after the refactor.


| Error while refactoring from your tool | What CodeRename does |
|---|---|
| Unresolved binding, identity conflict between conditional branches, or more than 10 conditional symbols in a file | Preview fails; no source is written |
| A script or any byte changed after Preview | Apply reports a stale preview before writing |
| A target file is read-only | Apply throws IOException before writing |
| Writing source or saving the inverse fails | Apply restores the bytes and throws AggregateException; restore errors include the path |
| The inverse has the wrong rename pairs, or a script changed | Revert refuses before writing; the inverse file stays for your tool to handle |

All packs share one compiler runner, `CodeRename~/Rename.cs`. It builds a semantic compilation only when the metadata shows that the input contains or references the target assembly (it does not guess from the DLL file name). Files with the same set of defines share a compilation, and each Preview reads metadata and source once. These optimizations keep the symbol, alias, generic and cref checks and the union of conditional branches. They do not replace semantic analysis with text substitution.


When `nameof` names an overload group that contains the renamed member, all candidates are analyzed: the name changes only if every candidate is a renamed member, stays unchanged if no candidate is related, and the refactor is refused for a mixed group or for bindings that differ between conditional branches. Unresolved or ambiguous bindings also block Preview.


The scanner loads metadata with `AssemblyMetadata.CreateFromFile(...).GetReference(...)`, sharing it per file within a run. Roslyn then keeps file-backed metadata instead of copying each DLL's whole PE image (IL and resources). The process ends before Preview returns, so file locks are released before you apply the refactor. See the [Roslyn source](https://github.com/dotnet/roslyn/blob/main/src/Compilers/Core/Portable/MetadataReference/MetadataReference.cs).

Maintainers run the tests on a new project in two batchmode steps with separate timeouts. First import and compile with `-batchmode -nographics -quit`, and save the log and exit code. Only after that step succeeds, run the EditMode or PlayMode suite with the suite's full time limit. Tests that need graphics run through HiddenDesk with `-force-d3d11`. Keep a separate receipt for each run. Investigate an interrupted run, or one without a completed XML file, before you accept the result.
