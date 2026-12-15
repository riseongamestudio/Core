# RiseOn.Utility.UI

Utility for UGUI: container safe area, keep aspect ratio in layout group, force layout Nested reconstructs properly, raycast blocking area and extension for `Image`.

Package `com.riseon.utility.ui`, namespace `RiseOn.Utility.UI`. Built on [RiseOn.Utility](https://github.com/riseongamestudio/Utility/blob/main/Core/README.md).

## Global visibility policy

`UIVisibilityPolicy.Register(id, group, mode)` owns the supplied CanvasGroup until its registration is disposed. Keep animation and application state on child groups. The policy cannot reliably preserve concurrent writes to the same group, especially writes equal to its imposed hidden values.

For an animated or pooled surface, author a dedicated CanvasGroup on a distinct ancestor and call `UIVisibilityPolicy.RegisterWithMask(id, owner, mask, mode)`. The method validates ancestry once and never reparents the surface. Do not set `ignoreParentGroups` along the owner-to-mask path or change that ancestry while registered. Animate `owner` and its descendants; reserve `mask` for the policy. Dispose the registration when the surface is released.

`SetHidden(true)` applies each registered gate. `Hide` hides and disables interaction; `HideAndInteractable` hides while retaining the mask's prior interaction flags. Owner-disabled controls remain disabled. `Show` removes only this registration's gate and does not override a hidden ancestor. Registering the same mask under another ID is rejected.

## Contents

- [Requirements](#requirements)
- [Installation](#installation)
- [Overview](#overview)
- [Quick start](#quick-start)
- [Icon vector](#icon-vector)
- [Components](#components)
- [Change log](#change-log)
- [License](#license)

## Requirements

| Dependency | Installation | Purpose |
|---|---|---|
| Unity 6000.3 | | Version being used for development |
| [Odin Inspector](https://odininspector.com) | Install manually from Asset Store | Attribute Inspector of components |
| [`com.riseon.utility`](https://github.com/riseongamestudio/Utility/blob/main/Core/README.md) 7.0.0 | Resolved automatically from `package.json` , from the RiseOn registry | Undo, extension and Inspector tool |
| `com.unity.ugui` 2.0.0 | Resolved automatically from `package.json`  | UGUI |
| [`com.cysharp.unitask`](https://github.com/Cysharp/UniTask) 2.5.11 | Resolved automatically from `package.json` , from OpenUPM | Waiting for frame in `AspectRatioFitterElement` |

"Auto-install" is the Package Manager that automatically gets the version from the Unity Registry and declared registry entries. in the manifest, even when installing the package using git URL. The project has installed UniTask using git URL can be used immediately, no additional `com.cysharp` scope is required. Install licensed Odin in the project first because it is not available through UPM. Without Odin, the project reports an error from `RiseOn.Utility.UI.Requirements`.

## Installation

**Registry RiseOn** (recommended): add RiseOn registry with scope `com.riseon`, and OpenUPM registry with scope `com.cysharp` into `Packages/manifest.json`, then add package. `com.riseon.utility` and UniTask are resolved automatically:

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [
    {
      "name": "RiseOn",
      "url": "https://upm.riseongamestudio.com",
      "scopes": ["com.riseon"]
    },
    {
      "name": "OpenUPM",
      "url": "https://package.openupm.com",
      "scopes": ["com.cysharp"]
    }
  ],
  "dependencies": {
    "com.riseon.utility.ui": "3.0.0"
  }
}
```
<!-- /riseon:self-install -->

**Git URL**: dependencies are still taken by version from the registry, so the manifest needs OpenUPM like for example above example; `com.riseon.utility` is resolved from the RiseOn registry, or installed using git URL first. Okay *Package Manager → + → Add package from git URL*:

```
https://github.com/riseongamestudio/Utility.git?path=/UI
```

**Local directory**: `"com.riseon.utility.ui": "file:D:/path/to/Utility/UI"`.

## Overview

Dev uses UI components for nested layouts, imageless raycast blocks, and RectTransform widgets. `SafeArea` is a temporary ** component for Unity 6000.3**. When projecting to Unity 6.7, dev moved to `UnityEngine.UI.SafeArea` of uGUI 2.6 according [migration instructions](Runtime/SafeArea/README.md#switch-to-unity-67--ugui-26).

## Quick start

**Content to avoid rabbit ears**: attach `RiseOn.Utility.UI.SafeArea` to towed container stretch the parent, select Reference Orientation and turn on edges in Edges. Keep the background and dark layer in sibling overflows the screen. For example, the Widget bar only turns on Top for content; background still covers the notch area. The parent SafeArea consumes each edge so that the child does not apply it twice; CanvasScaler can be used in all three modes. [Configuration and limits](Runtime/SafeArea/README.md).

**Keep aspect ratio in layout group**: add `AspectRatioFitterElement` child element, set *Aspect Ratio*, enable *Control Child Size* for controlled axis in the parent layout group. Other `AspectRatioFitter` available, it does not compete with layout group.

** Nested layout has wrong size when enabled**: add `RebuildLayoutFixer` Layout cluster root RectTransform; It rebuilds the layout once on the first frame and then repeats itself off.

**Suppress rear element clickdown**: add `RaycastBlocker` to a RectTransform covers the area to be blocked. It receives raycast but doesn't draw anything.

**Alpha conversion of Image**:

```csharp
using RiseOn.Utility.UI;

icon.SetColorA(0.5f);
```

## Icon vector

Dev writes uGUI and attaches `RiseOn.Utility.UI.IconGraphic` to RectTransform, selects `Shape` and set `color` for sharpness. Dev set `DiskColor` to add circular disk background; transparent color only draws strokes. The icon stays circular when the RectTransform width/height is different.

```csharp
var icon = gameObject.AddComponent<IconGraphic>();
icon.Shape = IconShape.Close;
icon.color = Color.white;
icon.DiskColor = Color.red;
icon.raycastTarget = false;
```

Dev uses `using RiseOn.Utility; using RiseOn.Utility.UI;` for the above example. Dev sets the icon in Button when interaction is needed; pack does not create an EventSystem. Dev has available Mask or RectMask2D continues to use them. Icon self-leveling material/shader; each component has separate material to change background image/color independently, so devs should consider the number of icons when optimizes batching Canvas. Shaders are packaged in Resources to be included in the build.

Dev writes UI Toolkit using `IconElement` from Core ([instruction Core](https://github.com/riseongamestudio/Utility/blob/main/Core/README.md#icon-vector)); dev writes IMGUI using existing Section.Icon/IconButton. The maintainer keeps the definition path at Core, so that the two renderers have the same geometry. Dev local uses Core dependency `file:` in this checkout; The publisher changes to the Core version containing the icon API.

## Components

| Component | Job | Detail |
|---|---|---|
| `IconGraphic` | Generic vector icon with Core, stroke color and optional round disk | [Icon vector](#icon-vector) |
| `SafeArea` (temporary) | Container by safe area, each edge, rotate, center and consume parent inset | [Runtime/SafeArea](Runtime/SafeArea/README.md) |
| `AspectRatioFitterElement` | Layout element keeps aspect ratio | [Runtime/AspectRatioFitterElement](Runtime/AspectRatioFitterElement/README.md) |
| `RebuildLayoutFixer` | Force layout rebuild when enabled | [Runtime/RebuildLayoutFixer](Runtime/RebuildLayoutFixer/README.md) |
| `RaycastBlocker` | Raycast blocking transparent area | [Runtime/RaycastBlocker](Runtime/RaycastBlocker/README.md) |
| `ImageUtility` | Change a color channel of `Image` | [Runtime/Utility](Runtime/Utility/README.md) |

## Change log

See [CHANGELOG.md](CHANGELOG.md).

## License

MIT; see [LICENSE.md](LICENSE.md).
