# RiseOn.Core.LitMotion

Utility for [LitMotion](https://github.com/annulusgames/LitMotion): a selectable ease in the Inspector, or a self-drawn curve.

Package `com.riseon.core.litmotion`, namespace `RiseOn.Core.LitMotion`. Built on [RiseOn.Core](https://github.com/riseongamestudio/Core/blob/main/Core/README.md).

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
| [Odin Inspector](https://odininspector.com) 4.1 | By hand from the Asset Store, before this package | Inspector drawer |
| `com.riseon.core` | Automatic, RiseOn registry | Drawer helpers |
| `com.annulusgames.lit-motion` | Automatic, OpenUPM registry | `Ease` and `EaseUtility` |

## Installation

Install Odin Inspector first. Then add this to `Packages/manifest.json`. Keep the registries and packages the project already has.

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [
    { "name": "RiseOn", "url": "https://upm.riseongamestudio.com", "scopes": ["com.riseon"] },
    { "name": "OpenUPM", "url": "https://package.openupm.com", "scopes": ["com.annulusgames"] }
  ],
  "dependencies": {
    "com.riseon.core.litmotion": "4.1.0"
  }
}
```
<!-- /riseon:self-install -->

Git: in Package Manager, choose **Add package from git URL** and enter `https://github.com/riseongamestudio/Core.git?path=/LitMotion`. Keep the registries above: the dependencies come from them.

Local: set the dependency to a `file:` path, `"com.riseon.core.litmotion": "file:D:/path/to/Core/LitMotion"`. Keep the registries above: the dependencies come from them.

## Overview

Dev serialize EaseExt in data need to select easing with Inspector; custom curve to accompany field data.

## Quick start

A `Ease` from LitMotion, included with `AnimationCurve` when selecting `CustomAnimationCurve`.

```csharp
using LitMotion;
using RiseOn.Core.LitMotion;
using UnityEngine;

public sealed class EaseExample : MonoBehaviour {
    [SerializeField] private EaseExt ease = new(Ease.OutCubic);
    // With Ease.CustomAnimationCurve the curve is used:
    [SerializeField] private EaseExt bounce = new(Ease.CustomAnimationCurve, new AnimationCurve(
        new Keyframe(0f, 0f), new Keyframe(.6f, 1.1f), new Keyframe(1f, 1f)));

    public float Eased(float t) => ease.Evaluate(t);   // t from 0 to 1
}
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
