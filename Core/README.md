# RiseOn.Core

Shared utilities for Unity games: `Singleton`, `Bounds2D`, extensions and utility classes for common vector, transform, collection, Undo, and UnityEvent operations, Odin attributes, and Editor tools.

Package `com.riseon.core`, namespace `RiseOn.Core`.

## Contents

- [Requirements](#requirements)
- [Installation](#installation)
- [Overview](#overview)
- [Quick start](#quick-start)
  - [Singleton](#singleton)
  - [Icon vector](#icon-vector)
  - [Utility](#utility)
  - [Edit data in Editor](#edit-data-in-editor)
  - [Tool Editor](#tool-editor)
- [Components](#components)
- [UI Toolkit control themes](#ui-toolkit-control-themes)
- [Change log](#change-log)
- [License](#license)

## Requirements

This major release requires Unity 6000.7.0f1 or newer. Earlier Editors are unsupported; upgrade the Editor before updating the package.

Paint and Core.Renderer declare their own required Sprite Mask module dependency. Package Manager resolves it through package metadata for all installation routes; the Core package chooser does not supply a separate module-install workaround.

| Dependency | Installation | Purpose |
|---|---|---|
| Unity 6000.7.0f1 | | Version being used for development |
| [Odin Inspector](https://odininspector.com) | Install manually from Asset Store | Attribute Inspector in multiple layers, `EnumLabel`, `ForwardAttributesTo`, drawer and tool Editor |
| `com.unity.modules.uielements` 1.0.0 (UI Toolkit) | Resolved automatically from `package.json`, available in Unity | Search window |
| `com.unity.modules.physics2d` 1.0.0 | Resolved automatically from `package.json`  | 2D collider utility |
| `com.unity.modules.audio` 1.0.0 | Resolved automatically from `package.json`  | Stop sound when pausing in Editor |
| `com.unity.pipeline` 1.0.1 | Resolved automatically from package.json | Editor command registration |
| `com.unity.nuget.newtonsoft-json` 3.2.2 | Resolved automatically from package.json | Typed action input and validation |

Odin is not available on UPM so it must be installed in the project first. If Odin is missing, the project reports an error from `RiseOn.Core.Requirements`.

## Installation

For the Editor setup commands, read the [RiseOn setup guide](Docs/AI/RiseOnSetup.md). Start with Unity CLI 1.0.x. Use the Core provider ID `core` for discovery. Preview `core.ai.install` before applying it to a project. See [Core AI migration](Docs/AI/CoreMigration.md) for the breaking command mapping and coordinated consumer update.

**Registry RiseOn**: add RiseOn registry with scope `com.riseon` `Packages/manifest.json`, then add package:

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [
    {
      "name": "RiseOn",
      "url": "https://upm.riseongamestudio.com",
      "scopes": ["com.riseon"]
    }
  ],
  "dependencies": {
    "com.riseon.core": "8.0.0"
  }
}
```
<!-- /riseon:self-install -->

**Git URL**: *Package Manager → + → Add package from git URL*:

```
https://github.com/riseongamestudio/Core.git?path=/Core
```

**Local directory**: `"com.riseon.core": "file:D:/path/to/Core/Core"`.

## Overview

Package includes two assemblies:

| Assembly | Content |
|---|---|
| `RiseOn.Core` | `Singleton`, `Bounds2D`, attributes, extensions, utils. Runs both in game and Editor |
| `RiseOn.Core.Editor` | Drawer for attributes, tool Editor, search window. Only available in Editor |

Many functions for editing data in the Editor (Undo, dirty, persistent listener, gizmo drawing) is placed in the assembly runtime to be called directly from the component, Odin button or `OnDrawGizmos` without `#if UNITY_EDITOR`. In the build, they are either removed from the call, or do nothing.

Two packages in the same repo built on this platform: [Core UI](https://github.com/riseongamestudio/Core/blob/main/UI/README.md) (UGUI) and [Core Renderer](https://github.com/riseongamestudio/Core/blob/main/Renderer/README.md) (SpriteRenderer, 2D rendering order).

## Quick start

### Singleton

The class that only has one copy in the game inherits `Singleton<T>`:

```csharp
using RiseOn.Core;
using UnityEngine;

public class GameManager : Singleton<GameManager> {
    protected override void OnAwake() {
        // Replaces Awake
    }
}

public class Spawner : MonoBehaviour {
    private void Start() {
        transform.SetPositionXY(Vector2.zero);
        Debug.Log(GameManager.Ins.name);
    }
}
```

Singleton is also accessible via interface (`IAudio.Ins`), with options `DontDestroyOnLoad` and how to handle duplicates. Details: [Singleton](Runtime/Singleton/README.md). Dev uses a closed, accessible singleton key from the top-level class in the same assembly (the key and its containing class are `internal` or `public`). Generator generates type register when compiling; Player does not detect interfaces using reflection.

### Icon vector

Dev writes UI Toolkit in runtime, simulates Editor or Settings for use `IconElement` from `RiseOn.Core`. Dev sets `style.width`/`style.height` according to layout; icon is located in the middle of the largest square in the content rect and receives color from `style.color` (including color inherited from parent and semi-transparent alpha at stroke intersection). Dev sets `DiskColor` when a round disk base is needed.

```csharp
var done = new IconElement(IconShape.Check) { DiskColor = new Color(0.13f, 0.63f, 0.32f) };
done.style.width = 48;
done.style.height = 48;
done.style.color = Color.white;
root.Add(done);
```

Dev uses UXML to create `RiseOn.Core.IconElement` and set `shape`, `disk-color`; dev uses USS to set `color`, `width`, `height`. Icon only draws, ignores pointer by default; dev put it in a Button with a suitable tooltip/name for the operation.

Dev selects `Check`, `Close`, `Clock`, `ChevronRight`, `ChevronLeft`, `ArrowUp`, `ArrowDown`, `ArrowRight`, `MoveVertical`, `TriangleRight` or `TriangleDown`. Dev set `DiskColor = Color.clear` to only draw strokes. Icons use standardized paths, circular stroke and anti-aliasing of [Painter2D](https://docs.unity3d.com/6000.7/Documentation/ScriptReference/UIElements.Painter2D.html).

Dev writes IMGUI using `Section.Icon`/`Section.IconButton` with Odin `SdfIconType` ([instructions](Editor/Utility/README.md)). Dev writes uGUI using `IconGraphic` in [Core.UI](https://github.com/riseongamestudio/Core/blob/main/UI/README.md#icon-vector). Content writers keep ratings, contractions, and meaningful characters in sentences.

### Utility

Tail static class `Utility`. Most are extensions, called directly on the object; the rest called by class name:

```csharp
var clip  = clips.RandomInside();                   // random element
var flat  = transform.position.With(2, 0);          // copy change z
var last  = queue.PopBack();                        // drop and return the last element
transform.SetPositionXY(target);                    // set x, y, leave z unchanged
float k = MathUtility.EaseOutPower(t, 3);             // 3rd power ease-out (OutCubic)
```

Full list: [Utility](Runtime/Utility/README.md).

### Edit data in Editor

Code to edit object in Edit mode (Odin button, `OnValidate`, tool) should write Undo first and mark dirty later, so that `Ctrl+Z` becomes active and the scene / prefab is saved:

```csharp
target.RecordForUndo();
target.name = "Renamed";
target.MarkDirty();
```

Create object, change parent, add component, attach persistent listener to UnityEvent as well has an Undo version: see [Utility](Runtime/Utility/README.md#undo) and [UnityEvent](Runtime/Utility/README.md#unityevent).

Dev writes settings page using `SettingsTree.Draw(asset)` or folder `SettingsTree.Begin(asset)`/`End()` to long Odin label showing ellipsis and tooltip full name, keep description `[Tooltip]`/`[LabelText]`. Dev individually wrapped the Odin tree inside `using var page = SettingsPage.Begin()` to receive and process. Dev uses `Section` for bar label; dev draws `GUI.Label` exclusively using `Section.CutLabel` and transmits `GUIContent` has the full name tooltip ([instructions](Editor/Utility/README.md)).

The maintainer runs `RiseOn.Core.Tests` in EditMode and `RiseOn.Core.PlayMode.Tests` in PlayMode has graphics. Used by maintenance people desktop hidden when running test window; test PlayMode reads pixels from RenderTexture and checks light/dark tint, centering and anti-aliasing.

### Tool Editor

| Menu | Job |
|---|---|
| *RiseOn → Utility → Capture Game View* (`Alt+Shift+C`) | Capture Game view to PNG in Editor |
| *Find References In Scene BETTER* (right-click component or GameObject) | Find all components that are referencing the object |
| *Replace Component* (right-click component) | Change component to another type, keep data and reference |
| *Replace Type* (right-click field `[SerializeReference]`) | Change value to another type, including generic class, keep common data |

How to use each tool: [Tool in Editor](Editor/Tools/README.md).

## Components

| Component | Job | Detail |
|---|---|---|
| Singleton | `Singleton<T>`, `ISingleton<T>` | [Runtime/Singleton](Runtime/Singleton/README.md) |
| Bounds2D | `Bounds` 2D version, serializable | [Runtime/Bounds2D](Runtime/Bounds2D/README.md) |
| EditorPauseHandler | `IEditorPauseHandler`: stop game in Editor when real machine stops Unity (full screen ads, ATT popup); The game itself defines how to stop using a class that implements it | [Runtime/EditorPauseHandler](Runtime/EditorPauseHandler/README.md) |
| DirectionExt | A built-in direction or a custom angle, rotate using the arrow in Inspector (Odin) | [Runtime/DirectionExt](Runtime/DirectionExt/README.md) |
| Utility | Vector, Transform, Collection, Random, Undo, UnityEvent, Handles, Gizmos, Math, Rich text... | [Runtime/Utility](Runtime/Utility/README.md) |
| EnumLabel | Set array element labels according to enum (Odin) | [Runtime/EnumLabel](Runtime/EnumLabel/README.md) |
| ForwardAttributesTo | Move Odin attribute from field wrapper to field inside | [Runtime/ForwardAttributes](Runtime/ForwardAttributes/README.md) |
| AllowGenerics | For field `[SerializeReference]` select generic class, ask each parameter | [Runtime/AllowGenerics](Runtime/AllowGenerics/README.md) |
| SectionGroup, SectionList, SectionReference, ScriptField | `[SectionGroup]` collects members into an item of the settings page, `[SectionList]` draws a list into items with +, × and drags to change places, `[NoRowShade]` removes alternating stripes of lines, `[SectionReference]` draws a `[SerializeReference]` Editor manually selects the layer as an item with script on the bar; `[ScriptField]` displays a `Type` as the Script box of component | [Editor/Utility](Editor/Utility/README.md#attribute-in-data-layer) |
| Tool Editor | Capture Game View, Find References, Replace Component, Replace Type | [Editor/Tools](Editor/Tools/README.md) |
| Recursive foldout | Alt+click any foldout in Odin's Inspector to open or fold the entire branch below | [Editor/Utility](Editor/Utility/README.md#recursive-foldout) |
| Search window | `ComponentSearchWindow`, `ObjectSearchWindow`, `ChoiceSearchWindow` for separate drawer, windowed or drop-down | [Editor/SearchWindow](Editor/SearchWindow/README.md) |
| Select value | All enum cells, both Odin and Unity, and all cells `[ValueDropdown]` of a drop-down open value `ChoiceSearchWindow`; `ChoiceFieldUtility` for hand drawing box | [Editor/Utility](Editor/Utility/README.md#select-value-choicefieldutility) |
| Utility Editor | `PrefabUtility`, `InspectorPropertyUtility`, `RectFieldUtility`, `InlineEditorImitator` for writer drawer; `SettingsPage`, `SettingsTree`, `SettingsAssetUtility`, `SettingsAssetInspector`, `Section`, `SectionRows`, `SectionTabs`, shared cells (`PlatformFieldUtility`, `PlatformMarks`, `HelpBoxUtility`, `ScriptUtility`, `SpinnerUtility`), `RepaintUtility`, `IssueDescriptor`, `IssueService`, `SettingsFocus`, `PackAdapters`, `PackageRow`, `PackageJobs`, `DeferredSave`, `AssetFindUtility` for settings and inspector pages; `PixelUtility` for hand drawing control | [Editor/Utility](Editor/Utility/README.md) |

The test writer references assembly Editor `RiseOn.Core.TestSupport`, then uses `using var guard = new RiseOn.Core.TestSupport.FileGuard(paths);` for files under Assets. Assembly support is outside of Tests; consumers do not need to add Utility to manifest.testables. The maintainer runs `tools/test_code_rename.py` and `tools/test_code_rename_conditions.py` with `--unity-data <Editor/Data> --workdir <test-directory-outside-repository>`, then runs EditMode `RiseOn.Core.Tests` and PlayMode according to the pack process.

## UI Toolkit control themes

Dev writes the pack's runtime view calling `UIToolkitTheme.Apply(root, dark)` when building view and when the theme changes. Common stylesheet covers text, buttons, input, popup, toggle/foldout, scroller/track/thumb/arrows and interactive states; child control is created and then also receives the theme. A dropdown menu opens under the root panel receives the view's palette when focus moves to the menu, even when multiple views are shared panels. Dev calls Apply again to change the color of the open menu; helper remove scope popup when menu or separate panel view. The view still owns the card color and layout. Helper does not select system theme, does not create EventSystem and reports clear error if missing stylesheet. The maintainer of the mock views uses the same helper instead of painting each node.

## Change log

See [CHANGELOG.md](CHANGELOG.md).

## License

MIT; see [LICENSE.md](LICENSE.md).

### Naming shared helpers

Use the singular suffix `Utility` for a static group of related operations, including extension methods. Keep overloads and paired conversions together regardless of whether their first parameter uses `this`. For example, `UndoUtility` owns both the single-object extension and the multi-object overload. The package and namespace are `Core`.
