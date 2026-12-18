# RiseOn.Core.Renderer

Widget for SpriteRenderer, SpriteMask and 2D drawing order: follows anchor point of
different renderer, change pivot sprite right on the object, raycaster for EventSystem
arranged in the actual drawing order, and the function changes each color channel of `SpriteRenderer` .

Package `com.riseon.core.renderer` , namespace `RiseOn.Core.Renderer` . Build
on [RiseOn.Core]( https://github.com/riseongamestudio/Core/blob/main/Core/README.md ).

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
| [Odin Inspector]( https://odininspector.com ) | Handset from Asset Store | Attribute and Inspector of components |
| [ `com.riseon.core` ]( https://github.com/riseongamestudio/Core/blob/main/Core/README.md ) 5.1.3 | Self-install according to `package.json` | Undo, extension |
|  `com.unity.ugui` 2.0.0 | Self-install according to `package.json` | EventSystem and BaseRaycaster |
|  `com.unity.modules.physics2d` 1.0.0 | Self-install according to `package.json` | Collider2D Query |

"Auto-install" means the Package Manager automatically gets the version from the Unity Registry and declared registry entries
in the manifest, even when installing the package using git URL. Odin is not available on UPM so it must be installed
previous project. If Odin is missing, the project reports a word error
 `RiseOn.Core.Renderer.Requirements` .

## Installation
**Registry RiseOn** (recommended): add Registry RiseOn with scope `com.riseon`
 `Packages/manifest.json` , then add package.  `com.riseon.core` is pulled back to order
dynamic:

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
    "com.riseon.core.renderer": "1.1.3"
  }
}
``` 
 <!-- /riseon:self-install --> 

**Git URL**: dependencies still taken by version from registry: `com.riseon.core` taken from
RiseOn registry like the example above, or install using git URL first. Then *Package Manager → + →
Add package from git URL*:

 ```
https://github.com/riseongamestudio/Core.git?path=/Renderers
``` 

**Local directory**: `"com.riseon.core.renderer": "file:D:/path/to/Core/Renderers"` .

## Overview

Devs use the renderer controller when they need to change the pivot on the parent object; Developers use anchorers to attach other objects to sprites and raycasters to receive clicks in drawing order.

## Quick start
**Attach an object to the corner of another sprite**: add `SpriteRendererAnchorer` , drag
target sprite in *Target*, select *Anchor*. Objects follow even in Edit mode.

**Change pivot sprite without editing sprite**: add `SpriteRendererExt` to one
GameObject; it creates `Renderer`. Select the sprite now in the Inspector
component then select *Pivot* (9 points or custom).

**Click on the correct object at the top**: replace `Physics2DRaycaster` on Camera with
 `RenderOrder2DRaycaster` . Events going to Collider2D are plotted on top, in total
SortingGroup, sorting layer and *Order in Layer*.

Dev inherits and rearranges the hit after `base.Raycast` and must update `depth` / `index` 
and the priority key set of the target location; Only changed to `index`, it doesn't keep the new order
when EventSystem reorders. See [subclass rules](Runtime/RenderOrder2DRaycaster/README.md#subclass-is-about-to-hit-again).

## Components
| Ingredients | Jobs | Details |
|---|---|---|
|  `SpriteRendererAnchorer` , `SpriteMaskAnchorer` | Snap anchor point on another renderer frame | [Runtime/RendererAnchorer](Runtime/RendererAnchorer/README.md) |
|  `SpriteRendererExt` , `SpriteMaskExt` | Pivot overrides and adjusts the child renderer from the parent object | [Runtime/RendererExt](Runtime/RendererExt/README.md) |
|  `RenderOrder2DRaycaster` | Raycaster 2D in drawing order | [Runtime/RenderOrder2DRaycaster](Runtime/RenderOrder2DRaycaster/README.md) |
|  `SpriteRendererUtils` | Change a color channel | [Runtime/Utils](Runtime/Core/README.md) |

## Change log
See [CHANGELOG.md](CHANGELOG.md).

## License

MIT, see [LICENSE.md](LICENSE.md).
