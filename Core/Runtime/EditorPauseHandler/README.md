# EditorPauseHandler

[← RiseOn.Core](../../README.md)

Stop the game in Editor at the exact moment the real machine stops Unity: when full-screen ads appear image, or iOS ATT popup. On the machine, the operating system or SDK stops the entire Unity loop; in Editor no one does that, so the packs are called `IEditorPauseHandler`.

## Pack called

```csharp
using RiseOn.Core;

public sealed class Popup  {
    public static void Show() => IEditorPauseHandler.Pause();    // the thing that stops the game appeared
    public static void Close() => IEditorPauseHandler.Resume();  // it is closed
}
```

- Each `Pause()` comes with one `Resume()`. Nested calls are counted: the game stops at first `Pause()` and run again at last `Resume()`, as when the ATT popup pops up while the ad is showing.
- Outside the Editor, the two functions do nothing, because the machine stops automatically. RiseOn packs (see list below) is only called in the Editor, so calls outside the Editor are from the game: the function prints a warning, once per run.
- Call only from Unity thread.

Pack calling: `com.riseon.ads` (full screen ad sequence) and `com.riseon.consent` (fake ATT popup in Editor).

## Game defines how to stop

If the game doesn't have its own class, `Pause()` returns `Time.timeScale` to 0 and stops the sound. (`AudioListener.pause`), `Resume()` returned as before. A game that "stops" is another matter, For example, if the clock automatically counts with real time, then write a class to implement `IEditorPauseHandler`:

```csharp
using RiseOn.Core;
using UnityEngine;

public sealed class GameEditorPauseHandler : IEditorPauseHandler {
    void IEditorPauseHandler.OnPause() => Time.timeScale = 0f;
    void IEditorPauseHandler.OnResume() => Time.timeScale = 1f;
}
```

- `OnPause` and `OnResume` are `protected`, so the class installs them explicitly and only `IEditorPauseHandler` can call. The class does not need to be `partial`, and should be `class`: generator only searches for `class`, a `record` or `struct` setting for this interface is ignored.
- The pack's Source generator finds this class and generates a code to register it when entering Play, just in Editor. No need to call anything else.
- The game's class completely changes the default method: if you want to still have `timeScale` set to 0, do it yourself in `OnPause`.
- The class is compiled into the build but no one created it on the machine. The class uses API's `UnityEditor`, wrap the whole class in `#if UNITY_EDITOR`, otherwise the player build will fail compile.

Analyzer reports a compile error when:

| Code | When |
|---|---|
| `RISEONUTILS001` | Class implementing `IEditorPauseHandler` that pack cannot create: abstract, generic, nested in another class, or without a parameterless constructor accessible from a class in the same assembly: `public`, `internal` or `protected internal` |
| `RISEONUTILS002` | There is more than one class implementing `IEditorPauseHandler`, in the same assembly or referenced assembly |
| `RISEONUTILS003` | A legacy interface `IEditorPauseHandler` |

Developers with handlers in independent assemblies must maintain exactly one handler for the project. If two callbacks register the same Play, `Register` throws error `RISEONUTILS002` first when overriding factory. Dev fixes duplicate classes; pack doesn't pick a class over dev.
