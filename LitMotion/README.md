# RiseOn.Utility.LitMotion

Utility for [LitMotion](https://github.com/annulusgames/LitMotion): a selectable ease in the Inspector, or a self-drawn curve.

Package `com.riseon.utility.litmotion`, namespace `RiseOn.Utility.LitMotion`. Built on [RiseOn.Utility](https://github.com/riseongamestudio/Utility/blob/main/Core/README.md).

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
| [Odin Inspector](https://odininspector.com) | Install manually from Asset Store | Drawer |
| [`com.riseon.utility`](https://github.com/riseongamestudio/Utility/blob/main/Core/README.md) 6.1.0 | Resolved automatically from `package.json`  | `RectFieldUtility` and `Section.CutLabel` for the drawer |
| [`com.annulusgames.lit-motion`](https://github.com/annulusgames/LitMotion) 2.0.2 | Resolved automatically from `package.json` , from OpenUPM | `Ease`, `EaseUtility` |

"Auto-install" is the Package Manager that automatically gets the version from the Unity Registry and declared registry entries. in the manifest, even when installing the package using git URL. Odin is not available on UPM so it must be installed previous project. If Odin is missing, the project reports a word error `RiseOn.Utility.LitMotion.Requirements`.

## Installation

**Registry RiseOn** (recommended): add RiseOn registry with scope `com.riseon`, and OpenUPM registry with scope `com.annulusgames` to `Packages/manifest.json`, then add package. `com.riseon.utility` and LitMotion are resolved automatically:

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
    "com.riseon.utility.litmotion": "3.0.0"
  }
}
```
<!-- /riseon:self-install -->

**Git URL**: dependencies are still taken by version from the registry, so the manifest needs OpenUPM like for example above example; `com.riseon.utility` is resolved from the RiseOn registry, or installed using git URL first. Okay *Package Manager → + → Add package from git URL*:

```
https://github.com/riseongamestudio/Utility.git?path=/LitMotion
```

**Local directory**: `"com.riseon.utility.litmotion": "file:D:/path/to/Utility/LitMotion"`.

## Overview

Dev serialize EaseExt in data need to select easing with Inspector; custom curve to accompany field data.

## Quick start

A `Ease` from LitMotion, included with `AnimationCurve` when selecting `CustomAnimationCurve`.

```csharp
using LitMotion;
using RiseOn.Utility.LitMotion;
using UnityEngine;

[SerializeField] private EaseExt ease = new(Ease.OutCubic);
// Ease is CustomAnimationCurve, the curve is set automatically:
[SerializeField] private EaseExt bounce = new(Ease.CustomAnimationCurve, new AnimationCurve(
    new Keyframe(0f, 0f),
    new Keyframe(.6f, 1.1f),
    new Keyframe(1f, 1f)));

var eased = ease.Evaluate(t);   // t from 0 to 1
```

In Inspector (Odin), the entire field is on one line; The curve box only shows the same row, divided in half value column, when selecting `CustomAnimationCurve`. The drop-down opening ease box has a search box, scroll to ease is currently selected. `new EaseExt(ease)` assigns curve `EaseInOut` from (0, 0) to (1, 1); `new EaseExt(ease, curve)` uses curve input, `null` throws `ArgumentNullException`.

## Components

| Component | When to select |
|---|---|
| [EaseExt](Runtime/EaseExt/EaseExt.cs) | Dev needs to save easing or curve in the same field |

## Change log

See [CHANGELOG.md](CHANGELOG.md).

## License

MIT; see [LICENSE.md](LICENSE.md).
