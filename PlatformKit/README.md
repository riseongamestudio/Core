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

| Dependency | Version | Installation and purpose |
|---|---|---|
| Unity | 6000.3 | Editor and player APIs |
| Odin Inspector | Licensed installation | Install from the Asset Store before importing; all RiseOn implementation and test assemblies require Odin |
| `com.riseon.utility` | 7.0.0 | UPM dependency; shared Editor settings controls |
| `com.unity.modules.uielements` | 1.0.0 | Built-in UPM dependency; drawn UI |
| `com.unity.modules.androidjni` | 1.0.0 | Built-in UPM dependency; Android bridge |

## Installation

Add the RiseOn scoped registry and package to `Packages/manifest.json`. Version 1.0.0 is the initial unreleased candidate; use the local path while developing it.

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [
    { "name": "RiseOn", "url": "https://upm.riseongamestudio.com", "scopes": ["com.riseon"] }
  ],
  "dependencies": { "com.riseon.utility.platformkit": "2.0.0" }
}
```
<!-- /riseon:self-install -->

Git installation: `https://github.com/riseongamestudio/Utility.git?path=/PlatformKit`.
Local installation: `file:D:/Unity/Projects/Utility/PlatformKit` (use the PlatformKit worktree path when that branch is checked out separately).

## Overview

Call PlatformKit on Unity's main thread. Native-backed alerts use the OS on Android/iOS. Editor alerts and components without public native counterparts use UI Toolkit. Customization belongs to **Project Settings > RiseOn > PlatformKit**. Click **Create settings asset** to create `Assets/RiseOn/PlatformKit/Resources/PlatformKitSettings.asset`; opening the page only reads it. There is no asset migration.

## Quick start

```csharp
using RiseOn.Utility.PlatformKit;
using UnityEngine.UIElements;

var sheet = new PlatformSheet();
var view = sheet.BuildView(new Label("Home"));
sheet.Push("detail", new Label("Details"));
sheet.Back(); // Restores Home without completing the sheet.
```

Add `view` to your themed UIDocument. See the [component guide](Documentation~/README.md) for native alerts, appearance, settings, presets and platform limitations.

## Components

| API | Contract |
|---|---|
| PlatformAlert | Native alert or Editor stand-in; original action index on completion |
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
