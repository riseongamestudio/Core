# RiseOn Core Pause

Read this page to pause gameplay and audio in your game. The two interfaces, `IGameplayPauseHandler` and `IAudioPauseHandler` (called seams here), count their pause requests separately, and each request is an `IDisposable`. The generator registers one implementation per seam before a scene loads.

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
| `com.riseon.core` | Automatic, RiseOn registry | Editor controls |
| `com.unity.modules.audio` | Automatic, built into Unity | `AudioListener.pause` |

## Installation

Install Odin Inspector first. Then add this to `Packages/manifest.json`. Keep the registries and packages the project already has.

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [
    { "name": "RiseOn", "url": "https://upm.riseongamestudio.com", "scopes": ["com.riseon"] }
  ],
  "dependencies": {
    "com.riseon.core.pause": "3.1.0"
  }
}
```
<!-- /riseon:self-install -->

Git: in Package Manager, choose **Add package from git URL** and enter `https://github.com/riseongamestudio/Core.git?path=/Pause`. Keep the registries above: the dependencies come from them.

Local: set the dependency to a `file:` path, `"com.riseon.core.pause": "file:D:/path/to/Core/Pause"`. Keep the registries above: the dependencies come from them.

## Overview

`Pause()` works on all platforms. `EditorPause()` pauses the same way in the Editor and returns an empty handle elsewhere, so you can call it without checking the platform. The first handle pauses and the last handle resumes. Disposing a handle twice, or a handle from an earlier Play session, does not affect the current session. Call the API and `Dispose` only on Unity's main thread.

Without your own implementation, the default applies. Gameplay saves `Time.timeScale`, sets it to `0` and later restores it. Audio saves `AudioListener.pause`, sets it to `true` and later restores it. The two seams do not pause each other. If your code writes these values directly during a pause, the default reports an error when you get or release a handle, and the `PAUSE004` warning marks the write in your code. If you change time scale on purpose, such as for slow motion, you can add `#pragma warning disable PAUSE004` locally with a reason.

## Quick start

Keep each handle as long as its owner needs the pause:

```csharp
using RiseOn.Core.Pause;

public sealed class PauseExample  {
    public static void Run() {
        using (IGameplayPauseHandler.Pause())
        using (IAudioPauseHandler.Pause()) {
            // Keep this scope alive while its owner needs both paused.
        }
    }
}
```

To simulate an interruption in the Editor only, call `EditorPause()` on both seams and hold both handles until the interruption ends. To stop gameplay your own way, write a top-level class that is not generic or abstract and has a public or internal parameterless constructor:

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

Do not call `RegisterGenerated`: the generator registers your handler at `AfterAssembliesLoaded`, before a scene loads. The generator rejects unsupported class shapes and several implementations within one compilation. The Editor checks the whole project before Play and before a build, including assemblies that do not reference each other. Each implementation must be in a runtime assembly that references `RiseOn.Core.Pause`; do not put the only implementation in an Editor or test assembly. Registration is closed at the first request or at `BeforeSceneLoad`. The state resets every session, even with domain reload turned off. When Unity reloads scripts during Play, the pack resumes the seams that were paused, disables the old handles and registers the handlers again. An owner that still needs the pause must get a new handle after the reload.

**Project Settings > RiseOn > Pause** shows which implementation each seam uses and lets you try each seam in Play mode. Closing the page or leaving Play mode releases the handles the page holds. The page needs no settings asset.

## Components

| Component | Reader and content |
|---|---|
| [Gameplay](Runtime/IGameplayPauseHandler/README.md) | Gameplay programmers: default, handle and adapter |
| [Audio](Runtime/IAudioPauseHandler/README.md) | Audio programmers: default and playback ownership |
| [Generator](Generator~/README.md) | Maintainers: building the DLL, parity and diagnostics |
| [Tests](Tests/README.md) | Reviewers: EditMode and PlayMode lifetime tests |

## Change log

Before you upgrade, read the [CHANGELOG](CHANGELOG.md).

## License

For distributors: [MIT](LICENSE.md).
