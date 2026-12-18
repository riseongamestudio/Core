# RiseOn Core Pause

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
| Unity | 6000.7.0f1+ | Unity Hub | Static API of interface and player lifecycle |
| Odin Inspector | According to project license | Asset Store, install manually | Gate assembly RiseOn and controls Editor |
| com.riseon.core | 8.0.0 | Registry RiseOn, package.json | Shared Editor controls |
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
"com.riseon.core.pause": "3.0.0"
```
<!-- /riseon:self-install -->

Dev installed from Git using URL `https://github.com/riseongamestudio/Core.git?path=/Pause`; dependency Core still needs the above registry. For local development, point `com.riseon.core.pause` and `com.riseon.core` at your Core checkout's `Pause` and `Core` subdirectories using absolute `file:` paths.

## Overview

Dev uses `Pause()` on all platforms. `EditorPause()` uses the same lifetime in the Editor, returns an empty handle outside the Editor; caller calls directly without checking the platform. First handle pause, last handle resume; Disposing a duplicate or part of an old Play session does not affect the current session. Only call API and Dispose on Unity's main thread.

Dev has not provided default implementation: gameplay save `Time.timeScale`, set `0`, then restore; audio save `AudioListener.pause`, set `true`, then restore. The two seams do not automatically pause each other. Writing directly causes the default state to be reported as an error when retrieving/dropping the handle; `PAUSE004` warns about where to write in the caller code. Devs with active slow motion can use `#pragma warning disable PAUSE004` locally with reason.

## Quick start

Dev keeps handle according to owner's lifetime:

```csharp
using RiseOn.Core.Pause;

using (IGameplayPauseHandler.Pause())
using (IAudioPauseHandler.Pause()) {
    // Keep this scope alive while its owner needs both seams paused.
}
```

Dev simulates interruption only in the Editor using `EditorPause()` of both seams and holds two handles until the interruption ends. Developers need to stop gameplay in their own way, providing a top-level class that is not generic, not abstract, and has a public/internal parameterless constructor:

```csharp
using RiseOn.Core.Pause;

internal sealed class GameplayPauseManager : IGameplayPauseHandler {
    void IGameplayPauseHandler.OnPause() {
        // Freeze gameplay systems owned by this implementation.
    }

    void IGameplayPauseHandler.OnResume() {
        // Resume those systems after the last request.
    }
}
```

When `com.riseon.audio` is installed, use its `RiseOn.Audio.AudioPauseHandler` through `IAudioPauseHandler.Pause()` as shown above. Do not add another audio handler or call `RegisterGenerated` yourself; the generator registers one implementation per seam and PAUSE002 rejects duplicates. If you use Core.Pause without Audio, implement `IAudioPauseHandler` for your own audio system.

The handler is constructed on the first request and reused within the session. Its constructor and transition callbacks run normally, but must not acquire or release requests reentrantly on the same seam: calling `Pause()` or disposing a live request while that seam is transitioning throws `InvalidOperationException`. This restriction applies to the constructor, `OnPause` and `OnResume`; the gameplay and audio seams have independent state.

Constructor and callback exceptions propagate to the caller. A failed first acquisition resets the request count and returns no handle. On the last release, the handle is consumed before `OnResume` runs, so an exception from `OnResume` does not make that handle reusable. With the default handler, state validation happens before consuming a release; if validation fails, correct the external state and retry `Dispose()` on the same handle. A late-starting owner reads `IsPaused` before starting playback or gameplay. Each adapter preserves and restores the state of the systems it owns.

Dev did not call `RegisterGenerated`; generator generates registration at `AfterAssembliesLoaded`, before the caller loads the scene. Generator blocks unsupported class types and multiple implementations in compilation; Editor checks the entire project before Play/build, including assemblies that do not reference each other. Each implementation must belong to the reference runtime assembly `RiseOn.Core.Pause`. Do not place implementation only in assembly Editor/test. Fixed registration in front of the first caller or `BeforeSceneLoad`; The system resets at each session, even when domain reload is turned off. When Unity reloads the script between Play, the pack resumes the requests that were held before the reload, disables the old handle, and re-registers the existing factories. The owner still needs to pause and must get a new handle after reloading; The callback after reload uses the correct project adapter.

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
