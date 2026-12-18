# RiseOn.Core.LitMotion

Utility for [LitMotion]( https://github.com/annulusgames/LitMotion ): a selectable ease
in the Inspector, or a self-drawn curve.

Package `com.riseon.core.litmotion` , namespace `RiseOn.Core.LitMotion` . Build on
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
| [Odin Inspector]( https://odininspector.com ) | Handset from Asset Store | Drawers |
| [ `com.riseon.core` ]( https://github.com/riseongamestudio/Core/blob/main/Core/README.md ) 6.1.0 | Self-install according to `package.json` |  `RectFieldUtils` and `Section.CutLabel` for drawer |
| [ `com.annulusgames.lit-motion` ]( https://github.com/annulusgames/LitMotion ) 2.0.2 | Self-installed according to `package.json`, from OpenUPM |  `Ease` , `EaseUtility` |

"Auto-install" means the Package Manager automatically gets the version from the Unity Registry and declared registry entries
in the manifest, even when installing the package using git URL. Odin is not available on UPM so it must be installed
previous project. If Odin is missing, the project reports a word error
 `RiseOn.Core.LitMotion.Requirements` .

## Installation
**Registry RiseOn** (recommended): add Registry RiseOn with scope `com.riseon` , and
OpenUPM registry with scope `com.annulusgames` into `Packages/manifest.json` , then add
package. package.  `com.riseon.core` and LitMotion are pulled back automatically:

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
      "scopes": ["com.annulusgames"]
    }
  ],
  "dependencies": {
    "com.riseon.core.litmotion": "2.0.2"
  }
}
``` 
 <!-- /riseon:self-install --> 

**Git URL**: dependencies are still taken by version from the registry, so the manifest needs OpenUPM as an example
above example;  `com.riseon.core` taken from RiseOn registry, or installed using git URL first. Okay
*Package Manager → + → Add package from git URL*:

 ```
https://github.com/riseongamestudio/Core.git?path=/LitMotion
``` 

**Local directory**: `"com.riseon.core.litmotion": "file:D:/path/to/Core/LitMotion"` .

## Overview

Dev serialize EaseExt in data needs to select easing with Inspector; custom curve to accompany field data.

## Quick start
A `Ease` from LitMotion, plus a `AnimationCurve` when choosing the `CustomAnimationCurve`.

 ```csharp
using LitMotion;
using RiseOn.Core.LitMotion;
using UnityEngine;

[SerializeField] private EaseExt ease = new(Ease.OutCubic);
// Ease is CustomAnimationCurve, the curve is set automatically:
[SerializeField] private EaseExt bounce = new(Ease.CustomAnimationCurve, new AnimationCurve(
    new Keyframe(0f, 0f),
    new Keyframe(.6f, 1.1f),
    new Keyframe(1f, 1f)));

var eased = ease.Evaluate(t);   // t from 0 to 1
``` 

In Inspector (Odin), the entire field is on one line; The curve box only shows the same row, divided in half
value column, when selecting `CustomAnimationCurve` . The drop-down opening ease box has a search box, scroll to
ease is selected.  `new EaseExt(ease)` assigns curve `EaseInOut` from (0, 0) to (1, 1);
 `new EaseExt(ease, curve)` uses curve input, `null` throws `ArgumentNullException`.

## Components
| Ingredients | Choose when |
|---|---|
| [EaseExt](Runtime/EaseExt/EaseExt.cs) | Dev needs to save easing or curve in the same | field

## Change log
See [CHANGELOG.md](CHANGELOG.md).

## License

MIT, see [LICENSE.md](LICENSE.md).
