# RiseOn.Core.Renderer

Widget for SpriteRenderer, SpriteMask and 2D drawing order: following anchor points of different renderer, change pivot sprite right on object, raycaster for EventSystem is arranged in the actual drawing order, and the function changes each color channel of `SpriteRenderer`.

Package `com.riseon.core.renderer`, namespace `RiseOn.Core.Renderer`. Built on [RiseOn.Core](https://github.com/riseongamestudio/Core/blob/main/Core/README.md).

## Contents

- [Requirements](#requirements)
- [Installation](#installation)
- [Overview](#overview)
- [Quick start](#quick-start)
- [Components](#components)
- [Change log](#change-log)
- [License](#license)

## Requirements

| Dependency | Installation | Purpose |
|---|---|---|
| Unity 6000.3 | | Version being used for development |
| [Odin Inspector](https://odininspector.com) | Install manually from Asset Store | Attribute and Inspector of components |
| [`com.riseon.core`](https://github.com/riseongamestudio/Core/blob/main/Core/README.md) 7.0.0 | Resolved automatically from `package.json`  | Undo, extension |
| `com.unity.ugui` 2.0.0 | Resolved automatically from `package.json`  | EventSystem and BaseRaycaster |
| `com.unity.modules.physics2d` 1.0.0 | Resolved automatically from `package.json`  | Collider2D Query |

"Auto-install" is the Package Manager that automatically gets the version from the Unity Registry and declared registry entries. in the manifest, even when installing the package using git URL. Odin is not available on UPM so it must be installed previous project. If Odin is missing, the project reports a word error `RiseOn.Core.Renderer.Requirements`.

### Optional Sprite Mask support

On Unity 6000.7 and newer, install the built-in `com.unity.modules.spritemask` 1.0.0 module to use `SpriteMaskAnchorer` and `SpriteMaskExt`. Only these two adapters are omitted when the module is absent; SpriteRenderer utilities and render-order raycasting remain available. The existing component scripts and GUIDs are retained.

Unity 6000.3 exposes SpriteMask without this separately installable module, so both adapters remain available there without adding an unavailable package dependency. Odin Inspector is required in either configuration.

## Installation

**Registry RiseOn** (recommended): add RiseOn registry with scope `com.riseon` `Packages/manifest.json`, then add package. `com.riseon.core` is resolved automatically :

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
    "com.riseon.core.renderer": "2.0.0"
  }
}
```
<!-- /riseon:self-install -->

**Git URL**: dependencies still taken by version from registry: `com.riseon.core` is resolved from the RiseOn registry like the example above, or install using git URL first. Then *Package Manager → + → Add package from git URL*:

```
https://github.com/riseongamestudio/Core.git?path=/Renderer
```

**Local directory**: `"com.riseon.core.renderer": "file:D:/path/to/Core/Renderer"`.

## Overview

Dev uses renderer controller when needing to change pivot in parent object; Developers use anchorers to attach other objects to sprites and raycasters to receive clicks in drawing order.

## Quick start

** Attach an object to the corner of another sprite**: add `SpriteRendererAnchorer`, drag target sprite into *Target*, select *Anchor*. Objects follow even in Edit mode.

**Change pivot sprite without editing sprite**: add `SpriteRendererExt` to a GameObject; it creates child `Renderer`. Select the sprite now in the Inspector component then select *Pivot* (9 points or custom).

**Click the correct object at the top **: replace `Physics2DRaycaster` on Camera with `RenderOrder2DRaycaster`. Events going to Collider2D are plotted on top, in total SortingGroup, sorting layer and *Order in Layer*.

Dev inherits and rearranges the hit after `base.Raycast` must update `depth`/`index` and target location priority lock set; only change `index` does not keep the new order when EventSystem reorders. See [rule subclass](Runtime/RenderOrder2DRaycaster/README.md#subclass-is-about-to-hit-again).

## Components

| Component | Job | Detail |
|---|---|---|
| `SpriteRendererAnchorer`, `SpriteMaskAnchorer` | Anchor point on another renderer frame | [Runtime/RendererAnchorer](Runtime/RendererAnchorer/README.md) |
| `SpriteRendererExt`, `SpriteMaskExt` | Pivot override, adjust child renderer from parent object | [Runtime/RendererExt](Runtime/RendererExt/README.md) |
| `RenderOrder2DRaycaster` | Raycaster 2D in draw order | [Runtime/RenderOrder2DRaycaster](Runtime/RenderOrder2DRaycaster/README.md) |
| `SpriteRendererUtility` | Change a color channel | [Runtime/Utility](Runtime/Utility/README.md) |

## Change log

See [CHANGELOG.md](CHANGELOG.md).

## License

MIT; see [LICENSE.md](LICENSE.md).
