# RiseOn.Utility.Renderers

Widget for SpriteRenderer, SpriteMask and 2D drawing order: following anchor points of different renderer, change pivot sprite right on object, raycaster for EventSystem is arranged in the actual drawing order, and the function changes each color channel of `SpriteRenderer`.

Package `com.riseon.utility.renderers`, namespace `RiseOn.Utility.Renderers`. Built on [RiseOn.Utility](https://github.com/riseongamestudio/Utility/blob/main/Core/README.md).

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
| [`com.riseon.utility`](https://github.com/riseongamestudio/Utility/blob/main/Core/README.md) 5.1.3 | Resolved automatically from `package.json`  | Undo, extension |
| `com.unity.ugui` 2.0.0 | Resolved automatically from `package.json`  | EventSystem and BaseRaycaster |
| `com.unity.modules.physics2d` 1.0.0 | Resolved automatically from `package.json`  | Collider2D Query |

"Auto-install" is the Package Manager that automatically gets the version from the Unity Registry and declared registry entries. in the manifest, even when installing the package using git URL. Odin is not available on UPM so it must be installed previous project. If Odin is missing, the project reports a word error `RiseOn.Utility.Renderers.Requirements`.

## Installation

**Registry RiseOn** (recommended): add RiseOn registry with scope `com.riseon` `Packages/manifest.json`, then add package. `com.riseon.utility` is resolved automatically :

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
    "com.riseon.utility.renderers": "2.0.0"
  }
}
```
<!-- /riseon:self-install -->

**Git URL**: dependencies still taken by version from registry: `com.riseon.utility` is resolved from the RiseOn registry like the example above, or install using git URL first. Then *Package Manager → + → Add package from git URL*:

```
https://github.com/riseongamestudio/Utility.git?path=/Renderers
```

**Local directory**: `"com.riseon.utility.renderers": "file:D:/path/to/Utility/Renderers"`.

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
