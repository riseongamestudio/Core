# RiseOn.Core.Network

Network utility: get the current time from the network, regardless of the device's clock, and checks whether the device can access the real internet or not.

Package `com.riseon.core.network`, namespace `RiseOn.Core.Network`. Apart from Odin, it uses only built-in Unity modules.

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
| `com.unity.modules.unitywebrequest` | Automatic, built into Unity | HTTPS requests |

WebGL has no UDP, so NTP and connectivity checks use HTTPS endpoints that allow CORS. Call them from the main thread.

Android needs the `INTERNET` permission. An ad SDK or Firebase adds it. Otherwise set **Internet Access** to **Require** in Player Settings.

## Installation

Install Odin Inspector first. Then add this to `Packages/manifest.json`. Keep the registries and packages the project already has.

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [
    { "name": "RiseOn", "url": "https://upm.riseongamestudio.com", "scopes": ["com.riseon"] }
  ],
  "dependencies": {
    "com.riseon.core.network": "4.0.1"
  }
}
```
<!-- /riseon:self-install -->

Git: in Package Manager, choose **Add package from git URL** and enter `https://github.com/riseongamestudio/Core.git?path=/Network`.

Local: set the dependency to a `file:` path, `"com.riseon.core.network": "file:D:/path/to/Core/Network"`.

## Overview

Caller chooses to check connection when it needs to know if the request can go to the internet, or to get network time when the device clock cannot be trusted.

## Quick start

** Get the time from the network **, for places where players can adjust the computer time to cheat (daily gift, cooldown time, limited event):

```csharp
using System;
using Cysharp.Threading.Tasks;
using RiseOn.Core.Network;
using UnityEngine;

public sealed class ClockExample  {
    public static async UniTask ReadClockAsync() {
        try {
            DateTime utcNow = await NetworkTime.NowAsync();
            Debug.Log(utcNow);
        } catch (TimeoutException) {
            // No source responded within 2 seconds
        }
    }
}
```

**Check the internet**:

```csharp
using Cysharp.Threading.Tasks;
using RiseOn.Core.Network;

public sealed class OnlineExample  {
    public static async UniTask<bool> IsOnlineAsync() {
        if (!Connectivity.IsNetworkReachable) return false;   // no connection: do not send requests
        return await Connectivity.HasNetworkAsync();
    }
}
```

## Components

| Component | Job | Detail |
|---|---|---|
| `NetworkTime` | UTC time from NTP, fallback with HTTPS header `Date` | [Runtime/NetworkTime](Runtime/NetworkTime/README.md) |
| `Connectivity` | Does the device have a network, can it access the internet | [Runtime/Connectivity](Runtime/Connectivity/README.md) |

## Change log

See [CHANGELOG.md](CHANGELOG.md).

## License

MIT; see [LICENSE.md](LICENSE.md).
