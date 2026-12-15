# RiseOn Utility Pause

Dev integrates pause gameplay and audio reading this page. The two seams `IGameplayPauseHandler` and `IAudioPauseHandler` keep independent requirements equal to `IDisposable`; The generator registers an implementation for each seam before loading the scene.

## Contents

- [Requirements](#requirements)
- [Installation](#installation)
- [Overview](#overview)
- [Quick start](#quick-start)
- [Components](#components)
- [Change log](#change-log)
- [License](#license)

## Requirements

| Dependency | Version | Installation | Purpose |
|---|---|---|---|
| Unity | 6000.3+ | Unity Hub | Static API of interface and player lifecycle |
| Odin Inspector | According to project license | Asset Store, install manually | Gate assembly RiseOn and controls Editor |
| com.riseon.utility | 7.0.0 | Registry RiseOn, package.json | Shared Editor controls |
| com.unity.modules.audio | 1.0.0 | Unity, package.json | Default AudioListener.pause |

## Installation

Dev uses RiseOn registry to add wide scope to `Packages/manifest.json`:

```json
{
  "scopedRegistries": [
    {
      "name": "RiseOn",
      "url": "https://upm.riseongamestudio.com",
      "scopes": ["com.riseon", "com.google.firebase", "appsflyer-unity-plugin"]
    }
  ]
}
```

Developers add the dependency to the `dependencies`:

<!-- riseon:self-install -->
```json
"com.riseon.utility.pause": "2.0.0"
```
<!-- /riseon:self-install -->

Dev installed from Git using URL `https://github.com/riseongamestudio/Utility.git?path=/Pause`; dependency Utility still needs the above registry. Dev works locally using `"com.riseon.utility.pause": "file:D:/Unity/Projects/Utility/Pause"` and `"com.riseon.utility": "file:D:/Unity/Projects/Utility/Core"`.

## Overview

Dev uses `Pause()` on all platforms. `EditorPause()` uses the same lifetime in the Editor, returns an empty handle outside the Editor; caller calls directly without checking the platform. First handle pause, last handle resume; Disposing a duplicate or part of an old Play session does not affect the current session. Only call API and Dispose on Unity's main thread.

Dev has not provided default implementation: gameplay save `Time.timeScale`, set `0`, then restore; audio save `AudioListener.pause`, set `true`, then restore. The two seams do not automatically pause each other. Writing directly causes the default state to be reported as an error when retrieving/dropping the handle; `PAUSE004` warns about where to write in the caller code. Devs with active slow motion can use `#pragma warning disable PAUSE004` locally with reason.

## Quick start

Dev keeps handle according to owner's lifetime:

```csharp
using RiseOn.Utility.Pause;

using (IGameplayPauseHandler.Pause())
using (IAudioPauseHandler.Pause()) {
    // Keep this scope alive while its owner needs both seams paused.
}
```

Dev simulates interruption only in the Editor using `EditorPause()` of both seams and holds two handles until the interruption ends. Developers need to stop gameplay in their own way, providing a top-level class that is not generic, not abstract, and has a public/internal parameterless constructor:

```csharp
using RiseOn.Utility.Pause;

internal sealed class GameplayPauseManager : IGameplayPauseHandler {
    void IGameplayPauseHandler.OnPause() {
        // Freeze gameplay systems owned by this implementation.
    }

    void IGameplayPauseHandler.OnResume() {
        // Resume those systems after the last request.
    }
}
```

Dev installs `com.riseon.audio` using handler `RiseOn.Audio.AudioPauseHandler` already in Audio, does not write additional `IAudioPauseHandler` and does not call RegisterGenerated. Dev uses the model `IAudioPauseHandler.Pause()` above for both Audio; generator registers a unique handler so the sample does not emit PAUSE002. Dev only uses Utility.Pause, does not install Audio, just wrote an audio adapter using the same model as `IAudioPauseHandler`. Instance is created on first request, reused within session; constructors and callbacks cannot be called. Pause/Dispose is nested within the seam that is transitioning state. Error callback is transmitted to the caller; The released handle is still consumed if OnResume throws an error, but checking the state before releasing allows the caller to fix the state and then Dispose again. Late boot owner reads `IsPaused` before starting playback/gameplay; The adapter keeps and restores its own system state.

Dev did not call `RegisterGenerated`; generator generates registration at `AfterAssembliesLoaded`, before the caller loads the scene. Generator blocks unsupported class types and multiple implementations in compilation; Editor checks the entire project before Play/build, including assemblies that do not reference each other. Each implementation must belong to the reference runtime assembly `RiseOn.Utility.Pause`. Do not place implementation only in assembly Editor/test. Fixed registration in front of the first caller or `BeforeSceneLoad`; The system resets at each session, even when domain reload is turned off. When Unity reloads the script between Play, the pack resumes the requests that were held before the reload, disables the old handle, and re-registers the existing factories. The owner still needs to pause and must get a new handle after reloading; The callback after reload uses the correct project adapter.

Dev views the currently selected reality at **Project Settings > RiseOn > Pause** and tries each seam in Play. Closing the page or exiting Play will release the preview handles held by the page; The page does not need to create configuration assets.

## Components

| Component | Reader and content |
|---|---|
| [Gameplay](Runtime/IGameplayPauseHandler/README.md) | Dev integrated gameplay: default, handle and adapter |
| [Audio](Runtime/IAudioPauseHandler/README.md) | Audio integration dev: default and playback ownership |
| [Generator](Generator~/README.md) | Maintainer: build DLL, parity and diagnostic |
| [Tests](Tests/README.md) | Reviewer: test lifetime EditMode/PlayMode |

## Change log

The upgrader reads [CHANGELOG ](CHANGELOG.md) .

## License

Distributor reads [MIT](LICENSE.md).
