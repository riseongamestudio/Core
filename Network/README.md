# RiseOn.Core.Network

Network utility: get the current time from the network, regardless of the device's clock, and
Check if the device can actually access the internet or not.

Package `com.riseon.core.network` , namespace `RiseOn.Core.Network` . Outside
Odin, does not depend on any other packages, only uses Unity's available modules.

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
| [Odin Inspector]( https://odininspector.com ) | Handset from Asset Store | The pack does not use Odin, but all RiseOn packs need it, to install the same |
|  `com.unity.modules.unitywebrequest` 1.0.0 | Self-installed under `package.json`, available in Unity | Send request via browser on WebGL |

Odin is not available on UPM so it must be installed into the project first. If Odin is missing, the project reports error
error from `RiseOn.Core.Network.Requirements` .

On WebGL, the browser does not have UDP (NTP) and only reads domain responses
permission (CORS), so both functions go over HTTPS to the read-permission endpoints. Above
WebGL must be called from the main thread.

Android needs `INTERNET` permission. The project already has an advertising SDK or Firebase
available; otherwise, set *Internet Access* = *Require* in Player Settings.

## Installation
**Registry RiseOn** (recommended): add Registry RiseOn with scope `com.riseon`
 `Packages/manifest.json` , then add package:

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
    "com.riseon.core.network": "2.0.3"
  }
}
``` 
 <!-- /riseon:self-install --> 

**Git URL**: *Package Manager → + → Add package from git URL*:

 ```
https://github.com/riseongamestudio/Core.git?path=/Network
``` 

**Local directory**: `"com.riseon.core.network": "file:D:/path/to/Core/Network"` .

## Overview

Callers choose to check the connection when they need to know if the request can go to the internet, or get the network time when they cannot trust the device clock.

## Quick start
**Get time from the internet**, for places where players can adjust the computer time to cheat
(gifts by day, cooldown time, limited event):

 ```csharp
using RiseOn.Core.Network;

try {
    DateTime utcNow = await NetworkTime.NowAsync();
} catch (TimeoutException) {
    // No source responded for 2 seconds
}
``` 

**Check the internet**:

 ```csharp
if (!Connectivity.IsNetworkReachable) {
    // The machine does not have any connection, do not send requests
}

bool online = await Connectivity.HasNetworkAsync();
``` 

## Components
| Ingredients | Jobs | Details |
|---|---|---|
|  `NetworkTime` | UTC time from NTP, backed up by HTTPS header `Date` | [Runtime/NetworkTime](Runtime/NetworkTime/README.md) |
|  `Connectivity` | Does the device have a network, can it access the internet? [Runtime/Connectivity](Runtime/Connectivity/README.md) |

## Change log
See [CHANGELOG.md](CHANGELOG.md).

## License

MIT, see [LICENSE.md](LICENSE.md).
