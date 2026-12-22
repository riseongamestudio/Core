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
| Unity 6000.7.0f1 or newer | Unity Hub | Editor and builds |
| [Odin Inspector](https://odininspector.com) 4.1 | By hand from the Asset Store, before this package | Component Inspectors |
| `com.riseon.core` | Automatic, RiseOn registry | Undo and extensions |
| `com.unity.ugui` | Automatic, Unity registry | EventSystem and BaseRaycaster |
| `com.unity.modules.physics2d` | Automatic, built into Unity | 2D physics queries |
| `com.unity.modules.spritemask` | Automatic, built into Unity | `SpriteMaskAnchorer` and `SpriteMaskExt` |

## Installation

Install Odin Inspector first. Then add this to `Packages/manifest.json`. Keep the registries and packages the project already has.

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [
    { "name": "RiseOn", "url": "https://upm.riseongamestudio.com", "scopes": ["com.riseon"] }
  ],
  "dependencies": {
    "com.riseon.core.renderer": "2.1.0"
  }
}
```
<!-- /riseon:self-install -->

Git: in Package Manager, choose **Add package from git URL** and enter `https://github.com/riseongamestudio/Core.git?path=/Renderer`. Keep the registries above: the dependencies come from them.

Local: set the dependency to a `file:` path, `"com.riseon.core.renderer": "file:D:/path/to/Core/Renderer"`. Keep the registries above: the dependencies come from them.

## Overview

Dev uses renderer controller when needing to change pivot in parent object; Developers use anchorers to attach other objects to sprites and raycasters to receive clicks in drawing order.

## Quick start

** Attach an object to the corner of another sprite**: add `SpriteRendererAnchorer`, drag target sprite into *Target*, select *Anchor*. Objects follow even in Edit mode. In Play mode the anchorer places the object once and then disables itself (*Disable On First Enable*, on by default); turn that off for an object that must keep following.

**Change pivot sprite without editing sprite**: add `SpriteRendererExt` to a GameObject; it creates child `Renderer`. Select the sprite now in the Inspector component then select *Pivot* (9 points or custom).

**Click the correct object at the top **: replace `Physics2DRaycaster` on Camera with `RenderOrder2DRaycaster`. Events going to Collider2D are plotted on top, in total SortingGroup, sorting layer and *Order in Layer*.

If a subclass reorders hits after `base.Raycast`, update the destination priority keys, `depth` and `index` for this raycaster's appended range. EventSystem sorts the results again. See [Reordering hits in a subclass](Runtime/RenderOrder2DRaycaster/README.md#reordering-hits-in-a-subclass).

```csharp
using RiseOn.Core.Renderer;
using UnityEngine;

public sealed class CornerBadge : MonoBehaviour {
    [SerializeField] private SpriteRendererAnchorer anchorer;
    [SerializeField] private SpriteRenderer target;

    private void Start() {
        anchorer.Target = target;
        anchorer.Anchor = SpriteAlignment.TopRight;   // the object moves to that corner
    }
}
```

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
