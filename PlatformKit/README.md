# PlatformKit

Platform-faithful UI stand-ins and system feedback for RiseOn package authors.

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
| [Odin Inspector](https://odininspector.com) 4.1 | By hand from the Asset Store, before this package | Editor controls; every RiseOn package requires it |
| `com.riseon.core` | Automatic, RiseOn registry | Editor settings controls |
| `com.cysharp.unitask` | Automatic, OpenUPM registry | Async API |
| `com.unity.modules.uielements` | Automatic, built into Unity | Drawn UI |
| `com.unity.modules.androidjni` | Automatic, built into Unity | Android bridge |

## Installation

Install Odin Inspector first. Then add this to `Packages/manifest.json`. Keep the registries and packages the project already has.

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [
    { "name": "RiseOn", "url": "https://upm.riseongamestudio.com", "scopes": ["com.riseon"] },
    { "name": "OpenUPM", "url": "https://package.openupm.com", "scopes": ["com.cysharp"] }
  ],
  "dependencies": {
    "com.riseon.core.platformkit": "4.1.0"
  }
}
```
<!-- /riseon:self-install -->

Git: in Package Manager, choose **Add package from git URL** and enter `https://github.com/riseongamestudio/Core.git?path=/PlatformKit`. Keep the registries above: the dependencies come from them.

Local: set the dependency to a `file:` path, `"com.riseon.core.platformkit": "file:D:/path/to/Core/PlatformKit"`. Keep the registries above: the dependencies come from them.

## Overview

Call PlatformKit on Unity's main thread. Native-backed alerts use the OS on Android/iOS. Editor alerts and components without public native counterparts use UI Toolkit. Customization belongs to **Project Settings > RiseOn > PlatformKit**. Click **Create settings asset** to create `Assets/RiseOn/PlatformKit/Resources/PlatformKitSettings.asset`; opening the page only reads it. There is no asset migration.

## Quick start

```csharp
using RiseOn.Core.PlatformKit;
using UnityEngine.UIElements;

public sealed class SheetExample  {
    public static VisualElement Open() {
        var sheet = new PlatformSheet();
        var view = sheet.BuildView(new Label("Home"));
        sheet.Push("detail", new Label("Details"));
        sheet.Back();   // restores Home without completing the sheet
        return view;    // add it to your themed UIDocument
    }
}
```

Add `view` to your themed UIDocument. See the [component guide](Documentation~/README.md) for native alerts, appearance, settings, presets and platform limitations.

## Components

| API | Contract |
|---|---|
| PlatformAlert | Native alert or Editor stand-in; original action index on completion |
| PlatformAppearance | Whether the device uses its dark theme |
| PlatformSheet | Per-entry content ownership; root/back navigation and one terminal result |
| PlatformBanner | Safe-area anchored icon and text |
| PlatformListSheet | Owned row snapshots; synchronized selection, self identity, scope and loading/error state |
| PlatformMaterial | Approximate opaque tonal surface; no blur |
| PlatformMotion / PlatformKitMotion | Cancellable scale/opacity/scrim tracks and reduced-motion policy |
| PlatformFeedback | OS-owned sound/haptic APIs; no extra cue for native-owned UI |

## Change log

See [CHANGELOG.md](CHANGELOG.md).

## License

[MIT](LICENSE.md), copyright RiseOn Game Studio.
