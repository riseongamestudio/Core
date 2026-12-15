# RiseOn.Utility.Network

Network utility: get the current time from the network, regardless of the device's clock, and checks whether the device can access the real internet or not.

Package `com.riseon.utility.network`, namespace `RiseOn.Utility.Network`. Apart from Odin, it uses only built-in Unity modules.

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
| [Odin Inspector](https://odininspector.com) | Install manually from Asset Store | The pack does not use Odin, but all RiseOn packs need it, for the same installation |
| `com.unity.modules.unitywebrequest` 1.0.0 | Resolved automatically from `package.json`, available in Unity | Send request via browser on WebGL |

Odin is not available on UPM so it must be installed in the project first. If Odin is missing, the project reports an error from `RiseOn.Utility.Network.Requirements`.

On WebGL, the browser does not have UDP (NTP) and only reads the domain response allows (CORS), so both functions go over HTTPS to read-enabled endpoints. Above WebGL must be called from the main thread.

Android needs `INTERNET` permission. The project already has an advertising SDK or Firebase available; otherwise, set *Internet Access* = *Require* in Player Settings.

## Installation

**Registry RiseOn** (recommended): add RiseOn registry with scope `com.riseon` `Packages/manifest.json`, then add package:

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
    "com.riseon.utility.network": "4.0.0"
  }
}
```
<!-- /riseon:self-install -->

**Git URL**: *Package Manager → + → Add package from git URL*:

```
https://github.com/riseongamestudio/Utility.git?path=/Network
```

**Local directory**: `"com.riseon.utility.network": "file:D:/path/to/Utility/Network"`.

## Overview

Caller chooses to check connection when it needs to know if the request can go to the internet, or to get network time when the device clock cannot be trusted.

## Quick start

** Get the time from the network **, for places where players can adjust the computer time to cheat (daily gift, cooldown time, limited event):

```csharp
using RiseOn.Utility.Network;

try {
    DateTime utcNow = await NetworkTime.NowAsync();
} catch (TimeoutException) {
    // No source responded within 2 seconds
}
```

**Check the internet**:

```csharp
if (!Connectivity.IsNetworkReachable) {
    // The machine has no connection, do not send requests
}

bool online = await Connectivity.HasNetworkAsync();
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
