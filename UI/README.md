# RiseOn.Core.UI

Utilities for UGUI: container safe area, keep aspect ratio in layout group, force layout
Nested and reconstructed correctly, raycast blocking area and extension for `Image` .

Package `com.riseon.core.ui` , namespace `RiseOn.Core.UI` . Build on
[RiseOn.Core]( https://github.com/riseongamestudio/Core/blob/main/Core/README.md ).

## Contents
- [Request](#requirements)
- [Settings](#installation)
- [Overview](#overview)
- [Quick Guide](#quick-start)
- [Ingredients](#components)
- [Change history](#change-log)
- [License](#license)

## Requirements
| Depends | How to have | Used for |
|---|---|---|
| Unity 6000.3 | | Version being used for development |
| [Odin Inspector]( https://odininspector.com ) | Handset from Asset Store | Attribute Inspector of components |
| [ `com.riseon.core` ]( https://github.com/riseongamestudio/Core/blob/main/Core/README.md ) 5.1.3 | Self-installed by `package.json`, from RiseOn | registry Undo, extensions and Inspector tools |
|  `com.unity.ugui` 2.0.0 | Self-install according to `package.json` | UGUI |
| [ `com.cysharp.unitask` ]( https://github.com/Cysharp/UniTask ) 2.5.11 | Self-installed according to `package.json`, from OpenUPM | Wait for frame in `AspectRatioFitterElement` |

"Auto-install" means the Package Manager automatically gets the version from the Unity Registry and declared registry entries
in the manifest, even when installing the package using git URL. The project has installed UniTask using git URL
That version can be used immediately, no need for scope `com.cysharp`. Odin is not on UPM so yes
Install it into the project first. If Odin is missing, the project reports a word error
 `RiseOn.Core.UI.Requirements` .

## Installation
**Registry RiseOn** (recommended): add Registry RiseOn with scope `com.riseon` , and
OpenUPM registry with scope `com.cysharp` to `Packages/manifest.json` , then add package.
 `com.riseon.core` and UniTask are pulled back automatically:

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
    "com.riseon.core.ui": "2.1.2"
  }
}
``` 
 <!-- /riseon:self-install --> 

**Git URL**: dependencies are still taken by version from the registry, so the manifest needs OpenUPM as an example
above example;  `com.riseon.core` taken from RiseOn registry, or installed using git URL first. Okay
*Package Manager → + → Add package from git URL*:

 ```
https://github.com/riseongamestudio/Core.git?path=/UI
``` 

**Local directory**: `"com.riseon.core.ui": "file:D:/path/to/Core/UI"` .

## Overview

Dev uses UI components for nested layouts, imageless raycast blocks, and RectTransform widgets.
 `SafeArea` is a **temporary component for Unity 6000.3**. When projecting to Unity 6.7,
dev switched to uGUI 2.6's `UnityEngine.UI.SafeArea` accordingly
[migration instructions](Runtime/SafeArea/README.md#switch-to-unity-67--ugui-26).

## Quick start
**Content to avoid rabbit ears**: attach `RiseOn.Core.UI.SafeArea` to the towing container
Expand the parent, select Reference Orientation and turn on the edges in Edges. Keep the background and
The dark layer in the sibling overflows the screen. For example, the Widget bar only turns on Top for content;
The background still covers the notch area. The parent SafeArea consumes each edge so that the child does not apply it twice;
CanvasScaler can be used in all three modes. [Configuration and limitations](Runtime/SafeArea/README.md).

**Keep aspect ratio in layout group**: add `AspectRatioFitterElement`
child element, set *Aspect Ratio*, enable *Control Child Size* for the controlled axis
in the parent layout group. Other `AspectRatioFitter` available, it does not compete with
layout group.

**Nested layout has wrong size when enabled**: add `RebuildLayoutFixer`
Original RectTransform of layout assembly; It rebuilds the layout once on the first frame and then repeats itself
off.

**Suppress back element clickdown**: add `RaycastBlocker` to a RectTransform
cover the area to be blocked. It receives raycast but doesn't draw anything.

**Change image alpha**:

 ```csharp
using RiseOn.Core.UI;

icon.SetColorA(0.5f);
``` 

## Vector icons

Dev writes uGUI and attaches `RiseOn.Core.UI.IconGraphic` to RectTransform, selects `Shape` 
and set `color` for sharpness. Dev set `DiskColor` to add round disk background; transparent color
just draw lines. The icon stays circular when the RectTransform width/height is different.

 ```csharp
var icon = gameObject.AddComponent<IconGraphic>();
icon.Shape = IconShape.Close;
icon.color = Color.white;
icon.DiskColor = Color.red;
icon.raycastTarget = false;
``` 

Dev uses `using RiseOn.Core; using RiseOn.Core.UI;` for the above example. Dev sets the icon
in Button when interaction is needed; pack does not create an EventSystem. Dev has available Mask or
RectMask2D continues to use them. Icon self-leveling material/shader; each component has
separate material to change the image/background color independently, so the dev should consider the number of icons when
Optimize batching Canvas. Shaders are packaged in Resources to be included in the build.

Dev writes UI Toolkit using `IconElement` from Core
([Core instructions]( https://github.com/riseongamestudio/Core/blob/main/Core/README.md#icon-vector ));
dev writes IMGUI using the available Section.Icon/IconButton. The maintainer keeps the definition
path in Core, so that the two renderers have the same geometry. Dev local uses Core dependency
 `file:` in this checkout; The publisher changes to the Core version containing the icon API.

## Components
| Ingredients | Jobs | Details |
|---|---|---|
|  `IconGraphic` | Generic vector icon with Core, stroke color and optional circular disc | [Icon vector](#vector-icons) |
|  `SafeArea` (temporary) | Container by safe area, each edge, rotate, center and consume inset parent | [Runtime/SafeArea](Runtime/SafeArea/README.md) |
|  `AspectRatioFitterElement` | Layout element keeps aspect ratio | [Runtime/AspectRatioFitterElement](Runtime/AspectRatioFitterElement/README.md) |
|  `RebuildLayoutFixer` | Force layout to rebuild when | is enabled [Runtime/RebuildLayoutFixer](Runtime/RebuildLayoutFixer/README.md) |
|  `RaycastBlocker` | Transparent area blocks raycast | [Runtime/RaycastBlocker](Runtime/RaycastBlocker/README.md) |
|  `ImageUtils` | Change a color channel of `Image` | [Runtime/Utils](Runtime/Core/README.md) |

## Change log
See [CHANGELOG.md](CHANGELOG.md).

## License

MIT, see [LICENSE.md](LICENSE.md).
